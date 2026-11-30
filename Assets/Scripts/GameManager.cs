using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// The "brain" of the game. It knows the current state (intro, playing, paused...),
/// scores every decision, and decides when you WIN or LOSE.
///
/// RULES:
///   Real + Present  -> correct
///   Fake + Lock     -> correct
///   Real + Lock     -> wrong, -1 sanity
///   Fake + Present  -> wrong, -1 sanity AND +1 danger
/// WIN:  all doors checked before 4 AM with sanity above 0.
/// DEMON: sanity 0 OR danger 3 releases the Demon. Run to the Warden's Room to survive (only once!).
/// LOSE: caught by the Demon, found in the Warden's Room (not under the bed), a 2nd Demon release,
///       or 4 AM with doors left. Every loss plays the same death scene (JumpScare.PlayDeath).
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState { Intro, Playing, Chase, Paused, JumpScare, Ended }

    [Header("Scenes")]
    [SerializeField] private string mainMenuScene = "MainMenu";

    [Header("Testing (turn OFF before presenting / for the real game)")]
    [Tooltip("ON = (1) after a wrong decision the subtitle names the clue you missed, and (2) the end screen shows a Night Report of every room. Only for testing.")]
    [SerializeField] private bool testingMode = false; // tick in the Inspector to test (clue labels, hints, Night Report)

    [Header("Intro")]
    [SerializeField] private float introMinSeconds = 2.5f; // can't skip the note before this

    [Header("Batteries (set by the builder)")]
    [SerializeField] private GameObject batteryPrefab;
    [SerializeField] private Transform[] batterySpawnPoints;
    [SerializeField] private int minBatteries = 2;
    [SerializeField] private int maxBatteries = 3;

    public GameState State { get; private set; } = GameState.Intro;

    /// <summary>True while testing (shows clue labels, hints and the Night Report).</summary>
    public bool TestingMode => testingMode;

    /// <summary>The door whose student is waiting for a 1 / 2 decision (null if none).</summary>
    public DoorInteraction ActiveDoor { get; private set; }

    private int correctCount;
    private int wrongCount;
    private int doorsChecked;
    private float introTimer;
    private bool introContinueShown;
    private GameState stateBeforePause;
    private bool escapeUsed;   // you can only escape the Demon ONCE per night

    // What you decided for each room (room number -> true = Present, false = Locked). For the Night Report.
    private readonly Dictionary<int, bool> decisions = new Dictionary<int, bool>();

    private void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        FlickerLight.Blackout = false;

        // VSync: show frames in step with the monitor, so movement looks evenly smooth.
        QualitySettings.vSyncCount = 1;
    }

    private void Start()
    {
        State = GameState.Intro;
        LockCursor(true);
        SpawnBatteries();

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowIntro(true);
            UIManager.Instance.SetRooms(0, TotalDoors);
        }
    }

    private int TotalDoors => StudentManager.Instance != null ? StudentManager.Instance.DoorCount : 10;

    private void Update()
    {
        if (State == GameState.Intro) UpdateIntro();
    }

    // ------------------------------------------------------------------ intro

    private void UpdateIntro()
    {
        introTimer += Time.deltaTime;
        if (introTimer < introMinSeconds) return;

        if (!introContinueShown)
        {
            introContinueShown = true;
            if (UIManager.Instance != null) UIManager.Instance.ShowIntroContinue();
        }

        // ESC is ignored here because it is the pause key.
        bool keyPressed = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame
                          && !Keyboard.current.escapeKey.wasPressedThisFrame;
        bool clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        if (keyPressed || clicked) BeginNight();
    }

    private void BeginNight()
    {
        State = GameState.Playing;
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowIntro(false);
            string night = NightRandomizer.Instance != null ? "Night " + NightRandomizer.Instance.NightNumber + ".  " : "";
            UIManager.Instance.ShowSubtitle(night + "2:00 AM. Knock on every door. If something goes wrong... the Warden's Room is right behind you.", 6f);
        }
        if (ClockManager.Instance != null) ClockManager.Instance.StartClock();
        if (AudioManager.Instance != null) AudioManager.Instance.StartAmbience();
    }

    // ------------------------------------------------------------------ doors

    public void SetActiveDoor(DoorInteraction door) { ActiveDoor = door; }

    public void ClearActiveDoor(DoorInteraction door)
    {
        if (ActiveDoor == door) ActiveDoor = null;
    }

    /// <summary>DoorInteraction calls this after the door closes.</summary>
    public void OnDecisionMade(Student student, bool markedPresent)
    {
        if (State != GameState.Playing) return;

        bool isFake = student.IsFake;
        bool correct = (markedPresent && !isFake) || (!markedPresent && isFake);
        decisions[student.RoomNumber] = markedPresent;
        SanityManager sanity = SanityManager.Instance;

        if (correct)
        {
            correctCount++;
        }
        else
        {
            wrongCount++;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayStinger();

            if (sanity != null) sanity.LoseSanity();

            if (markedPresent && isFake)
            {
                // You let a fake in...
                if (sanity != null) sanity.RaiseDanger();
                if (UIManager.Instance != null) UIManager.Instance.ShowSubtitle("(Something laughs behind the door of room " + student.RoomNumber + ".)" + (testingMode ? "  " + student.GetHint() : ""), 5f);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayLaugh(student.transform.position, 4f); // as long as the subtitle
            }
            else
            {
                // You locked out a real student...
                if (UIManager.Instance != null) UIManager.Instance.ShowSubtitle("(You hear someone crying in room " + student.RoomNumber + ".)" + (testingMode ? "  He was a real student." : ""), 5f);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayCry(student.transform.position, 4f);
            }
        }

        doorsChecked++;
        if (Register.Instance != null) Register.Instance.MarkRoom(student.RoomNumber, markedPresent);
        if (UIManager.Instance != null) UIManager.Instance.SetRooms(doorsChecked, TotalDoors);

        // Too many mistakes? (sanity gone OR 3 fakes let in) -> the Demon is released.
        bool demonReleased = sanity != null && (sanity.IsDangerMax || sanity.IsInsane);
        if (demonReleased)
        {
            if (!escapeUsed)
            {
                StartDemonChase();   // first time: you get ONE chance to run and hide
            }
            else
            {
                Lose("You already escaped it once. There was no second chance.", "IT CAME BACK.", false);
            }
        }
        else if (doorsChecked >= TotalDoors)
        {
            Win();
        }
    }

    /// <summary>
    /// Called when sanity is lost OUTSIDE a door decision (e.g. the Book Head Monster reached you):
    /// releases the Demon if sanity has hit 0.
    /// </summary>
    public void CheckForDemon()
    {
        if (State != GameState.Playing) return;
        SanityManager sanity = SanityManager.Instance;
        if (sanity == null || !(sanity.IsInsane || sanity.IsDangerMax)) return;
        if (!escapeUsed) StartDemonChase();
        else Lose("You already escaped it once. There was no second chance.", "IT CAME BACK.", false);
    }

    /// <summary>ClockManager calls this at 4:00 AM.</summary>
    public void OnTimeUp()
    {
        if (State != GameState.Playing) return;
        if (doorsChecked < TotalDoors) Lose("4:00 AM. The register was never finished.", "4:00 AM", true);
    }

    // ------------------------------------------------------------------ win / lose

    private void Win()
    {
        State = GameState.Ended;
        if (ClockManager.Instance != null) ClockManager.Instance.StopClock();
        if (HorrorEffects.Instance != null) HorrorEffects.Instance.StopAllScares();
        if (PlayerController.Instance != null) PlayerController.Instance.ControlsEnabled = false;
        if (Register.Instance != null) Register.Instance.Close();
        LockCursor(false);
        if (UIManager.Instance != null)
            UIManager.Instance.ShowEndScreen(true, correctCount, wrongCount, "The sun rises over the hostel. Every room is accounted for.", BuildNightReport());
    }

    /// <summary>title = big text at the start of the death scene, chime = the clock strikes 4.</summary>
    private void Lose(string reason, string title, bool chime)
    {
        BeginDeathScene();
        if (JumpScare.Instance != null) JumpScare.Instance.PlayDeath(title, chime, () => ShowGameOver(reason));
        else ShowGameOver(reason);
    }

    /// <summary>The death scene is starting: freeze the clock, hide the HUD, stop the random scares.</summary>
    public void BeginDeathScene()
    {
        if (State == GameState.JumpScare || State == GameState.Ended) return;
        State = GameState.JumpScare;
        EndCommon();
    }

    /// <summary>
    /// THE DEMON IS RELEASED. The player can still move: run back to the Warden's Room and hide!
    /// </summary>
    private void StartDemonChase()
    {
        State = GameState.Chase;
        escapeUsed = true;
        if (ClockManager.Instance != null) ClockManager.Instance.StopClock();
        if (Register.Instance != null) Register.Instance.Close();
        if (JumpScare.Instance != null) JumpScare.Instance.StartChase(OnCaughtByDemon, OnEscapedDemon);
        else ShowGameOver("It caught you before you reached the Warden's Room.");
    }

    /// <summary>The death scene has finished: show the end screen with the reason.</summary>
    private void OnCaughtByDemon(string reason)
    {
        BeginDeathScene();
        ShowGameOver(reason);
    }

    /// <summary>The player hid in the Warden's Room and survived. The night goes on...</summary>
    private void OnEscapedDemon()
    {
        if (SanityManager.Instance != null) SanityManager.Instance.RestoreAfterEscape();
        State = GameState.Playing;
        if (ClockManager.Instance != null) ClockManager.Instance.StartClock();
        if (UIManager.Instance != null) UIManager.Instance.ShowAlert("It's gone... for now.  One more mistake and it won't stop.", 5f);

        // If that was the last room, you've finished the night.
        if (doorsChecked >= TotalDoors) Win();
    }

    private void EndCommon()
    {
        if (ClockManager.Instance != null) ClockManager.Instance.StopClock();
        if (HorrorEffects.Instance != null) HorrorEffects.Instance.StopAllScares();
        if (Register.Instance != null) Register.Instance.Close();
        if (UIManager.Instance != null) UIManager.Instance.SetHudVisible(false);
    }

    private void ShowGameOver(string reason)
    {
        State = GameState.Ended;
        LockCursor(false);
        if (UIManager.Instance != null) UIManager.Instance.ShowEndScreen(false, correctCount, wrongCount, reason, BuildNightReport());
    }

    // ------------------------------------------------------------------ night report

    /// <summary>
    /// The review shown at the end: every room, who was really there, the fake's clue,
    /// what you decided and whether it was right. (Rich-text tags colour it and line up the columns.)
    /// </summary>
    private string BuildNightReport()
    {
        StudentManager sm = StudentManager.Instance;
        if (sm == null || !testingMode) return ""; // real game: no report

        const string green = "#8fae8b", red = "#c0544a", grey = "#8a867c";
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.Append("<b><color=#c9c2b0>NIGHT REPORT</color></b>");
        // Tonight's phone rules
        List<string> rules = new List<string>();
        foreach (NightRule r in sm.ActiveRules) if (r.Announced) rules.Add(r.RegisterNote);
        if (rules.Count > 0) sb.Append("<size=80%><color=" + grey + ">     Phone rules: " + string.Join("  /  ", rules) + "</color></size>");
        sb.Append("\n");
        sb.Append("<size=80%><color=" + grey + ">ROOM<pos=8%>NAME<pos=30%>WHO WAS THERE<pos=74%>YOU<pos=87%>RESULT</color></size>\n");

        foreach (StudentManager.RegisterEntry entry in sm.RegisterEntries)
        {
            Student s = sm.GetStudent(entry.roomNumber);
            bool fake = s != null && s.IsFake;
            string truth = fake ? "<color=" + red + ">FAKE</color> - " + s.GetHint() : "real student";

            string you, result;
            if (decisions.TryGetValue(entry.roomNumber, out bool present))
            {
                you = present ? "Present" : "Locked";
                bool right = present != fake;
                result = right ? "<color=" + green + ">correct</color>" : "<color=" + red + ">WRONG</color>";
            }
            else
            {
                you = "-";
                result = "<color=" + grey + ">not checked</color>";
            }

            sb.Append(entry.roomNumber).Append("<pos=8%>").Append(entry.fullName)
              .Append("<pos=30%>").Append(truth)
              .Append("<pos=74%>").Append(you)
              .Append("<pos=87%>").Append(result).Append("\n");
        }
        return sb.ToString();
    }

    // ------------------------------------------------------------------ pause / scenes

    public void TogglePause()
    {
        if (State == GameState.Playing || State == GameState.Intro || State == GameState.Chase)
        {
            stateBeforePause = State;
            State = GameState.Paused;
            Time.timeScale = 0f;        // freezes everything that uses Time.deltaTime
            AudioListener.pause = true; // freezes all sound
            LockCursor(false);
            if (UIManager.Instance != null) UIManager.Instance.ShowPause(true);
        }
        else if (State == GameState.Paused)
        {
            State = stateBeforePause;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            LockCursor(true);
            if (UIManager.Instance != null) UIManager.Instance.ShowPause(false);
        }
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void QuitToMenu()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(mainMenuScene);
    }

    private static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    // ------------------------------------------------------------------ batteries

    /// <summary>Puts 2-3 spare batteries on random spawn points along the corridor.</summary>
    private void SpawnBatteries()
    {
        if (batteryPrefab == null || batterySpawnPoints == null || batterySpawnPoints.Length == 0) return;

        List<Transform> points = new List<Transform>(batterySpawnPoints);
        int count = Mathf.Min(points.Count, Random.Range(minBatteries, maxBatteries + 1));
        for (int i = 0; i < count; i++)
        {
            int pick = Random.Range(0, points.Count);
            Transform point = points[pick];
            points.RemoveAt(pick);
            if (point != null) Instantiate(batteryPrefab, point.position, Quaternion.Euler(0f, Random.Range(0f, 360f), 90f));
        }
    }
}
