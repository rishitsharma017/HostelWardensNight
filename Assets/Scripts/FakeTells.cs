using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// "Tells" are the clues that give away a FAKE student.
///
/// OOP NOTE - this file is the best example of INHERITANCE and POLYMORPHISM in the project:
///  - FakeTell is an ABSTRACT base class (a template).
///  - WrongNameTell, RedEyesTell, HeadTiltTell... all INHERIT from it.
///  - Each one OVERRIDES only the methods it needs.
///  - Student just keeps a List of FakeTell and calls OnSetup / OnAppear / LateTick on each.
///    It never needs to know which kind of tell it is. That is POLYMORPHISM.
///
/// RANDOMNESS: every tell picks a random STYLE, STRENGTH and START DELAY when it is created,
/// so two fakes with the same clue still behave differently. Clues are clear once you see
/// them, but you have to actually watch to catch them.
///
/// These are plain C# classes (not MonoBehaviours), so they don't need their own files
/// or GameObjects - the Student owns them.
/// </summary>
public abstract class FakeTell
{
    /// <summary>A short human-readable name for the debug log.</summary>
    public abstract string Description { get; }

    /// <summary>What the player SHOULD have noticed (shown after you let this fake in).</summary>
    public abstract string Hint { get; }

    /// <summary>Called once when the student is created.</summary>
    public virtual void OnSetup(Student student) { }

    /// <summary>Called every time the door opens and the student appears.</summary>
    public virtual void OnAppear(Student student) { }

    /// <summary>Called every frame AFTER the animation, while the student is visible.</summary>
    public virtual void LateTick(Student student, float timeVisible) { }

    /// <summary>Helper for child classes: is the player's camera looking at this student right now?</summary>
    protected static bool PlayerIsLookingAt(Student student)
    {
        PlayerController player = PlayerController.Instance;
        if (player == null || player.PlayerCamera == null) return true;
        if (Register.Instance != null && Register.Instance.IsOpen) return false; // reading the register = not looking
        Transform cam = player.PlayerCamera.transform;
        Vector3 toStudent = (student.transform.position + Vector3.up * 1.4f - cam.position).normalized;
        return Vector3.Dot(cam.forward, toStudent) > 0.85f; // roughly within the middle of the screen
    }
}

// ---------------------------------------------------------------------------------------------

/// <summary>
/// Says a name that does NOT match the register for this room. Random style:
///  0 = a completely different first name
///  1 = another room's first name (harder!)
///  2 = the RIGHT first name but the WRONG surname (hardest - read the full name!)
/// </summary>
public class WrongNameTell : FakeTell
{
    public override string Hint => style == 2 ? "His surname didn't match the register." : "His name didn't match the register.";
    private int style;
    public override string Description => style == 2 ? "Wrong name (wrong SURNAME)" : style == 1 ? "Wrong name (another room's)" : "Wrong name";

    public override void OnSetup(Student student)
    {
        style = Random.Range(0, 3);
        string first = Student.FirstNameOf(student.RegisterName);
        switch (style)
        {
            case 2:
                student.SetSpokenName(first + " " + student.Manager.GetWrongSurnameFor(student.RegisterName));
                break;
            case 1:
                student.SetSpokenName(student.Manager.GetOtherRoomFirstName(student.RegisterName));
                break;
            default:
                student.SetSpokenName(student.Manager.GetWrongNameFor(student.RegisterName));
                break;
        }
    }
}

// ---------------------------------------------------------------------------------------------

/// <summary>
/// Two glowing red eyes. Random style:
///  0 = steady glow   1 = slow pulse   2 = flashes red for a moment, then looks normal
/// They may also take a moment to "switch on" after the door opens.
/// </summary>
public class RedEyesTell : FakeTell
{
    public override string Hint => "His eyes glowed red.";
    private int style;
    private float delay;
    private float size;
    private Renderer[] eyes = new Renderer[2];
    private Light glowLight;
    private float baseGlow;
    private float nextFlash;
    private float flashEnd;

