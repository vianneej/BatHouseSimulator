using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

// Moves the player through the scene in VR.
// The head camera sits under a "Camera Offset" child of this rig, and this script copies the
// headset's pose onto it every frame (and again right before rendering, to avoid lag).
// Left thumbstick walks where you're looking, right thumbstick turns.
// Two VRControllerPointer hands are created under the same offset.
[RequireComponent(typeof(CharacterController))]
public class VRPlayerRig : MonoBehaviour
{
    [Header("Head")]
    [Tooltip("Camera driven by the headset. Leave empty to use Camera.main.")]
    public Camera headCamera;

    [Header("Size")]
    [Tooltip("Makes the player bigger relative to the world. 1 = your real height. " +
             "1.5 = everything you see from 1.5x higher, with longer arms and steps to match.")]
    [Range(0.5f, 3f)] public float playerScale = 1f;
    [Tooltip("Extra eye height in meters (before scaling). Handy when playing seated.")]
    public float extraEyeHeight = 0f;

    [Header("Body")]
    [Tooltip("Height of the player capsule used for collisions.")]
    public float playerHeight = 1.8f;
    public float playerRadius = 0.3f;
    [Tooltip("Head height used when no headset is connected, or when the headset doesn't report floor height.")]
    public float eyeHeight = 1.6f;
    [Tooltip("On start, move the rig down onto the ground below it.")]
    public bool snapToGroundOnStart = true;

    [Header("Walking (left thumbstick)")]
    public float walkSpeed = 2.0f;
    [Tooltip("Double-tap forward (left thumbstick or W) and hold to walk this many times faster.")]
    public float sprintMultiplier = 2f;
    [Tooltip("Longest gap, in seconds, between the two taps.")]
    public float doubleTapWindow = 0.35f;
    public float gravity = -9.81f;

    [Header("Turning (right thumbstick)")]
    public bool snapTurn = true;
    [Tooltip("Degrees per snap turn.")]
    public float snapTurnAngle = 45f;
    [Tooltip("Degrees per second when snap turn is off.")]
    public float continuousTurnSpeed = 90f;

    [Header("Input")]
    [Range(0f, 0.5f)] public float stickDeadzone = 0.15f;

    [Header("Debug")]
    [Tooltip("Every 2 seconds, log what the headset and sticks report to the Console.")]
    public bool logTrackingDebug = false;

    public Camera HeadCamera => headCamera;

    // True while a headset (or the XR Device Simulator) is driving the camera.
    public bool IsHeadTracked { get; private set; }

    public VRControllerPointer LeftPointer { get; private set; }
    public VRControllerPointer RightPointer { get; private set; }

    private CharacterController controller;
    private float verticalVelocity;
    private bool snapArmed = true;
    private Transform cameraOffset;
    private readonly DoubleTap stickTap = new DoubleTap();
    private readonly DoubleTap keyboardTap = new DoubleTap();
    private bool trackingOriginResolved;
    private float nextDebugLogTime;
    private readonly List<XRInputSubsystem> inputSubsystems = new List<XRInputSubsystem>();

    // View following (used by CameraSwitcher in VR).
    private Transform followTarget;
    private Vector3 savedPosition;
    private Quaternion savedRotation;

    // The view the player is currently placed at, or null when walking around normally.
    public Transform FollowTarget => followTarget;

    // Puts the player's head at `anchor` (for example a fixed camera position) and keeps it there.
    // Walking is paused; turning with the stick still works. Call StopFollowing to go back.
    public void FollowView(Transform anchor)
    {
        if (anchor == null)
        {
            StopFollowing();
            return;
        }

        if (followTarget == null)
        {
            savedPosition = transform.position;
            savedRotation = transform.rotation;
        }

        followTarget = anchor;
        controller.enabled = false; // so the capsule doesn't fight the teleport

        // Face the way the view camera faces (yaw only, so the horizon stays level).
        if (headCamera != null)
        {
            float headYaw = headCamera.transform.eulerAngles.y;
            float targetYaw = anchor.eulerAngles.y;
            transform.Rotate(0f, Mathf.DeltaAngle(headYaw, targetYaw), 0f, Space.World);
        }
        SnapHeadToFollowTarget();
    }

    // Returns the player to where they were standing before FollowView.
    public void StopFollowing()
    {
        if (followTarget == null)
        {
            return;
        }

        followTarget = null;
        transform.SetPositionAndRotation(savedPosition, savedRotation);
        controller.enabled = true;
        verticalVelocity = 0f;
    }

    private void LateUpdate()
    {
        SnapHeadToFollowTarget();
    }

    private void SnapHeadToFollowTarget()
    {
        if (followTarget == null || headCamera == null)
        {
            return;
        }
        transform.position += followTarget.position - headCamera.transform.position;
    }

