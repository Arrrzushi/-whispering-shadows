using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class CodexElevatorSetup
{
    [MenuItem("Tools/Codex/Elevator/Auto Setup lift_model (Doors + Light)")]
    public static void AutoSetup()
    {
        var roots = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(go => go != null)
            .Where(go => go.scene.IsValid())
            .Where(go => !EditorUtility.IsPersistent(go))
            .Where(go => go.transform.parent == null)
            .Where(go => go.name.StartsWith("lift_model", StringComparison.OrdinalIgnoreCase))
            .OrderBy(go => go.name)
            .ToArray();

        if (roots.Length == 0)
        {
            Debug.LogWarning("[CodexElevatorSetup] No root objects named 'lift_model*' found.");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Auto Setup Elevator");
        int group = Undo.GetCurrentGroup();

        int processed = 0;
        foreach (var root in roots)
        {
            if (root == null) continue;
            if (TrySetupOne(root)) processed++;
        }

        Undo.CollapseUndoOperations(group);
        Debug.Log($"[CodexElevatorSetup] Setup complete: {processed}/{roots.Length} lift_model roots.");
    }

    private static bool TrySetupOne(GameObject liftRoot)
    {
        var doorA = FindDeepChildByExactName(liftRoot.transform, "door");
        var doorB = FindDeepChildByExactName(liftRoot.transform, "door.001");

        if (doorA == null || doorB == null)
        {
            Debug.LogWarning($"[CodexElevatorSetup] '{liftRoot.name}': Could not find 'door' and 'door.001'.");
            return false;
        }

        // Create a controller object under lift_root.
        var ctrlName = "ElevatorDoorController";
        var existing = liftRoot.transform.Find(ctrlName);
        GameObject ctrlGo;
        if (existing != null)
        {
            ctrlGo = existing.gameObject;
        }
        else
        {
            ctrlGo = new GameObject(ctrlName);
            Undo.RegisterCreatedObjectUndo(ctrlGo, "Create ElevatorDoorController");
            ctrlGo.transform.SetParent(liftRoot.transform, false);
            ctrlGo.transform.localPosition = Vector3.zero;
            ctrlGo.transform.localRotation = Quaternion.identity;
        }

        // Add/config door slide script.
        var slide = ctrlGo.GetComponent<ElevatorDoorSlide>();
        if (slide == null)
            slide = Undo.AddComponent<ElevatorDoorSlide>(ctrlGo);

        slide.SetDoors(doorA, doorB);

        // Create a cabin light under lift_root.
        var lightName = "CabinLight";
        var lightT = liftRoot.transform.Find(lightName);
        GameObject lightGo;
        if (lightT != null)
        {
            lightGo = lightT.gameObject;
        }
        else
        {
            lightGo = new GameObject(lightName);
            Undo.RegisterCreatedObjectUndo(lightGo, "Create CabinLight");
            lightGo.transform.SetParent(liftRoot.transform, false);
        }

        // Place it roughly near the top of the cabin using combined bounds.
        var renderers = liftRoot.GetComponentsInChildren<Renderer>(true);
        if (renderers != null && renderers.Length > 0)
        {
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            var top = b.center + Vector3.up * (b.extents.y * 0.85f);
            lightGo.transform.position = top;
        }

        var light = lightGo.GetComponent<Light>();
        if (light == null)
            light = Undo.AddComponent<Light>(lightGo);

        light.type = LightType.Point;
        light.range = 6f;
        light.intensity = 1.2f;
        light.color = new Color(1f, 0.95f, 0.85f);
        light.shadows = LightShadows.None;

        var flicker = lightGo.GetComponent<ElevatorCabinLightFlicker>();
        if (flicker == null)
            flicker = Undo.AddComponent<ElevatorCabinLightFlicker>(lightGo);

        EditorUtility.SetDirty(liftRoot);
        EditorUtility.SetDirty(ctrlGo);
        EditorUtility.SetDirty(lightGo);

        return true;
    }

    private static Transform FindDeepChildByExactName(Transform root, string exactName)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t != null && string.Equals(t.name, exactName, StringComparison.OrdinalIgnoreCase))
                return t;
        }
        return null;
    }
}
