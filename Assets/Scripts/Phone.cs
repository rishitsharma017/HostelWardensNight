using System.Collections;
using UnityEngine;

/// <summary>
/// The old rotary phone on the warden's desk. It rings TWICE a night.
/// Answer it (E) to hear tonight's rules from the old warden - each rule is written into
/// the register (TAB) in red pen. Ignore it and the rule still counts... you just don't know it.
///
/// OOP NOTE: another child of Interactable (like DoorInteraction and BatteryPickup) -
/// PlayerController doesn't care what it is, it just calls Interact(). That's polymorphism.
/// </summary>
public class Phone : Interactable
{
    [Header("Parts (set by the builder)")]
    [SerializeField] private Transform handset;       // lifts when you answer
    [SerializeField] private AudioSource ringSource;  // the ringing comes from the phone itself

    [Header("When it rings (seconds after the night starts)")]
    [SerializeField] private Vector2 firstCallTime = new Vector2(20f, 35f);
    [SerializeField] private Vector2 secondCallTime = new Vector2(140f, 190f);
    [SerializeField] private float ringFor = 22f;     // stops ringing if nobody answers

    private float nightTimer;
    private float[] callTimes;
    private int nextCall;           // which rule the next call is about (0 or 1)
    private bool ringing;
    private bool talking;
    private float ringTimeLeft;
    private readonly System.Collections.Generic.List<NightRule> missed = new System.Collections.Generic.List<NightRule>();
    private Vector3 handsetRestPos;
    private Quaternion handsetRestRot;

    private void Start()
    {
        callTimes = new[] { Random.Range(firstCallTime.x, firstCallTime.y), Random.Range(secondCallTime.x, secondCallTime.y) };
        if (handset != null) { handsetRestPos = handset.localPosition; handsetRestRot = handset.localRotation; }
        if (ringSource != null && AudioManager.Instance != null)
        {
            ringSource.clip = AudioManager.Instance.PhoneRing;
            ringSource.loop = true;
        }
    }

    private void Update()
    {
        GameManager game = GameManager.Instance;
        bool playing = game != null && game.State == GameManager.GameState.Playing;
        if (!playing)
        {
            if (ringing && game != null && game.State != GameManager.GameState.Paused) StopRinging();
            return;
        }

        nightTimer += Time.deltaTime;

        // Time for the next call?
        StudentManager sm = StudentManager.Instance;
        if (!ringing && !talking && sm != null && nextCall < sm.ActiveRules.Count && nightTimer >= callTimes[Mathf.Min(nextCall, 1)])
        {
            StartRinging(sm.ActiveRules[nextCall]);
        }

        if (ringing)
        {
            ringTimeLeft -= Time.deltaTime;
            if (handset != null) handset.localPosition = handsetRestPos + Random.insideUnitSphere * 0.002f; // rattles while ringing
            if (ringTimeLeft <= 0f)
            {
                // Missed it. The rule still applies - but the old warden leaves a message you can play later.
                StopRinging();
                StudentManager missedSm = StudentManager.Instance;
                if (missedSm != null && nextCall < missedSm.ActiveRules.Count) missed.Add(missedSm.ActiveRules[nextCall]);
                nextCall++;
            }
        }
    }

    private void StartRinging(NightRule rule)
    {
        ringing = true;
        ringTimeLeft = ringFor;
        // Pick the rule-breaker NOW, only from rooms you haven't checked yet.
        if (StudentManager.Instance != null) StudentManager.Instance.AssignRuleTarget(rule);
        rule.Announced = true; // from now on, the rule-breaking fake really breaks the rule
        if (ringSource != null && ringSource.clip != null) ringSource.Play();
        if (UIManager.Instance != null) UIManager.Instance.ShowSubtitle("(The phone on the warden's desk is ringing.)", 3f);
    }

    private void StopRinging()
    {
        ringing = false;
        if (ringSource != null) ringSource.Stop();
        if (handset != null) handset.localPosition = handsetRestPos;
    }

    // ------------------------------------------------------------------ Interactable

    public override string GetPrompt()
    {
        if (talking) return "";
        if (ringing) return "[E] Answer the phone";
        if (missed.Count > 0) return "[E] Pick up the phone  (missed call)";
        return "[E] Pick up the phone";
    }

    // You can pick it up any time (not just while it rings).
    public override bool CanInteract() => !talking;

    public override void Interact(PlayerController player)
    {
        if (!CanInteract()) return;
        StudentManager sm = StudentManager.Instance;

        if (ringing && sm != null && nextCall < sm.ActiveRules.Count)
        {
            NightRule rule = sm.ActiveRules[nextCall];
            nextCall++;
            StopRinging();
            StartCoroutine(Conversation(rule, false));
        }
        else if (missed.Count > 0)
        {
            NightRule rule = missed[0];
            missed.RemoveAt(0);
            StartCoroutine(Conversation(rule, true));
        }
        else
        {
            StartCoroutine(Conversation(null, false)); // nobody there... just breathing
        }
    }

    /// <summary>Lift the handset, crackle, the old warden speaks (subtitles), hang up, write it down.</summary>
    private IEnumerator Conversation(NightRule rule, bool isMessage)
    {
        talking = true;
        if (AudioManager.Instance != null) AudioManager.Instance.PlayPhonePickup(transform.position);
        if (handset != null)
        {
            handset.localPosition = handsetRestPos + new Vector3(0f, 0.12f, -0.05f);
            handset.localRotation = handsetRestRot * Quaternion.Euler(-25f, 0f, 0f);
        }
        if (AudioManager.Instance != null) AudioManager.Instance.SetPhoneStatic(true);
        yield return new WaitForSeconds(0.8f);

        if (rule == null)
        {
            // Picked up with no call: an empty, creepy line.
            if (UIManager.Instance != null) UIManager.Instance.ShowSubtitle("(Only breathing on the line...)", 2.5f);
            yield return new WaitForSeconds(2.8f);
            if (AudioManager.Instance != null) { AudioManager.Instance.SetPhoneStatic(false); AudioManager.Instance.PlayPhonePickup(transform.position); }
            if (handset != null) { handset.localPosition = handsetRestPos; handset.localRotation = handsetRestRot; }
            talking = false;
            yield break;
        }

        if (isMessage && UIManager.Instance != null)
        {
            UIManager.Instance.ShowSubtitle("(Click.)  \"You have... one missed message.\"", 2.2f);
            yield return new WaitForSeconds(2.6f);
        }

        foreach (string line in rule.PhoneMessage)
        {
            if (UIManager.Instance != null) UIManager.Instance.ShowSubtitle("Old warden:  \"" + line + "\"", 2.6f);
            yield return new WaitForSeconds(3.2f);
        }

        // Sometimes he says one more thing...
        if (Random.value < 0.3f && UIManager.Instance != null)
        {
            UIManager.Instance.ShowSubtitle("Old warden:  \"...and warden? I can see you.\"", 2.5f);
            yield return new WaitForSeconds(3f);
        }

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetPhoneStatic(false);
            AudioManager.Instance.PlayPhonePickup(transform.position); // click - he hung up
        }
        if (handset != null) { handset.localPosition = handsetRestPos; handset.localRotation = handsetRestRot; }

        if (Register.Instance != null) Register.Instance.AddRuleNote(rule.RegisterNote);
        if (UIManager.Instance != null) UIManager.Instance.ShowAlert("New rule written in the register  [TAB]", 3f);
        talking = false;
    }
}
