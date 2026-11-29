using UnityEngine;
using UnityEngine.InputSystem; // Unity's NEW Input System (this project uses it)

/// <summary>
/// First-person player: WASD to walk, mouse to look, Shift to sprint.
/// Also handles the camera "feel" (head bob, idle sway, breathing, FOV pulse)
/// and all the gameplay keys:
///   E = knock / interact     F = flashlight     TAB = register
///   1 = Mark Present          2 = Lock Door      ESC = pause
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public static PlayerController Instance { get; private set; }

    [Header("References (set by the builder)")]
    [SerializeField] private Transform cameraPivot;   // moves up/down for head bob and tilts for looking up/down
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Flashlight flashlight;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 2.0f;
    [SerializeField] private float sprintSpeed = 3.8f;
    [SerializeField] private float gravity = -15f;

    [Header("Mouse look")]
    [SerializeField] private float mouseSensitivity = 0.08f;
    [SerializeField] private float maxLookUpDown = 80f;

    [Header("Head bob and sway")]
    [SerializeField] private float eyeHeight = 1.62f;
    [SerializeField] private float walkBobSpeed = 9f;
    [SerializeField] private float walkBobAmount = 0.035f;
    [SerializeField] private float sprintBobSpeed = 13f;
    [SerializeField] private float sprintBobAmount = 0.065f;
    [SerializeField] private float breathingAmount = 0.008f;   // slow up/down even when standing still
    [SerializeField] private float idleSwayDegrees = 0.35f;    // tiny camera drift when standing still

    [Header("Interaction")]
    [SerializeField] private float interactDistance = 3f;
    [SerializeField] private float decisionDistance = 4.5f;  // how close you must be to decide (1/2)

    [Header("Field of view")]
    [SerializeField] private float baseFieldOfView = 65f;
    [SerializeField] private float sprintFovBonus = 4f;

    /// <summary>When false, the player can't move or look (used during jump scares).</summary>
    public bool ControlsEnabled { get; set; } = true;

    /// <summary>Extra field-of-view added by HorrorEffects (heartbeat pulse).</summary>
    public float FovOffset { get; set; }

    /// <summary>The camera, so other scripts (JumpScare, HorrorEffects) can use it.</summary>
    public Camera PlayerCamera => playerCamera;

    private CharacterController controller;
    private float pitch;               // looking up/down angle
    private float verticalVelocity;    // falling speed
    private float bobTimer;            // advances while walking - drives head bob
    private float lastStepSign = 1f;   // used to play a footstep at the bottom of each bob
    private float currentFov;
    private string lastPrompt = null;  // so we only update the UI when the text changes

    private void Awake()
    {
        Instance = this;
        controller = GetComponent<CharacterController>();
        currentFov = baseFieldOfView;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard == null) return; // no keyboard connected

        GameManager game = GameManager.Instance;

        // ESC works in almost every state (pause / unpause)
        if (keyboard.escapeKey.wasPressedThisFrame && game != null)
        {
            game.TogglePause();
        }

        bool chasing = game != null && game.State == GameManager.GameState.Chase;
        bool playing = game == null || game.State == GameManager.GameState.Playing || chasing;
        if (!playing || !ControlsEnabled)
        {
            SetPrompt("");
            UpdateCameraFeel(0f, false);
            return;
        }

        bool registerOpen = Register.Instance != null && Register.Instance.IsOpen;
        if (!registerOpen) HandleLook(mouse);   // the mouse is used for clicking photos while the register is open
        float moveAmount = HandleMovement(keyboard, out bool sprinting);
        UpdateCameraFeel(moveAmount, sprinting);
        if (chasing)
        {
            SetPrompt("");   // no knocking while running for your life!
            if (keyboard.fKey.wasPressedThisFrame && flashlight != null) flashlight.Toggle();
            return;
        }
        HandleInteraction(keyboard);

        // Other gameplay keys
        if (keyboard.fKey.wasPressedThisFrame && flashlight != null) flashlight.Toggle();
        if (keyboard.tabKey.wasPressedThisFrame && Register.Instance != null) Register.Instance.Toggle();
        if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) TryDecide(true);
        if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) TryDecide(false);
    }

    // ------------------------------------------------------------------ looking and moving

    private void HandleLook(Mouse mouse)
    {
        if (mouse == null) return;
        Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;

        // Turn the whole body left/right...
        transform.Rotate(0f, delta.x, 0f);

        // ...but only tilt the camera up/down (clamped so you can't flip over).
        pitch = Mathf.Clamp(pitch - delta.y, -maxLookUpDown, maxLookUpDown);
    }

    /// <summary>Moves the player. Returns 0..1 for how much they are moving.</summary>
    private float HandleMovement(Keyboard keyboard, out bool sprinting)
    {
        Vector2 input = Vector2.zero;
        if (keyboard.wKey.isPressed) input.y += 1f;
        if (keyboard.sKey.isPressed) input.y -= 1f;
        if (keyboard.dKey.isPressed) input.x += 1f;
        if (keyboard.aKey.isPressed) input.x -= 1f;
        input = Vector2.ClampMagnitude(input, 1f);

        sprinting = keyboard.leftShiftKey.isPressed && input.y > 0.1f;
        float speed = sprinting ? sprintSpeed : walkSpeed;

        Vector3 move = (transform.forward * input.y + transform.right * input.x) * speed;

        // Simple gravity so the player sticks to the floor.
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;
        move.y = verticalVelocity;

        controller.Move(move * Time.deltaTime);
        return input.magnitude;
    }

    // ------------------------------------------------------------------ camera feel

    private void UpdateCameraFeel(float moveAmount, bool sprinting)
    {
        if (cameraPivot == null) return;

        float bobSpeed = sprinting ? sprintBobSpeed : walkBobSpeed;
        float bobAmount = sprinting ? sprintBobAmount : walkBobAmount;

        Vector3 offset = Vector3.zero;
        if (moveAmount > 0.1f)
        {
            bobTimer += Time.deltaTime * bobSpeed;
            offset.y = Mathf.Sin(bobTimer) * bobAmount * moveAmount;           // up and down
            offset.x = Mathf.Cos(bobTimer * 0.5f) * bobAmount * 0.6f * moveAmount; // side to side

            // When the bob reaches its lowest point, a foot "hits" the floor -> footstep sound.
            float sign = Mathf.Sign(Mathf.Sin(bobTimer));
            if (sign < 0f && lastStepSign > 0f && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayFootstep(transform.position, sprinting ? 0.8f : 0.5f);
            }
            lastStepSign = sign;
        }

        // Breathing: a slow rise and fall that is always there.
        offset.y += Mathf.Sin(Time.time * 1.6f) * breathingAmount;

        cameraPivot.localPosition = Vector3.Lerp(cameraPivot.localPosition, new Vector3(offset.x, eyeHeight + offset.y, 0f), 1f - Mathf.Exp(-12f * Time.deltaTime)); // frame-rate independent

        // Idle sway: tiny slow drift of the view so it never feels perfectly still.
        float swayX = (Mathf.PerlinNoise(Time.time * 0.3f, 0f) - 0.5f) * 2f * idleSwayDegrees;
        float swayZ = (Mathf.PerlinNoise(0f, Time.time * 0.3f) - 0.5f) * 2f * idleSwayDegrees;
        cameraPivot.localRotation = Quaternion.Euler(pitch + swayX, 0f, swayZ);

        // Field of view: wider when sprinting + heartbeat pulse from HorrorEffects.
        if (playerCamera != null)
        {
            float targetFov = baseFieldOfView + (sprinting && moveAmount > 0.1f ? sprintFovBonus : 0f);
            currentFov = Mathf.Lerp(currentFov, targetFov, 1f - Mathf.Exp(-5f * Time.deltaTime));
            playerCamera.fieldOfView = currentFov + FovOffset;
        }
    }

    // ------------------------------------------------------------------ interaction

    private void HandleInteraction(Keyboard keyboard)
    {
        GameManager game = GameManager.Instance;

        // The phone (and batteries) can be used even while a student waits at a door.
        Interactable looked = LookedAtInteractable();
        if (looked != null && !(looked is DoorInteraction))
        {
            SetPrompt(looked.GetPrompt());
            if (keyboard.eKey.wasPressedThisFrame && looked.CanInteract()) looked.Interact(this);
            return;
        }

        // If a student is waiting at a door for our decision, show the decision keys instead.
        if (game != null && game.ActiveDoor != null)
        {
            // While the door is still opening (or closing), show nothing.
            if (game.ActiveDoor.State != DoorInteraction.DoorState.Open)
            {
                SetPrompt("");
                return;
            }
            float distance = Vector3.Distance(transform.position, game.ActiveDoor.transform.position);
            SetPrompt(distance <= decisionDistance
                ? "[1] Mark Present        [2] Lock Door        [TAB] Register"
                : "Go back to room " + game.ActiveDoor.RoomNumber + " and decide");
            return;
        }

        // Shoot an invisible ray out of the middle of the screen to see what we are looking at.
        Interactable target = null;
        if (playerCamera != null)
        {
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                // GetComponentInParent finds the script even if we hit a child part (like the door leaf).
                target = hit.collider.GetComponentInParent<Interactable>();
            }
        }

        if (target == null)
        {
            SetPrompt("");
            return;
        }

        SetPrompt(target.GetPrompt());

        // POLYMORPHISM: we don't care if it's a door or a battery - each one knows what to do.
        if (keyboard.eKey.wasPressedThisFrame && target.CanInteract())
        {
            target.Interact(this);
        }
    }

    /// <summary>Levels the camera (used by the jump scare so the monster is right in your face).</summary>
    public void LookStraightAhead()
    {
        pitch = 0f;
        if (cameraPivot != null) cameraPivot.localRotation = Quaternion.identity;
    }

    /// <summary>Whatever Interactable is in the middle of the screen (or null).</summary>
    private Interactable LookedAtInteractable()
    {
        if (playerCamera == null) return null;
        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            return hit.collider.GetComponentInParent<Interactable>();
        return null;
    }

    private void TryDecide(bool markPresent)
    {
        GameManager game = GameManager.Instance;
        if (game == null || game.ActiveDoor == null) return;
        float distance = Vector3.Distance(transform.position, game.ActiveDoor.transform.position);
        if (distance > decisionDistance) return;
        game.ActiveDoor.Decide(markPresent);
    }

    private void SetPrompt(string text)
    {
        if (text == lastPrompt) return;
        lastPrompt = text;
        if (UIManager.Instance != null) UIManager.Instance.SetPrompt(text);
    }
}
