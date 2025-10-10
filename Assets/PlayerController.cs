using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 4f;

    [Header("Look")]
    public float mouseSensitivity = 2f;
    [Tooltip("If left empty, script will auto-find the child camera.")]
    public Transform cameraTransform;

    // internals
    CharacterController cc;
    float xRotation = 0f;
    Vector3 velocity;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cameraTransform == null)
        {
            Camera cam = GetComponentInChildren<Camera>();
            if (cam != null) cameraTransform = cam.transform;
        }
    }

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        // --- Input check (quick guard) ---
        if (Input.GetAxis("Horizontal") == 0f && Input.GetAxis("Vertical") == 0f && 
            Mathf.Abs(Input.GetAxis("Mouse X")) < 0.0001f && Mathf.Abs(Input.GetAxis("Mouse Y")) < 0.0001f)
        {
            // do nothing special — input may still be zero if new Input System is active
        }

        // --- Movement ---
        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");
        Vector3 move = transform.right * x + transform.forward * z;
        cc.Move(move * moveSpeed * Time.deltaTime);

        // gravity so player stays grounded
        if (cc.isGrounded && velocity.y < 0) velocity.y = -2f;
        velocity.y += Physics.gravity.y * Time.deltaTime;
        cc.Move(velocity * Time.deltaTime);

        // --- Mouse look ---
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);

        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        transform.Rotate(Vector3.up * mouseX);
    }
}