    public override string Description => "Red eyes (" + (style == 0 ? "steady" : style == 1 ? "pulsing" : "flashing") + ")";

    public override void OnSetup(Student student)
    {
        style = Random.Range(0, 3);
        delay = Random.Range(0f, 0.4f);
        size = Random.Range(0.034f, 0.044f);
        baseGlow = Random.Range(2.5f, 3.5f);

        if (student.HeadBone == null || student.RedEyeMaterial == null) return;
        float scale = student.Height / 1.75f;   // works for short and tall models
        Transform root = student.transform;

        // If the model has real eye bones, use them. Otherwise guess from the head bone.
        Animator anim = student.Animator;
        Transform leftEyeBone = (anim != null && anim.isHuman) ? anim.GetBoneTransform(HumanBodyBones.LeftEye) : null;
        Transform rightEyeBone = (anim != null && anim.isHuman) ? anim.GetBoneTransform(HumanBodyBones.RightEye) : null;

        Vector3 leftPos, rightPos;
        if (leftEyeBone != null && rightEyeBone != null)
        {
            leftPos = leftEyeBone.position + root.forward * 0.018f * scale;
            rightPos = rightEyeBone.position + root.forward * 0.018f * scale;
        }
        else
        {
            Vector3 centre = student.HeadBone.position + root.up * 0.085f * scale + root.forward * 0.095f * scale;
            leftPos = centre - root.right * 0.032f * scale;
            rightPos = centre + root.right * 0.032f * scale;
        }

        eyes[0] = CreateEye(student, leftPos, size * scale);
        eyes[1] = CreateEye(student, rightPos, size * scale);

        // A red light makes the face glow around the eyes.
        GameObject glow = new GameObject("EyeGlow");
        glow.transform.SetParent(student.HeadBone, false);
        glow.transform.position = (leftPos + rightPos) * 0.5f + root.forward * 0.1f * scale;
        glowLight = glow.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = new Color(1f, 0.08f, 0.04f);
        glowLight.range = 1.4f * scale; // big enough to tint the whole face red
        glowLight.intensity = baseGlow;
        glowLight.shadows = LightShadows.None;
        SetVisible(false);
    }

    public override void OnAppear(Student student)
    {
        SetVisible(false);
        nextFlash = Time.time + delay + Random.Range(0.2f, 0.6f);
    }

    public override void LateTick(Student student, float timeVisible)
    {
        if (timeVisible < delay) { SetVisible(false); return; }

        switch (style)
        {
            case 0: // steady
                SetVisible(true);
                if (glowLight != null) glowLight.intensity = baseGlow;
                break;
            case 1: // slow pulse, dim -> bright
                SetVisible(true);
                if (glowLight != null) glowLight.intensity = baseGlow * (0.5f + 0.5f * (0.5f + 0.5f * Mathf.Sin(timeVisible * 3f)));
                break;
            default: // flashes on for a moment every few seconds
                if (Time.time > nextFlash)
                {
                    flashEnd = Time.time + Random.Range(0.8f, 1.3f);
                    nextFlash = Time.time + Random.Range(0.9f, 2f);
                }
                SetVisible(Time.time < flashEnd);
                break;
        }
    }

    private void SetVisible(bool on)
    {
        foreach (Renderer r in eyes) if (r != null) r.enabled = on;
        if (glowLight != null) glowLight.enabled = on;
    }

    private static Renderer CreateEye(Student student, Vector3 worldPos, float worldSize)
    {
        GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        eye.name = "RedEye";
        Object.Destroy(eye.GetComponent<Collider>()); // no physics needed
        eye.transform.SetParent(student.HeadBone, true);
        eye.transform.position = worldPos;
        eye.transform.localScale = Vector3.one;
        // Keep the world size the same no matter how the bones are scaled.
        Vector3 lossy = eye.transform.lossyScale;
        eye.transform.localScale = new Vector3(worldSize / lossy.x, worldSize / lossy.y, worldSize / lossy.z);

        Renderer r = eye.GetComponent<Renderer>();
        r.sharedMaterial = student.RedEyeMaterial;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return r;
    }
}

