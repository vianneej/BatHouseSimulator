using System.Collections.Generic;
using UnityEngine;

public class BatFlock : MonoBehaviour
{
    [Header("Setup")]
    public GameObject batPrefab;
    public Transform spawnPoint;
    public Transform flightCenter;

    [Range(1, 80)]
    public int batCount = 40;

    public float spawnInterval = 0.5f;
    public bool continuousSpawning = true;

    [Header("Flight path")]
    public float radius = 12f;
    public float verticalVariation = 2f;
    public float pathSpeed = 0.22f;
    public Vector2 speedRange = new Vector2(3f, 5f);
    public float steering = 2.5f;

    [Header("Flocking")]
    public float neighborDistance = 5f;
    public float separationDistance = 1.2f;
    public float cohesionWeight = 0.35f;
    public float alignmentWeight = 0.6f;
    public float separationWeight = 1.8f;

    [Header("Model")]
    // Adjust if the model flies sideways or backwards.
    public Vector3 modelRotationOffset;

    // Multiplies the prefab's existing scale.
    public Vector2 sizeVariation = new Vector2(0.2f, 0.4f);

    class Bird
    {
        public Transform root;
        public Transform model;
        public Vector3 velocity;
        public float speed;
        public float phase;
        public float lane;
        public float bank;
    }

    readonly List<Bird> birds = new List<Bird>();

    Vector3[] nextVelocities;
    float nextSpawn;
    float clock;
    Vector3 center;
    int recycleIndex;
    int populationLimit;

    void Start()
    {
        if (batPrefab == null)
        {
            Debug.LogError("BatFlock: Assign the bat prefab.", this);
            enabled = false;
            return;
        }

        // Set the population before entering Play mode.
        populationLimit = Mathf.Clamp(batCount, 1, 80);
        nextVelocities = new Vector3[populationLimit];
        nextSpawn = 0f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        clock += dt;

        center = flightCenter != null
            ? flightCenter.position
            : transform.position;

        // Fill the flock, then reuse existing bats for continued spawning.
        if (clock >= nextSpawn)
        {
            if (birds.Count < populationLimit)
            {
                SpawnBat();
            }
            else if (continuousSpawning && birds.Count > 0)
            {
                RecycleBat(birds[recycleIndex]);
                recycleIndex = (recycleIndex + 1) % birds.Count;
            }

            nextSpawn = clock + Mathf.Max(0.02f, spawnInterval);
        }

        // Calculate everyone's steering before moving anyone.
        for (int i = 0; i < birds.Count; i++)
        {
            Bird bird = birds[i];
            Vector3 position = bird.root.position;

            Vector3 cohesion = Vector3.zero;
            Vector3 alignment = Vector3.zero;
            Vector3 separation = Vector3.zero;
            int neighbors = 0;

            for (int j = 0; j < birds.Count; j++)
            {
                if (i == j)
                    continue;

                Vector3 away = position - birds[j].root.position;
                float distance = away.magnitude;

                // Cohesion: stay near nearby bats.
                // Alignment: follow their general direction.
                if (distance < neighborDistance)
                {
                    cohesion += birds[j].root.position;
                    alignment += birds[j].velocity.normalized;
                    neighbors++;
                }

                // Separation: avoid crowding nearby bats.
                if (distance < separationDistance)
                {
                    separation += away /
                        Mathf.Max(distance * distance, 0.01f);
                }
            }

            // Moving destination with individual lanes and phases.
            float angle = clock * pathSpeed + bird.phase;
            float flightRadius = Mathf.Max(2f, radius + bird.lane);

            Vector3 target = center + new Vector3(
                Mathf.Cos(angle) * flightRadius,
                Mathf.Sin(angle * 2f + bird.phase) * verticalVariation,
                Mathf.Sin(angle) * flightRadius * 0.65f
            );

            Vector3 desired = (target - position).normalized;

            if (neighbors > 0)
            {
                cohesion = (cohesion / neighbors - position).normalized;
                alignment = (alignment / neighbors).normalized;

                desired += cohesion * cohesionWeight;
                desired += alignment * alignmentWeight;
            }

            desired += Vector3.ClampMagnitude(separation, 2f)
                * separationWeight;

            // Smooth individual deviations.
            desired += new Vector3(
                Mathf.Sin(clock * 1.3f + bird.phase),
                Mathf.Sin(clock * 1.7f + bird.phase * 3f),
                Mathf.Cos(clock * 1.1f + bird.phase)
            ) * 0.12f;

            if (desired.sqrMagnitude < 0.001f)
                desired = bird.velocity.normalized;

            nextVelocities[i] = Vector3.Lerp(
                bird.velocity,
                desired.normalized * bird.speed,
                1f - Mathf.Exp(-Mathf.Max(0f, steering) * dt)
            );
        }

        // Move and bank each bat.
        for (int i = 0; i < birds.Count; i++)
        {
            Bird bird = birds[i];
            Vector3 oldDirection = bird.velocity.normalized;

            bird.velocity = nextVelocities[i];
            bird.root.position += bird.velocity * dt;

            if (bird.velocity.sqrMagnitude < 0.001f)
                continue;

            Vector3 direction = bird.velocity.normalized;

            float turn = Vector3.Dot(
                Vector3.Cross(oldDirection, direction),
                Vector3.up
            );

            float targetBank = Mathf.Clamp(
                -turn / Mathf.Max(dt, 0.001f) * 18f,
                -30f,
                30f
            );

            bird.bank = Mathf.Lerp(
                bird.bank,
                targetBank,
                1f - Mathf.Exp(-5f * dt)
            );

            bird.root.rotation = Quaternion.LookRotation(direction);

            bird.model.localRotation =
                Quaternion.AngleAxis(bird.bank, Vector3.forward)
                * Quaternion.Euler(modelRotationOffset);
        }
    }

