using UnityEngine;
using WhisperingShadows.Player;
using WhisperingShadows.Interaction;
using WhisperingShadows.Interactables;

[DefaultExecutionOrder(-950)]
[DisallowMultipleComponent]
public class CodexRuntimeSanity : MonoBehaviour
{
    [SerializeField] private bool forceTimeScaleToOne = true;
    [SerializeField] private bool forceCursorLocked = true;
    [SerializeField] private bool unpauseAudioListener = true;
    [SerializeField] private bool fixCameraPickupCollider = true;
    [SerializeField] private bool fixElevatorCabinFloors = true;

    private void Start()
    {
        if (forceTimeScaleToOne && Time.timeScale == 0f)
        {
            Debug.LogWarning("[CodexRuntimeSanity] Time.timeScale was 0 at game start. Forcing to 1 so movement works.");
            Time.timeScale = 1f;
        }

        if (unpauseAudioListener)
        {
            if (AudioListener.pause)
            {
                Debug.LogWarning("[CodexRuntimeSanity] AudioListener.pause was true. Forcing false.");
                AudioListener.pause = false;
            }

            if (AudioListener.volume <= 0.001f)
            {
                Debug.LogWarning("[CodexRuntimeSanity] AudioListener.volume was near 0. Forcing to 1.");
                AudioListener.volume = 1f;
            }
        }

        if (forceCursorLocked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        EnsureInteractorOnMainCamera();
        FixCameraNearClip();
        EnsureNoiseSystemRuntime();
        EnsureHingedDoorsRuntime();
        EnsureCameraPickupRuntime();
        EnsureElevatorFullRuntime();
        EnsureGhostBrainsRuntime();
        EnsurePlayerStanceRuntime();

        Debug.Log($"[CodexRuntimeSanity] Start OK. timeScale={Time.timeScale:0.###} pause={AudioListener.pause} volume={AudioListener.volume:0.###}");
    }

    private static void EnsureNoiseSystemRuntime()
    {
        if (CodexNoiseSystem.Instance != null) return;
        var existing = FindObjectOfType<CodexNoiseSystem>(true);
        if (existing != null) return;

        var go = new GameObject("CodexNoiseSystem");
        go.AddComponent<CodexNoiseSystem>();
    }

    private void EnsureGhostBrainsRuntime()
    {
        try
        {
            var ghosts = FindObjectsOfType<WhisperingShadows.GhostController>(true);
            if (ghosts == null || ghosts.Length == 0) return;

            int added = 0;
            foreach (var g in ghosts)
            {
                if (g == null) continue;
                var go = g.gameObject;
                if (go.GetComponent<CodexGhostBrain>() != null) continue;
                go.AddComponent<CodexGhostBrain>();
                added++;
            }

            if (added > 0)
                Debug.Log("[CodexRuntimeSanity] Added CodexGhostBrain to " + added + " ghost(s).");
        }
        catch { }
    }

    private void EnsurePlayerStanceRuntime()
    {
        try
        {
            var pc = GetComponent<PlayerController>();
            if (pc == null) return;
            if (GetComponent<CodexPlayerStance>() == null)
                gameObject.AddComponent<CodexPlayerStance>();
            if (GetComponent<CodexKillSequence>() == null)
                gameObject.AddComponent<CodexKillSequence>();
            if (GetComponent<CodexCrossbowController>() == null)
                gameObject.AddComponent<CodexCrossbowController>();
            if (GetComponent<CodexFloorDirector>() == null)
                gameObject.AddComponent<CodexFloorDirector>();
            if (GetComponent<CodexPhotoObjectiveDirector>() == null)
                gameObject.AddComponent<CodexPhotoObjectiveDirector>();
            if (GetComponent<CodexFearEffects>() == null)
                gameObject.AddComponent<CodexFearEffects>();
        }
        catch { }
    }

    private void EnsureInteractorOnMainCamera()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            var cams = GetComponentsInChildren<Camera>(true);
            if (cams != null && cams.Length > 0) cam = cams[0];
        }

        if (cam == null) return;

