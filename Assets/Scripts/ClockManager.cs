using UnityEngine;

/// <summary>
/// The in-game clock: runs from 2:00 AM to 4:00 AM.
/// By default the whole night lasts about 3 real minutes (change "Night Length Seconds" in the Inspector).
/// From 3:30 the clock turns red and you get warnings. At 4:00 AM it tells the GameManager.
/// </summary>
public class ClockManager : MonoBehaviour
{
    public static ClockManager Instance { get; private set; }

    [SerializeField] private float nightLengthSeconds = 190f; // about 3 real minutes for 10 rooms - a real race
    [SerializeField] private int startHour = 2;               // 2 AM
    [SerializeField] private int endHour = 4;                 // 4 AM

    private float elapsed;
    private bool running;
    private bool finished;
    private int lastShownMinute = -1;
    private bool warned330;
    private bool warned350;

    /// <summary>0 at 2:00 AM, 1 at 4:00 AM. HorrorEffects uses this to get creepier over time.</summary>
    public float NightProgress => Mathf.Clamp01(elapsed / Mathf.Max(1f, nightLengthSeconds));

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        UpdateDisplay(true);
    }

    public void StartClock() { running = true; }
    public void StopClock() { running = false; }

    private void Update()
    {
        if (!running || finished) return;

        elapsed += Time.deltaTime; // Time.deltaTime is 0 while paused, so the clock stops too
        UpdateDisplay(false);

        if (elapsed >= nightLengthSeconds)
        {
            finished = true;
            running = false;
            if (GameManager.Instance != null) GameManager.Instance.OnTimeUp();
        }
    }

    private void UpdateDisplay(bool force)
    {
        // Convert real seconds into game minutes after startHour.
        int totalGameMinutes = Mathf.FloorToInt(NightProgress * (endHour - startHour) * 60f);
        if (!force && totalGameMinutes == lastShownMinute) return;
        lastShownMinute = totalGameMinutes;

        int hour = startHour + totalGameMinutes / 60;
        int minute = totalGameMinutes % 60;
        string text = hour + ":" + minute.ToString("00") + " AM";

        // The last 30 game minutes: the clock slowly turns red (0 = normal, 1 = 4 AM).
        int minutesLeft = (endHour - startHour) * 60 - totalGameMinutes;
        float urgency = Mathf.Clamp01(1f - minutesLeft / 30f);
        if (UIManager.Instance != null) UIManager.Instance.SetClock(text, urgency);

        if (force) return;
        if (!warned330 && minutesLeft <= 30)
        {
            warned330 = true;
            if (UIManager.Instance != null) UIManager.Instance.ShowAlert("3:30 AM.  Hurry up.", 3f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayStinger();
        }
        if (!warned350 && minutesLeft <= 10)
        {
            warned350 = true;
            if (UIManager.Instance != null) UIManager.Instance.ShowAlert("3:50 AM.  It's almost here.", 3f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayStinger();
        }
    }
}
