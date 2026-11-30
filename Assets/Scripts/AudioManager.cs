using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays every sound in the game from one place.
///
/// HOW TO USE: select the "GameSystems" object in the Game scene and drag sounds into the
/// empty slots in the Inspector. EVERY slot is allowed to stay empty - the game just stays
/// silent for that sound instead of crashing.
///
/// OOP NOTE: this is a "Singleton" - there is exactly one AudioManager and other scripts
/// reach it through AudioManager.Instance.
/// </summary>
public class AudioManager : MonoBehaviour
{
    // The single shared AudioManager. Other scripts read this; only this class can set it (encapsulation).
    public static AudioManager Instance { get; private set; }

    [Header("Background (already filled from the Unnerving Ambient Sounds pack)")]
    [SerializeField] private AudioClip ambienceLoop;          // long creepy background track
    [SerializeField] private AudioClip[] tensionStingers;     // short scary hits when something goes wrong
    [SerializeField] private AudioClip monsterAppearSound;    // plays when the Book Head monster shows up
    [SerializeField] private AudioClip jumpScareSting;        // extra hit layered on the jump scare

    [Header("Game sounds (filled by the builder from Assets/Audio/SFX - all optional)")]
    [SerializeField] private AudioClip[] knocks;              // knuckles on a wooden door (a random one each time)
    [SerializeField] private AudioClip doorLock;              // heavy bolt sliding shut (after "Lock Door")
    [SerializeField] private AudioClip doorCreakClose;        // shorter creak for closing the door gently
    [SerializeField] private AudioClip lightFlicker;          // fluorescent tube stuttering
    [SerializeField] private AudioClip panicHeartbeat;        // fast heartbeat during the Demon chase
    [SerializeField] private AudioClip[] laughs;              // creepy laugh behind the door (you let a fake in)
    [SerializeField] private AudioClip[] cries;               // muffled crying behind the door (you locked out a real student)
    [SerializeField] private AudioClip phoneRing;             // old rotary phone bell (loops on the phone)
    [SerializeField] private AudioClip phonePickup;           // handset click/clunk
    [SerializeField] private AudioClip phoneStatic;           // crackly line while the old warden talks
    [SerializeField] private AudioClip demonRoar;             // the Demon is released
    [SerializeField] private AudioClip demonGrowl;            // growls during the chase
    [SerializeField] private AudioClip[] ratSqueaks;          // little squeaks
    [SerializeField] private AudioClip ratScurry;             // looping claws-on-tiles (each rat plays it itself)
    [SerializeField] private AudioClip doorCreak;             // slow creaky door opening
    [SerializeField] private AudioClip doorSlam;              // door slammed shut
    [SerializeField] private AudioClip[] footsteps;           // 3-6 single footstep sounds on tiles/concrete
    [SerializeField] private AudioClip lightBuzz;             // looping fluorescent tube hum
    [SerializeField] private AudioClip heartbeat;             // looping heartbeat
    [SerializeField] private AudioClip scream;                // loud monster scream for the jump scare
    [SerializeField] private AudioClip flashlightClick;       // flashlight button click
    [SerializeField] private AudioClip batteryPickup;         // small plastic/metal pick-up sound
    [SerializeField] private AudioClip registerPage;          // paper page flip
    [SerializeField] private AudioClip whisper;               // creepy whisper (played at high danger)

    [Header("Break-in and death scene (generated sounds)")]
    [SerializeField] private AudioClip woodCrack;             // the Warden's Room door cracking under a hit
    [SerializeField] private AudioClip doorBreak;             // ...and bursting open on the last hit
    [SerializeField] private AudioClip bodyFall;              // the warden hitting the floor
    [SerializeField] private AudioClip clockChime;            // one deep bell: 4:00 AM
    [SerializeField] private AudioClip deathDrone;            // rising dread under the death scene
    [SerializeField] private AudioClip[] fleshTears;          // the Demon ripping into you
    [SerializeField] private AudioClip boneCrunch;            // ...and the bones going

