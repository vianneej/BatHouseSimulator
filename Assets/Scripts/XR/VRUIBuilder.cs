using UnityEngine;
using UnityEngine.UI;

// Small helpers for building world-space UI from code (no prefabs needed).
public static class VRUIBuilder
{
    private static Font font;

    public static Font DefaultFont
    {
        get
        {
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return font;
        }
    }

    // A world-space canvas `widthPx` x `heightPx`, where `metersPerPixel` sets its real size.
    public static Canvas CreateWorldCanvas(string name, Transform parent, float widthPx, float heightPx, float metersPerPixel)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(parent, false);

        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        var rect = (RectTransform)go.transform;
        rect.sizeDelta = new Vector2(widthPx, heightPx);
        rect.localScale = Vector3.one * metersPerPixel;

        go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f; // sharper text up close
        return canvas;
    }

    public static Image CreatePanel(Transform parent, Color color)
    {
        var go = new GameObject("Background", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static Text CreateText(Transform parent, string text, int size, TextAnchor anchor, Color color)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform);
        var label = go.GetComponent<Text>();
        label.font = DefaultFont;
        label.text = text;
        label.fontSize = size;
        label.alignment = anchor;
        label.color = color;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        return label;
    }

    // A button placed at (x, y) from the parent's top-left, in canvas pixels.
    public static Button CreateButton(Transform parent, string text, Vector2 topLeft, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject("Button " + text, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(topLeft.x, -topLeft.y);
        rect.sizeDelta = size;

        var image = go.GetComponent<Image>();
        image.color = Color.white;

        var button = go.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.16f, 0.18f, 0.24f, 0.95f);
        colors.highlightedColor = new Color(0.35f, 0.4f, 0.55f, 1f);
        colors.pressedColor = new Color(0.95f, 0.75f, 0.25f, 1f);
        colors.selectedColor = colors.normalColor;
        button.colors = colors;
        button.onClick.AddListener(onClick);

        CreateText(go.transform, text, 26, TextAnchor.MiddleCenter, Color.white);
        return button;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
