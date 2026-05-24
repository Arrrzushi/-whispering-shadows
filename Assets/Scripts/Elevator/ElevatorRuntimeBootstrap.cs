using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using WhisperingShadows.Interaction;

/// <summary>
/// Comprehensive runtime elevator setup.
/// Finds all lift_model* roots, wires door BONES for smooth sliding animation,
/// adds colliders/buttons/indicators/system.
/// Called by CodexRuntimeSanity at game start.
///
/// Door structure (Sketchfab GLB):
///   Armature / Object_77 / _rootJoint
///     ├─ Bone_00        (left door bone)
///     └─ Bone.002_01    (right door bone)
///   Object_84 [SkinnedMeshRenderer] — left door mesh (driven by bones)
///   Object_86 [SkinnedMeshRenderer] — right door mesh (driven by bones)
///
/// We slide the BONES, which smoothly moves the skinned door meshes.
/// The original door meshes stay visible — no proxies, no baking.
/// </summary>
[DefaultExecutionOrder(-900)]
public class ElevatorRuntimeBootstrap : MonoBehaviour
{
    private const string LEFT_DOOR_MESH = "Object_84";
    private const string RIGHT_DOOR_MESH = "Object_86";
    private const string LEFT_BONE_NAME = "Bone_00";
    private const string RIGHT_BONE_NAME = "Bone.002_01";

    private bool _setupDone;

    private void Start()
    {
        if (!_setupDone) Setup();
    }

    public void Setup()
    {
        if (_setupDone) return;
        _setupDone = true;
        try { DoSetup(); }
        catch (Exception e) { Debug.LogWarning("[ElevatorBootstrap] Setup failed: " + e); }
    }

