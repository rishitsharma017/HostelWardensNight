using UnityEngine;

/// <summary>
/// A spare flashlight battery lying on the floor.
/// Walk over it (or press E while looking at it) to pick it up.
///
/// OOP NOTE: this INHERITS from Interactable, just like DoorInteraction does,
/// but it does something completely different in Interact() -> POLYMORPHISM.
/// </summary>
public class BatteryPickup : Interactable
{
    [SerializeField] private float chargeAmount = 50f;     // how much battery it gives (out of 100)
    [SerializeField] private float autoPickupRadius = 0.9f; // walk this close to grab it automatically
    [SerializeField] private float spinSpeed = 40f;         // slow spin so it catches the light

    private bool collected;
    private Vector3 startPosition;

    private void Start()
    {
        startPosition = transform.position;
    }

    public override string GetPrompt()
    {
        return "[E] Pick up battery";
    }

    public override void Interact(PlayerController player)
    {
        Collect(player);
    }

    private void Update()
    {
        if (collected) return;

        // Gentle spin + float so the player notices it in the flashlight beam.
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        transform.position = startPosition + Vector3.up * (Mathf.Sin(Time.time * 2f) * 0.015f);

        // Auto pick-up when the player walks over it.
        PlayerController player = PlayerController.Instance;
        if (player != null)
        {
            Vector3 a = player.transform.position; a.y = 0f;
            Vector3 b = transform.position; b.y = 0f;
            if (Vector3.Distance(a, b) < autoPickupRadius) Collect(player);
        }
    }

    private void Collect(PlayerController player)
    {
        if (collected) return;
        collected = true;

        Flashlight flashlight = FindFirstObjectByType<Flashlight>();
        if (flashlight != null) flashlight.AddBattery(chargeAmount);

        if (AudioManager.Instance != null) AudioManager.Instance.PlayBatteryPickup();
        if (UIManager.Instance != null) UIManager.Instance.ShowSubtitle("(Picked up a battery.)", 2f);

        Destroy(gameObject);
    }
}