// ---------------------------------------------------------------------------------------------

/// <summary>
/// Head at an angle no human would hold. Random style:
///  0 = slowly creeps over   1 = SNAPS over suddenly after a pause   2 = rocks side to side
/// </summary>
public class HeadTiltTell : FakeTell
{
    public override string Hint => "His head bent at an impossible angle.";
    private int style;
    private float targetAngle;
    private float delay;
    private float speed;

    public override string Description => "Head tilt (" + (style == 0 ? "slow" : style == 1 ? "snap" : "rocking") + ")";

    public override void OnSetup(Student student)
    {
        style = Random.Range(0, 3);
        targetAngle = Random.Range(40f, 70f) * (Random.value < 0.5f ? -1f : 1f);
        delay = Random.Range(0.2f, 0.8f);
        speed = Random.Range(1f, 2f);
    }

    public override void LateTick(Student student, float timeVisible)
    {
        if (student.HeadBone == null) return;
        float t = Mathf.Max(0f, timeVisible - delay);
        float angle;
        switch (style)
        {
            case 0: // slow creep
                angle = Mathf.Lerp(0f, targetAngle, Mathf.SmoothStep(0f, 1f, t / speed));
                break;
            case 1: // snap: nothing... then it jerks over in a tenth of a second
                angle = Mathf.Lerp(0f, targetAngle, Mathf.Clamp01(t / 0.1f));
                break;
            default: // rocking from one side to the other
                angle = Mathf.Sin(t * speed) * Mathf.Abs(targetAngle) * Mathf.Clamp01(t);
                break;
        }
        angle += Mathf.Sin(timeVisible * 23f) * 1.2f; // tiny tremble
        student.HeadBone.rotation = Quaternion.AngleAxis(angle, student.transform.forward) * student.HeadBone.rotation;
    }
}

// ---------------------------------------------------------------------------------------------

/// <summary>
/// No shadow at all. The light above the doorway shines past every student into the room,
/// so a REAL student always throws a big shadow on the floor and back wall behind him.
/// A fake with this clue doesn't - the wall behind him is evenly lit.
/// </summary>
public class NoShadowTell : FakeTell
{
    public override string Hint => "He had no shadow.";
    public override string Description => "No shadow";

    public override void OnSetup(Student student)
    {
        foreach (Renderer r in student.Renderers)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}

// ---------------------------------------------------------------------------------------------

/// <summary>
/// Says something no real student would say. Random style:
///  0 = an obviously creepy line
///  1 = a NORMAL line that goes wrong (repeats, or trails off strangely) - subtler!
/// </summary>
public class CreepyLineTell : FakeTell
{
    public override string Hint => "What he said wasn't right.";
    private int style;
    public override string Description => style == 0 ? "Creepy line" : "Normal line that goes wrong";

    private static readonly string[] creepyLines =
    {
        "Is it morning yet?",
        "You knocked twice...",
        "Let me in, warden.",
        "I've been here a long time, sir.",
        "Why is the corridor so quiet?",
        "Don't look behind you, sir.",
        "The other warden knocked too.",
        "I can hear you breathing, sir.",
        "Who is standing behind you?",
        "My roommate isn't sleeping. He's waiting.",
        "Come closer, sir. I can't see you.",
        "What year is it, sir?",
        "I don't remember my room.",
        "We're all present, sir. All of us.",
    };

    private static readonly string[] brokenNormalLines =
    {
        "Yes sir, I'm here. I'm here. I'm here.",
        "Present, sir. Present. Present, sir.",
        "Sorry sir, I was sleeping. I was sleeping for so long.",
        "Goodnight, sir. Goodnight. Goodbye.",
        "Here, sir. Just studying. Studying you.",
        "I'm fine, sir. We're fine.",
    };