    private void Awake()
    {
        // Scaling the whole rig scales head height, arm reach and the collision capsule together.
        transform.localScale = Vector3.one * playerScale;

        controller = GetComponent<CharacterController>();
        controller.height = playerHeight;
        controller.radius = playerRadius;
        controller.center = new Vector3(0f, playerHeight * 0.5f, 0f);

        if (headCamera == null)
        {
            headCamera = Camera.main;
        }

        // Head and hands share one parent, so their tracked poses line up.
        cameraOffset = new GameObject("Camera Offset").transform;
        cameraOffset.SetParent(transform, false);
        cameraOffset.localPosition = new Vector3(0f, eyeHeight + extraEyeHeight, 0f);

        if (headCamera != null)
        {
            headCamera.transform.SetParent(cameraOffset, false);
            headCamera.transform.localPosition = Vector3.zero;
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

    private void OnEnable()
    {
        Application.onBeforeRender += ApplyHeadPose;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= ApplyHeadPose;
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

        UpdateTrackingOrigin();
        ApplyHeadPose();

        Vector2 moveInput = ReadStick(XRNode.LeftHand);
        Vector2 turnInput = ReadStick(XRNode.RightHand);

        Turn(turnInput, dt);
        WalkWithSprint(moveInput, dt, stickTap);

        LogTrackingDebug(moveInput, turnInput);
    }

    // Copies the headset pose onto the camera. With no headset, leaves the camera alone
    // so DesktopTestInput's mouse look works.
    private void ApplyHeadPose()
    {
        if (headCamera == null)
        {
            return;
        }

        if (XRInputReader.TryGetHeadPose(out Vector3 position, out Quaternion rotation))
        {
            IsHeadTracked = true;
            headCamera.transform.SetLocalPositionAndRotation(position, rotation);
        }
        else
        {
            IsHeadTracked = false;
        }
    }

    // A real headset reports head height above the floor when the tracking origin is Floor,
    // so the offset drops to 0. With Device origin (or the simulator, which starts at floor
    // level) the offset stays at eyeHeight. Runs until the XR input subsystem is up.
    private void UpdateTrackingOrigin()
    {
        if (trackingOriginResolved)
        {
            return;
        }

        SubsystemManager.GetSubsystems(inputSubsystems);
        foreach (XRInputSubsystem subsystem in inputSubsystems)
        {
            if (!subsystem.running)
            {
                continue;
            }

            bool floor = subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor)
                         || subsystem.GetTrackingOriginMode() == TrackingOriginModeFlags.Floor;
            cameraOffset.localPosition = new Vector3(0f, (floor ? 0f : eyeHeight) + extraEyeHeight, 0f);
            trackingOriginResolved = true;
            Debug.Log("VRPlayerRig: tracking origin is " + (floor ? "Floor" : "Device") +
                      ", camera offset " + cameraOffset.localPosition.y + " m.");
            return;
        }
    }

    private void LogTrackingDebug(Vector2 moveInput, Vector2 turnInput)
    {
        if (!logTrackingDebug || Time.unscaledTime < nextDebugLogTime)
        {
            return;
        }
        nextDebugLogTime = Time.unscaledTime + 2f;

        string cam = headCamera == null
            ? "none"
            : headCamera.name + (headCamera.enabled ? "" : " (DISABLED)") + (headCamera.stereoEnabled ? ", stereo" : ", not stereo");
        Debug.Log("VRPlayerRig debug | head: " + XRInputReader.LastHeadSource +
                  " | head rot: " + (headCamera != null ? headCamera.transform.localEulerAngles.ToString("F0") : "-") +
                  " | left hand: " + XRInputReader.IsHandConnected(XRNode.LeftHand) +
                  " stick " + XRInputReader.GetStick(XRNode.LeftHand).ToString("F2") +
                  " | right hand: " + XRInputReader.IsHandConnected(XRNode.RightHand) +
                  " stick " + XRInputReader.GetStick(XRNode.RightHand).ToString("F2") +
                  " | camera: " + cam +
                  " | XR device active: " + XRSettings.isDeviceActive + " (" + XRSettings.loadedDeviceName + ")");
    }

    // Public so other input sources (for example DesktopTestInput) can drive the rig.
    // Walk: input.x = strafe right/left, input.y = forward/back, each in -1..1.
    public void Walk(Vector2 input, float dt)
    {
        WalkWithSprint(input, dt, keyboardTap);
    }

    // Tap forward twice quickly and keep holding it on the second tap to sprint. Each input source
    // (thumbstick, keyboard) has its own detector so they can't confuse each other.
    private void WalkWithSprint(Vector2 input, float dt, DoubleTap tap)
    {
        bool sprinting = tap.Update(input.y, Time.unscaledTime, doubleTapWindow);

        if (followTarget != null)
        {
            return; // standing at a fixed view
        }
        UpdateWalking(input, dt, sprinting ? sprintMultiplier : 1f);
    }

    // Spots "forward, let go, forward again" within a short time. Sprinting lasts until forward is released.
    private class DoubleTap
    {
        private bool down;
        private bool sprinting;
        private float lastPressTime = -100f;

        public bool Update(float forward, float now, float window)
        {
            if (!down && forward > 0.7f)
            {
                down = true;
                if (now - lastPressTime <= window)
                {
                    sprinting = true;
                }
                lastPressTime = now;
            }
            else if (down && forward < 0.3f)
            {
                down = false;
                sprinting = false;
            }
            return sprinting;
        }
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
        go.transform.SetParent(cameraOffset, false);
        var pointer = go.AddComponent<VRControllerPointer>();
        pointer.hand = hand;
        return pointer;
    }

    private void UpdateWalking(Vector2 input, float dt, float speedMultiplier)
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

        Vector3 horizontal = (forward * input.y + right * input.x) * walkSpeed * playerScale * speedMultiplier;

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
        Vector2 axis = XRInputReader.GetStick(node);
        return axis.magnitude < stickDeadzone ? Vector2.zero : axis;
    }
}
