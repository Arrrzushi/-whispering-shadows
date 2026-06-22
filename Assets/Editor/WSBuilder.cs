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

	/// <summary>
	/// WebGL build for itch.io "play in browser". Outputs to &lt;project&gt;/Builds/WebGL. Zip the WHOLE WebGL
	/// folder (must contain index.html at the zip root) and upload as an HTML project with "This file will be
	/// played in the browser" ticked. Needs the WebGL Build Support module (Unity Hub ▸ Add Modules).
	/// Compression = Brotli + Decompression Fallback so it loads on itch without server header config.
	/// </summary>
	/// <summary>
	/// Shrinks the build's assets FOR WEBGL ONLY (platform overrides — the Windows build keeps full quality)
	/// so the WebGL .data file fits under itch.io's 200 MB per-file browser limit. Caps textures at 1024 +
	/// crunch compression, and recompresses audio to Vorbis. Run this ONCE, then run the WebGL build.
	///   Tools ▸ Codex ▸ Build ▸ Shrink Assets for WebGL
	/// </summary>
	[MenuItem("Tools/Codex/Build/Shrink Assets for WebGL")]
	public static void ShrinkForWebGL()
	{
		int tex = 0, aud = 0;
		AssetDatabase.StartAssetEditing();
		try
		{
			foreach (var g in AssetDatabase.FindAssets("t:Texture2D"))
			{
				var path = AssetDatabase.GUIDToAssetPath(g);
				if (path.StartsWith("Packages/") || path.StartsWith("Assets/Editor")) continue;
				if (IsLightingTexture(path)) continue;   // NEVER crunch baked lightmaps/EXR — it makes the scene go dark
				if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;

				var s = ti.GetPlatformTextureSettings("WebGL");
				if (s.overridden && s.maxTextureSize <= 1024 && s.crunchedCompression) continue; // already shrunk
				s.name = "WebGL";
				s.overridden = true;
				s.maxTextureSize = 1024;
				s.textureCompression = TextureImporterCompression.Compressed;
				s.crunchedCompression = true;
				s.compressionQuality = 50;
				ti.SetPlatformTextureSettings(s);
				ti.SaveAndReimport();
				tex++;
			}

			foreach (var g in AssetDatabase.FindAssets("t:AudioClip"))
			{
				var path = AssetDatabase.GUIDToAssetPath(g);
				if (path.StartsWith("Packages/")) continue;
				if (!(AssetImporter.GetAtPath(path) is AudioImporter ai)) continue;

				var ov = ai.GetOverrideSampleSettings("WebGL");
				ov.compressionFormat = AudioCompressionFormat.Vorbis;
				ov.quality = 0.4f;
				ai.SetOverrideSampleSettings("WebGL", ov);
				ai.SaveAndReimport();
				aud++;
			}
		}
		finally { AssetDatabase.StopAssetEditing(); }
		AssetDatabase.Refresh();
		Debug.Log($"[WSBuilder] Shrunk for WebGL ✓  {tex} textures → 1024+crunch, {aud} audio → Vorbis q0.4 (WebGL override only; Windows unaffected). Now run Tools ▸ Codex ▸ Build ▸ WebGL (itch.io browser).");
	}

	/// <summary>True for baked-lighting textures (lightmaps, EXR HDR, reflection probes) that must NEVER be
	/// crunch-compressed — crunching them corrupts the HDR lighting data and the scene renders near-black.</summary>
	private static bool IsLightingTexture(string path)
	{
		return path.EndsWith(".exr", System.StringComparison.OrdinalIgnoreCase)
			|| path.IndexOf("Lightmap", System.StringComparison.OrdinalIgnoreCase) >= 0
			|| path.IndexOf("ReflectionProbe", System.StringComparison.OrdinalIgnoreCase) >= 0
			|| path.IndexOf("LightingData", System.StringComparison.OrdinalIgnoreCase) >= 0;
	}

	/// <summary>
	/// Repairs the dark-WebGL build: removes the crunch/size WebGL override from baked-lighting textures
	/// (lightmaps/EXR) that an earlier shrink wrongly applied, restoring them to full quality so baked
	/// lighting renders correctly again. Run this, then rebuild WebGL.
	///   Tools ▸ Codex ▸ Build ▸ Fix WebGL Lightmaps (un-crunch)
	/// </summary>
	[MenuItem("Tools/Codex/Build/Fix WebGL Lightmaps (un-crunch)")]
	public static void FixWebGLLightmaps()
	{
		int n = 0;
		AssetDatabase.StartAssetEditing();
		try
		{
			foreach (var g in AssetDatabase.FindAssets("t:Texture2D"))
			{
				var path = AssetDatabase.GUIDToAssetPath(g);
				if (path.StartsWith("Packages/") || !IsLightingTexture(path)) continue;
				if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;

				var s = ti.GetPlatformTextureSettings("WebGL");
				if (!s.overridden) continue;     // already full quality
				s.overridden = false;            // drop the crunch/size override -> import at full HDR quality
				ti.SetPlatformTextureSettings(s);
				ti.SaveAndReimport();
				n++;
			}
		}
		finally { AssetDatabase.StopAssetEditing(); }
		AssetDatabase.Refresh();
		Debug.Log($"[WSBuilder] Un-crunched {n} baked-lighting textures for WebGL. Now rebuild: Tools ▸ Codex ▸ Build ▸ WebGL.");
	}

	[MenuItem("Tools/Codex/Build/WebGL (itch.io browser)")]
	public static void BuildWebGL()
	{
		var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
		if (scenes.Length == 0)
		{
			Debug.LogError("[WSBuilder] WebGL BUILD FAILED — no enabled scenes in Build Settings.");
			return;
		}

		if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
		{
			Debug.LogError("[WSBuilder] WebGL module NOT installed. Install it: Unity Hub ▸ Installs ▸ 6000.0.40f1 ▸ ⚙ Add Modules ▸ check 'WebGL Build Support' ▸ Install. Then re-run this menu item.");
			return;
		}

		PlayerSettings.productName = "Whispering Shadows";
		if (string.IsNullOrEmpty(PlayerSettings.companyName) || PlayerSettings.companyName == "DefaultCompany")
			PlayerSettings.companyName = "Whispering Shadows";

		// itch.io-friendly WebGL settings: Brotli + decompression fallback (works without Content-Encoding
		// headers), data caching, and exceptions kept minimal for size/speed.
		PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
		PlayerSettings.WebGL.decompressionFallback = true;
		// dataCaching OFF: Unity's IndexedDB caching pulls in a default cacheControl() that crashes on an
		// undefined URL ("Cannot read properties of undefined (reading 'match')"), which broke loading on
		// itch + locally. Off avoids that path entirely.
		PlayerSettings.WebGL.dataCaching = false;
		PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;

		string root = Directory.GetParent(Application.dataPath).FullName;
		string outDir = Path.Combine(root, "Builds", "WebGL");
		Directory.CreateDirectory(outDir);

		Debug.Log($"[WSBuilder] Building WebGL → {outDir}  (this is SLOW — IL2CPP→WASM can take 10–30 min).");

		var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
		{
			scenes = scenes,
			locationPathName = outDir,
			target = BuildTarget.WebGL,
			targetGroup = BuildTargetGroup.WebGL,
			options = BuildOptions.None,
		});

		var s = report.summary;
		if (s.result == BuildResult.Succeeded)
			Debug.Log($"[WSBuilder] WebGL BUILD SUCCEEDED ✓  {(s.totalSize / (1024.0 * 1024.0)):F1} MB  in {s.totalTime.TotalSeconds:F0}s\n  Folder: {outDir}\n  Next: zip the WHOLE WebGL folder (index.html at root) and upload as an HTML project on itch.");
		else
			Debug.LogError($"[WSBuilder] WebGL BUILD {s.result} — {s.totalErrors} error(s). If it says the WebGL module is missing, install 'WebGL Build Support' via Unity Hub ▸ Installs ▸ (your version) ▸ Add Modules, then retry.");
	}
}
