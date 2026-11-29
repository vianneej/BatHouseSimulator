using System.Collections.Generic;
using UnityEngine;

// Makes the scene's spotlights follow the time of day: full brightness in daylight, dimmed at night but
// never fully off. It follows the sun's own brightness (set by SunsetController), so the spotlights fade
// in step with the sunset and respect the night-cycle speed.
//
// You don't need to add this to the scene: it creates itself when the scene starts (see Create below).
// To change the settings, add it to any GameObject yourself and tick them in the Inspector; the automatic
// one is skipped when one already exists.
[DefaultExecutionOrder(100)]
public class NightLightDimmer : MonoBehaviour
{
    [Tooltip("Brightness at full night, as a fraction of each light's own Intensity. 0.2 = 20% - dim, never off.")]
    [Range(0.02f, 1f)] public float nightFactor = 0.2f;

    [Tooltip("Dim spotlights. Turn off to leave them alone.")]
    public bool includeSpotLights = true;

    [Tooltip("Also dim point lights (lanterns, lamps).")]
    public bool includePointLights = false;

    [Tooltip("Optional: dim exactly these lights instead of searching the scene.")]
    public Light[] specificLights;

    [Tooltip("How often (seconds) to look for lights added after the scene started.")]
    public float rescanInterval = 2f;

    private SunsetController sunset;
    private readonly Dictionary<Light, float> baseIntensity = new Dictionary<Light, float>();
    private readonly List<Light> dead = new List<Light>();
    private float nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (FindFirstObjectByType<NightLightDimmer>() != null) return;
        if (FindFirstObjectByType<SunsetController>() == null) return;
        new GameObject("Night Light Dimmer").AddComponent<NightLightDimmer>();
    }

    void Start()
    {
        sunset = FindFirstObjectByType<SunsetController>();
        Scan();
    }

    void Update()
    {
        if (sunset == null || sunset.sun == null) return;

        if (Time.unscaledTime >= nextScan) Scan();

        // 1 in daylight, 0 at night, using the same values the sun is faded between.
        float day = Mathf.InverseLerp(sunset.nightIntensity, sunset.dayIntensity, sunset.sun.intensity);
        float factor = Mathf.Lerp(nightFactor, 1f, day);

        dead.Clear();
        foreach (var pair in baseIntensity)
        {
            if (pair.Key == null) { dead.Add(pair.Key); continue; }
            pair.Key.intensity = pair.Value * factor;
        }
        foreach (var l in dead) baseIntensity.Remove(l);
    }

    private void Scan()
    {
        nextScan = Time.unscaledTime + Mathf.Max(0.5f, rescanInterval);

        if (specificLights != null && specificLights.Length > 0)
        {
            foreach (var l in specificLights) Register(l);
            return;
        }

        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l == (sunset != null ? sunset.sun : null)) continue;
            if ((l.type == LightType.Spot && includeSpotLights) ||
                (l.type == LightType.Point && includePointLights))
            {
                Register(l);
            }
        }
    }

    private void Register(Light l)
    {
        // Remember the intensity you set in the Inspector; that is the "full brightness" we scale from.
        if (l != null && !baseIntensity.ContainsKey(l)) baseIntensity[l] = l.intensity;
    }
}
