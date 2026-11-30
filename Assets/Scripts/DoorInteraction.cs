using System.Collections;
using UnityEngine;

/// <summary>
/// One hostel room door (101-108).
/// Flow:  Closed  --(E: knock)-->  Knocking  -->  Open (student waits for 1 / 2)
///        --(decision)-->  Closing  -->  Done (can't be checked again)
///
/// OOP NOTE: INHERITS from Interactable and OVERRIDES GetPrompt / CanInteract / Interact.
/// </summary>
public class DoorInteraction : Interactable
{
    /// <summary>The steps a door goes through. An enum is a list of named options.</summary>
    public enum DoorState { Closed, Knocking, Open, Closing, Done }

    [Header("Door setup (filled by the builder)")]
    [SerializeField] private int roomNumber = 101;
    [SerializeField] private Transform hinge;             // the door leaf rotates around this
    [SerializeField] private Transform studentSpawnPoint; // where the student stands
    [SerializeField] private Light roomLight;             // faint light inside the room, on while open
    [SerializeField] private Light faceLight;             // dim light over the doorway that lights the student's face

    [Header("Timing")]
    [SerializeField] private float openAngle = -95f;
    [SerializeField] private float openDuration = 1.6f;
    [SerializeField] private float slamDuration = 0.18f;
    [SerializeField] private float closeDuration = 0.9f;
    [SerializeField] private float minAnswerDelay = 0.9f;  // silence after knocking before footsteps start (real students)
    [SerializeField] private float maxAnswerDelay = 1.6f;

    private Student student;
    private Quaternion closedRotation;

    public int RoomNumber => roomNumber;
    public DoorState State { get; private set; } = DoorState.Closed;
    public Transform StudentSpawnPoint => studentSpawnPoint != null ? studentSpawnPoint : transform;

    private void Awake()
    {
        if (hinge != null) closedRotation = hinge.localRotation;
        if (roomLight != null) roomLight.enabled = false;
        if (faceLight != null) faceLight.enabled = false;
    }

    /// <summary>StudentManager gives each door its student at the start of the night.</summary>
    public void AssignStudent(Student s)
    {
        student = s;
    }

    // ------------------------------------------------------------------ Interactable overrides

    public override string GetPrompt()
    {
        switch (State)
        {
            case DoorState.Closed:
                if (GameManager.Instance != null && GameManager.Instance.ActiveDoor != null)
                    return "Room " + roomNumber + "  -  finish the current check first";
                return "[E] Knock  -  Room " + roomNumber;
            case DoorState.Done:
                return "Room " + roomNumber + "  -  checked";
            default:
                return "";
        }
    }

    public override bool CanInteract()
    {
        GameManager game = GameManager.Instance;
        bool anotherDoorBusy = game != null && game.ActiveDoor != null;
        bool playing = game == null || game.State == GameManager.GameState.Playing;
        return State == DoorState.Closed && !anotherDoorBusy && playing;
    }

    public override void Interact(PlayerController player)
    {
        if (!CanInteract()) return;
        StartCoroutine(KnockRoutine());
    }

    // ------------------------------------------------------------------ the sequence

