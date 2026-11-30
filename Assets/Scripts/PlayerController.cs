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

    [Header("Hiding under the bed")]
    [SerializeField] private float hideEyeHeight = 0.24f;   // eyes just above the floor
    [SerializeField] private float hideLookYaw = 40f;       // how far you can turn your head while lying there
    [SerializeField] private float crawlSeconds = 0.9f;

    [Header("Field of view")]
    [SerializeField] private float baseFieldOfView = 65f;
    [SerializeField] private float sprintFovBonus = 4f;

    /// <summary>When false, the player can't move or look (used during jump scares).</summary>
    public bool ControlsEnabled { get; set; } = true;

    /// <summary>Extra field-of-view added by HorrorEffects (heartbeat pulse).</summary>
    public float FovOffset { get; set; }

    /// <summary>The camera, so other scripts (JumpScare, HorrorEffects) can use it.</summary>
    public Camera PlayerCamera => playerCamera;

    /// <summary>The object that holds the camera (the death scene moves and tilts it).</summary>
    public Transform CameraPivot => cameraPivot;

    /// <summary>The flashlight (the death scene flickers it).</summary>
    public Flashlight Torch => flashlight;

    /// <summary>True = a cutscene is moving the camera, so this script keeps its hands off.</summary>
    public bool CinematicControl { get; set; }

    /// <summary>True while lying under the bed (fully in).</summary>
    public bool IsHiding { get; private set; }

    /// <summary>True while crawling in or out from under the bed.</summary>
    public bool IsCrawling { get; private set; }

    private Vector3 hideReturnPosition;
    private Quaternion hideReturnRotation;
    private Quaternion hideBaseRotation;
    private float hideYaw, hidePitch;
    private bool torchWasOn;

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

        // F12 = save a screenshot (for the README / presentation) into the "Screenshots" folder.
        if (keyboard.f12Key.wasPressedThisFrame) TakeScreenshot();

        // ESC works in almost every state (pause / unpause)
        if (keyboard.escapeKey.wasPressedThisFrame && game != null)
        {
            game.TogglePause();
        }

        // A cutscene owns the camera.
        if (CinematicControl)
        {
            SetPrompt("");
            return;
        }

        // Under the bed: you can only turn your head a little. (Also while paused, so the camera stays put.)
        if (IsHiding || IsCrawling)
        {
            SetPrompt("");
            bool paused = game != null && game.State == GameManager.GameState.Paused;
            if (IsHiding && !paused) HandleHideLook(mouse);
            return;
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
            // No knocking while running for your life! The only thing you can use is the bed in the Warden's Room.
            Interactable looked = LookedAtInteractable();
            if (looked is HideSpot && looked.CanInteract())
            {
                SetPrompt(looked.GetPrompt());
                if (keyboard.eKey.wasPressedThisFrame) looked.Interact(this);
            }
            else SetPrompt("");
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

    /// <summary>Saves a clean screenshot (no HUD or text) as a PNG in a "Screenshots" folder next to Assets.</summary>
    private void TakeScreenshot()
    {
        StartCoroutine(ScreenshotRoutine());
    }

    private System.Collections.IEnumerator ScreenshotRoutine()
    {
        string folder = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, "Screenshots");
        System.IO.Directory.CreateDirectory(folder);
        string file = System.IO.Path.Combine(folder, "Screenshot_" + System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png");

        // Hide the HUD for one frame so the picture is clean, take it, then bring the HUD back.
        if (UIManager.Instance != null) UIManager.Instance.SetHudVisible(false);
        yield return null;                          // draw one frame without the HUD
        ScreenCapture.CaptureScreenshot(file, 2);   // 2x = extra sharp
        yield return new WaitForEndOfFrame();
        yield return null;
        GameManager game = GameManager.Instance;
        bool hudShouldShow = game == null || game.State == GameManager.GameState.Playing || game.State == GameManager.GameState.Chase || game.State == GameManager.GameState.Paused;
        if (UIManager.Instance != null)
        {
            if (hudShouldShow) UIManager.Instance.SetHudVisible(true); // (not on the end screen)
            UIManager.Instance.ShowSubtitle("(Screenshot saved)", 1f);
        }
    }

    // ------------------------------------------------------------------ hiding under the bed

    /// <summary>Crawl under the bed. "spot" is on the floor under the bed, facing the way you will look out.</summary>
    public void StartHiding(Transform spot)
    {
        if (IsHiding || IsCrawling || spot == null) return;
        StartCoroutine(CrawlUnder(spot));
    }

    /// <summary>Crawl back out from under the bed.</summary>
    public void StopHiding()
    {
        if (!IsHiding) return;
        StartCoroutine(CrawlOut());
    }

    private System.Collections.IEnumerator CrawlUnder(Transform spot)
    {
        IsCrawling = true;
        hideReturnPosition = transform.position;
        hideReturnRotation = transform.rotation;
        controller.enabled = false; // the body can't fit under a bed - move it by hand instead

        // Switch the torch off: a light under the bed would give you away.
        torchWasOn = flashlight != null && flashlight.IsOn;
        if (flashlight != null) flashlight.SetOn(false, true);
        if (UIManager.Instance != null) UIManager.Instance.SetUnderBedOverlay(true);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayFootstep(transform.position, 0.35f);

        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float startEye = cameraPivot != null ? cameraPivot.localPosition.y : eyeHeight;
        float startPitch = pitch;
        Quaternion endRot = Quaternion.Euler(0f, spot.eulerAngles.y, 0f);

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / crawlSeconds;
            float k = Mathf.SmoothStep(0f, 1f, t);
            // Drop down first, then slide in.
            float drop = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 2f));
            transform.position = Vector3.Lerp(startPos, spot.position, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.4f - 0.4f)));
            transform.rotation = Quaternion.Slerp(startRot, endRot, k);
            if (cameraPivot != null)
            {
                cameraPivot.localPosition = new Vector3(0f, Mathf.Lerp(startEye, hideEyeHeight, drop), 0f);
                cameraPivot.localRotation = Quaternion.Euler(Mathf.Lerp(startPitch, 0f, k), 0f, Mathf.Sin(t * Mathf.PI) * 6f);
            }
            if (t > 0.5f && t - Time.deltaTime / crawlSeconds <= 0.5f && AudioManager.Instance != null)
                AudioManager.Instance.PlayFootstep(transform.position, 0.3f); // knees on the tiles
            yield return null;
        }

        hideBaseRotation = endRot;
        hideYaw = 0f;
        hidePitch = 0f;
        pitch = 0f;
        IsCrawling = false;
        IsHiding = true;
    }

    private System.Collections.IEnumerator CrawlOut()
    {
        IsHiding = false;
        IsCrawling = true;
        if (UIManager.Instance != null) UIManager.Instance.SetUnderBedOverlay(false);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayFootstep(transform.position, 0.35f);

        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float startEye = cameraPivot != null ? cameraPivot.localPosition.y : hideEyeHeight;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / crawlSeconds;
            float k = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector3.Lerp(startPos, hideReturnPosition, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.6f)));
            transform.rotation = Quaternion.Slerp(startRot, hideReturnRotation, k);
            if (cameraPivot != null)
            {
                cameraPivot.localPosition = new Vector3(0f, Mathf.Lerp(startEye, eyeHeight, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.5f - 0.5f))), 0f);
                cameraPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI) * -5f);
            }
            yield return null;
        }

        pitch = 0f;
        controller.enabled = true;
        if (flashlight != null && torchWasOn) flashlight.SetOn(true, true);
        IsCrawling = false;
    }

    /// <summary>Lying under the bed: turn your head a little, breathe very quietly.</summary>
    private void HandleHideLook(Mouse mouse)
    {
        if (mouse != null)
        {
            Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity * 0.6f;
            hideYaw = Mathf.Clamp(hideYaw + delta.x, -hideLookYaw, hideLookYaw);
            hidePitch = Mathf.Clamp(hidePitch - delta.y, -12f, 18f);
        }
        transform.rotation = hideBaseRotation * Quaternion.Euler(0f, hideYaw, 0f);
        if (cameraPivot != null)
        {
            float breath = Mathf.Sin(Time.time * 1.3f) * 0.004f;
            cameraPivot.localPosition = new Vector3(0f, hideEyeHeight + breath, 0f);
            cameraPivot.localRotation = Quaternion.Euler(hidePitch, 0f, 0f);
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
