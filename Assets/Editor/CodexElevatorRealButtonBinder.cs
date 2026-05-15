using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class CodexElevatorRealButtonBinder
{
    [MenuItem("Tools/Codex/Elevator/Print Real Button Candidates (Selected Lift)")]
    public static void PrintCandidatesSelected()
    {
        var root = Selection.activeGameObject;
        if (root == null)
        {
            Debug.LogWarning("[CodexElevatorRealButtonBinder] Select a lift root GameObject first (e.g., lift_model (2)).");
            return;
        }

        PrintCandidates(root.transform);
    }

    [MenuItem("Tools/Codex/Elevator/Bind Real Buttons (Selected Lift)")]
    public static void BindButtonsSelected()
    {
        var root = Selection.activeGameObject;
        if (root == null)
        {
            Debug.LogWarning("[CodexElevatorRealButtonBinder] Select a lift root GameObject first (e.g., lift_model (2)).");
            return;
        }

        BindButtons(root.transform);
    }

    private static void PrintCandidates(Transform liftRoot)
    {
        var floors = FindFloorGroups(liftRoot).OrderBy(f => f.FloorNumber).ToList();
        Debug.Log($"[CodexElevatorRealButtonBinder] Lift='{liftRoot.name}' floor-groups={floors.Count}.");

        foreach (var f in floors)
        {
            var chosen = ChooseButtonTransform(f.Transform);
            var chosenPath = chosen != null ? GetPath(chosen) : "<none>";
            Debug.Log($"[CodexElevatorRealButtonBinder] floor={f.FloorNumber} group='{f.Transform.name}' groupPath='{GetPath(f.Transform)}' chosen='{(chosen ? chosen.name : "<none>")}' chosenPath='{chosenPath}'");
        }

        var candidates = FindCandidates(liftRoot).ToList();
        Debug.Log($"[CodexElevatorRealButtonBinder] candidates={candidates.Count}." +
                  (candidates.Count == 0 ? " (No candidates found. Make sure your button objects include floor numbers in their names like 'Floor 1', 'F2', or are under a parent named like that.)" : ""));

        foreach (var c in candidates)
            Debug.Log($"[CodexElevatorRealButtonBinder] candidate floor={c.FloorNumber} name='{c.Transform.name}' path='{GetPath(c.Transform)}'");

        var grouped = candidates
            .GroupBy(c => c.FloorNumber)
            .OrderBy(g => g.Key)
            .Select(g => $"{g.Key}:{g.Count()}")
            .ToArray();

        Debug.Log($"[CodexElevatorRealButtonBinder] candidates by floor: {string.Join(", ", grouped)}");
    }

    private static void BindButtons(Transform liftRoot)
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Bind Real Elevator Buttons");
        int group = Undo.GetCurrentGroup();

        // Disable the previously auto-created invisible cabin buttons if present.
        var cabinButtons = liftRoot.Find("CabinButtons");
        if (cabinButtons != null)
        {
            Undo.RecordObject(cabinButtons.gameObject, "Disable CabinButtons");
            cabinButtons.gameObject.SetActive(false);
        }

        var candidates = FindCandidates(liftRoot)
            .GroupBy(c => c.FloorNumber)
            .Select(g => g.First())
            .OrderBy(c => c.FloorNumber)
            .ToList();

        int bound = 0;
        foreach (var c in candidates)
        {
            if (c.FloorNumber < 1 || c.FloorNumber > 9) continue;

            var t = c.Transform;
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
            btn.ConfigureTravel(c.FloorNumber);

            EditorUtility.SetDirty(t.gameObject);
            bound++;
        }

        Undo.CollapseUndoOperations(group);
        Debug.Log($"[CodexElevatorRealButtonBinder] Bound {bound} real button(s) on '{liftRoot.name}'." +
                  " (CabinButtons disabled to avoid double triggers.)");
    }

    private static Transform ChooseButtonTransform(Transform floorGroup)
    {
        if (floorGroup == null) return null;

        // Prefer the group itself if it has a renderer.
        if (floorGroup.GetComponentInChildren<Renderer>(true) != null)
        {
            var selfRenderer = floorGroup.GetComponent<Renderer>();
            if (selfRenderer != null) return floorGroup;
        }

        // Otherwise pick the smallest renderer under it (usually the actual button mesh).
        var renderers = floorGroup.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0) return null;

        Renderer best = null;
        float bestScore = float.PositiveInfinity;
        foreach (var r in renderers)
        {
            if (r == null) continue;
            var b = r.bounds;
            var score = b.size.x * b.size.y * b.size.z;
            if (score < bestScore)
            {
                bestScore = score;
                best = r;
            }
        }

        return best != null ? best.transform : null;
    }

    private class FloorGroup
    {
        public int FloorNumber;
        public Transform Transform;
    }

    private static IEnumerable<FloorGroup> FindFloorGroups(Transform liftRoot)
    {
        if (liftRoot == null) yield break;
        var all = liftRoot.GetComponentsInChildren<Transform>(true);

        foreach (var t in all)
        {
            if (t == null) continue;
            if (t == liftRoot) continue;

            var floor = ParseFloorNumberFromName(t.name);
            if (floor == null) continue;

            yield return new FloorGroup { FloorNumber = floor.Value, Transform = t };
        }
    }

    private class ButtonCandidate
    {
        public int FloorNumber;
        public Transform Transform;
    }

    private static IEnumerable<ButtonCandidate> FindCandidates(Transform liftRoot)
    {
        // Strategy:
        // 1) Find objects that represent "Floor 1/2/3/4" groups (by name).
        // 2) For each such group, pick the best child renderer (actual button mesh).
        foreach (var fg in FindFloorGroups(liftRoot)
                     .GroupBy(f => f.FloorNumber)
                     .Select(g => g.First())
                     .OrderBy(f => f.FloorNumber))
        {
            var chosen = ChooseButtonTransform(fg.Transform);
            if (chosen == null) continue;

            yield return new ButtonCandidate
            {
                FloorNumber = fg.FloorNumber,
                Transform = chosen
            };
        }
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

    private static int? ParseFloorNumberFromName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;

        // patterns: "floor 1", "floor_2", "f3", "button 4", "btn-1"
        var m = Regex.Match(name, @"(?:^|\D)(?:floor|f|btn|button)\s*[_\-\.]?\s*(\d)(?:\D|$)", RegexOptions.IgnoreCase);
        if (m.Success && int.TryParse(m.Groups[1].Value, out int v)) return v;

        // if name is exactly a number "1".."9"
        if (name.Length <= 2 && int.TryParse(name, out int direct) && direct >= 1 && direct <= 9) return direct;

        return null;
    }

    private static string GetPath(Transform t)
    {
        if (t == null) return "<null>";
        var path = t.name;
        var p = t.parent;
        while (p != null)
        {
            path = p.name + "/" + path;
            p = p.parent;
        }
        return path;
    }
}
