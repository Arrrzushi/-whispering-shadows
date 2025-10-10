using UnityEngine;

public class KeyboardMovement : MonoBehaviour
{
    public float moveSpeed = 5f;
    public float rotateSpeed = 90f; // degrees per second
    public Transform cameraTransform;

    private CharacterController cc;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cameraTransform == null)
            cameraTransform = GetComponentInChildren<Camera>().transform;
    }

    void Update()
    {
        // --- rotation only with keyboard ---
        float turn = Input.GetAxis("Horizontal"); // A / D or Left / Right arrows
        transform.Rotate(0, turn * rotateSpeed * Time.deltaTime, 0);

        // --- forward/back movement ---
        float forward = Input.GetAxis("Vertical"); // W / S or Up / Down arrows
        Vector3 move = transform.forward * forward * moveSpeed;

        cc.Move(move * Time.deltaTime);

        // --- gravity ---
        Vector3 gravity = Vector3.down * 9.81f;
        cc.Move(gravity * Time.deltaTime);

        // camera doesn't rotate on its own anymore
        if (cameraTransform != null)
        {
            cameraTransform.localRotation = Quaternion.identity;
        }
    }
}
