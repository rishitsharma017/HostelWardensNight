using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Sets up tonight's students:
///  1. Gives every room a random Indian boy's name (this becomes the register).
///  2. Gives every room a UNIQUE LOOK (model + clothes + hair + skin + height), no repeats.
///  3. Takes an ID PHOTO of every real student for the register.
///  4. Randomly picks 3-5 rooms (of the 10) to be FAKES and gives each ONE random "tell" (clue).
///     Tonight's 2 PHONE RULES: for each rule, one fake's clue is "breaks this rule".
///     (A "wrong face" fake wears ANOTHER room's look - compare him with the photo!)
///  5. Creates the student in every doorway (hidden until you knock).
/// Every night (every restart) is different.
/// </summary>
public class StudentManager : MonoBehaviour
{
    public static StudentManager Instance { get; private set; }

    /// <summary>One line of the register: room number + correct name + his look.</summary>
    [System.Serializable]
    public class RegisterEntry
    {
        public int roomNumber;
        public string fullName;
        public StudentLook look;
        public Texture photo;   // filled in a moment after the night starts
    }

    [Header("Students (set by the builder)")]
    [SerializeField] private GameObject[] studentModels;            // Student_Remy, Student_B, Student_C
    [SerializeField] private RuntimeAnimatorController studentController;
    [SerializeField] private Material redEyeMaterial;
    [SerializeField] private DoorInteraction[] doors;

    [Header("Looks")]
    [SerializeField] private float minStudentHeight = 1.66f;  // metres
    [SerializeField] private float maxStudentHeight = 1.84f;

    [Header("Difficulty")]
    [SerializeField] private int minFakes = 3;
    [SerializeField] private int maxFakes = 5;
    [SerializeField] private int minTellsPerFake = 1;
    [SerializeField] private int maxTellsPerFake = 1;   // each fake has exactly ONE random clue (raise to 2 for an easier game)

    [Header("Testing")]
    [Tooltip("Prints which rooms are fake in the Console. Turn off for the real presentation!")]
    [SerializeField] private bool logFakesToConsole = true;

    private static readonly string[] firstNames =
    {
        "Rahul", "Arjun", "Karthik", "Vikram", "Rohan", "Aditya", "Siddharth", "Nikhil",
        "Aman", "Varun", "Pranav", "Harsh", "Kunal", "Manish", "Abhishek", "Rajat", "Yash", "Tushar"
    };

    private static readonly string[] surnames =
    {
        "Sharma", "Verma", "Iyer", "Reddy", "Nair", "Gupta", "Mehta", "Singh",
        "Rao", "Joshi", "Kulkarni", "Menon", "Patel", "Das", "Chauhan", "Pillai"
    };

    // Muted colour palettes (multiplied onto the textures). Values above 1 brighten grey cloth.
    private static readonly Color[] shirtColours =
    {
        new Color(1.5f, 0.45f, 0.4f),   // maroon
        new Color(0.45f, 0.65f, 1.4f),  // denim blue
        new Color(1.5f, 1.2f, 0.45f),   // mustard
        new Color(0.6f, 1.15f, 0.55f),  // olive green
        new Color(1.6f, 1.6f, 1.55f),   // off-white
        new Color(0.35f, 0.35f, 0.38f), // charcoal
    };
    private static readonly Color[] pantsColours =
    {
        new Color(0.45f, 0.55f, 0.9f), new Color(1.1f, 0.95f, 0.7f), new Color(0.35f, 0.35f, 0.35f), new Color(0.8f, 0.7f, 0.55f)
    };
    private static readonly Color[] hairColours =
    {
        new Color(0.3f, 0.25f, 0.22f), new Color(1.3f, 1.1f, 0.9f), new Color(1.2f, 0.6f, 0.35f), new Color(0.12f, 0.12f, 0.12f)
    };
    private static readonly Color[] shoeColours =
    {
        Color.white, new Color(0.4f, 0.4f, 0.45f), new Color(0.9f, 0.6f, 0.4f), new Color(0.5f, 0.7f, 1f)
    };
    private static readonly float[] skinShades = { 1f, 0.74f, 0.87f }; // far apart, so two copies of one model never look alike