    public override void OnSetup(Student student)
    {
        style = Random.Range(0, 2);
        string[] pool = style == 0 ? creepyLines : brokenNormalLines;
        student.SetSpokenLine(pool[Random.Range(0, pool.Length)]);
    }
}

// ---------------------------------------------------------------------------------------------

/// <summary>
/// Leans and creeps toward you. Random style:
///  0 = slowly leans forward the longer you stand there
///  1 = only moves when you're NOT looking at him (look at the register, look back... he's closer)
/// </summary>
public class LeanTowardTell : FakeTell
{
    public override string Hint => "He was creeping closer to you.";
    private int style;
    private float maxLean;
    private float maxCreep;
    private float duration;
    private float delay;
    private float progress;            // 0..1 how far he has leaned so far
    private Vector3 startLocalPosition;
    private bool started;

    public override string Description => style == 0 ? "Leans toward you" : "Moves closer when you look away";

    public override void OnSetup(Student student)
    {
        style = Random.Range(0, 2);
        maxLean = Random.Range(25f, 42f);
        maxCreep = Random.Range(0.25f, 0.5f);
        duration = Random.Range(3f, 5f);
        delay = Random.Range(0f, 0.5f);
    }

    public override void OnAppear(Student student)
    {
        if (!started)
        {
            startLocalPosition = student.transform.localPosition;
            started = true;
        }
        student.transform.localPosition = startLocalPosition;
        progress = 0f;
    }

    public override void LateTick(Student student, float timeVisible)
    {
        if (timeVisible > delay)
        {
            bool canMove = style == 0 || !PlayerIsLookingAt(student);
            // The "look away" style moves fast, so you clearly notice the change when you look back.
            float rate = style == 0 ? 1f / duration : 1f / 1.5f;
            if (canMove) progress = Mathf.Min(1f, progress + rate * Time.deltaTime);
        }

        // Bend the spine forward (around the body's right-hand axis)...
        if (student.SpineBone != null)
        {
            student.SpineBone.rotation = Quaternion.AngleAxis(maxLean * progress, student.transform.right) * student.SpineBone.rotation;
        }
        // ...and creep closer.
        student.transform.localPosition = startLocalPosition + Vector3.forward * maxCreep * progress;
    }
}

// ---------------------------------------------------------------------------------------------

/// <summary>
/// Moves wrong. Random style:
///  0 = zombie sway   1 = slow motion with sudden twitches   2 = frozen like a statue, then one jerk
/// </summary>
public class TwitchyAnimationTell : FakeTell
{
    public override string Hint => "He didn't move like a person.";
    private int style;
    private float nextTwitch;
    private float twitchEnd;
    private float slowSpeed;

    public override string Description => "Wrong movement (" + (style == 0 ? "zombie" : style == 1 ? "twitchy" : "frozen") + ")";

    public override void OnSetup(Student student)
    {
        style = Random.Range(0, 3);
        slowSpeed = Random.Range(0.25f, 0.45f);
        string state = style == 0 ? Student.StateZombieIdle : Student.StateBreathingIdle;
        float speed = style == 0 ? Random.Range(0.8f, 1.1f) : (style == 1 ? slowSpeed : 0f);
        student.SetIdle(state, speed);
        // If he's already standing in the doorway (a phone-rule fallback), start the odd movement now.
        if (student.gameObject.activeInHierarchy) student.PlayIdle(state, speed);
    }

    public override void OnAppear(Student student)
    {
        nextTwitch = Time.time + Random.Range(0.4f, 1.2f);
    }

