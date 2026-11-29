using UnityEngine;

/// <summary>
/// Keeps track of two numbers:
///  - SANITY (starts at 3). Every wrong decision costs 1. At 0 you lose.
///  - DANGER (starts at 0). Every FAKE you mark present adds 1. At 3 the Demon comes for you.
/// It only stores and reports the numbers - GameManager decides what happens because of them.
/// </summary>
public class SanityManager : MonoBehaviour
{
    public static SanityManager Instance { get; private set; }

    [SerializeField] private int maxSanity = 3;
    [SerializeField] private int maxDanger = 3;

    // ENCAPSULATION: anyone can read these numbers, only this class can change them.
    public int Sanity { get; private set; }
    public int Danger { get; private set; }
    public int MaxSanity => maxSanity;
    public int MaxDanger => maxDanger;

    /// <summary>0 = calm, 1 = sanity gone. Handy for effects.</summary>
    public float SanityLoss01 => maxSanity <= 0 ? 0f : 1f - (float)Sanity / maxSanity;
    /// <summary>0 = safe, 1 = maximum danger. Handy for effects.</summary>
    public float Danger01 => maxDanger <= 0 ? 0f : (float)Danger / maxDanger;

    public bool IsInsane => Sanity <= 0;
    public bool IsDangerMax => Danger >= maxDanger;

    private void Awake()
    {
        Instance = this;
        Sanity = maxSanity;
        Danger = 0;
    }

    private void Start()
    {
        if (UIManager.Instance != null) UIManager.Instance.SetSanity(Sanity, maxSanity);
    }

    public void LoseSanity()
    {
        Sanity = Mathf.Max(0, Sanity - 1);
        if (UIManager.Instance != null) UIManager.Instance.SetSanity(Sanity, maxSanity);
        if (HorrorEffects.Instance != null) HorrorEffects.Instance.Pulse(1f);
        Debug.Log("[Hostel] Sanity is now " + Sanity);
    }

    /// <summary>
    /// After escaping the Demon: you're left hanging by a thread.
    /// Sanity 1 and danger one below max = ANY further mistake releases it again.
    /// </summary>
    public void RestoreAfterEscape()
    {
        Sanity = 1;
        Danger = Mathf.Max(0, maxDanger - 1);
        if (UIManager.Instance != null) UIManager.Instance.SetSanity(Sanity, maxSanity);
    }

    public void RaiseDanger()
    {
        Danger = Mathf.Min(maxDanger, Danger + 1);
        Debug.Log("[Hostel] Danger is now " + Danger);
    }
}
