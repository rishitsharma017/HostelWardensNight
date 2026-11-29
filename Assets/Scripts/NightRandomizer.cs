using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes every night different.
///
/// It picks a random "seed" number at the very start of the game. Unity's random numbers all
/// come from that seed, so:
///   - a different seed  = a completely different night (names, fakes, looks, rooms...)
///   - the SAME seed     = exactly the same night again (great for testing or showing your teacher!)
/// Set "Fixed Seed" in the Inspector to replay a night. Leave it at 0 for a random night.
///
/// It also shuffles things the builder placed in the scene:
///   - which furniture set (room theme) goes in which room
///   - which corridor lights are dead or flickering
///   - small position changes of the broken chairs in the corridor
///
/// [DefaultExecutionOrder(-100)] makes this run BEFORE every other script, so the seed is set
/// before StudentManager starts picking names and fakes.
/// </summary>
[DefaultExecutionOrder(-100)]
public class NightRandomizer : MonoBehaviour
{
    public static NightRandomizer Instance { get; private set; }

    [Header("Seed")]
    [Tooltip("0 = a new random night every time. Any other number = replay that exact night.")]
    [SerializeField] private int fixedSeed = 0;

    [Header("Rooms (set by the builder)")]
    [SerializeField] private Transform[] doorRoots;        // one per room, in the same order as the two lists below
    [SerializeField] private Transform[] furnitureSets;    // the furniture group built for each room
    [SerializeField] private Light[] roomLights;           // each room's light

    [Header("Corridor (set by the builder)")]
    [SerializeField] private FlickerLight[] corridorLights;
    [SerializeField] private int minDeadLights = 2;
    [SerializeField] private int maxDeadLights = 3;
    [SerializeField] private Transform[] looseProps;       // broken chairs that get nudged around
    [SerializeField] private GameObject[] nightlyDecals;   // bloody handprints - a random few show up each night

    /// <summary>Tonight's number (shown at the start of the night).</summary>
    public int NightNumber { get; private set; }

    private void Awake()
    {
        Instance = this;

        // 1) The seed.
        int seed = fixedSeed != 0 ? fixedSeed : System.Environment.TickCount ^ System.Guid.NewGuid().GetHashCode();
        seed = Mathf.Abs(seed % 100000);
        if (seed == 0) seed = 1;
        Random.InitState(seed);
        NightNumber = seed;
        Debug.Log("[Hostel] Night " + NightNumber + "  (type this into NightRandomizer > Fixed Seed to replay it)");

        // 2) Shuffle the room themes.
        ShuffleRooms();

        // 3) Corridor lights and props.
        RandomizeCorridorLights();
        NudgeProps();

        // Handprints: each one has a 55% chance to be there tonight (different doors each night).
        if (nightlyDecals != null)
            foreach (GameObject decal in nightlyDecals)
                if (decal != null) decal.SetActive(Random.value < 0.55f);
    }

    private void ShuffleRooms()
    {
        if (doorRoots == null || furnitureSets == null || doorRoots.Length != furnitureSets.Length) return;

        List<Transform> sets = new List<Transform>(furnitureSets);
        Shuffle(sets);
        for (int i = 0; i < doorRoots.Length; i++)
        {
            if (sets[i] == null || doorRoots[i] == null) continue;
            // Every furniture set was built relative to its own door, and all doors have the same
            // layout, so we can just re-parent it to a different door (keeping its local position).
            sets[i].SetParent(doorRoots[i], false);

            RoomTheme theme = sets[i].GetComponent<RoomTheme>();
            if (theme != null && roomLights != null && i < roomLights.Length) theme.ApplyTo(roomLights[i]);
        }
    }

    private void RandomizeCorridorLights()
    {
        if (corridorLights == null || corridorLights.Length == 0) return;

        // Never kill the very first light, so the start of the night isn't pitch black.
        List<int> candidates = new List<int>();
        for (int i = 1; i < corridorLights.Length; i++) candidates.Add(i);
        Shuffle(candidates);
        int dead = Mathf.Clamp(Random.Range(minDeadLights, maxDeadLights + 1), 0, candidates.Count);
        HashSet<int> deadSet = new HashSet<int>(candidates.GetRange(0, dead));

        for (int i = 0; i < corridorLights.Length; i++)
        {
            FlickerLight light = corridorLights[i];
            if (light == null) continue;
            float flicker = Random.value < 0.35f ? Random.Range(8f, 16f) : Random.Range(1f, 4f); // some lights are jumpy
            light.Configure(-1f, flicker, deadSet.Contains(i));
        }
    }

    private void NudgeProps()
    {
        if (looseProps == null) return;
        foreach (Transform prop in looseProps)
        {
            if (prop == null) continue;
            prop.position += new Vector3(Random.Range(-0.6f, 0.6f), 0f, 0f);   // slide along the wall
            prop.Rotate(0f, Random.Range(-35f, 35f), 0f, Space.World);
        }
    }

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
}
