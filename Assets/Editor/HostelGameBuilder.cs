using System.IO;
using System;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object; // "Object" means Unity's Object (not C#'s System.Object)

/// <summary>
/// THE ONE BUTTON: menu bar -> "Hostel Game" -> "Build Everything".
///
/// What it does, in order:
///   0. Imports TextMeshPro Essentials if they are missing (then continues automatically).
///   1. Prepares assets (Humanoid rigs, animator controllers, URP materials, font, textures, prefabs, post-processing).
///   2. Builds the MainMenu scene.
///   3. Builds the Game scene (corridor, doors, lights, props, player, monsters, UI, managers).
///   4. Adds both scenes to Build Settings and opens the main menu.
/// Safe to run again at any time - it rebuilds the scenes from scratch.
/// </summary>
public static class HostelGameBuilder
{
    public const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    public const string GameScenePath = "Assets/Scenes/Game.unity";

    static bool buildQueued;

    /// <summary>
    /// Bump this number every time the builder changes. Unity then offers to rebuild
    /// automatically, so the scenes can never be out of date.
    /// </summary>
    public const int BuilderVersion = 45;
    public const string VersionFile = "Assets/Art/Generated/BuildVersion.txt";

    /// <summary>Which builder version made the current scenes (0 = never built).</summary>
    public static int BuiltVersion()
    {
        if (!File.Exists(VersionFile)) return 0;
        int.TryParse(File.ReadAllText(VersionFile).Trim(), out int v);
        return v;
    }

    [MenuItem("Hostel Game/Build Everything", false, 0)]
    public static void BuildEverything()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Hostel Game", "Please stop Play mode first, then click Build Everything again.", "OK");
            return;
        }
        // Ask to save any open scene changes first (so nothing of yours is lost).
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (!TmpEssentialsReady())
        {
            ImportTmpEssentialsThenBuild();
            return;
        }
        RunBuild();
    }

    [MenuItem("Hostel Game/Open Main Menu Scene", false, 20)]
    static void OpenMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(MenuScenePath); }

    [MenuItem("Hostel Game/Open Game Scene", false, 21)]
    static void OpenGame() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(GameScenePath); }

    // ------------------------------------------------------------------ TextMeshPro essentials

    static bool TmpEssentialsReady()
    {
        return AssetDatabase.FindAssets("t:TMP_Settings").Length > 0;
    }

    static void ImportTmpEssentialsThenBuild()
    {
        Debug.Log("[Hostel Builder] Importing TextMeshPro Essential Resources...");
        buildQueued = false;
        AssetDatabase.importPackageCompleted += OnPackageImported;
        AssetDatabase.importPackageFailed += OnPackageFailed;
        AssetDatabase.importPackageCancelled += OnPackageCancelled;

        TMP_PackageResourceImporter.ImportResources(true, false, false);

        // Sometimes the import finishes immediately - if so, carry on.
        AssetDatabase.Refresh();
        if (TmpEssentialsReady()) QueueBuild();
    }

    static void OnPackageImported(string packageName)
    {
        Unsubscribe();
        QueueBuild();
    }

    static void OnPackageFailed(string packageName, string error)
    {
        Unsubscribe();
        EditorUtility.DisplayDialog("Hostel Game",
            "TextMeshPro Essentials could not be imported automatically:\n" + error +
            "\n\nPlease use Window > TextMeshPro > Import TMP Essential Resources, then click Build Everything again.", "OK");
    }

    static void OnPackageCancelled(string packageName)
    {
        Unsubscribe();
    }

    static void Unsubscribe()
    {
        AssetDatabase.importPackageCompleted -= OnPackageImported;
        AssetDatabase.importPackageFailed -= OnPackageFailed;
        AssetDatabase.importPackageCancelled -= OnPackageCancelled;
    }

    static void QueueBuild()
    {
        if (buildQueued) return;
        buildQueued = true;
        Unsubscribe();
        // Wait one editor tick so the imported files are fully registered.
        EditorApplication.delayCall += () =>
        {
            if (!TmpEssentialsReady())
            {
                EditorUtility.DisplayDialog("Hostel Game", "TextMeshPro Essentials are still importing. Please click Build Everything again in a moment.", "OK");
                return;
            }
            RunBuild();
        };
    }

    // ------------------------------------------------------------------ the build

    static void RunBuild()
    {
        try
        {
            HostelBuilderUtils.EnsureFolder("Assets/Scenes");

            // Editor-only: compile shaders in the background (no freezes). The register-photo step
            // renders every student with shadows behind the intro screen, so their shaders are
            // ready before you open a door (no blue flash either).
            EditorSettings.asyncShaderCompilation = true;

            HostelAssets assets = HostelAssetSetup.Run();

            EditorUtility.DisplayProgressBar("Hostel Game", "Building main menu scene...", 0.75f);
            HostelSceneBuilder.BuildMenuScene(assets, MenuScenePath);

            EditorUtility.DisplayProgressBar("Hostel Game", "Building game scene...", 0.85f);
            HostelSceneBuilder.BuildGameScene(assets, GameScenePath);

            // Build Settings: menu first (index 0), then the game.
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(GameScenePath, true),
            };

            File.WriteAllText(VersionFile, BuilderVersion.ToString());
            // Remember (for this whole Unity session) that we just rebuilt, so the
            // "please rebuild" check can never get stuck asking again and again.
            SessionState.SetInt("HostelGame_RebuiltVersion", BuilderVersion);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(MenuScenePath);

            Debug.Log("[Hostel Builder] DONE! Press Play in the MainMenu scene.");
            EditorUtility.DisplayDialog("Hostel Warden's Night",
                "Everything is built!\n\n" +
                "- Scenes: Assets/Scenes/MainMenu.unity and Game.unity\n" +
                "- Both are in Build Settings\n\n" +
                "The MainMenu scene is now open. Press Play to start.\n\n" +
                "Tip: the Console lists which rooms are FAKE (turn this off on the StudentManager before presenting).",
                "Let's go");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Hostel Game", "Something went wrong while building:\n\n" + e.Message + "\n\nCheck the Console for details.", "OK");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }
}

