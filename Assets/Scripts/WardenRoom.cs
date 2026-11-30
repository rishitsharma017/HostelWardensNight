using System.Collections;
using UnityEngine;

/// <summary>
/// The Warden's Office at the start of the corridor - your ONE safe place.
///
/// When the Demon is released, run in here. As soon as you are inside, the door
/// slams shut behind you. The Demon hits it four times and the fourth hit BREAKS it open.
/// Get under the bed (HideSpot) before that: it searches the room and leaves. If you're
/// standing in the open, it finds you.
/// The door stays open the rest of the time, so you can walk in and out.
/// </summary>
public class WardenRoom : MonoBehaviour
{
    public static WardenRoom Instance { get; private set; }

    [SerializeField] private Transform hinge;            // the door leaf turns around this
    [SerializeField] private Collider doorBlocker;       // solid when the door is shut
    [SerializeField] private Transform demonWaitPoint;   // where the Demon stands outside the door
    [SerializeField] private Light roomLight;            // warm desk light inside (flickers when the Demon bangs)
    [SerializeField] private float openAngle = -100f;
    [SerializeField] private float insideDepth = 0.6f;   // how far past the doorway counts as "inside"

    private Quaternion closedRotation;

    /// <summary>True once the player made it inside during a chase and the door slammed.</summary>
    public bool IsPlayerHidden { get; private set; }

    /// <summary>True after the Demon smashed the door in.</summary>
    public bool IsBroken { get; private set; }

    /// <summary>False once the Demon is inside and has seen whether you hid (no more crawling in or out).</summary>
    public bool HidingAllowed { get; set; } = true;

    /// <summary>A point inside the room on the floor. x = left/right of the doorway, z = metres into the room.</summary>
    public Vector3 InsidePoint(float x, float z) { return transform.TransformPoint(new Vector3(x, 0f, z)); }

    public Vector3 DemonWaitPosition => demonWaitPoint != null ? demonWaitPoint.position : transform.position - transform.forward * 1.3f;
    public Vector3 DoorPosition => transform.position;

    private void Awake()
    {
        Instance = this;
        if (hinge != null)
        {
            closedRotation = hinge.localRotation;
            hinge.localRotation = Quaternion.Euler(0f, openAngle, 0f) * closedRotation; // start OPEN
        }
        if (doorBlocker != null) doorBlocker.enabled = false;
        EnsureHideSpot();
    }

    /// <summary>
    /// Backup: if the scene was built before beds could be hidden under, add the hiding spot
    /// to the cot here (the cot is the first piece in "Furniture").
    /// </summary>
    private void EnsureHideSpot()
    {
        if (GetComponentInChildren<HideSpot>(true) != null) return;
        Transform furniture = transform.Find("Furniture");
        if (furniture == null || furniture.childCount == 0) return;
        Transform cot = furniture.GetChild(0);
        Renderer[] renderers = cot.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);

