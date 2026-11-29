using UnityEngine;

/// <summary>
/// The in-game clock: runs from 2:00 AM to 4:00 AM.
/// By default the whole night lasts 6 real minutes (change "Night Length Seconds" in the Inspector).
/// When it reaches 4:00 AM it tells the GameManager.
/// </summary>
public class ClockManager : MonoBehaviour
{
    public static ClockManager Instance { get; private set; }

    [SerializeField] private float nightLengthSeconds = 360f; // 6 real minutes
    [SerializeField] private int startHour = 2;               // 2 AM
    [SerializeField] private int endHour = 4;                 // 4 AM

    private float elapsed;
    private bool running;
    private bool finished;
    private int lastShownMinute = -1;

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

        if (UIManager.Instance != null) UIManager.Instance.SetClock(text);
    }
}
