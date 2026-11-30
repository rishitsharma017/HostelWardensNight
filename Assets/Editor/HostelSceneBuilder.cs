using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using U = HostelBuilderUtils;

/// <summary>
/// Builds the MainMenu and Game scenes.
///
/// CORRIDOR LAYOUT (seen from above, the corridor runs along the X axis):
///
///   z = +1.5  | wall | wall | 101 | wall | 102 | wall | 103 | wall | 104 | wall | 105 |
///             |  start (desk)                                      far end (monsters) |
///   z = -1.5  | wall | wall | 106 | wall | 107 | wall | 108 | wall | 109 | wall | 110 |
///             x=0                                                                 x=33
///
/// Every piece of the hospital pack is 3 m wide, so the corridor is 11 pieces long.
/// The rooms behind the doors are part of the "DoorRoom" modules.
/// </summary>
public static class HostelSceneBuilder
{
    const float Seg = 3f;            // width of one modular piece
    const int SegCount = 11;         // pieces along the corridor
    const float HalfWidth = 1.5f;    // corridor is 3 m wide
    const float CeilingY = 2.92f;
    static readonly int[] DoorSegments = { 2, 4, 6, 8, 10 };   // 5 doors per side = 10 rooms
    static float Length => Seg * SegCount;

    /// <summary>What BuildCorridor gives back.</summary>
    class CorridorResult
    {
        public List<DoorInteraction> doors = new List<DoorInteraction>();
        public List<Transform> batterySpawns = new List<Transform>();
    }

    // =====================================================================================
    // SCENES
    // =====================================================================================

    public static void BuildGameScene(HostelAssets a, string scenePath)
    {
        EditorSceneManagerNewEmpty();
        SetupRenderSettings();

        CorridorResult corridor = BuildCorridor(a, true);

        // ---------------- The old phone on the warden's desk (rings with tonight's rules) ----------------
        BuildPhone(a);

        // ---------------- Player ----------------
        GameObject player = new GameObject("Player");
        player.tag = "Player";
        player.transform.position = new Vector3(3.0f, 0.05f, 0.4f);
        player.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // facing down the corridor (+X)
        CharacterController cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.3f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.stepOffset = 0.3f;
        PlayerController pc = player.AddComponent<PlayerController>();

        GameObject pivot = U.Empty("CameraPivot", player.transform);
        pivot.transform.localPosition = new Vector3(0f, 1.62f, 0f);
        Camera cam = CreateCamera("PlayerCamera", pivot.transform);
        cam.gameObject.AddComponent<CameraShake>();

        // ---------------- Flashlight (separate object so it can lag behind the camera) ----------------
        GameObject flashGO = new GameObject("Flashlight");
        flashGO.transform.position = cam.transform.position;
        flashGO.transform.rotation = cam.transform.rotation;
        Light spot = flashGO.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.range = 22f;
        spot.spotAngle = 62f;
        spot.innerSpotAngle = 24f;
        spot.intensity = 14f; // too high = things close to you look blown-out white
        spot.color = new Color(1f, 0.94f, 0.84f);
        // The flashlight casts THE shadow you check for the "no shadow" clue: you always point it at
        // the student, so a real student's shadow lands on the wall/floor right behind him.
        spot.shadows = LightShadows.Soft;
        spot.shadowStrength = 1f;
        spot.shadowNearPlane = 0.1f;
        if (a.flashlightCookie != null) spot.cookie = a.flashlightCookie;
        UniversalAdditionalLightData spotData = spot.GetUniversalAdditionalLightData();
        spotData.softShadowQuality = SoftShadowQuality.Medium;
        // (Medium shadow-map size: sharp enough for the "no shadow" check, much cheaper than High.)
        // Smaller bias than the defaults so ears/hair don't turn into lumps.
        spotData.usePipelineSettings = false;
        spot.shadowBias = 0.04f;
        spot.shadowNormalBias = 0.25f;
        Flashlight flashlight = flashGO.AddComponent<Flashlight>();
        U.Set(flashlight, "spotLight", spot);
        U.Set(flashlight, "followTarget", cam.transform);
        U.Set(flashlight, "lensRenderer", BuildFlashlightModel(flashGO.transform));
        U.Set(flashlight, "dust", BuildBeamDust(flashGO.transform, spot.spotAngle));

        U.Set(pc, "cameraPivot", pivot.transform);
        U.Set(pc, "playerCamera", cam);
        U.Set(pc, "flashlight", flashlight);

        // ---------------- Post-processing ----------------
        Volume volume = CreateVolume(a);

        // ---------------- Monsters ----------------
        GameObject bookHead = SpawnBookHead(a, true);
        Light bookHeadLight = MakePointLight("BookHeadLight", null, new Vector3(Length - 3.2f, 2.4f, 0f), new Color(0.55f, 0.18f, 0.12f), 3f, 5f, false);

        GameObject demon = U.Spawn(a.demon, null, new Vector3(Length - 2f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f));
        if (demon != null)
        {
            demon.name = "Demon";
            // The Demon model contains a "Ball" it throws in one animation. Hide it,
            // otherwise it messes up the size measurements and floats around.
            foreach (Renderer r in demon.GetComponentsInChildren<Renderer>(true))
                if (r.gameObject.name.ToLower().Contains("ball")) r.enabled = false;
            U.FitHeight(demon, 2.4f);
            U.PlaceOnFloor(demon, Length - 2f, 0f, 0f);
            RemoveColliders(demon);
            Animator anim = demon.GetComponentInChildren<Animator>();
            if (anim == null) anim = demon.AddComponent<Animator>();
            anim.runtimeAnimatorController = a.monsterController;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        GameObject chaseStart = U.Empty("DemonChaseStart", null);
        chaseStart.transform.position = new Vector3(Length - 2f, 0f, 0f);

        // ---------------- Managers ----------------
        GameObject sys = new GameObject("GameSystems");
        GameManager gm = sys.AddComponent<GameManager>();
        StudentManager sm = sys.AddComponent<StudentManager>();
        sys.AddComponent<SanityManager>();
        sys.AddComponent<ClockManager>();
        AudioManager am = sys.AddComponent<AudioManager>();
        HorrorEffects he = sys.AddComponent<HorrorEffects>();
        JumpScare js = sys.AddComponent<JumpScare>();

        U.Set(gm, "batteryPrefab", a.batteryPrefab);
        U.SetArray(gm, "batterySpawnPoints", corridor.batterySpawns.ToArray());

        U.SetArray(sm, "studentModels", a.studentModels);
        U.Set(sm, "studentController", a.studentController);
        U.Set(sm, "redEyeMaterial", a.redEyeMaterial);
        U.SetArray(sm, "doors", corridor.doors.ToArray());

        U.Set(am, "ambienceLoop", a.ambience);
        U.SetArray(am, "tensionStingers", a.stingers);
        U.Set(am, "monsterAppearSound", a.monsterAppear);
        U.Set(am, "jumpScareSting", a.jumpScareSting);
        U.SetArray(am, "knocks", a.knocks);
        U.SetArray(am, "footsteps", a.footsteps);
        U.Set(am, "doorCreak", a.doorCreak);
        U.Set(am, "doorCreakClose", a.doorCreakClose);
        U.Set(am, "doorSlam", a.doorSlam);
        U.Set(am, "doorLock", a.doorLock);
        U.Set(am, "lightBuzz", a.lightBuzz);
        U.Set(am, "lightFlicker", a.lightFlicker);
        U.Set(am, "heartbeat", a.heartbeat);
        U.Set(am, "panicHeartbeat", a.panicHeartbeat);
        U.Set(am, "scream", a.scream);
        U.Set(am, "flashlightClick", a.flashlightClick);
        U.Set(am, "batteryPickup", a.batteryPickup);
        U.Set(am, "registerPage", a.registerPage);
        U.Set(am, "whisper", a.whisper);
        U.SetArray(am, "ratSqueaks", a.ratSqueaks);
        U.Set(am, "ratScurry", a.ratScurry);
        U.Set(am, "demonRoar", a.demonRoar);
        U.Set(am, "phoneRing", a.phoneRing);
        U.Set(am, "phonePickup", a.phonePickup);
        U.Set(am, "phoneStatic", a.phoneStatic);
        U.SetArray(am, "laughs", a.laughs);
        U.SetArray(am, "cries", a.cries);
        U.Set(am, "demonGrowl", a.demonGrowl);
        U.Set(am, "woodCrack", a.woodCrack);
        U.Set(am, "doorBreak", a.doorBreak);
        U.Set(am, "bodyFall", a.bodyFall);
        U.Set(am, "clockChime", a.clockChime);
        U.Set(am, "deathDrone", a.deathDrone);
        U.SetArray(am, "fleshTears", a.fleshTears);
        U.Set(am, "boneCrunch", a.boneCrunch);

        // Rats: 5 placed, each one has a 70% chance to show up, at a random spot (see Rat.cs).
        SpawnRats(a, 5);

        // Thunderstorm outside: rain, lightning flashes, thunder - and sometimes a figure in the flash.
        GameObject lightningFigure = SpawnBookHead(a, true);
        if (lightningFigure != null) lightningFigure.name = "LightningFigure";
        BuildStorm(a, lightningFigure);

        U.Set(he, "globalVolume", volume);
        U.Set(he, "bookHeadMonster", bookHead);
        U.Set(he, "bookHeadLight", bookHeadLight);

        // Places the Book Head Monster can appear (HorrorEffects picks one far from the player).
        Transform spots = U.Empty("BookHeadSpots", null).transform;
        Vector3[] spotPositions =
        {
            new Vector3(Length - 1.6f, 0f, 0f),   // far end of the corridor
            new Vector3(Length - 6f, 0f, -0.9f),  // near the last doors
            new Vector3(16.5f, 0f, 1.0f),          // middle of the corridor, against the wall
            new Vector3(10.5f, 0f, -1.0f),
            new Vector3(4.2f, 0f, 0.9f),           // near the start... behind you
        };
        List<Transform> spotList = new List<Transform>();
        for (int i = 0; i < spotPositions.Length; i++)
        {
            GameObject spotGO = U.Empty("Spot_" + (i + 1), spots);
            spotGO.transform.position = spotPositions[i];
            spotList.Add(spotGO.transform);
        }
        U.SetArray(he, "bookHeadSpots", spotList.ToArray());

        // ---------------- Night randomizer (shuffles rooms, lights, props every night) ----------------
        NightRandomizer nr = sys.AddComponent<NightRandomizer>();
        List<Transform> doorRoots = new List<Transform>();
        List<Transform> furnitureSets = new List<Transform>();
        List<Light> roomLights = new List<Light>();
        foreach (DoorInteraction d in corridor.doors)
        {
            Transform furniture = d.transform.Find("Furniture");
            Transform light = d.transform.Find("RoomLight");
            if (furniture == null || light == null) continue;
            doorRoots.Add(d.transform);
            furnitureSets.Add(furniture);
            roomLights.Add(light.GetComponent<Light>());
        }
        U.SetArray(nr, "doorRoots", doorRoots.ToArray());
        U.SetArray(nr, "furnitureSets", furnitureSets.ToArray());
        U.SetArray(nr, "roomLights", roomLights.ToArray());

        List<FlickerLight> tubes = new List<FlickerLight>();
        List<Transform> loose = new List<Transform>();
        GameObject corridorRoot = GameObject.Find("Hostel Corridor");
        if (corridorRoot != null)
        {
            Transform lightsRoot = corridorRoot.transform.Find("Lights");
            if (lightsRoot != null)
                foreach (Transform t in lightsRoot)
                    if (t.name.StartsWith("TubeLight") && t.GetComponent<FlickerLight>() != null) tubes.Add(t.GetComponent<FlickerLight>());
            Transform propsRoot = corridorRoot.transform.Find("Props");
            if (propsRoot != null)
                foreach (Transform t in propsRoot)
                    if (t.name.Contains("Chair") && t.name != "WardenChair") loose.Add(t);
        }
        U.SetArray(nr, "corridorLights", tubes.ToArray());
        U.SetArray(nr, "looseProps", loose.ToArray());

        List<GameObject> handprints = new List<GameObject>();
        Transform storyRoot = corridorRoot != null ? corridorRoot.transform.Find("Story") : null;
        if (storyRoot != null)
            foreach (Transform t in storyRoot)
                if (t.name.StartsWith("Handprint") || t.name.StartsWith("Random_")) handprints.Add(t.gameObject);
        U.SetArray(nr, "nightlyDecals", handprints.ToArray());

        Light monsterLight = MakePointLight("MonsterLight", sys.transform, Vector3.zero, new Color(0.7f, 0.14f, 0.1f), 2.5f, 3.5f, false);
        U.Set(js, "monster", demon);
        U.Set(js, "chaseStartPoint", chaseStart.transform);
        U.Set(js, "monsterLight", monsterLight);

        // ---------------- UI ----------------
        HostelUIBuilder.BuildGameUI(a, out UIManager _);

        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath);
    }

