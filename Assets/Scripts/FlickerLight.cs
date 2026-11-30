using UnityEngine;

/// <summary>
/// Makes a ceiling tube light flicker like an old, dying fluorescent lamp.
/// It can also swap the lamp's glowing material for a dark one when the light "cuts out"
/// and play a buzzing sound.
///
/// HorrorEffects raises "GlobalFlickerBoost" when the danger level goes up,
/// so ALL lights flicker more as the night gets worse.
/// </summary>
[RequireComponent(typeof(Light))]
public class FlickerLight : MonoBehaviour
{
    /// <summary>Extra flicker added to every light (0 = normal, 1 = crazy). Set by HorrorEffects.</summary>
    public static float GlobalFlickerBoost = 0f;

    /// <summary>True = EVERY light is dead (the death scene). Reset when a new scene starts.</summary>
    public static bool Blackout = false;

    /// <summary>Every FlickerLight that is currently switched on (each light adds/removes itself).</summary>
    private static readonly System.Collections.Generic.List<FlickerLight> allLights = new System.Collections.Generic.List<FlickerLight>();

    private void OnEnable() { allLights.Add(this); }
    private void OnDisable() { allLights.Remove(this); }

    [Header("Flicker")]
    [Tooltip("How often this light starts flickering (bursts per minute at danger 0).")]
    [SerializeField] private float burstsPerMinute = 3f;
    [Tooltip("Broken lights spend most of their time OFF.")]
    [SerializeField] private bool isBroken = false;
    [SerializeField] private float burstLengthMin = 0.15f;
    [SerializeField] private float burstLengthMax = 1.2f;

    [Header("Optional visuals and sound")]
    [SerializeField] private Renderer lampRenderer;   // the lamp mesh on the ceiling
    [SerializeField] private Material onMaterial;     // glowing material
    [SerializeField] private Material offMaterial;    // dark material
    [SerializeField] private AudioSource buzzSource;  // looping hum

    private Light lightSource;
    private float baseIntensity;
    private float burstTimeLeft;      // >0 while flickering
    private float nextToggleTime;     // when the light next switches during a burst
    private bool currentlyOn = true;

    private void Awake()
    {
        lightSource = GetComponent<Light>();
        if (baseIntensity <= 0f) baseIntensity = lightSource.intensity; // (Configure may have set it already)
    }

    private void Start()
    {
        // Give the buzz sound the clip from AudioManager (it may be empty - that's fine).
        if (buzzSource != null && AudioManager.Instance != null && AudioManager.Instance.LightBuzz != null)
        {
            buzzSource.clip = AudioManager.Instance.LightBuzz;
            buzzSource.loop = true;
            buzzSource.Play();
        }
    }

    /// <summary>
    /// Changes how this light behaves (used by NightRandomizer and RoomTheme).
    /// intensity below 0 = keep the current brightness.
    /// </summary>
    public void Configure(float intensity, float flickersPerMinute, bool broken)
    {
        if (lightSource == null) lightSource = GetComponent<Light>();
        if (intensity >= 0f)
        {
            lightSource.intensity = intensity;
            baseIntensity = intensity;
        }
        else if (baseIntensity <= 0f)
        {
            baseIntensity = lightSource.intensity;
        }
        burstsPerMinute = flickersPerMinute;
        isBroken = broken;
    }

    /// <summary>Forces this light to flicker for a while (used for scares).</summary>
    public void ForceFlicker(float duration)
    {
        burstTimeLeft = Mathf.Max(burstTimeLeft, duration);
    }

    /// <summary>Makes every FlickerLight in the scene flicker at once.</summary>
    public static void FlickerAll(float duration)
    {
        // Uses the ready-made list (searching the whole scene every time caused small hiccups).
        foreach (FlickerLight light in allLights)
        {
            light.ForceFlicker(duration * Random.Range(0.7f, 1.2f));
        }
    }

    private void Update()
    {
        // 1) Should a new flicker burst start? (random chance every frame)
        float perSecond = (burstsPerMinute / 60f) * (1f + GlobalFlickerBoost * 6f);
        if (isBroken) perSecond *= 4f;
        if (burstTimeLeft <= 0f && Random.value < perSecond * Time.deltaTime)
        {
            burstTimeLeft = Random.Range(burstLengthMin, burstLengthMax) * (1f + GlobalFlickerBoost);
            // Sometimes the tube makes its stuttering sound (only the big ceiling tubes - they have a buzz source).
            if (buzzSource != null && Random.value < 0.4f && AudioManager.Instance != null)
                AudioManager.Instance.PlayLightFlicker(transform.position);
        }

        // 2) Work out if the light is on or off right now.
        bool wantOn;
        if (burstTimeLeft > 0f)
        {
            burstTimeLeft -= Time.deltaTime;
            if (Time.time >= nextToggleTime)
            {
                currentlyOn = !currentlyOn;
                nextToggleTime = Time.time + Random.Range(0.02f, 0.15f);
            }
            wantOn = currentlyOn;
        }
        else
        {
            wantOn = !isBroken; // broken lights rest in the OFF state
            currentlyOn = wantOn;
        }

        if (Blackout) wantOn = false;

        // 3) Apply it. A little noise makes even a "steady" tube feel alive.
        float noise = Mathf.PerlinNoise(Time.time * 8f, transform.position.x) * 0.15f + 0.85f;
        lightSource.intensity = wantOn ? baseIntensity * noise : (Blackout ? 0f : baseIntensity * 0.02f);

        if (lampRenderer != null && onMaterial != null && offMaterial != null)
        {
            Material wanted = wantOn ? onMaterial : offMaterial;
            if (lampRenderer.sharedMaterial != wanted) lampRenderer.sharedMaterial = wanted;
        }

        if (buzzSource != null)
        {
            buzzSource.volume = wantOn ? 0.14f : (Blackout ? 0f : 0.02f); // gentle hum - 11 tubes add up
        }
    }
}
