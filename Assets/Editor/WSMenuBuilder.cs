using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using WhisperingShadows.UI;

/// <summary>
/// One-click builder for the front-end. Creates Assets/MainMenu.unity (a tiny scene holding just the
/// WSMenu component, which builds the whole UI at runtime), seeds Resources/Menu/ with the existing
/// logo, and registers MainMenu + the game scene in Build Settings (MainMenu first). Does NOT modify
/// the game scene — the new menu scene is created additively and saved on its own.
/// </summary>
public static class WSMenuBuilder
{
	const string MenuScenePath = "Assets/MainMenu.unity";
	const string GameScenePath = "Assets/F4.unity";
	const string ResMenuDir = "Assets/Resources/Menu";
	const string LogoSrc = "Assets/UI/Icons/whispering_shadows_rect_320x180.png";

	[MenuItem("Tools/Codex/UI/Set Build Scenes (MainMenu + F4 only)")]
	public static void SetBuildScenes()
	{
		var list = new List<EditorBuildSettingsScene>();
		if (File.Exists(MenuScenePath)) list.Add(new EditorBuildSettingsScene(MenuScenePath, true));
		if (File.Exists(GameScenePath)) list.Add(new EditorBuildSettingsScene(GameScenePath, true));
		EditorBuildSettings.scenes = list.ToArray();
		Debug.Log("[WSMenuBuilder] Build scenes = " + string.Join(", ", list.ConvertAll(s => s.path)) + "  (CA3 removed; file not deleted).");
	}

	[MenuItem("Tools/Codex/UI/Build Main Menu Scene")]
	public static void BuildMainMenuScene()
	{
		// 1) Seed Resources/Menu/logo from the existing title art so the menu isn't blank.
		Directory.CreateDirectory(ResMenuDir);
		string logoDst = ResMenuDir + "/logo.png";
		if (File.Exists(LogoSrc) && !File.Exists(logoDst))
		{
			File.Copy(LogoSrc, logoDst, true);
			AssetDatabase.ImportAsset(logoDst);
			var ti = AssetImporter.GetAtPath(logoDst) as TextureImporter;
			if (ti != null) { ti.textureType = TextureImporterType.Sprite; ti.SaveAndReimport(); }
		}

		// 2) Create the menu scene ADDITIVELY so the currently-open game scene is untouched.
		var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

		var menuGo = new GameObject("WSMenu");
		menuGo.AddComponent<WSMenu>();
		SceneManager.MoveGameObjectToScene(menuGo, scene);

		EditorSceneManager.SaveScene(scene, MenuScenePath);
		EditorSceneManager.CloseScene(scene, true);

		// 3) Register scenes in Build Settings: MainMenu at index 0, the game scene next.
		var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
		list.RemoveAll(s => s.path == MenuScenePath); // ensure menu is first, no dupes
		list.Insert(0, new EditorBuildSettingsScene(MenuScenePath, true));
		bool hasGame = list.Exists(s => s.path == GameScenePath);
		if (!hasGame && File.Exists(GameScenePath))
			list.Add(new EditorBuildSettingsScene(GameScenePath, true));
		EditorBuildSettings.scenes = list.ToArray();

		AssetDatabase.SaveAssets();
		Debug.Log($"[WSMenuBuilder] Built {MenuScenePath} (set as first build scene). Build order:\n" +
		          string.Join("\n", System.Array.ConvertAll(EditorBuildSettings.scenes, s => (s.enabled ? "[x] " : "[ ] ") + s.path)));
	}
}
