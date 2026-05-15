using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

public static class CodexPostBuildMonoFix
{
	// Runs after regular "Build And Run" too (not just Tools/Codex build).
	[PostProcessBuild(1)]
	public static void OnPostprocessBuild(BuildTarget target, string pathToBuiltProject)
	{
		try
		{
			if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.StandaloneWindows)
				return;

			string outDir = Path.GetDirectoryName(pathToBuiltProject);
			if (string.IsNullOrWhiteSpace(outDir) || !Directory.Exists(outDir))
				return;

			EnsureMonoRuntime(outDir);
		}
		catch (Exception e)
		{
			Debug.LogWarning("[CodexPostBuildMonoFix] Failed: " + e.Message);
		}
	}

	private static void EnsureMonoRuntime(string outDir)
	{
		try
		{
			string marker = Path.Combine(outDir, "MonoBleedingEdge", "EmbedRuntime", "mono-2.0-bdwgc.dll");
			if (File.Exists(marker)) return;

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
				Debug.LogWarning("[CodexPostBuildMonoFix] Could not find MonoBleedingEdge source folder to copy.");
				return;
			}

			string dst = Path.Combine(outDir, "MonoBleedingEdge");
			CopyDirectory(src, dst);

			if (File.Exists(marker))
				Debug.Log("[CodexPostBuildMonoFix] Copied MonoBleedingEdge runtime into build output.");
			else
				Debug.LogWarning("[CodexPostBuildMonoFix] Copy attempted but marker dll still missing: " + marker);
		}
		catch (Exception e)
		{
			Debug.LogWarning("[CodexPostBuildMonoFix] EnsureMonoRuntime failed: " + e.Message);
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

