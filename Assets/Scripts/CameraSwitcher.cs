using System.Collections.Generic;
using UnityEngine;
// 1. Add this namespace at the very top so the script recognizes the new system
using UnityEngine.InputSystem; 

public class CameraSwitcher : MonoBehaviour
{
    public List<Camera> cameras;
    private int currentCameraIndex = 0;

    void Start()
    {
        if (cameras == null || cameras.Count == 0)
        {
            Debug.LogError("No cameras assigned to the Camera Switcher script!");
            return;
        }

        EnableCamera(currentCameraIndex);
    }

    void Update()
    {
        // 2. Use the new Input System check for the C key
        if (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
        {
            currentCameraIndex = (currentCameraIndex + 1) % cameras.Count;
            EnableCamera(currentCameraIndex);
        }
    }

    private void EnableCamera(int targetIndex)
    {
        for (int i = 0; i < cameras.Count; i++)
        {
            bool active = i == targetIndex;
            cameras[i].enabled = active;

            // Only one AudioListener may be on at a time, so it follows the active camera.
            AudioListener listener = cameras[i].GetComponent<AudioListener>();
            if (listener != null)
            {
                listener.enabled = active;
            }
        }
    }
}
