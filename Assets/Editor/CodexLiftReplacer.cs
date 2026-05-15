using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class CodexLiftReplacer
{
    [MenuItem("Tools/Codex/Elevator/Replace lift_model (1)(3)(4) with lift_model (2)")]
    public static void Replace()
    {
        var source = GameObject.Find("lift_model (2)");
        if (source == null)
        {
            Debug.LogWarning("[CodexLiftReplacer] Could not find 'lift_model (2)'.");
            return;
        }

        var targetNames = new[] { "lift_model (1)", "lift_model (3)", "lift_model (4)" };
        var targets = targetNames
            .Select(GameObject.Find)
            .Where(go => go != null)
            .ToArray();

        if (targets.Length == 0)
        {
            Debug.LogWarning("[CodexLiftReplacer] No targets found (expected lift_model (1)/(3)/(4)).");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Replace Lifts With lift_model (2)");
        int group = Undo.GetCurrentGroup();

        int replaced = 0;
        foreach (var target in targets)
        {
            if (target == null) continue;

            var parent = target.transform.parent;
            var pos = target.transform.position;
            var rot = target.transform.rotation;
            var scale = target.transform.localScale;
            var siblingIndex = target.transform.GetSiblingIndex();
            var targetName = target.name;

            var clone = UnityEngine.Object.Instantiate(source, parent);
            Undo.RegisterCreatedObjectUndo(clone, "Clone lift_model (2)");

            clone.name = targetName;
            clone.transform.SetPositionAndRotation(pos, rot);
            clone.transform.localScale = scale;
            clone.transform.SetSiblingIndex(siblingIndex);

            // Ensure only lift_model (2) has SFX.
            RemoveSfxIfPresent(clone);

            // Set correct floor number on the rig, based on name.
            var rig = clone.GetComponent<ElevatorFloorRig>();
            if (rig != null)
                rig.SetFloorNumber(ParseFloorNumberFromLiftName(clone.name) ?? 1);

            // Bind real buttons (floor1..floor4) inside this lift.
            BindFloorButtons(clone.transform);

            // Disable auto CabinButtons to avoid double triggers.
            var cabinButtons = clone.transform.Find("CabinButtons");
            if (cabinButtons != null)
                cabinButtons.gameObject.SetActive(false);

            Undo.DestroyObjectImmediate(target);
            replaced++;
        }

        // Re-register floors on the ElevatorSystem (if present) so travel works.
        var sysGo = GameObject.Find("ElevatorSystem");
        if (sysGo != null)
        {
            var sys = sysGo.GetComponent<ElevatorSystem>();
            if (sys != null)
            {
                var rigs = FindAllLiftRoots()
                    .Select(r => r.GetComponent<ElevatorFloorRig>())
                    .Where(r => r != null)
                    .OrderBy(r => r.FloorNumber)
                    .ToArray();

                sys.RegisterFloors(rigs);
                EditorUtility.SetDirty(sysGo);
            }
        }

        Undo.CollapseUndoOperations(group);
        Debug.Log($"[CodexLiftReplacer] Replaced {replaced}/{targets.Length} lifts with clones of lift_model (2)." +
                  " (lift_model (2) itself unchanged.)");
    }

    private static IEnumerable<GameObject> FindAllLiftRoots()
    {
        var roots = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(go => go != null)
            .Where(go => go.scene.IsValid())
            .Where(go => !EditorUtility.IsPersistent(go))
            .Where(go => go.transform.parent == null)
            .Where(go => go.name.StartsWith("lift_model", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        return roots;
    }

    private static int? ParseFloorNumberFromLiftName(string name)
    {
        // "lift_model (2)" -> 2
        if (string.IsNullOrEmpty(name)) return null;
        int open = name.IndexOf('(');
        int close = name.IndexOf(')');
        if (open >= 0 && close > open)
        {
            var inner = name.Substring(open + 1, close - open - 1).Trim();
            if (int.TryParse(inner, out int v)) return v;
        }
        return null;
    }

    private static void RemoveSfxIfPresent(GameObject root)
    {
        var sfx = root.GetComponent<ElevatorSfx>();
        if (sfx != null)
            Undo.DestroyObjectImmediate(sfx);

        // Clean up extra AudioSources we created on the root.
        var sources = root.GetComponents<AudioSource>();
        if (sources != null)
        {
            foreach (var a in sources)
            {
                if (a == null) continue;
                Undo.DestroyObjectImmediate(a);
            }
        }
    }

    private static void BindFloorButtons(Transform liftRoot)
    {
        // In your lift asset, the real buttons are named floor1..floor4.
        for (int i = 1; i <= 4; i++)
        {
            var t = FindDeepChildByExactName(liftRoot, "floor" + i);
            if (t == null) continue;

            var col = t.GetComponent<BoxCollider>();
            if (col == null) col = Undo.AddComponent<BoxCollider>(t.gameObject);
            col.isTrigger = true;

            if (TryGetLocalBoundsForCollider(t, out var centerLocal, out var sizeLocal))
            {
                col.center = centerLocal;
                col.size = sizeLocal;
            }
            else
            {
                col.center = Vector3.zero;
                col.size = new Vector3(0.25f, 0.25f, 0.25f);
            }

            var btn = t.GetComponent<ElevatorButtonTrigger>();
            if (btn == null) btn = Undo.AddComponent<ElevatorButtonTrigger>(t.gameObject);
            btn.ConfigureTravel(i);

            EditorUtility.SetDirty(t.gameObject);
        }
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

    private static bool TryGetLocalBoundsForCollider(Transform t, out Vector3 centerLocal, out Vector3 sizeLocal)
    {
        centerLocal = Vector3.zero;
        sizeLocal = Vector3.one;

        var r = t.GetComponentInChildren<Renderer>();
        if (r == null) return false;

        var b = r.bounds;
        centerLocal = t.InverseTransformPoint(b.center);

        var lossy = t.lossyScale;
        float sx = Mathf.Approximately(lossy.x, 0f) ? 1f : lossy.x;
        float sy = Mathf.Approximately(lossy.y, 0f) ? 1f : lossy.y;
        float sz = Mathf.Approximately(lossy.z, 0f) ? 1f : lossy.z;

        sizeLocal = new Vector3(b.size.x / sx, b.size.y / sy, b.size.z / sz);
        sizeLocal.x = Mathf.Clamp(sizeLocal.x, 0.05f, 1.0f);
        sizeLocal.y = Mathf.Clamp(sizeLocal.y, 0.05f, 1.0f);
        sizeLocal.z = Mathf.Clamp(sizeLocal.z, 0.05f, 1.0f);
        return true;
    }
}
