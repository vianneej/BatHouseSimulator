
using UnityEngine;

public class SunsetController : MonoBehaviour
{
    [Header("Sun")]
    public Light sun;

    [Header("Timing")]
    public float startDelay = 15f;
    public float sunsetDuration = 120f;

    [Header("Sunset Colors")]
    public Color dayColor = new Color(1f, 0.95f, 0.8f);
    public Color sunsetColor = new Color(1f, 0.45f, 0.2f);
    public Color nightColor = new Color(0.2f, 0.25f, 0.45f);

    [Header("Lighting")]
    public float dayIntensity = 1f;
    public float nightIntensity = 0.05f;

    [Header("Ambient Lighting")]
    public Color dayAmbientColor = new Color(0.65f, 0.7f, 0.8f);
    public Color nightAmbientColor = new Color(0.08f, 0.1f, 0.2f);

    [Header("Skybox")]
    public Material sunsetSkybox;

    public Color daySkyColor = new Color(0.5f, 0.65f, 1f);
    public Color sunsetSkyColor = new Color(1f, 0.4f, 0.2f);
    public Color nightSkyColor = new Color(0.05f, 0.08f, 0.2f);

    public float dayExposure = 1.3f;
    public float nightExposure = 0.25f;

    [Header("Reflections")]
    [Tooltip("Reflections come from the daytime sky and don't update on their own, so shiny " +
             "surfaces stay bright at night unless this fades them out.")]
    public float dayReflectionIntensity = 1f;
    public float nightReflectionIntensity = 0.05f;

    [Header("Distance Fog")]
    [Tooltip("Fades far-away trees and terrain into the fog color, so distant things look hazy by day and dark at night.")]
    public bool useFog = true;
    public Color dayFogColor = new Color(0.62f, 0.68f, 0.75f);
    public Color sunsetFogColor = new Color(0.55f, 0.38f, 0.32f);
    public Color nightFogColor = new Color(0.025f, 0.03f, 0.06f);
    [Tooltip("Higher = thicker fog. 0.0025 leaves things ~65% visible at 250 m.")]
    public float dayFogDensity = 0.0025f;
    [Tooltip("Thicker at night so the treeline sinks into darkness past ~150 m.")]
    public float nightFogDensity = 0.006f;

    [Header("Clock (shown by TimeOfDayDisplay)")]
    [Tooltip("Clock time when the scene starts, in hours. 17.5 = 5:30 PM.")]
    public float startClockHour = 17.5f;
    [Tooltip("Clock time when the sunset finishes, in hours. 21 = 9:00 PM.")]
    public float endClockHour = 21f;

    // Current in-game time in hours (e.g. 18.75 = 6:45 PM). The clock runs from the start of the
    // scene to the end of the sunset, then stops at endClockHour.
    public float CurrentClockHour
    {
        get
        {
            float total = startDelay + Mathf.Max(0.01f, sunsetDuration);
            return Mathf.Lerp(startClockHour, endClockHour, Mathf.Clamp01(elapsedTime / total));
        }
    }

    private float elapsedTime = 0f;
    private Quaternion startingRotation;
    private Quaternion endingRotation;

    void Start()
    {
        if (sun == null)
        {
            Debug.LogError("SunsetController: No Directional Light assigned!");
            enabled = false;
            return;
        }

        startingRotation = sun.transform.rotation;
        endingRotation = startingRotation * Quaternion.Euler(100f, 0f, 0f);

        sun.color = dayColor;
        sun.intensity = dayIntensity;

        RenderSettings.ambientMode =
            UnityEngine.Rendering.AmbientMode.Flat;

        RenderSettings.ambientLight = dayAmbientColor;
        RenderSettings.reflectionIntensity = dayReflectionIntensity;

        RenderSettings.fog = useFog;
        if (useFog)
        {
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = dayFogColor;
            RenderSettings.fogDensity = dayFogDensity;
        }

        // Initialize the skybox.
        if (sunsetSkybox != null)
        {
            // Work on a copy so playing the sunset doesn't overwrite SunsetSkyBox.mat on disk.
            sunsetSkybox = new Material(sunsetSkybox);
            RenderSettings.skybox = sunsetSkybox;

            sunsetSkybox.SetColor("_SkyTint", daySkyColor);
            sunsetSkybox.SetFloat("_Exposure", dayExposure);
        }
    }

    void Update()
    {
        elapsedTime += Time.deltaTime;

        // Wait before starting the sunset.
        if (elapsedTime < startDelay)
        {
            return;
        }

        float sunsetTime = elapsedTime - startDelay;

        float progress = Mathf.Clamp01(
            sunsetTime / Mathf.Max(0.01f, sunsetDuration)
        );

        // Smooth the transition.
        float smoothProgress = Mathf.SmoothStep(0f, 1f, progress);

        // Gradually rotate the sun.
        sun.transform.rotation = Quaternion.Slerp(
            startingRotation,
            endingRotation,
            smoothProgress
        );

        // Transition sunlight colors.
        if (smoothProgress < 0.5f)
        {
            float colorProgress = smoothProgress * 2f;

            sun.color = Color.Lerp(
                dayColor,
                sunsetColor,
                colorProgress
            );
        }
        else
        {
            float colorProgress = (smoothProgress - 0.5f) * 2f;

            sun.color = Color.Lerp(
                sunsetColor,
                nightColor,
                colorProgress
            );
        }

        // Gradually dim the sunlight.
        sun.intensity = Mathf.Lerp(
            dayIntensity,
            nightIntensity,
            smoothProgress
        );

        // Gradually darken ambient lighting.
        RenderSettings.ambientLight = Color.Lerp(
            dayAmbientColor,
            nightAmbientColor,
            smoothProgress
        );

        // Fog: day haze -> warm sunset haze -> dark night, getting thicker as it gets dark.
        if (useFog)
        {
            RenderSettings.fogColor = smoothProgress < 0.5f
                ? Color.Lerp(dayFogColor, sunsetFogColor, smoothProgress * 2f)
                : Color.Lerp(sunsetFogColor, nightFogColor, (smoothProgress - 0.5f) * 2f);
            RenderSettings.fogDensity = Mathf.Lerp(dayFogDensity, nightFogDensity, smoothProgress);
        }

        // Fade out reflections of the (daytime) sky so shiny materials go dark too.
        RenderSettings.reflectionIntensity = Mathf.Lerp(
            dayReflectionIntensity,
            nightReflectionIntensity,
            smoothProgress
        );

        // Gradually change skybox colors and brightness.
        if (sunsetSkybox != null)
        {
            Color currentSkyColor;

            if (smoothProgress < 0.5f)
            {
                currentSkyColor = Color.Lerp(
                    daySkyColor,
                    sunsetSkyColor,
                    smoothProgress * 2f
                );
            }
            else
            {
                currentSkyColor = Color.Lerp(
                    sunsetSkyColor,
                    nightSkyColor,
                    (smoothProgress - 0.5f) * 2f
                );
            }

            sunsetSkybox.SetColor("_SkyTint", currentSkyColor);

            sunsetSkybox.SetFloat(
                "_Exposure",
                Mathf.Lerp(
                    dayExposure,
                    nightExposure,
                    smoothProgress
                )
            );
        }
    }
}
