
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