        GameObject hide = new GameObject("HideUnderBed");
        hide.transform.SetParent(furniture, false);
        hide.transform.position = b.center;
        hide.transform.rotation = transform.rotation;
        BoxCollider box = hide.AddComponent<BoxCollider>();
        box.isTrigger = true;
        Vector3 localSize = transform.InverseTransformVector(b.size);
        box.size = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z)) + Vector3.one * 0.15f;

        // Eyes on the floor under the head end of the bed, looking out towards the door.
        Vector3 local = transform.InverseTransformPoint(b.center);
        Vector3 localExt = new Vector3(Mathf.Abs(localSize.x), 0f, Mathf.Abs(localSize.z)) * 0.5f;
        GameObject view = new GameObject("HideView");
        view.transform.SetParent(hide.transform, false);
        view.transform.position = transform.TransformPoint(new Vector3(local.x - localExt.x * 0.2f, 0f, local.z + localExt.z - 0.55f));
        view.transform.rotation = transform.rotation * Quaternion.LookRotation(new Vector3(-0.38f, 0f, -1f).normalized);

        HideSpot spot = hide.AddComponent<HideSpot>();
        spot.SetViewPoint(view.transform);
    }

    /// <summary>Is the player standing inside the office? (Works no matter how the room is rotated.)</summary>
    public bool IsPlayerInside()
    {
        PlayerController player = PlayerController.Instance;
        if (player == null) return false;
        // Convert the player's position into the room's own coordinates: +Z points into the room.
        Vector3 local = transform.InverseTransformPoint(player.transform.position);
        return local.z > insideDepth && Mathf.Abs(local.x) < 1.6f;
    }

    private void Update()
    {
        bool chasing = GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Chase;
        if (chasing && !IsPlayerHidden && IsPlayerInside())
        {
            IsPlayerHidden = true;
            StartCoroutine(Slam());
        }
    }

    private IEnumerator Slam()
    {
        if (doorBlocker != null) doorBlocker.enabled = true;
        yield return Rotate(closedRotation, 0.15f);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayDoorSlam(transform.position);
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.5f);
        if (UIManager.Instance != null) UIManager.Instance.ShowAlert("IT WON'T HOLD.  HIDE UNDER THE BED!", 4f);
    }

    /// <summary>The Demon hits the door (hit 1, 2, 3...): every hit jolts it harder and the wood starts to crack.</summary>
    public void Bang(int hit, int totalHits)
    {
        float strength = Mathf.Clamp01((float)hit / Mathf.Max(1, totalHits)); // 0.25, 0.5, 0.75...
        if (hinge != null) StartCoroutine(Jolt(3f + 9f * strength));
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayDoorSlam(transform.position);
            if (hit >= 2) AudioManager.Instance.PlayWoodCrack(transform.position);
        }
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.3f + 0.35f * strength);
        FlickerLight.FlickerAll(0.3f);
        if (roomLight != null) StartCoroutine(FlickerRoomLight());
    }

    /// <summary>The last hit: the door bursts open, slams into the wall and hangs crooked.</summary>
    public void BreakOpen()
    {
        IsBroken = true;
        if (doorBlocker != null) doorBlocker.enabled = false;
        if (AudioManager.Instance != null) AudioManager.Instance.PlayDoorBreak(transform.position);
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(1f);
        if (UIManager.Instance != null) UIManager.Instance.Flash(new Color(0.25f, 0f, 0f, 0.4f), 0.4f);
        FlickerLight.FlickerAll(1f);
        if (roomLight != null)
        {
            StartCoroutine(FlickerRoomLight());
            roomLight.intensity *= 0.45f; // the bulb never quite recovers
        }
        if (hinge != null) StartCoroutine(BurstOpen());
    }

    private IEnumerator BurstOpen()
    {
        Quaternion open = Quaternion.Euler(0f, openAngle, 0f) * closedRotation;
        yield return Rotate(Quaternion.Euler(0f, openAngle - 10f, 0f) * closedRotation, 0.09f);   // flung into the wall
        yield return Rotate(Quaternion.Euler(0f, openAngle + 14f, 0f) * closedRotation, 0.22f);   // bounces back
        // ...and settles hanging off one hinge, tilted.
        yield return Rotate(open * Quaternion.Euler(0f, 9f, 0f) * Quaternion.Euler(0f, 0f, -4f), 0.6f);
    }

    /// <summary>The desk light stutters every time the door is hit.</summary>
    private IEnumerator FlickerRoomLight()
    {
        float normal = roomLight.intensity;
        for (int i = 0; i < 4; i++)
        {
            roomLight.intensity = normal * Random.Range(0f, 0.3f);
            yield return new WaitForSeconds(Random.Range(0.03f, 0.08f));
            roomLight.intensity = normal;
            yield return new WaitForSeconds(Random.Range(0.03f, 0.1f));
        }
    }

    private IEnumerator Jolt(float degrees)
    {
        Quaternion pushed = Quaternion.Euler(0f, -degrees, 0f) * closedRotation;
        yield return Rotate(pushed, 0.05f);
        yield return Rotate(closedRotation, 0.12f);
    }

    /// <summary>The danger has passed - open up again.</summary>
    public void Open()
    {
        IsPlayerHidden = false;
        if (doorBlocker != null) doorBlocker.enabled = false;
        if (IsBroken) return; // a smashed door stays where it fell
        StartCoroutine(Rotate(Quaternion.Euler(0f, openAngle, 0f) * closedRotation, 1.5f));
    }

    private IEnumerator Rotate(Quaternion target, float duration)
    {
        if (hinge == null) yield break;
        Quaternion start = hinge.localRotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duration);
            hinge.localRotation = Quaternion.Slerp(start, target, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        hinge.localRotation = target;
    }
}
