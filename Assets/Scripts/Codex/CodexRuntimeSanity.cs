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

    [Header("Performance")]
    [Tooltip("Strip stack traces from Log/Warning messages. Unity builds a full managed stack trace for EVERY log line, which is extremely expensive. When something spams logs every frame (URP shadow-atlas overflow, NavMesh warnings) this is what freezes the editor. Errors keep their stack trace so real bugs are still debuggable.")]
    [SerializeField] private bool stripLogStackTraces = true;

    private void Start()
    {
        if (stripLogStackTraces)
        {
            // ExtractStackTrace() is the real cost behind per-frame log spam freezing the editor.
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            // Keep Error stack traces — real exceptions should stay debuggable.
        }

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
        EnsureChildGhostRuntime();
        EnsurePlayerStanceRuntime();
        EnsureBedHideSpots();
        FixShadowOverload();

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
            var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
            int added = 0;

            foreach (var t in allTransforms)
            {
                if (t == null || !t.gameObject.scene.IsValid()) continue;
                if (!t.name.StartsWith("Demo_Ghost")) continue;

                var go = t.gameObject;
                float y = go.transform.position.y;
                int floor = y < -7f ? 1 : y < -4f ? 2 : y < -1f ? 3 : 4;

                if (floor != 1)
                {
                    go.SetActive(false);
                    continue;
                }

                var patrol = go.GetComponent("WaypointPatrol") as MonoBehaviour;
                if (patrol == null)
                    patrol = go.GetComponent<StealthGame.WaypointPatrol>() as MonoBehaviour;
                if (patrol != null)
                    patrol.enabled = false;

                var rb = go.GetComponent<Rigidbody>();
                if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

                foreach (var col in go.GetComponentsInChildren<Collider>(true))
                    col.isTrigger = true;

                if (go.GetComponent<UnityEngine.AI.NavMeshAgent>() == null)
                {
                    var agent = go.AddComponent<UnityEngine.AI.NavMeshAgent>();
                    agent.radius = 0.15f;
                    agent.height = 1.8f;
                    agent.obstacleAvoidanceType = UnityEngine.AI.ObstacleAvoidanceType.NoObstacleAvoidance;
                }

                if (go.GetComponent<CodexGhostBrain>() == null)
                {
                    go.AddComponent<CodexGhostBrain>();
                    added++;
                }

                if (go.GetComponent<CodexGhostDoorOpener>() == null)
                    go.AddComponent<CodexGhostDoorOpener>();
            }

            if (added > 0)
                Debug.Log("[CodexRuntimeSanity] Added CodexGhostBrain to " + added + " ghost(s).");
        }
        catch { }
    }

    private void EnsureChildGhostRuntime()
    {
        try
        {
            var kids = FindObjectsOfType<CodexChildGhost>(true);
            if (kids == null || kids.Length == 0) return;
            Debug.Log("[CodexRuntimeSanity] Found " + kids.Length + " child ghost(s) — they manage their own movement.");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[CodexRuntimeSanity] Child ghost setup failed: " + e.Message);
        }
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
            if (GetComponent<CodexVisionBlur>() == null)
                gameObject.AddComponent<CodexVisionBlur>();
            if (GetComponent<CodexFloorGateSystem>() == null)
                gameObject.AddComponent<CodexFloorGateSystem>();
            if (GetComponent<CodexJournalUI>() == null)
                gameObject.AddComponent<CodexJournalUI>();
            if (GetComponent<CodexHauntDirector>() == null)
                gameObject.AddComponent<CodexHauntDirector>();
            if (GetComponent<CodexTerraceEscape>() == null)
                gameObject.AddComponent<CodexTerraceEscape>();
            if (GetComponent<WhisperingShadows.Systems.Inventory>() == null)
                gameObject.AddComponent<WhisperingShadows.Systems.Inventory>();
            if (GetComponent<CodexFloorCuller>() == null)
                gameObject.AddComponent<CodexFloorCuller>();

            // Floor 3/4 systems — additive, never touch F1/F2 components or NavMesh.
            if (GetComponent<CodexHeldItemSwap>() == null)
                gameObject.AddComponent<CodexHeldItemSwap>();
            if (GetComponent<CodexHandInventoryHUD>() == null)
                gameObject.AddComponent<CodexHandInventoryHUD>();
            if (GetComponent<CodexMeatHolder>() == null)
                gameObject.AddComponent<CodexMeatHolder>();
            if (GetComponent<CodexMeatThrowable>() == null)
                gameObject.AddComponent<CodexMeatThrowable>();
        }
        catch { }

        EnsureFloor34Singletons();
        return;
    }

    private void EnsureFloor34Singletons()
    {
        try
        {
            if (FindObjectOfType<CodexSlowElevator>() == null)
            {
                var go = new GameObject("Codex_SlowElevator");
                go.AddComponent<CodexSlowElevator>();
            }
            if (FindObjectOfType<CodexFloor4DarkDirector>() == null)
            {
                var go = new GameObject("Codex_Floor4DarkDirector");
                go.AddComponent<CodexFloor4DarkDirector>();
            }
            if (FindObjectOfType<CodexFloor4RoomLock>() == null)
            {
                var go = new GameObject("Codex_Floor4RoomLock");
                go.AddComponent<CodexFloor4RoomLock>();
            }
            if (FindObjectOfType<CodexWinDirector>() == null)
            {
                var go = new GameObject("Codex_WinDirector");
                go.AddComponent<CodexWinDirector>();
            }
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

    private void EnsureBedHideSpots()
    {
        try
        {
            var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
            int added = 0;
            foreach (var t in allTransforms)
            {
                if (t == null || !t.gameObject.scene.IsValid()) continue;
                var n = t.name;
                if (string.IsNullOrEmpty(n)) continue;

                // Only match actual bed objects, not child parts like "BedBedding" or "BedFrame_Leg"
                bool isBed = string.Equals(n, "Bed", System.StringComparison.OrdinalIgnoreCase)
                          || n.StartsWith("Bed_", System.StringComparison.OrdinalIgnoreCase)
                          || n.StartsWith("P_Bed", System.StringComparison.OrdinalIgnoreCase)
                          || n.StartsWith("Prop_Bed", System.StringComparison.OrdinalIgnoreCase)
                          || string.Equals(n, "Bed(Clone)", System.StringComparison.OrdinalIgnoreCase);
                if (!isBed) continue;

                // Skip if a parent already has the interactable (don't add to child parts)
                if (t.GetComponentInParent<CodexBedHideInteractable>() != null) continue;

                var renderer = t.GetComponentInChildren<Renderer>(true);
                if (renderer == null) continue;

                var go = t.gameObject;

                // Trigger collider for E-key interaction
                bool hasTrigger = false;
                foreach (var c in go.GetComponents<Collider>())
                    if (c.isTrigger) hasTrigger = true;
                if (!hasTrigger)
                {
                    var trigger = go.AddComponent<BoxCollider>();
                    trigger.isTrigger = true;
                    trigger.size = new Vector3(1.5f, 0.6f, 2f);
                    trigger.center = Vector3.up * 0.3f;
                }

                if (go.GetComponent<CodexBedHideInteractable>() == null)
                {
                    go.AddComponent<CodexBedHideInteractable>();
                    added++;
                    Debug.Log("[CodexRuntimeSanity] Bed hide spot: " + go.name + " at " + go.transform.position);
                }
            }

            if (added > 0)
                Debug.Log("[CodexRuntimeSanity] Added bed hide spots to " + added + " bed(s).");
            else
                Debug.LogWarning("[CodexRuntimeSanity] Found 0 bed objects for hide spots.");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[CodexRuntimeSanity] Bed setup failed: " + e.Message);
        }
    }

    private static void FixShadowOverload()
    {
        var lights = FindObjectsOfType<Light>(true);
        int disabled = 0;
        foreach (var light in lights)
        {
            if (light == null) continue;
            if (light.type == LightType.Directional) continue;
            if (light.shadows == LightShadows.None) continue;

            light.shadows = LightShadows.None;
            disabled++;
        }

        if (disabled > 0)
            Debug.Log($"[CodexRuntimeSanity] Disabled shadows on {disabled} point/spot lights to fix shadow atlas overflow.");
    }
}
