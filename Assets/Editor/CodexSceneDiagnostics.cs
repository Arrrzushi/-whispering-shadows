using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CodexSceneDiagnostics
{
    [MenuItem("Tools/Codex/Scene Diagnostics/Print Summary")]
    public static void PrintSummary()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== Codex Scene Summary ===");
        sb.AppendLine($"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var loadedSceneCount = SceneManager.sceneCount;
        sb.AppendLine($"Loaded scenes: {loadedSceneCount}");

        for (int i = 0; i < loadedSceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.IsValid()) continue;
            var roots = scene.GetRootGameObjects();
            sb.AppendLine($"- Scene[{i}]: '{scene.name}' (path: {scene.path}) roots: {roots.Length}");
        }

        var all = Resources.FindObjectsOfTypeAll<GameObject>();
        var sceneObjects = all
            .Where(go => go != null)
            .Where(go => go.scene.IsValid())
            .Where(go => !EditorUtility.IsPersistent(go))
            .ToArray();

        sb.AppendLine($"Scene GameObjects: {sceneObjects.Length}");

        var topDupes = sceneObjects
            .GroupBy(go => go.name)
            .Select(g => new { Name = g.Key, Count = g.Count() })
            .Where(x => x.Count > 1)
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Name)
            .Take(25)
            .ToArray();

        if (topDupes.Length > 0)
        {
            sb.AppendLine("Top duplicate names:");
            foreach (var d in topDupes)
                sb.AppendLine($"  - {d.Count}x {d.Name}");
        }
        else
        {
            sb.AppendLine("No duplicate GameObject names detected.");
        }

        var ghostObjects = sceneObjects
            .Where(go => go.name.IndexOf("ghost", StringComparison.OrdinalIgnoreCase) >= 0)
            .OrderBy(go => go.name)
            .ThenBy(go => GetHierarchyPath(go.transform))
            .Take(50)
            .ToArray();

        if (ghostObjects.Length > 0)
        {
            sb.AppendLine($"Ghost-like objects: {ghostObjects.Length} (showing up to 50)");
            foreach (var go in ghostObjects)
            {
                var path = GetHierarchyPath(go.transform);
                sb.AppendLine($"  - {go.name} | activeSelf={go.activeSelf} activeInHierarchy={go.activeInHierarchy} | path={path}");
            }
        }

        var floorRoots = sceneObjects
            .Where(go => go.transform.parent == null)
            .Where(go => go.name.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0)
            .OrderBy(go => go.name)
            .ThenBy(go => go.transform.position.y)
            .Take(50)
            .ToArray();

        if (floorRoots.Length > 0)
        {
            sb.AppendLine($"Root objects containing 'floor': {floorRoots.Length} (showing up to 50)");
            foreach (var go in floorRoots)
            {
                var p = go.transform.position;
                sb.AppendLine($"  - {go.name} | pos=({p.x:0.###}, {p.y:0.###}, {p.z:0.###})");
            }
        }

        var keyLike = sceneObjects
            .Where(go => go.name.IndexOf("key", StringComparison.OrdinalIgnoreCase) >= 0)
            .GroupBy(go => go.name)
            .Select(g => new { Name = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Name)
            .Take(25)
            .ToArray();

        if (keyLike.Length > 0)
        {
            sb.AppendLine("Key-like names:");
            foreach (var k in keyLike)
                sb.AppendLine($"  - {k.Count}x {k.Name}");
        }

        sb.AppendLine("=== End ===");
        Debug.Log(sb.ToString());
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
