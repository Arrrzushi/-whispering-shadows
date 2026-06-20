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

        // Build a full-size, DECOUPLED drop copy of this Floor-1 camera BEFORE GiveCamera shrinks the
        // original into the hand. The copy is what drops to the world later (visible + re-pickable); the
        // original becomes the tiny hand-held HUD model the camera controller manages. (Reusing the
        // original as the drop prop made it drop as an invisible 0.001-scale speck that the camera
        // controller also kept deactivating.)
        if (CodexHeldItemSwap.Instance != null)
            CodexHeldItemSwap.Instance.RememberPickupTemplate(CodexHeldItemSwap.Slot.Camera, CreateCameraDropCopy(model));

        controller.GiveCamera(model);

        // Tell the two-hand inventory the camera is now in hand (uses both hands). Without this the swap
        // system wouldn't know to drop the camera later when you pick up a torch/gun.
        if (CodexHeldItemSwap.Instance != null)
            CodexHeldItemSwap.Instance.Equip(CodexHeldItemSwap.Slot.Camera);

        foreach (var col in GetComponentsInChildren<Collider>(true))
            col.enabled = false;

        enabled = false;
    }

    /// <summary>
    /// Public: build a full-size, visible, re-pickable copy of this scene's camera model. Called by the
    /// inventory when the camera was auto-given (test spawn) so there's still a real model to drop.
    /// </summary>
    public GameObject SpawnDropCopy()
    {
        return CreateCameraDropCopy(cameraModelRoot != null ? cameraModelRoot : gameObject);
    }

    /// <summary>
    /// Clone the visible Floor-1 camera at full size as a clean, re-pickable world prop. Used as the
    /// drop template so dropping/discarding the camera spawns the exact same camera you picked up here —
    /// not the shrunken hand model. Stripped of the pickup script, baked lights/cameras and live physics.
    /// </summary>
    private GameObject CreateCameraDropCopy(GameObject source)
    {
        var copy = Instantiate(source);
        copy.name = "DroppedCamera";
        copy.transform.SetParent(null, true);
        copy.transform.localScale = source.transform.lossyScale;   // keep the full, visible size
        copy.SetActive(false);

        foreach (var pk in copy.GetComponentsInChildren<CodexCameraPickupInteractable>(true)) Destroy(pk);
        foreach (var l in copy.GetComponentsInChildren<Light>(true)) Destroy(l);
        foreach (var c in copy.GetComponentsInChildren<Camera>(true)) Destroy(c);
        foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;

        var prop = copy.GetComponent<CodexPropPickup>();
        if (prop == null) prop = copy.AddComponent<CodexPropPickup>();
        prop.kind = CodexPropPickup.PickupKind.Camera;
        prop.enabled = true;

        if (copy.GetComponentInChildren<Collider>(true) == null)
        {
            var bc = copy.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.4f, 0.3f, 0.4f);
        }

        int rendCount = copy.GetComponentsInChildren<Renderer>(true).Length;
        Debug.Log($"[CamDropCopy] built from '{source.name}' scale={copy.transform.localScale} renderers={rendCount}");
        return copy;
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
