using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using U = HostelBuilderUtils;

/// <summary>
/// Builds all the UI (HUD, register page, intro note, pause menu, end screens, main menu)
/// out of Canvas + Image + TextMeshPro objects, and wires them into UIManager / Register / MainMenu.
/// Style: minimal horror - typewriter font, faded off-white text, no bright colours.
/// </summary>
public static class HostelUIBuilder
{
    // Colour palette
    static readonly Color OffWhite = new Color(0.84f, 0.81f, 0.73f, 1f);
    static readonly Color Dim = new Color(0.62f, 0.6f, 0.54f, 0.85f);
    static readonly Color Ink = new Color(0.13f, 0.12f, 0.12f, 0.92f);
    static readonly Color RedInk = new Color(0.45f, 0.11f, 0.09f, 0.9f);

    static TMP_FontAsset font;

    // =====================================================================================
    // GAME UI
    // =====================================================================================

    public static void BuildGameUI(HostelAssets a, out UIManager uiManager)
    {
        font = a.font;
        Canvas canvas = CreateCanvas("UI");
        Transform root = canvas.transform;
        CreateEventSystem();

        uiManager = canvas.gameObject.AddComponent<UIManager>();
        Register register = canvas.gameObject.AddComponent<Register>();

        // ---------------- HUD ----------------
        GameObject hud = Panel("HUD", root, Color.clear);
        CanvasGroup hudGroup = hud.AddComponent<CanvasGroup>();
        hudGroup.blocksRaycasts = false;

        TMP_Text clock = Text("Clock", hud.transform, "2:00 AM", 44, OffWhite, TextAlignmentOptions.TopLeft);
        Place(clock.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -36), new Vector2(420, 60));

        TMP_Text rooms = Text("RoomsChecked", hud.transform, "Rooms checked  0 / 10", 22, Dim, TextAlignmentOptions.TopLeft);
        Place(rooms.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(50, -92), new Vector2(420, 34));