    void SpawnBat()
    {
        Transform exit = spawnPoint != null
            ? spawnPoint
            : transform;

        GameObject root = new GameObject(
            "Flock Bat " + (birds.Count + 1)
        );

        root.transform.SetParent(transform, true);
        root.transform.position =
            exit.position + Random.insideUnitSphere * 0.35f;
        root.transform.rotation = Quaternion.LookRotation(exit.forward);

        GameObject model = Instantiate(batPrefab, root.transform);

        // Ignore the prefab's old scene position.
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation =
            Quaternion.Euler(modelRotationOffset);

        model.transform.localScale *= Random.Range(
            sizeVariation.x,
            sizeVariation.y
        );

        // Disable imported cameras, lights, and audio listeners.
        foreach (Camera camera in
            model.GetComponentsInChildren<Camera>(true))
        {
            camera.enabled = false;
        }

        foreach (Light light in
            model.GetComponentsInChildren<Light>(true))
        {
            light.enabled = false;
        }

        foreach (AudioListener listener in
            model.GetComponentsInChildren<AudioListener>(true))
        {
            listener.enabled = false;
        }

        float speed = Random.Range(speedRange.x, speedRange.y);

        Animator animator = model.GetComponentInChildren<Animator>();

        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.speed = Random.Range(0.85f, 1.25f);
            animator.Update(0f);

            if (animator.runtimeAnimatorController != null &&
                animator.layerCount > 0)
            {
                animator.Play(0, 0, Random.value);
            }
        }

        birds.Add(new Bird
        {
            root = root.transform,
            model = model.transform,
            velocity = exit.forward * speed,
            speed = speed,
            phase = Random.Range(-0.4f, 0.4f),
            lane = Random.Range(-2f, 2f),
            bank = 0f
        });
    }

    void RecycleBat(Bird bird)
    {
        Transform exit = spawnPoint != null
            ? spawnPoint
            : transform;

        // Reuse the oldest bat instead of creating unlimited models.
        bird.root.position =
            exit.position + Random.insideUnitSphere * 0.35f;

        bird.speed = Random.Range(speedRange.x, speedRange.y);
        bird.velocity = exit.forward * bird.speed;
        bird.phase = Random.Range(-0.4f, 0.4f);
        bird.lane = Random.Range(-2f, 2f);
        bird.bank = 0f;

        bird.root.rotation = Quaternion.LookRotation(exit.forward);

        bird.model.localRotation =
            Quaternion.Euler(modelRotationOffset);
    }

    void OnDrawGizmosSelected()
    {
        Vector3 point = flightCenter != null
            ? flightCenter.position
            : transform.position;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(point, radius);

        if (spawnPoint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(spawnPoint.position, 0.35f);
            Gizmos.DrawRay(
                spawnPoint.position,
                spawnPoint.forward * 3f
            );
        }
    }
}