    private readonly List<RegisterEntry> register = new List<RegisterEntry>();
    private readonly List<NightRule> activeRules = new List<NightRule>();

    /// <summary>Tonight's 2 phone rules (the phone reads them out in this order).</summary>
    public IReadOnlyList<NightRule> ActiveRules => activeRules;

    public bool HasRule(RuleType type)
    {
        foreach (NightRule r in activeRules) if (r.Type == type) return true;
        return false;
    }
    private readonly Dictionary<int, Student> studentsByRoom = new Dictionary<int, Student>();

    /// <summary>The student behind a room's door (used for the end-of-night report).</summary>
    public Student GetStudent(int roomNumber)
    {
        return studentsByRoom.TryGetValue(roomNumber, out Student s) ? s : null;
    }

    /// <summary>The register, read-only for other scripts.</summary>
    public IReadOnlyList<RegisterEntry> RegisterEntries => register;

    /// <summary>True once every register photo has been taken.</summary>
    public bool PhotosReady { get; private set; }

    public int DoorCount => doors == null ? 0 : doors.Length;

    private void Awake()
    {
        Instance = this;
        GenerateNight();
    }

    private void Start()
    {
        StartCoroutine(TakeRegisterPhotos());
    }

    // =====================================================================================
    // THE NIGHT
    // =====================================================================================

    private void GenerateNight()
    {
        register.Clear();
        if (doors == null || doors.Length == 0)
        {
            Debug.LogWarning("StudentManager: no doors assigned.");
            return;
        }

        // Sort doors by room number so the register reads 101, 102, 103...
        System.Array.Sort(doors, (a, b) => a.RoomNumber.CompareTo(b.RoomNumber));

        // 1) Names: shuffle and give one to each room (no repeats).
        List<string> names = new List<string>(firstNames);
        Shuffle(names);
        List<string> lastNames = new List<string>(surnames);
        Shuffle(lastNames);

        // 2) Unique looks, also shuffled so the same room isn't always the same guy.
        List<StudentLook> looks = GenerateUniqueLooks(doors.Length);
        Shuffle(looks);

        for (int i = 0; i < doors.Length; i++)
        {
            register.Add(new RegisterEntry
            {
                roomNumber = doors[i].RoomNumber,
                fullName = names[i % names.Count] + " " + lastNames[i % lastNames.Count],
                look = looks[i]
            });
        }

        // 3) Pick which rooms are fake.
        int fakeCount = Mathf.Clamp(Random.Range(minFakes, maxFakes + 1), 0, doors.Length);
        List<int> indices = new List<int>();
        for (int i = 0; i < doors.Length; i++) indices.Add(i);
        Shuffle(indices);
        HashSet<int> fakeIndices = new HashSet<int>(indices.GetRange(0, fakeCount));

        // 3b) Tonight's 2 phone rules. Two fakes are RESERVED as rule-breakers; which one actually
        //     gets each rule is decided when the phone rings (only from rooms you haven't checked).
        activeRules.Clear();
        HashSet<int> ruleSlots = new HashSet<int>();
        List<RuleType> ruleTypes = new List<RuleType> { RuleType.MovedOut, RuleType.AlwaysSaysSir, RuleType.NeverInstant, RuleType.LooksAtYou };
        Shuffle(ruleTypes);
        List<int> fakeOrder = new List<int>(fakeIndices);
        Shuffle(fakeOrder);
        for (int r = 0; r < 2 && r < fakeOrder.Count; r++)
        {
            activeRules.Add(new NightRule(ruleTypes[r], 0));
            ruleSlots.Add(fakeOrder[r]);
        }

        // 4) Create every student.
        for (int i = 0; i < doors.Length; i++)
        {
            bool isFake = fakeIndices.Contains(i);
            List<FakeTell> tells;
            if (!isFake) tells = new List<FakeTell>();
            else if (ruleSlots.Contains(i)) tells = new List<FakeTell> { new RuleTell(null) }; // rule given later by the phone
            else tells = PickRandomTells();

            // A "wrong face" fake borrows ANOTHER room's look.
            StudentLook look = register[i].look;
            if (tells.Exists(t => t is WrongFaceTell))
            {
                int other = (i + Random.Range(1, doors.Length)) % doors.Length;
                look = register[other].look;
            }

            Student student = CreateStudent(doors[i], register[i].fullName, look, isFake, tells);
            doors[i].AssignStudent(student);
            studentsByRoom[doors[i].RoomNumber] = student;

            if (logFakesToConsole)
            {
                Debug.Log("[Hostel Debug] Room " + doors[i].RoomNumber + " (" + register[i].fullName + "): " +
                          (isFake ? "FAKE - " + (student != null ? student.DescribeTells() : "?") : "real"));
            }
        }
    }

