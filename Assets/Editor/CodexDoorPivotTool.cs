using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class CodexDoorPivotTool
{
    [MenuItem("Tools/Codex/Doors/Create Hinge Pivot (Selected)")]
    public static void CreateHingeForSelected()
    {
        var selected = Selection.transforms;
        if (selected == null || selected.Length == 0)
        {
            Debug.LogWarning("No objects selected. Select one or more door GameObjects in the Hierarchy.");
            return;
        }

        int processed = 0;
        foreach (var t in selected)
        {
            if (t == null) continue;
            if (TryCreateHingePivotForDoor(t.gameObject, out var message))
                processed++;
            else if (!string.IsNullOrWhiteSpace(message))
                Debug.LogWarning(message);
        }

        Debug.Log($"[CodexDoorPivotTool] Processed {processed}/{selected.Length} selected objects.");
    }

    [MenuItem("Tools/Codex/Doors/Create Hinge Pivot (All Door Leaves In Scene)")]
    public static void CreateHingeForAllDoorLeavesInScene()
    {
        var sceneObjects = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(go => go != null)
            .Where(go => go.scene.IsValid())
            .Where(go => !EditorUtility.IsPersistent(go))
            .ToArray();

        var candidates = new List<GameObject>();
        foreach (var go in sceneObjects)
        {
            if (!LooksLikeDoorLeaf(go))
                continue;

            if (HasHingeParent(go.transform))
                continue;

            candidates.Add(go);
        }

        if (candidates.Count == 0)
        {
            Debug.Log("[CodexDoorPivotTool] No door-leaf candidates found.");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Create Door Hinge Pivots");
        int undoGroup = Undo.GetCurrentGroup();

        int processed = 0;
        foreach (var door in candidates)
        {
            if (TryCreateHingePivotForDoor(door, out _))
                processed++;
        }

        Undo.CollapseUndoOperations(undoGroup);
        Debug.Log($"[CodexDoorPivotTool] Created hinge pivots for {processed}/{candidates.Count} door-leaf candidates.");
    }

    [MenuItem("Tools/Codex/Doors/Report Hinge Pivots")]
    public static void ReportHingePivots()
    {
        var hinges = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(go => go != null)
            .Where(go => go.scene.IsValid())
            .Where(go => !EditorUtility.IsPersistent(go))
            .Where(go => go.name.EndsWith("_Hinge", StringComparison.OrdinalIgnoreCase))
            .OrderBy(go => go.name)
            .Take(200)
            .ToArray();

        if (hinges.Length == 0)
        {
            Debug.Log("[CodexDoorPivotTool] No *_Hinge objects found.");
            return;
        }

        int suspicious = 0;
        foreach (var hinge in hinges)
        {
            var child = hinge.transform.childCount > 0 ? hinge.transform.GetChild(0) : null;
            var childName = child ? child.name : "<no child>";
            bool childLooksDoor = child && LooksLikeDoorLeaf(child.gameObject);
            bool isSuspicious = !childLooksDoor || hinge.name.IndexOf("doorroom", StringComparison.OrdinalIgnoreCase) >= 0;
            if (isSuspicious) suspicious++;
            Debug.Log($"[CodexDoorPivotTool] Hinge: {hinge.name} -> child: {childName} | childLooksDoor={childLooksDoor} | suspicious={isSuspicious}");
        }

        Debug.Log($"[CodexDoorPivotTool] Reported {hinges.Length} hinges. Suspicious: {suspicious}.");
    }
    [MenuItem("Tools/Codex/Doors/Remove Hinge Pivots (All _Hinge Parents)")]
    public static void RemoveAllHingeParentsInScene()
    {
        var hinges = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(go => go != null)
            .Where(go => go.scene.IsValid())
            .Where(go => !EditorUtility.IsPersistent(go))
            .Where(go => go.name.EndsWith("_Hinge", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(go => GetHierarchyDepth(go.transform))
            .ToArray();

        if (hinges.Length == 0)
        {
            Debug.Log("[CodexDoorPivotTool] No *_Hinge objects found.");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Remove Door Hinge Pivots");
        int undoGroup = Undo.GetCurrentGroup();

        int removed = 0;
        foreach (var hinge in hinges)
        {
            if (hinge == null) continue;
            var ht = hinge.transform;

            // Only remove simple hinge parents: must have at least 1 child.
            if (ht.childCount == 0) continue;

            var parent = ht.parent;

            // Reparent children back to hinge parent while preserving world transform.
            var children = new List<Transform>();
            for (int i = 0; i < ht.childCount; i++)
                children.Add(ht.GetChild(i));

            foreach (var child in children)
            {
                if (child == null) continue;

                var worldPos = child.position;
                var worldRot = child.rotation;
                var worldScale = child.lossyScale;

                Undo.SetTransformParent(child, parent, "Reparent From Hinge");
                child.SetPositionAndRotation(worldPos, worldRot);
                child.localScale = ComputeLocalScaleFromLossy(worldScale, parent ? parent.lossyScale : Vector3.one);
                EditorUtility.SetDirty(child);
            }

            Undo.DestroyObjectImmediate(hinge);
            removed++;
        }

        Undo.CollapseUndoOperations(undoGroup);
        Debug.Log($"[CodexDoorPivotTool] Removed {removed} hinge parents.");
    }

    private static int GetHierarchyDepth(Transform t)
    {
        int d = 0;
        while (t != null)
        {
            d++;
            t = t.parent;
        }
        return d;
    }

    private static bool LooksLikeDoorLeaf(GameObject go)
    {
        var n = go.name;
        if (n.IndexOf("door", StringComparison.OrdinalIgnoreCase) < 0)
            return false;

        // Exclude obvious non-door objects that happen to include "door" in the name.
        if (n.IndexOf("doorroom", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (n.IndexOf("room", StringComparison.OrdinalIgnoreCase) >= 0 && n.IndexOf("door_", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("p_door_", StringComparison.OrdinalIgnoreCase) < 0) return false;
        if (n.IndexOf("modular", StringComparison.OrdinalIgnoreCase) >= 0 && n.IndexOf("p_door_", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("door_", StringComparison.OrdinalIgnoreCase) < 0) return false;

        // Prefer leaf meshes (your project: p_door_01...)
        bool isLeafName =
            n.IndexOf("p_door_", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.StartsWith("p_door_", StringComparison.OrdinalIgnoreCase);

        if (!isLeafName)
            return false;

        // Avoid frames/walls/triggers.
        if (n.IndexOf("wall", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (n.IndexOf("frame", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (n.IndexOf("trigger", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (n.IndexOf("window", StringComparison.OrdinalIgnoreCase) >= 0) return false;

        // Must be renderable.
        var renderer = go.GetComponentInChildren<Renderer>();
        if (renderer == null) return false;

        var b = renderer.bounds;

        // Ignore tiny parts (like handles) and huge objects.
        if (b.size.magnitude > 25f) return false;
        if (b.size.magnitude < 0.3f) return false;

        // Typical door is tall.
        if (b.size.y < 1.2f || b.size.y > 4.0f) return false;

        return true;
    }

    private static bool HasHingeParent(Transform t)
    {
        if (t == null) return false;
        var p = t.parent;
        if (p == null) return false;
        return p.name.EndsWith("_Hinge", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryCreateHingePivotForDoor(GameObject maybeDoor, out string message)
    {
        message = string.Empty;
        if (maybeDoor == null) { message = "Null door."; return false; }

        var door = FindBestDoorObject(maybeDoor);
        if (door == null) { message = $"'{maybeDoor.name}': Could not find a door Renderer to pivot."; return false; }

        if (HasHingeParent(door.transform))
        {
            message = $"'{door.name}': Already under a _Hinge parent. Skipping.";
            return false;
        }
        if (!TryGetDoorLocalBounds(door, out var doorLocalBounds))
        {
            message = $"'{door.name}': Could not compute bounds for hinge placement.";
            return false;
        }

        var widthAxisLocal = GetDoorWidthAxisLocal(doorLocalBounds);

        // Determine hinge side: opposite the handle/knob if we can find it.
        var hingeSign = DetermineHingeSideSign(door, doorLocalBounds, widthAxisLocal);

        var widthExtent = GetExtentAlongAxis(doorLocalBounds.extents, widthAxisLocal);
        var hingePosLocal = doorLocalBounds.center + widthAxisLocal * widthExtent * hingeSign;
        var hingePos = door.transform.TransformPoint(hingePosLocal);

        // Create hinge pivot parent in the same parent as the door.
        var parent = door.transform.parent;
        var hinge = new GameObject(door.name + "_Hinge");
        Undo.RegisterCreatedObjectUndo(hinge, "Create Door Hinge");

        hinge.transform.SetParent(parent, true);
        hinge.transform.SetPositionAndRotation(hingePos, door.transform.rotation);

        // Reparent door under hinge while preserving world transform.
        var worldPos = door.transform.position;
        var worldRot = door.transform.rotation;
        var worldScale = door.transform.lossyScale;

        Undo.SetTransformParent(door.transform, hinge.transform, "Reparent Door Under Hinge");
        door.transform.SetPositionAndRotation(worldPos, worldRot);
        door.transform.localScale = ComputeLocalScaleFromLossy(worldScale, hinge.transform.lossyScale);

        EditorUtility.SetDirty(hinge);
        EditorUtility.SetDirty(door);

        return true;
    }

    private static GameObject FindBestDoorObject(GameObject root)
    {
        if (root == null) return null;

        if (root.GetComponentInChildren<Renderer>() != null)
            return root;

        foreach (Transform child in root.transform)
        {
            if (child == null) continue;
            if (child.GetComponentInChildren<Renderer>() != null)
                return child.gameObject;
        }

        return null;
    }

    private static float DetermineHingeSideSign(GameObject door, Bounds doorLocalBounds, Vector3 widthAxisLocal)
    {
        // +1 means hinge on +widthAxisLocal side, -1 means hinge on -widthAxisLocal side.
        // Default: hinge on -widthAxisLocal.
        float sign = -1f;

        var handle = FindHandleLikeTransform(door.transform);
        if (handle == null)
            return sign;

        var handleLocal = door.transform.InverseTransformPoint(handle.position);
        var deltaLocal = handleLocal - doorLocalBounds.center;
        var handleSide = Vector3.Dot(deltaLocal, widthAxisLocal);

        // If handle is on + side, hinge should be on - side, and vice versa.
        sign = handleSide >= 0f ? -1f : 1f;
        return sign;
    }

    private static bool TryGetDoorLocalBounds(GameObject door, out Bounds doorLocalBounds)
    {
        doorLocalBounds = default;
        if (door == null) return false;

        var renderers = door.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0) return false;

        var doorWorldToLocal = door.transform.worldToLocalMatrix;

        Vector3 min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        Vector3 max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

        foreach (var r in renderers)
        {
            if (r == null) continue;
            if (!r.enabled) continue;

            var lb = r.localBounds;
            var c = lb.center;
            var e = lb.extents;
            var localToWorld = r.transform.localToWorldMatrix;

            for (int ix = -1; ix <= 1; ix += 2)
            for (int iy = -1; iy <= 1; iy += 2)
            for (int iz = -1; iz <= 1; iz += 2)
            {
                var cornerLocal = c + Vector3.Scale(e, new Vector3(ix, iy, iz));
                var cornerWorld = localToWorld.MultiplyPoint3x4(cornerLocal);
                var cornerDoorLocal = doorWorldToLocal.MultiplyPoint3x4(cornerWorld);

                min = Vector3.Min(min, cornerDoorLocal);
                max = Vector3.Max(max, cornerDoorLocal);
            }
        }

        if (!float.IsFinite(min.x) || !float.IsFinite(max.x))
            return false;

        var size = max - min;
        var center = (min + max) * 0.5f;
        doorLocalBounds = new Bounds(center, size);
        return true;
    }

    private static Vector3 GetDoorWidthAxisLocal(Bounds doorLocalBounds)
    {
        var ex = Mathf.Abs(doorLocalBounds.extents.x);
        var ez = Mathf.Abs(doorLocalBounds.extents.z);
        return ex >= ez ? Vector3.right : Vector3.forward;
    }

    private static float GetExtentAlongAxis(Vector3 extents, Vector3 axisLocal)
    {
        if (axisLocal == Vector3.right) return Mathf.Abs(extents.x);
        if (axisLocal == Vector3.forward) return Mathf.Abs(extents.z);
        return Mathf.Max(Mathf.Abs(extents.x), Mathf.Abs(extents.z));
    }
    private static Transform FindHandleLikeTransform(Transform doorRoot)
    {
        if (doorRoot == null) return null;

        string[] keys = { "handle", "knob", "door_01_c", "doorknob", "door knob" };

        Transform best = null;
        float bestScore = float.PositiveInfinity;

        foreach (var t in doorRoot.GetComponentsInChildren<Transform>(true))
        {
            if (t == null) continue;
            var name = t.name;
            if (string.IsNullOrEmpty(name)) continue;

            bool match = keys.Any(k => name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
            if (!match) continue;

            float score = 0f;
            if (t == doorRoot) score += 1000f;
            if (t.GetComponentInChildren<Renderer>() == null) score += 10f;
            score += t.GetSiblingIndex() * 0.01f;

            if (score < bestScore)
            {
                bestScore = score;
                best = t;
            }
        }

        return best;
    }

    private static float HalfExtentAlongDirection(Bounds bounds, Vector3 dirNormalized)
    {
        var d = new Vector3(Mathf.Abs(dirNormalized.x), Mathf.Abs(dirNormalized.y), Mathf.Abs(dirNormalized.z));
        var s = bounds.size;
        return 0.5f * (d.x * s.x + d.y * s.y + d.z * s.z);
    }

    private static Vector3 ComputeLocalScaleFromLossy(Vector3 desiredLossy, Vector3 parentLossy)
    {
        float sx = SafeDiv(desiredLossy.x, parentLossy.x);
        float sy = SafeDiv(desiredLossy.y, parentLossy.y);
        float sz = SafeDiv(desiredLossy.z, parentLossy.z);
        return new Vector3(sx, sy, sz);
    }

    private static float SafeDiv(float a, float b)
    {
        if (Mathf.Approximately(b, 0f)) return 1f;
        return a / b;
    }
}




