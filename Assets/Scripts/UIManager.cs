using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls everything on screen: clock, sanity, battery bar, prompts, subtitles,
/// the intro note, pause menu, end screens, red flashes and fades.
/// The UI objects themselves are built by the editor script; this class just updates them.
/// Other scripts call simple methods like UIManager.Instance.SetClock("2:15 AM").
/// </summary>
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("HUD")]
    [SerializeField] private CanvasGroup hudGroup;
    [SerializeField] private TMP_Text clockText;
    [SerializeField] private TMP_Text roomsText;
    [SerializeField] private TMP_Text sanityText;
    [SerializeField] private RectTransform batteryFill;
    [SerializeField] private Image batteryFillImage;
    [SerializeField] private TMP_Text promptText;

    [Header("Subtitles")]
    [SerializeField] private CanvasGroup subtitleGroup;
    [SerializeField] private TMP_Text subtitleText;

    [Header("Alert (big warning text, e.g. RUN!)")]
    [SerializeField] private TMP_Text alertText;

    [Header("Intro note")]
    [SerializeField] private CanvasGroup introGroup;
    [SerializeField] private TMP_Text introContinueText;

    [Header("Pause menu")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button pauseQuitButton;

    [Header("End screen")]
    [SerializeField] private CanvasGroup endGroup;
    [SerializeField] private TMP_Text endTitleText;
    [SerializeField] private TMP_Text endStatsText;
    [SerializeField] private TMP_Text reportText;        // the room-by-room Night Report
    [SerializeField] private Button restartButton;
    [SerializeField] private Button endQuitButton;

    [Header("Overlays")]
    [SerializeField] private Image flashImage;
    [SerializeField] private Image fadeImage;

    // Colours: muted, no bright colours.
    private readonly Color batteryNormal = new Color(0.78f, 0.76f, 0.68f, 0.85f);
    private readonly Color batteryLow = new Color(0.55f, 0.16f, 0.12f, 0.9f);

    private Color clockNormalColour = Color.white;
    private RectTransform letterboxTop, letterboxBottom;   // black cinema bars (made in code)
    private Coroutine letterboxRoutine;
    private Image underBedTop, underBedBottom;            // dark "bed frame" over the view while hiding
    private Coroutine underBedRoutine;

    private Texture2D bloodTexture;                         // made once in code
    private readonly System.Collections.Generic.List<Image> bloodSplats = new System.Collections.Generic.List<Image>();

    private Coroutine subtitleRoutine;
    private Coroutine alertRoutine;
    private Coroutine flashRoutine;

    private void Awake()
    {
        Instance = this;

        // Start states
        if (subtitleGroup != null) subtitleGroup.alpha = 0f;
        if (pausePanel != null) pausePanel.SetActive(false);
        if (endGroup != null) { endGroup.alpha = 0f; endGroup.gameObject.SetActive(false); }
        if (flashImage != null) flashImage.color = Color.clear;
        if (fadeImage != null) fadeImage.color = Color.clear;
        if (introGroup != null) introGroup.gameObject.SetActive(false);
        if (alertText != null) alertText.alpha = 0f;
        if (clockText != null) clockNormalColour = clockText.color;
    }

    private void Start()
    {
        // Hook up the buttons in code (easier to read than Inspector events).
        GameManager game = GameManager.Instance;
        if (game != null)
        {
            if (resumeButton != null) resumeButton.onClick.AddListener(game.TogglePause);
            if (pauseQuitButton != null) pauseQuitButton.onClick.AddListener(game.QuitToMenu);
            if (restartButton != null) restartButton.onClick.AddListener(game.Restart);
            if (endQuitButton != null) endQuitButton.onClick.AddListener(game.QuitToMenu);
        }
    }

    // ------------------------------------------------------------------ HUD

    /// <summary>urgency 0 = normal colour, 1 = blood red and pulsing (the last minutes before 4 AM).</summary>
    public void SetClock(string text, float urgency = 0f)
    {
        if (clockText == null) return;
        clockText.text = text;
        clockUrgency = urgency;
    }

    private float clockUrgency;

    private void Update()
    {
        if (clockText == null) return;
        Color red = new Color(0.78f, 0.13f, 0.1f, clockNormalColour.a);
        Color c = Color.Lerp(clockNormalColour, red, clockUrgency);
        if (clockUrgency > 0.6f) c.a *= 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f); // pulses near the end
        clockText.color = c;
    }

    public void SetRooms(int checkedCount, int total)
    {
        if (roomsText != null) roomsText.text = "Rooms checked  " + checkedCount + " / " + total;
    }

    public void SetSanity(int sanity, int max)
    {
        if (sanityText == null) return;
        // Filled circles for sanity left, empty ones for sanity lost.
        string dots = "";
        for (int i = 0; i < max; i++) dots += i < sanity ? "<color=#c9c2b0>O</color> " : "<color=#5a1a14>X</color> ";
        sanityText.text = "SANITY   " + dots;
    }

    public void SetBattery(float percent, bool low)
    {
        if (batteryFill != null) batteryFill.anchorMax = new Vector2(Mathf.Clamp01(percent), 1f);
        if (batteryFillImage != null) batteryFillImage.color = low ? batteryLow : batteryNormal;
    }

    public void SetPrompt(string text)
    {
        if (promptText != null) promptText.text = text;
    }

    public void SetHudVisible(bool visible)
    {
        if (hudGroup != null) hudGroup.alpha = visible ? 1f : 0f;
        if (!visible && subtitleGroup != null) subtitleGroup.alpha = 0f;
    }

    // ------------------------------------------------------------------ subtitles

    /// <summary>Shows an italic subtitle that fades in, stays, and fades out.</summary>
    public void ShowSubtitle(string text, float duration)
    {
        if (subtitleText == null || subtitleGroup == null) return;
        if (subtitleRoutine != null) StopCoroutine(subtitleRoutine);
        subtitleRoutine = StartCoroutine(SubtitleRoutine(text, duration));
    }

    private IEnumerator SubtitleRoutine(string text, float duration)
    {
        subtitleText.text = text;
        yield return FadeGroup(subtitleGroup, 1f, 0.4f);
        yield return new WaitForSeconds(duration);
        yield return FadeGroup(subtitleGroup, 0f, 0.8f);
    }

    // ------------------------------------------------------------------ alert

    /// <summary>Big pulsing warning text in the upper middle of the screen.</summary>
    public void ShowAlert(string text, float duration)
    {
        if (alertText == null) return;
        if (alertRoutine != null) StopCoroutine(alertRoutine);
        alertRoutine = StartCoroutine(AlertRoutine(text, duration));
    }

    private IEnumerator AlertRoutine(string text, float duration)
    {
        alertText.text = text;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            // Pulse between 60% and 100% visible, fading out in the last second.
            float pulse = 0.8f + Mathf.Sin(t * 8f) * 0.2f;
            float fadeOut = Mathf.Clamp01(duration - t);
            alertText.alpha = pulse * fadeOut;
            yield return null;
        }
        alertText.alpha = 0f;
    }

    // ------------------------------------------------------------------ intro

    public void ShowIntro(bool show)
    {
        if (introGroup == null) return;
        if (show)
        {
            introGroup.gameObject.SetActive(true);
            introGroup.alpha = 1f;
            if (introContinueText != null) introContinueText.alpha = 0f;
        }
        else
        {
            StartCoroutine(HideIntroRoutine());
        }
    }

    /// <summary>Fades in the "click to begin" line once the player can continue.</summary>
    public void ShowIntroContinue()
    {
        if (introContinueText != null) StartCoroutine(FadeText(introContinueText, 0.8f, 1f));
    }

    private IEnumerator HideIntroRoutine()
    {
        yield return FadeGroup(introGroup, 0f, 1.2f);
        introGroup.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ pause and end screens

    public void ShowPause(bool show)
    {
        if (pausePanel != null) pausePanel.SetActive(show);
    }

    public void ShowEndScreen(bool won, int correct, int wrong, string reason, string report = "")
    {
        if (reportText != null)
        {
            reportText.text = report;
            // The report panel only appears in Testing Mode (when there is a report to show).
            if (reportText.transform.parent != null) reportText.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(report));
        }
        if (endGroup == null) return;
        SetHudVisible(false);
        endGroup.gameObject.SetActive(true);

        if (endTitleText != null) endTitleText.text = won ? "You survived the night" : "Game Over";
        if (endStatsText != null)
        {
            endStatsText.text = reason + "\nCorrect decisions:  " + correct + "     Wrong decisions:  " + wrong;
        }
        StartCoroutine(FadeGroup(endGroup, 1f, 1.5f));
        // Fade the black overlay away so the end screen is readable over the darkness.
        if (fadeImage != null) StartCoroutine(FadeImage(fadeImage, new Color(0f, 0f, 0f, 0.85f), 1f));
    }

    // ------------------------------------------------------------------ cinematic bars + hiding overlay

    /// <summary>Slides black "cinema" bars in from the top and bottom (death scene).</summary>
    public void SetLetterbox(bool on, float duration)
    {
        if (letterboxTop == null)
        {
            letterboxTop = MakeOverlay("LetterboxTop", new Vector2(0f, 1f), Color.black).rectTransform;
            letterboxBottom = MakeOverlay("LetterboxBottom", new Vector2(0f, 0f), Color.black).rectTransform;
        }
        if (letterboxRoutine != null) StopCoroutine(letterboxRoutine);
        letterboxRoutine = StartCoroutine(LetterboxRoutine(on ? 0.13f : 0f, duration));
    }

    private IEnumerator LetterboxRoutine(float target, float duration)
    {
        float start = letterboxTop.anchorMin.y < 1f ? 1f - letterboxTop.anchorMin.y : 0f;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, duration);
            float h = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t));
            letterboxTop.anchorMin = new Vector2(0f, 1f - h);
            letterboxBottom.anchorMax = new Vector2(1f, h);
            yield return null;
        }
    }

    /// <summary>Darkens the top (the underside of the bed) and bottom of the view while hiding under the bed.</summary>
    public void SetUnderBedOverlay(bool on)
    {
        if (underBedTop == null)
        {
            Texture2D down = GradientTexture(true);
            Texture2D up = GradientTexture(false);
            underBedTop = MakeOverlay("UnderBedTop", new Vector2(0f, 1f), Color.white);
            underBedTop.sprite = Sprite.Create(down, new Rect(0, 0, down.width, down.height), new Vector2(0.5f, 0.5f));
            underBedTop.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            underBedBottom = MakeOverlay("UnderBedBottom", new Vector2(0f, 0f), Color.white);
            underBedBottom.sprite = Sprite.Create(up, new Rect(0, 0, up.width, up.height), new Vector2(0.5f, 0.5f));
            underBedBottom.rectTransform.anchorMax = new Vector2(1f, 0.16f);
        }
        if (underBedRoutine != null) StopCoroutine(underBedRoutine);
        underBedRoutine = StartCoroutine(UnderBedFade(on ? 1f : 0f));
    }

    private IEnumerator UnderBedFade(float target)
    {
        float start = underBedTop.color.a;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.7f;
            Color c = new Color(1f, 1f, 1f, Mathf.Lerp(start, target, t));
            underBedTop.color = c;
            underBedBottom.color = c;
            yield return null;
        }
    }

    /// <summary>A full-width black image anchored to the top (pivotY 1) or bottom (pivotY 0) edge, drawn under the fade.</summary>
    private Image MakeOverlay(string objectName, Vector2 edge, Color colour)
    {
        Transform parent = fadeImage != null ? fadeImage.transform.parent : transform;
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        if (fadeImage != null) go.transform.SetSiblingIndex(fadeImage.transform.GetSiblingIndex()); // just below the fade
        Image img = go.AddComponent<Image>();
        img.color = colour;
        img.raycastTarget = false;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = new Vector2(0f, edge.y);   // zero height until something stretches it
        rt.anchorMax = new Vector2(1f, edge.y);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        if (colour == Color.white) img.color = new Color(1f, 1f, 1f, 0f);
        return img;
    }

    /// <summary>Black fading to clear (darkTop = black at the top). Made in code, so no image file is needed.</summary>
    private static Texture2D GradientTexture(bool darkTop)
    {
        const int h = 128;
        Texture2D tex = new Texture2D(4, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < h; y++)
        {
            float k = (float)y / (h - 1);           // 0 = bottom row, 1 = top row
            float dark = darkTop ? k : 1f - k;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dark * 1.35f));
            // A couple of darker bands near the top = the bed's wooden slats.
            if (darkTop && (Mathf.Abs(k - 0.62f) < 0.025f || Mathf.Abs(k - 0.8f) < 0.03f)) a = Mathf.Max(a, 0.97f);
            for (int x = 0; x < 4; x++) tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
        }
        tex.Apply();
        return tex;
    }

    // ------------------------------------------------------------------ blood on the screen

    /// <summary>Slaps a splatter of blood onto the screen at a random spot (they pile up).</summary>
    public void AddBloodSplat(float size = 1f)
    {
        if (bloodTexture == null) bloodTexture = MakeBloodTexture();
        Image img = MakeOverlay("Blood", new Vector2(0f, 0f), new Color(1f, 1f, 1f, 1f));
        img.sprite = Sprite.Create(bloodTexture, new Rect(0, 0, bloodTexture.width, bloodTexture.height), new Vector2(0.5f, 0.5f));
        RectTransform rt = img.rectTransform;
        Vector2 centre = new Vector2(Random.Range(0.12f, 0.88f), Random.Range(0.15f, 0.85f));
        rt.anchorMin = rt.anchorMax = centre;
        float px = Random.Range(500f, 900f) * size;
        rt.sizeDelta = new Vector2(px, px);
        rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        img.color = new Color(Random.Range(0.75f, 1f), 1f, 1f, Random.Range(0.8f, 0.95f));
        bloodSplats.Add(img);
        StartCoroutine(BloodDrip(rt));
    }

    /// <summary>Blood slowly runs down the screen.</summary>
    private IEnumerator BloodDrip(RectTransform rt)
    {
        float speed = Random.Range(0.01f, 0.035f);
        while (rt != null)
        {
            Vector2 a = rt.anchorMin;
            a.y -= speed * Time.unscaledDeltaTime;
            rt.anchorMin = rt.anchorMax = a;
            yield return null;
        }
    }

    /// <summary>A dark red splat: a blob + random droplets + drips, drawn with code.</summary>
    private static Texture2D MakeBloodTexture()
    {
        const int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color clear = new Color(0.35f, 0f, 0f, 0f);
        Color[] px = new Color[size * size];
        for (int i = 0; i < px.Length; i++) px[i] = clear;

        System.Random r = new System.Random();
        void Blob(float cx, float cy, float radius, float wobble)
        {
            int x0 = Mathf.Max(0, (int)(cx - radius * 1.6f)), x1 = Mathf.Min(size - 1, (int)(cx + radius * 1.6f));
            int y0 = Mathf.Max(0, (int)(cy - radius * 1.6f)), y1 = Mathf.Min(size - 1, (int)(cy + radius * 1.6f));
            float seed = (float)r.NextDouble() * 100f;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float ang = Mathf.Atan2(dy, dx);
                    float edge = radius * (1f + wobble * (Mathf.PerlinNoise(seed + Mathf.Cos(ang) * 2f, seed + Mathf.Sin(ang) * 2f) - 0.5f));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < edge)
                    {
                        float a = Mathf.Clamp01((edge - d) / 3f);
                        float dark = 0.25f + 0.25f * Mathf.PerlinNoise(x * 0.05f, y * 0.05f);
                        int i = y * size + x;
                        Color c = new Color(dark, 0f, 0.01f, Mathf.Max(px[i].a, a));
                        px[i] = c;
                    }
                }
        }

        Blob(size / 2f, size / 2f, 46f, 0.9f);
        for (int i = 0; i < 26; i++)
        {
            float ang = (float)r.NextDouble() * Mathf.PI * 2f;
            float dist = 50f + (float)r.NextDouble() * 70f;
            Blob(size / 2f + Mathf.Cos(ang) * dist, size / 2f + Mathf.Sin(ang) * dist, 2f + (float)r.NextDouble() * 9f, 0.5f);
        }
        for (int i = 0; i < 5; i++) // drips running down
        {
            float x = size / 2f + ((float)r.NextDouble() - 0.5f) * 70f;
            float len = 30f + (float)r.NextDouble() * 70f;
            for (float y = 0; y < len; y += 2f) Blob(x, size / 2f - 30f - y, 4f * (1f - y / len) + 1.5f, 0.2f);
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // ------------------------------------------------------------------ flashes and fades

    public void Flash(Color color, float duration)
    {
        if (flashImage == null) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine(color, duration));
    }

    private IEnumerator FlashRoutine(Color color, float duration)
    {
        flashImage.color = color;
        yield return FadeImage(flashImage, Color.clear, duration);
    }

    /// <summary>Instantly sets the black fade overlay (0 = clear, 1 = black).</summary>
    public void SetFade(float alpha)
    {
        if (fadeImage != null) fadeImage.color = new Color(0f, 0f, 0f, alpha);
    }

    /// <summary>Fades the screen to black. Other scripts can "yield return" this to wait for it.</summary>
    public IEnumerator FadeToBlack(float duration)
    {
        if (fadeImage == null) yield break;
        yield return FadeImage(fadeImage, Color.black, duration);
    }

    // ------------------------------------------------------------------ small fade helpers (they use unscaled time so they work while paused)

    private static IEnumerator FadeGroup(CanvasGroup group, float target, float duration)
    {
        float start = group.alpha;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, duration);
            group.alpha = Mathf.Lerp(start, target, t);
            yield return null;
        }
        group.alpha = target;
    }

    private static IEnumerator FadeImage(Image image, Color target, float duration)
    {
        Color start = image.color;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, duration);
            image.color = Color.Lerp(start, target, t);
            yield return null;
        }
        image.color = target;
    }

    private static IEnumerator FadeText(TMP_Text text, float target, float duration)
    {
        float start = text.alpha;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, duration);
            text.alpha = Mathf.Lerp(start, target, t);
            yield return null;
        }
        text.alpha = target;
    }
}
