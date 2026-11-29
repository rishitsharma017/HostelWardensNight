using UnityEngine;

/// <summary>
/// BASE CLASS for anything the player can use with the E key (doors, batteries...).
///
/// OOP NOTE (for the presentation):
///  - This class is "abstract": you can never put a plain "Interactable" in the scene,
///    only a child class that fills in the missing methods.
///  - DoorInteraction and BatteryPickup INHERIT from this class.
///  - PlayerController only knows about "Interactable". When it calls Interact(),
///    the correct child version runs automatically. That is POLYMORPHISM.
/// </summary>
public abstract class Interactable : MonoBehaviour
{
    /// <summary>Text shown in the centre of the screen when the player looks at this object.</summary>
    public abstract string GetPrompt();

    /// <summary>Can the player use this right now? Child classes can override this.</summary>
    public virtual bool CanInteract()
    {
        return true;
    }

    /// <summary>What happens when the player presses E while looking at this object.</summary>
    public abstract void Interact(PlayerController player);
}
