using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One "student" standing in a doorway. He is either REAL or a FAKE.
///
/// StudentManager creates him and calls Setup(). A fake gets a list of "tells"
/// (FakeTell objects - see FakeTells.cs) that make him subtly wrong: red eyes,
/// a tilted head, the wrong name, and so on.
///
/// OOP NOTE (encapsulation): important data like IsFake has a public "get" but a
/// private "set", so other scripts can READ it but can't accidentally change it.
/// </summary>
public class Student : MonoBehaviour
{
    // Animator state names (they must match the states made by the editor builder).
    public const string StateBreathingIdle = "BreathingIdle";
    public const string StateSadIdle = "SadIdle";
    public const string StateZombieIdle = "ZombieIdle";

    // ---- Read-only information about this student ----
    public int RoomNumber { get; private set; }
    public string RegisterName { get; private set; }   // the correct full name in the register
    public string SpokenName { get; private set; }     // the name he SAYS (wrong if he's a fake with that tell)
    public string SpokenLine { get; private set; }     // what he says after his name
    public bool IsFake { get; private set; }
    public StudentManager Manager { get; private set; }

    /// <summary>True if his door opens the moment you knock (breaks the "never instant" phone rule).</summary>
    public bool AnswersInstantly
    {
        get
        {
            foreach (FakeTell t in tells) if (t is RuleTell rt && rt.OpensInstantly) return true;
            return false;
        }
    }

    // ---- Things the tells need access to ----
    public Animator Animator { get; private set; }
    public Transform HeadBone { get; private set; }
    public Transform SpineBone { get; private set; }
    public Renderer[] Renderers { get; private set; }
    public float Height { get; private set; } = 1.75f;
    public Material RedEyeMaterial { get; private set; }


    private List<FakeTell> tells = new List<FakeTell>();
    private string idleState = StateBreathingIdle;
    private float idleSpeed = 1f;
    private float appearTime;

    private static readonly string[] normalLines =
    {
        "Yes sir, I'm here.",
        "Present, sir.",
        "Sorry sir, I was sleeping.",
        "I'm here, sir. Goodnight.",
        "Yes warden, all fine.",
        "Here, sir. Just studying."
    };

    /// <summary>Called once by StudentManager right after the model is created.</summary>
    public void Setup(StudentManager manager, int roomNumber, string registerName, bool isFake,
                      List<FakeTell> fakeTells, RuntimeAnimatorController controller, Material redEyeMaterial)
    {
        Manager = manager;
        RoomNumber = roomNumber;
        RegisterName = registerName;
        IsFake = isFake;
        RedEyeMaterial = redEyeMaterial;
        tells = fakeTells ?? new List<FakeTell>();

        // Default behaviour = a normal, real student.
        // Real students say just their first name OR their full name (so a full name alone isn't suspicious).
        SpokenName = Random.value < 0.5f ? FirstNameOf(registerName) : registerName;
        SpokenLine = PickNormalLine(manager);
        idleState = Random.value < 0.6f ? StateBreathingIdle : StateSadIdle;
        idleSpeed = Random.Range(0.9f, 1.1f);

        // Find the animator and the bones we may want to bend.
        Animator = GetComponentInChildren<Animator>();
        if (Animator != null)
        {
            if (controller != null) Animator.runtimeAnimatorController = controller;
            Animator.applyRootMotion = false;
            Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (Animator.isHuman)
            {
                HeadBone = Animator.GetBoneTransform(HumanBodyBones.Head);
                SpineBone = Animator.GetBoneTransform(HumanBodyBones.Spine);
            }
        }
        if (HeadBone == null) HeadBone = FindChildContaining(transform, "head");
        if (SpineBone == null) SpineBone = FindChildContaining(transform, "spine");

        Renderers = GetComponentsInChildren<Renderer>();
        Height = MeasureHeight();

        // Let every tell change the student. Each tell class does its own thing (POLYMORPHISM).
        foreach (FakeTell tell in tells)
        {
            tell.OnSetup(this);
        }

        // Hidden until the door opens.
        gameObject.SetActive(false);
    }

    /// <summary>Shows the student in the doorway and starts his idle animation.</summary>
    public void Appear()
    {
        gameObject.SetActive(true);
        appearTime = Time.time;
        PlayIdle(idleState, idleSpeed);
        foreach (FakeTell tell in tells) tell.OnAppear(this);
    }

    /// <summary>Instantly hides the student (after the player decides).</summary>
    public void Vanish()
    {
        gameObject.SetActive(false);
    }

    /// <summary>The full subtitle line, e.g. "Rahul... room 104. Yes sir, I'm here."</summary>
    public string GetSpeech()
    {
        return SpokenName + "... room " + RoomNumber + ". " + SpokenLine;
    }

    /// <summary>The clue the player missed, e.g. "He had no shadow." (empty for real students).</summary>
    public string GetHint()
    {
        return tells.Count > 0 ? tells[0].Hint : "";
    }

    /// <summary>Short list of this student's tells, for the debug log.</summary>
    public string DescribeTells()
    {
        if (tells.Count == 0) return "none";
        List<string> names = new List<string>();
        foreach (FakeTell tell in tells) names.Add(tell.Description);
        return string.Join(", ", names);
    }

