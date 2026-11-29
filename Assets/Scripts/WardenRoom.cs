using System.Collections;
using UnityEngine;

/// <summary>
/// The Warden's Office at the start of the corridor - your ONE safe place.
///
/// When the Demon is released, run in here. As soon as you are inside, the door
/// slams shut behind you. The Demon pounds on it... and then it goes quiet.
/// The door stays open the rest of the time, so you can walk in and out.
/// </summary>
public class WardenRoom : MonoBehaviour
{
    public static WardenRoom Instance { get; private set; }

    [SerializeField] private Transform hinge;            // the door leaf turns around this
    [SerializeField] private Collider doorBlocker;       // solid when the door is shut
    [SerializeField] private Transform demonWaitPoint;   // where the Demon stands outside the door
    [SerializeField] private Light roomLight;            // warm desk light inside (flickers when the Demon bangs)
    [SerializeField] private float openAngle = -100f;
    [SerializeField] private float insideDepth = 0.6f;   // how far past the doorway counts as "inside"

    private Quaternion closedRotation;

    /// <summary>True once the player made it inside during a chase and the door slammed.</summary>
    public bool IsPlayerHidden { get; private set; }

    public Vector3 DemonWaitPosition => demonWaitPoint != null ? demonWaitPoint.position : transform.position - transform.forward * 1.3f;
    public Vector3 DoorPosition => transform.position;

    private void Awake()
    {
        Instance = this;
        if (hinge != null)
        {
            closedRotation = hinge.localRotation;
            hinge.localRotation = Quaternion.Euler(0f, openAngle, 0f) * closedRotation; // start OPEN
        }
        if (doorBlocker != null) doorBlocker.enabled = false;
    }

    /// <summary>Is the player standing inside the office? (Works no matter how the room is rotated.)</summary>
    public bool IsPlayerInside()
    {
        PlayerController player = PlayerController.Instance;
        if (player == null) return false;
        // Convert the player's position into the room's own coordinates: +Z points into the room.
        Vector3 local = transform.InverseTransformPoint(player.transform.position);
        return local.z > insideDepth && Mathf.Abs(local.x) < 1.6f;
    }

    private void Update()
    {
        bool chasing = GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Chase;
        if (chasing && !IsPlayerHidden && IsPlayerInside())
        {
            IsPlayerHidden = true;
            StartCoroutine(Slam());
        }
    }

    private IEnumerator Slam()
    {
        if (doorBlocker != null) doorBlocker.enabled = true;
        yield return Rotate(closedRotation, 0.15f);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayDoorSlam(transform.position);
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.5f);
        if (UIManager.Instance != null) UIManager.Instance.ShowAlert("Stay quiet...", 2.5f);
    }

    /// <summary>The Demon hits the door: it jolts, the room shakes.</summary>
    public void Bang()
    {
        if (hinge != null) StartCoroutine(Jolt());
        if (AudioManager.Instance != null) AudioManager.Instance.PlayDoorSlam(transform.position);
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.45f);
        FlickerLight.FlickerAll(0.3f);
        if (roomLight != null) StartCoroutine(FlickerRoomLight());
    }

    /// <summary>The desk light stutters every time the door is hit.</summary>
    private IEnumerator FlickerRoomLight()
    {
        float normal = roomLight.intensity;
        for (int i = 0; i < 4; i++)
        {
            roomLight.intensity = normal * Random.Range(0f, 0.3f);
            yield return new WaitForSeconds(Random.Range(0.03f, 0.08f));
            roomLight.intensity = normal;
            yield return new WaitForSeconds(Random.Range(0.03f, 0.1f));
        }
    }

    private IEnumerator Jolt()
    {
        Quaternion pushed = Quaternion.Euler(0f, -4f, 0f) * closedRotation;
        yield return Rotate(pushed, 0.05f);
        yield return Rotate(closedRotation, 0.12f);
    }

    /// <summary>The danger has passed - open up again.</summary>
    public void Open()
    {
        IsPlayerHidden = false;
        if (doorBlocker != null) doorBlocker.enabled = false;
        StartCoroutine(Rotate(Quaternion.Euler(0f, openAngle, 0f) * closedRotation, 1.5f));
    }

    private IEnumerator Rotate(Quaternion target, float duration)
    {
        if (hinge == null) yield break;
        Quaternion start = hinge.localRotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duration);
            hinge.localRotation = Quaternion.Slerp(start, target, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        hinge.localRotation = target;
    }
}
