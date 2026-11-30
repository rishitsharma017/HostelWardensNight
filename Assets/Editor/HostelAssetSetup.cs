using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Everything that is loaded or created by the builder, in one bag, so the scene
/// builders can use it. (A simple "data class".)
/// </summary>
public class HostelAssets
{
    // Hospital pack (corridor pieces)
    public GameObject floor, ceiling, wall, doorRoomModuleA, doorRoomModuleB, doorLeaf, lamp;
    public Material lampOn, lampOff;

    // Props
    public GameObject bed, brokenBed, woodTable, woodChair, brokenWoodChair, brokenIronChair, ironChair, dirtyCurtain;
    public GameObject curtain, bedWithBlood, brokenWheelchair, incandescentLamp, hospitalBed, medBox;

    // Characters
    public GameObject[] studentModels;
    public GameObject demon, bookHead;
    public RuntimeAnimatorController studentController, monsterController, bookHeadController;
    public Avatar bookHeadAvatar;

    // Created by the builder
    public TMP_FontAsset font;
    public Sprite paperSprite, vignetteSprite, sideFadeSprite;
    public Texture2D flashlightCookie;
    public Material redEyeMaterial;
    public GameObject batteryPrefab;
    public VolumeProfile volumeProfile;

    // Sounds from the Unnerving Ambient Sounds pack
    public AudioClip ambience, monsterAppear, jumpScareSting;
    public AudioClip[] stingers;

    // Sounds from Assets/Audio/SFX (Freesound downloads + a few made by the builder)
    public AudioClip[] knocks, footsteps, ratSqueaks;
    public AudioClip ratScurry, demonRoar, demonGrowl, phoneRing, phonePickup, phoneStatic, rainLoop;
    public AudioClip[] thunders;
    public AudioClip[] laughs, cries;
    public GameObject ratPrefab;
    public AudioClip doorCreak, doorCreakClose, doorSlam, doorLock, lightBuzz, lightFlicker, heartbeat, panicHeartbeat,
                     scream, flashlightClick, batteryPickup, registerPage, whisper;
    public AudioClip woodCrack, doorBreak, bodyFall, clockChime, deathDrone;   // break-in + death scene (generated)
    public AudioClip[] fleshTears;
    public AudioClip boneCrunch;
}

/// <summary>
/// STEP 1 of Build Everything: prepares all the imported assets.
///  - Sets every character / animation FBX to the Humanoid rig.
///  - Makes the idle and run animations loop.
///  - Creates Animator Controllers for the students and monsters.
///  - Converts any pink (Built-in) materials to URP/Lit.
///  - Makes the typewriter font, paper texture, flashlight cookie, battery prefab and post-processing profile.
/// </summary>
public static class HostelAssetSetup
{
    // ---- Paths (all in one place so they're easy to change) ----
    public const string GeneratedFolder = "Assets/Art/Generated";
    const string Hosp = "Assets/Dnk_Dev/HospitalHorrorPack/";
    const string Props = "Assets/Asset pack for horror game/Prefabs/";
    const string Sounds = "Assets/Unnerving Ambient Sounds - Horror Game Sound Effect Pack/";

