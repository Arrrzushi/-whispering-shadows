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
        Vector2 moveInput = ReadMoveInput();
        float x = moveInput.x;
        float z = moveInput.y;
        Vector3 move = transform.right * x + transform.forward * z;
        cc.Move(move * moveSpeed * Time.deltaTime);

        // gravity so player stays grounded
        if (cc.isGrounded && velocity.y < 0) velocity.y = -2f;
        velocity.y += Physics.gravity.y * Time.deltaTime;
        cc.Move(velocity * Time.deltaTime);

        // --- Mouse look ---
        Vector2 look = ReadLookInput();
        float mouseX = look.x * mouseSensitivity;
        float mouseY = look.y * mouseSensitivity;
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);

        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        transform.Rotate(Vector3.up * mouseX);
    }

    private static Vector2 ReadMoveInput()
    {
        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");

        if (Mathf.Abs(x) < 0.0001f && Mathf.Abs(z) < 0.0001f)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) z += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) z -= 1f;
            }
#else
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) z += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) z -= 1f;
#endif
        }

        x = Mathf.Clamp(x, -1f, 1f);
        z = Mathf.Clamp(z, -1f, 1f);
        return new Vector2(x, z);
    }

    private static Vector2 ReadLookInput()
    {
        float mx = Input.GetAxis("Mouse X");
        float my = Input.GetAxis("Mouse Y");

#if ENABLE_INPUT_SYSTEM
        if (Mathf.Abs(mx) < 0.0001f && Mathf.Abs(my) < 0.0001f)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                Vector2 d = mouse.delta.ReadValue();
                const float scale = 0.02f;
                mx = d.x * scale;
                my = d.y * scale;
            }
        }
#endif

        return new Vector2(mx, my);
    }
}
