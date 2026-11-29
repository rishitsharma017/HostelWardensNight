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

    public void SetClock(string text) { if (clockText != null) clockText.text = text; }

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
