using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine.UI;
using UnityEngine;

/// <summary>
/// The warden's register - an old paper notebook page listing the CORRECT name for every room.
/// TAB opens and closes it (PlayerController calls Toggle()).
/// After each check, the warden's "pen note" (present / locked) is written next to the room.
/// </summary>
public class Register : MonoBehaviour
{
    public static Register Instance { get; private set; }

    [SerializeField] private CanvasGroup pageGroup;   // the whole paper page (used to fade it)
    [SerializeField] private TMP_Text entriesText;    // the list of rooms and names
    [SerializeField] private float fadeSpeed = 8f;
    [SerializeField] private float lineHeight = 62f;  // matches the ruled lines drawn on the paper texture
    [SerializeField] private RawImage[] photos;       // one ID photo per row (room 101 first)
    [SerializeField] private TMP_Text rulesText;      // tonight's phone rules, written in red pen
    [SerializeField] private Button[] photoButtons;   // click a photo to see it big

    [Header("Big photo (zoom)")]
    [SerializeField] private GameObject zoomPanel;
    [SerializeField] private RawImage zoomPhoto;
    [SerializeField] private TMP_Text zoomCaption;
    [SerializeField] private Button zoomCloseButton;

    private bool isOpen;
    private readonly Dictionary<int, string> notes = new Dictionary<int, string>();

    public bool IsOpen => isOpen;

    private void Awake()
    {
        Instance = this;
        if (pageGroup != null)
        {
            pageGroup.alpha = 0f;
            pageGroup.blocksRaycasts = false;
        }
    }

    private void Start()
    {
        Refresh();
        RefreshPhotos();
        if (rulesText != null) rulesText.text = "";
        if (zoomPanel != null) zoomPanel.SetActive(false);
        if (zoomCloseButton != null) zoomCloseButton.onClick.AddListener(HideZoom);

        // Each photo button opens the big view of ITS row. ("index" is copied so each button remembers its own number.)
        if (photoButtons != null)
        {
            for (int i = 0; i < photoButtons.Length; i++)
            {
                int index = i;
                if (photoButtons[i] != null) photoButtons[i].onClick.AddListener(() => ShowZoom(index));
            }
        }
    }

    public void Toggle()
    {
        isOpen = !isOpen;
        if (!isOpen) HideZoom();
        if (AudioManager.Instance != null) AudioManager.Instance.PlayRegisterPage();
        Refresh();
    }

    public void Close()
    {
        isOpen = false;
        HideZoom();
    }

    /// <summary>Shows one student's photo big, with his room and name underneath.</summary>
    public void ShowZoom(int index)
    {
        if (zoomPanel == null || StudentManager.Instance == null) return;
        IReadOnlyList<StudentManager.RegisterEntry> entries = StudentManager.Instance.RegisterEntries;
        if (index < 0 || index >= entries.Count || entries[index].photo == null) return;

        zoomPanel.SetActive(true);
        zoomPhoto.texture = entries[index].photo;
        zoomPhoto.color = new Color(0.95f, 0.88f, 0.76f);
        if (zoomCaption != null) zoomCaption.text = "Room " + entries[index].roomNumber + "\n" + entries[index].fullName;
        if (AudioManager.Instance != null) AudioManager.Instance.PlayRegisterPage();
    }

    public void HideZoom()
    {
        if (zoomPanel != null) zoomPanel.SetActive(false);
    }

    /// <summary>Writes "present" or "locked" next to a room after the player decides.</summary>
    public void MarkRoom(int roomNumber, bool markedPresent)
    {
        notes[roomNumber] = markedPresent ? "<color=#2f3d5c>present</color>" : "<color=#6b1d16>locked</color>";
        Refresh();
    }

    /// <summary>Rebuilds the text on the page from the StudentManager's register.</summary>
    private void Refresh()
    {
        if (entriesText == null || StudentManager.Instance == null) return;

        StringBuilder sb = new StringBuilder();
        sb.Append("<line-height=").Append(Mathf.RoundToInt(lineHeight)).Append(">");
        foreach (StudentManager.RegisterEntry entry in StudentManager.Instance.RegisterEntries)
        {
            string note = notes.ContainsKey(entry.roomNumber) ? notes[entry.roomNumber] : "<color=#00000030>________</color>";
            // <pos=...> lines the columns up like a real table.
            sb.Append("<b>").Append(entry.roomNumber).Append("</b>");
            sb.Append("<pos=31%>").Append(entry.fullName);   // (the photo sits between room and name)
            sb.Append("<pos=79%>").Append(note);
            sb.Append("\n");
        }
        entriesText.text = sb.ToString();
    }

    private readonly List<string> ruleNotes = new List<string>();

    /// <summary>The phone calls this: writes a new rule at the bottom of the page in red pen.</summary>
    public void AddRuleNote(string note)
    {
        ruleNotes.Add(note);
        if (rulesText != null) rulesText.text = "RULES:  " + string.Join("     ", ruleNotes);
    }

    /// <summary>Puts each student's ID photo next to his name (StudentManager calls this when the photos are ready).</summary>
    public void RefreshPhotos()
    {
        if (photos == null || StudentManager.Instance == null) return;
        IReadOnlyList<StudentManager.RegisterEntry> entries = StudentManager.Instance.RegisterEntries;
        for (int i = 0; i < photos.Length; i++)
        {
            if (photos[i] == null) continue;
            Texture photo = i < entries.Count ? entries[i].photo : null;
            photos[i].texture = photo;
            // Slightly yellowed, like an old printed photo.
            photos[i].color = photo != null ? new Color(0.95f, 0.88f, 0.76f) : new Color(0f, 0f, 0f, 0f);
        }
    }

    private void Update()
    {
        if (pageGroup == null) return;
        // Smooth fade in/out. unscaledDeltaTime keeps working while paused.
        float target = isOpen ? 1f : 0f;
        pageGroup.alpha = Mathf.MoveTowards(pageGroup.alpha, target, Time.unscaledDeltaTime * fadeSpeed);
        pageGroup.blocksRaycasts = isOpen;   // photos can only be clicked while the page is open
        pageGroup.interactable = isOpen;

        // While the register is open you get a mouse cursor (to click photos); closed = mouse-look again.
        GameManager game = GameManager.Instance;
        bool inGame = game != null && (game.State == GameManager.GameState.Playing || game.State == GameManager.GameState.Chase);
        if (inGame)
        {
            CursorLockMode wanted = isOpen ? CursorLockMode.None : CursorLockMode.Locked;
            if (Cursor.lockState != wanted)
            {
                Cursor.lockState = wanted;
                Cursor.visible = isOpen;
            }
        }
    }
}
