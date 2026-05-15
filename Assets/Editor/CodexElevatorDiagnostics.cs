using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CodexElevatorDiagnostics
{
    [MenuItem("Tools/Codex/Elevator/Print Summary")]
    public static void PrintSummary()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== Codex Elevator Summary ===");
        sb.AppendLine($"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var sceneObjects = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(go => go != null)
            .Where(go => go.scene.IsValid())
            .Where(go => !EditorUtility.IsPersistent(go))
            .ToArray();

        var candidates = sceneObjects
            .Where(go => LooksElevatorLike(go.name))
            .OrderBy(go => go.name)
            .ThenBy(go => GetHierarchyPath(go.transform))
            .Take(200)
            .ToArray();

        sb.AppendLine($"Elevator-like objects: {candidates.Length} (showing up to 200)");
        foreach (var go in candidates)
        {
            sb.AppendLine($"- {go.name} | active={go.activeInHierarchy} | path={GetHierarchyPath(go.transform)}");
        }

        var doorCandidates = sceneObjects
            .Where(go => LooksDoorLike(go.name))
            .Where(go => LooksElevatorContext(go.transform))
            .OrderBy(go => go.name)
            .ThenBy(go => GetHierarchyPath(go.transform))
            .Take(200)
            .ToArray();

        sb.AppendLine($"Elevator door-like objects: {doorCandidates.Length} (showing up to 200)");
        foreach (var go in doorCandidates)
        {
            var hasAnimator = go.GetComponent<Animator>() != null;
            var hasAnimation = go.GetComponent<Animation>() != null;
            sb.AppendLine($"- {go.name} | animator={hasAnimator} animation={hasAnimation} | path={GetHierarchyPath(go.transform)}");
        }

        var buttonCandidates = sceneObjects
            .Where(go => LooksButtonLike(go.name))
            .Where(go => LooksElevatorContext(go.transform))
            .OrderBy(go => go.name)
            .ThenBy(go => GetHierarchyPath(go.transform))
            .Take(200)
            .ToArray();

        sb.AppendLine($"Elevator button-like objects: {buttonCandidates.Length} (showing up to 200)");
        foreach (var go in buttonCandidates)
        {
            sb.AppendLine($"- {go.name} | path={GetHierarchyPath(go.transform)}");
        }

        var lightCandidates = sceneObjects
            .Where(go => go.GetComponent<Light>() != null)
            .Where(go => LooksElevatorContext(go.transform))
            .OrderBy(go => go.name)
            .ThenBy(go => GetHierarchyPath(go.transform))
            .Take(200)
            .ToArray();

        sb.AppendLine($"Elevator lights: {lightCandidates.Length} (showing up to 200)");
        foreach (var go in lightCandidates)
        {
            var l = go.GetComponent<Light>();
            sb.AppendLine($"- {go.name} | type={l.type} intensity={l.intensity:0.###} range={l.range:0.###} | path={GetHierarchyPath(go.transform)}");
        }

        sb.AppendLine("=== End ===");
        Debug.Log(sb.ToString());
    }

    [MenuItem("Tools/Codex/Elevator/Print Lift Hierarchy (Detailed)")]
    public static void PrintLiftHierarchy()
    {
        // Find ALL root objects that contain "lift" in their name
        var roots = new List<GameObject>();
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            var scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded) continue;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name.IndexOf("lift", StringComparison.OrdinalIgnoreCase) >= 0)
                    roots.Add(root);
            }
        }

        roots.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
        Debug.Log($"[LiftDump] Found {roots.Count} lift root(s).");

        // Print each lift as a separate Debug.Log to avoid truncation
        foreach (var root in roots)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[LiftDump] {root.name} pos=({root.transform.position.x:F2},{root.transform.position.y:F2},{root.transform.position.z:F2})");
            // Find RootNode deep inside
            var rootNode = FindDeepChildByName(root.transform, "RootNode");
            if (rootNode != null)
            {
                sb.AppendLine($"  RootNode has {rootNode.childCount} children:");
                for (int i = 0; i < rootNode.childCount; i++)
                {
                    var child = rootNode.GetChild(i);
                    bool hasR = child.GetComponent<Renderer>() != null;
                    bool hasC = child.GetComponent<Collider>() != null;
                    int cc = child.childCount;
                    sb.AppendLine($"    [{i}] {child.name} active={child.gameObject.activeSelf} hasRenderer={hasR} hasCollider={hasC} children={cc}");
                }
            }
            else
            {
                sb.AppendLine("  (no RootNode found, printing direct children)");
                PrintChildren(root.transform, sb, 1, 3);
            }
            Debug.Log(sb.ToString());
        }
    }

    private static Transform FindDeepChildByName(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t != null && string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase))
                return t;
        }
        return null;
    }

    private static void PrintChildren(Transform t, StringBuilder sb, int depth, int maxDepth)
    {
        if (depth > maxDepth) return;
        string indent = new string(' ', depth * 2);
        for (int i = 0; i < t.childCount; i++)
        {
            var child = t.GetChild(i);
            bool hasRenderer = child.GetComponent<Renderer>() != null;
            bool hasCollider = child.GetComponent<Collider>() != null;
            var components = "";
            if (hasRenderer) components += " [R]";
            if (hasCollider) components += " [C]";
            var extraComps = child.GetComponents<MonoBehaviour>();
            foreach (var c in extraComps)
            {
                if (c != null) components += $" [{c.GetType().Name}]";
            }
            sb.AppendLine($"{indent}{child.name} active={child.gameObject.activeSelf} children={child.childCount}{components}");
            PrintChildren(child, sb, depth + 1, maxDepth);
        }
    }

    private static bool LooksElevatorLike(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.IndexOf("elevator", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("lift", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool LooksDoorLike(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.IndexOf("door", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("gate", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("panel", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool LooksButtonLike(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.IndexOf("button", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("btn", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.Equals("up", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("down", StringComparison.OrdinalIgnoreCase) ||
               name.IndexOf("call", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool LooksElevatorContext(Transform t)
    {
        while (t != null)
        {
            if (LooksElevatorLike(t.name)) return true;
            t = t.parent;
        }
        return false;
    }

    private static string GetHierarchyPath(Transform transform)
    {
        if (transform == null) return "<null>";
        var sb = new StringBuilder(transform.name);
        var current = transform.parent;
        while (current != null)
        {
            sb.Insert(0, current.name + "/");
            current = current.parent;
        }
        return sb.ToString();
    }
}