    public static void BuildMenuScene(HostelAssets a, string scenePath)
    {
        EditorSceneManagerNewEmpty();
        SetupRenderSettings();
        BuildCorridor(a, false);

        // Book Head standing at the far end in the dark... just barely visible.
        SpawnBookHead(a, false);
        MakePointLight("FarEndLight", null, new Vector3(Length - 3.5f, 2.4f, 0.3f), new Color(0.45f, 0.14f, 0.1f), 1.6f, 5f, false);

        Camera cam = CreateCamera("MenuCamera", null);
        cam.transform.position = new Vector3(1.3f, 1.55f, -0.35f);
        cam.transform.rotation = Quaternion.Euler(3f, 87f, 0f);
        cam.fieldOfView = 55f;
        CreateVolume(a);

        // Background ambience
        if (a.ambience != null)
        {
            GameObject music = new GameObject("MenuAmbience");
            AudioSource src = music.AddComponent<AudioSource>();
            src.clip = a.ambience;
            src.loop = true;
            src.playOnAwake = true;
            src.volume = 0.4f;
            src.spatialBlend = 0f;
        }

        SpawnRats(a, 2); // a couple of rats scurrying around in the menu background too
        BuildStorm(a, null); // rain and lightning behind the menu too
        HostelUIBuilder.BuildMenuUI(a, cam.transform);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath);
    }

    /// <summary>
    /// An old black rotary phone (built from simple shapes - no phone model was imported),
    /// standing on the warden's desk at the start of the corridor.
    /// </summary>
    static void BuildPhone(HostelAssets a)
    {
        // Find the top of the warden's desk.
        Vector3 spot = new Vector3(2.0f, 0.78f, -1.05f);
        GameObject corridor = GameObject.Find("Hostel Corridor");
        Transform desk = corridor != null ? corridor.transform.Find("Props/WardenDesk") : null;
        if (desk != null)
        {
            Bounds b = U.GetBounds(desk.gameObject);
            spot = new Vector3(b.center.x + 0.15f, b.max.y, b.center.z);
        }

        Material bakelite = HostelAssetSetup.CreateLitMaterial("Mat_PhoneBakelite", new Color(0.03f, 0.03f, 0.03f), Color.black, 0.8f, 0f);
        Material ivory = HostelAssetSetup.CreateLitMaterial("Mat_PhoneDial", new Color(0.75f, 0.7f, 0.6f), Color.black, 0.5f, 0f);
        Material chrome = HostelAssetSetup.CreateLitMaterial("Mat_TorchChrome", new Color(0.75f, 0.75f, 0.75f), Color.black, 0.85f, 1f);

        GameObject phone = new GameObject("OldPhone");
        phone.transform.position = spot;
        phone.transform.rotation = Quaternion.Euler(0f, -110f, 0f); // turned towards the corridor
        Transform p = phone.transform;

        PhonePart(p, PrimitiveType.Cube, "Base", new Vector3(0f, 0.03f, 0f), new Vector3(0.2f, 0.06f, 0.17f), Vector3.zero, bakelite);
        PhonePart(p, PrimitiveType.Cube, "Body", new Vector3(0f, 0.075f, -0.01f), new Vector3(0.16f, 0.05f, 0.12f), new Vector3(-12f, 0f, 0f), bakelite);
        PhonePart(p, PrimitiveType.Cylinder, "Dial", new Vector3(0f, 0.09f, 0.055f), new Vector3(0.085f, 0.004f, 0.085f), new Vector3(55f, 0f, 0f), ivory);
        PhonePart(p, PrimitiveType.Cylinder, "DialCentre", new Vector3(0f, 0.092f, 0.058f), new Vector3(0.03f, 0.005f, 0.03f), new Vector3(55f, 0f, 0f), chrome);
        PhonePart(p, PrimitiveType.Cube, "CradleL", new Vector3(-0.065f, 0.11f, -0.02f), new Vector3(0.015f, 0.03f, 0.03f), Vector3.zero, bakelite);
        PhonePart(p, PrimitiveType.Cube, "CradleR", new Vector3(0.065f, 0.11f, -0.02f), new Vector3(0.015f, 0.03f, 0.03f), Vector3.zero, bakelite);

        // The handset is its own little group so it can be lifted when you answer.
        GameObject handset = new GameObject("Handset");
        handset.transform.SetParent(p, false);
        handset.transform.localPosition = new Vector3(0f, 0.135f, -0.02f);
        PhonePart(handset.transform, PrimitiveType.Capsule, "Grip", Vector3.zero, new Vector3(0.035f, 0.1f, 0.035f), new Vector3(0f, 0f, 90f), bakelite);
        PhonePart(handset.transform, PrimitiveType.Sphere, "Earpiece", new Vector3(-0.1f, -0.012f, 0f), new Vector3(0.055f, 0.04f, 0.055f), Vector3.zero, bakelite);
        PhonePart(handset.transform, PrimitiveType.Sphere, "Mouthpiece", new Vector3(0.1f, -0.012f, 0f), new Vector3(0.055f, 0.04f, 0.055f), Vector3.zero, bakelite);

        // A collider so the player can look at it and press E.
        BoxCollider box = phone.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.12f, 0f);
        box.size = new Vector3(0.5f, 0.32f, 0.45f); // generous, so it's easy to aim at

        // The ring comes from the phone itself (3D sound).
        AudioSource ring = phone.AddComponent<AudioSource>();
        ring.playOnAwake = false;
        ring.loop = true;
        ring.spatialBlend = 1f;
        ring.rolloffMode = AudioRolloffMode.Linear;
        ring.minDistance = 2f;
        ring.maxDistance = 40f; // loud enough to hear from the far end of the corridor
        ring.volume = 0.9f;

        Phone script = phone.AddComponent<Phone>();
        U.Set(script, "handset", handset.transform);
        U.Set(script, "ringSource", ring);
    }

    static void PhonePart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = pos;
        part.transform.localRotation = Quaternion.Euler(euler);
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static void SpawnRats(HostelAssets a, int count)
    {
        if (a.ratPrefab == null) return;
        Transform parent = U.Empty("Rats", null).transform;
        for (int i = 0; i < count; i++)
        {
            GameObject rat = U.Spawn(a.ratPrefab, parent, new Vector3(4f + i * 5f, 0f, i % 2 == 0 ? 1.3f : -1.3f), Quaternion.identity);
            if (rat != null) rat.name = "Rat_" + (i + 1);
        }
    }

    static void MarkStatic(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        }
    }

    static void EditorSceneManagerNewEmpty()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }

    // =====================================================================================
    // LIGHTING / CAMERA / VOLUME
    // =====================================================================================

    /// <summary>Dark ambient light + exponential fog, so the player has to rely on the flashlight.</summary>
    static void SetupRenderSettings()
    {
        Color ambient = new Color(0.065f, 0.075f, 0.072f); // raise this to make the whole scene brighter
        RenderSettings.skybox = null;
        RenderSettings.sun = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = ambient;
        SphericalHarmonicsL2 sh = new SphericalHarmonicsL2();
        sh.AddAmbientLight(ambient);
        RenderSettings.ambientProbe = sh;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.045f;   // lower = you can see further down the corridor
        RenderSettings.fogColor = new Color(0.018f, 0.022f, 0.021f);

        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = null;
        RenderSettings.reflectionIntensity = 0.15f;

        // No light baking needed - everything is real-time.
        const string settingsPath = HostelAssetSetup.GeneratedFolder + "/HostelLighting.lighting";
        LightingSettings settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(settingsPath);
        if (settings == null)
        {
            settings = new LightingSettings();
            settings.name = "HostelLighting";
            AssetDatabase.CreateAsset(settings, settingsPath);
        }
        settings.bakedGI = false;
        settings.realtimeGI = false;
        EditorUtility.SetDirty(settings);
        Lightmapping.lightingSettings = settings;
    }

    /// <summary>
    /// No flashlight model came with the asset packs, so we build a handheld torch out of simple
    /// shapes: body, rubber grip rings, head, chrome bezel, glowing lens and a button.
    /// It points along +Z (the same way as the light). Returns the lens so it can glow.
    /// </summary>
    static Renderer BuildFlashlightModel(Transform parent)
    {
        Material body = HostelAssetSetup.CreateLitMaterial("Mat_TorchBody", new Color(0.06f, 0.065f, 0.07f), Color.black, 0.55f, 0.7f);
        Material grip = HostelAssetSetup.CreateLitMaterial("Mat_TorchGrip", new Color(0.02f, 0.02f, 0.02f), Color.black, 0.15f, 0f);
        Material chrome = HostelAssetSetup.CreateLitMaterial("Mat_TorchChrome", new Color(0.75f, 0.75f, 0.75f), Color.black, 0.85f, 1f);
        Material lens = HostelAssetSetup.CreateLitMaterial("Mat_TorchLens", new Color(1f, 0.95f, 0.85f), new Color(1f, 0.93f, 0.78f) * 3f, 0.9f, 0f);

        GameObject model = U.Empty("TorchModel", parent);
        model.transform.localPosition = Vector3.zero;

        // (Cylinders are 2 units tall along Y; we turn them to point along Z. scale.y = half the length.)
        TorchPart(model.transform, "Lens",      new Vector3(0, 0, -0.001f), new Vector3(0.05f, 0.0035f, 0.05f), lens); // sits just in front of the bezel so the glow shows
        TorchPart(model.transform, "Bezel",     new Vector3(0, 0, -0.006f), new Vector3(0.062f, 0.005f, 0.062f), chrome);
        TorchPart(model.transform, "Head",      new Vector3(0, 0, -0.04f),  new Vector3(0.058f, 0.03f, 0.058f), body);
        TorchPart(model.transform, "Neck",      new Vector3(0, 0, -0.085f), new Vector3(0.044f, 0.02f, 0.044f), body);
        TorchPart(model.transform, "Body",      new Vector3(0, 0, -0.19f),  new Vector3(0.036f, 0.09f, 0.036f), body);
        TorchPart(model.transform, "GripRing1", new Vector3(0, 0, -0.15f),  new Vector3(0.039f, 0.006f, 0.039f), grip);
        TorchPart(model.transform, "GripRing2", new Vector3(0, 0, -0.19f),  new Vector3(0.039f, 0.006f, 0.039f), grip);
        TorchPart(model.transform, "GripRing3", new Vector3(0, 0, -0.23f),  new Vector3(0.039f, 0.006f, 0.039f), grip);
        TorchPart(model.transform, "TailCap",   new Vector3(0, 0, -0.285f), new Vector3(0.039f, 0.008f, 0.039f), chrome);

        GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);
        button.name = "Button";
        Object.DestroyImmediate(button.GetComponent<Collider>());
        button.transform.SetParent(model.transform, false);
        button.transform.localPosition = new Vector3(0f, 0.019f, -0.125f);
        button.transform.localScale = new Vector3(0.012f, 0.006f, 0.018f);
        Renderer br = button.GetComponent<Renderer>();
        br.sharedMaterial = grip;
        br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        return model.transform.Find("Lens").GetComponent<Renderer>();
    }

    static void TorchPart(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = pos;
        part.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        part.transform.localScale = scale;
        Renderer r = part.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        // The torch must NOT block its own light or throw shadows.
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    /// <summary>Gives a light the sharpest shadow map size ("High" tier).</summary>
    static void SetShadowTierHigh(UniversalAdditionalLightData data)
    {
        SerializedObject so = new SerializedObject(data);
        SerializedProperty tier = so.FindProperty("m_AdditionalLightsShadowResolutionTier");
        if (tier != null) { tier.intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh; so.ApplyModifiedPropertiesWithoutUndo(); }
    }

    static Camera CreateCamera(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.tag = "MainCamera";
        Camera cam = go.AddComponent<Camera>();
        cam.fieldOfView = 65f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 60f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        go.AddComponent<AudioListener>();

        // IMPORTANT: turn on post-processing for this camera (URP has it off by default).
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.FastApproximateAntialiasing; // lighter than SMAA (smoother frame rate)
        data.dithering = true;
        return cam;
    }

    static Volume CreateVolume(HostelAssets a)
    {
        GameObject go = new GameObject("Global Volume");
        Volume v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 10f;
        v.sharedProfile = a.volumeProfile;
        return v;
    }

    static Light MakePointLight(string name, Transform parent, Vector3 worldPos, Color color, float intensity, float range, bool shadows)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        return l;
    }

    // =====================================================================================
    // CORRIDOR
    // =====================================================================================

    static CorridorResult BuildCorridor(HostelAssets a, bool gameplay)
    {
        CorridorResult result = new CorridorResult();
        System.Random rng = new System.Random(2024); // fixed seed = same layout every build

        GameObject root = new GameObject("Hostel Corridor");
        Transform floors = U.Empty("Floors", root.transform).transform;
        Transform ceilings = U.Empty("Ceilings", root.transform).transform;
        Transform walls = U.Empty("Walls", root.transform).transform;
        Transform rooms = U.Empty("Rooms", root.transform).transform;
        Transform lights = U.Empty("Lights", root.transform).transform;
        Transform props = U.Empty("Props", root.transform).transform;
        Transform colliders = U.Empty("Colliders (invisible)", root.transform).transform;

        Material placeholderMat = HostelAssetSetup.CreateLitMaterial("Mat_Placeholder", new Color(0.25f, 0.26f, 0.24f), Color.black, 0.2f, 0f);

        int doorCounter = 0;
        for (int i = 0; i < SegCount; i++)
        {
            float x0 = i * Seg;

            // Floor and ceiling tiles
            GameObject floor = U.Spawn(a.floor, floors, Vector3.zero, Quaternion.identity);
            if (floor != null) U.MoveBoundsMinTo(floor, x0, 0f, -HalfWidth);
            else Placeholder("Floor", floors, new Vector3(x0 + Seg / 2f, -0.05f, 0f), new Vector3(Seg, 0.1f, HalfWidth * 2f), placeholderMat);

            GameObject ceiling = U.Spawn(a.ceiling, ceilings, Vector3.zero, Quaternion.identity);
            if (ceiling != null) U.MoveBoundsMinTo(ceiling, x0, CeilingY, -HalfWidth);
            else Placeholder("Ceiling", ceilings, new Vector3(x0 + Seg / 2f, CeilingY + 0.05f, 0f), new Vector3(Seg, 0.1f, HalfWidth * 2f), placeholderMat);

            // Both side walls (a door module or a plain wall)
            int doorIndex = System.Array.IndexOf(DoorSegments, i);
            for (int side = 0; side < 2; side++)
            {
                bool north = side == 0;
                float z = north ? HalfWidth : -HalfWidth;
                Quaternion rot = north ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);

                if (doorIndex >= 0)
                {
                    int roomNumber = (north ? 101 : 106) + doorIndex;
                    GameObject modulePrefab = (doorCounter % 2 == 0) ? a.doorRoomModuleA : a.doorRoomModuleB;
                    if (modulePrefab == null) modulePrefab = a.doorRoomModuleA != null ? a.doorRoomModuleA : a.doorRoomModuleB;
                    doorCounter++;

                    GameObject module = U.Spawn(modulePrefab, walls, new Vector3(0f, 0f, z), rot);
                    if (module != null)
                    {
                        module.name = "RoomModule_" + roomNumber;
                        U.MoveBoundsMinTo(module, x0, float.NaN, float.NaN);
                    }
                    else
                    {
                        Placeholder("Wall", walls, new Vector3(x0 + Seg / 2f, 1.5f, z + (north ? 0.05f : -0.05f)), new Vector3(Seg, 3f, 0.1f), placeholderMat);
                    }

                    DoorInteraction door = BuildDoor(a, rooms, roomNumber, new Vector3(x0 + Seg / 2f, 0f, z), rot, gameplay, rng);
                    if (door != null) result.doors.Add(door);
                }
                else
                {
                    GameObject wall = U.Spawn(a.wall, walls, new Vector3(0f, 0f, z), rot);
                    if (wall != null) U.MoveBoundsMinTo(wall, x0, float.NaN, float.NaN);
                    else Placeholder("Wall", walls, new Vector3(x0 + Seg / 2f, 1.5f, z + (north ? 0.05f : -0.05f)), new Vector3(Seg, 3f, 0.1f), placeholderMat);
                }
            }
        }

        // End walls (start of corridor faces +X, far end faces -X)
        // The start of the corridor is the Warden's Office (your safe room) instead of a plain wall.
        BuildWardenRoom(a, walls, rooms, colliders, gameplay, placeholderMat);
        GameObject endWall = U.Spawn(a.wall, walls, new Vector3(Length, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
        if (endWall != null) U.MoveBoundsMinTo(endWall, float.NaN, float.NaN, -HalfWidth);

        // Invisible colliders so the player can never fall through or walk out of the corridor
        U.InvisibleBox("FloorCollider", colliders, new Vector3(Length / 2f, -0.1f, 0f), new Vector3(Length, 0.2f, HalfWidth * 2f + 1f));
        U.InvisibleBox("NorthWallCollider", colliders, new Vector3(Length / 2f, 1.5f, HalfWidth + 0.05f), new Vector3(Length, 3.2f, 0.1f));
        U.InvisibleBox("SouthWallCollider", colliders, new Vector3(Length / 2f, 1.5f, -HalfWidth - 0.05f), new Vector3(Length, 3.2f, 0.1f));
        // Start wall colliders leave a gap for the Warden's Office doorway (about 1.4 m wide).
        U.InvisibleBox("StartWallLeft", colliders, new Vector3(-0.05f, 1.5f, 1.12f), new Vector3(0.1f, 3.2f, 0.76f));
        U.InvisibleBox("StartWallRight", colliders, new Vector3(-0.05f, 1.5f, -1.12f), new Vector3(0.1f, 3.2f, 0.76f));
        U.InvisibleBox("StartWallTop", colliders, new Vector3(-0.05f, 2.85f, 0f), new Vector3(0.1f, 0.6f, 1.5f));
        U.InvisibleBox("EndWallCollider", colliders, new Vector3(Length + 0.05f, 1.5f, 0f), new Vector3(0.1f, 3.2f, HalfWidth * 2f));
        U.InvisibleBox("CeilingCollider", colliders, new Vector3(Length / 2f, CeilingY + 0.1f, 0f), new Vector3(Length, 0.2f, HalfWidth * 2f));

        // The corridor's floors, ceilings and walls (including the rooms) never move, so mark them
        // STATIC: Unity can then combine them into far fewer draw calls = cheaper frames.
        MarkStatic(floors);
        MarkStatic(ceilings);
        MarkStatic(walls);

        // Writing on the walls: notice board, posters, graffiti, bloody handprints.
        BuildStory(U.Empty("Story", root.transform).transform);

        BuildCorridorLights(a, lights);
        BuildCorridorProps(a, props);

        // Places where 2-3 spare batteries can appear (GameManager picks at random)
        Transform spawnRoot = U.Empty("BatterySpawnPoints", root.transform).transform;
        Vector3[] spawnSpots =
        {
            new Vector3(5.4f, 0.06f, -1.15f), new Vector3(11.0f, 0.06f, -1.2f), new Vector3(16.9f, 0.06f, 1.15f),
            new Vector3(22.6f, 0.06f, -1.15f), new Vector3(28.9f, 0.06f, 1.15f), new Vector3(31.4f, 0.06f, -0.9f)
        };
        for (int i = 0; i < spawnSpots.Length; i++)
        {
            GameObject p = U.Empty("BatterySpawn_" + (i + 1), spawnRoot);
            p.transform.position = spawnSpots[i];
            result.batterySpawns.Add(p.transform);
        }

        return result;
    }

    /// <summary>Creates a door leaf on a hinge under "door" (door must be at the origin, unrotated).</summary>
    static Transform CreateHingedLeaf(HostelAssets a, Transform door, out float halfWidth)
    {
        Transform hinge = U.Empty("Hinge", door).transform;
        halfWidth = 0.62f;
        GameObject leaf = U.Spawn(a.doorLeaf, hinge, Vector3.zero, Quaternion.identity);
        if (leaf != null)
        {
            leaf.name = "DoorLeaf";
            Bounds b = U.GetBounds(leaf);
            halfWidth = b.size.x / 2f;
            leaf.transform.position += new Vector3(-b.min.x, -b.min.y, -b.center.z);
        }
        hinge.localPosition = new Vector3(-halfWidth, 0f, 0f);
        return hinge;
    }

    /// <summary>
    /// The Warden's Office: a room at the START of the corridor with an open door.
    /// During the Demon chase, running in here slams the door and saves you (WardenRoom.cs).
    /// </summary>
    static void BuildWardenRoom(HostelAssets a, Transform walls, Transform rooms, Transform colliders, bool gameplay, Material placeholderMat)
    {
        Quaternion rot = Quaternion.Euler(0f, -90f, 0f); // the room extends towards -X (behind the start)

        GameObject module = U.Spawn(a.doorRoomModuleA, walls, Vector3.zero, rot);
        if (module != null)
        {
            module.name = "WardenRoomModule";
            U.MoveBoundsMinTo(module, float.NaN, float.NaN, -HalfWidth);
        }
        else
        {
            Placeholder("StartWall", walls, new Vector3(-0.05f, 1.5f, 0f), new Vector3(0.1f, 3f, HalfWidth * 2f), placeholderMat);
        }

        // Build at the origin, then move into place (same trick as BuildDoor).
        GameObject door = U.Empty("WardensRoom", rooms);
        Transform hinge = CreateHingedLeaf(a, door.transform, out float halfWidth);

        BoxCollider blocker = door.AddComponent<BoxCollider>();
        blocker.center = new Vector3(0f, 1.3f, 0.05f);
        blocker.size = new Vector3(halfWidth * 2f + 0.2f, 2.6f, 0.2f);

        GameObject sign = new GameObject("WardenSign", typeof(RectTransform));
        sign.transform.SetParent(door.transform, false);
        sign.transform.localPosition = new Vector3(0f, 2.79f, -0.04f);
        TextMeshPro text = sign.AddComponent<TextMeshPro>();
        if (a.font != null) text.font = a.font;
        text.text = "WARDEN";
        text.fontSize = 1.8f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.45f, 0.38f, 0.3f, 0.9f);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        ((RectTransform)sign.transform).sizeDelta = new Vector2(1.4f, 0.3f);

        // Warm, safe-looking light inside
        Light warm = MakePointLight("WardenRoomLight", door.transform, new Vector3(0f, 2.4f, 2.6f), new Color(1f, 0.72f, 0.45f), 5f, 7f, false);

        // A cot, desk and chair inside
        Transform furniture = U.Empty("Furniture", door.transform).transform;
        GameObject cot = U.Spawn(a.bed, furniture, Vector3.zero, Quaternion.identity);
        if (cot != null) { U.FitLongestSide(cot, 2.0f); U.AlignLongAxis(cot, true); U.PlaceOnFloor(cot, 0.8f, 0f, 3.9f); }
        GameObject desk = U.Spawn(a.woodTable, furniture, Vector3.zero, Quaternion.identity);
        if (desk != null) { U.FitLongestSide(desk, 1.1f); U.AlignLongAxis(desk, false); U.PlaceOnFloor(desk, -0.75f, 0f, 5.0f); }
        GameObject chair = U.Spawn(a.woodChair, furniture, Vector3.zero, Quaternion.Euler(0f, 20f, 0f));
        if (chair != null) { U.FitLongestSide(chair, 0.9f); U.PlaceOnFloor(chair, -0.7f, 0f, 4.2f); }

        // Under the cot is where you hide when the Demon breaks in (HideSpot).
        // A trigger box around the whole bed shows the "[E] Hide" prompt; the view point is on the floor
        // under the head end, looking out past the foot of the bed towards the door.
        HideSpot hideSpot = null;
        if (cot != null && gameplay)
        {
            Bounds cb = U.GetBounds(cot);
            GameObject hide = U.Empty("HideUnderBed", furniture);
            hide.transform.position = cb.center;
            BoxCollider hideBox = hide.AddComponent<BoxCollider>();
            hideBox.isTrigger = true;
            hideBox.size = cb.size + new Vector3(0.15f, 0.15f, 0.15f);
            GameObject view = U.Empty("HideView", hide.transform);
            view.transform.position = new Vector3(cb.center.x - cb.extents.x * 0.2f, 0f, cb.max.z - 0.55f);
            view.transform.rotation = Quaternion.LookRotation(new Vector3(-0.38f, 0f, -1f).normalized);
            hideSpot = hide.AddComponent<HideSpot>();
            U.Set(hideSpot, "viewPoint", view.transform);
        }

        GameObject wait = U.Empty("DemonWaitPoint", door.transform);
        wait.transform.localPosition = new Vector3(0f, 0f, -1.3f);

        door.transform.SetPositionAndRotation(Vector3.zero, rot);

        // Solid walls inside the office (the room's own walls are thin one-sided planes)
        U.InvisibleBox("WardenRoomFloor", colliders, new Vector3(-2.95f, -0.1f, 0f), new Vector3(5.9f, 0.2f, 3f));
        U.InvisibleBox("WardenRoomNorth", colliders, new Vector3(-2.95f, 1.5f, 1.45f), new Vector3(5.9f, 3.2f, 0.1f));
        U.InvisibleBox("WardenRoomSouth", colliders, new Vector3(-2.95f, 1.5f, -1.45f), new Vector3(5.9f, 3.2f, 0.1f));
        U.InvisibleBox("WardenRoomBack", colliders, new Vector3(-5.85f, 1.5f, 0f), new Vector3(0.1f, 3.2f, 3f));

        if (!gameplay)
        {
            Object.DestroyImmediate(blocker);
            return;
        }
        WardenRoom room = door.AddComponent<WardenRoom>();
        U.Set(room, "hinge", hinge);
        U.Set(room, "doorBlocker", blocker);
        U.Set(room, "demonWaitPoint", wait.transform);
        U.Set(room, "roomLight", warm);
    }

    /// <summary>
    /// Builds one door: the leaf on a hinge, the student spawn point, a faint room light,
    /// the room number sign and some furniture in the room.
    /// Everything is built at the world origin first (so local = world), then moved into place.
    /// </summary>
    static DoorInteraction BuildDoor(HostelAssets a, Transform parent, int roomNumber, Vector3 position, Quaternion rotation, bool gameplay, System.Random rng)
    {
        GameObject door = U.Empty("Room_" + roomNumber, parent);
        door.transform.position = Vector3.zero;
        door.transform.rotation = Quaternion.identity;
        // Local axes of a door: +Z points INTO the room, -Z points to the corridor.

        // ---- Door leaf on a hinge ----
        Transform hinge = U.Empty("Hinge", door.transform).transform;
        float halfWidth = 0.62f;
        GameObject leaf = U.Spawn(a.doorLeaf, hinge, Vector3.zero, Quaternion.identity);
        if (leaf != null)
        {
            leaf.name = "DoorLeaf";
            Bounds b = U.GetBounds(leaf);
            halfWidth = b.size.x / 2f;
            // Move the leaf so its LEFT edge sits exactly on the hinge.
            leaf.transform.position += new Vector3(-b.min.x, -b.min.y, -b.center.z);
        }
        else
        {
            Material doorMat = HostelAssetSetup.CreateLitMaterial("Mat_PlaceholderDoor", new Color(0.3f, 0.22f, 0.15f), Color.black, 0.3f, 0f);
            GameObject p = Placeholder("DoorLeaf", hinge, new Vector3(halfWidth, 1.25f, 0f), new Vector3(halfWidth * 2f, 2.5f, 0.05f), doorMat);
            p.transform.SetParent(hinge, true);
        }
        hinge.localPosition = new Vector3(-halfWidth, 0f, 0f);

        // ---- Invisible collider: blocks the doorway and is what the player "looks at" to knock ----
        BoxCollider block = door.AddComponent<BoxCollider>();
        block.center = new Vector3(0f, 1.3f, -0.14f);
        block.size = new Vector3(halfWidth * 2f + 0.2f, 2.6f, 0.28f);

        // ---- Where the student stands (inside the room, facing the corridor) ----
        GameObject spawn = U.Empty("StudentSpawn", door.transform);
        spawn.transform.localPosition = new Vector3(0f, 0f, 0.75f);
        spawn.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        // ---- Faint cold "moonlight" inside the room, only on while the door is open ----
        // Room light: just mood and colour (NO shadows - they mixed with the other shadows and looked weird).
        Light roomLight = MakePointLight("RoomLight", door.transform, new Vector3(0.2f, 2.2f, 2.4f), new Color(0.5f, 0.58f, 0.72f), 2.5f, 7f, false);

        // ---- Doorway light: THE light for the "no shadow" clue ----
        // A narrow, dim spotlight above the doorway aimed at the student's FACE, so you can see who
        // he is. No shadows (the flashlight casts the one clean shadow you check).
        Light faceLight = MakePointLight("FaceLight", door.transform, new Vector3(0f, 2.35f, -0.9f), new Color(0.95f, 0.9f, 0.82f), 3f, 4.5f, false);
        faceLight.type = LightType.Spot;
        faceLight.spotAngle = 26f;
        faceLight.innerSpotAngle = 12f;
        faceLight.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1.62f, 0.75f) - faceLight.transform.position);

        // ---- Room number above the door ----
        GameObject sign = new GameObject("RoomNumber", typeof(RectTransform));
        sign.transform.SetParent(door.transform, false);
        sign.transform.localPosition = new Vector3(0f, 2.79f, -0.04f);
        TextMeshPro text = sign.AddComponent<TextMeshPro>();
        if (a.font != null) text.font = a.font;
        text.text = roomNumber.ToString();
        text.fontSize = 2.2f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.32f, 0.3f, 0.27f, 0.85f); // dim, like old painted numbers
        text.textWrappingMode = TextWrappingModes.NoWrap;
        ((RectTransform)sign.transform).sizeDelta = new Vector2(1f, 0.3f);

        // ---- Furniture + mood: every room is different (see FurnishRoom) ----
        FurnishRoom(a, door.transform, roomNumber, roomLight);

        // ---- Move the whole door group into place ----
        door.transform.SetPositionAndRotation(position, rotation);

        if (!gameplay) return null;

        DoorInteraction di = door.AddComponent<DoorInteraction>();
        U.SetInt(di, "roomNumber", roomNumber);
        U.Set(di, "hinge", hinge);
        U.Set(di, "studentSpawnPoint", spawn.transform);
        U.Set(di, "roomLight", roomLight);
        U.Set(di, "faceLight", faceLight);
        return di;
    }

    // =====================================================================================
    // UNIQUE ROOMS
    // Room coordinates: x = -1.35 (left) .. 1.35 (right), z = 0 (door) .. 5.7 (back wall).
    // The first ~1.5 m behind the door is kept clear for the student and the open door.
    // =====================================================================================

    static void FurnishRoom(HostelAssets a, Transform door, int roomNumber, Light roomLight)
    {
        Transform f = U.Empty("Furniture", door).transform;
        switch (roomNumber)
        {
            case 101: // THE TOPPER - neat, books, warm desk lamp
                Furnish(a.bed, f, 2.0f, Axis.Z, 0.8f, 3.7f, 0f);
                Furnish(a.woodTable, f, 1.0f, Axis.X, -0.8f, 5.1f, 0f);
                Furnish(a.woodChair, f, 0.9f, Axis.None, -0.75f, 4.35f, 180f);
                Hang(a.incandescentLamp, f, 0.45f, -0.7f, 4.8f);
                Mood(f, "The Topper", roomLight, new Color(1f, 0.72f, 0.45f), 3f, 0f);
                break;

            case 102: // THE MESSY ONE - broken bed, chair knocked over, dirty curtain
                Furnish(a.brokenBed, f, 2.0f, Axis.Z, 0.8f, 3.8f, 4f);
                Furnish(a.brokenWoodChair, f, 0.9f, Axis.None, -0.7f, 3.0f, 70f);
                AgainstBackWall(Furnish(a.dirtyCurtain, f, 2.3f, Axis.X, -0.3f, 5.4f, 0f, true));
                Mood(f, "The Messy One", roomLight, new Color(0.45f, 0.55f, 0.82f), 3f, 0f);
                break;

            case 103: // SICK BAY - hospital bed, medicine box, sickly green light
                Furnish(a.hospitalBed, f, 2.1f, Axis.Z, 0.75f, 3.7f, 0f);
                Furnish(a.medBox, f, 0.55f, Axis.None, -0.95f, 4.9f, 15f);
                Furnish(a.ironChair, f, 0.9f, Axis.None, -0.8f, 3.2f, 200f);
                Mood(f, "Sick Bay", roomLight, new Color(0.55f, 0.85f, 0.6f), 2.6f, 6f);
                break;

            case 104: // SOMETHING HAPPENED HERE - a covered body on the bed, red light
                Furnish(a.bedWithBlood != null ? a.bedWithBlood : a.bed, f, 2.0f, Axis.Z, 0.75f, 3.9f, 0f);
                Furnish(a.brokenIronChair, f, 0.9f, Axis.None, -0.8f, 2.9f, 120f);
                Mood(f, "Something Happened Here", roomLight, new Color(0.85f, 0.25f, 0.2f), 2.4f, 12f);
                break;

            case 105: // THE EMPTY ROOM - one chair in the middle, facing the wall, a bare bulb
                Furnish(a.ironChair, f, 0.9f, Axis.None, 0f, 4.6f, 0f);
                Hang(a.incandescentLamp, f, 0.45f, 0f, 4.2f);
                Mood(f, "The Empty Room", roomLight, new Color(0.85f, 0.85f, 0.8f), 1.6f, 9f);
                break;

            case 106: // ROOMMATES - two beds squeezed in
                Furnish(a.bed, f, 2.0f, Axis.Z, 0.8f, 3.7f, 0f);
                Furnish(a.bed, f, 2.0f, Axis.Z, -0.8f, 4.0f, 180f);
                AgainstBackWall(Furnish(a.curtain, f, 2.3f, Axis.X, 0f, 5.4f, 0f, true));
                Mood(f, "Roommates", roomLight, new Color(1f, 0.78f, 0.55f), 2.6f, 0f);
                break;

            case 107: // ABANDONED - bloody wheelchair, broken bed, flickering yellow light
                Furnish(a.brokenWheelchair, f, 1.0f, Axis.None, -0.6f, 3.4f, 35f);
                Furnish(a.brokenBed, f, 2.0f, Axis.Z, 0.8f, 4.1f, -3f);
                AgainstBackWall(Furnish(a.dirtyCurtain, f, 2.3f, Axis.X, 0.2f, 5.4f, 0f, true));
                Mood(f, "Abandoned", roomLight, new Color(0.85f, 0.78f, 0.45f), 2.2f, 15f);
                break;

            case 108: // THE STUDIER - desk under the window, chair pulled out, cold moonlight
                Furnish(a.bed, f, 2.0f, Axis.Z, 0.8f, 3.6f, 0f);
                Furnish(a.woodTable, f, 1.1f, Axis.X, -0.6f, 5.15f, 0f);
                Furnish(a.woodChair, f, 0.9f, Axis.None, -0.9f, 4.3f, 140f);
                Furnish(a.woodChair, f, 0.9f, Axis.None, 0.1f, 4.6f, 200f);
                Mood(f, "The Studier", roomLight, new Color(0.5f, 0.6f, 0.9f), 3.2f, 0f);
                break;

            case 109: // QUARANTINE - hospital bed behind a drawn curtain, medicine, a cold flickering light
                Furnish(a.hospitalBed, f, 2.1f, Axis.Z, 0.75f, 4.0f, 0f);
                Furnish(a.curtain, f, 2.3f, Axis.Z, -0.05f, 3.9f, 0f, true);
                Furnish(a.medBox, f, 0.55f, Axis.None, -0.9f, 5.0f, -20f);
                Furnish(a.ironChair, f, 0.9f, Axis.None, -0.85f, 3.3f, 160f);
                Mood(f, "Quarantine", roomLight, new Color(0.55f, 0.8f, 0.85f), 2.4f, 7f);
                break;

            default: // 110 TWO CHAIRS - two chairs facing each other under a bare bulb, the bed pushed aside
                Furnish(a.bed, f, 2.0f, Axis.Z, 0.85f, 4.0f, 2f);
                Furnish(a.woodChair, f, 0.9f, Axis.None, -0.55f, 3.4f, 0f);
                Furnish(a.woodChair, f, 0.9f, Axis.None, -0.55f, 4.7f, 180f);
                Hang(a.incandescentLamp, f, 0.45f, -0.55f, 4.05f);
                Mood(f, "Two Chairs", roomLight, new Color(1f, 0.62f, 0.38f), 2.2f, 5f);
                break;
        }
    }

    enum Axis { None, X, Z }

    /// <summary>Places one piece of furniture: scale it, turn it, put it on the floor at (x, z) in room coordinates.</summary>
    static GameObject Furnish(GameObject prefab, Transform parent, float size, Axis axis, float x, float z, float yaw, bool byHeight = false)
    {
        GameObject go = U.Spawn(prefab, parent, Vector3.zero, Quaternion.identity);
        if (go == null) return null;
        if (byHeight) U.FitHeight(go, size); else U.FitLongestSide(go, size);
        if (axis != Axis.None) U.AlignLongAxis(go, axis == Axis.Z);
        go.transform.Rotate(0f, yaw, 0f, Space.World);
        U.PlaceOnFloor(go, x, 0f, z);
        return go;
    }

    /// <summary>Pushes an object back so it touches the room's back wall.</summary>
    static void AgainstBackWall(GameObject go)
    {
        if (go == null) return;
        Bounds b = U.GetBounds(go);
        go.transform.position += new Vector3(0f, 0f, 5.68f - b.max.z);
    }

    /// <summary>Hangs a lamp from the room's ceiling.</summary>
    static void Hang(GameObject prefab, Transform parent, float size, float x, float z)
    {
        GameObject go = U.Spawn(prefab, parent, Vector3.zero, Quaternion.identity);
        if (go == null) return;
        U.FitLongestSide(go, size);
        U.PlaceOnFloor(go, x, 0f, z);
        Bounds b = U.GetBounds(go);
        go.transform.position += new Vector3(0f, 2.9f - b.max.y, 0f);
    }

    /// <summary>Sets the room's light colour/brightness, and makes it flicker if flickerPerMinute > 0.</summary>
    static void Mood(Transform furniture, string themeName, Light light, Color colour, float intensity, float flickerPerMinute)
    {
        intensity *= 0.6f; // dimmer, so it doesn't wash out the student's shadow on the back wall
        light.color = colour;
        light.intensity = intensity;

        // Every room light can flicker (NightRandomizer decides how much, via the RoomTheme).
        FlickerLight flicker = light.GetComponent<FlickerLight>();
        if (flicker == null) flicker = light.gameObject.AddComponent<FlickerLight>();
        U.SetFloat(flicker, "burstsPerMinute", flickerPerMinute);

        // The theme travels with the furniture set when rooms are shuffled.
        RoomTheme theme = furniture.gameObject.AddComponent<RoomTheme>();
        theme.Init(themeName, colour, intensity, flickerPerMinute);
        EditorUtility.SetDirty(theme);
    }

    /// <summary>Old tube lights on the ceiling. Some steady, some flickering, one broken.</summary>
    static void BuildCorridorLights(HostelAssets a, Transform parent)
    {
        float[] xs = { 1.8f, 4.5f, 7.5f, 10.5f, 13.5f, 16.5f, 19.5f, 22.5f, 25.5f, 28.5f, 31.5f };
        float[] bursts = { 1f, 3f, 6f, 12f, 3f, 4f, 9f, 3f, 8f, 16f, 10f };
        bool[] broken = { false, false, false, true, false, false, true, false, false, true, false }; // dead tubes = dark gaps
        // Point-light shadows cost 6 shadow maps each, so only the flashlight casts shadows.
        bool[] shadows = new bool[11];

        for (int i = 0; i < xs.Length; i++)
        {
            Renderer lampRenderer = null;
            GameObject lamp = U.Spawn(a.lamp, parent, new Vector3(xs[i], CeilingY, 0f), Quaternion.identity);
            if (lamp != null)
            {
                lamp.name = "TubeLamp_" + (i + 1);
                Bounds b = U.GetBounds(lamp);
                lamp.transform.position += new Vector3(xs[i] - b.center.x, CeilingY - b.max.y, -b.center.z);
                lampRenderer = lamp.GetComponentInChildren<Renderer>();
            }

            Light light = MakePointLight("TubeLight_" + (i + 1), parent, new Vector3(xs[i], CeilingY - 0.22f, 0f),
                new Color(0.72f, 0.9f, 0.8f), 6.5f, 9f, shadows[i]);

            AudioSource buzz = light.gameObject.AddComponent<AudioSource>();
            buzz.loop = true;
            buzz.playOnAwake = false;
            buzz.spatialBlend = 1f;
            buzz.rolloffMode = AudioRolloffMode.Linear;
            buzz.minDistance = 1f;
            buzz.maxDistance = 6f; // you only hear a tube when you are close to it

            FlickerLight flicker = light.gameObject.AddComponent<FlickerLight>();
            U.SetFloat(flicker, "burstsPerMinute", bursts[i]);
            U.SetBool(flicker, "isBroken", broken[i]);
            U.Set(flicker, "lampRenderer", lampRenderer);
            U.Set(flicker, "onMaterial", a.lampOn);
            U.Set(flicker, "offMaterial", a.lampOff);
            U.Set(flicker, "buzzSource", buzz);
        }

        // Warm little light at the warden's desk at the start
        Light desk = MakePointLight("DeskLight", parent, new Vector3(2.0f, 1.25f, -1.0f), new Color(1f, 0.72f, 0.42f), 2f, 4.5f, false);
        FlickerLight deskFlicker = desk.gameObject.AddComponent<FlickerLight>();
        U.SetFloat(deskFlicker, "burstsPerMinute", 1f);
    }

    /// <summary>The warden's desk at the start + broken chairs and a curtain down the corridor.</summary>
    static void BuildCorridorProps(HostelAssets a, Transform parent)
    {
        PlaceProp(a.woodTable, parent, "WardenDesk", 1.3f, false, 2.0f, -1.05f, 0f, true);
        PlaceProp(a.woodChair, parent, "WardenChair", 0.9f, false, 3.4f, -1.0f, 160f, true);
        PlaceProp(a.brokenWoodChair, parent, "BrokenChair", 0.9f, false, 11.3f, 1.05f, 35f, true);
        PlaceProp(a.brokenIronChair, parent, "BrokenIronChair", 0.9f, false, 21.8f, -1.05f, -70f, true);
        PlaceProp(a.ironChair, parent, "IronChair", 0.9f, false, 28.0f, 1.1f, 200f, true);

        // Dirty curtain hanging at the very end of the corridor (where the monsters appear)
        GameObject curtain = U.Spawn(a.dirtyCurtain, parent, Vector3.zero, Quaternion.identity);
        if (curtain != null)
        {
            curtain.name = "EndCurtain";
            U.FitHeight(curtain, 2.4f);
            U.AlignLongAxis(curtain, true);
            Bounds b = U.GetBounds(curtain);
            U.PlaceOnFloor(curtain, Length - 0.05f - b.extents.x, 0.2f, 0f);
        }
    }

    static void PlaceProp(GameObject prefab, Transform parent, string name, float size, bool alongZ, float x, float z, float yaw, bool solid)
    {
        GameObject go = U.Spawn(prefab, parent, Vector3.zero, Quaternion.Euler(0f, yaw, 0f));
        if (go == null) return;
        go.name = name;
        U.FitLongestSide(go, size);
        if (yaw == 0f) U.AlignLongAxis(go, alongZ);
        U.PlaceOnFloor(go, x, 0f, z);
        if (solid && go.GetComponentInChildren<Collider>() == null) U.AddBoxColliderFromBounds(go);
    }

    // =====================================================================================
    // WALL STORYTELLING
    // The corridor runs along X. North wall at z = +1.5 (faces -Z), south wall at z = -1.5 (faces +Z).
    // Doors are at x = 7.5, 13.5, 19.5, 25.5, 31.5 (about 0.75 m either side) - pictures stay clear of them.
    // =====================================================================================

    const string StoryFolder = "Assets/Art/Story/";

    static void BuildStory(Transform parent)
    {
        // Notice board near the start, with notices pinned on it
        WallPicture(parent, "NoticeBoard", "CorkBoard.png", true, 3.6f, 1.55f, 1.3f, 0f, false, 0.004f);
        WallPicture(parent, "Notice_LightsOut", "Notice_LightsOut.png", true, 3.13f, 1.6f, 0.34f, 3f, false, 0.008f);
        WallPicture(parent, "Notice_WardenDuty", "Notice_WardenDuty.png", true, 3.62f, 1.66f, 0.34f, -2f, false, 0.008f);
        WallPicture(parent, "Notice_Missing", "Notice_Missing.png", true, 4.1f, 1.53f, 0.32f, 4f, false, 0.008f);

        // Old torn posters
        WallPicture(parent, "Poster_Freshers", "Poster_Freshers.png", false, 10.6f, 1.5f, 0.55f, -3f, true, 0.006f);
        WallPicture(parent, "Poster_Exams", "Poster_Exams.png", false, 16.5f, 1.55f, 0.5f, 2f, true, 0.006f);

        // Scratched graffiti
        WallPicture(parent, "Graffiti_DontLetThemIn", "Graffiti_DontLetThemIn.png", true, 22.5f, 1.4f, 1.9f, -3f, true, 0.006f);
        WallPicture(parent, "Graffiti_CountThemAgain", "Graffiti_CountThemAgain.png", false, 4.6f, 1.8f, 1.5f, 2f, true, 0.006f);
        WallPicture(parent, "Graffiti_TheyKnowYourName", "Graffiti_TheyKnowYourName.png", false, 28.6f, 1.45f, 1.9f, -2f, true, 0.006f);

        // Bloody handprints next to doors (NightRandomizer shows a random few each night)
        WallPicture(parent, "Handprint_1", "Handprint_A.png", true, 24.5f, 1.25f, 0.18f, 12f, true, 0.007f);
        WallPicture(parent, "Handprint_2", "Handprint_Smear.png", true, 8.45f, 1.0f, 0.18f, -8f, true, 0.007f);
        WallPicture(parent, "Handprint_3", "Handprint_A.png", false, 14.45f, 1.35f, 0.18f, -15f, true, 0.007f);
        WallPicture(parent, "Handprint_4", "Handprint_Smear.png", false, 20.45f, 0.95f, 0.18f, 5f, true, 0.007f);
        WallPicture(parent, "Handprint_5", "Handprint_A.png", true, 18.55f, 1.55f, 0.18f, 20f, true, 0.007f);

        // ---- More spooky set dressing ----
        // Newspaper clipping pinned next to the notice board
        WallPicture(parent, "Newspaper", "Wall_Newspaper.png", true, 4.75f, 1.5f, 0.36f, -3f, true, 0.008f);
        // Tally marks near the Warden's Room - someone counted the nights
        WallPicture(parent, "TallyMarks", "Wall_TallyMarks.png", true, 1.25f, 1.15f, 0.7f, 1f, true, 0.006f);
        // "HELP" scratched low down, at the height of someone sitting on the floor
        WallPicture(parent, "Random_Help", "Wall_Help.png", false, 22.7f, 0.35f, 0.6f, -4f, true, 0.006f);
        // Blood spatter beside doors
        WallPicture(parent, "Random_Spatter1", "Wall_BloodSpatter.png", true, 26.75f, 1.25f, 0.85f, 0f, true, 0.006f);
        WallPicture(parent, "Random_Spatter2", "Wall_BloodSpatter.png", false, 9.0f, 0.95f, 0.75f, 10f, true, 0.006f);
        // Claw scratches gouged into the walls
        WallPicture(parent, "Random_Scratches1", "Wall_Scratches.png", true, 12.3f, 1.05f, 0.62f, -6f, true, 0.006f);
        WallPicture(parent, "Random_Scratches2", "Wall_Scratches.png", false, 27.0f, 1.3f, 0.62f, 8f, true, 0.006f);

        // Floor: blood pool outside a door, dragged off towards the far end
        FloorPicture(parent, "BloodPool", "Floor_BloodPool.png", 25.3f, 0.95f, 1.1f, 20f, 0.006f, 0.75f);
        FloorPicture(parent, "DragTrail", "Floor_DragTrail.png", 28.2f, 0.45f, 4.6f, -8f, 0.005f, 0.55f);
        // Bloody bare footprints walking down the corridor... and stopping at a wall
        Transform prints = U.Empty("Random_Footprints", parent).transform;
        for (int i = 0; i < 9; i++)
        {
            float px = 11.2f + i * 0.62f;
            bool left = i % 2 == 0;
            float pz = -0.25f + (left ? 0.11f : -0.11f) - Mathf.Max(0, i - 6) * 0.38f; // last steps turn to the wall
            FloorPicture(prints, "Footprint_" + i, "Floor_Footprint.png", px, pz, 0.24f, 90f + (i > 6 ? 35f : 0f), 0.007f, 0.4f, !left); // toes point down the corridor; last steps turn to the wall
        }
        // Scattered papers
        FloorPicture(parent, "Paper1", "Floor_Paper.png", 6.1f, -0.65f, 0.28f, 37f, 0.008f, 0.1f);
        FloorPicture(parent, "Paper2", "Floor_Paper.png", 12.4f, 0.75f, 0.26f, -64f, 0.008f, 0.1f);
        FloorPicture(parent, "Paper3", "Floor_Paper.png", 30.6f, -0.45f, 0.28f, 112f, 0.008f, 0.1f);
        // A leak in the ceiling: puddle, falling drops and the sound of dripping
        FloorPicture(parent, "Puddle", "Floor_Puddle.png", 16.6f, 0.15f, 0.9f, 0f, 0.004f, 0.92f);
        BuildCeilingDrip(parent, new Vector3(16.6f, CeilingY - 0.02f, 0.15f));
    }

    /// <summary>A flat picture lying on the floor (blood, paper, puddle). "gloss" = how wet/shiny it looks.</summary>
    static void FloorPicture(Transform parent, string name, string file, float x, float z, float width, float yaw, float height, float gloss, bool mirror = false)
    {
        WallPicture(parent, name, file, true, x, 0f, width, 0f, true, 0f);
        Transform pic = parent.Find(name);
        if (pic == null) return;
        // Lay it flat: a quad faces -Z, rotating 90 degrees around X makes it face UP.
        pic.position = new Vector3(x, height, z);
        pic.rotation = Quaternion.Euler(90f, yaw, 0f);
        if (mirror) pic.localScale = new Vector3(-pic.localScale.x, pic.localScale.y, 1f);
        Renderer r = pic.GetComponent<Renderer>();
        if (r != null && r.sharedMaterial != null) { r.sharedMaterial.SetFloat("_Smoothness", gloss); EditorUtility.SetDirty(r.sharedMaterial); }
    }

    /// <summary>Drops falling from a leak in the ceiling into the puddle, with a dripping sound.</summary>
    static void BuildCeilingDrip(Transform parent, Vector3 position)
    {
        string matPath = HostelAssetSetup.GeneratedFolder + "/Mat_Drip.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(HostelAssetSetup.GeneratedFolder + "/DustMote.png"));
        mat.SetColor("_BaseColor", new Color(0.55f, 0.6f, 0.62f, 0.8f)); // grey-ish water catching the light
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);

        GameObject go = new GameObject("CeilingDrip");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.startLifetime = 0.75f;
        main.startSpeed = 0f;
        main.startSize = 0.018f;
        main.gravityModifier = 1f;
        main.maxParticles = 6;
        main.playOnAwake = true;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0.8f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.renderMode = ParticleSystemRenderMode.Stretch; // stretched = falling drop shape
        pr.velocityScale = 0.04f;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        AudioClip drip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Drip_Loop.wav");
        if (drip != null)
        {
            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = drip;
            src.loop = true;
            src.playOnAwake = true;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 0.8f;
            src.maxDistance = 10f;
            src.volume = 0.6f;
        }
    }

    /// <summary>
    /// Sticks a picture flat on a wall: a quad with a LIT material, so it's dark until a light
    /// (or your flashlight) shines on it. "cutout" = see-through parts (graffiti, torn edges, handprints).
    /// </summary>
    static void WallPicture(Transform parent, string name, string file, bool northWall, float x, float y, float width, float tilt, bool cutout, float offset)
    {
        string path = StoryFolder + file;
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        if (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp)
        {
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) return;

        string matPath = HostelAssetSetup.GeneratedFolder + "/Mat_Story_" + System.IO.Path.GetFileNameWithoutExtension(file) + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", 0.08f);
        mat.SetFloat("_Metallic", 0f);
        if (cutout)
        {
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.35f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
        EditorUtility.SetDirty(mat);

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(parent, false);
        float height = width * tex.height / tex.width;
        float z = northWall ? HalfWidth - offset : -HalfWidth + offset;
        quad.transform.position = new Vector3(x, y, z);
        // A Quad faces -Z: north wall pictures face the corridor as they are; south ones turn around.
        quad.transform.rotation = Quaternion.Euler(0f, northWall ? 0f : 180f, tilt);
        quad.transform.localScale = new Vector3(width, height, 1f);
        Renderer r = quad.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // =====================================================================================
    // DUST IN THE FLASHLIGHT BEAM
    // =====================================================================================

    /// <summary>
    /// Tiny glowing dust specks that live INSIDE the beam (they move with the flashlight),
    /// so you only ever see them where your light shines.
    /// </summary>
    static ParticleSystem BuildBeamDust(Transform flashlight, float spotAngle)
    {
        Texture2D dot = HostelTextures.CreateDustTexture(HostelAssetSetup.GeneratedFolder + "/DustMote.png");
        string matPath = HostelAssetSetup.GeneratedFolder + "/Mat_Dust.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        // Additive (adds light, never darkens) and see-through.
        mat.SetTexture("_BaseMap", dot);
        mat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.85f, 0.5f));
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);

        GameObject go = new GameObject("BeamDust");
        go.transform.SetParent(flashlight, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.prewarm = true;                                   // the beam is already full of dust at the start
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.04f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.016f);
        main.startColor = new Color(1f, 0.96f, 0.88f, 0.55f);
        main.maxParticles = 160;
        main.simulationSpace = ParticleSystemSimulationSpace.Local; // moves WITH the beam
        main.playOnAwake = true;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 22f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.ConeVolume;   // fill the beam's cone
        shape.angle = spotAngle * 0.38f;
        shape.radius = 0.03f;
        shape.length = 4.5f;
        shape.position = new Vector3(0f, 0f, 0.5f);           // start half a metre ahead (no big blurry specks in your face)

        ParticleSystem.NoiseModule noise = ps.noise;               // slow, lazy drifting
        noise.enabled = true;
        noise.strength = 0.04f;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.1f;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime; // fade in and out gently
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        return ps;
    }

    // =====================================================================================
    // THUNDERSTORM
    // =====================================================================================

    static void BuildStorm(HostelAssets a, GameObject figure)
    {
        GameObject storm = new GameObject("Thunderstorm");
        GameObject flashGO = new GameObject("LightningFlash");
        flashGO.transform.SetParent(storm.transform, false);
        flashGO.transform.rotation = Quaternion.Euler(50f, 40f, 0f);
        Light flash = flashGO.AddComponent<Light>();
        flash.type = LightType.Directional;
        flash.color = new Color(0.72f, 0.8f, 1f);   // cold blue-white
        flash.intensity = 0f;
        flash.shadows = LightShadows.None;
        flash.enabled = false;

        LightningStorm ls = storm.AddComponent<LightningStorm>();
        U.Set(ls, "flash", flash);
        U.Set(ls, "figure", figure);
        U.Set(ls, "rainLoop", a.rainLoop);
        U.SetArray(ls, "thunders", a.thunders);
    }

    static GameObject SpawnBookHead(HostelAssets a, bool forGame)
    {
        Vector3 pos = new Vector3(Length - 1.6f, 0f, forGame ? 0f : 0.4f);
        GameObject bookHead = U.Spawn(a.bookHead, null, pos, Quaternion.Euler(0f, -90f, 0f)); // facing back down the corridor
        if (bookHead == null) return null;
        bookHead.name = "BookHeadMonster";
        U.FitHeight(bookHead, 2.25f);
        U.PlaceOnFloor(bookHead, pos.x, 0f, pos.z);
        RemoveColliders(bookHead);

        // Give it the creepy zombie idle if its rig could be made Humanoid.
        if (a.bookHeadAvatar != null && a.bookHeadController != null)
        {
            Animator anim = bookHead.GetComponent<Animator>();
            if (anim == null) anim = bookHead.AddComponent<Animator>();
            anim.avatar = a.bookHeadAvatar;
            anim.runtimeAnimatorController = a.bookHeadController;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        return bookHead;
    }

    static void RemoveColliders(GameObject go)
    {
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
    }

    static GameObject Placeholder(string name, Transform parent, Vector3 center, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name + " (placeholder)";
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }
}