        TMP_Text sanity = Text("Sanity", hud.transform, "SANITY   O O O", 26, OffWhite, TextAlignmentOptions.TopRight);
        Place(sanity.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-48, -40), new Vector2(420, 40), new Vector2(1, 1));

        TMP_Text batteryLabel = Text("BatteryLabel", hud.transform, "BATTERY", 18, Dim, TextAlignmentOptions.BottomLeft);
        Place(batteryLabel.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(48, 62), new Vector2(240, 26), new Vector2(0, 0));

        Image batteryFrame = ImageObj("BatteryFrame", hud.transform, new Color(0f, 0f, 0f, 0.55f));
        Place(batteryFrame.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(48, 44), new Vector2(230, 12), new Vector2(0, 0));
        Image batteryFill = ImageObj("BatteryFill", batteryFrame.transform, new Color(0.78f, 0.76f, 0.68f, 0.85f));
        RectTransform fillRT = batteryFill.rectTransform;
        fillRT.anchorMin = Vector2.zero; fillRT.anchorMax = Vector2.one;
        fillRT.offsetMin = new Vector2(2, 2); fillRT.offsetMax = new Vector2(-2, -2);
        fillRT.pivot = new Vector2(0, 0.5f);

        Image crosshair = ImageObj("Crosshair", hud.transform, new Color(0.85f, 0.82f, 0.75f, 0.35f));
        Place(crosshair.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4, 4));

        TMP_Text prompt = Text("Prompt", hud.transform, "", 26, OffWhite, TextAlignmentOptions.Center);
        Place(prompt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(1200, 50));

        // ---------------- Subtitles ----------------
        GameObject subs = Panel("Subtitles", root, Color.clear);
        CanvasGroup subsGroup = subs.AddComponent<CanvasGroup>();
        subsGroup.blocksRaycasts = false;
        TMP_Text subtitle = Text("SubtitleText", subs.transform, "", 34, new Color(0.88f, 0.86f, 0.8f, 1f), TextAlignmentOptions.Center);
        subtitle.fontStyle = FontStyles.Italic;
        subtitle.textWrappingMode = TextWrappingModes.Normal;
        Place(subtitle.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(1400, 120));

        // ---------------- Alert (big red warning) ----------------
        TMP_Text alert = Text("Alert", root, "", 48, new Color(0.72f, 0.12f, 0.09f, 1f), TextAlignmentOptions.Center);
        alert.textWrappingMode = TextWrappingModes.Normal;
        alert.fontStyle = FontStyles.Bold;
        Place(alert.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(1500, 140));

        // ---------------- Register page ----------------
        GameObject page = new GameObject("RegisterPage", typeof(RectTransform));
        page.transform.SetParent(root, false);
        Image paper = page.AddComponent<Image>();
        paper.sprite = a.paperSprite;
        paper.color = a.paperSprite != null ? Color.white : new Color(0.8f, 0.76f, 0.64f);
        paper.raycastTarget = false;
        Place(paper.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(HostelTextures.PaperWidth, HostelTextures.PaperHeight));
        paper.rectTransform.localRotation = Quaternion.Euler(0, 0, -1.5f); // slightly crooked, like it was tossed on a desk
        CanvasGroup pageGroup = page.AddComponent<CanvasGroup>();

        TMP_Text title = Text("Title", page.transform, "HOSTEL REGISTER", 46, Ink, TextAlignmentOptions.Top);
        PlaceTop(title.rectTransform, 62, 60);
        TMP_Text sub = Text("Subtitle", page.transform, "Block C  -  Ground Floor            Night check: 2:00 AM", 20, new Color(0.2f, 0.2f, 0.22f, 0.85f), TextAlignmentOptions.Top);
        PlaceTop(sub.rectTransform, 128, 30);
        TMP_Text header = Text("Header", page.transform, "<b>ROOM</b><pos=13%><b>PHOTO</b><pos=31%><b>NAME</b><pos=79%><b>NOTE</b>", 20, new Color(0.2f, 0.2f, 0.22f, 0.9f), TextAlignmentOptions.TopLeft);
        PlaceRows(header.rectTransform, 200, 30);

        TMP_Text entries = Text("Entries", page.transform, "", 24, Ink, TextAlignmentOptions.TopLeft);
        entries.lineSpacingAdjustment = 0f;
        entries.richText = true;
        PlaceRows(entries.rectTransform, HostelTextures.FirstRowTop, HostelTextures.RowHeight * 11);
        U.SetFloat(register, "lineHeight", HostelTextures.RowHeight);
        // Force every line to the ruled-line spacing of the paper texture.
        entries.text = "";
        U.Set(register, "entriesText", entries);

        // ID photos: one small "pasted-in" photo per row, between the room number and the name.
        const int registerRows = 10;   // one row per room
        RawImage[] photos = new RawImage[registerRows];
        Button[] photoButtons = new Button[registerRows];
        System.Random tilt = new System.Random(3);
        for (int i = 0; i < photos.Length; i++)
        {
            float rowTop = HostelTextures.FirstRowTop + i * HostelTextures.RowHeight + 3f;
            Image frame = ImageObj("PhotoFrame_" + (i + 1), page.transform, new Color(0.93f, 0.9f, 0.82f, 1f));
            RectTransform frt = frame.rectTransform;
            frt.anchorMin = frt.anchorMax = new Vector2(0f, 1f);
            frt.pivot = new Vector2(0.5f, 0.5f);
            frt.sizeDelta = new Vector2(44f, 44f);
            // Centred on the text line (the text's middle is ~12 px below the row top).
            frt.anchoredPosition = new Vector2(HostelTextures.MarginX + 18f + 0.13f * 596f + 28f, -(rowTop + 9f));
            frt.localRotation = Quaternion.Euler(0f, 0f, (float)(tilt.NextDouble() * 3.0 - 1.5)); // only slightly crooked
            frame.raycastTarget = true;
            Button btn = frame.gameObject.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.highlightedColor = new Color(1f, 0.85f, 0.6f);   // glows a little when the mouse is over it
            cb.pressedColor = new Color(0.8f, 0.7f, 0.5f);
            btn.colors = cb;
            photoButtons[i] = btn;

            GameObject pic = new GameObject("Photo", typeof(RectTransform));
            pic.transform.SetParent(frame.transform, false);
            RawImage raw = pic.AddComponent<RawImage>();
            raw.color = new Color(0f, 0f, 0f, 0f); // invisible until the photo is taken
            raw.raycastTarget = false;
            RectTransform prt = raw.rectTransform;
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
            prt.offsetMin = new Vector2(3f, 3f); prt.offsetMax = new Vector2(-3f, -3f);
            photos[i] = raw;
        }
        U.SetArray(register, "photos", photos);
        U.SetArray(register, "photoButtons", photoButtons);

        TMP_Text clickHint = Text("ClickHint", page.transform, "click a photo to enlarge it", 16, new Color(0.2f, 0.2f, 0.22f, 0.7f), TextAlignmentOptions.Top);
        clickHint.fontStyle = FontStyles.Italic;
        PlaceTop(clickHint.rectTransform, 172, 22);

        // Big photo panel, to the right of the register page (like a photo card held up next to it).
        Image zoom = ImageObj("PhotoZoom", root, new Color(0.9f, 0.86f, 0.76f, 1f));
        zoom.raycastTarget = true;
        RectTransform zrt = zoom.rectTransform;
        zrt.anchorMin = zrt.anchorMax = zrt.pivot = new Vector2(0.5f, 0.5f);
        zrt.anchoredPosition = new Vector2(600f, 20f);
        zrt.sizeDelta = new Vector2(420f, 520f);
        zrt.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
        Button zoomClose = zoom.gameObject.AddComponent<Button>();

        GameObject zp = new GameObject("BigPhoto", typeof(RectTransform));
        zp.transform.SetParent(zoom.transform, false);
        RawImage zoomPhoto = zp.AddComponent<RawImage>();
        zoomPhoto.raycastTarget = false;
        RectTransform zprt = zoomPhoto.rectTransform;
        zprt.anchorMin = zprt.anchorMax = new Vector2(0.5f, 1f);
        zprt.pivot = new Vector2(0.5f, 1f);
        zprt.anchoredPosition = new Vector2(0f, -20f);
        zprt.sizeDelta = new Vector2(380f, 380f);

        TMP_Text zoomCaption = Text("Caption", zoom.transform, "", 28, Ink, TextAlignmentOptions.Center);
        RectTransform zcrt = zoomCaption.rectTransform;
        zcrt.anchorMin = new Vector2(0f, 0f); zcrt.anchorMax = new Vector2(1f, 0f);
        zcrt.pivot = new Vector2(0.5f, 0f);
        zcrt.anchoredPosition = new Vector2(0f, 22f);
        zcrt.sizeDelta = new Vector2(0f, 90f);
        TMP_Text zoomHint = Text("Hint", zoom.transform, "(click to close)", 15, new Color(0.2f, 0.2f, 0.22f, 0.7f), TextAlignmentOptions.Center);
        RectTransform zhrt = zoomHint.rectTransform;
        zhrt.anchorMin = new Vector2(0f, 0f); zhrt.anchorMax = new Vector2(1f, 0f);
        zhrt.pivot = new Vector2(0.5f, 0f);
        zhrt.anchoredPosition = new Vector2(0f, 4f);
        zhrt.sizeDelta = new Vector2(0f, 22f);

        // The zoom panel lives inside the register page group so it fades with it.
        zoom.transform.SetParent(page.transform, true);
        U.Set(register, "zoomPanel", zoom.gameObject);
        U.Set(register, "zoomPhoto", zoomPhoto);
        U.Set(register, "zoomCaption", zoomCaption);
        U.Set(register, "zoomCloseButton", zoomClose);

        // Tonight's phone rules get written here in red pen (empty until the phone rings).
        TMP_Text rules = Text("PhoneRules", page.transform, "", 19, RedInk, TextAlignmentOptions.Top);
        rules.fontStyle = FontStyles.Italic;
        rules.textWrappingMode = TextWrappingModes.Normal;
        PlaceTop(rules.rectTransform, 758, 50);
        U.Set(register, "rulesText", rules);

        TMP_Text footer = Text("Footer", page.transform, "Trust the register, not the faces.", 24, RedInk, TextAlignmentOptions.Top);
        footer.fontStyle = FontStyles.Italic;
        PlaceTop(footer.rectTransform, 812, 36);
        TMP_Text close = Text("CloseHint", page.transform, "[TAB] close", 16, new Color(0.2f, 0.2f, 0.22f, 0.7f), TextAlignmentOptions.Top);
        PlaceTop(close.rectTransform, 856, 24);

        U.Set(register, "pageGroup", pageGroup);

        // ---------------- Flash + fade overlays ----------------
        Image flash = FullScreenImage("Flash", root, Color.clear);
        Image fade = FullScreenImage("Fade", root, Color.clear);

        // ---------------- Intro note ----------------
        Image introBg = FullScreenImage("IntroNote", root, new Color(0.01f, 0.01f, 0.012f, 1f));
        CanvasGroup introGroup = introBg.gameObject.AddComponent<CanvasGroup>();
        Image introVignette = FullScreenImage("Vignette", introBg.transform, Color.white);
        introVignette.sprite = a.vignetteSprite;
        if (a.vignetteSprite == null) introVignette.color = Color.clear;

        TMP_Text noteFrom = Text("NoteFrom", introBg.transform, "Note from the old warden", 26, Dim, TextAlignmentOptions.Center);
        noteFrom.fontStyle = FontStyles.Italic;
        Place(noteFrom.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(1200, 40));
        TMP_Text note = Text("Note", introBg.transform, "\"Do the 2 AM room check.\nTrust the register, not the faces.\"", 50, OffWhite, TextAlignmentOptions.Center);
        note.lineSpacing = 20f;
        Place(note.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1500, 200));
        TMP_Text controls = Text("Controls", introBg.transform,
            "WASD move   |   SHIFT sprint   |   F flashlight   |   E knock   |   TAB register\n1 mark present   |   2 lock door   |   ESC pause", 20, Dim, TextAlignmentOptions.Center);
        controls.lineSpacing = 25f;
        Place(controls.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 200), new Vector2(1500, 80));
        TMP_Text cont = Text("Continue", introBg.transform, "click or press any key to begin", 22, OffWhite, TextAlignmentOptions.Center);
        Place(cont.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(800, 40));

        // ---------------- Pause menu ----------------
        Image pause = FullScreenImage("PauseMenu", root, new Color(0f, 0f, 0f, 0.78f));
        pause.raycastTarget = true;
        TMP_Text pauseTitle = Text("Title", pause.transform, "PAUSED", 64, OffWhite, TextAlignmentOptions.Center);
        Place(pauseTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(800, 90));
        Button resume = MakeButton("ResumeButton", pause.transform, "Resume", new Vector2(0, 20));
        Button pauseQuit = MakeButton("QuitButton", pause.transform, "Quit", new Vector2(0, -70));

        // ---------------- End screen ----------------
        GameObject end = Panel("EndScreen", root, Color.clear);
        CanvasGroup endGroup = end.AddComponent<CanvasGroup>();
        TMP_Text endTitle = Text("Title", end.transform, "Game Over", 78, OffWhite, TextAlignmentOptions.Center);
        Place(endTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 400), new Vector2(1600, 110));
        TMP_Text endStats = Text("Stats", end.transform, "", 28, Dim, TextAlignmentOptions.Top);
        endStats.textWrappingMode = TextWrappingModes.Normal;
        Place(endStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 295), new Vector2(1400, 90));

        // The Night Report: a dark panel with one line per room.
        Image reportBg = ImageObj("ReportPanel", end.transform, new Color(0f, 0f, 0f, 0.55f));
        Place(reportBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 25), new Vector2(1500, 440));
        TMP_Text report = Text("NightReport", reportBg.transform, "", 23, OffWhite, TextAlignmentOptions.TopLeft);
        report.richText = true;
        report.lineSpacing = 12f;
        RectTransform rrt = report.rectTransform;
        rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one;
        rrt.offsetMin = new Vector2(36, 20); rrt.offsetMax = new Vector2(-36, -20);
        Button restart = MakeButton("RestartButton", end.transform, "Restart", new Vector2(-200, -290));
        Button endQuit = MakeButton("QuitButton", end.transform, "Quit", new Vector2(200, -290));

        // ---------------- Wire everything into UIManager ----------------
        U.Set(uiManager, "hudGroup", hudGroup);
        U.Set(uiManager, "clockText", clock);
        U.Set(uiManager, "roomsText", rooms);
        U.Set(uiManager, "sanityText", sanity);
        U.Set(uiManager, "batteryFill", fillRT);
        U.Set(uiManager, "batteryFillImage", batteryFill);
        U.Set(uiManager, "promptText", prompt);
        U.Set(uiManager, "subtitleGroup", subsGroup);
        U.Set(uiManager, "subtitleText", subtitle);
        U.Set(uiManager, "alertText", alert);
        U.Set(uiManager, "introGroup", introGroup);
        U.Set(uiManager, "introContinueText", cont);
        U.Set(uiManager, "pausePanel", pause.gameObject);
        U.Set(uiManager, "resumeButton", resume);
        U.Set(uiManager, "pauseQuitButton", pauseQuit);
        U.Set(uiManager, "endGroup", endGroup);
        U.Set(uiManager, "endTitleText", endTitle);
        U.Set(uiManager, "endStatsText", endStats);
        U.Set(uiManager, "reportText", report);
        U.Set(uiManager, "restartButton", restart);
        U.Set(uiManager, "endQuitButton", endQuit);
        U.Set(uiManager, "flashImage", flash);
        U.Set(uiManager, "fadeImage", fade);
    }

    // =====================================================================================
    // MAIN MENU UI
    // =====================================================================================

    public static void BuildMenuUI(HostelAssets a, Transform menuCamera)
    {
        font = a.font;
        Canvas canvas = CreateCanvas("MenuUI");
        Transform root = canvas.transform;
        CreateEventSystem();

        Image vignette = FullScreenImage("Vignette", root, Color.white);
        vignette.sprite = a.vignetteSprite;
        if (a.vignetteSprite == null) vignette.color = new Color(0, 0, 0, 0.4f);

        // Dark band on the left so the text is readable over the corridor.
        // Dark on the left behind the text, fading SMOOTHLY into the corridor (no hard edge).
        Image band = ImageObj("LeftShade", root, a.sideFadeSprite != null ? Color.white : new Color(0f, 0f, 0f, 0.55f));
        band.sprite = a.sideFadeSprite;
        RectTransform bandRT = band.rectTransform;
        bandRT.anchorMin = new Vector2(0, 0); bandRT.anchorMax = new Vector2(0.62f, 1);
        bandRT.offsetMin = Vector2.zero; bandRT.offsetMax = Vector2.zero;
        band.raycastTarget = false;

        TMP_Text title = Text("Title", root, "Hostel Warden's\nNight", 92, OffWhite, TextAlignmentOptions.TopLeft);
        title.lineSpacing = -10f;
        Place(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(120, -170), new Vector2(1000, 260));

        TMP_Text tagline = Text("Tagline", root, "Block C.  2:00 AM.  Eight doors.  Not all of them are students.", 24, Dim, TextAlignmentOptions.TopLeft);
        tagline.fontStyle = FontStyles.Italic;
        tagline.textWrappingMode = TextWrappingModes.Normal;
        Place(tagline.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(124, -440), new Vector2(640, 80));

        Button play = MakeButton("PlayButton", root, "Play", Vector2.zero);
        Place((RectTransform)play.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(124, -80), new Vector2(320, 66), new Vector2(0, 0.5f));
        Button quit = MakeButton("QuitButton", root, "Quit", Vector2.zero);
        Place((RectTransform)quit.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(124, -164), new Vector2(320, 66), new Vector2(0, 0.5f));

        TMP_Text footer = Text("Footer", root, "Headphones recommended.", 18, new Color(0.5f, 0.48f, 0.44f, 0.8f), TextAlignmentOptions.BottomLeft);
        Place(footer.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(124, 60), new Vector2(600, 30), new Vector2(0, 0));

        Image fade = FullScreenImage("Fade", root, Color.black);

        MainMenu menu = canvas.gameObject.AddComponent<MainMenu>();
        U.Set(menu, "playButton", play);
        U.Set(menu, "quitButton", quit);
        U.Set(menu, "menuCamera", menuCamera);
        U.Set(menu, "fadeImage", fade);
    }

    // =====================================================================================
    // HELPERS
    // =====================================================================================

    static Canvas CreateCanvas(string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    /// <summary>The EventSystem lets buttons be clicked. It must use the NEW Input System module.</summary>
    static void CreateEventSystem()
    {
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        InputSystemUIInputModule module = es.AddComponent<InputSystemUIInputModule>();

        // Use the Input System's SAVED default actions asset, so the mouse/keyboard actions are
        // stored in the scene. (AssignDefaultActions() only makes them in memory, so they'd be lost.)
        const string path = "Packages/com.unity.inputsystem/InputSystem/Runtime/Plugins/PlayerInput/DefaultInputActions.inputactions";
        UnityEngine.InputSystem.InputActionAsset asset = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(path);
        if (asset == null)
        {
            Debug.LogWarning("[Hostel Builder] Default UI input actions not found - buttons may not be clickable.");
            module.AssignDefaultActions();
            return;
        }
        UnityEngine.InputSystem.InputActionReference[] refs = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<UnityEngine.InputSystem.InputActionReference>().ToArray();

        module.actionsAsset = asset;
        module.point = FindRef(refs, "UI/Point");
        module.leftClick = FindRef(refs, "UI/Click");
        module.rightClick = FindRef(refs, "UI/RightClick");
        module.middleClick = FindRef(refs, "UI/MiddleClick");
        module.scrollWheel = FindRef(refs, "UI/ScrollWheel");
        module.move = FindRef(refs, "UI/Navigate");
        module.submit = FindRef(refs, "UI/Submit");
        module.cancel = FindRef(refs, "UI/Cancel");
        module.trackedDevicePosition = FindRef(refs, "UI/TrackedDevicePosition");
        module.trackedDeviceOrientation = FindRef(refs, "UI/TrackedDeviceOrientation");
    }

    /// <summary>Finds the saved action reference for e.g. "UI/Click".</summary>
    static UnityEngine.InputSystem.InputActionReference FindRef(UnityEngine.InputSystem.InputActionReference[] refs, string mapSlashAction)
    {
        foreach (var r in refs)
        {
            if (r == null || r.action == null) continue;
            if (r.action.actionMap.name + "/" + r.action.name == mapSlashAction) return r;
        }
        Debug.LogWarning("[Hostel Builder] UI action not found: " + mapSlashAction);
        return null;
    }

    static GameObject Panel(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        if (color.a > 0f)
        {
            Image img = go.AddComponent<Image>();
            img.color = color;
        }
        return go;
    }

    static Image ImageObj(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static Image FullScreenImage(string name, Transform parent, Color color)
    {
        Image img = ImageObj(name, parent, color);
        RectTransform rt = img.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        return img;
    }

    static TMP_Text Text(string name, Transform parent, string content, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = content;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        t.characterSpacing = 1.5f;
        return t;
    }

    static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot ?? new Vector2(anchorMin.x, anchorMin.y == anchorMax.y ? anchorMin.y : 0.5f);
        if (pivot == null && anchorMin == new Vector2(0.5f, 0.5f)) rt.pivot = new Vector2(0.5f, 0.5f);
        if (pivot == null && anchorMin == new Vector2(0.5f, 0f)) rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    /// <summary>Places text centred on the register page, "top" pixels down from the page's top edge.</summary>
    static void PlaceTop(RectTransform rt, float top, float height)
    {
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(0.5f, 1);
        rt.offsetMin = new Vector2(60, -top - height);
        rt.offsetMax = new Vector2(-40, -top);
    }

    /// <summary>Places text on the register page to the right of the red margin.</summary>
    static void PlaceRows(RectTransform rt, float top, float height)
    {
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(0.5f, 1);
        rt.offsetMin = new Vector2(HostelTextures.MarginX + 18, -top - height);
        rt.offsetMax = new Vector2(-50, -top);
    }

    static Button MakeButton(string name, Transform parent, string label, Vector2 pos)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = Color.white;
        Button b = go.AddComponent<Button>();
        ColorBlock colors = b.colors;
        colors.normalColor = new Color(0.06f, 0.06f, 0.06f, 0.55f);
        colors.highlightedColor = new Color(0.22f, 0.2f, 0.18f, 0.85f);
        colors.pressedColor = new Color(0.32f, 0.09f, 0.07f, 0.9f);
        colors.selectedColor = new Color(0.06f, 0.06f, 0.06f, 0.55f);
        colors.fadeDuration = 0.15f;
        b.colors = colors;
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(360, 70);

        TMP_Text t = Text("Label", go.transform, label, 32, OffWhite, TextAlignmentOptions.Center);
        RectTransform trt = t.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        return b;
    }
}
