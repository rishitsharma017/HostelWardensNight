using UnityEngine;

/// <summary>
/// A rat that lives in the corridor. Pure atmosphere - it can't hurt you.
///
/// Behaviour (a tiny "state machine" - the rat is always in ONE of these states):
///   Sniff  - stands still, twitching, maybe squeaks
///   Wander - creeps along the wall to a new spot
///   Flee   - you got too close or shone your flashlight on it: squeak and RUN
///
/// OOP NOTE: the enum + switch below is a simple "state machine", a very common pattern in games.
/// </summary>
public class Rat : MonoBehaviour
{
    private enum State { Sniff, Wander, Flee }

    [Header("Body parts (set by the builder)")]
    [SerializeField] private Transform body;
    [SerializeField] private Transform[] tailJoints;

    [Header("Where it can go (the corridor)")]
    [SerializeField] private float minX = 1.2f;
    [SerializeField] private float maxX = 32f;
    [SerializeField] private float wallZ = 1.3f;          // rats hug the walls at z = +-1.3

    [Header("Behaviour")]
    [SerializeField] private float wanderSpeed = 0.7f;
    [SerializeField] private float fleeSpeed = 3.4f;
    [SerializeField] private float scareDistance = 3f;    // closer than this = it runs
    [SerializeField] private float chanceToExist = 0.7f;  // not every rat shows up every night

    private State state = State.Sniff;
    private Vector3 target;
    private float stateTimer;
    private float nextSqueak;
    private float currentSpeed;
    private AudioSource scurrySource;
    private Flashlight torch;
    private Vector3 bodyStart;

    private void Start()
    {
        // Random number of rats each night: some rats just don't appear.
        if (Random.value > chanceToExist)
        {
            gameObject.SetActive(false);
            return;
        }

        // Random starting spot along a random wall.
        transform.position = new Vector3(Random.Range(minX + 2f, maxX - 2f), 0f, RandomWall());
        transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        if (body != null) bodyStart = body.localPosition;

        // Looping "claws on tiles" sound that follows the rat (louder when it runs).
        scurrySource = gameObject.AddComponent<AudioSource>();
        scurrySource.clip = AudioManager.Instance != null ? AudioManager.Instance.RatScurry : null;
        scurrySource.loop = true;
        scurrySource.spatialBlend = 1f;
        scurrySource.rolloffMode = AudioRolloffMode.Linear;
        scurrySource.minDistance = 0.5f;
        scurrySource.maxDistance = 9f;
        scurrySource.volume = 0f;
        if (scurrySource.clip != null) scurrySource.Play();

        torch = FindFirstObjectByType<Flashlight>();
        EnterSniff();
    }

    private void Update()
    {
        // ----- Is something scaring it? -----
        if (state != State.Flee && IsScared(out Vector3 threat))
        {
            Flee(threat);
        }

        // ----- Do whatever the current state says -----
        stateTimer -= Time.deltaTime;
        float wantedSpeed = 0f;
        switch (state)
        {
            case State.Sniff:
                if (Time.time > nextSqueak)
                {
                    if (Random.value < 0.35f) Squeak(0.26f);
                    nextSqueak = Time.time + Random.Range(3f, 9f);
                }
                // Tiny head turns while sniffing.
                transform.Rotate(0f, Mathf.Sin(Time.time * 6f) * 40f * Time.deltaTime, 0f);
                if (stateTimer <= 0f) EnterWander();
                break;

            case State.Wander:
                wantedSpeed = wanderSpeed;
                if (MoveTowardsTarget(wanderSpeed)) EnterSniff();
                break;

            case State.Flee:
                wantedSpeed = fleeSpeed;
                if (MoveTowardsTarget(fleeSpeed) || stateTimer <= 0f) EnterSniff();
                break;
        }

        currentSpeed = Mathf.Lerp(currentSpeed, wantedSpeed, Time.deltaTime * 8f);
        AnimateBody();
        if (scurrySource != null) scurrySource.volume = Mathf.Clamp01(currentSpeed / fleeSpeed) * 0.45f;
    }

    // ------------------------------------------------------------------ states

    private void EnterSniff()
    {
        state = State.Sniff;
        stateTimer = Random.Range(1.5f, 5f);
    }

    private void EnterWander()
    {
        state = State.Wander;
        // Usually creep a few metres along the same wall; sometimes dart across to the other wall.
        float z = Random.value < 0.2f ? -Mathf.Sign(transform.position.z) * wallZ : Mathf.Sign(transform.position.z) * wallZ;
        float x = Mathf.Clamp(transform.position.x + Random.Range(-4f, 4f), minX, maxX);
        target = new Vector3(x, 0f, z);
    }

    private void Flee(Vector3 threat)
    {
        state = State.Flee;
        stateTimer = 3f;
        Squeak(0.6f);
        // Run along the wall, AWAY from whatever scared it.
        float away = Mathf.Sign(transform.position.x - threat.x);
        if (away == 0f) away = 1f;
        float x = Mathf.Clamp(transform.position.x + away * Random.Range(5f, 8f), minX, maxX);
        // If it's trapped at the end of the corridor, run the other way past you.
        if (Mathf.Abs(x - transform.position.x) < 1f) x = Mathf.Clamp(transform.position.x - away * 6f, minX, maxX);
        target = new Vector3(x, 0f, Mathf.Sign(transform.position.z == 0f ? 1f : transform.position.z) * wallZ);
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Scared by the player getting close, or by the flashlight shining on it.</summary>
    private bool IsScared(out Vector3 threat)
    {
        threat = Vector3.zero;
        PlayerController player = PlayerController.Instance;
        if (player == null) return false;
        threat = player.transform.position;

        Vector3 flat = transform.position - player.transform.position;
        flat.y = 0f;
        if (flat.magnitude < scareDistance) return true;

        if (torch != null && torch.IsOn)
        {
            Vector3 toRat = transform.position - torch.transform.position;
            if (toRat.magnitude < 9f && Vector3.Angle(torch.transform.forward, toRat) < 15f) return true;
        }
        return false;
    }

    /// <summary>Moves and turns towards the target. Returns true when it has arrived.</summary>
    private bool MoveTowardsTarget(float speed)
    {
        Vector3 to = target - transform.position;
        to.y = 0f;
        if (to.magnitude < 0.1f) return true;
        Quaternion look = Quaternion.LookRotation(to.normalized);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 720f * Time.deltaTime);
        transform.position += to.normalized * Mathf.Min(speed * Time.deltaTime, to.magnitude);
        return false;
    }

    /// <summary>Little body bob while running, and a swishing tail.</summary>
    private void AnimateBody()
    {
        float t = Time.time;
        if (body != null)
        {
            float bob = Mathf.Abs(Mathf.Sin(t * 30f)) * 0.012f * Mathf.Clamp01(currentSpeed);
            body.localPosition = bodyStart + Vector3.up * bob;
        }
        if (tailJoints != null)
        {
            float swish = 12f + currentSpeed * 10f;
            for (int i = 0; i < tailJoints.Length; i++)
            {
                if (tailJoints[i] == null) continue;
                tailJoints[i].localRotation = Quaternion.Euler(0f, Mathf.Sin(t * (4f + currentSpeed * 3f) - i * 0.8f) * swish, 0f);
            }
        }
    }

    private void Squeak(float volume)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayRatSqueak(transform.position, volume);
    }

    private float RandomWall()
    {
        return Random.value < 0.5f ? wallZ : -wallZ;
    }
}
