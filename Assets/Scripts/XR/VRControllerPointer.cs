using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR;

// One VR hand. Tracks the controller pose, draws a laser line, and sends
// hover / press / click to world-space UI (any Canvas with a VRWorldCanvasCollider).
// Reads the controller through the Input System, so the XR Device Simulator and a real headset both work.
[RequireComponent(typeof(LineRenderer))]
public class VRControllerPointer : MonoBehaviour
{
    public XRNode hand = XRNode.RightHand;

    [Tooltip("How far the laser reaches.")]
    public float maxDistance = 10f;
    [Tooltip("Laser length when it hits nothing.")]
    public float idleLength = 3f;
    [Tooltip("Physics layers the laser can hit. Hits on the player's own rig are ignored.")]
    public LayerMask hitLayers = ~0;

    public Color idleColor = new Color(1f, 1f, 1f, 0.6f);
    public Color hoverColor = new Color(1f, 0.85f, 0.2f, 1f);

    private LineRenderer line;
    private EventSystem eventSystem;
    private PointerEventData pointerData;
    private Selectable hovered;
    private Selectable pressed;
    private bool wasPressed;

    public static EventSystem EnsureEventSystem()
    {
        EventSystem existing = FindFirstObjectByType<EventSystem>();
        if (existing != null)
        {
            return existing;
        }

        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        return go.GetComponent<EventSystem>();
    }

    private void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.startWidth = 0.004f;
        line.endWidth = 0.004f;
        line.material = new Material(Shader.Find("Sprites/Default"));
        line.startColor = idleColor;
        line.endColor = idleColor;
        line.positionCount = 2;

        eventSystem = EnsureEventSystem();
        pointerData = new PointerEventData(eventSystem);
    }

    private void Update()
    {
        XRController controller = GetController();
        if (controller == null)
        {
            line.enabled = false;
            ClearHover();
            return;
        }

        line.enabled = true;

        // Controller poses are reported relative to the tracking origin, which is the rig.
        transform.localPosition = controller.devicePosition.ReadValue();
        transform.localRotation = controller.deviceRotation.ReadValue();

        Ray ray = new Ray(transform.position, transform.forward);
        bool hitUI = TryFindUIHit(ray, out RaycastHit hit, out VRWorldCanvasCollider canvasHit);

        float length = hitUI ? hit.distance : idleLength;
        line.SetPosition(0, ray.origin);
        line.SetPosition(1, ray.origin + ray.direction * length);

        Selectable target = hitUI ? FindSelectableAt(canvasHit.Canvas, hit.point) : null;
        UpdateHover(target);

        line.startColor = target != null ? hoverColor : idleColor;
        line.endColor = line.startColor;

        UpdateClick(controller);
    }

    private XRController GetController()
    {
        return hand == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
    }

    private bool TryFindUIHit(Ray ray, out RaycastHit uiHit, out VRWorldCanvasCollider canvasHit)
    {
        uiHit = default;
        canvasHit = null;

        RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance, hitLayers, QueryTriggerInteraction.Collide);
        if (hits.Length == 0)
        {
            return false;
        }

        // Use the nearest hit that is not part of this player's own body.
        RaycastHit nearest = default;
        float nearestDistance = float.MaxValue;
        bool found = false;
        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(transform.root))
            {
                continue;
            }
            if (h.distance < nearestDistance)
            {
                nearest = h;
                nearestDistance = h.distance;
                found = true;
            }
        }

        if (!found)
        {
            return false;
        }

        // Only the nearest surface counts, so walls and terrain block the laser from UI behind them.
        uiHit = nearest;
        canvasHit = nearest.collider.GetComponent<VRWorldCanvasCollider>();
        return canvasHit != null;
    }

    private static Selectable FindSelectableAt(Canvas canvas, Vector3 worldPoint)
    {
        Selectable best = null;
        // Later siblings draw on top, so the last match wins.
        foreach (Selectable s in canvas.GetComponentsInChildren<Selectable>(false))
        {
            if (!s.isActiveAndEnabled || !s.interactable)
            {
                continue;
            }

            RectTransform rt = s.transform as RectTransform;
            if (rt == null)
            {
                continue;
            }

            Vector3 local = rt.InverseTransformPoint(worldPoint);
            if (rt.rect.Contains(new Vector2(local.x, local.y)))
            {
                best = s;
            }
        }
        return best;
    }

    private void UpdateHover(Selectable target)
    {
        if (hovered == target)
        {
            return;
        }

        if (hovered != null)
        {
            Execute(hovered, ExecuteEvents.pointerExitHandler);
        }

        hovered = target;

        if (hovered != null)
        {
            Execute(hovered, ExecuteEvents.pointerEnterHandler);
        }
    }

    private void UpdateClick(XRController controller)
    {
        // Trigger pull counts as a press once it passes halfway.
        AxisControl trigger = controller.TryGetChildControl<AxisControl>("trigger");
        bool isPressed = trigger != null && trigger.ReadValue() > 0.5f;

        if (isPressed && !wasPressed && hovered != null)
        {
            pressed = hovered;
            Execute(pressed, ExecuteEvents.pointerDownHandler);
        }
        else if (!isPressed && wasPressed && pressed != null)
        {
            Execute(pressed, ExecuteEvents.pointerUpHandler);
            if (pressed == hovered)
            {
                Execute(pressed, ExecuteEvents.pointerClickHandler);
            }
            pressed = null;
        }

        wasPressed = isPressed;
    }

    private void ClearHover()
    {
        UpdateHover(null);
        pressed = null;
        wasPressed = false;
    }

    private void Execute<T>(Selectable target, ExecuteEvents.EventFunction<T> handler) where T : IEventSystemHandler
    {
        if (target == null)
        {
            return;
        }

        pointerData.pointerEnter = target.gameObject;
        ExecuteEvents.Execute(target.gameObject, pointerData, handler);
    }
}
