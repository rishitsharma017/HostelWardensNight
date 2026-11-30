using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Makes the night scarier as DANGER rises and SANITY drops:
///  - Post-processing: more film grain, darker vignette, more colour fringing, a screen "wobble".
///  - Lights flicker more.
///  - Random footsteps behind the player.
///  - The Book Head Monster briefly appears at the far end of the corridor.
///  - Low sanity: heartbeat sound + FOV pulse.
/// </summary>
public class HorrorEffects : MonoBehaviour
{
    public static HorrorEffects Instance { get; private set; }

    [Header("References (set by the builder)")]
    [SerializeField] private Volume globalVolume;
    [SerializeField] private GameObject bookHeadMonster;
    [SerializeField] private Light bookHeadLight;        // faint light so you can just make him out
    [SerializeField] private Transform[] bookHeadSpots;  // places he can appear (a random one far from you is picked)

    [Header("Post-processing range (calm -> terrified)")]
    [SerializeField] private float grainCalm = 0.4f, grainScared = 0.85f;
    [SerializeField] private float vignetteCalm = 0.5f, vignetteScared = 0.65f;
    [SerializeField] private float chromaticCalm = 0.08f, chromaticScared = 0.75f;
    [SerializeField] private float distortionScared = 0.22f;

    [Header("Brightness (you can change this while playing!)")]
    [Tooltip("Overall brightness of the picture. Higher = brighter. Try values between 0 and 2.")]
    [SerializeField] private float exposure = 0.55f;

    [Header("Random scares (seconds between them, at danger 1)")]
    [SerializeField] private float footstepsInterval = 30f;
    [SerializeField] private float bookHeadInterval = 40f;
    [SerializeField] private float bookHeadMaxTime = 7f;      // it gives up after this long
    [SerializeField] private float bookHeadWalkSpeed = 1.3f;  // metres per second (a slow limp)

    // Volume overrides we change at runtime
    private Vignette vignette;
    private FilmGrain filmGrain;
    private ChromaticAberration chromatic;
    private LensDistortion lensDistortion;
    private ColorAdjustments colorAdjustments;

    /// <summary>True while the death scene runs: it controls the heartbeat itself.</summary>
    public bool CinematicActive { get; set; }
    /// <summary>0..1: how far the death scene drains the picture (heavy vignette, colour drained, grain).</summary>
    public float CinematicAmount { get; set; }

    private float baseSaturation;

    private float pulse;              // a short spike of effects (e.g. when you lose sanity)
    private float footstepsTimer;
    private float bookHeadTimer;
    private bool bookHeadBusy;
    private float heartbeatPhase;

    private void Awake()
    {
        Instance = this;
        if (bookHeadMonster != null) bookHeadMonster.SetActive(false);
        if (bookHeadLight != null) bookHeadLight.enabled = false;
    }

    private void Start()
    {
        // volume.profile makes a private COPY of the profile, so we never edit the asset on disk.
        if (globalVolume != null && globalVolume.profile != null)
        {
            globalVolume.profile.TryGet(out vignette);
            globalVolume.profile.TryGet(out filmGrain);
            globalVolume.profile.TryGet(out chromatic);
            globalVolume.profile.TryGet(out lensDistortion);
            globalVolume.profile.TryGet(out colorAdjustments);
        }
        if (colorAdjustments != null) baseSaturation = colorAdjustments.saturation.value;
        footstepsTimer = footstepsInterval;
        bookHeadTimer = bookHeadInterval * 0.5f;
    }