    /// <summary>
    /// EVERY .fbx file in Assets/Models/Characters is used as a student.
    /// Want more different faces? Just drop more Mixamo characters into that folder and rebuild.
    /// </summary>
    static string[] CharacterPaths
    {
        get
        {
            const string folder = "Assets/Models/Characters";
            List<string> paths = new List<string>();
            if (AssetDatabase.IsValidFolder(folder))
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    // Only files directly in the folder (not the extracted Textures/Materials subfolders).
                    if (Path.GetDirectoryName(path).Replace('\\', '/') == folder && path.ToLower().EndsWith(".fbx")) paths.Add(path);
                }
            }
            paths.Sort();
            return paths.ToArray();
        }
    }
    const string AnimBreathing = "Assets/Models/Animations/Anim_BreathingIdle.fbx";
    const string AnimSad = "Assets/Models/Animations/Anim_SadIdle.fbx";
    const string AnimZombieIdle = "Assets/Models/Animations/Anim_ZombieIdle.fbx";
    const string AnimZombieRun = "Assets/Models/Animations/Anim_ZombieRunning.fbx";
    const string DemonFbx = "Assets/Demon Horror Creature with Weapon/Meshes/Demon.fbx";
    const string DemonPrefab = "Assets/Demon Horror Creature with Weapon/Prefabs/Demon_default.prefab";
    const string BookHeadFbx = "Assets/BookHeadMonster/URP/Meshes/BookHeadMonster.fbx";
    const string BookHeadPrefab = "Assets/BookHeadMonster/URP/Prefabs/BookHeadMonster.prefab";

    public static HostelAssets Run()
    {
        HostelBuilderUtils.EnsureFolder(GeneratedFolder);
        HostelAssets a = new HostelAssets();

        EditorUtility.DisplayProgressBar("Hostel Game", "Setting rigs to Humanoid (big FBX files can take a minute)...", 0.1f);
        SetupRigs();

        EditorUtility.DisplayProgressBar("Hostel Game", "Converting materials to URP...", 0.3f);
        ConvertMaterialsToURP();

        EditorUtility.DisplayProgressBar("Hostel Game", "Creating animator controllers...", 0.4f);
        a.studentController = CreateStudentController();
        a.monsterController = CreateMonsterController();
        a.bookHeadController = CreateBookHeadController();

        EditorUtility.DisplayProgressBar("Hostel Game", "Loading prefabs...", 0.5f);
        LoadPrefabs(a);
        LoadSounds(a);

        EditorUtility.DisplayProgressBar("Hostel Game", "Creating font, textures and materials...", 0.6f);
        a.font = CreateFontAsset();
        a.paperSprite = HostelTextures.CreatePaperSprite(GeneratedFolder + "/RegisterPaper.png");
        a.vignetteSprite = HostelTextures.CreateVignetteSprite(GeneratedFolder + "/Vignette.png");
        a.sideFadeSprite = HostelTextures.CreateSideFadeSprite(GeneratedFolder + "/SideFade.png");
        a.flashlightCookie = HostelTextures.CreateFlashlightCookie(GeneratedFolder + "/FlashlightCookie.png");
        a.redEyeMaterial = CreateLitMaterial("Mat_RedEyes", new Color(0.6f, 0f, 0f), new Color(1f, 0.04f, 0.02f) * 16f, 0.2f, 0f); // very bright = glows (bloom)
        a.batteryPrefab = CreateBatteryPrefab();
        a.ratPrefab = CreateRatPrefab();
        a.volumeProfile = CreateVolumeProfile();
        ImproveShadowQuality();

        AssetDatabase.SaveAssets();
        return a;
    }

    // =====================================================================================
    // RIGS + ANIMATIONS
    // =====================================================================================

    static void SetupRigs()
    {
        foreach (string path in CharacterPaths)
        {
            ExtractEmbeddedTextures(path);   // fixes "white mannequin" students
            CreateStudentMaterials(path);    // builds proper URP materials and plugs them in
            MakeHumanoid(path, false, false);
        }
        MakeHumanoid(AnimBreathing, true, false);
        MakeHumanoid(AnimSad, true, false);
        MakeHumanoid(AnimZombieIdle, true, false);
        MakeHumanoid(AnimZombieRun, true, true);

        // The Book Head Monster has a normal human skeleton, so we try Humanoid
        // so it can use the zombie idle. If that fails it just stands still (that's fine and creepy).
        MakeHumanoid(BookHeadFbx, false, false);

        // The Demon has its OWN animations (Run, Idle, Punch...), so we keep its rig as it is
        // and only make the looping ones loop.
        SetLoopingClips(DemonFbx, new[] { "Run1", "Idle1", "Idle2", "Idle3", "Walk1" });
    }

    // -------------------------------------------------------------------------------------
    // STUDENT MATERIALS
    // Unity didn't link the Mixamo textures to the materials (students looked white), so we
    // build the materials ourselves. This table says which textures each material slot uses
    // (read straight out of the FBX files):
    //   material name in the FBX -> texture name prefix, and whether it is see-through (hair/lashes)
    // -------------------------------------------------------------------------------------
    struct StudentMat
    {
        public string slot, diffuse, normal, opacity; public bool cutout;
        public StudentMat(string slot, string diffuse, string normal, string opacity, bool cutout)
        { this.slot = slot; this.diffuse = diffuse; this.normal = normal; this.opacity = opacity; this.cutout = cutout; }
    }

    static readonly Dictionary<string, StudentMat[]> StudentMaterialTable = new Dictionary<string, StudentMat[]>
    {
        { "Student_Remy", new[] {
            new StudentMat("Bodymat",     "Remy_Body_Diffuse",   "Remy_Body_Normal",   null, false),
            new StudentMat("Topmat",      "Remy_Top_Diffuse",    "Remy_Top_Normal",    null, false),
            new StudentMat("Bottommat",   "Remy_Bottom_Diffuse", "Remy_Bottom_Normal", null, false),
            new StudentMat("Shoesmat",    "Remy_Shoes_Diffuse",  "Remy_Shoes_Normal",  null, false),
            new StudentMat("Hairmat",     "Remy_Hair_Diffuse",   "Remy_Hair_Normal",   "Remy_Hair_Opacity", true),
            new StudentMat("Eyelashmat",  "Remy_Body_Diffuse",   "Remy_Body_Normal",   "Remy_Body_Opacity", true),
        } },
        { "Student_B", new[] {
            new StudentMat("Ch06_body",      "Ch06_1001_Diffuse", "Ch06_1001_Normal", null, false),
            new StudentMat("Ch06_body1",     "Ch06_1002_Diffuse", "Ch06_1002_Normal", null, false),
            new StudentMat("Ch06_eyelashes", "Ch06_1001_Diffuse", "Ch06_1001_Normal", null, true),
        } },
        { "Student_C", new[] {
            new StudentMat("Ch31_body", "Ch31_1001_Diffuse", "Ch31_1001_Normal", null, false),
            new StudentMat("Ch31_hair", "Ch31_1002_Diffuse", "Ch31_1001_Normal", null, true),
        } },
    };

    /// <summary>
    /// Creates a URP/Lit material for every material slot of a student model and tells the
    /// model importer to use OUR materials instead of its own (that's called "remapping").
    /// </summary>
    static void CreateStudentMaterials(string fbxPath)
    {
        string model = Path.GetFileNameWithoutExtension(fbxPath);

        // Read which texture belongs to which material straight out of the FBX file.
        // (Works for any Mixamo character. The hand-written table above is only a backup.)
        StudentMat[] slots = ReadSlotsFromFbx(fbxPath);
        if (slots.Length == 0 && !StudentMaterialTable.TryGetValue(model, out slots)) return;
        ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null) return;

        string texFolder = "Assets/Models/Characters/Textures/" + model;
        string matFolder = "Assets/Models/Characters/Materials";
        HostelBuilderUtils.EnsureFolder(matFolder);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");

        bool remapChanged = false;
        var existing = importer.GetExternalObjectMap();
        foreach (StudentMat slot in slots)
        {
            Texture2D diffuse = FindTexture(texFolder, slot.diffuse);
            Texture2D normal = slot.normal != null ? FindTexture(texFolder, slot.normal) : null;
            if (diffuse == null) { Debug.LogWarning("[Hostel Builder] Texture not found: " + slot.diffuse); continue; }

            // Hair/eyelashes: put the separate "opacity" picture into the colour picture's alpha channel.
            if (slot.opacity != null)
            {
                Texture2D combined = CombineAlpha(texFolder, slot.diffuse, slot.opacity, model + "_" + slot.slot + "_Cutout");
                if (combined != null) diffuse = combined;
            }

            string matPath = matFolder + "/" + model + "_" + slot.slot + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = lit;
            mat.SetTexture("_BaseMap", diffuse);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.25f);
            // Students don't RECEIVE shadows (URP reads this from the material). Otherwise their own
            // nose/head shadow lands on their face and chest as ugly dark blotches.
            mat.SetFloat("_ReceiveShadows", 0f);
            mat.EnableKeyword("_RECEIVE_SHADOWS_OFF");
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (slot.cutout)
            {
                // "Alpha clipping": pixels with low alpha are simply not drawn (good for hair strands).
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.4f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_Cull", 0f); // draw both sides of hair cards
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            EditorUtility.SetDirty(mat);

            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), slot.slot);
            if (!existing.TryGetValue(id, out Object current) || current != mat)
            {
                importer.AddRemap(id, mat);
                remapChanged = true;
            }
        }
        AssetDatabase.SaveAssets();
        if (remapChanged)
        {
            importer.SaveAndReimport();
            Debug.Log("[Hostel Builder] Made proper materials for " + model);
        }
    }

    /// <summary>Turns what MixamoFbxReader found into our StudentMat list.</summary>
    static StudentMat[] ReadSlotsFromFbx(string fbxPath)
    {
        List<StudentMat> result = new List<StudentMat>();
        foreach (MixamoFbxReader.MaterialInfo m in MixamoFbxReader.ReadMaterials(fbxPath))
        {
            if (string.IsNullOrEmpty(m.diffuse)) continue;
            string diffuse = Path.GetFileNameWithoutExtension(m.diffuse);
            string normal = string.IsNullOrEmpty(m.normal) ? null : Path.GetFileNameWithoutExtension(m.normal);
            string opacity = string.IsNullOrEmpty(m.opacity) ? null : Path.GetFileNameWithoutExtension(m.opacity);
            if (opacity == diffuse) opacity = null; // transparency already lives in the colour picture
            string lower = m.name.ToLower();
            bool cutout = !string.IsNullOrEmpty(m.opacity) || lower.Contains("hair") || lower.Contains("lash");
            result.Add(new StudentMat(m.name, diffuse, normal, opacity, cutout));
        }
        return result.ToArray();
    }

    static Texture2D FindTexture(string folder, string nameWithoutExtension)
    {
        foreach (string ext in new[] { ".png", ".jpg", ".tga" })
        {
            Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + nameWithoutExtension + ext);
            if (t != null) return t;
        }
        return null;
    }

    /// <summary>Makes a new PNG = colour from one picture + transparency from another.</summary>
    static Texture2D CombineAlpha(string folder, string colourName, string alphaName, string outName)
    {
        string outPath = folder + "/" + outName + ".png";
        Texture2D done = AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        if (done != null) return done;

        string colourFile = folder + "/" + colourName + ".png";
        string alphaFile = folder + "/" + alphaName + ".png";
        if (!File.Exists(colourFile) || !File.Exists(alphaFile)) return null;

        // Read the PNG files straight from disk (works even if Unity marked them "not readable").
        Texture2D colour = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        colour.LoadImage(File.ReadAllBytes(colourFile));
        Texture2D alpha = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        alpha.LoadImage(File.ReadAllBytes(alphaFile));
        if (alpha.width != colour.width || alpha.height != colour.height)
        {
            Object.DestroyImmediate(colour); Object.DestroyImmediate(alpha);
            return null;
        }

        Color32[] c = colour.GetPixels32();
        Color32[] a = alpha.GetPixels32();
        for (int i = 0; i < c.Length; i++) c[i].a = a[i].r;
        colour.SetPixels32(c);
        colour.Apply();
        File.WriteAllBytes(outPath, colour.EncodeToPNG());
        Object.DestroyImmediate(colour); Object.DestroyImmediate(alpha);

        AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(outPath);
        ti.alphaIsTransparency = true;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
    }

    /// <summary>
    /// Mixamo FBX files carry their textures INSIDE the file. Unity often shows such models
    /// plain white until the textures are extracted. This does the Inspector's
    /// "Materials > Extract Textures" button in code, then re-imports the model.
    /// </summary>
    static void ExtractEmbeddedTextures(string path)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) return;

        string folder = "Assets/Models/Characters/Textures/" + Path.GetFileNameWithoutExtension(path);
        bool alreadyDone = AssetDatabase.IsValidFolder(folder) && AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Length > 0;
        if (!alreadyDone)
        {
            HostelBuilderUtils.EnsureFolder(folder);
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            if (!importer.ExtractTextures(folder))
            {
                Debug.LogWarning("[Hostel Builder] Could not extract textures from " + path);
                return;
            }
            AssetDatabase.Refresh();
        }

        // Normal maps must be marked as "Normal map" or the lighting looks wrong.
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
        {
            string texPath = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (ti == null) continue;
            bool isNormal = Path.GetFileName(texPath).ToLower().Contains("normal");
            bool changed = false;
            if (isNormal && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                changed = true;
            }
            // Mixamo textures are 4096x4096. 8 students x several of those = lots of graphics memory
            // (= lag). 2048 looks the same at doorway distance and uses a quarter of the memory.
            if (ti.maxTextureSize > 2048)
            {
                ti.maxTextureSize = 2048;
                changed = true;
            }
            if (changed) ti.SaveAndReimport();
        }

        if (!alreadyDone)
        {
            // Re-import the model so its materials find the extracted textures.
            importer.SaveAndReimport();
            Debug.Log("[Hostel Builder] Extracted textures for " + Path.GetFileName(path));
        }
    }

    /// <summary>Sets an FBX to Humanoid. For animation files, also makes their clips loop.</summary>
    static void MakeHumanoid(string path, bool isAnimation, bool inPlace)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) { Debug.LogWarning("[Hostel Builder] Missing model: " + path); return; }

        bool changed = false;
        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            changed = true;
        }
        if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }
        if (changed) importer.SaveAndReimport();

        if (isAnimation)
        {
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
            bool clipChanged = false;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                if (!clip.loopTime || !clip.lockRootRotation || !clip.lockRootHeightY)
                {
                    clip.loopTime = true;
                    clip.lockRootRotation = true;      // "Bake into pose": no spinning
                    clip.lockRootHeightY = true;       // no floating up/down
                    clip.keepOriginalOrientation = true;
                    clip.keepOriginalPositionY = true;
                    if (inPlace) clip.lockRootPositionXZ = true; // stay on the spot (we move it in code)
                    clipChanged = true;
                }
            }
            if (clipChanged)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
            Debug.LogWarning("[Hostel Builder] " + Path.GetFileName(path) + ": Humanoid avatar could not be created (it will still show, maybe without animation).");
    }

    /// <summary>Turns on "Loop Time" for clips whose names contain one of the given words.</summary>
    static void SetLoopingClips(string path, string[] nameParts)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) return;
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
        bool changed = false;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            bool shouldLoop = nameParts.Any(part => clip.name.EndsWith(part));
            if (shouldLoop && !clip.loopTime)
            {
                clip.loopTime = true;
                changed = true;
            }
        }
        if (changed)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }

    /// <summary>Gets the first real animation clip inside an FBX (skipping Unity's hidden preview clips).</summary>
    static AnimationClip FirstClip(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    /// <summary>Finds a clip in an FBX whose name ends with e.g. "Run1".</summary>
    static AnimationClip ClipNamed(string path, string endsWith)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__") && c.name.EndsWith(endsWith));
    }

    static AnimatorController NewController(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<Object>(path) != null) AssetDatabase.DeleteAsset(path);
        return AnimatorController.CreateAnimatorControllerAtPath(path);
    }

    static void AddState(AnimatorController controller, string stateName, Motion motion, bool isDefault)
    {
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState state = sm.AddState(stateName);
        state.motion = motion;
        if (isDefault) sm.defaultState = state;
    }

    static RuntimeAnimatorController CreateStudentController()
    {
        AnimatorController c = NewController(GeneratedFolder + "/Student.controller");
        AddState(c, "BreathingIdle", FirstClip(AnimBreathing), true);
        AddState(c, "SadIdle", FirstClip(AnimSad), false);
        AddState(c, "ZombieIdle", FirstClip(AnimZombieIdle), false);
        return c;
    }

    static RuntimeAnimatorController CreateMonsterController()
    {
        AnimatorController c = NewController(GeneratedFolder + "/Monster.controller");
        // Prefer the Demon's own animations; fall back to the Mixamo zombie run.
        Motion run = ClipNamed(DemonFbx, "Run1");
        if (run == null) run = FirstClip(AnimZombieRun);
        Motion idle = ClipNamed(DemonFbx, "Idle1");
        Motion attack = ClipNamed(DemonFbx, "Punch1");
        if (attack == null) attack = ClipNamed(DemonFbx, "Come-out1");
        Motion emerge = ClipNamed(DemonFbx, "Come-out1");
        if (emerge == null) emerge = idle;
        Motion bang = ClipNamed(DemonFbx, "Punch2");
        if (bang == null) bang = attack;
        AddState(c, "Idle", idle, true);
        AddState(c, "Emerge", emerge, false);   // crawling out at the start of the chase
        AddState(c, "Run", run, false);
        AddState(c, "Bang", bang, false);       // pounding on the Warden's Room door
        AddState(c, "Attack", attack, false);   // the jump scare
        // Breaking into the Warden's Room: it walks around slowly and looks for you.
        Motion walk = ClipNamed(DemonFbx, "Walk1");
        if (walk == null) walk = run;
        Motion search = ClipNamed(DemonFbx, "Idle3");
        if (search == null) search = ClipNamed(DemonFbx, "Idle2");
        if (search == null) search = idle;
        AddState(c, "Walk", walk, false);
        AddState(c, "Search", search, false);
        return c;
    }

    static RuntimeAnimatorController CreateBookHeadController()
    {
        AnimatorController c = NewController(GeneratedFolder + "/BookHead.controller");
        AddState(c, "ZombieIdle", FirstClip(AnimZombieIdle), true);
        AddState(c, "Walk", FirstClip(AnimZombieRun), false);   // played slowly = a creepy limp towards you
        return c;
    }

    // =====================================================================================
    // MATERIALS
    // =====================================================================================

    /// <summary>
    /// Any material still using a Built-in shader (Standard, Legacy...) shows PINK in URP.
    /// This converts them to URP/Lit and copies over their texture and colour.
    /// </summary>
    static void ConvertMaterialsToURP()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) { Debug.LogError("[Hostel Builder] URP/Lit shader not found!"); return; }

        string[] folders =
        {
            "Assets/Dnk_Dev", "Assets/Asset pack for horror game", "Assets/Demon Horror Creature with Weapon",
            "Assets/BookHeadMonster/URP", "Assets/BookHeadMonster/Built-in", "Assets/Models"
        };
        int converted = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", folders.Where(AssetDatabase.IsValidFolder).ToArray()))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || !NeedsConversion(mat.shader)) continue;

            // Remember the old values before switching shader
            Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            Color color = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
            Texture normal = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
            Texture emissionTex = mat.HasProperty("_EmissionMap") ? mat.GetTexture("_EmissionMap") : null;
            Color emission = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;
            Texture metallic = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
            float smooth = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.3f;

            mat.shader = urpLit;
            if (mainTex != null) mat.SetTexture("_BaseMap", mainTex);
            mat.SetColor("_BaseColor", color);
            if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            if (metallic != null) { mat.SetTexture("_MetallicGlossMap", metallic); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            mat.SetFloat("_Smoothness", smooth);
            if (emissionTex != null || emission.maxColorComponent > 0.01f)
            {
                if (emissionTex != null) mat.SetTexture("_EmissionMap", emissionTex);
                mat.SetColor("_EmissionColor", emission);
                mat.EnableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(mat);
            converted++;
        }
        Debug.Log("[Hostel Builder] Converted " + converted + " material(s) to URP/Lit.");
    }

    static bool NeedsConversion(Shader shader)
    {
        if (shader == null) return true;
        string n = shader.name;
        if (n == "Hidden/InternalErrorShader") return true;
        // (The props pack uses URP's own "Autodesk Interactive" shader graph, which is fine, so we leave it alone.)
        if (n == "Standard" || n == "Standard (Specular setup)") return true;
        if (n.StartsWith("Legacy Shaders/") || n.StartsWith("Mobile/") || n.StartsWith("HDRP/") || n.StartsWith("Nature/")) return true;
        return false;
    }

    /// <summary>Creates (or updates) a simple URP/Lit material asset.</summary>
    public static Material CreateLitMaterial(string name, Color baseColor, Color emission, float smoothness, float metallic)
    {
        string path = GeneratedFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", baseColor);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        if (emission.maxColorComponent > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // =====================================================================================
    // PREFABS + SOUNDS
    // =====================================================================================

    static void LoadPrefabs(HostelAssets a)
    {
        a.floor = HostelBuilderUtils.Load<GameObject>(Hosp + "Prefab/P_Floor_01.prefab");
        a.ceiling = HostelBuilderUtils.Load<GameObject>(Hosp + "Prefab/P_Ceiling_01.prefab");
        a.wall = HostelBuilderUtils.Load<GameObject>(Hosp + "Prefab/P_Wall_01.prefab");
        a.doorRoomModuleA = HostelBuilderUtils.Load<GameObject>(Hosp + "Prefab/P_Module_DoorRoom_01.prefab");
        a.doorRoomModuleB = HostelBuilderUtils.Load<GameObject>(Hosp + "Prefab/P_Module_DoorRoom_02.prefab");
        a.doorLeaf = HostelBuilderUtils.Load<GameObject>(Hosp + "Prefab/P_Door_01_.prefab");
        a.lamp = HostelBuilderUtils.Load<GameObject>(Hosp + "Prefab/P_Lamp.prefab");
        a.lampOn = HostelBuilderUtils.Load<Material>(Hosp + "Models/Materials/Mat_Lamp.mat");
        a.lampOff = HostelBuilderUtils.Load<Material>(Hosp + "Models/Materials/Mat_Lamp_Off.mat");

        a.bed = HostelBuilderUtils.Load<GameObject>(Props + "Bed.prefab");
        a.brokenBed = HostelBuilderUtils.Load<GameObject>(Props + "Broken bed.prefab");
        a.woodTable = HostelBuilderUtils.Load<GameObject>(Props + "Wooden table.prefab");
        a.woodChair = HostelBuilderUtils.Load<GameObject>(Props + "Wood chair.prefab");
        a.brokenWoodChair = HostelBuilderUtils.Load<GameObject>(Props + "Broken wooden chair.prefab");
        a.brokenIronChair = HostelBuilderUtils.Load<GameObject>(Props + "Broken iron chair.prefab");
        a.ironChair = HostelBuilderUtils.Load<GameObject>(Props + "Iron chair.prefab");
        a.dirtyCurtain = HostelBuilderUtils.Load<GameObject>(Props + "Dirty curtain.prefab");
        a.curtain = HostelBuilderUtils.Load<GameObject>(Props + "Curtain.prefab");
        a.bedWithBlood = HostelBuilderUtils.Load<GameObject>(Props + "Bed with person with blood.prefab");
        a.brokenWheelchair = HostelBuilderUtils.Load<GameObject>(Props + "Broken wheelchair with blood.prefab");
        a.incandescentLamp = HostelBuilderUtils.Load<GameObject>(Props + "Incandescent lamp.prefab");
        a.hospitalBed = HostelBuilderUtils.Load<GameObject>(Hosp + "Prefab/P_BedBedding.prefab");
        a.medBox = HostelBuilderUtils.Load<GameObject>(Hosp + "Prefab/P_Med_box_01.prefab");

        List<GameObject> students = new List<GameObject>();
        foreach (string p in CharacterPaths)
        {
            GameObject model = HostelBuilderUtils.Load<GameObject>(p);
            if (model != null) students.Add(model);
        }
        a.studentModels = students.ToArray();

        a.demon = HostelBuilderUtils.Load<GameObject>(DemonPrefab);
        if (a.demon == null) a.demon = HostelBuilderUtils.Load<GameObject>(DemonFbx);
        a.bookHead = HostelBuilderUtils.Load<GameObject>(BookHeadPrefab);
        if (a.bookHead == null) a.bookHead = HostelBuilderUtils.Load<GameObject>(BookHeadFbx);

        // The Book Head prefab has no Animator, so we grab the Humanoid avatar from its FBX.
        Avatar bookAvatar = AssetDatabase.LoadAllAssetsAtPath(BookHeadFbx).OfType<Avatar>().FirstOrDefault();
        if (bookAvatar != null && bookAvatar.isValid && bookAvatar.isHuman) a.bookHeadAvatar = bookAvatar;
    }

    static void LoadSounds(HostelAssets a)
    {
        a.ambience = HostelBuilderUtils.Load<AudioClip>(Sounds + "Exploring Nightmare/Exploring Nightmare 1.wav");
        a.monsterAppear = HostelBuilderUtils.Load<AudioClip>(Sounds + "The Creature/The Creature 2.wav");
        a.jumpScareSting = HostelBuilderUtils.Load<AudioClip>(Sounds + "Close Encounter/Close Encounter 1.wav");
        // Stingers must be SHORT hits. (The pack's tracks are 1-minute ambiences that start quietly,
        // so they were almost silent as scare sounds.)
        a.stingers = new[] { LoadSfx("HorrorSting.mp3") };

        // ---- Game sound effects (Assets/Audio/SFX). Missing files just stay empty - the game still works. ----
        a.knocks = new[] { LoadSfx("Knock_1.wav"), LoadSfx("Knock_2.wav"), LoadSfx("Knock_3.wav") };
        a.doorCreak = LoadSfx("DoorCreak_Open.wav");
        a.doorCreakClose = LoadSfx("DoorCreak_Close.wav");
        a.doorSlam = LoadSfx("DoorSlam.wav");
        a.doorLock = LoadSfx("DoorLock.wav");
        a.lightBuzz = LoadSfx("LightBuzz.mp3");
        a.lightFlicker = LoadSfx("LightFlicker.wav");
        a.heartbeat = LoadSfx("Heartbeat_Loop.wav");
        a.panicHeartbeat = LoadSfx("Heartbeat_Panic.mp3");
        a.scream = LoadSfx("Scream.wav");
        a.flashlightClick = LoadSfx("FlashlightClick.wav");
        a.batteryPickup = LoadSfx("BatteryPickup.wav");
        a.registerPage = LoadSfx("RegisterPage.wav");
        a.whisper = LoadSfx("Whispers.wav");
        AudioClip jump = LoadSfx("JumpScareSting.wav");
        if (jump != null) a.jumpScareSting = jump;
        a.ratSqueaks = new[] { LoadSfx("RatSqueak_1.wav"), LoadSfx("RatSqueak_2.wav"), LoadSfx("RatSqueak_3.wav") };
        a.ratScurry = LoadSfx("RatScurry_Loop.wav");
        // Laugh / cry: any file in your Downloads with "laugh" or "cry/crying/sob/weep" in its name
        // is copied in automatically. Download one from Freesound and rebuild - that's all.
        a.laughs = ImportFromDownloads("Laugh", new[] { "laugh", "giggle", "cackle", "chuckle" });
        a.cries = ImportFromDownloads("Cry", new[] { "cry", "crying", "sob", "weep" });
        a.demonRoar = LoadSfx("DemonRoar.wav");
        a.phoneRing = LoadSfx("PhoneRing.wav");
        a.rainLoop = LoadSfx("Rain_Loop.wav");
        a.thunders = new[] { LoadSfx("Thunder_1.wav"), LoadSfx("Thunder_2.wav") };
        a.phonePickup = LoadSfx("PhonePickup.wav");
        a.phoneStatic = LoadSfx("PhoneStatic_Loop.wav");
        a.demonGrowl = LoadSfx("DemonGrowl.wav");
        a.woodCrack = LoadSfx("WoodCrack.wav");
        a.doorBreak = LoadSfx("DoorBreak.wav");
        a.bodyFall = LoadSfx("BodyFall.wav");
        a.clockChime = LoadSfx("ClockChime.wav");
        a.deathDrone = LoadSfx("DeathDrone.wav");
        a.fleshTears = new[] { LoadSfx("FleshTear_1.wav"), LoadSfx("FleshTear_2.wav"), LoadSfx("FleshTear_3.wav") };
        a.boneCrunch = LoadSfx("BoneCrunch.wav");
        a.footsteps = SliceFootsteps(SfxFolder + "/Footsteps_Raw.mp3", SfxFolder + "/Footsteps");
    }

    const string SfxFolder = "Assets/Audio/SFX";

    /// <summary>
    /// Copies sound files from your Downloads folder whose names contain one of the keywords into
    /// Assets/Audio/SFX (named e.g. "Laugh_..."), then returns every "Laugh_..." clip in the project.
    /// </summary>
    /// <summary>Downloaded sounds you DON'T want in the game (so they aren't copied back in on rebuild).</summary>
    static readonly string[] IgnoredDownloads =
    {
        "347911__reasanka__scary-crying-sound-effect-1-mien.wav", // replaced by the real man sobbing
        // Other cries you downloaded - not used, the game keeps only the real male sobbing:
        "216051__wluna__ghost_child_crying.wav",
        "359154__horroraudio__muffled-female-cry.wav",
        "376317__vanoosbree__baby-crying-pitch-shifted.wav",
        "686336__nolit47__e1_crying_11.wav",
    };

    static AudioClip[] ImportFromDownloads(string prefix, string[] keywords)
    {
        string downloads = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "Downloads");
        if (Directory.Exists(downloads))
        {
            foreach (string file in Directory.GetFiles(downloads))
            {
                string ext = Path.GetExtension(file).ToLower();
                if (ext != ".wav" && ext != ".mp3" && ext != ".ogg") continue;
                string name = Path.GetFileName(file).ToLower();
                if (!keywords.Any(k => name.Contains(k))) continue;
                if (IgnoredDownloads.Any(ignored => name == ignored.ToLower())) continue; // sounds you decided not to use
                if (prefix == "Cry" && name.Contains("crystal")) continue;
                string dest = SfxFolder + "/" + prefix + "_" + Path.GetFileName(file);
                if (!File.Exists(dest))
                {
                    File.Copy(file, dest);
                    AssetDatabase.ImportAsset(dest);
                    Debug.Log("[Hostel Builder] Added sound from Downloads: " + dest);
                }
            }
        }
        List<AudioClip> clips = new List<AudioClip>();
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SfxFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileName(path).StartsWith(prefix + "_")) clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
        }
        return clips.ToArray();
    }

    static AudioClip LoadSfx(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<AudioClip>(SfxFolder + "/" + fileName); // null if missing - that's OK
    }

    /// <summary>
    /// The footsteps download is ONE recording of someone walking. The game plays one step per
    /// footfall, so we cut the recording into single steps: find each loud "thud" and save a
    /// short WAV file around it. Only done once (the files are kept).
    /// </summary>
    static AudioClip[] SliceFootsteps(string sourcePath, string outFolder)
    {
        List<AudioClip> steps = new List<AudioClip>();
        if (AssetDatabase.IsValidFolder(outFolder))
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { outFolder }))
                steps.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid)));
            if (steps.Count > 0) return steps.ToArray();
        }

        AudioImporter importer = AssetImporter.GetAtPath(sourcePath) as AudioImporter;
        if (importer == null) return steps.ToArray();
        // The samples can only be read if the clip is fully decompressed when loaded.
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        if (settings.loadType != AudioClipLoadType.DecompressOnLoad)
        {
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(sourcePath);
        if (clip == null) return steps.ToArray();
        clip.LoadAudioData();

        int channels = clip.channels, rate = clip.frequency;
        float[] data = new float[clip.samples * channels];
        if (!clip.GetData(data, 0)) { Debug.LogWarning("[Hostel Builder] Couldn't read footstep samples."); return steps.ToArray(); }

        // Mix to mono and measure loudness in 10 ms windows.
        float[] mono = new float[clip.samples];
        for (int i = 0; i < clip.samples; i++)
        {
            float sum = 0f;
            for (int c = 0; c < channels; c++) sum += data[i * channels + c];
            mono[i] = sum / channels;
        }
        int window = rate / 100;
        int windows = mono.Length / window;
        float[] loud = new float[windows];
        float maxLoud = 0f;
        for (int w = 0; w < windows; w++)
        {
            float peak = 0f;
            for (int i = w * window; i < (w + 1) * window; i++) peak = Mathf.Max(peak, Mathf.Abs(mono[i]));
            loud[w] = peak;
            maxLoud = Mathf.Max(maxLoud, peak);
        }

        // A step starts where loudness jumps above 35% of the loudest point, at least 0.25 s after the last step.
        List<int> onsets = new List<int>();
        int lastOnset = -1000;
        for (int w = 1; w < windows; w++)
        {
            if (loud[w] > maxLoud * 0.35f && loud[w - 1] <= maxLoud * 0.35f && w - lastOnset > 25)
            {
                onsets.Add(w);
                lastOnset = w;
            }
        }

        HostelBuilderUtils.EnsureFolder(outFolder);
        int made = 0;
        foreach (int w in onsets)
        {
            if (made >= 6) break;
            int start = Mathf.Max(0, (w - 2) * window);           // 20 ms before the thud
            int length = Mathf.Min(mono.Length - start, rate * 35 / 100); // 0.35 s long
            if (length < rate / 10) continue;
            float[] slice = new float[length];
            for (int i = 0; i < length; i++)
            {
                float fade = i > length - rate / 20 ? (length - i) / (rate / 20f) : 1f; // quick fade-out
                slice[i] = mono[start + i] * fade;
            }
            string path = outFolder + "/Footstep_" + (made + 1) + ".wav";
            WriteWav(path, slice, rate);
            made++;
        }
        AssetDatabase.Refresh();
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { outFolder }))
            steps.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid)));
        Debug.Log("[Hostel Builder] Cut " + steps.Count + " single footsteps out of the walking recording.");
        return steps.ToArray();
    }

    /// <summary>Saves mono samples as a 16-bit WAV file.</summary>
    static void WriteWav(string path, float[] samples, int rate)
    {
        using (BinaryWriter w = new BinaryWriter(File.Create(path)))
        {
            int dataBytes = samples.Length * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + dataBytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            w.Write(System.Text.Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(dataBytes);
            foreach (float s in samples) w.Write((short)Mathf.Clamp(s * 32767f, -32767f, 32767f));
        }
    }

    // =====================================================================================
    // FONT
    // =====================================================================================

    /// <summary>
    /// Makes a TextMeshPro font from the typewriter font in Assets/Fonts.
    /// If there is no font file, uses TextMeshPro's default font instead.
    /// </summary>
    static TMP_FontAsset CreateFontAsset()
    {
        const string assetPath = "Assets/Fonts/SpecialElite SDF.asset";
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null) return existing;

        Font source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/SpecialElite-Regular.ttf");
        if (source == null)
        {
            // Any other font the user dropped into Assets/Fonts
            string guid = AssetDatabase.FindAssets("t:Font", new[] { "Assets/Fonts" }).FirstOrDefault();
            if (guid != null) source = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(guid));
        }
        if (source == null)
        {
            Debug.LogWarning("[Hostel Builder] No font found in Assets/Fonts - using the TextMeshPro default font.");
            return TMP_Settings.defaultFontAsset;
        }

        TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (font == null) return TMP_Settings.defaultFontAsset;
        font.name = "SpecialElite SDF";

        AssetDatabase.CreateAsset(font, assetPath);
        // The atlas texture and material must be saved INSIDE the font asset, or they'd be lost.
        font.atlasTextures[0].name = "SpecialElite SDF Atlas";
        AssetDatabase.AddObjectToAsset(font.atlasTextures[0], font);
        font.material.name = "SpecialElite SDF Material";
        AssetDatabase.AddObjectToAsset(font.material, font);

        // Pre-render the common characters so text appears instantly.
        font.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,:;!?'\"-_()[]/|+*&%#@<>=", out string _);
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();
        return font;
    }

    // =====================================================================================
    // BATTERY PREFAB (no battery model was imported, so we build a small one)
    // =====================================================================================

    static GameObject CreateBatteryPrefab()
    {
        Material body = CreateLitMaterial("Mat_BatteryBody", new Color(0.08f, 0.08f, 0.085f), Color.black, 0.55f, 0.2f);
        Material band = CreateLitMaterial("Mat_BatteryBand", new Color(0.55f, 0.42f, 0.12f), Color.black, 0.45f, 0.6f);
        Material cap = CreateLitMaterial("Mat_BatteryCap", new Color(0.6f, 0.6f, 0.62f), Color.black, 0.8f, 1f);

        GameObject root = new GameObject("Battery");
        AddPart(root.transform, PrimitiveType.Cylinder, "Body", Vector3.zero, new Vector3(0.034f, 0.03f, 0.034f), body);
        AddPart(root.transform, PrimitiveType.Cylinder, "Band", new Vector3(0f, 0.012f, 0f), new Vector3(0.0345f, 0.012f, 0.0345f), band);
        AddPart(root.transform, PrimitiveType.Cylinder, "Cap", new Vector3(0f, 0.033f, 0f), new Vector3(0.012f, 0.004f, 0.012f), cap);

        // A trigger collider so the interaction ray can "see" it.
        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.12f;

        // A very faint glint so it can be spotted in the dark.
        GameObject glint = new GameObject("Glint");
        glint.transform.SetParent(root.transform, false);
        glint.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        Light l = glint.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(0.9f, 0.8f, 0.5f);
        l.intensity = 0.25f;
        l.range = 0.6f;

        root.AddComponent<BatteryPickup>();

        string path = GeneratedFolder + "/Battery.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // =====================================================================================
    // RAT PREFAB (no rat model was imported, so we build a small one - it's tiny and dark)
    // =====================================================================================

    static GameObject CreateRatPrefab()
    {
        Material fur = CreateLitMaterial("Mat_RatFur", new Color(0.11f, 0.09f, 0.08f), Color.black, 0.25f, 0f);
        Material pink = CreateLitMaterial("Mat_RatPink", new Color(0.55f, 0.36f, 0.36f), Color.black, 0.4f, 0f);
        Material eye = CreateLitMaterial("Mat_RatEye", new Color(0.01f, 0.01f, 0.01f), Color.black, 0.95f, 0f); // glossy = catches the flashlight

        GameObject root = new GameObject("Rat");
        GameObject bodyGO = new GameObject("Body");
        bodyGO.transform.SetParent(root.transform, false);
        Transform body = bodyGO.transform;

        // (Rat faces +Z. Sizes are in metres - a rat is about 25 cm long without the tail.)
        AddPart(body, PrimitiveType.Sphere, "Chest", new Vector3(0f, 0.035f, 0.02f), new Vector3(0.065f, 0.055f, 0.12f), fur);
        AddPart(body, PrimitiveType.Sphere, "Hips", new Vector3(0f, 0.037f, -0.045f), new Vector3(0.075f, 0.062f, 0.095f), fur);
        AddPart(body, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.04f, 0.085f), new Vector3(0.048f, 0.043f, 0.075f), fur);
        AddPart(body, PrimitiveType.Sphere, "Nose", new Vector3(0f, 0.036f, 0.124f), new Vector3(0.014f, 0.012f, 0.014f), pink);
        AddPart(body, PrimitiveType.Sphere, "EarL", new Vector3(-0.018f, 0.066f, 0.072f), new Vector3(0.024f, 0.024f, 0.007f), pink);
        AddPart(body, PrimitiveType.Sphere, "EarR", new Vector3(0.018f, 0.066f, 0.072f), new Vector3(0.024f, 0.024f, 0.007f), pink);
        AddPart(body, PrimitiveType.Sphere, "EyeL", new Vector3(-0.016f, 0.05f, 0.103f), Vector3.one * 0.009f, eye);
        AddPart(body, PrimitiveType.Sphere, "EyeR", new Vector3(0.016f, 0.05f, 0.103f), Vector3.one * 0.009f, eye);
        for (int i = 0; i < 4; i++) // little feet
        {
            float x = i % 2 == 0 ? -0.025f : 0.025f;
            float z = i < 2 ? 0.045f : -0.05f;
            AddPart(body, PrimitiveType.Sphere, "Foot" + i, new Vector3(x, 0.008f, z), new Vector3(0.016f, 0.01f, 0.024f), pink);
        }

        // Tail: a chain of 5 joints, each holding a thin segment, so it can swish like a real tail.
        Transform parent = body;
        Vector3 jointPos = new Vector3(0f, 0.03f, -0.09f);
        Transform[] joints = new Transform[5];
        for (int i = 0; i < joints.Length; i++)
        {
            GameObject joint = new GameObject("TailJoint" + i);
            joint.transform.SetParent(parent, false);
            joint.transform.localPosition = jointPos;
            float thick = 0.009f - i * 0.0013f;
            GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            seg.name = "TailSegment";
            Object.DestroyImmediate(seg.GetComponent<Collider>());
            seg.transform.SetParent(joint.transform, false);
            seg.transform.localPosition = new Vector3(0f, -0.002f, -0.02f);
            seg.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            seg.transform.localScale = new Vector3(thick, 0.021f, thick);
            seg.GetComponent<Renderer>().sharedMaterial = pink;
            joints[i] = joint.transform;
            parent = joint.transform;
            jointPos = new Vector3(0f, -0.002f, -0.04f); // next joint at the end of this segment, drooping a little
        }

        // Tiny parts don't need shadows - turning them off saves a lot of rendering work.
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        Rat rat = root.AddComponent<Rat>();
        HostelBuilderUtils.Set(rat, "body", body);
        HostelBuilderUtils.SetArray(rat, "tailJoints", joints);

        string path = GeneratedFolder + "/Rat.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static void AddPart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = pos;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = mat;
    }

    // =====================================================================================
    // POST-PROCESSING PROFILE
    // =====================================================================================

    /// <summary>Bigger shadow maps for spot/point lights = smooth shadow edges instead of pixelated blobs.</summary>
    static void ImproveShadowQuality()
    {
        foreach (string path in new[] { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" })
        {
            Object asset = AssetDatabase.LoadAssetAtPath<Object>(path);
            if (asset == null) continue;
            SerializedObject so = new SerializedObject(asset);
            SetIntIfExists(so, "m_AdditionalLightsShadowmapResolution", 4096);
            SetIntIfExists(so, "m_AdditionalLightsShadowResolutionTierHigh", 2048);
            // Draw the game at 85% resolution and scale it up: very hard to notice in a dark,
            // grainy horror game, but a big saving for the graphics card (= smoother).
            SerializedProperty scale = so.FindProperty("m_RenderScale");
            if (scale != null) scale.floatValue = 0.85f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void SetIntIfExists(SerializedObject so, string field, int value)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p != null) p.intValue = value;
    }

    /// <summary>Creates the URP Volume Profile: grain, vignette, colour grading, etc.</summary>
    static VolumeProfile CreateVolumeProfile()
    {
        string path = GeneratedFolder + "/HostelVolumeProfile.asset";
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        // Film grain (medium)
        FilmGrain grain = Add<FilmGrain>(profile);
        grain.type.Override(FilmGrainLookup.Medium3);
        grain.intensity.Override(0.35f);
        grain.response.Override(0.75f);

        // Vignette (strong, dark)
        Vignette vignette = Add<Vignette>(profile);
        vignette.color.Override(Color.black);
        vignette.intensity.Override(0.42f);
        vignette.smoothness.Override(0.45f);
        vignette.rounded.Override(false);

        // Chromatic aberration (subtle, HorrorEffects raises it with danger)
        ChromaticAberration chroma = Add<ChromaticAberration>(profile);
        chroma.intensity.Override(0.08f);

        // Lens distortion (0 = off; HorrorEffects makes the screen "breathe" with it)
        LensDistortion lens = Add<LensDistortion>(profile);
        lens.intensity.Override(0f);
        lens.scale.Override(1.02f);

        // Bloom (subtle)
        Bloom bloom = Add<Bloom>(profile);
        bloom.threshold.Override(1.0f);
        bloom.intensity.Override(0.35f);
        bloom.scatter.Override(0.65f);

        // Tonemapping
        Tonemapping tone = Add<Tonemapping>(profile);
        tone.mode.Override(TonemappingMode.ACES);

        // Colour grading: desaturated, cold green-grey, crushed blacks
        ColorAdjustments color = Add<ColorAdjustments>(profile);
        color.postExposure.Override(0.55f); // overall brightness of the final image
        color.contrast.Override(22f);
        color.saturation.Override(-45f);
        color.colorFilter.Override(new Color(0.86f, 0.95f, 0.9f));

        WhiteBalance wb = Add<WhiteBalance>(profile);
        wb.temperature.Override(-18f);
        wb.tint.Override(-8f);

        LiftGammaGain lgg = Add<LiftGammaGain>(profile);
        lgg.lift.Override(new Vector4(0.98f, 1.0f, 0.99f, -0.025f)); // negative w = crushed blacks (more negative = darker shadows)
        lgg.gamma.Override(new Vector4(1f, 1f, 1f, -0.02f));
        lgg.gain.Override(new Vector4(1f, 1f, 1f, 0f));

        // Motion blur (low)
        MotionBlur blur = Add<MotionBlur>(profile);
        blur.mode.Override(MotionBlurMode.CameraOnly);
        blur.quality.Override(MotionBlurQuality.Low);
        blur.intensity.Override(0f); // off: it made small frame-rate dips look like a juddering smear

        // Depth of field OFF
        DepthOfField dof = Add<DepthOfField>(profile);
        dof.mode.Override(DepthOfFieldMode.Off);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    /// <summary>Adds one effect to the profile and saves it inside the profile asset.</summary>
    static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T component = profile.Add<T>(false);
        component.name = typeof(T).Name;
        component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }
}

/// <summary>
/// Reads a BINARY .fbx file (the kind Mixamo gives you) just enough to find out which texture
/// files each material uses. FBX files are a tree of "nodes"; we only look at the Material and
/// Texture objects and the "Connections" list that links them together.
/// (You don't need to understand this for the game - it's a helper for the builder.)
/// </summary>
public static class MixamoFbxReader
{
    public class MaterialInfo
    {
        public string name, diffuse, normal, opacity;
    }

    class Node
    {
        public string name;
        public List<object> props = new List<object>();
        public List<Node> children = new List<Node>();
    }

    public static List<MaterialInfo> ReadMaterials(string path)
    {
        List<MaterialInfo> result = new List<MaterialInfo>();
        try
        {
            using (BinaryReader r = new BinaryReader(File.OpenRead(path)))
            {
                byte[] magic = r.ReadBytes(20);
                if (System.Text.Encoding.ASCII.GetString(magic) != "Kaydara FBX Binary  ") return result; // not binary FBX
                r.ReadBytes(3);
                uint version = r.ReadUInt32();

                List<Node> top = new List<Node>();
                while (r.BaseStream.Position < r.BaseStream.Length)
                {
                    Node n = ReadNode(r, version);
                    if (n == null) break;
                    top.Add(n);
                }

                // id -> (type, name, file)
                Dictionary<long, string[]> objects = new Dictionary<long, string[]>();
                List<Node> connections = new List<Node>();
                foreach (Node n in top)
                {
                    if (n.name == "Objects")
                    {
                        foreach (Node o in n.children)
                        {
                            if ((o.name != "Material" && o.name != "Texture") || o.props.Count < 2) continue;
                            if (!(o.props[0] is long id) || !(o.props[1] is string fullName)) continue;
                            string shortName = fullName.Split('\0')[0];
                            string file = "";
                            foreach (Node k in o.children)
                                if ((k.name == "RelativeFilename" || k.name == "FileName") && k.props.Count > 0 && k.props[0] is string fn && fn.Length > 0) file = fn;
                            objects[id] = new[] { o.name, shortName, file.Replace('\\', '/') };
                        }
                    }
                    else if (n.name == "Connections") connections = n.children;
                }

                Dictionary<long, MaterialInfo> mats = new Dictionary<long, MaterialInfo>();
                foreach (var kv in objects)
                    if (kv.Value[0] == "Material") mats[kv.Key] = new MaterialInfo { name = kv.Value[1] };

                foreach (Node c in connections)
                {
                    if (c.props.Count < 4 || !(c.props[1] is long child) || !(c.props[2] is long parent) || !(c.props[3] is string slot)) continue;
                    if (!objects.TryGetValue(child, out string[] tex) || tex[0] != "Texture" || !mats.TryGetValue(parent, out MaterialInfo m)) continue;
                    string file = Path.GetFileName(tex[2]);
                    if (slot == "DiffuseColor") m.diffuse = file;
                    else if (slot == "NormalMap" || (slot == "Bump" && m.normal == null)) m.normal = file;
                    else if (slot == "TransparentColor") m.opacity = file;
                }
                result.AddRange(mats.Values);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[Hostel Builder] Couldn't read materials from " + path + ": " + e.Message);
        }
        return result;
    }

    static Node ReadNode(BinaryReader r, uint version)
    {
        long end, propCount;
        if (version >= 7500) { end = (long)r.ReadUInt64(); propCount = (long)r.ReadUInt64(); r.ReadUInt64(); }
        else { end = r.ReadUInt32(); propCount = r.ReadUInt32(); r.ReadUInt32(); }
        int nameLength = r.ReadByte();
        string name = System.Text.Encoding.ASCII.GetString(r.ReadBytes(nameLength));
        if (end == 0) return null; // "null record" = end of a list

        Node node = new Node { name = name };
        for (long i = 0; i < propCount; i++)
        {
            char type = (char)r.ReadByte();
            switch (type)
            {
                case 'Y': node.props.Add((object)r.ReadInt16()); break;
                case 'C': node.props.Add((object)r.ReadByte()); break;
                case 'I': node.props.Add((object)r.ReadInt32()); break;
                case 'F': node.props.Add((object)r.ReadSingle()); break;
                case 'D': node.props.Add((object)r.ReadDouble()); break;
                case 'L': node.props.Add((object)r.ReadInt64()); break;
                case 'f': case 'd': case 'l': case 'i': case 'b':
                    r.ReadUInt32(); r.ReadUInt32();
                    uint compressedLength = r.ReadUInt32();
                    r.BaseStream.Seek(compressedLength, SeekOrigin.Current);
                    node.props.Add(null);
                    break;
                case 'S':
                    node.props.Add(System.Text.Encoding.UTF8.GetString(r.ReadBytes((int)r.ReadUInt32())));
                    break;
                case 'R':
                    r.BaseStream.Seek(r.ReadUInt32(), SeekOrigin.Current);
                    node.props.Add(null);
                    break;
                default:
                    throw new IOException("Unknown FBX property type " + type);
            }
        }
        while (r.BaseStream.Position < end)
        {
            Node child = ReadNode(r, version);
            if (child == null) break;
            node.children.Add(child);
        }
        r.BaseStream.Position = end;
        return node;
    }
}

