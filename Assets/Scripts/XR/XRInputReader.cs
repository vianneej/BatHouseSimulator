using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

// Reads the headset and controllers in one place.
// First tries Unity's XR device API, which talks straight to the OpenXR runtime (a real headset),
// then falls back to the Input System, which is where the XR Device Simulator shows up.
// Poses are relative to the tracking origin, i.e. local to the rig's Camera Offset.
public static class XRInputReader
{
    // Which source the last successful head read came from. Shown in VRPlayerRig's debug log.
    public static string LastHeadSource { get; private set; } = "none";

    public static bool TryGetHeadPose(out Vector3 position, out Quaternion rotation)
    {
        // 1. Real headset through the XR device API.
        foreach (XRNode node in new[] { XRNode.CenterEye, XRNode.Head })
        {
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            if (!device.isValid)
            {
                continue;
            }

            bool hasRotation =
                device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyeRotation, out rotation)
                || device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out rotation);
            if (!hasRotation)
            {
                continue;
            }

            if (!device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyePosition, out position)
                && !device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out position))
            {
                position = Vector3.zero;
            }

            LastHeadSource = "XR device API (" + device.name + ")";
            return true;
        }

        // 2. Input System (XR Device Simulator, or a headset the XR API didn't report).
        XRHMD hmd = UnityEngine.InputSystem.InputSystem.GetDevice<XRHMD>();
        if (hmd != null)
        {
            position = hmd.centerEyePosition.ReadValue();
            rotation = hmd.centerEyeRotation.ReadValue();
            LastHeadSource = "Input System (" + hmd.name + ")";
            return true;
        }

        position = Vector3.zero;
        rotation = Quaternion.identity;
        LastHeadSource = "none";
        return false;
    }

    public static bool TryGetHandPose(XRNode hand, out Vector3 position, out Quaternion rotation)
    {
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(hand);
        if (device.isValid
            && device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out position)
            && device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out rotation))
        {
            return true;
        }

        XRController controller = GetInputSystemController(hand);
        if (controller != null)
        {
            position = controller.devicePosition.ReadValue();
            rotation = controller.deviceRotation.ReadValue();
            return true;
        }

        position = Vector3.zero;
        rotation = Quaternion.identity;
        return false;
    }

    public static Vector2 GetStick(XRNode hand)
    {
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(hand);
        if (device.isValid && device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 axis))
        {
            return axis;
        }

        XRController controller = GetInputSystemController(hand);
        if (controller != null)
        {
            Vector2Control stick = controller.TryGetChildControl<Vector2Control>("primary2DAxis")
                                   ?? controller.TryGetChildControl<Vector2Control>("thumbstick");
            if (stick != null)
            {
                return stick.ReadValue();
            }
        }

        return Vector2.zero;
    }

    public static float GetTrigger(XRNode hand)
    {
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(hand);
        if (device.isValid && device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float value))
        {
            return value;
        }

        XRController controller = GetInputSystemController(hand);
        AxisControl trigger = controller != null ? controller.TryGetChildControl<AxisControl>("trigger") : null;
        return trigger != null ? trigger.ReadValue() : 0f;
    }

    public enum Button { Primary, Secondary, Menu }

    // A/X = Primary, B/Y = Secondary, Menu = the menu/start button (left controller on Quest).
    public static bool GetButton(XRNode hand, Button button)
    {
        InputFeatureUsage<bool> usage =
            button == Button.Primary ? UnityEngine.XR.CommonUsages.primaryButton :
            button == Button.Secondary ? UnityEngine.XR.CommonUsages.secondaryButton :
            UnityEngine.XR.CommonUsages.menuButton;

        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(hand);
        if (device.isValid && device.TryGetFeatureValue(usage, out bool pressed))
        {
            return pressed;
        }

        XRController controller = GetInputSystemController(hand);
        if (controller == null)
        {
            return false;
        }
        string controlName =
            button == Button.Primary ? "primaryButton" :
            button == Button.Secondary ? "secondaryButton" : "menu";
        ButtonControl control = controller.TryGetChildControl<ButtonControl>(controlName);
        return control != null && control.isPressed;
    }

    public static bool IsHandConnected(XRNode hand)
    {
        return InputDevices.GetDeviceAtXRNode(hand).isValid || GetInputSystemController(hand) != null;
    }

    private static XRController GetInputSystemController(XRNode hand)
    {
        return hand == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
    }
}
