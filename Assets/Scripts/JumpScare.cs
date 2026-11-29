using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Controls the Demon monster.
///
///  StartChase(): THE DEMON IS RELEASED.
///     The corridor turns red, the Demon crawls out at the far end and hunts you.
///     Reach the Warden's Room -> the door slams, it pounds on the door, then leaves (onEscaped).
///     Get caught -> face-to-face jump scare (onCaught).
///
///  Play(): instant jump scare right in front of the camera (used when there's no escape).
/// </summary>
public class JumpScare : MonoBehaviour
{
    public static JumpScare Instance { get; private set; }

    // Animator state names (must match the Monster controller made by the builder)
    private const string StateIdle = "Idle";
    private const string StateEmerge = "Emerge";
    private const string StateRun = "Run";
    private const string StateBang = "Bang";
    private const string StateAttack = "Attack";

    [Header("References (set by the builder)")]
    [SerializeField] private GameObject monster;
    [SerializeField] private Transform chaseStartPoint;   // far end of the corridor
    [SerializeField] private Light monsterLight;          // red light that follows the Demon so you can always see it

    [Header("Chase")]
    [SerializeField] private float emergeTime = 1.8f;      // head start while it crawls out
    [SerializeField] private float startSpeed = 3.1f;      // a bit slower than your sprint (3.8)...
    [SerializeField] private float maxSpeed = 4.6f;        // ...but it keeps speeding up, so don't hesitate!
    [SerializeField] private float speedGainPerSecond = 0.12f;
    [SerializeField] private float catchDistance = 1.3f;
    [SerializeField] private int doorBangs = 4;

    [Header("Jump scare")]
    [SerializeField] private float distanceFromCamera = 1.05f;
    [SerializeField] private float jumpScareDuration = 1.8f;

    private Animator monsterAnimator;
    private Renderer[] bodyRenderers;
    private bool busy;

    public bool IsBusy => busy;

    private void Awake()
    {
        Instance = this;
        if (monster != null)
        {
            monsterAnimator = monster.GetComponentInChildren<Animator>();
            // Only the Demon's body meshes count (the builder already switched off its throwing "Ball").
            bodyRenderers = monster.GetComponentsInChildren<Renderer>(false);
            monster.SetActive(false);
        }
        if (monsterLight != null) monsterLight.enabled = false;
    }

    // ================================================================== CHASE

    public void StartChase(Action onCaught, Action onEscaped)
    {
        if (busy) return;
        busy = true;
        StartCoroutine(ChaseRoutine(onCaught, onEscaped));
    }

    private IEnumerator ChaseRoutine(Action onCaught, Action onEscaped)
    {
        PlayerController player = PlayerController.Instance;
        if (monster == null || player == null)
        {
            yield return JumpScareRoutine(onCaught);
            yield break;
        }

        // 1) Warning: lights die, a roar, big red text.
        FlickerLight.FlickerAll(2.5f);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayDemonRoar(); // deep roar, full volume
        if (UIManager.Instance != null) UIManager.Instance.ShowAlert("IT'S COMING.  RUN TO THE WARDEN'S ROOM!", 5f);
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.6f);
        yield return new WaitForSeconds(0.6f);

        // 2) The Demon crawls out at the far end of the corridor.
        Vector3 start = chaseStartPoint != null ? chaseStartPoint.position : player.transform.position + player.transform.forward * 20f;
        monster.transform.position = start;
        FaceTowards(player.transform.position);
        monster.SetActive(true);
        PlayState(StateEmerge);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayDemonGrowl(start);

        float t = 0f;
        while (t < emergeTime)
        {
            t += Time.deltaTime;
            FaceTowards(player.transform.position);
            UpdateMonsterLight();
            if (WardenRoom.Instance != null && WardenRoom.Instance.IsPlayerHidden) break;
            yield return null;
        }

        // 3) It runs at you, getting faster every second.
        PlayState(StateRun);
        float speed = startSpeed;
        float stepTimer = 0f;
        float growlTimer = UnityEngine.Random.Range(1.5f, 2.5f);
        while (true)
        {
            // Made it to the Warden's Room?
            if (WardenRoom.Instance != null && WardenRoom.Instance.IsPlayerHidden)
            {
                yield return PoundOnDoorRoutine();
                Hide();
                busy = false;
                onEscaped?.Invoke();
                yield break;
            }

            Vector3 target = player.transform.position;
            Vector3 toTarget = target - monster.transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance <= catchDistance) break; // caught!

            speed = Mathf.Min(maxSpeed, speed + speedGainPerSecond * Time.deltaTime);
            monster.transform.position += toTarget.normalized * speed * Time.deltaTime;
            FaceTowards(target);
            UpdateMonsterLight();

            // Growls every couple of seconds (3D - louder as it gets closer).
            growlTimer -= Time.deltaTime;
            if (growlTimer <= 0f)
            {
                growlTimer = UnityEngine.Random.Range(1.8f, 3.2f);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayDemonGrowl(monster.transform.position);
            }

