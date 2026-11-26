using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

// Shows the in-game time of day (from SunsetController) in the bottom-right of the player's view.
// In VR it floats in front of the headset camera; on desktop it sits in the screen corner.
public class TimeOfDayDisplay : MonoBehaviour
{
    [Tooltip("Optional. Found automatically if left empty.")]
    public SunsetController sunset;
    [Tooltip("Optional. Found automatically if left empty.")]
    public VRPlayerRig rig;

    [Header("VR placement (relative to the head camera)")]
    [Tooltip("Right, down, forward in meters. Too far to the edge gets blurry in a headset.")]
    public Vector3 vrOffset = new Vector3(0.2f, -0.17f, 0.6f);
    public float vrMetersPerPixel = 0.0005f;

    public bool use24HourClock = false;

    private Text vrText;
    private Text screenText;
    private Canvas vrCanvas;
    private Canvas screenCanvas;

    private void Start()
    {
        if (sunset == null) sunset = FindFirstObjectByType<SunsetController>();
        if (rig == null) rig = FindFirstObjectByType<VRPlayerRig>();

        if (sunset == null)
        {
            Debug.LogWarning("TimeOfDayDisplay: no SunsetController in the scene.", this);
            enabled = false;
            return;
        }

        BuildScreenDisplay();
        Camera head = rig != null ? rig.HeadCamera : Camera.main;
        if (head != null)
        {
            BuildVRDisplay(head.transform);
        }
    }

    private void Update()
    {
        string text = Format(sunset.CurrentClockHour);
        if (!Mathf.Approximately(sunset.cycleSpeed, 1f))
        {
            text += "  x" + sunset.cycleSpeed.ToString("0.##");
        }
        bool vr = XRSettings.isDeviceActive && (rig == null || rig.IsHeadTracked);

        if (vrText != null)
        {
            vrText.text = text;
        }
        if (vrCanvas != null)
        {
            vrCanvas.enabled = vr;
        }
        if (screenText != null)
        {
            screenText.text = text;
        }
        if (screenCanvas != null)
        {
            screenCanvas.enabled = !vr;
        }
    }

    private string Format(float hours)
    {
        int totalMinutes = Mathf.FloorToInt(hours * 60f) % (24 * 60);
        int h = totalMinutes / 60;
        int m = totalMinutes % 60;
        if (use24HourClock)
        {
            return $"{h:00}:{m:00}";
        }
        int h12 = h % 12 == 0 ? 12 : h % 12;
        return $"{h12}:{m:00} {(h < 12 ? "AM" : "PM")}";
    }

    private void BuildVRDisplay(Transform head)
    {
        Canvas canvas = VRUIBuilder.CreateWorldCanvas("Time Of Day (VR)", head, 300f, 70f, vrMetersPerPixel);
        vrCanvas = canvas;
        canvas.transform.localPosition = vrOffset;
        canvas.transform.localRotation = Quaternion.identity;
        canvas.sortingOrder = 100;

        VRUIBuilder.CreatePanel(canvas.transform, new Color(0f, 0f, 0f, 0.45f));
        vrText = VRUIBuilder.CreateText(canvas.transform, "", 34, TextAnchor.MiddleCenter, Color.white);
    }

    private void BuildScreenDisplay()
    {
        var go = new GameObject("Time Of Day (Screen)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        screenCanvas = canvas;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        // Small dark box anchored to the bottom-right corner.
        var box = new GameObject("Box", typeof(RectTransform));
        box.transform.SetParent(go.transform, false);
        var rect = (RectTransform)box.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-24f, 24f);
        rect.sizeDelta = new Vector2(280f, 64f);

        VRUIBuilder.CreatePanel(box.transform, new Color(0f, 0f, 0f, 0.45f));
        screenText = VRUIBuilder.CreateText(box.transform, "", 32, TextAnchor.MiddleCenter, Color.white);
    }
}