    /// <summary>
    /// Makes "count" different looks. Models are shared out as evenly as possible, and every
    /// copy of the same model gets different colours, skin tone, height and build.
    /// </summary>
    private List<StudentLook> GenerateUniqueLooks(int count)
    {
        List<GameObject> models = new List<GameObject>();
        if (studentModels != null) foreach (GameObject m in studentModels) if (m != null) models.Add(m);

        if (models.Count >= count)
        {
            // More models than rooms: tonight uses a random selection, so every model shows up on some nights.
            Shuffle(models);
        }
        else
        {
            // Fewer models than rooms: models with a separate shirt material can be varied the most - give them the extra copies.
            models.Sort((a, b) => HasShirtSlot(b).CompareTo(HasShirtSlot(a)));
        }

        // Shuffled colour orders so each night's outfits are different.
        int[] shirtOrder = ShuffledIndices(shirtColours.Length);
        int[] pantsOrder = ShuffledIndices(pantsColours.Length);
        int[] hairOrder = ShuffledIndices(hairColours.Length);
        int[] skinOrder = ShuffledIndices(skinShades.Length);
        int[] shoeOrder = ShuffledIndices(shoeColours.Length);

        List<StudentLook> looks = new List<StudentLook>();
        for (int i = 0; i < count; i++)
        {
            StudentLook look = new StudentLook();
            if (models.Count > 0)
            {
                int m = i % models.Count;   // which model
                int copy = i / models.Count; // which copy of that model (0, 1, 2...)
                look.model = models[m];
                look.shirt = shirtColours[shirtOrder[(copy * 2 + m) % shirtColours.Length]];
                look.pants = pantsColours[pantsOrder[(copy + m) % pantsColours.Length]];
                look.hair = hairColours[hairOrder[(copy + m) % hairColours.Length]];
                look.skinShade = skinShades[skinOrder[(copy + m * 2) % skinShades.Length]];
                look.shoes = shoeColours[shoeOrder[(copy + m) % shoeColours.Length]];
            }
            // Spread the heights out so copies of the same model are clearly different sizes.
            float t = (i + Random.value * 0.5f) / Mathf.Max(1, count);
            look.height = Mathf.Lerp(minStudentHeight, maxStudentHeight, (t * 3.7f) % 1f);
            look.width = Random.Range(0.93f, 1.08f);
            looks.Add(look);
        }
        return looks;
    }

    private static bool HasShirtSlot(GameObject model)
    {
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            foreach (Material m in r.sharedMaterials)
                if (m != null && m.name.ToLower().Contains("top")) return true;
        return false;
    }

    private Student CreateStudent(DoorInteraction door, string fullName, StudentLook look, bool isFake, List<FakeTell> tells)
    {
        GameObject model = look != null ? look.Spawn(door.StudentSpawnPoint) : null;
        if (model == null)
        {
            // Fallback so the game still works if the models are missing.
            model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            model.transform.SetParent(door.StudentSpawnPoint, false);
            Destroy(model.GetComponent<Collider>());
        }
        model.name = "Student_" + door.RoomNumber;

        Student student = model.AddComponent<Student>();
        student.Setup(this, door.RoomNumber, fullName, isFake, tells, studentController, redEyeMaterial);
        return student;
    }

