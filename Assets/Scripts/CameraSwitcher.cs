using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

// Switches between the scene's camera views.
// Desktop: press C. VR: right controller A = next view, B = previous view, or use the wrist menu.
// On desktop it turns the chosen camera on. In VR the headset must keep rendering through the
// player's own (head-tracked) camera, so instead the player is moved to the chosen view's spot.
public class CameraSwitcher : MonoBehaviour
{
    public List<Camera> cameras;

    [Tooltip("Optional. Found automatically if left empty.")]
    public VRPlayerRig rig;

    private int currentCameraIndex = 0;
    private bool primaryWasDown;
    private bool secondaryWasDown;

    public int CurrentView => currentCameraIndex;
    public int ViewCount => cameras != null ? cameras.Count : 0;

    // Fires when the view changes, so menus can highlight the current button.
    public event System.Action<int> ViewChanged;

    void Start()
    {
        if (cameras == null || cameras.Count == 0)
        {
            Debug.LogError("No cameras assigned to the Camera Switcher script!");
            return;
        }

        if (rig == null)
        {
            rig = FindFirstObjectByType<VRPlayerRig>();
        }

        // Start on the player's own camera if it's in the list.
        int playerView = PlayerViewIndex();
        SetView(playerView >= 0 ? playerView : 0);
    }

    void Update()
    {
        if (ViewCount == 0)
        {
            return;
        }

        if (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
        {
            NextView();
        }

        // Controller buttons, acting once per press.
        bool primary = XRInputReader.GetButton(XRNode.RightHand, XRInputReader.Button.Primary);
        bool secondary = XRInputReader.GetButton(XRNode.RightHand, XRInputReader.Button.Secondary);
        if (primary && !primaryWasDown) NextView();
        if (secondary && !secondaryWasDown) PreviousView();
        primaryWasDown = primary;
        secondaryWasDown = secondary;
    }

    public void NextView()
    {
        SetView((currentCameraIndex + 1) % ViewCount);
    }

    public void PreviousView()
    {
        SetView((currentCameraIndex - 1 + ViewCount) % ViewCount);
    }

    // Short label for a view: "Walk" for the player's own camera, otherwise the camera's name.
    public string ViewName(int index)
    {
        if (index < 0 || index >= ViewCount || cameras[index] == null)
        {
            return "?";
        }
        if (index == PlayerViewIndex())
        {
            return "Walk";
        }
        return cameras[index].name.Replace(" Camera", "").Replace("View", " View").Trim();
    }

    public void SetView(int targetIndex)
    {
        if (targetIndex < 0 || targetIndex >= ViewCount)
        {
            return;
        }
        currentCameraIndex = targetIndex;

        bool vr = rig != null && rig.IsHeadTracked;
        int playerView = PlayerViewIndex();

        for (int i = 0; i < cameras.Count; i++)
        {
            if (cameras[i] == null) continue;

            // In VR the player's head camera always renders; the others stay off.
            bool active = vr ? i == playerView || (playerView < 0 && i == targetIndex) : i == targetIndex;
            cameras[i].enabled = active;

            // Only one AudioListener may be on at a time, so it follows the active camera.
            AudioListener listener = cameras[i].GetComponent<AudioListener>();
            if (listener != null)
            {
                listener.enabled = active;
            }
        }

        if (rig != null)
        {
            if (vr && targetIndex != playerView && cameras[targetIndex] != null)
            {
                rig.FollowView(cameras[targetIndex].transform);
            }
            else
            {
                rig.StopFollowing();
            }
        }

        ViewChanged?.Invoke(currentCameraIndex);
    }

    private int PlayerViewIndex()
    {
        if (rig == null || rig.HeadCamera == null || cameras == null)
        {
            return -1;
        }
        return cameras.IndexOf(rig.HeadCamera);
    }
}
