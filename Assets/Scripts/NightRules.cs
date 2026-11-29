/// <summary>
/// The 4 kinds of rule the old warden can give you on the phone.
/// </summary>
public enum RuleType
{
    MovedOut,       // "Room 10X moved out" - that room's student is always fake
    AlwaysSaysSir,  // real boys always call you "sir"
    NeverInstant,   // real boys never open the door the moment you knock
    LooksAtYou      // real boys look you in the eye
}

/// <summary>
/// One rule for tonight. Each night StudentManager picks 2 at random, and ONE fake's clue is
/// "breaks this rule". Real students always follow every rule.
///
/// OOP NOTE: a small data class - it only holds information and builds its own text.
/// </summary>
public class NightRule
{
    public RuleType Type { get; private set; }
    public int Room { get; set; }            // the target room - chosen when the phone rings (only shown for MovedOut)

    /// <summary>
    /// True once the phone has rung with this rule. Before that, the rule-breaking fake shows a
    /// normal random clue instead (you can't be expected to follow a rule you haven't heard).
    /// </summary>
    public bool Announced { get; set; }

    public NightRule(RuleType type, int room)
    {
        Type = type;
        Room = room;
    }

    /// <summary>What the old warden says on the phone (one string per subtitle line).</summary>
    public string[] PhoneMessage
    {
        get
        {
            switch (Type)
            {
                case RuleType.MovedOut:
                    return new[] { "...warden? Listen carefully.", "Room " + Room + " moved out last week. Nobody lives there now.", "Whoever answers that door... isn't him." };
                case RuleType.AlwaysSaysSir:
                    return new[] { "...is this the night warden?", "Every boy in this hostel calls me 'sir'. Every single one.", "If one doesn't... he isn't a boy." };
                case RuleType.NeverInstant:
                    return new[] { "...you're doing the room check?", "Real boys are asleep. They take their time to come to the door.", "If a door opens the moment you knock... lock it." };
                default:
                    return new[] { "...warden. Don't hang up.", "A real boy looks the warden in the eye.", "If he won't look at you... don't let him in." };
            }
        }
    }

    /// <summary>The short note written into the register in red pen.</summary>
    public string RegisterNote
    {
        get
        {
            switch (Type)
            {
                case RuleType.MovedOut: return "Room " + Room + " has MOVED OUT.";
                case RuleType.AlwaysSaysSir: return "Real boys always say 'sir'.";
                case RuleType.NeverInstant: return "Real boys never open instantly.";
                default: return "Real boys look you in the eye.";
            }
        }
    }

    /// <summary>What the player should have noticed (testing hints / Night Report).</summary>
    public string Hint
    {
        get
        {
            switch (Type)
            {
                case RuleType.MovedOut: return "Room " + Room + " had moved out (phone rule).";
                case RuleType.AlwaysSaysSir: return "He didn't say 'sir' (phone rule).";
                case RuleType.NeverInstant: return "His door opened instantly (phone rule).";
                default: return "He wouldn't look at you (phone rule).";
            }
        }
    }
}
