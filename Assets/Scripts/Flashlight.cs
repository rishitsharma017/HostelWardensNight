using UnityEngine;

/// <summary>
/// The warden's flashlight.
///  - F toggles it (PlayerController calls Toggle()).
///  - The battery drains while it is on. Low battery = flicker. Empty = dead.
///  - It follows the camera with a slight, smooth delay so it feels like it's held in a hand.
/// </summary>
public class Flashlight : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Light spotLight;
    [SerializeField] private Transform followTarget;                          // the player camera
    [SerializeField] private Vector3 holdOffset = new Vector3(0.2f, -0.17f, 0.38f); // right, down, forward from the eyes
    [SerializeField] private Renderer lensRenderer;   // the glass at the front of the torch model (glows when on)
    [SerializeField] private ParticleSystem dust;     // floating dust that only shows inside the beam

    [Header("Feel")]
    [SerializeField] private float followSmoothness = 20f; // higher = snappier, lower = more lag

    [Header("Battery")]
    [SerializeField] private float maxBattery = 100f;
    [SerializeField] private float drainPerSecond = 0.55f;      // 100 / 0.55 = about 3 minutes of light
    [SerializeField] private float lowBatteryThreshold = 20f;   // below this the light flickers

    private float battery;
    private MaterialPropertyBlock lensBlock;
    private bool isOn = true;
    private float baseIntensity;
    private float flickerTimer;

    /// <summary>Battery from 0 (empty) to 1 (full). Read-only for other scripts (encapsulation).</summary>
    public float BatteryPercent => maxBattery <= 0f ? 0f : battery / maxBattery;
    public bool IsOn => isOn && battery > 0f;

    /// <summary>Cutscenes dim the beam with this: 1 = normal, 0 = dead.</summary>
    public float CinematicMultiplier { get; set; } = 1f;

    /// <summary>Switch on/off on purpose (no change if it's already that way).</summary>
    public void SetOn(bool on, bool click)
    {
        if (isOn == on) return;
        isOn = on;
        if (click && AudioManager.Instance != null) AudioManager.Instance.PlayFlashlightClick();
    }

    private void Awake()
    {
        battery = maxBattery;
        if (spotLight == null) spotLight = GetComponentInChildren<Light>();
        if (spotLight != null) baseIntensity = spotLight.intensity;
    }

    private void Start()
    {
        // Snap to the camera on the first frame so it doesn't "fly in".
        if (followTarget != null)
        {
            transform.position = followTarget.TransformPoint(holdOffset);
            transform.rotation = followTarget.rotation;
        }
    }

    /// <summary>Turn on/off. If the battery is empty you only hear the click.</summary>
    public void Toggle()
    {
        isOn = !isOn;
        if (AudioManager.Instance != null) AudioManager.Instance.PlayFlashlightClick();
    }

    /// <summary>Called by BatteryPickup. Adds charge (never above max).</summary>
    public void AddBattery(float amount)
    {
        battery = Mathf.Min(maxBattery, battery + amount);
    }

    private void Update()
    {
        bool playing = GameManager.Instance == null || GameManager.Instance.State == GameManager.GameState.Playing
                       || GameManager.Instance.State == GameManager.GameState.Chase;

        // Drain the battery while the light is on.
        if (playing && IsOn)
        {
            battery = Mathf.Max(0f, battery - drainPerSecond * Time.deltaTime);
        }

        UpdateLightIntensity();

        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetBattery(BatteryPercent, battery < lowBatteryThreshold);
        }
    }

    private void UpdateLightIntensity()
    {
        if (spotLight == null) return;

        if (!IsOn)
        {
            spotLight.enabled = false;
            SetLensGlow(0f);
            SetDust(false);
            return;
        }
        spotLight.enabled = true;
        SetDust(true);

        float intensity = baseIntensity;

        // The light gets a little weaker as the battery runs down.
        intensity *= Mathf.Lerp(0.55f, 1f, BatteryPercent);

        if (battery < lowBatteryThreshold)
        {
            // Low battery: random dips and short blackouts. The lower the battery, the worse it gets.
            float badness = 1f - battery / lowBatteryThreshold; // 0..1
            flickerTimer -= Time.deltaTime;
            if (flickerTimer <= 0f)
            {
                flickerTimer = Random.Range(0.05f, 0.6f) / (0.3f + badness);
                if (Random.value < 0.25f + badness * 0.5f)
                {
                    intensity *= Random.Range(0f, 0.4f);
                }
            }
            intensity *= Mathf.Lerp(1f, 0.6f + Mathf.PerlinNoise(Time.time * 15f, 0f) * 0.4f, badness);
        }
        intensity *= CinematicMultiplier;
        spotLight.intensity = intensity;
        SetLensGlow(baseIntensity > 0f ? intensity / baseIntensity : 1f);
    }

    /// <summary>The dust is only visible while the beam is on (it lives inside the beam).</summary>
    private void SetDust(bool on)
    {
        if (dust == null) return;
        ParticleSystemRenderer r = dust.GetComponent<ParticleSystemRenderer>();
        if (r != null && r.enabled != on) r.enabled = on;
    }

    /// <summary>Makes the torch's glass glow brighter or dimmer to match the beam (0 = off).</summary>
    private void SetLensGlow(float amount)
    {
        if (lensRenderer == null) return;
        // Re-use ONE block instead of making a new one every frame (new objects every frame = stutters).
        if (lensBlock == null) lensBlock = new MaterialPropertyBlock();
        MaterialPropertyBlock block = lensBlock;
        lensRenderer.GetPropertyBlock(block);
        Color warm = new Color(1f, 0.93f, 0.78f);
        block.SetColor("_EmissionColor", warm * (3f * amount));
        block.SetColor("_BaseColor", Color.Lerp(new Color(0.15f, 0.15f, 0.14f), warm, Mathf.Clamp01(amount)));
        lensRenderer.SetPropertyBlock(block);
    }

    private void LateUpdate()
    {
        if (followTarget == null) return;

        // Position: stay at the hand position next to the camera.
        Vector3 targetPos = followTarget.TransformPoint(holdOffset);
        // "1 - Exp(-speed * time)" smooths the SAME amount no matter the frame rate,
        // so the torch doesn't wobble when the frame rate changes.
        transform.position = Vector3.Lerp(transform.position, targetPos, 1f - Mathf.Exp(-followSmoothness * 2f * Time.deltaTime));

        // Rotation: smoothly turn towards where the camera looks (this is the "lag").
        transform.rotation = Quaternion.Slerp(transform.rotation, followTarget.rotation, 1f - Mathf.Exp(-followSmoothness * Time.deltaTime));
    }
}
