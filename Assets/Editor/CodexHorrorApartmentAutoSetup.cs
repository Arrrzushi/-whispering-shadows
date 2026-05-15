using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using WhisperingShadows;
using WhisperingShadows.Interaction;
using WhisperingShadows.Interactables;
using WhisperingShadows.Player;
using WhisperingShadows.UI;

public static class CodexHorrorApartmentAutoSetup
{
    [MenuItem("Tools/Codex/Horror Apartment/Auto Setup (Player + Camera + Audio)")]
    public static void AutoSetup()
    {
        var player = FindPlayer();
        if (player == null)
        {
            Debug.LogWarning("[CodexHorrorApartmentAutoSetup] Could not find Player. (Expected tag 'Player' or a PlayerController in scene.)");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Codex Horror Apartment Auto Setup");
        int group = Undo.GetCurrentGroup();

        var primaryCam = FixDuplicateMainCameras(player);
        TryStep("SetupPlayerScripts", () => SetupPlayerScripts(player));
        TryStep("AssignAudio", () => AssignAudio(player));
        TryStep("SetupCameraPickup", () => SetupCameraPickup(player));
        TryStep("EnsureHingedDoors", EnsureHingedDoors);
        TryStep("AssignDoorAudio", AssignDoorAudio); // for SlidingDoor (if any)
        TryStep("EnsureInteractPrompt", () => EnsureInteractPrompt(primaryCam));
        TryStep("EnsureIconImportSettings", EnsureIconImportSettings);
        TryStep("AssignPromptIcons", AssignPromptIcons);
        TryStep("AssignPhotoHudIcons", () => AssignPhotoHudIcons(player));

        if (primaryCam != null)
            Debug.Log($"[CodexHorrorApartmentAutoSetup] Primary camera: {GetPath(primaryCam.transform)}");

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Debug.Log("[CodexHorrorApartmentAutoSetup] Done. Run Tools/Codex/Scene/Print Player + Camera Summary to verify.");
    }

    private static void TryStep(string name, Action action)
    {
        try { action?.Invoke(); }
        catch (Exception e)
        {
            Debug.LogWarning($"[CodexHorrorApartmentAutoSetup] Step '{name}' failed: {e.Message}");
        }
    }

    private static GameObject FindPlayer()
    {
        try
        {
            var tagged = GameObject.FindGameObjectWithTag("Player");
            if (tagged != null) return tagged;
        }
        catch
        {
            // ignore missing tag
        }

        var controller = UnityEngine.Object.FindObjectOfType<PlayerController>(true);
        return controller != null ? controller.gameObject : null;
    }

    private static Camera FixDuplicateMainCameras(GameObject player)
    {
        if (player == null) return null;

        var playerCams = player.GetComponentsInChildren<Camera>(true);
        Camera primary = ChoosePrimaryPlayerCamera(playerCams);

        if (primary != null)
        {
            Undo.RecordObject(primary, "Enable Primary Camera");
            primary.enabled = true;

            Undo.RecordObject(primary.gameObject, "Tag Primary Camera");
            primary.gameObject.tag = "MainCamera";

            var listener = primary.GetComponent<AudioListener>();
            if (listener == null)
                listener = Undo.AddComponent<AudioListener>(primary.gameObject);

            listener.enabled = true;

            var pc = player.GetComponent<PlayerController>();
            if (pc != null)
            {
                Undo.RecordObject(pc, "Assign PlayerController Camera Transform");
                pc.cameraTransform = primary.transform;
                EditorUtility.SetDirty(pc);
            }
        }

        foreach (var c in playerCams)
        {
            if (c == null) continue;
            if (c == primary) continue;

            Undo.RecordObject(c, "Disable Extra Player Camera");
            c.enabled = false;

            Undo.RecordObject(c.gameObject, "Untag Extra Player Camera");
            if (c.gameObject.CompareTag("MainCamera"))
                c.gameObject.tag = "Untagged";

            var l = c.GetComponent<AudioListener>();
            if (l != null) l.enabled = false;

            Undo.RecordObject(c.gameObject, "Deactivate Extra Player Camera GO");
            c.gameObject.SetActive(false);
        }

        var allCams = UnityEngine.Object.FindObjectsOfType<Camera>(true);
        foreach (var cam in allCams)
        {
            if (cam == null) continue;
            if (cam == primary) continue;
            if (!cam.gameObject.CompareTag("MainCamera")) continue;

            Undo.RecordObject(cam, "Disable Extra MainCamera");
            cam.enabled = false;

            Undo.RecordObject(cam.gameObject, "Untag Extra MainCamera");
            cam.gameObject.tag = "Untagged";

            var l = cam.GetComponent<AudioListener>();
            if (l != null) l.enabled = false;

            Undo.RecordObject(cam.gameObject, "Deactivate Extra MainCamera GO");
            cam.gameObject.SetActive(false);
        }

        return primary;
    }

    private static Camera ChoosePrimaryPlayerCamera(Camera[] cams)
    {
        if (cams == null || cams.Length == 0) return null;

        var exact = cams.FirstOrDefault(c => c != null && string.Equals(c.name, "PlayerCamera", StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact;

        var enabled = cams.FirstOrDefault(c => c != null && c.enabled);
        if (enabled != null) return enabled;

        return cams.FirstOrDefault(c => c != null);
    }

    private static void SetupPlayerScripts(GameObject player)
    {
        if (player == null) return;

        if (player.GetComponent<CodexRuntimeSanity>() == null)
            Undo.AddComponent<CodexRuntimeSanity>(player);

        if (player.GetComponent<CodexSpawnInRoom>() == null)
            Undo.AddComponent<CodexSpawnInRoom>(player);

        if (player.GetComponent<CodexPlayerAudioRig>() == null)
            Undo.AddComponent<CodexPlayerAudioRig>(player);

        if (player.GetComponent<CodexPhotoCameraController>() == null)
            Undo.AddComponent<CodexPhotoCameraController>(player);
    }

    private static void AssignAudio(GameObject player)
    {
        var walking = LoadClip("Assets/Audio/Player/walking.mp3");
        var breathing = LoadClip("Assets/Audio/Player/guy_breathing.mp3");
        var heartbeat = LoadClip("Assets/Audio/Player/heartbeat.mp3");
        var background = LoadClip("Assets/Audio/Player/horror_background.mp3");
        var shutter = LoadClip("Assets/Audio/Player/camera_shutter.mp3");

        var rig = player.GetComponent<CodexPlayerAudioRig>();
        if (rig != null)
        {
            Undo.RecordObject(rig, "Assign Player Audio Clips");
            var so = new SerializedObject(rig);
            so.FindProperty("walkingLoop").objectReferenceValue = walking;
            so.FindProperty("breathingLoop").objectReferenceValue = breathing;
            so.FindProperty("heartbeatLoop").objectReferenceValue = heartbeat;
            so.FindProperty("backgroundLoop").objectReferenceValue = background;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(rig);
        }

        var photo = player.GetComponent<CodexPhotoCameraController>();
        if (photo != null)
        {
            Undo.RecordObject(photo, "Assign Shutter Clip");
            var so = new SerializedObject(photo);
            so.FindProperty("shutterClip").objectReferenceValue = shutter;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(photo);
        }
    }

    private static void SetupCameraPickup(GameObject player)
    {
        var room = GameObject.Find("P_Module_DoorRoom_01 (6)");
        var camObj = GameObject.Find("camera");

        if (camObj == null)
        {
            Debug.LogWarning("[CodexHorrorApartmentAutoSetup] Could not find camera pickup object named 'camera'.");
            return;
        }

        if (room != null && camObj.transform.parent != room.transform)
        {
            var pos = camObj.transform.position;
            var rot = camObj.transform.rotation;

            Undo.RecordObject(camObj.transform, "Parent Camera Under Room");
            camObj.transform.SetParent(room.transform, true);
            camObj.transform.SetPositionAndRotation(pos, rot);
        }

        EnsureBoxCollider(camObj);

        if (camObj.GetComponent<CodexCameraPickupInteractable>() == null)
            Undo.AddComponent<CodexCameraPickupInteractable>(camObj);
    }

    private static void EnsureBoxCollider(GameObject go)
    {
        if (go == null) return;
        if (go.GetComponentInChildren<Collider>(true) != null) return;

        var box = Undo.AddComponent<BoxCollider>(go);
        box.isTrigger = false;

        var r = go.GetComponentInChildren<Renderer>(true);
        if (r == null)
        {
            box.center = Vector3.zero;
            box.size = new Vector3(0.3f, 0.3f, 0.3f);
            return;
        }

        Bounds b = r.bounds;
        foreach (var rr in go.GetComponentsInChildren<Renderer>(true))
            b.Encapsulate(rr.bounds);

        box.center = go.transform.InverseTransformPoint(b.center);
        box.size = ToLocalSize(go.transform, b.size);
        box.size = new Vector3(
            Mathf.Clamp(box.size.x, 0.05f, 2f),
            Mathf.Clamp(box.size.y, 0.05f, 2f),
            Mathf.Clamp(box.size.z, 0.05f, 2f)
        );
    }

    private static Vector3 ToLocalSize(Transform t, Vector3 worldSize)
    {
        var s = t.lossyScale;
        float sx = Mathf.Approximately(s.x, 0f) ? 1f : s.x;
        float sy = Mathf.Approximately(s.y, 0f) ? 1f : s.y;
        float sz = Mathf.Approximately(s.z, 0f) ? 1f : s.z;
        return new Vector3(
            Mathf.Abs(worldSize.x / sx),
            Mathf.Abs(worldSize.y / sy),
            Mathf.Abs(worldSize.z / sz)
        );
    }

    private static void AssignDoorAudio()
    {
        var open = LoadClip("Assets/Audio/Player/door_open.mp3");
        var close = LoadClip("Assets/Audio/Player/door_close.mp3");

        if (open == null || close == null)
        {
            Debug.LogWarning("[CodexHorrorApartmentAutoSetup] Missing door clips in Assets/Audio/Player/ (door_open.mp3 / door_close.mp3).");
            return;
        }

        var doors = UnityEngine.Object.FindObjectsOfType<SlidingDoor>(true);
        int applied = 0;

        foreach (var d in doors)
        {
            if (d == null) continue;

            Undo.RecordObject(d, "Assign Door Audio");
            var so = new SerializedObject(d);
            so.FindProperty("openSound").objectReferenceValue = open;
            so.FindProperty("closeSound").objectReferenceValue = close;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(d);
            applied++;
        }

        Debug.Log($"[CodexHorrorApartmentAutoSetup] Door audio applied to {applied} SlidingDoor(s).");
    }

    private static void EnsureHingedDoors()
    {
        var openSfx = LoadClip("Assets/Audio/Player/door_open.mp3");
        var closeSfx = LoadClip("Assets/Audio/Player/door_close.mp3");
        var openIcon = LoadSprite("Assets/UI/Icons/door_open.png");
        var closeIcon = LoadSprite("Assets/UI/Icons/door_close.png");

        var hinges = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(go => go != null)
            .Where(go => go.scene.IsValid())
            .Where(go => !EditorUtility.IsPersistent(go))
            .Where(go => go.name.EndsWith("_Hinge", StringComparison.OrdinalIgnoreCase))
            .Where(go => go.name.IndexOf("doorroom", StringComparison.OrdinalIgnoreCase) < 0)
            .ToArray();

        int added = 0;
        foreach (var hinge in hinges)
        {
            if (hinge == null) continue;
            if (hinge.transform.childCount == 0) continue;

            // Only add if there isn't already an interactable somewhere here.
            var existing = hinge.GetComponent<IInteractable>();
            if (existing != null) continue;

            var hd = hinge.GetComponent<HingedDoorInteractable>();
            if (hd == null)
                hd = Undo.AddComponent<HingedDoorInteractable>(hinge);

            Undo.RecordObject(hd, "Assign Hinged Door Audio/Icons");
            var so = new SerializedObject(hd);
            SetObjectRef(so, "openSound", openSfx, "HingedDoorInteractable.openSound");
            SetObjectRef(so, "closeSound", closeSfx, "HingedDoorInteractable.closeSound");
            SetObjectRef(so, "openIcon", openIcon, "HingedDoorInteractable.openIcon");
            SetObjectRef(so, "closeIcon", closeIcon, "HingedDoorInteractable.closeIcon");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hd);
            added++;
        }

        Debug.Log($"[CodexHorrorApartmentAutoSetup] Hinged doors ensured: {added}/{hinges.Length} hinge(s).");
    }

    private static void EnsureInteractPrompt(Camera primaryCam)
    {
        if (primaryCam == null) return;

        var interactor = primaryCam.GetComponent<PlayerInteractor>();
        if (interactor == null)
        {
            interactor = Undo.AddComponent<PlayerInteractor>(primaryCam.gameObject);
        }
        if (interactor == null)
        {
            Debug.LogWarning("[CodexHorrorApartmentAutoSetup] Failed to add/find PlayerInteractor on primary camera.");
            return;
        }

        Canvas canvas = UnityEngine.Object.FindObjectOfType<Canvas>(true);
        if (canvas == null)
        {
            var canvasGo = new GameObject("Canvas");
            Undo.RegisterCreatedObjectUndo(canvasGo, "Create Canvas");
            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
        }

        var prompt = canvas.GetComponentInChildren<InteractPromptUI>(true);
        if (prompt == null)
        {
            var setup = canvas.gameObject.GetComponent<InteractPromptSetup>();
            if (setup == null) setup = Undo.AddComponent<InteractPromptSetup>(canvas.gameObject);
            setup.CreateInteractPrompt();
            prompt = canvas.GetComponentInChildren<InteractPromptUI>(true);
        }

        if (prompt != null)
        {
            Undo.RecordObject(interactor, "Assign Prompt UI");
            var so = new SerializedObject(interactor);
            SetObjectRef(so, "promptUI", prompt, "PlayerInteractor.promptUI");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(interactor);
        }
    }

    private static void EnsureIconImportSettings()
    {
        var paths = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/UI/Icons" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith(".png"))
            .ToArray();

        foreach (var path in paths)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.alphaIsTransparency) { importer.alphaIsTransparency = false; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }

            if (changed) importer.SaveAndReimport();
        }
    }

