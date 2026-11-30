using UnityEngine;

/// <summary>
/// Shakes the camera for jump scares and door slams.
/// Uses a "trauma" value: Shake() adds trauma, and it slowly fades away by itself.
/// Put this on the Camera object (the camera is a child of the CameraPivot, so it
/// does not fight with the head-bob in PlayerController).
/// </summary>
public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }

    [SerializeField] private float maxOffset = 0.12f;   // how far (metres) the camera can move
    [SerializeField] private float maxAngle = 5f;       // how far (degrees) the camera can twist
    [SerializeField] private float traumaFadeSpeed = 1.4f;
    [SerializeField] private float shakeSpeed = 22f;    // how fast the shake wobbles

    /// <summary>Scales the whole shake (the death scene turns it way up).</summary>
    public float Multiplier { get; set; } = 1f;

    private float trauma;        // 0 = calm, 1 = maximum shake
    private float seed;          // random start point so shakes look different

    private void Awake()
    {
        Instance = this;
        seed = Random.value * 100f;
    }

    /// <summary>Adds a shake. 0.2 = small bump, 0.6 = door slam, 1 = jump scare.</summary>
    public void Shake(float amount)
    {
        trauma = Mathf.Clamp01(trauma + amount);
    }

    private void LateUpdate()
    {
        // Squaring makes small shakes very subtle and big shakes very strong.
        float strength = trauma * trauma * Multiplier;
        float t = Time.unscaledTime * shakeSpeed;

        // Perlin noise gives smooth random values between 0 and 1. We turn it into -1..1.
        float x = (Mathf.PerlinNoise(seed, t) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(seed + 1f, t) - 0.5f) * 2f;
        float roll = (Mathf.PerlinNoise(seed + 2f, t) - 0.5f) * 2f;

        transform.localPosition = new Vector3(x, y, 0f) * maxOffset * strength;
        transform.localRotation = Quaternion.Euler(y * maxAngle * strength, x * maxAngle * strength, roll * maxAngle * strength);

        trauma = Mathf.Max(0f, trauma - traumaFadeSpeed * Time.unscaledDeltaTime);
    }
}