            // Heavy footsteps that shake the camera more the closer it gets.
            stepTimer -= Time.deltaTime;
            if (stepTimer <= 0f)
            {
                stepTimer = 0.32f;
                if (AudioManager.Instance != null) AudioManager.Instance.PlayFootstep(monster.transform.position, 1f);
                float closeness = Mathf.Clamp01(1f - distance / 20f);
                if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.05f + closeness * 0.2f);
            }
            yield return null;
        }

        // 4) Caught.
        yield return JumpScareRoutine(onCaught);
    }

    /// <summary>The player hid. The Demon reaches the door and pounds on it, then gives up.</summary>
    private IEnumerator PoundOnDoorRoutine()
    {
        WardenRoom room = WardenRoom.Instance;
        Vector3 door = room.DemonWaitPosition;

        // Run up to the door (fast - it's angry).
        PlayState(StateRun);
        float safety = 8f;
        while (safety > 0f)
        {
            safety -= Time.deltaTime;
            Vector3 to = door - monster.transform.position;
            to.y = 0f;
            if (to.magnitude < 0.2f) break;
            monster.transform.position += to.normalized * Mathf.Min(maxSpeed + 1f, to.magnitude / Time.deltaTime) * Time.deltaTime;
            FaceTowards(door);
            UpdateMonsterLight();
            yield return null;
        }
        FaceTowards(room.DoorPosition);

        // Pound, pound, pound...
        for (int i = 0; i < doorBangs; i++)
        {
            PlayState(StateBang);
            yield return new WaitForSeconds(0.35f);
            room.Bang();
            yield return new WaitForSeconds(UnityEngine.Random.Range(0.5f, 0.9f));
        }

        // ...silence.
        PlayState(StateIdle);
        yield return new WaitForSeconds(1.2f);
        FlickerLight.FlickerAll(0.6f);
        yield return new WaitForSeconds(0.3f);
        Hide();
        yield return new WaitForSeconds(1.5f);
        room.Open();
    }

    // ================================================================== JUMP SCARE

    public void Play(Action onFinished)
    {
        if (busy) return;
        busy = true;
        StartCoroutine(JumpScareRoutine(onFinished));
    }

    private IEnumerator JumpScareRoutine(Action onFinished)
    {
        PlayerController player = PlayerController.Instance;
        Camera cam = player != null ? player.PlayerCamera : Camera.main;
        if (player != null)
        {
            player.ControlsEnabled = false;
            player.LookStraightAhead();
            player.FovOffset = -12f; // zoom in on its face
        }

        if (monster != null && cam != null)
        {
            Vector3 forward = cam.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();

            monster.SetActive(true);
            monster.transform.rotation = Quaternion.LookRotation(-forward);
            PlayState(StateAttack);

            // Place it using its REAL body size, so the face ends up right at eye level.
            monster.transform.position = cam.transform.position + forward * distanceFromCamera;
            Bounds body = BodyBounds();
            Vector3 wantedCentre = cam.transform.position + forward * distanceFromCamera;
            monster.transform.position += new Vector3(wantedCentre.x - body.center.x,
                                                      (cam.transform.position.y + 0.2f) - body.max.y,
                                                      wantedCentre.z - body.center.z);

            if (monsterLight != null)
            {
                monsterLight.enabled = true;
                monsterLight.intensity = 6f;
                monsterLight.range = 4f;
                monsterLight.transform.position = cam.transform.position + forward * 0.45f + Vector3.down * 0.25f;
            }
        }

        if (AudioManager.Instance != null) AudioManager.Instance.PlayScream();
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(1f);
        if (UIManager.Instance != null) UIManager.Instance.Flash(new Color(0.45f, 0f, 0f, 0.55f), 0.35f);

        float t = 0f;
        while (t < jumpScareDuration)
        {
            t += Time.deltaTime;
            if (CameraShake.Instance != null) CameraShake.Instance.Shake(Time.deltaTime * 2.5f);
            yield return null;
        }

        // Hard cut to black - much scarier than a slow fade.
        if (UIManager.Instance != null) yield return UIManager.Instance.FadeToBlack(0.05f);
        Hide();
        busy = false;
        onFinished?.Invoke();
    }

    // ================================================================== helpers

    private void Hide()
    {
        if (monster != null) monster.SetActive(false);
        if (monsterLight != null) monsterLight.enabled = false;
    }

    private void FaceTowards(Vector3 point)
    {
        Vector3 look = point - monster.transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.001f) monster.transform.rotation = Quaternion.LookRotation(look.normalized);
    }

    /// <summary>A red light hovering in front of the Demon so it's visible even in total darkness.</summary>
    private void UpdateMonsterLight()
    {
        if (monsterLight == null || monster == null) return;
        monsterLight.enabled = true;
        monsterLight.intensity = 4f;
        monsterLight.range = 5f;
        monsterLight.transform.position = monster.transform.position + monster.transform.forward * 1.2f + Vector3.up * 1.8f;
    }

    private Bounds BodyBounds()
    {
        Bounds b = new Bounds(monster.transform.position, Vector3.zero);
        bool first = true;
        if (bodyRenderers == null) return b;
        foreach (Renderer r in bodyRenderers)
        {
            if (r == null || !r.enabled) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    private void PlayState(string stateName)
    {
        if (monsterAnimator == null || monsterAnimator.runtimeAnimatorController == null) return;
        monsterAnimator.speed = 1f;
        monsterAnimator.Play(stateName, 0, 0f);
    }
}