    private static void AssignPromptIcons()
    {
        var keyIcon = LoadSprite("Assets/UI/Icons/key_black.png");
        var cameraPickupIcon = LoadSprite("Assets/UI/Icons/camera_pickup.png");
        var doorOpenIcon = LoadSprite("Assets/UI/Icons/door_open.png");
        var doorCloseIcon = LoadSprite("Assets/UI/Icons/door_close.png");

        foreach (var key in UnityEngine.Object.FindObjectsOfType<KeyItem>(true))
        {
            if (key == null) continue;
            if (keyIcon == null) break;
            try
            {
                Undo.RecordObject(key, "Assign Key Icon");
                var so = new SerializedObject(key);
                SetObjectRef(so, "promptIcon", keyIcon, "KeyItem.promptIcon");
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(key);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CodexHorrorApartmentAutoSetup] Failed assigning KeyItem icon: " + e.Message);
            }
        }

        foreach (var cam in UnityEngine.Object.FindObjectsOfType<CodexCameraPickupInteractable>(true))
        {
            if (cam == null) continue;
            if (cameraPickupIcon == null) break;
            try
            {
                Undo.RecordObject(cam, "Assign Camera Pickup Icon");
                var so = new SerializedObject(cam);
                SetObjectRef(so, "promptIcon", cameraPickupIcon, "CodexCameraPickupInteractable.promptIcon");
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(cam);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CodexHorrorApartmentAutoSetup] Failed assigning camera pickup icon: " + e.Message);
            }
        }

        foreach (var door in UnityEngine.Object.FindObjectsOfType<SlidingDoor>(true))
        {
            if (door == null) continue;
            try
            {
                Undo.RecordObject(door, "Assign Door Icons");
                var so = new SerializedObject(door);
                SetObjectRef(so, "openIcon", doorOpenIcon, "SlidingDoor.openIcon");
                SetObjectRef(so, "closeIcon", doorCloseIcon, "SlidingDoor.closeIcon");
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(door);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CodexHorrorApartmentAutoSetup] Failed assigning SlidingDoor icons: " + e.Message);
            }
        }

        foreach (var door in UnityEngine.Object.FindObjectsOfType<HingedDoorInteractable>(true))
        {
            if (door == null) continue;
            try
            {
                Undo.RecordObject(door, "Assign Hinged Door Icons");
                var so = new SerializedObject(door);
                SetObjectRef(so, "openIcon", doorOpenIcon, "HingedDoorInteractable.openIcon");
                SetObjectRef(so, "closeIcon", doorCloseIcon, "HingedDoorInteractable.closeIcon");
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(door);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CodexHorrorApartmentAutoSetup] Failed assigning HingedDoor icons: " + e.Message);
            }
        }
    }

    private static void AssignPhotoHudIcons(GameObject player)
    {
        if (player == null) return;
        var photo = player.GetComponent<CodexPhotoCameraController>();
        if (photo == null) return;

        var viewfinder = LoadSprite("Assets/UI/Icons/viewfinder_frame.png");
        var shutter = LoadSprite("Assets/UI/Icons/shutter_left.png");
        var camera = LoadSprite("Assets/UI/Icons/camera_icon.png");

        Undo.RecordObject(photo, "Assign Photo HUD Icons");
        var so = new SerializedObject(photo);
        SetObjectRef(so, "viewfinderFrameSprite", viewfinder, "CodexPhotoCameraController.viewfinderFrameSprite");
        SetObjectRef(so, "shutterIconSprite", shutter, "CodexPhotoCameraController.shutterIconSprite");
        SetObjectRef(so, "cameraIconSprite", camera, "CodexPhotoCameraController.cameraIconSprite");
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(photo);
    }

    private static void SetObjectRef(SerializedObject so, string propertyName, UnityEngine.Object value, string context)
    {
        if (so == null) return;
        var prop = so.FindProperty(propertyName);
        if (prop == null)
        {
            Debug.LogWarning($"[CodexHorrorApartmentAutoSetup] Missing serialized property '{propertyName}' on {context} (script may be outdated).");
            return;
        }

        prop.objectReferenceValue = value;
    }

    private static AudioClip LoadClip(string assetPath)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        if (clip == null)
            Debug.LogWarning($"[CodexHorrorApartmentAutoSetup] Missing AudioClip at '{assetPath}'.");
        return clip;
    }

    private static Sprite LoadSprite(string assetPath)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (sprite == null)
            Debug.LogWarning($"[CodexHorrorApartmentAutoSetup] Missing Sprite at '{assetPath}'. Is it imported as Sprite?");
        return sprite;
    }

    private static string GetPath(Transform t)
    {
        if (t == null) return "<null>";
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }
}