    private void DoSetup()
    {
        // 1. Find all lift roots
        var roots = new List<GameObject>();
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            var scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded) continue;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                var n = root.name;
                if (n.StartsWith("lift_model", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("lift ", StringComparison.OrdinalIgnoreCase) ||
                    n.Equals("lift", StringComparison.OrdinalIgnoreCase))
                    roots.Add(root);
            }
        }

        if (roots.Count == 0) { Debug.Log("[ElevatorBootstrap] No lift objects found."); return; }
        roots.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));

        // 2. ElevatorSystem
        var sys = ElevatorSystem.Instance ?? FindObjectOfType<ElevatorSystem>(true);
        if (sys == null)
        {
            var go = new GameObject("ElevatorSystem");
            sys = go.AddComponent<ElevatorSystem>();
        }

        // 3. Set up each lift
        var rigs = new List<ElevatorFloorRig>();
        for (int i = 0; i < roots.Count; i++)
        {
            var rig = SetupOneLift(roots[i], i + 1, roots.Count);
            if (rig != null) rigs.Add(rig);
        }

        // 4. Register & open floor 1
        sys.RegisterFloors(rigs);
        if (rigs.Count > 0)
        {
            rigs[0].OpenDoors();
            rigs[0].Sfx?.PlayDoorOpen();
        }

        // 5. Camera shake
        SetupCameraShake();

        Debug.Log($"[ElevatorBootstrap] Setup complete — {rigs.Count} floor(s).");
    }

    // =====================================================================
    private ElevatorFloorRig SetupOneLift(GameObject lift, int floor, int totalFloors)
    {
        var rig = lift.GetComponent<ElevatorFloorRig>();
        if (rig == null) rig = lift.AddComponent<ElevatorFloorRig>();
        rig.SetFloorNumber(floor);

        // Find door BONES for sliding (not the mesh objects!)
        Transform leftBone, rightBone;
        FindDoorBones(lift, out leftBone, out rightBone);

        // Wire door slide to bones
        var doorSlide = SetupDoorSlide(lift, leftBone, rightBone);
        if (doorSlide != null) rig.SetDoor(doorSlide);

        // Add physical colliders on the MESH objects (Object_84/Object_86) to block player.
        // Add interaction trigger + callable on the BONES (they move with the slide).
        var leftMeshCol = SetupDoorBlockingCollider(lift, LEFT_DOOR_MESH);
        var rightMeshCol = SetupDoorBlockingCollider(lift, RIGHT_DOOR_MESH);
        SetupDoorInteraction(leftBone, lift, LEFT_DOOR_MESH);
        SetupDoorInteraction(rightBone, lift, RIGHT_DOOR_MESH);

        // Register mesh colliders with door slide so they get toggled with animation
        if (doorSlide != null)
        {
            if (leftMeshCol != null || rightMeshCol != null)
                doorSlide.RegisterExtraDoorColliders(leftMeshCol, rightMeshCol);
        }

        // Cabin walls
        SetupCabinCollider(lift);

        // Spawn points (use original mesh positions for direction calc)
        SetupSpawns(lift, rig);

        // Buttons
        EnsureButtons(lift, totalFloors);

        // Disable old invisible triggers
        DisableChild(lift, "CallTrigger");
        DisableChild(lift, "CabinButtons");

        // SFX
        var sfx = lift.GetComponentInChildren<ElevatorSfx>(true);
        if (sfx == null) sfx = lift.AddComponent<ElevatorSfx>();
        sfx.SetClips(
            Resources.Load<AudioClip>("Audio/Elevator/elevetoropen"),
            Resources.Load<AudioClip>("Audio/Elevator/elevetoropen"),
            Resources.Load<AudioClip>("Audio/Elevator/elevetording"),
            Resources.Load<AudioClip>("Audio/Elevator/elevetorbuttonpress"),
            Resources.Load<AudioClip>("Audio/Elevator/motorloop")
        );
        rig.SetSfx(sfx);

        // Fix cabin lights bleeding through walls — reduce range, enable shadows
        foreach (var light in lift.GetComponentsInChildren<Light>(true))
        {
            if (light.range > 3f) light.range = 3f;
            light.shadows = LightShadows.Soft;
        }

        Debug.Log($"[ElevatorBootstrap] Floor {floor}: {lift.name} — " +
                  $"leftBone={leftBone?.name}, rightBone={rightBone?.name}");
        return rig;
    }

    // =====================================================================
    //  Find the BONE transforms that drive the door meshes
    // =====================================================================
    private void FindDoorBones(GameObject lift, out Transform leftBone, out Transform rightBone)
    {
        leftBone = null;
        rightBone = null;

        // Primary: find bones by name
        leftBone = FindDeep(lift.transform, LEFT_BONE_NAME);
        rightBone = FindDeep(lift.transform, RIGHT_BONE_NAME);

        if (leftBone != null && rightBone != null)
        {
            Debug.Log($"[ElevatorBootstrap] Found door bones by name: {leftBone.name}, {rightBone.name}");
            return;
        }

        // Fallback: find bones via SkinnedMeshRenderer.bones array
        var leftMesh = FindDeep(lift.transform, LEFT_DOOR_MESH);
        var rightMesh = FindDeep(lift.transform, RIGHT_DOOR_MESH);

        if (leftMesh != null && leftBone == null)
        {
            var smr = leftMesh.GetComponent<SkinnedMeshRenderer>();
            if (smr != null && smr.bones != null && smr.bones.Length > 0)
            {
                // Find the bone with most offset from root (likely the door-specific bone)
                leftBone = FindDoorBoneFromSMR(smr);
            }
        }

        if (rightMesh != null && rightBone == null)
        {
            var smr = rightMesh.GetComponent<SkinnedMeshRenderer>();
            if (smr != null && smr.bones != null && smr.bones.Length > 0)
            {
                rightBone = FindDoorBoneFromSMR(smr);
                // Make sure we don't use the same bone for both doors
                if (rightBone == leftBone)
                    rightBone = FindAlternateBone(smr, leftBone);
            }
        }

        if (leftBone != null && rightBone != null)
            Debug.Log($"[ElevatorBootstrap] Found door bones via SMR: {leftBone.name}, {rightBone.name}");
        else
            Debug.LogWarning($"[ElevatorBootstrap] Could not find door bones for {lift.name}!");
    }

    private static Transform FindDoorBoneFromSMR(SkinnedMeshRenderer smr)
    {
        // Find _rootJoint's direct children in the bones array
        // These are the actual door bones (not the root or end effectors)
        var rootBone = smr.rootBone;
        if (rootBone == null) return smr.bones.Length > 0 ? smr.bones[0] : null;

        foreach (var bone in smr.bones)
        {
            if (bone == null || bone == rootBone) continue;
            if (bone.parent == rootBone) return bone; // direct child of root = door bone
        }

        return smr.bones.Length > 1 ? smr.bones[1] : smr.bones[0];
    }

    private static Transform FindAlternateBone(SkinnedMeshRenderer smr, Transform exclude)
    {
        var rootBone = smr.rootBone;
        foreach (var bone in smr.bones)
        {
            if (bone == null || bone == exclude || bone == rootBone) continue;
            if (bone.parent == rootBone) return bone;
        }
        return null;
    }

    // =====================================================================
    //  Wire ElevatorDoorSlide to bone transforms
    // =====================================================================
    private ElevatorDoorSlide SetupDoorSlide(GameObject lift, Transform leftBone, Transform rightBone)
    {
        if (leftBone == null || rightBone == null) return null;

        var slide = lift.GetComponentInChildren<ElevatorDoorSlide>(true);
        if (slide == null)
        {
            var ctrlT = lift.transform.Find("ElevatorDoorController");
            if (ctrlT == null)
            {
                var go = new GameObject("ElevatorDoorController");
                go.transform.SetParent(lift.transform, false);
                ctrlT = go.transform;
            }
            slide = ctrlT.GetComponent<ElevatorDoorSlide>();
            if (slide == null) slide = ctrlT.gameObject.AddComponent<ElevatorDoorSlide>();
        }

        // Wire bones as the door transforms
        slide.SetDoors(leftBone, rightBone);

        // Calculate slide axis from bone positions
        // Bones are in _rootJoint local space. The direction between them is the slide axis.
        Vector3 boneDelta = rightBone.localPosition - leftBone.localPosition;
        if (boneDelta.sqrMagnitude > 0.0001f)
        {
            slide.SetSlideAxis(boneDelta.normalized);

            // Open distance in bone-local units.
            // Bones are offset ~1.8 units apart in local space.
            // We want each door to slide ~half a door width.
            // The door width in bone-local space is roughly boneDelta.magnitude.
            float boneGap = boneDelta.magnitude;
            slide.SetOpenDistance(boneGap * 0.5f);
        }

        Debug.Log($"[ElevatorBootstrap] DoorSlide wired to bones. " +
                  $"Left={leftBone.name} pos={leftBone.localPosition}, " +
                  $"Right={rightBone.name} pos={rightBone.localPosition}");
        return slide;
    }

    // =====================================================================
    //  Physical blocking collider on the door MESH object (Object_84/Object_86).
    //  This prevents the player's CharacterController from walking through.
    // =====================================================================
    private Collider SetupDoorBlockingCollider(GameObject lift, string meshName)
    {
        var doorMesh = FindDeep(lift.transform, meshName);
        if (doorMesh == null) return null;

        var existing = doorMesh.GetComponent<Collider>();
        if (existing != null) return existing;

        var box = doorMesh.gameObject.AddComponent<BoxCollider>();
        box.isTrigger = false;

        var smr = doorMesh.GetComponent<SkinnedMeshRenderer>();
        if (smr != null)
        {
            var lb = smr.localBounds;
            box.center = lb.center;
            // Ensure minimum thickness so CharacterController can't clip through
            var size = lb.size;
            size.x = Mathf.Max(size.x, 0.15f);
            size.y = Mathf.Max(size.y, 0.15f);
            size.z = Mathf.Max(size.z, 0.15f);
            box.size = size;
        }
        else
        {
            SizeBoxFromRenderer(doorMesh, box, 0.15f);
        }

        return box;
    }

    // =====================================================================
    //  Interaction trigger + callable on the door BONE (moves with the slide).
    //  A larger trigger collider for reliable raycast detection + a callable
    //  for the "Open/Close/Call Elevator" prompt.
    // =====================================================================
    private void SetupDoorInteraction(Transform bone, GameObject lift, string meshName)
    {
        if (bone == null) return;

        // Add a TRIGGER collider (larger) for interaction detection
        if (bone.GetComponent<Collider>() == null)
        {
            var trigger = bone.gameObject.AddComponent<BoxCollider>();
            trigger.isTrigger = true;

            // Size from the door mesh renderer, but make it bigger for easy interaction
            var doorMesh = FindDeep(lift.transform, meshName);
            if (doorMesh != null)
            {
                var r = doorMesh.GetComponent<Renderer>();
                if (r != null)
                {
                    var wb = r.bounds;
                    trigger.center = bone.InverseTransformPoint(wb.center);
                    var ls = bone.lossyScale;
                    float sx = Mathf.Approximately(ls.x, 0f) ? 1f : ls.x;
                    float sy = Mathf.Approximately(ls.y, 0f) ? 1f : ls.y;
                    float sz = Mathf.Approximately(ls.z, 0f) ? 1f : ls.z;
                    trigger.size = new Vector3(
                        Mathf.Max(Mathf.Abs(wb.size.x / sx), 0.3f),
                        Mathf.Max(Mathf.Abs(wb.size.y / sy), 0.3f),
                        Mathf.Max(Mathf.Abs(wb.size.z / sz), 0.3f)
                    );
                }
            }
            else
            {
                trigger.center = Vector3.zero;
                trigger.size = new Vector3(0.5f, 2.2f, 0.3f);
            }
        }

        // ElevatorDoorCallable for interaction prompts
        if (bone.GetComponent<ElevatorDoorCallable>() == null)
            bone.gameObject.AddComponent<ElevatorDoorCallable>();
    }

    // =====================================================================
    //  Cabin walls (back, left, right + floor — front OPEN)
    // =====================================================================
    private void SetupCabinCollider(GameObject lift)
    {
        DestroyChild(lift, "CabinWalls");
        DestroyChild(lift, "CabinFloorCollider");

        Bounds b;
        if (!GetCabinBounds(lift, out b)) return;

        var leftDoor = FindDeep(lift.transform, LEFT_DOOR_MESH);
        var rightDoor = FindDeep(lift.transform, RIGHT_DOOR_MESH);
        Vector3 doorDir = GetDoorDirection(b, leftDoor, rightDoor);

        float wallThick = 0.12f;
        // Keep walls shorter than full height — NO ceiling collider.
        // Full-height walls block the CharacterController when looking up.
        float height = Mathf.Clamp(b.size.y * 0.6f, 0.8f, 1.8f);

        var wallsRoot = new GameObject("CabinWalls");
        wallsRoot.transform.SetParent(lift.transform, true);
        wallsRoot.transform.position = b.center;
        wallsRoot.transform.rotation = Quaternion.identity;

        if (doorDir.x < 0.5f)
            CreateWallBox(wallsRoot.transform, "Wall+X", new Vector3(b.extents.x, 0, 0), new Vector3(wallThick, height, b.size.z));
        if (doorDir.x > -0.5f)
            CreateWallBox(wallsRoot.transform, "Wall-X", new Vector3(-b.extents.x, 0, 0), new Vector3(wallThick, height, b.size.z));
        if (doorDir.z < 0.5f)
            CreateWallBox(wallsRoot.transform, "Wall+Z", new Vector3(0, 0, b.extents.z), new Vector3(b.size.x, height, wallThick));
        if (doorDir.z > -0.5f)
            CreateWallBox(wallsRoot.transform, "Wall-Z", new Vector3(0, 0, -b.extents.z), new Vector3(b.size.x, height, wallThick));

        CreateWallBox(wallsRoot.transform, "Floor", new Vector3(0, -b.extents.y, 0), new Vector3(b.size.x, wallThick, b.size.z));
    }

    // =====================================================================
    //  Spawn points
    // =====================================================================
    private void SetupSpawns(GameObject lift, ElevatorFloorRig rig)
    {
        Bounds b;
        if (!GetCabinBounds(lift, out b)) return;

        float floorY = b.min.y + 0.15f;
        var leftDoor = FindDeep(lift.transform, LEFT_DOOR_MESH);
        var rightDoor = FindDeep(lift.transform, RIGHT_DOOR_MESH);
        Vector3 doorDir = GetDoorDirection(b, leftDoor, rightDoor);

        Transform inside = EnsureChild(lift.transform, "InsideSpawn");
        inside.position = new Vector3(b.center.x, floorY, b.center.z);
        inside.rotation = lift.transform.rotation;

        Transform outside = EnsureChild(lift.transform, "OutsideSpawn");
        outside.position = new Vector3(b.center.x, floorY, b.center.z) + doorDir * 2f;
        outside.rotation = lift.transform.rotation;

        rig.SetSpawns(inside, outside);
    }

    // =====================================================================
    //  Button binding
    // =====================================================================
    private void EnsureButtons(GameObject lift, int totalFloors)
    {
        for (int f = 1; f <= totalFloors; f++)
        {
            var btn = FindFloorButton(lift.transform, f);
            if (btn == null) continue;

            // Make button colliders large enough to hit easily with raycasts.
            // The actual button meshes are tiny cylinders — enlarge trigger zone.
            var existingCol = btn.GetComponent<Collider>();
            if (existingCol == null)
            {
                var box = btn.gameObject.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = Vector3.zero;
                box.size = new Vector3(0.4f, 0.4f, 0.4f); // generous hit zone
            }
            else if (existingCol is BoxCollider existingBox)
            {
                // Ensure minimum size for easy interaction
                var s = existingBox.size;
                s.x = Mathf.Max(s.x, 0.3f);
                s.y = Mathf.Max(s.y, 0.3f);
                s.z = Mathf.Max(s.z, 0.3f);
                existingBox.size = s;
            }

            // Also enlarge colliders on child mesh objects (the actual cylinder renderers)
            foreach (var childCol in btn.GetComponentsInChildren<BoxCollider>(true))
            {
                var s = childCol.size;
                s.x = Mathf.Max(s.x, 0.3f);
                s.y = Mathf.Max(s.y, 0.3f);
                s.z = Mathf.Max(s.z, 0.3f);
                childCol.size = s;
            }

            var trigger = btn.GetComponent<ElevatorButtonTrigger>();
            if (trigger == null)
            {
                trigger = btn.gameObject.AddComponent<ElevatorButtonTrigger>();
                trigger.ConfigureTravel(f);
            }
        }
    }

    // =====================================================================
    //  Camera shake
    // =====================================================================
    private void SetupCameraShake()
    {
        var cam = Camera.main;
        if (cam == null) return;
        if (cam.GetComponent<ElevatorCameraShake>() == null)
            cam.gameObject.AddComponent<ElevatorCameraShake>();
    }

    // =====================================================================
    //  Helpers
    // =====================================================================
    private static Vector3 GetDoorDirection(Bounds cabinBounds, Transform leftDoor, Transform rightDoor)
    {
        if (leftDoor == null || rightDoor == null) return Vector3.forward;
        Vector3 doorCenter = (leftDoor.position + rightDoor.position) * 0.5f;
        Vector3 offset = doorCenter - cabinBounds.center;
        offset.y = 0;
        if (Mathf.Abs(offset.x) > Mathf.Abs(offset.z))
            return offset.x > 0 ? Vector3.right : Vector3.left;
        return offset.z > 0 ? Vector3.forward : Vector3.back;
    }

    private static bool GetCabinBounds(GameObject lift, out Bounds b)
    {
        b = default;
        var cabinMesh = FindDeep(lift.transform, "lift_liftbase_0");
        if (cabinMesh != null)
        {
            var r = cabinMesh.GetComponent<Renderer>();
            if (r != null) { b = r.bounds; return true; }
        }
        return ComputeBounds(lift, out b);
    }

    private static void DisableChild(GameObject lift, string name)
    {
        var t = lift.transform.Find(name);
        if (t != null) t.gameObject.SetActive(false);
    }

    private static void DestroyChild(GameObject parent, string childName)
    {
        var t = parent.transform.Find(childName);
        if (t != null) Destroy(t.gameObject);
    }

    private static Transform EnsureChild(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t != null) return t;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static Transform FindDeep(Transform root, string exactName)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t != null && string.Equals(t.name, exactName, StringComparison.OrdinalIgnoreCase))
                return t;
        }
        return null;
    }

    private static Transform FindFloorButton(Transform root, int floorNum)
    {
        var pattern = $@"^floor\s*[_\-\.]?\s*{floorNum}\s*$";
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t == root || string.IsNullOrEmpty(t.name)) continue;
            if (!Regex.IsMatch(t.name, pattern, RegexOptions.IgnoreCase)) continue;
            if (t.GetComponentInChildren<Renderer>(true) != null) return t;
        }
        return null;
    }

    private static bool ComputeBounds(GameObject lift, out Bounds b)
    {
        b = default;
        var renderers = lift.GetComponentsInChildren<Renderer>(true);
        bool first = true;
        foreach (var r in renderers)
        {
            if (r == null) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return !first;
    }

    private static void SizeBoxFromRenderer(Transform t, BoxCollider box, float minThickness)
    {
        var r = t.GetComponent<Renderer>();
        if (r == null) r = t.GetComponentInChildren<Renderer>(true);
        if (r != null)
        {
            var wb = r.bounds;
            box.center = t.InverseTransformPoint(wb.center);
            var ls = t.lossyScale;
            float sx = Mathf.Approximately(ls.x, 0f) ? 1f : ls.x;
            float sy = Mathf.Approximately(ls.y, 0f) ? 1f : ls.y;
            float sz = Mathf.Approximately(ls.z, 0f) ? 1f : ls.z;
            box.size = new Vector3(
                Mathf.Max(Mathf.Abs(wb.size.x / sx), minThickness),
                Mathf.Max(Mathf.Abs(wb.size.y / sy), minThickness),
                Mathf.Max(Mathf.Abs(wb.size.z / sz), minThickness)
            );
        }
        else
        {
            box.center = Vector3.zero;
            box.size = new Vector3(0.3f, 2.2f, 0.15f);
        }
    }

    private static void CreateWallBox(Transform parent, string name, Vector3 localPos, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = false;
        box.center = Vector3.zero;
        box.size = size;
    }
}
