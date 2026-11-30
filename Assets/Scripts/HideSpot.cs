using UnityEngine;

/// <summary>
/// The cot in the Warden's Room. During the Demon chase, once the door has slammed behind you,
/// look at the bed and press E to crawl under it. If you're not under it when the Demon
/// breaks in, it finds you.
///
/// OOP NOTE: another child of Interactable (like DoorInteraction and BatteryPickup).
/// PlayerController just calls GetPrompt / CanInteract / Interact - it doesn't need to know it's a bed.
/// </summary>
public class HideSpot : Interactable
{
    [Tooltip("Where your eyes go: on the floor under the bed, facing the way you look out (set by the builder).")]
    [SerializeField] private Transform viewPoint;

    public Transform ViewPoint => viewPoint != null ? viewPoint : transform;

    /// <summary>Used when WardenRoom adds the hiding spot in code.</summary>
    public void SetViewPoint(Transform view) { viewPoint = view; }

    public override string GetPrompt()
    {
        return CanInteract() ? "[E] Hide under the bed" : "";
    }

    public override bool CanInteract()
    {
        GameManager game = GameManager.Instance;
        WardenRoom room = WardenRoom.Instance;
        PlayerController player = PlayerController.Instance;
        return game != null && game.State == GameManager.GameState.Chase
            && room != null && room.IsPlayerHidden && room.HidingAllowed
            && player != null && !player.IsHiding && !player.IsCrawling;
    }

    public override void Interact(PlayerController player)
    {
        if (!CanInteract()) return;
        player.StartHiding(ViewPoint);
    }
}
