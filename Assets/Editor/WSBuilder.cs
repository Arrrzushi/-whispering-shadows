using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// One-click Windows build for itch.io. Builds the scenes in Build Settings (MainMenu → F4) to
/// &lt;project&gt;/Builds/Windows/Whispering Shadows.exe. Zip that whole "Windows" folder and upload the zip.
///   Tools ▸ Codex ▸ Build ▸ Windows (itch.io)
/// Builds/ is already git-ignored, so nothing heavy lands in the repo.
/// </summary>
public static class WSBuilder
{
	[MenuItem("Tools/Codex/Build/Windows (itch.io)")]
	public static void BuildWindows()
	{
		var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
		if (scenes.Length == 0)
		{
			Debug.LogError("[WSBuilder] BUILD FAILED — no enabled scenes in Build Settings. Run Tools ▸ Codex ▸ UI ▸ Set Build Scenes first.");
			return;
		}

		PlayerSettings.productName = "Whispering Shadows";
		if (string.IsNullOrEmpty(PlayerSettings.companyName) || PlayerSettings.companyName == "DefaultCompany")
			PlayerSettings.companyName = "Whispering Shadows";

		string root = Directory.GetParent(Application.dataPath).FullName;
		string outDir = Path.Combine(root, "Builds", "Windows");
		Directory.CreateDirectory(outDir);
		string exePath = Path.Combine(outDir, "Whispering Shadows.exe");

		Debug.Log($"[WSBuilder] Building {scenes.Length} scene(s) → {exePath}\n  " + string.Join("\n  ", scenes));

		var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
		{
			scenes = scenes,
			locationPathName = exePath,
			target = BuildTarget.StandaloneWindows64,
			options = BuildOptions.None,
		});

		var s = report.summary;
		if (s.result == BuildResult.Succeeded)
			Debug.Log($"[WSBuilder] BUILD SUCCEEDED ✓  {(s.totalSize / (1024.0 * 1024.0)):F1} MB  in {s.totalTime.TotalSeconds:F0}s\n  Folder: {outDir}\n  Next: zip the whole 'Windows' folder and upload that .zip to itch.io.");
		else
			Debug.LogError($"[WSBuilder] BUILD {s.result} — {s.totalErrors} error(s), {s.totalWarnings} warning(s). See messages above for the cause.");
	}
}