    // =====================================================================================
    // REGISTER PHOTOS
    // =====================================================================================

    /// <summary>
    /// Takes an ID photo of every room's REAL student: puts a copy of him in a tiny "photo studio"
    /// far below the level, points a camera at his face, and saves what it sees into a texture.
    /// </summary>
    private IEnumerator TakeRegisterPhotos()
    {
        Vector3 studio = new Vector3(0f, -200f, 0f);

        GameObject camGO = new GameObject("PhotoCamera");
        Camera cam = camGO.AddComponent<Camera>();
        cam.enabled = false;
        cam.fieldOfView = 22f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.6f, 0.55f);   // plain ID-photo wall
        UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
        camData.renderPostProcessing = false;

        Light key = CreateStudioLight(studio + new Vector3(0.5f, 2.1f, 1.3f), 3.5f);
        // Shadows on, like the room lights - this "warms up" the same shaders the doorway uses,
        // so students don't flash blue / stutter the first time a door opens.
        key.shadows = LightShadows.Soft;
        Light fill = CreateStudioLight(studio + new Vector3(-0.8f, 1.6f, 1.0f), 1.5f);

        for (int i = 0; i < register.Count; i++)
        {
            RegisterEntry entry = register[i];
            if (entry.look == null || entry.look.model == null) continue;

            GameObject clone = entry.look.Spawn(null);
            clone.transform.position = studio;
            clone.transform.rotation = Quaternion.identity; // facing +Z, towards the camera
            Animator anim = clone.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.runtimeAnimatorController = studentController;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            yield return null; // let the animation pose him for one frame

            Transform head = (anim != null && anim.isHuman) ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            Vector3 face = head != null ? head.position + Vector3.up * 0.06f : studio + Vector3.up * (entry.look.height - 0.15f);
            cam.transform.position = face + new Vector3(0f, 0.02f, 1.15f);
            cam.transform.LookAt(face);

            RenderTexture rt = new RenderTexture(384, 384, 16);
            rt.name = "Photo_" + entry.roomNumber;
            cam.targetTexture = rt;
            cam.enabled = true;
            yield return new WaitForEndOfFrame(); // the camera draws during this frame
            cam.enabled = false;
            cam.targetTexture = null;

            entry.photo = rt;
            Destroy(clone);
        }