// =====================================================================================
// HELPERS used by all the builder scripts (kept in this file so Unity always compiles them together)
// =====================================================================================

/// <summary>
/// Small helper methods used by the "Build Everything" editor scripts.
/// (Editor scripts only run inside the Unity Editor, never in the final game.)
/// </summary>
public static class HostelBuilderUtils
{
    // ------------------------------------------------------------------ finding assets

    /// <summary>
    /// Loads an asset from an exact path. If it's not there, searches the whole project
    /// for a file with the same name. Returns null (with a warning) if nothing is found.
    /// </summary>
    public static T Load<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;

        string fileName = Path.GetFileNameWithoutExtension(path);
        foreach (string guid in AssetDatabase.FindAssets(fileName))
        {
            string found = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(found) != fileName) continue;
            if (found.Contains("/HDRP/")) continue; // never use HDRP versions in a URP project
            asset = AssetDatabase.LoadAssetAtPath<T>(found);
            if (asset != null)
            {
                Debug.Log("[Hostel Builder] Found '" + fileName + "' at " + found);
                return asset;
            }
        }
        Debug.LogWarning("[Hostel Builder] Could not find " + path + " - a placeholder will be used.");
        return null;
    }

    // ------------------------------------------------------------------ creating objects

    /// <summary>Creates an empty GameObject under a parent.</summary>
    public static GameObject Empty(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    /// <summary>Places a prefab in the scene (keeping the prefab link). Returns null if prefab is null.</summary>
    public static GameObject Spawn(GameObject prefab, Transform parent, Vector3 position, Quaternion rotation)
    {
        if (prefab == null) return null;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.rotation = rotation;
        return go;
    }

    // ------------------------------------------------------------------ measuring and placing

    /// <summary>The world-space box that contains every visible part of an object.</summary>
    public static Bounds GetBounds(GameObject go)
    {
        // Only count renderers that are switched on (so hidden parts don't affect the size).
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool first = true;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.enabled) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    /// <summary>
    /// Moves an object so its bounding box's minimum corner lands on the given values.
    /// Pass float.NaN for an axis you don't want to change.
    /// </summary>
    public static void MoveBoundsMinTo(GameObject go, float x, float y, float z)
    {
        Bounds b = GetBounds(go);
        Vector3 shift = Vector3.zero;
        if (!float.IsNaN(x)) shift.x = x - b.min.x;
        if (!float.IsNaN(y)) shift.y = y - b.min.y;
        if (!float.IsNaN(z)) shift.z = z - b.min.z;
        go.transform.position += shift;
    }

    /// <summary>Scales an object so its LONGEST side equals "size" metres.</summary>
    public static void FitLongestSide(GameObject go, float size)
    {
        Bounds b = GetBounds(go);
        float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (longest < 0.0001f) return;
        go.transform.localScale *= size / longest;
    }

    /// <summary>Scales an object so it is exactly "height" metres tall.</summary>
    public static void FitHeight(GameObject go, float height)
    {
        Bounds b = GetBounds(go);
        if (b.size.y < 0.0001f) return;
        go.transform.localScale *= height / b.size.y;
    }

    /// <summary>Turns an object 90 degrees if needed so its longest flat side runs along the given axis (X or Z).</summary>
    public static void AlignLongAxis(GameObject go, bool alongZ)
    {
        Bounds b = GetBounds(go);
        bool currentlyAlongZ = b.size.z >= b.size.x;
        if (currentlyAlongZ != alongZ) go.transform.Rotate(0f, 90f, 0f, Space.World);
    }

    /// <summary>Moves an object so the centre of its base sits at (x, floorY, z).</summary>
    public static void PlaceOnFloor(GameObject go, float x, float floorY, float z)
    {
        Bounds b = GetBounds(go);
        go.transform.position += new Vector3(x - b.center.x, floorY - b.min.y, z - b.center.z);
    }

    /// <summary>Adds an invisible box collider that wraps the whole object (so you can't walk through it).</summary>
    public static void AddBoxColliderFromBounds(GameObject go)
    {
        Bounds world = GetBounds(go);
        BoxCollider box = go.AddComponent<BoxCollider>();
        // Convert the world box into the object's local space.
        box.center = go.transform.InverseTransformPoint(world.center);
        Vector3 s = go.transform.lossyScale;
        box.size = new Vector3(
            world.size.x / Mathf.Max(0.0001f, Mathf.Abs(s.x)),
            world.size.y / Mathf.Max(0.0001f, Mathf.Abs(s.y)),
            world.size.z / Mathf.Max(0.0001f, Mathf.Abs(s.z)));
        // (Rotation is ignored; good enough for props that are only rotated around Y by 0/90/180.)
    }

    /// <summary>Makes an invisible wall/floor collider.</summary>
    public static void InvisibleBox(string name, Transform parent, Vector3 center, Vector3 size)
    {
        GameObject go = Empty(name, parent);
        go.transform.position = center;
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.size = size;
    }

    // ------------------------------------------------------------------ wiring private [SerializeField] fields

    /// <summary>Sets a private [SerializeField] object field by name. Logs an error if the name is wrong.</summary>
    public static void Set(Object target, string field, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogError("[Hostel Builder] No field '" + field + "' on " + target.GetType().Name); return; }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetFloat(Object target, string field, float value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogError("[Hostel Builder] No field '" + field + "' on " + target.GetType().Name); return; }
        p.floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetInt(Object target, string field, int value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogError("[Hostel Builder] No field '" + field + "' on " + target.GetType().Name); return; }
        p.intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetBool(Object target, string field, bool value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogError("[Hostel Builder] No field '" + field + "' on " + target.GetType().Name); return; }
        p.boolValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Fills an array field (e.g. GameObject[] or AudioClip[]) with values. Null entries are skipped.</summary>
    public static void SetArray<T>(Object target, string field, T[] values) where T : Object
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null || !p.isArray) { Debug.LogError("[Hostel Builder] No array '" + field + "' on " + target.GetType().Name); return; }
        int count = 0;
        foreach (T v in values) if (v != null) count++;
        p.arraySize = count;
        int i = 0;
        foreach (T v in values)
        {
            if (v == null) continue;
            p.GetArrayElementAtIndex(i).objectReferenceValue = v;
            i++;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ folders

    /// <summary>Makes sure a folder like "Assets/Art/Generated" exists.</summary>
    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}

