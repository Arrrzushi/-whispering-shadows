using UnityEngine;
using WhisperingShadows.Interaction;

[DisallowMultipleComponent]
public class CodexCameraPickupInteractable : MonoBehaviour, IInteractable, IInteractableIconProvider
{
    [SerializeField] private string promptText = "Pick up Camera";
    [SerializeField] private Sprite promptIcon;

    public string PromptText => promptText;
    public Sprite PromptIcon => promptIcon;

    [Tooltip("Optional: If empty, will be auto-found on the interactor.")]
    [SerializeField] private CodexPhotoCameraController targetController;

    [Tooltip("Optional: Root object that should be attached to the player when picked up. If empty, uses this GameObject.")]
    [SerializeField] private GameObject cameraModelRoot;

    public void Interact(GameObject interactor)
    {
        var controller = targetController;
        if (controller == null && interactor != null)
            controller = interactor.GetComponentInChildren<CodexPhotoCameraController>(true);
        if (controller == null)
        {
            Debug.LogWarning("[CodexCameraPickupInteractable] Could not find CodexPhotoCameraController on interactor.");
            return;
        }

        var model = cameraModelRoot != null ? cameraModelRoot : gameObject;

        // Save THIS world prop as the camera-drop template so Floor 3/4 swap drops the
        // same camera model the player picked up here on Floor 1.
        // MUST happen before GiveCamera — that reparents the model to the hand and shrinks it
        // to 0.001 scale, and a template captured after that would drop as an invisible speck.
        if (CodexHeldItemSwap.Instance != null)
            CodexHeldItemSwap.Instance.RememberPickupTemplate(CodexHeldItemSwap.Slot.Camera, gameObject);

        controller.GiveCamera(model);

        foreach (var col in GetComponentsInChildren<Collider>(true))
            col.enabled = false;

        enabled = false;
    }

    private void Awake()
    {
        EnsurePickupCollider();
    }

    private void Reset()
    {
        EnsurePickupCollider();
    }

    private void EnsurePickupCollider()
    {
        // Bad import settings / GLB scaling can leave the collider tiny and offset far away,
        // making interaction impossible even though this script exists.
        try
        {
            if (gameObject.layer == 2) gameObject.layer = 0; // Ignore Raycast -> Default

            var box = GetComponent<BoxCollider>();
            if (box == null) box = gameObject.AddComponent<BoxCollider>();

            box.enabled = true;
            box.isTrigger = false;

            var renderers = GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
            {
                box.center = Vector3.zero;
                box.size = new Vector3(0.45f, 0.30f, 0.45f);
                return;
            }

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                b.Encapsulate(renderers[i].bounds);
            }

            box.center = transform.InverseTransformPoint(b.center);

            var s = transform.lossyScale;
            float sx = Mathf.Approximately(s.x, 0f) ? 1f : s.x;
            float sy = Mathf.Approximately(s.y, 0f) ? 1f : s.y;
            float sz = Mathf.Approximately(s.z, 0f) ? 1f : s.z;

            var local = new Vector3(
                Mathf.Abs(b.size.x / sx),
                Mathf.Abs(b.size.y / sy),
                Mathf.Abs(b.size.z / sz)
            );

            // Make sure the pickup is easy to hit.
            local.x = Mathf.Clamp(local.x, 0.25f, 200f);
            local.y = Mathf.Clamp(local.y, 0.25f, 200f);
            local.z = Mathf.Clamp(local.z, 0.25f, 200f);
            box.size = local;
        }
        catch
        {
        }
    }
}
