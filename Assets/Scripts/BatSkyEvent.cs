using System.Collections.Generic;
using UnityEngine;

// Bats pour out of the bat houses at a chosen time of day and spread outward until they fill the sky.
//
// How it works: this object is a particle system that emits from a cone pointing straight up.
// The script (1) moves the cone to a bat house exit, (2) turns the emission up and down with the
// in-game clock, and (3) slowly widens the cone, so the first bats leave in a narrow stream and
// later ones fan out across the sky.
//
// There is one bat house exit per BatFlock in the scene. If there is more than one, this script
// makes a copy of itself at each extra exit and splits the bats between them.
[RequireComponent(typeof(ParticleSystem))]
public class BatSkyEvent : MonoBehaviour
{
    [Tooltip("Found automatically if left empty.")]
    public SunsetController sunset;

    [Header("Where from")]
    [Tooltip("Where the bats pour out. Leave empty to use the spawn point of every BatFlock in the scene (the bat houses).")]
    public Transform[] spawnPoints;

    [Header("When (clock hours: 19.5 = 7:30 PM)")]
    public float startHour = 19.0f;
    public float endHour = 20.5f;
    [Tooltip("How many clock hours the bats take to ramp up at the start and down at the end.")]
    public float rampHours = 0.3f;

    [Header("How many")]
    [Tooltip("Bats per second at the peak, in total across all bat houses. About rate x Start Lifetime bats are in the sky at once.")]
    public float peakRate = 100f;

    [Header("How far they spread")]
    [Tooltip("Cone angle in degrees when the bats first appear. 0 = straight up, small = narrow stream.")]
    public float startAngle = 12f;
    [Tooltip("Cone angle by the end of the event. 70 spreads them down to about 20 degrees above the horizon.")]
    public float endAngle = 70f;

    private ParticleSystem ps;
    private Transform anchor;
    private int emitterCount = 1;
    private bool isClone;

    private void Awake()
    {
        ps = GetComponent<ParticleSystem>();
    }

    private void Start()
    {
        if (sunset == null) sunset = FindFirstObjectByType<SunsetController>();
        if (sunset == null)
        {
            Debug.LogWarning("BatSkyEvent: no SunsetController in the scene, so there's no clock to follow.", this);
            enabled = false;
            return;
        }

        if (!isClone)
        {
            SetUpEmitters();
        }

        SetRate(0f);
        if (!ps.isPlaying) ps.Play();
    }

    // The first emitter uses the first bat house; every other bat house gets a copy of this object.
    private void SetUpEmitters()
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            spawnPoints = FindBatHouseExits();
        }

        emitterCount = Mathf.Max(1, spawnPoints.Length);
        anchor = spawnPoints.Length > 0 ? spawnPoints[0] : null;

        for (int i = 1; i < spawnPoints.Length; i++)
        {
            GameObject copy = Instantiate(gameObject, transform.parent);
            copy.name = name + " (house " + (i + 1) + ")";

            BatSkyEvent other = copy.GetComponent<BatSkyEvent>();
            other.isClone = true;
            other.anchor = spawnPoints[i];
            other.emitterCount = emitterCount;
        }

        if (spawnPoints.Length == 0)
        {
            Debug.LogWarning("BatSkyEvent: no BatFlock spawn points found, so the bats stay where this object is.", this);
        }
    }

    private static Transform[] FindBatHouseExits()
    {
        var exits = new List<Transform>();
        foreach (BatFlock flock in FindObjectsByType<BatFlock>(FindObjectsSortMode.None))
        {
            Transform exit = flock.spawnPoint != null ? flock.spawnPoint : flock.transform;
            if (!exits.Contains(exit)) exits.Add(exit);
        }
        return exits.ToArray();
    }

    private void Update()
    {
        if (anchor != null)
        {
            transform.position = anchor.position;
        }

        float hour = sunset.CurrentClockHour;
        float rampUp = Mathf.InverseLerp(startHour, startHour + rampHours, hour);
        float rampDown = Mathf.InverseLerp(endHour, endHour - rampHours, hour);
        float strength = Mathf.SmoothStep(0f, 1f, Mathf.Min(rampUp, rampDown));
        SetRate(peakRate / emitterCount * strength);

        // The cone opens up as the event goes on, so the swarm spreads outward.
        float progress = Mathf.InverseLerp(startHour, endHour, hour);
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.angle = Mathf.Lerp(startAngle, endAngle, Mathf.SmoothStep(0f, 1f, progress));
    }

    private void SetRate(float perSecond)
    {
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = perSecond;
    }
}