    /// <summary>
    /// A coroutine is a method that can pause ("yield") and continue later.
    /// Perfect for "knock, wait, creak, open".
    /// </summary>
    private IEnumerator KnockRoutine()
    {
        State = DoorState.Knocking;
        if (GameManager.Instance != null) GameManager.Instance.SetActiveDoor(this);

        if (AudioManager.Instance != null) AudioManager.Instance.PlayKnock(transform.position);
        bool instant = student != null && student.AnswersInstantly;

        if (instant)
        {
            // NOT HUMAN: the door flies open while you're still knocking. No footsteps, no bolt, no creak.
            yield return new WaitForSeconds(0.08f);
            if (student != null) student.Appear();
            if (roomLight != null) roomLight.enabled = true;
            if (faceLight != null) faceLight.enabled = true;
            if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.25f);
            yield return RotateDoor(Quaternion.Euler(0f, openAngle, 0f) * closedRotation, 0.3f, true);
        }
        else
        {
            // A real boy was asleep: wait... slow footsteps come to the door... the bolt slides back... creak.
            yield return new WaitForSeconds(Random.Range(minAnswerDelay, maxAnswerDelay));
            Vector3 inside = transform.position + transform.forward * 2.5f;
            int steps = Random.Range(3, 5);
            for (int i = 0; i < steps; i++)
            {
                Vector3 stepPos = Vector3.Lerp(inside, transform.position + transform.forward * 0.6f, (i + 1f) / steps);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayFootstep(stepPos, 0.45f);
                yield return new WaitForSeconds(Random.Range(0.45f, 0.6f));
            }
            if (AudioManager.Instance != null) AudioManager.Instance.PlayDoorLock(transform.position); // unbolting
            yield return new WaitForSeconds(0.45f);

            // The door swings for exactly as long as the creak lasts, so sound and movement match.
            float creakLength = AudioManager.Instance != null ? AudioManager.Instance.PlayDoorCreak(transform.position) : 0f;
            float swingTime = creakLength > 0.3f ? creakLength * 0.95f : openDuration;
            if (student != null) student.Appear();
            if (roomLight != null) roomLight.enabled = true;
            if (faceLight != null) faceLight.enabled = true;

            yield return RotateDoor(Quaternion.Euler(0f, openAngle, 0f) * closedRotation, swingTime, true);
        }

        State = DoorState.Open;
        if (student != null && UIManager.Instance != null)
        {
            string line = student.GetSpeech();
            // TESTING ONLY: say which clue this student has, so you can check every clue really shows up.
            if (GameManager.Instance != null && GameManager.Instance.TestingMode)
                line += "\n<size=65%><color=#c0544a>[TEST: " + (student.IsFake ? student.DescribeTells() : "real") + "]</color></size>";
            UIManager.Instance.ShowSubtitle(line, 6f);
        }
    }

    /// <summary>Called by PlayerController when the player presses 1 (present) or 2 (lock).</summary>
    public void Decide(bool markPresent)
    {
        if (State != DoorState.Open) return;
        StartCoroutine(CloseRoutine(markPresent));
    }

    private IEnumerator CloseRoutine(bool markPresent)
    {
        State = DoorState.Closing;

        // The student vanishes - hidden by a quick flicker of all the lights.
        FlickerLight.FlickerAll(0.35f);
        if (student != null) student.Vanish();

        if (markPresent)
        {
            float closeCreak = AudioManager.Instance != null ? AudioManager.Instance.PlayDoorCreakClose(transform.position) : 0f;
            yield return RotateDoor(closedRotation, closeCreak > 0.3f ? closeCreak * 0.95f : closeDuration, true);
        }
        else
        {
            // "Lock Door" = slam it shut.
            yield return RotateDoor(closedRotation, slamDuration, false);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayDoorSlam(transform.position);
            if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.55f);
            yield return new WaitForSeconds(0.35f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayDoorLock(transform.position); // the bolt slides shut
        }

        if (roomLight != null) roomLight.enabled = false;
        if (faceLight != null) faceLight.enabled = false;
        State = DoorState.Done;

        // Tell the GameManager what we decided so it can score it.
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ClearActiveDoor(this);
            if (student != null) GameManager.Instance.OnDecisionMade(student, markPresent);
        }
    }

    /// <summary>Smoothly rotates the door leaf to a target rotation over "duration" seconds.</summary>
    private IEnumerator RotateDoor(Quaternion target, float duration, bool smooth)
    {
        if (hinge == null) yield break;
        Quaternion start = hinge.localRotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duration);
            float eased = smooth ? Mathf.SmoothStep(0f, 1f, t) : t * t; // slam speeds up
            hinge.localRotation = Quaternion.Slerp(start, target, eased);
            yield return null; // wait one frame
        }
        hinge.localRotation = target;
    }
}