        var interactor = cam.GetComponent<PlayerInteractor>();
        if (interactor == null)
        {
            interactor = cam.gameObject.AddComponent<PlayerInteractor>();
            Debug.Log("[CodexRuntimeSanity] Added PlayerInteractor to main camera at runtime.");
        }
    }

    /// <summary>
    /// Prevents the camera from clipping through thin walls/doors by
    /// lowering the near clip plane. Default 0.3 is too high for tight spaces.
    /// </summary>
    private void FixCameraNearClip()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            var cams = GetComponentsInChildren<Camera>(true);
            if (cams != null && cams.Length > 0) cam = cams[0];
        }
        if (cam == null) return;

        if (cam.nearClipPlane > 0.05f)
        {
            cam.nearClipPlane = 0.03f;
            Debug.Log("[CodexRuntimeSanity] Fixed camera nearClipPlane to 0.03 (prevents see-through walls).");
        }

        // Enable post-processing on camera — required for URP Volume effects (B&W, vignette, grain)
        var camData = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (camData == null)
            camData = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;

        // Black background — gaps between floors/walls show darkness instead of skybox.
        // Fits the horror theme and hides geometry misalignment.
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
    }

    private void EnsureHingedDoorsRuntime()
    {
        try
        {
            var hinges = Resources.FindObjectsOfTypeAll<GameObject>();
            int added = 0;
            foreach (var go in hinges)
            {
                if (go == null) continue;
                if (!go.scene.IsValid()) continue;
                if (!go.name.EndsWith("_Hinge", System.StringComparison.OrdinalIgnoreCase)) continue;
                if (go.name.IndexOf("doorroom", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (go.GetComponent<IInteractable>() != null) continue;
                if (go.transform.childCount == 0) continue;

                go.AddComponent<HingedDoorInteractable>();
                added++;
            }

            if (added > 0)
                Debug.Log("[CodexRuntimeSanity] Added HingedDoorInteractable to " + added + " hinge(s) at runtime.");
        }
        catch { }
    }

    private void EnsureCameraPickupRuntime()
    {
        try
        {
            var camObj = FindCameraPickupCandidate();
            if (camObj == null)
            {
                Debug.LogWarning("[CodexRuntimeSanity] Camera pickup object not found. Expected a prop named 'camera'.");
                return;
            }

            // If this got set to Ignore Raycast, interaction will never work.
            if (camObj.layer == 2)
                camObj.layer = 0;

            if (camObj.GetComponent<CodexCameraPickupInteractable>() == null)
                camObj.AddComponent<CodexCameraPickupInteractable>();

            if (!fixCameraPickupCollider) return;

            var box = camObj.GetComponent<BoxCollider>();
            if (box == null)
                box = camObj.AddComponent<BoxCollider>();

            box.enabled = true;
            box.isTrigger = false;

            // Recompute collider from renderer bounds (fixes tiny/offset colliders from GLB scale).
            var r = camObj.GetComponentInChildren<Renderer>(true);
            if (r != null)
            {
                Bounds b = r.bounds;
                foreach (var rr in camObj.GetComponentsInChildren<Renderer>(true))
                    b.Encapsulate(rr.bounds);

                box.center = camObj.transform.InverseTransformPoint(b.center);

                var s = camObj.transform.lossyScale;
                float sx = Mathf.Approximately(s.x, 0f) ? 1f : s.x;
                float sy = Mathf.Approximately(s.y, 0f) ? 1f : s.y;
                float sz = Mathf.Approximately(s.z, 0f) ? 1f : s.z;

                var local = new Vector3(
                    Mathf.Abs(b.size.x / sx),
                    Mathf.Abs(b.size.y / sy),
                    Mathf.Abs(b.size.z / sz)
                );

                local.x = Mathf.Clamp(local.x, 0.05f, 200f);
                local.y = Mathf.Clamp(local.y, 0.05f, 200f);
                local.z = Mathf.Clamp(local.z, 0.05f, 200f);

                box.size = local;
            }
            else
            {
                // Fallback: decent-sized pickup box
                box.center = Vector3.zero;
                box.size = new Vector3(0.4f, 0.25f, 0.4f);
            }
        }
        catch { }
    }

    private static GameObject FindCameraPickupCandidate()
    {
        var exact = GameObject.Find("camera");
        if (exact != null) return exact;

        // Search inactive/disabled objects as well (scene props are sometimes disabled by default).
        try
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t == null) continue;
                var go = t.gameObject;
                if (go == null) continue;
                if (!go.scene.IsValid()) continue;
                if (go.GetComponentInChildren<Camera>(true) != null) continue;
                if (go.transform.root != null && string.Equals(go.transform.root.name, "Player", System.StringComparison.OrdinalIgnoreCase)) continue;

                if (string.Equals(go.name, "camera", System.StringComparison.OrdinalIgnoreCase))
                    return go;
            }
        }
        catch { }

        // Fallback: any renderer object named like camera (but not a real Unity Camera)
        try
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t == null) continue;
                var go = t.gameObject;
                if (go == null) continue;
                if (!go.scene.IsValid()) continue;
                if (!go.activeInHierarchy) continue;
                if (go.GetComponentInChildren<Camera>(true) != null) continue;
                if (go.transform.root != null && string.Equals(go.transform.root.name, "Player", System.StringComparison.OrdinalIgnoreCase)) continue;

                var name = go.name;
                if (string.IsNullOrEmpty(name)) continue;
                if (name.IndexOf("camera", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (go.GetComponentInChildren<Renderer>(true) == null) continue;

                return go;
            }
        }
        catch { }

        return null;
    }

    private void EnsureElevatorFullRuntime()
    {
        if (!fixElevatorCabinFloors) return;

        try
        {
            var bootstrap = FindObjectOfType<ElevatorRuntimeBootstrap>(true);
            if (bootstrap == null)
            {
                var go = new GameObject("ElevatorRuntimeBootstrap");
                bootstrap = go.AddComponent<ElevatorRuntimeBootstrap>();
            }
            bootstrap.Setup();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[CodexRuntimeSanity] Elevator bootstrap failed: " + e.Message);
        }
    }
}
