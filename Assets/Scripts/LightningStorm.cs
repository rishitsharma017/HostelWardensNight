using System.Collections;
using UnityEngine;

/// <summary>
/// A thunderstorm outside the hostel:
///  - rain you can always hear (muffled, through the walls)
///  - every 25-55 seconds a LIGHTNING FLASH lights up the whole corridor for a split second
///  - thunder rolls in a moment later (light travels faster than sound!)
///  - sometimes the flash shows a FIGURE standing in the corridor... and it's gone the next moment.
/// </summary>
public class LightningStorm : MonoBehaviour
{
    [Header("Parts (set by the builder)")]
    [SerializeField] private Light flash;            // a cold directional light, normally off
    [SerializeField] private GameObject figure;      // shown only during a flash (can be empty)
    [SerializeField] private AudioClip rainLoop;
    [SerializeField] private AudioClip[] thunders;

    [Header("Timing")]
    [SerializeField] private Vector2 secondsBetweenStrikes = new Vector2(25f, 55f);
    [SerializeField] private float firstStrikeAfter = 12f;

    [Header("Look")]
    [SerializeField] private float flashIntensity = 2.4f;
    [SerializeField, Range(0f, 1f)] private float figureChance = 0.35f;
    [SerializeField, Range(0f, 1f)] private float rainVolume = 0.3f;

    private float timer;
    private AudioSource rainSource;
    private AudioSource thunderSource;

    private void Start()
    {
        timer = firstStrikeAfter;
        if (flash != null) flash.enabled = false;
        if (figure != null) figure.SetActive(false);

        rainSource = gameObject.AddComponent<AudioSource>();
        rainSource.clip = rainLoop;
        rainSource.loop = true;
        rainSource.spatialBlend = 0f;
        rainSource.volume = rainVolume;
        if (rainLoop != null) rainSource.Play();

        thunderSource = gameObject.AddComponent<AudioSource>();
        thunderSource.spatialBlend = 0f;
    }

    private void Update()
    {
        // In the game: only while playing. In the main menu (no GameManager): always.
        GameManager game = GameManager.Instance;
        if (game != null && game.State != GameManager.GameState.Playing) return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            timer = Random.Range(secondsBetweenStrikes.x, secondsBetweenStrikes.y);
            StartCoroutine(Strike());
        }
    }

    private IEnumerator Strike()
    {
        // Maybe a figure appears in the corridor ahead of the player - only for this flash.
        bool showFigure = figure != null && PlayerController.Instance != null && Random.value < figureChance;
        if (showFigure) PlaceFigureAhead();

        // Flash... dark... FLASH... fade (that's how real lightning flickers).
        SetFlash(flashIntensity, showFigure);
        yield return new WaitForSeconds(0.06f);
        SetFlash(0f, false);
        yield return new WaitForSeconds(0.09f);
        SetFlash(flashIntensity * 1.2f, showFigure);
        yield return new WaitForSeconds(0.12f);
        if (figure != null) figure.SetActive(false); // gone before the light even fades
        float t = 0f;
        while (t < 0.35f)
        {
            t += Time.deltaTime;
            if (flash != null) flash.intensity = Mathf.Lerp(flashIntensity, 0f, t / 0.35f);
            yield return null;
        }
        SetFlash(0f, false);
        FlickerLight.FlickerAll(0.3f);

        // Thunder arrives a little later (further storms = longer delay).
        yield return new WaitForSeconds(Random.Range(0.6f, 2.5f));
        if (thunders != null && thunders.Length > 0 && thunderSource != null)
        {
            AudioClip clip = thunders[Random.Range(0, thunders.Length)];
            if (clip != null) thunderSource.PlayOneShot(clip, Random.Range(0.6f, 1f));
        }
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.15f);
    }

    private void SetFlash(float intensity, bool figureOn)
    {
        if (flash != null)
        {
            flash.enabled = intensity > 0f;
            flash.intensity = intensity;
        }
        if (figure != null) figure.SetActive(figureOn);
    }

    /// <summary>Puts the figure 8-14 m in front of the player, inside the corridor, facing him.</summary>
    private void PlaceFigureAhead()
    {
        Transform player = PlayerController.Instance.transform;
        Vector3 forward = player.forward;
        forward.y = 0f;
        // The corridor runs along X, so look mostly along X.
        float dirX = Mathf.Abs(forward.x) > 0.2f ? Mathf.Sign(forward.x) : 1f;
        float x = Mathf.Clamp(player.position.x + dirX * Random.Range(8f, 14f), 1.5f, 31.5f);
        Vector3 pos = new Vector3(x, 0f, Random.Range(-0.6f, 0.6f));
        figure.transform.position = pos;
        Vector3 look = player.position - pos;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f) figure.transform.rotation = Quaternion.LookRotation(look);
    }
}
