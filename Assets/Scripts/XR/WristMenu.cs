using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

// A small menu on the player's left wrist with one button per camera view.
// Point the right-hand laser at a button and pull the trigger to click it.
// The left controller's X button hides/shows the menu.
public class WristMenu : MonoBehaviour
{
    [Tooltip("Optional. Found automatically if left empty.")]
    public VRPlayerRig rig;
    [Tooltip("Optional. Found automatically if left empty.")]
    public CameraSwitcher cameraSwitcher;

    [Header("Placement on the left controller")]
    public Vector3 localPosition = new Vector3(0f, 0.05f, -0.06f);
    [Tooltip("Tilts the menu toward your face. Raise X if it looks too flat, lower it if too upright.")]
    public Vector3 localEulerAngles = new Vector3(50f, 0f, 0f);
    [Tooltip("Real size of one canvas pixel in meters. 0.0004 makes the menu about 13 cm wide.")]
    public float metersPerPixel = 0.0004f;

    public bool startVisible = true;

    [Tooltip("Optional. Found automatically if left empty. Adds a night-cycle speed row to the menu.")]
    public SunsetController sunset;

    private Canvas canvas;
    private Text speedLabel;
    private readonly List<Button> viewButtons = new List<Button>();
    private Color normalColor;
    private bool menuButtonWasDown;

    private void Start()
    {
        if (rig == null) rig = FindFirstObjectByType<VRPlayerRig>();
        if (cameraSwitcher == null) cameraSwitcher = FindFirstObjectByType<CameraSwitcher>();
        if (sunset == null) sunset = FindFirstObjectByType<SunsetController>();

        if (rig == null || rig.LeftPointer == null)
        {
            Debug.LogWarning("WristMenu: no VRPlayerRig found, so there's no wrist to attach to.", this);
            enabled = false;
            return;
        }

        Build();
        canvas.gameObject.SetActive(startVisible);

        if (cameraSwitcher != null)
        {
            cameraSwitcher.ViewChanged += Highlight;
            Highlight(cameraSwitcher.CurrentView);
        }
    }

    private void OnDestroy()
    {
        if (cameraSwitcher != null) cameraSwitcher.ViewChanged -= Highlight;
        if (sunset != null) sunset.CycleSpeedChanged -= ShowSpeed;
    }

    private void Update()
    {
        // X on the left controller toggles the menu.
        bool down = XRInputReader.GetButton(XRNode.LeftHand, XRInputReader.Button.Primary);
        if (down && !menuButtonWasDown && canvas != null)
        {
            canvas.gameObject.SetActive(!canvas.gameObject.activeSelf);
        }
        menuButtonWasDown = down;

        // No point drawing it without a headset (there's no hand to hold it).
        if (canvas != null)
        {
            canvas.enabled = rig.IsHeadTracked;
        }
    }

    private void Build()
    {
        int views = cameraSwitcher != null ? cameraSwitcher.ViewCount : 0;
        const float width = 320f;
        const float pad = 12f;
        const float titleHeight = 44f;
        const float buttonHeight = 60f;
        // Extra room for the "Night speed" heading and its row of buttons.
        float speedSection = sunset != null ? titleHeight + buttonHeight + pad * 2f : 0f;
        float height = titleHeight + pad + Mathf.Max(1, views) * (buttonHeight + pad) + speedSection;

        canvas = VRUIBuilder.CreateWorldCanvas("Wrist Menu", rig.LeftPointer.transform, width, height, metersPerPixel);
        canvas.transform.localPosition = localPosition;
        canvas.transform.localEulerAngles = localEulerAngles;

        VRUIBuilder.CreatePanel(canvas.transform, new Color(0.05f, 0.06f, 0.09f, 0.85f));

        Text title = VRUIBuilder.CreateText(canvas.transform, "Views", 28, TextAnchor.UpperCenter, new Color(1f, 0.85f, 0.4f));
        ((RectTransform)title.transform).offsetMax = new Vector2(0f, -8f);

        if (views == 0)
        {
            VRUIBuilder.CreateText(canvas.transform, "No CameraSwitcher in scene", 22, TextAnchor.MiddleCenter, Color.white);
        }

        for (int i = 0; i < views; i++)
        {
            int index = i; // captured by the click handler
            Button button = VRUIBuilder.CreateButton(
                canvas.transform,
                cameraSwitcher.ViewName(i),
                new Vector2(pad, titleHeight + pad + i * (buttonHeight + pad)),
                new Vector2(width - pad * 2f, buttonHeight),
                () => cameraSwitcher.SetView(index));
            viewButtons.Add(button);
        }
        if (viewButtons.Count > 0)
        {
            normalColor = viewButtons[0].colors.normalColor;
        }

        if (sunset != null)
        {
            // "Night speed" heading, then [ - ]  1x  [ + ] on one row.
            float top = titleHeight + pad + Mathf.Max(1, views) * (buttonHeight + pad);
            Text heading = VRUIBuilder.CreateText(canvas.transform, "Night speed", 24, TextAnchor.UpperCenter, new Color(1f, 0.85f, 0.4f));
            RectTransform headingRect = (RectTransform)heading.transform;
            headingRect.offsetMax = new Vector2(0f, -top);

            float rowTop = top + titleHeight - 8f;
            float small = 80f;
            float labelWidth = width - pad * 2f - small * 2f - 16f;

            VRUIBuilder.CreateButton(canvas.transform, "-", new Vector2(pad, rowTop), new Vector2(small, buttonHeight),
                () => sunset.StepCycleSpeed(-1));

            // The label sits between the two buttons.
            var labelHolder = new GameObject("Speed Label", typeof(RectTransform));
            labelHolder.transform.SetParent(canvas.transform, false);
            var labelRect = (RectTransform)labelHolder.transform;
            labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 1f);
            labelRect.pivot = new Vector2(0f, 1f);
            labelRect.anchoredPosition = new Vector2(pad + small + 8f, -rowTop);
            labelRect.sizeDelta = new Vector2(labelWidth, buttonHeight);
            speedLabel = VRUIBuilder.CreateText(labelHolder.transform, "", 30, TextAnchor.MiddleCenter, Color.white);

            VRUIBuilder.CreateButton(canvas.transform, "+", new Vector2(width - pad - small, rowTop), new Vector2(small, buttonHeight),
                () => sunset.StepCycleSpeed(1));

            sunset.CycleSpeedChanged += ShowSpeed;
            ShowSpeed(sunset.cycleSpeed);
        }

        // Added last: it sizes its hit box from the canvas rectangle, so the laser can click it.
        canvas.gameObject.AddComponent<VRWorldCanvasCollider>();
    }

    private void ShowSpeed(float speed)
    {
        if (speedLabel != null)
        {
            speedLabel.text = speed.ToString("0.##") + "x";
        }
    }

    private void Highlight(int current)
    {
        for (int i = 0; i < viewButtons.Count; i++)
        {
            ColorBlock colors = viewButtons[i].colors;
            colors.normalColor = i == current ? new Color(0.85f, 0.6f, 0.15f, 1f) : normalColor;
            colors.selectedColor = colors.normalColor;
            viewButtons[i].colors = colors;
        }
    }
}
