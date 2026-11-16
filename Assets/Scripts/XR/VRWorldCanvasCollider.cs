using UnityEngine;

// Put this on a World Space Canvas so VR controller lasers can hit it.
// It creates a flat BoxCollider matching the canvas rectangle.
[RequireComponent(typeof(Canvas))]
public class VRWorldCanvasCollider : MonoBehaviour
{
    [Tooltip("Thickness of the hit box along the canvas normal, in local units.")]
    public float thickness = 0.02f;

    public Canvas Canvas { get; private set; }

    private void Awake()
    {
        Canvas = GetComponent<Canvas>();
        if (Canvas.renderMode != RenderMode.WorldSpace)
        {
            Debug.LogWarning($"VRWorldCanvasCollider on '{name}' needs a World Space canvas for VR pointing.", this);
        }

        var rect = (RectTransform)transform;
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null)
        {
            box = gameObject.AddComponent<BoxCollider>();
        }

        box.center = new Vector3(rect.rect.center.x, rect.rect.center.y, 0f);
        box.size = new Vector3(rect.rect.width, rect.rect.height, thickness);
    }
}