    [Header("Volumes")]
    [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.45f;
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.9f;

    // AudioSources are created in code so nothing needs to be wired up by hand.
    private AudioSource ambienceSource;
    private AudioSource sfxSource;
    private AudioSource heartbeatSource;

    /// <summary>FlickerLight reads this so every tube light can hum.</summary>
    public AudioClip LightBuzz => lightBuzz;

    /// <summary>The phone reads this to ring from its own position.</summary>
    public AudioClip PhoneRing => phoneRing;

    /// <summary>Rats read this to play their own scurrying loop.</summary>
    public AudioClip RatScurry => ratScurry;

    private void Awake()
    {
        Instance = this;

        ambienceSource = CreateSource("Ambience", true);
        sfxSource = CreateSource("SFX", false);
        heartbeatSource = CreateSource("Heartbeat", true);
    }

    /// <summary>Helper that makes a 2D (non-positional) AudioSource on this object.</summary>
    private AudioSource CreateSource(string sourceName, bool loop)
    {
        GameObject child = new GameObject(sourceName);
        child.transform.SetParent(transform, false);
        AudioSource source = child.AddComponent<AudioSource>();
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 0 = 2D sound, heard the same everywhere
        return source;
    }

    // ------------------------------------------------------------------ background

    public void StartAmbience()
    {
        if (ambienceLoop == null || ambienceSource == null) return;
        ambienceSource.clip = ambienceLoop;
        ambienceSource.volume = ambienceVolume;
        ambienceSource.Play();
    }

    /// <summary>Lets HorrorEffects make the ambience louder as danger rises.</summary>
    public void SetAmbienceIntensity(float zeroToOne)
    {
        if (ambienceSource == null) return;
        ambienceSource.volume = ambienceVolume * Mathf.Lerp(0.8f, 1.4f, zeroToOne);
        ambienceSource.pitch = Mathf.Lerp(1f, 0.9f, zeroToOne); // lower pitch = more unsettling
    }

    /// <summary>
    /// Turns the looping heartbeat on/off. "rate" speeds it up.
    /// panic = true uses the racing heartbeat (during the Demon chase).
    /// </summary>
    public void SetHeartbeat(bool on, float rate = 1f, bool panic = false)
    {
        if (heartbeatSource == null) return;
        AudioClip clip = panic && panicHeartbeat != null ? panicHeartbeat : heartbeat;
        if (!on || clip == null)
        {
            if (heartbeatSource.isPlaying) heartbeatSource.Stop();
            return;
        }
        heartbeatSource.pitch = panic ? 1f : rate;   // the panic clip is already fast
        heartbeatSource.volume = panic ? 1f : 0.8f;
        if (heartbeatSource.clip != clip)
        {
            heartbeatSource.clip = clip;
            heartbeatSource.Play();
        }
        if (!heartbeatSource.isPlaying) heartbeatSource.Play();
    }

    /// <summary>Fades the background track to a volume (0 = silent) over "seconds" (real time).</summary>
    public void FadeAmbience(float targetVolume, float seconds)
    {
        if (ambienceSource == null) return;
        StartCoroutine(FadeSource(ambienceSource, targetVolume, seconds));
    }

    private System.Collections.IEnumerator FadeSource(AudioSource source, float target, float seconds)
    {
        float start = source.volume;
        float t = 0f;
        while (t < 1f && source != null)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, seconds);
            source.volume = Mathf.Lerp(start, target, t);
            yield return null;
        }
    }

    /// <summary>Speeds the heartbeat up or slows it down (1 = normal). The death scene slows it to a stop.</summary>
    public void SetHeartbeatPitch(float pitch, float volume = 1f)
    {
        if (heartbeatSource == null) return;
        heartbeatSource.pitch = pitch;
        heartbeatSource.volume = volume;
    }

    // ------------------------------------------------------------------ one-shot helpers

    /// <summary>Plays a sound "in your head" (2D). Safe to call with an empty clip.</summary>
    public void PlaySFX(AudioClip clip, float volume = 1f)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, volume * sfxVolume);
    }

    /// <summary>
    /// Plays a sound at a point in the world (3D), so it sounds like it comes from that spot.
    /// A temporary object is made and deleted when the sound ends.
    /// </summary>
    public void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float maxDistance = 25f)
    {
        if (clip == null) return;
        // Re-use a free speaker from the pool instead of creating a new object every time
        // (creating/destroying objects on every footstep caused stutters while walking).
        AudioSource source = GetFreePooledSource();
        source.transform.position = position;
        source.clip = clip;
        source.volume = volume * sfxVolume;
        source.spatialBlend = 1f; // fully 3D
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = maxDistance;
        source.pitch = Random.Range(0.94f, 1.06f); // tiny pitch change so repeats sound natural
        source.Play();
        lastPooledSource = source;
    }

    private AudioSource lastPooledSource;

    // ---- "Object pool": a fixed set of 3D speakers that get re-used ----
    private const int PoolSize = 16;
    private readonly List<AudioSource> pool = new List<AudioSource>();
    private int nextPoolIndex;

    private AudioSource GetFreePooledSource()
    {
        if (pool.Count == 0)
        {
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject speaker = new GameObject("PooledSpeaker_" + i);
                speaker.transform.SetParent(transform, false);
                AudioSource s = speaker.AddComponent<AudioSource>();
                s.playOnAwake = false;
                pool.Add(s);
            }
        }
        // Prefer a speaker that is not playing; if all are busy, take the oldest one.
        for (int i = 0; i < pool.Count; i++)
        {
            int index = (nextPoolIndex + i) % pool.Count;
            if (!pool[index].isPlaying)
            {
                nextPoolIndex = (index + 1) % pool.Count;
                return pool[index];
            }
        }
        AudioSource oldest = pool[nextPoolIndex];
        nextPoolIndex = (nextPoolIndex + 1) % pool.Count;
        return oldest;
    }

    /// <summary>Picks a random clip from a list (returns null if the list is empty).</summary>
    private static AudioClip RandomClip(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        return clips[Random.Range(0, clips.Length)];
    }

    // ------------------------------------------------------------------ named sounds (easy to read in other scripts)

    public void PlayKnock(Vector3 pos) { PlayAt(RandomClip(knocks), pos, 1f); }
    public void PlayDoorLock(Vector3 pos) { PlayAt(doorLock, pos, 0.9f); }
    public void PlayPhonePickup(Vector3 pos) { PlayAt(phonePickup, pos, 0.9f, 10f); }

    private AudioSource staticSource;
    /// <summary>Crackly phone line on/off (2D - the handset is at your ear).</summary>
    public void SetPhoneStatic(bool on)
    {
        if (staticSource == null) staticSource = CreateSource("PhoneStatic", true);
        if (on && phoneStatic != null)
        {
            staticSource.clip = phoneStatic;
            staticSource.volume = 0.35f * sfxVolume;
            staticSource.Play();
        }
        else staticSource.Stop();
    }
    /// <summary>Creepy laugh from behind the door - only as long as the subtitle shows.</summary>
    public void PlayLaugh(Vector3 pos, float seconds = 4f) { PlayLimited(RandomClip(laughs), pos, 1f, 30f, seconds); }
    /// <summary>Crying from behind the door - only as long as the subtitle shows.</summary>
    public void PlayCry(Vector3 pos, float seconds = 4f)
    {
        PlayLimited(RandomClip(cries), pos, 1f, 25f, seconds);
        // A bit louder: full volume (not lowered by the SFX level) and full volume within 5 m of the door.
        if (lastPooledSource != null && lastPooledSource.clip != null && cries != null && System.Array.IndexOf(cries, lastPooledSource.clip) >= 0)
        {
            lastPooledSource.volume = 1f;
            lastPooledSource.minDistance = 5f;
        }
    }

    /// <summary>Plays a 3D sound but fades it out and stops it after "seconds" (long files can't go on forever).</summary>
    public void PlayLimited(AudioClip clip, Vector3 position, float volume, float maxDistance, float seconds)
    {
        if (clip == null) return;
        PlayAt(clip, position, volume, maxDistance);
        AudioSource source = lastPooledSource;
        if (source != null && clip.length > seconds) StartCoroutine(FadeOutAfter(source, clip, seconds));
    }

    private System.Collections.IEnumerator FadeOutAfter(AudioSource source, AudioClip clip, float seconds)
    {
        yield return new WaitForSeconds(Mathf.Max(0f, seconds - 0.6f));
        float startVolume = source.volume; // read it now (it may have been turned up after playing)
        float t = 0f;
        while (t < 0.6f && source.clip == clip && source.isPlaying)
        {
            t += Time.deltaTime;
            source.volume = Mathf.Lerp(startVolume, 0f, t / 0.6f);
            yield return null;
        }
        if (source.clip == clip) source.Stop();
    }
    public void PlayRatSqueak(Vector3 pos, float volume) { PlayAt(RandomClip(ratSqueaks), pos, volume, 12f); }

    private float nextFlickerSoundTime;
    /// <summary>A tube stutters. Limited so many lights flickering at once don't make a wall of noise.</summary>
    public void PlayLightFlicker(Vector3 pos)
    {
        if (Time.time < nextFlickerSoundTime) return;
        nextFlickerSoundTime = Time.time + 1.5f;
        PlayAt(lightFlicker, pos, 0.18f, 10f);
    }
    /// <summary>Plays the opening creak. Returns how long it lasts (0 if there is no sound), so the door can move in time with it.</summary>
    public float PlayDoorCreak(Vector3 pos) { PlayAt(doorCreak, pos, 0.9f); return doorCreak != null ? doorCreak.length : 0f; }

    /// <summary>Plays the closing creak and returns its length.</summary>
    public float PlayDoorCreakClose(Vector3 pos)
    {
        AudioClip clip = doorCreakClose != null ? doorCreakClose : doorCreak;
        PlayAt(clip, pos, 0.8f);
        return clip != null ? clip.length : 0f;
    }
    public void PlayDoorSlam(Vector3 pos) { PlayAt(doorSlam, pos, 1f, 40f); }
    public void PlayFootstep(Vector3 pos, float volume) { PlayAt(RandomClip(footsteps), pos, volume, 15f); }
    public void PlayScream() { PlaySFX(scream, 1f); PlaySFX(jumpScareSting, 1f); }
    public void PlayFlashlightClick() { PlaySFX(flashlightClick, 0.7f); }
    public void PlayBatteryPickup() { PlaySFX(batteryPickup, 0.8f); }
    public void PlayRegisterPage() { PlaySFX(registerPage, 0.6f); }
    /// <summary>A sharp scare hit, slightly different pitch each time so it never sounds identical.</summary>
    public void PlayStinger() { Play2D(RandomClip(tensionStingers), 0.9f, Random.Range(0.9f, 1.1f)); }

    /// <summary>The Book Head Monster shows up: a deep, slowed-down sting.</summary>
    public void PlayGhostAppear() { Play2D(RandomClip(tensionStingers), 0.8f, 0.72f); }

    /// <summary>The Demon is released: the scream slowed right down = a deep ROAR, full volume.</summary>
    public void PlayDemonRoar()
    {
        // Two copies on top of each other (one a hair lower) = noticeably LOUDER and thicker.
        AudioClip roar = demonRoar != null ? demonRoar : scream;
        Play2D(roar, 1f, 1f);
        Play2D(roar, 1f, 0.97f);
        Play2D(jumpScareSting, 0.6f, 0.85f);
    }

    /// <summary>A growl from the Demon while it chases you (3D - louder when it's close).</summary>
    public void PlayDemonGrowl(Vector3 pos)
    {
        AudioClip clip = demonGrowl != null ? demonGrowl : scream;
        if (clip == null) return;
        GameObject temp = new GameObject("DemonGrowl");
        temp.transform.position = pos;
        AudioSource source = temp.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = 1f;                // full volume, ignoring the general SFX level
        source.pitch = demonGrowl != null ? Random.Range(0.92f, 1.15f) : 0.9f;
        source.spatialBlend = 0.5f;        // half "in your head" = loud from anywhere, but you can still tell where it is
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 8f;           // full volume within 8 m
        source.maxDistance = 50f;          // still heard down the whole corridor
        source.Play();
        Destroy(temp, clip.length / source.pitch + 0.2f);
    }

    /// <summary>Plays a 2D sound with its own pitch (PlayOneShot can't change pitch per sound).</summary>
    private void Play2D(AudioClip clip, float volume, float pitch)
    {
        if (clip == null) return;
        GameObject temp = new GameObject("Sound_" + clip.name);
        AudioSource source = temp.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume * sfxVolume;
        source.pitch = pitch;
        source.spatialBlend = 0f;
        source.Play();
        Destroy(temp, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
    }
    public void PlayWoodCrack(Vector3 pos) { PlayAt(woodCrack, pos, 1f, 40f); }
    public void PlayDoorBreak(Vector3 pos) { PlayAt(doorBreak, pos, 1f, 50f); Play2D(doorBreak, 0.5f, 0.85f); }
    public void PlayBodyFall() { Play2D(bodyFall, 1f, 1f); }
    public void PlayClockChime() { Play2D(clockChime, 1f, 1f); }
    public void PlayDeathDrone() { Play2D(deathDrone, 0.85f, 1f); }
    public void PlayFleshTear() { Play2D(RandomClip(fleshTears), 1f, Random.Range(0.85f, 1.1f)); }
    public void PlayBoneCrunch() { Play2D(boneCrunch, 1f, Random.Range(0.9f, 1.05f)); }

    /// <summary>A short, sharp, pitched-up monster shriek (one per strike while it mauls you).</summary>
    public void PlayShriek()
    {
        AudioClip clip = demonGrowl != null ? demonGrowl : scream;
        Play2D(clip, 0.9f, Random.Range(1.15f, 1.4f));
    }

    /// <summary>A slowed-down roar (for the slow-motion moment before it strikes).</summary>
    public void PlayDemonRoarSlow()
    {
        AudioClip roar = demonRoar != null ? demonRoar : scream;
        Play2D(roar, 1f, 0.7f);
    }

    public void PlayMonsterAppear(Vector3 pos) { PlayAt(monsterAppearSound, pos, 1f, 60f); }
    public void PlayWhisper(Vector3 pos) { PlayAt(whisper, pos, 0.8f); }
}