    /// <summary>A quick burst of distortion / colour fringe. 1 = big.</summary>
    public void Pulse(float amount)
    {
        pulse = Mathf.Clamp01(pulse + amount);
        FlickerLight.FlickerAll(0.6f);
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.25f * amount);
    }

    private void Update()
    {
        SanityManager sanity = SanityManager.Instance;
        float danger01 = sanity != null ? sanity.Danger01 : 0f;
        float sanityLoss01 = sanity != null ? sanity.SanityLoss01 : 0f;
        float night = ClockManager.Instance != null ? ClockManager.Instance.NightProgress : 0f;

        // "stress" mixes everything into one 0..1 number.
        float stress = Mathf.Clamp01(danger01 * 0.55f + sanityLoss01 * 0.35f + night * 0.1f);

        // While the Demon is hunting you, everything goes to maximum.
        bool chasing = GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Chase;
        if (chasing) stress = 1f;

        pulse = Mathf.MoveTowards(pulse, 0f, Time.deltaTime * 0.8f);

        UpdatePostProcessing(stress, chasing);
        if (!CinematicActive) UpdateHeartbeat(sanity);

        // More danger = all lights flicker more.
        FlickerLight.GlobalFlickerBoost = chasing ? 1.3f : danger01 + pulse * 0.5f;
        if (AudioManager.Instance != null) AudioManager.Instance.SetAmbienceIntensity(stress);

        bool playing = GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Playing;
        if (playing && sanity != null && sanity.Danger > 0)
        {
            UpdateRandomScares(sanity.Danger);
        }
    }

    private void UpdatePostProcessing(float stress, bool chasing)
    {
        // Brightness and a blood-red tint during the chase.
        if (colorAdjustments != null)
        {
            colorAdjustments.postExposure.value = exposure;
            Color normalTint = new Color(0.86f, 0.95f, 0.9f);
            Color chaseTint = new Color(1f, 0.45f, 0.42f);
            colorAdjustments.colorFilter.value = Color.Lerp(colorAdjustments.colorFilter.value, chasing ? chaseTint : normalTint, Time.deltaTime * 3f);
        }
        if (vignette != null)
        {
            vignette.color.value = Color.Lerp(vignette.color.value, chasing ? new Color(0.35f, 0f, 0f) : Color.black, Time.deltaTime * 3f);
        }

        // Slow "breathing" wobble of the screen that grows with stress, plus the pulse.
        float wobble = Mathf.Sin(Time.time * 1.7f) * distortionScared * stress;

        if (vignette != null) vignette.intensity.value = Mathf.Lerp(vignetteCalm, vignetteScared, stress) + pulse * 0.12f;
        if (filmGrain != null) filmGrain.intensity.value = Mathf.Lerp(grainCalm, grainScared, stress);
        if (chromatic != null) chromatic.intensity.value = Mathf.Clamp01(Mathf.Lerp(chromaticCalm, chromaticScared, stress) + pulse * 0.6f);
        if (lensDistortion != null) lensDistortion.intensity.value = Mathf.Clamp(wobble - pulse * 0.4f, -1f, 1f);

        // The death scene: the picture drains of colour and closes in.
        float c = CinematicAmount;
        if (colorAdjustments != null) colorAdjustments.saturation.value = Mathf.Lerp(baseSaturation, -75f, c);
        if (c > 0f)
        {
            if (vignette != null) vignette.intensity.value = Mathf.Lerp(vignette.intensity.value, 0.8f, c);
            if (filmGrain != null) filmGrain.intensity.value = Mathf.Lerp(filmGrain.intensity.value, 1f, c);
            if (chromatic != null) chromatic.intensity.value = Mathf.Clamp01(chromatic.intensity.value + c * 0.4f);
        }
    }

    private void UpdateHeartbeat(SanityManager sanity)
    {
        PlayerController player = PlayerController.Instance;
        bool chasing = GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Chase;
        bool low = (sanity != null && sanity.Sanity <= 1) || chasing;
        bool playing = GameManager.Instance != null &&
                       (GameManager.Instance.State == GameManager.GameState.Playing || chasing);

        // Heartbeat: fast during the chase, slower when sanity is just low.
        if (AudioManager.Instance != null) AudioManager.Instance.SetHeartbeat(low && playing, 1.1f, chasing);

        if (player == null) return;
        if (low)
        {
            // Two quick "thumps" per beat, like a real heartbeat, pushing the FOV in and out.
            heartbeatPhase += Time.deltaTime * (chasing ? 2.2f : 1.2f);
            float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(heartbeatPhase * Mathf.PI)), 8f);
            player.FovOffset = -beat * 2.5f;
        }
        else
        {
            player.FovOffset = Mathf.MoveTowards(player.FovOffset, 0f, Time.deltaTime * 5f);
        }
    }

    private void UpdateRandomScares(int danger)
    {
        // Higher danger = timers run faster.
        footstepsTimer -= Time.deltaTime * danger;
        bookHeadTimer -= Time.deltaTime * danger;

        if (footstepsTimer <= 0f)
        {
            footstepsTimer = Random.Range(footstepsInterval * 0.6f, footstepsInterval * 1.3f);
            StartCoroutine(FootstepsBehindPlayer());
        }

        if (bookHeadTimer <= 0f && !bookHeadBusy && bookHeadMonster != null)
        {
            bookHeadTimer = Random.Range(bookHeadInterval * 0.7f, bookHeadInterval * 1.3f);
            StartCoroutine(ShowBookHead());
        }
    }

    /// <summary>3-5 footsteps that follow the player from behind... but nobody is there.</summary>
    private IEnumerator FootstepsBehindPlayer()
    {
        int steps = Random.Range(3, 6);
        for (int i = 0; i < steps; i++)
        {
            PlayerController player = PlayerController.Instance;
            if (player == null || AudioManager.Instance == null) yield break;
            Vector3 behind = player.transform.position - player.transform.forward * Random.Range(2.5f, 4f);
            AudioManager.Instance.PlayFootstep(behind, 0.7f);
            yield return new WaitForSeconds(Random.Range(0.45f, 0.6f));
        }
        if (SanityManager.Instance != null && SanityManager.Instance.Danger >= 2 && AudioManager.Instance != null && PlayerController.Instance != null)
        {
            AudioManager.Instance.PlayWhisper(PlayerController.Instance.transform.position - PlayerController.Instance.transform.forward);
        }
    }

    /// <summary>
    /// The Book Head Monster - a warning sign that danger is rising (only after you've let a fake in).
    ///  1. Appears at a random spot far from you, lights stutter, whispers.
    ///  2. Slowly limps towards you.
    ///  3. SHINE YOUR FLASHLIGHT ON IT -> it vanishes instantly.
    ///  4. Ignore it until it's close -> you lose 1 sanity, then it vanishes.
    /// </summary>
    private IEnumerator ShowBookHead()
    {
        bookHeadBusy = true;
        PlayerController player = PlayerController.Instance;
        if (player == null) { bookHeadBusy = false; yield break; }

        // Pick a random spot that is at least 10 m away from the player.
        Transform chosen = null;
        if (bookHeadSpots != null)
        {
            List<Transform> farSpots = new List<Transform>();
            foreach (Transform spot in bookHeadSpots)
                if (spot != null && Vector3.Distance(player.transform.position, spot.position) > 10f) farSpots.Add(spot);
            if (farSpots.Count > 0) chosen = farSpots[Random.Range(0, farSpots.Count)];
        }
        if (chosen == null) { bookHeadBusy = false; yield break; }

        Transform monster = bookHeadMonster.transform;
        monster.position = chosen.position;
        FlickerLight.FlickerAll(0.5f);
        yield return new WaitForSeconds(0.25f);

        FaceTowards(monster, player.transform.position);
        bookHeadMonster.SetActive(true);
        if (bookHeadLight != null) bookHeadLight.enabled = true;
        Animator anim = bookHeadMonster.GetComponentInChildren<Animator>();
        if (anim != null && anim.runtimeAnimatorController != null) { anim.speed = 0.6f; anim.Play("Walk", 0, Random.value); }
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayGhostAppear();             // deep sting you can't miss
            AudioManager.Instance.PlayWhisper(monster.position); // whispers from its direction
        }

        Flashlight torch = FindFirstObjectByType<Flashlight>();
        bool banished = false;
        bool reachedPlayer = false;
        float t = 0f;
        while (t < bookHeadMaxTime)
        {
            t += Time.deltaTime;

            // Is the flashlight shining straight at it? (on, pointing within ~22 degrees, and not too far)
            if (torch != null && torch.IsOn)
            {
                Vector3 toMonster = (monster.position + Vector3.up * 1.4f) - torch.transform.position;
                if (toMonster.magnitude < 18f && Vector3.Angle(torch.transform.forward, toMonster) < 22f && t > 0.6f)
                {
                    banished = true;
                    break;
                }
            }

            // Limp towards the player.
            Vector3 toPlayer = player.transform.position - monster.position;
            toPlayer.y = 0f;
            if (toPlayer.magnitude < 3f) { reachedPlayer = true; break; }
            monster.position += toPlayer.normalized * bookHeadWalkSpeed * Time.deltaTime;
            FaceTowards(monster, player.transform.position);
            if (bookHeadLight != null) bookHeadLight.transform.position = monster.position + Vector3.up * 2.4f + toPlayer.normalized * 1.5f;
            yield return null;
        }

        if (banished)
        {
            // Caught in the light - it's gone in a flash.
            if (AudioManager.Instance != null) AudioManager.Instance.PlayStinger();
            if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.25f);
            FlickerLight.FlickerAll(0.4f);
        }
        else if (reachedPlayer)
        {
            // You let it get too close.
            if (SanityManager.Instance != null) SanityManager.Instance.LoseSanity();
            if (UIManager.Instance != null) UIManager.Instance.ShowSubtitle("(It was right in front of you.)", 3f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayStinger();
            if (UIManager.Instance != null) UIManager.Instance.Flash(new Color(0.3f, 0f, 0f, 0.45f), 0.5f);
        }
        else
        {
            FlickerLight.FlickerAll(0.4f);
            yield return new WaitForSeconds(0.15f);
        }

        bookHeadMonster.SetActive(false);
        if (bookHeadLight != null) bookHeadLight.enabled = false;
        bookHeadBusy = false;

        // Losing sanity this way can also release the Demon.
        if (reachedPlayer && GameManager.Instance != null) GameManager.Instance.CheckForDemon();
    }

    private static void FaceTowards(Transform t, Vector3 point)
    {
        Vector3 look = point - t.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f) t.rotation = Quaternion.LookRotation(look);
    }

    /// <summary>Called when the game ends so the monster can't pop up on the end screen.</summary>
    public void StopAllScares()
    {
        StopAllCoroutines();
        bookHeadBusy = false;
        if (bookHeadMonster != null) bookHeadMonster.SetActive(false);
        if (bookHeadLight != null) bookHeadLight.enabled = false;
        if (AudioManager.Instance != null) AudioManager.Instance.SetHeartbeat(false);
    }
}
