using UnityEngine;

public class RotationDebug : MonoBehaviour
{
    void Update()
    {
        float mouseX = Input.GetAxis("Mouse X");
        float joyX = 0f;
        // try common joystick axes if needed
        try { joyX = Input.GetAxis("Horizontal"); } catch {}
        if (Mathf.Abs(mouseX) > 0.001f || Mathf.Abs(joyX) > 0.001f)
        {
            Debug.Log($"mouseX:{mouseX:F4} horiz:{joyX:F4}");
        }
    }
}