    public override void LateTick(Student student, float timeVisible)
    {
        if (style == 0 || student.Animator == null) return;

        // Every so often, play the animation super fast for a split second = a "twitch".
        if (Time.time > nextTwitch)
        {
            twitchEnd = Time.time + Random.Range(0.07f, 0.16f);
            nextTwitch = Time.time + (style == 1 ? Random.Range(0.5f, 1.6f) : Random.Range(1f, 2.5f));
        }
        float still = style == 1 ? slowSpeed : 0f; // style 2 is completely frozen between jerks
        student.Animator.speed = Time.time < twitchEnd ? 4f : still;
    }
}

// ---------------------------------------------------------------------------------------------

/// <summary>
/// He says the right name... but he has SOMEONE ELSE'S FACE. Compare him with the photo
/// in the register (TAB). StudentManager gives him another room's look when he's created.
/// </summary>
public class WrongFaceTell : FakeTell
{
    public override string Hint => "His face didn't match the register photo.";
    public override string Description => "Wrong face (doesn't match the register photo)";
}

// ---------------------------------------------------------------------------------------------

/// <summary>
/// He BREAKS ONE OF TONIGHT'S PHONE RULES. Otherwise he looks and sounds completely normal.
///
/// FAIRNESS: if you open his door BEFORE the phone has rung with that rule, he shows a normal
/// random clue instead (a "fallback"), so you can always catch him.
/// </summary>
public class RuleTell : FakeTell
{
    private NightRule rule;        // null until the phone picks this student as tonight's rule-breaker
    private float lookAwayAngle;
    private FakeTell fallback;     // used if his door was opened before the rule was announced
    private bool usingRule;

    public RuleTell(NightRule rule) { this.rule = rule; }

    public NightRule Rule => rule;
    public bool HasRule => rule != null;

    /// <summary>The phone chose this student as the rule-breaker.</summary>
    public void AssignRule(NightRule newRule) { rule = newRule; }

    public override string Description
    {
        get
        {
            if (fallback != null) return fallback.Description;
            return rule != null ? "Breaks phone rule: " + rule.RegisterNote : "Phone-rule fake (no rule given yet)";
        }
    }
    public override string Hint => fallback != null ? fallback.Hint : (rule != null ? rule.Hint : "");

    /// <summary>True if his door should open instantly (only once the rule has been announced).</summary>
    public bool OpensInstantly => rule != null && rule.Type == RuleType.NeverInstant && rule.Announced && fallback == null;

    private static readonly string[] linesWithoutSir =
    {
        "Yes, I'm here.",
        "Present.",
        "I'm here, warden.",
        "All fine in here.",
        "Yeah. I'm in my room.",
    };

    public override void OnAppear(Student student)
    {
        if (fallback == null && !usingRule)
        {
            if (rule != null && rule.Announced)
            {
                // The rule is known: break it.
                usingRule = true;
                if (rule.Type == RuleType.AlwaysSaysSir)
                    student.SetSpokenLine(linesWithoutSir[Random.Range(0, linesWithoutSir.Length)]);
                if (rule.Type == RuleType.LooksAtYou)
                    lookAwayAngle = Random.Range(55f, 75f) * (Random.value < 0.5f ? -1f : 1f);
                // MovedOut / NeverInstant: nothing to change on him - the room number / instant door gives him away.
            }
            else
            {
                // Too early - nobody told you the rule yet. Give him a normal clue instead.
                fallback = student.Manager.CreateFallbackTell();
                fallback.OnSetup(student);
            }
        }
        if (fallback != null) fallback.OnAppear(student);
    }

    public override void LateTick(Student student, float timeVisible)
    {
        if (fallback != null) { fallback.LateTick(student, timeVisible); return; }
        if (!usingRule || rule.Type != RuleType.LooksAtYou || student.HeadBone == null) return;
        // Keep his face turned away from you (around the "up" axis), with a tiny restless drift.
        float angle = lookAwayAngle + Mathf.Sin(timeVisible * 0.8f) * 6f;
        student.HeadBone.rotation = Quaternion.AngleAxis(angle, student.transform.up) * student.HeadBone.rotation;
    }
}