    /// <summary>A normal line. If tonight's rule is "real boys always say sir", only lines with "sir".</summary>
    private static string PickNormalLine(StudentManager manager)
    {
        bool mustSaySir = manager != null && manager.HasRule(RuleType.AlwaysSaysSir);
        List<string> pool = new List<string>();
        foreach (string line in normalLines)
            if (!mustSaySir || line.ToLower().Contains("sir")) pool.Add(line);
        return pool[Random.Range(0, pool.Count)];
    }

    /// <summary>His phone-rule clue (if he was reserved as a rule-breaker), otherwise null.</summary>
    public RuleTell PendingRuleTell
    {
        get
        {
            foreach (FakeTell t in tells) if (t is RuleTell rt) return rt;
            return null;
        }
    }

    /// <summary>
    /// Makes this (still unchecked) student tonight's rule-breaker. Used when the phone needs a target
    /// and no reserved fake is left unchecked. His rule effects only start when his door opens.
    /// </summary>
    public void BecomeRuleBreaker(NightRule rule)
    {
        IsFake = true;
        tells.Clear();
        tells.Add(new RuleTell(rule));
    }

    // ---- Methods the tells call to change him ----

    public void SetSpokenName(string newName) { SpokenName = newName; }
    public void SetSpokenLine(string newLine) { SpokenLine = newLine; }
    public void SetIdle(string stateName, float speed) { idleState = stateName; idleSpeed = speed; }

    public void PlayIdle(string stateName, float speed)
    {
        if (Animator == null || Animator.runtimeAnimatorController == null) return;
        Animator.speed = speed;
        Animator.Play(stateName, 0, Random.value); // random start point so students aren't in sync
    }

    private void LateUpdate()
    {
        // LateUpdate runs AFTER the animation, so tells can bend bones on top of it.
        float timeVisible = Time.time - appearTime;
        foreach (FakeTell tell in tells)
        {
            tell.LateTick(this, timeVisible);
        }
    }

    // ---- small helpers ----

    public static string FirstNameOf(string fullName)
    {
        if (string.IsNullOrEmpty(fullName)) return "...";
        int space = fullName.IndexOf(' ');
        return space > 0 ? fullName.Substring(0, space) : fullName;
    }

    private float MeasureHeight()
    {
        if (Renderers == null || Renderers.Length == 0) return 1.75f;
        Bounds b = Renderers[0].bounds;
        foreach (Renderer r in Renderers) b.Encapsulate(r.bounds);
        return Mathf.Clamp(b.size.y, 1f, 2.5f);
    }

    private static Transform FindChildContaining(Transform root, string part)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.ToLower().Contains(part)) return t;
        }
        return null;
    }
}

/// <summary>
/// What one student LOOKS like: which 3D model, clothes/hair/skin colours, height and build.
/// We only have 3 student models, so StudentManager mixes these settings to make
/// every room's student look different. The same look is used for his register photo.
///
/// OOP NOTE: a plain "data class" with a couple of methods that work on its own data.
/// </summary>
[System.Serializable]
public class StudentLook
{
    public GameObject model;
    public Color shirt = Color.white;
    public Color pants = Color.white;
    public Color hair = Color.white;
    public Color shoes = Color.white;
    public float skinShade = 1f;   // 1 = normal, lower = darker skin (on models where clothes share the skin texture, those get darker too)
    public float height = 1.75f;   // metres
    public float width = 1f;       // 1 = normal build, 1.06 = broader, 0.94 = thinner

    /// <summary>Creates this student's model under a parent and applies the look.</summary>
    public GameObject Spawn(Transform parent)
    {
        if (model == null) return null;
        GameObject go = Object.Instantiate(model, parent);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        Apply(go);
        return go;
    }

    /// <summary>Applies size and colours to an already-created model.</summary>
    public void Apply(GameObject go)
    {
        // Size: measure how tall the model is, then scale to the wanted height and build.
        float measured = MeasureHeight(go);
        if (measured > 0.01f) go.transform.localScale *= height / measured;
        Vector3 s = go.transform.localScale;
        go.transform.localScale = new Vector3(s.x * width, s.y, s.z * width);

        // Colours: a "MaterialPropertyBlock" tints ONE object without changing the shared material,
        // so two students using the same model can wear different colours.
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            // Students still CAST shadows (for the "no shadow" clue), but don't RECEIVE them:
            // otherwise the low flashlight makes blocky nose/eyebrow shadows - the "black cross" on faces.
            r.receiveShadows = false;
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                Color tint = TintFor(mats[i].name.ToLower());
                if (tint == Color.white) continue;
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block, i);
                block.SetColor("_BaseColor", tint);
                r.SetPropertyBlock(block, i);
            }
        }
    }

    /// <summary>Decides which colour a material gets, based on its name (Topmat, Hairmat, ...).</summary>
    private Color TintFor(string materialName)
    {
        if (materialName.Contains("lash")) return Color.white;
        if (materialName.Contains("top")) return shirt;
        if (materialName.Contains("bottom")) return pants;
        if (materialName.Contains("hair")) return hair;
        if (materialName.Contains("shoe") || materialName.Contains("body1")) return shoes;
        if (materialName.Contains("body")) return new Color(skinShade, skinShade * 0.97f, skinShade * 0.95f);
        return Color.white;
    }

    public static float MeasureHeight(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return 0f;
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b.size.y;
    }
}
