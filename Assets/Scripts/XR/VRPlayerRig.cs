using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

// Moves the player through the scene in VR. The head camera (set by the headset)
// is parented under this rig, the rig is moved by the left thumbstick and turned by
// the right thumbstick, and two VRControllerPointer children are created for the hands.
[RequireComponent(typeof(CharacterController))]
public class VRPlayerRig : MonoBehaviour
{
    [Header("Head")]
    [Tooltip("Camera driven by the headset. Leave empty to use Camera.main.")]
    public Camera headCamera;

    [Header("Body")]
    [Tooltip("Height of the player capsule used for collisions.")]
    public float playerHeight = 1.8f;
    public float playerRadius = 0.3f;
    [Tooltip("Head height used when no headset is connected. A headset overrides this.")]
    public float eyeHeight = 1.6f;
    [Tooltip("On start, move the rig down onto the ground below it.")]
    public bool snapToGroundOnStart = true;

    [Header("Walking (left thumbstick)")]
    public float walkSpeed = 2.0f;
    public float gravity = -9.81f;

    [Header("Turning (right thumbstick)")]
    public bool snapTurn = true;
    [Tooltip("Degrees per snap turn.")]
    public float snapTurnAngle = 45f;
    [Tooltip("Degrees per second when snap turn is off.")]
    public float continuousTurnSpeed = 90f;

    [Header("Input")]
    [Range(0f, 0.5f)] public float stickDeadzone = 0.15f;

    public Camera HeadCamera => headCamera;

    public VRControllerPointer LeftPointer { get; private set; }
    public VRControllerPointer RightPointer { get; private set; }

    private CharacterController controller;
    private float verticalVelocity;
    private bool snapArmed = true;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.height = playerHeight;
        controller.radius = playerRadius;
        controller.center = new Vector3(0f, playerHeight * 0.5f, 0f);

        if (headCamera == null)
        {
            headCamera = Camera.main;
        }

        if (headCamera != null)
        {
            // Parent the camera under the rig so the rig moves the viewer.
            // Tracked head pose is applied relative to this local origin.
            headCamera.transform.SetParent(transform, false);
            headCamera.transform.localPosition = new Vector3(0f, eyeHeight, 0f);
            headCamera.transform.localRotation = Quaternion.identity;
        }
        else
        {
            Debug.LogWarning("VRPlayerRig: no head camera found. Assign one or tag a camera MainCamera.");
        }

        VRControllerPointer.EnsureEventSystem();

        LeftPointer = CreatePointer("Left Controller", XRNode.LeftHand);
        RightPointer = CreatePointer("Right Controller", XRNode.RightHand);
    }

    private void Start()
    {
        if (snapToGroundOnStart)
        {
            SnapToGround();
        }
    }

    // Moves the rig straight down onto the first ground surface below it.
    // Skips the rig's own colliders so the capsule doesn't count as ground.
    public void SnapToGround()
    {
        Vector3 origin = transform.position + Vector3.up * 100f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore);

        float bestDistance = float.MaxValue;
        bool found = false;
        float groundY = 0f;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }
            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                groundY = hit.point.y;
                found = true;
            }
        }

        if (found)
        {
            transform.position = new Vector3(transform.position.x, groundY, transform.position.z);
        }
        else
        {
            Debug.LogWarning("VRPlayerRig: no ground found below the rig to snap to.");
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        Vector2 moveInput = ReadStick(XRNode.LeftHand);
        Vector2 turnInput = ReadStick(XRNode.RightHand);

        Turn(turnInput, dt);
        Walk(moveInput, dt);
        ApplySimulatedHeadPose();
    }

    // With no XR display running (stereoEnabled is false), the camera isn't driven by a headset.
    // Copy the XR Device Simulator's head pose onto it so the view follows the simulated head.
    // On a real headset stereoEnabled is true and the XR plugin drives the camera itself.
    private void ApplySimulatedHeadPose()
    {
        if (headCamera == null || headCamera.stereoEnabled)
        {
            return;
        }

        XRHMD hmd = InputSystem.GetDevice<XRHMD>();
        if (hmd == null)
        {
            return;
        }

        // The simulator's head starts at floor level, so lift it to eye height.
        headCamera.transform.localPosition = hmd.centerEyePosition.ReadValue() + Vector3.up * eyeHeight;
        headCamera.transform.localRotation = hmd.centerEyeRotation.ReadValue();
    }

    // Public so other input sources (for example DesktopTestInput) can drive the rig.
    // Walk: input.x = strafe right/left, input.y = forward/back, each in -1..1.
    public void Walk(Vector2 input, float dt)
    {
        UpdateWalking(input, dt);
    }

    // Turn: input.x = turn right/left, in -1..1. Snap or smooth depends on snapTurn.
    public void Turn(Vector2 input, float dt)
    {
        UpdateTurning(input, dt);
    }

    // Immediate yaw change in degrees, for mouse look on desktop.
    public void RotateYaw(float degrees)
    {
        RotateAroundHead(degrees);
    }

    private VRControllerPointer CreatePointer(string objectName, XRNode hand)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(transform, false);
        var pointer = go.AddComponent<VRControllerPointer>();
        pointer.hand = hand;
        return pointer;
    }

    private void UpdateWalking(Vector2 input, float dt)
    {
        // Walk in the direction the player is looking, flattened onto the floor.
        Vector3 forward = headCamera != null ? headCamera.transform.forward : transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = transform.forward;
            forward.y = 0f;
        }
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        Vector3 horizontal = (forward * input.y + right * input.x) * walkSpeed;

        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f; // keeps the controller pressed to the ground
        }
        else
        {
            verticalVelocity += gravity * dt;
        }

        Vector3 velocity = horizontal + Vector3.up * verticalVelocity;
        controller.Move(velocity * dt);
    }

    private void UpdateTurning(Vector2 input, float dt)
    {
        if (!snapTurn)
        {
            if (Mathf.Abs(input.x) > 0f)
            {
                RotateAroundHead(input.x * continuousTurnSpeed * dt);
            }
            return;
        }

        // Snap turn: one step per flick. The stick must return near center before the next step.
        if (Mathf.Abs(input.x) < 0.2f)
        {
            snapArmed = true;
        }
        else if (snapArmed && Mathf.Abs(input.x) > 0.7f)
        {
            RotateAroundHead(Mathf.Sign(input.x) * snapTurnAngle);
            snapArmed = false;
        }
    }

    private void RotateAroundHead(float degrees)
    {
        Vector3 pivot = headCamera != null ? headCamera.transform.position : transform.position;
        transform.RotateAround(pivot, Vector3.up, degrees);
    }

    private Vector2 ReadStick(XRNode node)
    {
        // Read through the Input System so the XR Device Simulator and a real headset both work.
        XRController controller = node == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
        if (controller == null)
        {
            return Vector2.zero;
        }

        Vector2Control stick = controller.TryGetChildControl<Vector2Control>("primary2DAxis");
        if (stick == null)
        {
            return Vector2.zero;
        }

        Vector2 axis = stick.ReadValue();
        return axis.magnitude < stickDeadzone ? Vector2.zero : axis;
    }
}
