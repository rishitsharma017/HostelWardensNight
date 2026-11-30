using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Controls the Demon monster.
///
///  StartChase(): THE DEMON IS RELEASED.
///     The corridor turns red, the Demon crawls out at the far end and hunts you.
///     Reach the Warden's Room -> the door slams. The Demon hits it 4 times and BREAKS IT.
///        Under the bed?  It walks around the room, stops right next to you... and leaves (onEscaped).
///        Not hiding?     It sees you (onCaught).
///     Caught in the corridor -> the death scene (onCaught).
///
///  PlayDeath(): THE DEATH SCENE, used for every way of dying:
///     4:00 AM, a second Demon release, caught in the corridor, found in the Warden's Room.
///       From behind (it wasn't there yet): the lights die one by one, silence, something breathes
///       behind you, you turn around slowly... it's standing there. The torch dies. Then it's in your face.
///       Face to face (it's already next to you): time slows down as it lunges.
///     Both end the same way: the hit, you collapse to the floor, it stands over you, the heartbeat stops.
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
    private const string StateWalk = "Walk";
    private const string StateSearch = "Search";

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

    [Header("Breaking into the Warden's Room")]
    [SerializeField] private int doorHits = 4;             // the last hit breaks the door
    [SerializeField] private float timeBetweenHits = 1.25f;
    [SerializeField] private float searchWalkSpeed = 1.1f;

    [Header("Jump scare")]
    [SerializeField] private float distanceFromCamera = 1.05f;

    private Animator monsterAnimator;
    private Renderer[] bodyRenderers;
    private bool busy;

    public bool IsBusy => busy;

    private void Awake()
    {
        Instance = this;
        FlickerLight.Blackout = false;   // a fresh scene always starts with the lights working
        if (monster != null)
        {
            monsterAnimator = monster.GetComponentInChildren<Animator>();
            // Only the Demon's body meshes count (the builder already switched off its throwing "Ball").
            bodyRenderers = monster.GetComponentsInChildren<Renderer>(false);
            monster.SetActive(false);
        }
        if (monsterLight != null) monsterLight.enabled = false;
    }

    private void OnDestroy()
    {
        // Leaving the scene (restart / menu): undo the death scene's global changes.
        FlickerLight.Blackout = false;
        Time.timeScale = 1f;
    }

    // ================================================================== CHASE

    /// <summary>onCaught gets the reason for the end screen.</summary>
    public void StartChase(Action<string> onCaught, Action onEscaped)
    {
        if (busy) return;
        busy = true;
        StartCoroutine(ChaseRoutine(onCaught, onEscaped));
    }

    private IEnumerator ChaseRoutine(Action<string> onCaught, Action onEscaped)
    {
        PlayerController player = PlayerController.Instance;
        if (monster == null || player == null)
        {
            busy = false;
            onCaught?.Invoke("It caught you before you reached the Warden's Room.");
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
            // Made it to the Warden's Room? Then it comes for the door.
            if (WardenRoom.Instance != null && WardenRoom.Instance.IsPlayerHidden)
            {
                yield return BreakInRoutine(onCaught, onEscaped);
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

        // 4) Caught in the corridor.
        yield return DeathRoutine(null, false, true, () => onCaught?.Invoke("It caught you before you reached the Warden's Room."));
    }

    // ================================================================== BREAK-IN

    /// <summary>
    /// The player made it into the Warden's Room. The Demon hits the door 4 times (the 4th breaks it),
    /// then walks in. Under the bed = it searches and leaves. Standing in the room = it found you.
    /// </summary>
    private IEnumerator BreakInRoutine(Action<string> onCaught, Action onEscaped)
    {
        WardenRoom room = WardenRoom.Instance;
        PlayerController player = PlayerController.Instance;
        room.HidingAllowed = true;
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

        // Hit... hit... hit... CRASH.
        for (int hit = 1; hit <= doorHits; hit++)
        {
            PlayState(StateBang);
            yield return new WaitForSeconds(0.35f);
            if (hit < doorHits)
            {
                room.Bang(hit, doorHits);
                if (hit == 1 && !player.IsHiding && !player.IsCrawling && UIManager.Instance != null)
                    UIManager.Instance.ShowAlert("GET UNDER THE BED!", 2.5f);
                if (hit == doorHits - 1 && AudioManager.Instance != null) AudioManager.Instance.PlayDemonGrowl(monster.transform.position);
                yield return new WaitForSeconds(timeBetweenHits + UnityEngine.Random.Range(-0.15f, 0.2f));
            }
            else
            {
                room.BreakOpen();
            }
        }

        // It stands in the broken doorway for a moment, breathing.
        PlayState(StateIdle);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayDemonGrowl(monster.transform.position);
        yield return new WaitForSeconds(1.1f);

        // It steps inside... (last chance to finish crawling under the bed)
        yield return WalkTo(room.InsidePoint(0f, 1.4f), searchWalkSpeed, StateWalk, player);

        bool hidden = player.IsHiding || player.IsCrawling;
        room.HidingAllowed = false; // too late to crawl in now
        if (!hidden)
        {
            // It sees you standing there.
            yield return LungeAtPlayerRoutine(player);
            yield return DeathRoutine(null, false, true,
                () => onCaught?.Invoke("It broke the door down and found you standing there. You should have hidden under the bed."));
            yield break;
        }
        while (player.IsCrawling) yield return null; // let him finish getting under

        // ---- The search. You can only watch its feet. ----
        yield return WalkTo(room.InsidePoint(-0.45f, 2.7f), searchWalkSpeed, StateWalk, player);
        PlayState(StateSearch);
        yield return new WaitForSeconds(2.2f);

        // It stops RIGHT next to the bed. Sniffing. Don't move.
        yield return WalkTo(room.InsidePoint(-0.05f, 3.5f), searchWalkSpeed * 0.8f, StateWalk, player);
        FaceTowards(player.transform.position);
        PlayState(StateIdle);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayWhisper(monster.transform.position);
        yield return new WaitForSeconds(1.2f);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayDemonGrowl(monster.transform.position);
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.25f);
        FlickerLight.FlickerAll(0.5f);
        yield return new WaitForSeconds(2.2f);

        // ...it turns away. Wanders to the back of the room.
        yield return WalkTo(room.InsidePoint(0.1f, 4.9f), searchWalkSpeed, StateWalk, player);
        PlayState(StateSearch);
        yield return new WaitForSeconds(1.6f);

        // And leaves.
        yield return WalkTo(room.InsidePoint(-0.2f, 1.2f), searchWalkSpeed, StateWalk, player);
        yield return WalkTo(room.InsidePoint(0f, -2f), searchWalkSpeed * 1.3f, StateWalk, player);
        FlickerLight.FlickerAll(0.6f);
        yield return new WaitForSeconds(0.3f);
        Hide();

        // Silence. Wait a moment before crawling out.
        yield return new WaitForSeconds(2.2f);
        if (UIManager.Instance != null) UIManager.Instance.ShowSubtitle("(The footsteps fade away down the corridor.)", 3f);
        yield return new WaitForSeconds(1.2f);
        player.StopHiding();
        while (player.IsCrawling || player.IsHiding) yield return null;

        room.Open();
        busy = false;
        onEscaped?.Invoke();
    }

    /// <summary>Walks the Demon to a point (turning smoothly), with heavy footsteps.</summary>
    private IEnumerator WalkTo(Vector3 target, float speed, string state, PlayerController player)
    {
        PlayState(state);
        float stepTimer = 0.2f;
        float safety = 10f;
        while (safety > 0f)
        {
            safety -= Time.deltaTime;
            Vector3 to = target - monster.transform.position;
            to.y = 0f;
            if (to.magnitude < 0.08f) break;
            monster.transform.position += to.normalized * Mathf.Min(speed * Time.deltaTime, to.magnitude);
            Quaternion look = Quaternion.LookRotation(to.normalized);
            monster.transform.rotation = Quaternion.Slerp(monster.transform.rotation, look, 1f - Mathf.Exp(-6f * Time.deltaTime));
            UpdateMonsterLight();

            stepTimer -= Time.deltaTime;
            if (stepTimer <= 0f)
            {
                stepTimer = 0.6f;
                if (AudioManager.Instance != null) AudioManager.Instance.PlayFootstep(monster.transform.position, 1f);
                float distance = player != null ? Vector3.Distance(player.transform.position, monster.transform.position) : 10f;
                if (CameraShake.Instance != null) CameraShake.Instance.Shake(Mathf.Clamp01(1f - distance / 4f) * 0.18f);
            }
            yield return null;
        }
    }

    /// <summary>It spotted you: a roar, then it charges until it's on top of you.</summary>
    private IEnumerator LungeAtPlayerRoutine(PlayerController player)
    {
        FaceTowards(player.transform.position);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayDemonGrowl(monster.transform.position);
        PlayState(StateRun);
        float safety = 8f; // even if you run out through the broken door, it follows
        while (safety > 0f)
        {
            safety -= Time.deltaTime;
            Vector3 to = player.transform.position - monster.transform.position;
            to.y = 0f;
            if (to.magnitude <= 1.6f) break;
            monster.transform.position += to.normalized * maxSpeed * Time.deltaTime;
            FaceTowards(player.transform.position);
            UpdateMonsterLight();
            yield return null;
        }
    }

    // ================================================================== THE DEATH SCENE

    /// <summary>
    /// Plays the death scene (the Demon comes out of the dark behind you).
    /// title = big text at the start (e.g. "4:00 AM"), chime = toll the clock bell first.
    /// </summary>
    public void PlayDeath(string title, bool chime, Action onFinished)
    {
        if (busy) return;
        busy = true;
        StartCoroutine(DeathRoutine(title, chime, false, onFinished));
    }

    /// <summary>Old name, kept so nothing breaks: the same death scene with no title.</summary>
    public void Play(Action onFinished) { PlayDeath(null, false, onFinished); }

    private IEnumerator DeathRoutine(string title, bool chime, bool faceToFace, Action onFinished)
    {
        busy = true;
        PlayerController player = PlayerController.Instance;
        if (GameManager.Instance != null) GameManager.Instance.BeginDeathScene();
        if (player == null || monster == null || player.PlayerCamera == null || player.CameraPivot == null)
        {
            if (UIManager.Instance != null) yield return UIManager.Instance.FadeToBlack(0.3f);
            Finish(onFinished);
            yield break;
        }

        Camera cam = player.PlayerCamera;
        Transform pivot = player.CameraPivot;
        Flashlight torch = player.Torch;
        HorrorEffects fx = HorrorEffects.Instance;
        AudioManager audioM = AudioManager.Instance;
        UIManager ui = UIManager.Instance;

        player.ControlsEnabled = false;
        player.CinematicControl = true;
        if (fx != null) { fx.CinematicActive = true; fx.CinematicAmount = 0f; }
        if (ui != null) { ui.SetHudVisible(false); ui.SetLetterbox(true, 0.9f); }
        float baseFov = cam.fieldOfView;

        if (!faceToFace)
        {
            // ---------------- 1. Everything goes quiet and dark ----------------
            if (chime && audioM != null) audioM.PlayClockChime();
            if (!string.IsNullOrEmpty(title) && ui != null) ui.ShowAlert(title, 3.5f);
            if (audioM != null)
            {
                audioM.FadeAmbience(0f, 2.5f);
                audioM.SetHeartbeat(true, 1f, false);
                audioM.SetHeartbeatPitch(1f, 0.9f);
            }
            if (torch != null && torch.BatteryPercent > 0f) torch.SetOn(true, false); // it'll want you to see it
            yield return LevelCamera(pivot, 0.8f);
            yield return new WaitForSecondsRealtime(chime ? 1.2f : 0.5f);

            // The lights die one after another...
            FlickerLight.FlickerAll(1.3f);
            if (audioM != null) audioM.PlayLightFlicker(player.transform.position + player.transform.forward * 3f);
            yield return FlickerTorch(torch, 1.2f, 0.35f);
            FlickerLight.Blackout = true;
            KillOtherLights();
            if (audioM != null) audioM.PlayDeathDrone();
            if (fx != null) StartCoroutine(RampCinematic(fx, 0.35f, 2f));
            yield return new WaitForSecondsRealtime(1.4f);

            // ---------------- 2. Something breathes behind you ----------------
            Vector3 behind = SpotBehind(player);
            if (audioM != null)
            {
                audioM.PlayDemonGrowl(behind);
                audioM.PlayWhisper(behind);
                audioM.SetHeartbeatPitch(1.35f, 1f); // your heart races
            }
            yield return new WaitForSecondsRealtime(1.1f);

            // It's already standing there, lit from below by a dim red glow.
            monster.SetActive(true);
            monster.transform.position = behind;
            FaceTowards(player.transform.position);
            PlayState(StateIdle);
            Vector3 toPlayer = player.transform.position - behind;
            toPlayer.y = 0f;
            toPlayer.Normalize();
            if (monsterLight != null)
            {
                monsterLight.enabled = true;
                monsterLight.range = 3.5f;
                monsterLight.intensity = 0f;
                monsterLight.transform.position = behind + toPlayer * 0.7f + Vector3.up * 0.35f; // under-lighting = creepier
            }

            // ---------------- 3. You turn around... slowly ----------------
            Vector3 head = MonsterHeadPosition();
            yield return TurnTowards(player, pivot, head, 2.4f, true);

            // ---------------- 4. Hold. It's looking at you. ----------------
            if (audioM != null) audioM.PlayDemonGrowl(monster.transform.position);
            float hold = 0f;
            while (hold < 1.6f)
            {
                hold += Time.unscaledDeltaTime;
                cam.fieldOfView = Mathf.Lerp(baseFov, baseFov - 16f, Mathf.SmoothStep(0f, 1f, hold / 1.6f)); // slow push in
                pivot.localRotation = Quaternion.Slerp(pivot.localRotation, LookPitch(player, pivot, MonsterHeadPosition()), Time.unscaledDeltaTime * 3f);
                yield return null;
            }

            // ---------------- 5. The torch dies. Total darkness. Your heart stops. ----------------
            yield return FlickerTorch(torch, 0.5f, 0f);
            if (torch != null) torch.CinematicMultiplier = 0f;
            if (audioM != null) { audioM.PlayFlashlightClick(); audioM.SetHeartbeat(false); }
            if (monsterLight != null) monsterLight.enabled = false;
            if (ui != null) ui.SetFade(0.92f);
            yield return new WaitForSecondsRealtime(0.9f);
        }
        else
        {
            // ---------------- FACE TO FACE: time slows as it comes for you ----------------
            if (audioM != null)
            {
                audioM.FadeAmbience(0f, 0.8f);
                audioM.PlayDemonRoarSlow();
                audioM.SetHeartbeat(true, 1f, false);
                audioM.SetHeartbeatPitch(0.6f, 1f);
            }
            if (fx != null) StartCoroutine(RampCinematic(fx, 0.4f, 0.6f));
            Time.timeScale = 0.25f;                      // slow motion
            PlayState(StateAttack);
            if (monsterAnimator != null) monsterAnimator.speed = 1f;
            float t = 0f;
            while (t < 1.4f)
            {
                t += Time.unscaledDeltaTime;
                Vector3 h = MonsterHeadPosition();
                // Whip round to face it, and zoom in.
                Quaternion yaw = YawTowards(player, h);
                player.transform.rotation = Quaternion.Slerp(player.transform.rotation, yaw, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
                pivot.localRotation = Quaternion.Slerp(pivot.localRotation, LookPitch(player, pivot, h), 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
                cam.fieldOfView = Mathf.Lerp(baseFov, baseFov - 14f, t / 1.4f);
                if (monsterLight != null)
                {
                    monsterLight.enabled = true;
                    monsterLight.intensity = 3f;
                    monsterLight.range = 4f;
                    monsterLight.transform.position = Vector3.Lerp(player.transform.position, monster.transform.position, 0.5f) + Vector3.up * 0.4f;
                }
                yield return null;
            }
            Time.timeScale = 1f;
            FlickerLight.Blackout = true;
            KillOtherLights();
            if (torch != null) torch.CinematicMultiplier = 0f;
            if (monsterLight != null) monsterLight.enabled = false;
            if (audioM != null) audioM.SetHeartbeat(false);
            if (ui != null) ui.SetFade(1f);
            yield return new WaitForSecondsRealtime(0.45f);
        }

        // ---------------- 6. THE HIT: it's in your face ----------------
        if (ui != null) ui.SetFade(0f);
        pivot.localRotation = Quaternion.identity;
        cam.fieldOfView = baseFov - 8f;
        PlaceInFace(cam);
        if (audioM != null) audioM.PlayScream();
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(1f);
        if (ui != null) ui.Flash(new Color(0.5f, 0f, 0f, 0.6f), 0.45f);
        if (fx != null) { fx.Pulse(1f); fx.CinematicAmount = 0.5f; }
        float s = 0f;
        while (s < 0.95f)
        {
            s += Time.unscaledDeltaTime;
            if (CameraShake.Instance != null) CameraShake.Instance.Shake(Time.unscaledDeltaTime * 3f);
            cam.fieldOfView = Mathf.Lerp(baseFov - 8f, baseFov - 20f, s / 0.95f); // it fills the screen
            yield return null;
        }

        // ---------------- 7. It knocks you flat on your back ----------------
        Time.timeScale = 0.35f;
        Vector3 fallFrom = pivot.localPosition;
        Quaternion fallRotFrom = pivot.localRotation;
        Quaternion fallRotTo = Quaternion.Euler(-62f, 0f, 14f);   // on your back, looking up
        float f = 0f;
        while (f < 1f)
        {
            f += Time.unscaledDeltaTime / 0.6f;
            float k = f * f;                                          // speeds up as you fall
            pivot.localPosition = Vector3.Lerp(fallFrom, new Vector3(0f, 0.22f, 0f), k);
            pivot.localRotation = Quaternion.Slerp(fallRotFrom, fallRotTo, Mathf.SmoothStep(0f, 1f, f));
            cam.fieldOfView = Mathf.Lerp(baseFov - 20f, baseFov + 6f, f);
            yield return null;
        }
        Time.timeScale = 1f;
        if (audioM != null) { audioM.PlayBodyFall(); audioM.PlayBoneCrunch(); }
        if (ui != null) { ui.Flash(new Color(0.4f, 0f, 0f, 0.8f), 0.5f); ui.AddBloodSplat(1.2f); }

        // ---------------- 8. It's ON TOP of you, ripping you apart ----------------
        yield return MaulRoutine(player, pivot, cam, baseFov, fallRotTo, fx, audioM, ui);

        // ---------------- 9. One last roar in your face... then nothing ----------------
        Vector3 face = pivot.position + pivot.forward * 0.55f;
        PlayState(StateAttack);
        monster.transform.position += (face - MonsterHeadPosition()) * 0.85f;   // it lunges down at your face
        if (monsterLight != null) { monsterLight.intensity = 7f; monsterLight.transform.position = pivot.position + pivot.forward * 0.3f; }
        if (audioM != null) { audioM.PlayScream(); audioM.PlayFleshTear(); }
        if (CameraShake.Instance != null) { CameraShake.Instance.Multiplier = 2.5f; CameraShake.Instance.Shake(1f); }
        if (ui != null) { ui.Flash(new Color(0.6f, 0f, 0f, 0.9f), 0.25f); ui.AddBloodSplat(1.6f); }
        cam.fieldOfView = baseFov - 10f;
        yield return new WaitForSecondsRealtime(0.55f);

        // Hard cut to black. Total silence... one last heartbeat... nothing.
        if (ui != null) ui.SetFade(1f);
        if (CameraShake.Instance != null) CameraShake.Instance.Multiplier = 1f;
        if (audioM != null) audioM.SetHeartbeat(false);
        yield return new WaitForSecondsRealtime(1.3f);
        if (audioM != null) { audioM.SetHeartbeat(true, 1f, false); audioM.SetHeartbeatPitch(0.45f, 0.7f); }
        yield return new WaitForSecondsRealtime(1.1f);
        if (audioM != null) audioM.SetHeartbeat(false);
        yield return new WaitForSecondsRealtime(1.2f);

        Hide();
        if (ui != null) ui.SetLetterbox(false, 0.01f);
        Finish(onFinished);
    }

    private void Finish(Action onFinished)
    {
        Time.timeScale = 1f;
        if (HorrorEffects.Instance != null) HorrorEffects.Instance.CinematicActive = false;
        busy = false;
        onFinished?.Invoke();
    }

    /// <summary>
    /// The Demon crouches over you and tears into you: blow after blow, faster and faster.
    /// Every blow: the camera is knocked sideways, the whole screen shakes, red flash, more blood.
    /// </summary>
    private IEnumerator MaulRoutine(PlayerController player, Transform pivot, Camera cam, float baseFov,
                                    Quaternion lyingRotation, HorrorEffects fx, AudioManager audioM, UIManager ui)
    {
        // Put it right on top of you: standing over your chest, hunched down so it fills the view.
        Vector3 forward = player.transform.forward;
        forward.y = 0f;
        forward.Normalize();
        Vector3 over = player.transform.position + forward * 0.55f;
        over.y = player.transform.position.y - 0.75f;    // sunk down = hunched over you
        monster.transform.position = over;
        monster.transform.rotation = Quaternion.LookRotation(-forward);
        if (monsterLight != null)
        {
            monsterLight.enabled = true;
            monsterLight.range = 3.5f;
            monsterLight.intensity = 3.5f;
        }
        if (CameraShake.Instance != null) CameraShake.Instance.Multiplier = 2.2f;
        if (fx != null) fx.CinematicAmount = 0.6f;
        if (audioM != null) audioM.PlayDemonRoarSlow();

        string[] strikes = { StateAttack, StateBang, StateAttack, StateBang };
        int blows = 9;
        Quaternion kick = Quaternion.identity;
        for (int i = 0; i < blows; i++)
        {
            float progress = (float)i / (blows - 1);
            PlayState(strikes[i % strikes.Length]);
            if (monsterAnimator != null) monsterAnimator.speed = Mathf.Lerp(1.3f, 2.2f, progress); // frenzied

            // THE BLOW
            if (audioM != null)
            {
                audioM.PlayFleshTear();
                if (i % 3 == 2) audioM.PlayBoneCrunch();
                if (i % 2 == 0) audioM.PlayShriek();
            }
            if (CameraShake.Instance != null) CameraShake.Instance.Shake(1f);
            if (fx != null) fx.Pulse(0.8f);
            if (ui != null)
            {
                ui.Flash(new Color(0.55f, 0f, 0f, Mathf.Lerp(0.55f, 0.85f, progress)), 0.3f);
                ui.AddBloodSplat(Mathf.Lerp(0.8f, 1.5f, progress));
            }
            // Your head is knocked to one side.
            float side = (i % 2 == 0 ? 1f : -1f) * UnityEngine.Random.Range(10f, 22f);
            kick = Quaternion.Euler(UnityEngine.Random.Range(-8f, 10f), side, side * 0.8f);
            cam.fieldOfView = baseFov - UnityEngine.Random.Range(4f, 14f);
            if (monsterLight != null) monsterLight.intensity = 6f;

            // Recover a little before the next blow (less and less time between them).
            float gap = Mathf.Lerp(0.55f, 0.22f, progress) + UnityEngine.Random.Range(-0.05f, 0.05f);
            float t = 0f;
            while (t < gap)
            {
                t += Time.unscaledDeltaTime;
                kick = Quaternion.Slerp(kick, Quaternion.identity, Time.unscaledDeltaTime * 7f);
                pivot.localRotation = lyingRotation * kick;
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, baseFov + 4f, Time.unscaledDeltaTime * 6f);
                // Its face, lit from right in front, flickering red.
                if (monsterLight != null)
                {
                    monsterLight.intensity = Mathf.Lerp(monsterLight.intensity, 2.5f + UnityEngine.Random.value * 1.5f, Time.unscaledDeltaTime * 10f);
                    monsterLight.transform.position = pivot.position + pivot.forward * 0.6f + Vector3.up * 0.2f;
                }
                if (CameraShake.Instance != null) CameraShake.Instance.Shake(Time.unscaledDeltaTime * 2f); // never stops shaking
                yield return null;
            }
        }
        if (monsterAnimator != null) monsterAnimator.speed = 1f;
        if (fx != null) fx.CinematicAmount = 0.9f;
    }

    // ================================================================== death-scene helpers

    /// <summary>A free spot behind the player (not inside a wall) where the Demon can stand.</summary>
    private static Vector3 SpotBehind(PlayerController player)
    {
        Vector3 back = -player.transform.forward;
        back.y = 0f;
        back.Normalize();
        float distance = 2.6f;
        Vector3 chest = player.transform.position + Vector3.up * 1.2f;
        if (Physics.Raycast(chest, back, out RaycastHit hit, 3.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            distance = Mathf.Clamp(hit.distance - 0.8f, 1.3f, 2.6f);
        Vector3 spot = player.transform.position + back * distance;
        spot.y = player.transform.position.y;
        return spot;
    }

    /// <summary>Switches off every light that isn't a FlickerLight (those obey Blackout), except the torch and the Demon's own.</summary>
    private void KillOtherLights()
    {
        Light torchLight = null;
        PlayerController player = PlayerController.Instance;
        if (player != null && player.Torch != null) torchLight = player.Torch.GetComponentInChildren<Light>();
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l == monsterLight || l == torchLight || l.type == LightType.Directional) continue;
            if (l.GetComponent<FlickerLight>() != null) continue;
            l.enabled = false;
        }
    }

    /// <summary>The torch stutters for "seconds", then settles at "endLevel" (1 = normal, 0 = dead).</summary>
    private static IEnumerator FlickerTorch(Flashlight torch, float seconds, float endLevel)
    {
        float t = 0f;
        while (t < seconds)
        {
            float step = UnityEngine.Random.Range(0.03f, 0.12f);
            t += step;
            if (torch != null) torch.CinematicMultiplier = UnityEngine.Random.value < 0.45f ? UnityEngine.Random.Range(0f, 0.15f) : UnityEngine.Random.Range(0.4f, 1f);
            yield return new WaitForSecondsRealtime(step);
        }
        if (torch != null) torch.CinematicMultiplier = endLevel;
    }

    private static IEnumerator RampCinematic(HorrorEffects fx, float target, float seconds)
    {
        float start = fx.CinematicAmount;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, seconds);
            fx.CinematicAmount = Mathf.Lerp(start, target, t);
            yield return null;
        }
    }

    /// <summary>Smoothly levels the camera (look straight ahead, no tilt).</summary>
    private static IEnumerator LevelCamera(Transform pivot, float seconds)
    {
        Quaternion start = pivot.localRotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / seconds;
            pivot.localRotation = Quaternion.Slerp(start, Quaternion.identity, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
    }

    /// <summary>Turns the player's body (left/right) and head (up/down) to look at a point.</summary>
    private IEnumerator TurnTowards(PlayerController player, Transform pivot, Vector3 point, float seconds, bool revealLight)
    {
        Quaternion bodyStart = player.transform.rotation;
        Quaternion headStart = pivot.localRotation;
        Quaternion bodyEnd = YawTowards(player, point);
        float t = 0f;
        float growlAt = 0.55f;
        bool growled = false;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / seconds;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.SmoothStep(0f, 1f, t)); // very slow start and end
            player.transform.rotation = Quaternion.Slerp(bodyStart, bodyEnd, k);
            Quaternion headEnd = LookPitch(player, pivot, point);
            // A small hesitation tilt halfway through the turn, like you don't want to look.
            pivot.localRotation = Quaternion.Slerp(headStart, headEnd, k) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI) * 4f);
            if (revealLight && monsterLight != null) monsterLight.intensity = Mathf.Lerp(0f, 2.4f, Mathf.Clamp01(t * 1.5f - 0.3f));
            if (!growled && t >= growlAt && AudioManager.Instance != null)
            {
                growled = true;
                AudioManager.Instance.PlayWhisper(monster.transform.position);
            }
            yield return null;
        }
    }

    private static Quaternion YawTowards(PlayerController player, Vector3 point)
    {
        Vector3 to = point - player.transform.position;
        to.y = 0f;
        return to.sqrMagnitude > 0.001f ? Quaternion.LookRotation(to.normalized) : player.transform.rotation;
    }

    /// <summary>The head (pivot) tilt needed to look at a point. Negative X = looking up.</summary>
    private static Quaternion LookPitch(PlayerController player, Transform pivot, Vector3 point)
    {
        Vector3 to = point - pivot.position;
        float flat = new Vector2(to.x, to.z).magnitude;
        float angle = -Mathf.Atan2(to.y, Mathf.Max(0.01f, flat)) * Mathf.Rad2Deg;
        return Quaternion.Euler(Mathf.Clamp(angle, -60f, 60f), 0f, 0f);
    }

    private Vector3 MonsterHeadPosition()
    {
        if (monsterAnimator != null && monsterAnimator.isHuman)
        {
            Transform headBone = monsterAnimator.GetBoneTransform(HumanBodyBones.Head);
            if (headBone != null) return headBone.position;
        }
        Bounds b = BodyBounds();
        return new Vector3(b.center.x, b.max.y - 0.25f, b.center.z);
    }

    /// <summary>Puts the Demon right in front of the camera, its face at eye level, attacking.</summary>
    private void PlaceInFace(Camera cam)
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

    /// <summary>After you fall: it stands over you, lit faintly red from above.</summary>
    private void StandOver(PlayerController player)
    {
        Vector3 forward = player.transform.forward;
        forward.y = 0f;
        forward.Normalize();
        Vector3 feet = player.transform.position + forward * 1.0f;
        feet.y = player.transform.position.y;
        monster.transform.position = feet;
        monster.transform.rotation = Quaternion.LookRotation(-forward);
        PlayState(StateIdle);
        if (monsterLight != null)
        {
            monsterLight.enabled = true;
            monsterLight.intensity = 2.2f;
            monsterLight.range = 4f;
            monsterLight.transform.position = feet + Vector3.up * 2.9f - forward * 0.6f;
        }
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

    /// <summary>Plays an animation. Falls back to Idle/Run if the controller is older and lacks the state.</summary>
    private void PlayState(string stateName)
    {
        if (monsterAnimator == null || monsterAnimator.runtimeAnimatorController == null) return;
        if (!monsterAnimator.HasState(0, Animator.StringToHash(stateName)))
            stateName = stateName == StateWalk ? StateRun : StateIdle;
        monsterAnimator.speed = 1f;
        monsterAnimator.Play(stateName, 0, 0f);
    }
}