        Destroy(camGO);
        Destroy(key.gameObject);
        Destroy(fill.gameObject);
        PhotosReady = true;
        if (Register.Instance != null) Register.Instance.RefreshPhotos();
    }

    private static Light CreateStudioLight(Vector3 position, float intensity)
    {
        GameObject go = new GameObject("PhotoLight");
        go.transform.position = position;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 5f;
        l.intensity = intensity;
        l.color = new Color(1f, 0.95f, 0.88f);
        return l;
    }

    // =====================================================================================
    // TELLS + NAMES
    // =====================================================================================

    /// <summary>
    /// Called when the phone starts ringing: picks WHICH unchecked student breaks this rule.
    ///  1st choice: a reserved rule-fake whose door you haven't opened yet.
    ///  2nd choice: any student whose door you haven't opened yet (he becomes the rule-breaker).
    /// So a rule never points at a room you've already checked.
    /// </summary>
    public void AssignRuleTarget(NightRule rule)
    {
        List<Student> reserved = new List<Student>();
        List<Student> notChecked = new List<Student>();
        foreach (DoorInteraction door in doors)
        {
            if (door.State != DoorInteraction.DoorState.Closed) continue; // already checked / being checked
            Student s = GetStudent(door.RoomNumber);
            if (s == null) continue;
            RuleTell pending = s.PendingRuleTell;
            if (pending != null && !pending.HasRule) reserved.Add(s);
            else if (pending == null) notChecked.Add(s);
        }

        Student target = null;
        if (reserved.Count > 0)
        {
            target = reserved[Random.Range(0, reserved.Count)];
            target.PendingRuleTell.AssignRule(rule);
        }
        else if (notChecked.Count > 0)
        {
            target = notChecked[Random.Range(0, notChecked.Count)];
            target.BecomeRuleBreaker(rule);
        }

        if (target != null)
        {
            rule.Room = target.RoomNumber;
            if (logFakesToConsole) Debug.Log("[Hostel Debug] Phone rule '" + rule.RegisterNote + "' -> room " + target.RoomNumber + " is the rule-breaker");
        }
    }

    /// <summary>A normal clue for a rule-fake whose door was opened before the phone rang.
    /// (Not "wrong face" - his look was already decided when the night started.)</summary>
    public FakeTell CreateFallbackTell()
    {
        int type;
        do { type = Random.Range(0, 8); } while (type == 6); // 6 = WrongFace
        return CreateTell(type);
    }

    /// <summary>Picks 1-2 DIFFERENT tells for a fake student.</summary>
    private List<FakeTell> PickRandomTells()
    {
        const int tellTypeCount = 8;
        List<int> types = new List<int>();
        for (int i = 0; i < tellTypeCount; i++) types.Add(i);
        Shuffle(types);

        int count = Mathf.Clamp(Random.Range(minTellsPerFake, maxTellsPerFake + 1), 1, tellTypeCount);
        List<FakeTell> result = new List<FakeTell>();
        for (int i = 0; i < count; i++)
        {
            result.Add(CreateTell(types[i]));
        }
        return result;
    }

    /// <summary>
    /// Turns a number into a tell object. Every case returns a DIFFERENT class,
    /// but they are all stored as the same base type "FakeTell" (polymorphism).
    /// </summary>
    private static FakeTell CreateTell(int type)
    {
        switch (type)
        {
            case 0: return new WrongNameTell();
            case 1: return new RedEyesTell();
            case 2: return new HeadTiltTell();
            case 3: return new NoShadowTell();
            case 4: return new CreepyLineTell();
            case 5: return new LeanTowardTell();
            case 6: return new WrongFaceTell();
            default: return new TwitchyAnimationTell();
        }
    }

    /// <summary>Gives a first name that is NOT the right one for this room.</summary>
    public string GetWrongNameFor(string correctFullName)
    {
        string correctFirst = Student.FirstNameOf(correctFullName);
        string wrong = correctFirst;
        int safety = 0;
        while (wrong == correctFirst && safety < 50)
        {
            // Half the time use another room's name (harder!), otherwise any name from the list.
            if (Random.value < 0.5f && register.Count > 1)
                wrong = Student.FirstNameOf(register[Random.Range(0, register.Count)].fullName);
            else
                wrong = firstNames[Random.Range(0, firstNames.Length)];
            safety++;
        }
        return wrong;
    }

    /// <summary>A surname that is NOT this student's (for the "right first name, wrong surname" trick).</summary>
    public string GetWrongSurnameFor(string correctFullName)
    {
        int space = correctFullName.IndexOf(' ');
        string correctSurname = space > 0 ? correctFullName.Substring(space + 1) : "";
        string wrong = correctSurname;
        int safety = 0;
        while (wrong == correctSurname && safety < 50)
        {
            wrong = surnames[Random.Range(0, surnames.Length)];
            safety++;
        }
        return wrong;
    }

    /// <summary>The first name of a DIFFERENT room's student (a nasty trick - it IS in the register, just not for this room).</summary>
    public string GetOtherRoomFirstName(string correctFullName)
    {
        List<string> others = new List<string>();
        foreach (RegisterEntry e in register)
            if (e.fullName != correctFullName) others.Add(Student.FirstNameOf(e.fullName));
        return others.Count > 0 ? others[Random.Range(0, others.Count)] : GetWrongNameFor(correctFullName);
    }

    // =====================================================================================
    // SHUFFLE HELPERS
    // =====================================================================================

    /// <summary>Fisher-Yates shuffle: mixes a list into a random order.</summary>
    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            T temp = list[i];
            list[i] = list[j];
            list[j] = temp;
        }
    }

    private static int[] ShuffledIndices(int length)
    {
        List<int> list = new List<int>();
        for (int i = 0; i < length; i++) list.Add(i);
        Shuffle(list);
        return list.ToArray();
    }
}
