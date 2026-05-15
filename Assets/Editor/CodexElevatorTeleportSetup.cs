using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class CodexElevatorTeleportSetup
{
    [MenuItem("Tools/Codex/Elevator/Teleport Setup (Floors + Buttons)")]
    public static void SetupTeleportElevator()
    {
        var liftRoots = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(go => go != null)
            .Where(go => go.scene.IsValid())
            .Where(go => !EditorUtility.IsPersistent(go))
            .Where(go => go.transform.parent == null)
            .Where(go => go.name.StartsWith("lift_model", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(go.name, "lift", StringComparison.OrdinalIgnoreCase) ||
                         go.name.StartsWith("lift ", StringComparison.OrdinalIgnoreCase))
            .OrderBy(go => go.transform.position.y)
            .ThenBy(go => go.name)
            .ToArray();

        if (liftRoots.Length == 0)
        {
            Debug.LogWarning("[CodexElevatorTeleportSetup] No lift roots found (expected root named lift_model*). ");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Teleport Elevator Setup");
        int group = Undo.GetCurrentGroup();

        // Create/find system.
        var sysGo = GameObject.Find("ElevatorSystem");
        if (sysGo == null)
        {
            sysGo = new GameObject("ElevatorSystem");
            Undo.RegisterCreatedObjectUndo(sysGo, "Create ElevatorSystem");
        }

        var sys = sysGo.GetComponent<ElevatorSystem>();
        if (sys == null)
            sys = Undo.AddComponent<ElevatorSystem>(sysGo);

        var rigs = new List<ElevatorFloorRig>();

        for (int i = 0; i < liftRoots.Length; i++)
        {
            int floorNumber = i + 1;
            var liftRoot = liftRoots[i];

            var rig = liftRoot.GetComponent<ElevatorFloorRig>();
            if (rig == null)
                rig = Undo.AddComponent<ElevatorFloorRig>(liftRoot);
            rig.SetFloorNumber(floorNumber);

            // Find door controller created earlier.
            var doorController = liftRoot.GetComponentInChildren<ElevatorDoorSlide>(true);
            if (doorController != null)
                rig.SetDoor(doorController);

            // Create spawns.
            var inside = EnsureChild(liftRoot.transform, "InsideSpawn");
            var outside = EnsureChild(liftRoot.transform, "OutsideSpawn");

            PlaceSpawns(liftRoot, inside, outside);
            rig.SetSpawns(inside, outside);

            EnsureIndicator(liftRoot.transform, inside);

            // Create simple trigger colliders for interaction.
            CreateOrUpdateCallTrigger(liftRoot.transform, floorNumber, outside);
            CreateOrUpdateCabinButtonTriggers(liftRoot.transform, liftRoots.Length, inside);

            rigs.Add(rig);
            EditorUtility.SetDirty(liftRoot);
        }

        sys.RegisterFloors(rigs);
        EditorUtility.SetDirty(sysGo);

        Undo.CollapseUndoOperations(group);
        Debug.Log($"[CodexElevatorTeleportSetup] Done. Floors: {liftRoots.Length}." +
                  " Use E on CallTrigger outside, and E on Button_F* triggers inside.");
    }

    private static Transform EnsureChild(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t != null) return t;
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create Elevator Child");
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void PlaceSpawns(GameObject liftRoot, Transform inside, Transform outside)
    {
        // Use bounds of liftRoot to place spawns. This is a heuristic.
        var renderers = liftRoot.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
            return;

        var b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

        // Guess the front direction based on door objects.
        var door = FindDeepChildByExactName(liftRoot.transform, "door");
        Vector3 forward = liftRoot.transform.forward;
        if (door != null)
        {
            // Outside is in front of door (door forward)
            forward = door.forward;
        }

        var center = b.center;
        var up = Vector3.up;

        inside.position = center + up * (b.extents.y * 0.05f);
        inside.rotation = Quaternion.LookRotation(forward, Vector3.up);

        outside.position = center + forward * (b.extents.z * 0.9f) + up * (b.extents.y * 0.05f);
        outside.rotation = Quaternion.LookRotation(-forward, Vector3.up);
    }

    private static void CreateOrUpdateCallTrigger(Transform liftRoot, int floorNumber, Transform outsideSpawn)
    {
        var call = liftRoot.Find("CallTrigger");
        if (call == null)
        {
            var go = new GameObject("CallTrigger");
            Undo.RegisterCreatedObjectUndo(go, "Create CallTrigger");
            go.transform.SetParent(liftRoot, false);
            call = go.transform;
        }

        call.position = outsideSpawn.position;
        call.rotation = outsideSpawn.rotation;

        var col = call.GetComponent<BoxCollider>();
        if (col == null) col = Undo.AddComponent<BoxCollider>(call.gameObject);
        col.isTrigger = true;
        col.size = new Vector3(1.2f, 2.2f, 1.0f);
        col.center = new Vector3(0f, 1.1f, 0f);

        var btn = call.GetComponent<ElevatorButtonTrigger>();
        if (btn == null) btn = Undo.AddComponent<ElevatorButtonTrigger>(call.gameObject);
        btn.ConfigureCall(floorNumber);
    }

    private static void CreateOrUpdateCabinButtonTriggers(Transform liftRoot, int floorCount, Transform insideSpawn)
    {
        var buttonsRoot = liftRoot.Find("CabinButtons");
        if (buttonsRoot == null)
        {
            var go = new GameObject("CabinButtons");
            Undo.RegisterCreatedObjectUndo(go, "Create CabinButtons");
            go.transform.SetParent(liftRoot, false);
            buttonsRoot = go.transform;
        }

        // Place the button panel slightly to the side of inside spawn.
        buttonsRoot.position = insideSpawn.position + (liftRoot.right * 0.6f);
        buttonsRoot.rotation = insideSpawn.rotation;

        for (int f = 1; f <= floorCount; f++)
        {
            var t = buttonsRoot.Find($"Button_F{f}");
            if (t == null)
            {
                var go = new GameObject($"Button_F{f}");
                Undo.RegisterCreatedObjectUndo(go, "Create Cabin Button");
                go.transform.SetParent(buttonsRoot, false);
                t = go.transform;
            }

            t.localPosition = new Vector3(0f, 1.2f - (f - 1) * 0.22f, 0f);
            t.localRotation = Quaternion.identity;

            var col = t.GetComponent<BoxCollider>();
            if (col == null) col = Undo.AddComponent<BoxCollider>(t.gameObject);
            col.isTrigger = true;
            col.size = new Vector3(0.35f, 0.25f, 0.35f);
            col.center = Vector3.zero;

            var btn = t.GetComponent<ElevatorButtonTrigger>();
            if (btn == null) btn = Undo.AddComponent<ElevatorButtonTrigger>(t.gameObject);
            btn.ConfigureTravel(f);
        }
    }

    
    private static void EnsureIndicator(Transform liftRoot, Transform insideSpawn)
    {
        var indicatorRoot = liftRoot.Find("Indicator");
        if (indicatorRoot == null)
        {
            var go = new GameObject("Indicator");
            Undo.RegisterCreatedObjectUndo(go, "Create Indicator");
            go.transform.SetParent(liftRoot, false);
            indicatorRoot = go.transform;
        }

        // Place slightly above the inside spawn, facing the cabin.
        indicatorRoot.position = insideSpawn.position + Vector3.up * 1.8f;
        indicatorRoot.rotation = insideSpawn.rotation;

        var mesh = indicatorRoot.GetComponentInChildren<TextMesh>();
        if (mesh == null)
        {
            var textGo = new GameObject("Text");
            Undo.RegisterCreatedObjectUndo(textGo, "Create Indicator Text");
            textGo.transform.SetParent(indicatorRoot, false);
            mesh = Undo.AddComponent<TextMesh>(textGo);
        }

        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.characterSize = 0.08f;
        mesh.fontSize = 90;
        mesh.color = new Color(1f, 0.2f, 0.2f);
        mesh.text = "1";

        var ind = indicatorRoot.GetComponent<ElevatorIndicator>();
        if (ind == null)
            ind = Undo.AddComponent<ElevatorIndicator>(indicatorRoot.gameObject);

        EditorUtility.SetDirty(indicatorRoot);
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


