using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

// Keyboard and mouse controls for testing VRPlayerRig in the Editor without a headset.
// WASD walks, Q/E turns, arrow keys look around, and holding right mouse button also looks around.
// Does nothing while a headset is active, so it's safe to leave on.
[RequireComponent(typeof(VRPlayerRig))]
public class DesktopTestInput : MonoBehaviour
{
    [Tooltip("Degrees of yaw/pitch per pixel of mouse movement.")]
    public float lookSensitivity = 0.1f;
    [Tooltip("Pitch limit so the view can't flip over.")]
    public float maxPitch = 80f;
    [Tooltip("Degrees per second when looking with the arrow keys.")]
    public float arrowLookSpeed = 90f;

    private VRPlayerRig rig;
    private float pitch;

    private void Awake()
    {
        rig = GetComponent<VRPlayerRig>();
    }

    private void Update()
    {
        if (IsHeadsetActive())
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        float dt = Time.deltaTime;

        Vector2 move = Vector2.zero;
        if (keyboard.wKey.isPressed) move.y += 1f;
        if (keyboard.sKey.isPressed) move.y -= 1f;
        if (keyboard.dKey.isPressed) move.x += 1f;
        if (keyboard.aKey.isPressed) move.x -= 1f;
        rig.Walk(Vector2.ClampMagnitude(move, 1f), dt);

        float turn = 0f;
        if (keyboard.eKey.isPressed) turn += 1f;
        if (keyboard.qKey.isPressed) turn -= 1f;
        rig.Turn(new Vector2(turn, 0f), dt);

        // Arrow keys: Left/Right turn the view, Up/Down tilt it.
        float arrowYaw = 0f;
        if (keyboard.rightArrowKey.isPressed) arrowYaw += 1f;
        if (keyboard.leftArrowKey.isPressed) arrowYaw -= 1f;
        float arrowPitch = 0f;
        if (keyboard.upArrowKey.isPressed) arrowPitch += 1f;
        if (keyboard.downArrowKey.isPressed) arrowPitch -= 1f;

        if (arrowYaw != 0f)
        {
            rig.RotateYaw(arrowYaw * arrowLookSpeed * dt);
        }
        pitch = Mathf.Clamp(pitch + arrowPitch * arrowLookSpeed * dt, -maxPitch, maxPitch);

        // Mouse: hold right button and move the mouse to look around.
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.rightButton.isPressed)
        {
            Vector2 delta = mouse.delta.ReadValue();
            rig.RotateYaw(delta.x * lookSensitivity);
            pitch = Mathf.Clamp(pitch - delta.y * lookSensitivity, -maxPitch, maxPitch);
        }

        if (rig.HeadCamera != null)
        {
            rig.HeadCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }

    // A headset or the XR Device Simulator both register an XRHMD device with the Input System.
    private static bool IsHeadsetActive()
    {
        return InputSystem.GetDevice<XRHMD>() != null;
    }
}
