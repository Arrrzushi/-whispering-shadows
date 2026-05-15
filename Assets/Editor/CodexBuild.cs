using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CodexBuild
{
    // Batchmode entrypoint:
    // Unity.exe -batchmode -quit -projectPath "<path>" -executeMethod CodexBuild.BuildWindows64
    [MenuItem("Tools/Codex/Build/Build Windows64")]
    public static void BuildWindows64_Menu()
    {
        BuildWindows64();
    }

    public static void BuildWindows64()
    {
        try
        {
            AssetDatabase.Refresh();
            EditorSceneManager.SaveOpenScenes();

            var scenes = EditorBuildSettings.scenes
                .Where(s => s != null && s.enabled)
                .Select(s => s.path)
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToArray();

            if (scenes.Length == 0)
            {
                // Fallback: try the active scene
                var active = EditorSceneManager.GetActiveScene();
                if (active.IsValid() && !string.IsNullOrWhiteSpace(active.path))
                    scenes = new[] { active.path };
            }

            if (scenes.Length == 0)
            {
                Debug.LogError("[CodexBuild] No scenes found to build. Add a scene to Build Settings.");
                if (Application.isBatchMode) EditorApplication.Exit(2);
                return;
            }

            string outDir = Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, "Builds", "Windows"));
            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, "WhisperingShadows.exe");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            Debug.Log("[CodexBuild] Building Windows64 to: " + exePath);
            BuildReport report = BuildPipeline.BuildPlayer(options);

            if (report.summary.result == BuildResult.Succeeded)
            {
                EnsureMonoRuntime(outDir);
                Debug.Log("[CodexBuild] Build succeeded. Size: " + report.summary.totalSize + " bytes");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError("[CodexBuild] Build failed: " + report.summary.result);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[CodexBuild] Exception: " + e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    private static void EnsureMonoRuntime(string outDir)
    {
        try
        {
            string marker = Path.Combine(outDir, "MonoBleedingEdge", "EmbedRuntime", "mono-2.0-bdwgc.dll");
            if (File.Exists(marker)) return;

            // Unity sometimes fails to copy MonoBleedingEdge on some setups; copy it from the PlaybackEngines variation.
            string contents = EditorApplication.applicationContentsPath; // .../Editor/Data
            string variations = Path.Combine(contents, "PlaybackEngines", "WindowsStandaloneSupport", "Variations");

            string[] candidates =
            {
                Path.Combine(variations, "win64_player_nondevelopment_mono", "MonoBleedingEdge"),
                Path.Combine(variations, "win64_player_development_mono", "MonoBleedingEdge"),
                Path.Combine(contents, "MonoBleedingEdge")
            };

            string src = candidates.FirstOrDefault(Directory.Exists);
            if (string.IsNullOrEmpty(src))
            {
                Debug.LogWarning("[CodexBuild] Could not find MonoBleedingEdge source folder to copy.");
                return;
            }

            string dst = Path.Combine(outDir, "MonoBleedingEdge");
            CopyDirectory(src, dst);

            if (File.Exists(marker))
                Debug.Log("[CodexBuild] Copied MonoBleedingEdge runtime into build output.");
            else
                Debug.LogWarning("[CodexBuild] MonoBleedingEdge copy attempted but marker dll still missing: " + marker);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[CodexBuild] EnsureMonoRuntime failed: " + e.Message);
        }
    }

    private static void CopyDirectory(string src, string dst)
    {
        Directory.CreateDirectory(dst);

        foreach (string dir in Directory.GetDirectories(src, "*", SearchOption.AllDirectories))
        {
            string rel = dir.Substring(src.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            Directory.CreateDirectory(Path.Combine(dst, rel));
        }

        foreach (string file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
        {
            string rel = file.Substring(src.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string destFile = Path.Combine(dst, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(destFile));
            File.Copy(file, destFile, true);
        }
    }
}