// =====================================================================================
// AUTO-REBUILD CHECK: if the builder was updated but the scenes weren't rebuilt yet,
// Unity asks to rebuild (on load, and when you press Play).
// =====================================================================================

[InitializeOnLoad]
public static class HostelAutoRebuildCheck
{
    static bool askedThisSession;

    static HostelAutoRebuildCheck()
    {
        EditorApplication.delayCall += CheckOnLoad;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    static bool ScenesOutOfDate()
    {
        // Already rebuilt THIS builder version in this Unity session? Then don't ask again (prevents an
        // endless loop). A newer builder version always asks again.
        if (SessionState.GetInt("HostelGame_RebuiltVersion", 0) >= HostelGameBuilder.BuilderVersion) return false;
        return HostelGameBuilder.BuiltVersion() < HostelGameBuilder.BuilderVersion;
    }

    static void CheckOnLoad()
    {
        if (askedThisSession || EditorApplication.isPlayingOrWillChangePlaymode || !ScenesOutOfDate()) return;
        askedThisSession = true;
        AskToRebuild("The Hostel game builder was updated with new fixes.");
    }

    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.ExitingEditMode || !ScenesOutOfDate()) return;
        // Stop Play mode from starting with old scenes, then offer to rebuild.
        EditorApplication.isPlaying = false;
        EditorApplication.delayCall += () => AskToRebuild("Your scenes are from an older build, so the latest fixes are missing.");
    }

    static void AskToRebuild(string reason)
    {
        bool yes = EditorUtility.DisplayDialog("Hostel Warden's Night",
            reason + "\n\nRebuild the scenes now? (takes a few minutes)", "Rebuild now", "Later");
        if (yes) HostelGameBuilder.BuildEverything();
    }
}

// =====================================================================================
// STUDENT MATERIAL FIX: Mixamo materials sometimes import see-through or glowing.
// This runs automatically whenever a student model is imported.
// =====================================================================================

public class HostelStudentMaterialFixer : AssetPostprocessor
{
    void OnPostprocessMaterial(Material m)
    {
        if (!assetPath.Replace('\\', '/').StartsWith("Assets/Models/Characters/")) return;
        string n = m.name.ToLower();
        bool hairLike = n.Contains("hair") || n.Contains("lash") || n.Contains("brow");

        // No glowing
        if (m.HasProperty("_EmissionColor"))
        {
            m.SetColor("_EmissionColor", Color.black);
            m.DisableKeyword("_EMISSION");
        }
        // Solid (not see-through), except hair/eyelashes which need transparency
        if (!hairLike && m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f)
        {
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 1f);
            m.SetFloat("_SrcBlend", 1f);
            m.SetFloat("_DstBlend", 0f);
            m.SetOverrideTag("RenderType", "Opaque");
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = -1;
        }
        // Skin and cloth aren't shiny metal
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), 0.35f));
    }
}
