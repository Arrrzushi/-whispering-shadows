using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class CodexPlayerCameraDiagnostics
{
    [MenuItem("Tools/Codex/Scene/Print Player + Camera Summary")]
    public static void PrintSummary()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== Codex Player/Camera Summary ===");
        sb.AppendLine($"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var sceneObjects = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(go => go != null)
            .Where(go => go.scene.IsValid())
            .Where(go => !EditorUtility.IsPersistent(go))
            .ToArray();

        var playersByTag = sceneObjects
            .Where(go => go.CompareTag("Player"))
            .OrderBy(go => go.name)
            .Take(50)
            .ToArray();

        sb.AppendLine($"Player-tag objects: {playersByTag.Length}");
        foreach (var p in playersByTag)
            sb.AppendLine($"- {p.name} | active={p.activeInHierarchy} | path={GetPath(p.transform)}");

        var controllers = sceneObjects
            .Where(go => go.GetComponent<CharacterController>() != null)
            .OrderBy(go => go.name)
            .Take(50)
            .ToArray();

        sb.AppendLine($"CharacterController objects: {controllers.Length}");
        foreach (var c in controllers)
            sb.AppendLine($"- {c.name} | active={c.activeInHierarchy} | path={GetPath(c.transform)}");

        var cameras = sceneObjects
            .Where(go => go.GetComponent<Camera>() != null)
            .OrderBy(go => go.name)
            .Take(100)
            .ToArray();

        sb.AppendLine($"Camera objects: {cameras.Length}");
        foreach (var camGo in cameras)
        {
            var cam = camGo.GetComponent<Camera>();
            bool isMain = camGo.CompareTag("MainCamera");
            var listener = camGo.GetComponent<AudioListener>() != null;
            sb.AppendLine($"- {camGo.name} | tag={camGo.tag} main={isMain} enabled={cam.enabled} listener={listener} active={camGo.activeInHierarchy} | path={GetPath(camGo.transform)}");
        }

        var listeners = sceneObjects
            .Where(go => go.GetComponent<AudioListener>() != null)
            .OrderBy(go => go.name)
            .Take(50)
            .ToArray();

        sb.AppendLine($"AudioListeners: {listeners.Length}");
        foreach (var l in listeners)
            sb.AppendLine($"- {l.name} | active={l.activeInHierarchy} | path={GetPath(l.transform)}");

        var cinemachineLike = sceneObjects
            .SelectMany(go => go.GetComponents<Component>())
            .Where(c => c != null)
            .Where(c => c.GetType().Name.IndexOf("Cinemachine", StringComparison.OrdinalIgnoreCase) >= 0)
            .Select(c => c.gameObject)
            .Distinct()
            .OrderBy(go => go.name)
            .Take(100)
            .ToArray();

        sb.AppendLine($"Cinemachine objects: {cinemachineLike.Length}");
        foreach (var go in cinemachineLike)
            sb.AppendLine($"- {go.name} | active={go.activeInHierarchy} | path={GetPath(go.transform)}");

        var cameraPickups = sceneObjects
            .Where(go => go.name.IndexOf("camera", StringComparison.OrdinalIgnoreCase) >= 0)
            .Where(go => go.GetComponent<Camera>() == null)
            .OrderBy(go => go.name)
            .Take(50)
            .ToArray();

        sb.AppendLine($"Non-Camera objects containing 'camera' in name: {cameraPickups.Length}");
        foreach (var go in cameraPickups)
            sb.AppendLine($"- {go.name} | active={go.activeInHierarchy} | path={GetPath(go.transform)}");

        sb.AppendLine("=== End ===");
        Debug.Log(sb.ToString());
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
