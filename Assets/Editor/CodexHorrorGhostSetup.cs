using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using WhisperingShadows;

// One-stop horror-ghost setup. Pulls the exported FBX out of Resources/Models,
// configures import settings, and builds a HorrorGhost prefab at
// Assets/Prefabs/HorrorGhost.prefab. Also has a one-click action to swap the
// existing Demo_Ghost visuals in the active scene with the horror mesh.
public static class CodexHorrorGhostSetup
{
	private const string FbxPath = "Assets/Resources/Models/horror_ghost.fbx";
	private const string PrefabFolder = "Assets/Prefabs";
	private const string PrefabPath = "Assets/Prefabs/HorrorGhost.prefab";

	[MenuItem("Tools/Codex/Horror Ghost/Build Prefab")]
	public static void BuildPrefab()
	{
		if (!ConfigureFbxImport()) return;

		var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
		if (fbx == null)
		{
			Debug.LogError($"[HorrorGhost] FBX not found at {FbxPath}. Re-export from Blender first.");
			return;
		}

		// Build the prefab in the scene temporarily, then save it.
		var root = new GameObject("HorrorGhost");
		try
		{
			root.tag = "Untagged";

			var visual = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
			visual.name = "Visual";
			visual.transform.SetParent(root.transform, false);
			// FBX comes in with default scale — character looks ~1.7m tall already.

			// Capsule collider sized to character
			var cap = root.AddComponent<CapsuleCollider>();
			cap.radius = 0.28f;
			cap.height = 1.75f;
			cap.center = new Vector3(0f, 0.87f, 0f);

			// Kinematic rigidbody (so triggers fire, NavMeshAgent drives motion)
			var rb = root.AddComponent<Rigidbody>();
			rb.isKinematic = true;
			rb.useGravity = false;

			// NavMeshAgent — CodexGhostBrain configures most of this itself, but
			// having defaults here means the prefab is usable without the brain.
			var agent = root.AddComponent<NavMeshAgent>();
			agent.radius = 0.3f;
			agent.height = 1.75f;
			agent.speed = 2.5f;
			agent.acceleration = 8f;
			agent.angularSpeed = 360f;
			agent.stoppingDistance = 0.3f;

			// GhostController (visual fade/whisper from the existing system).
			// It auto-collects child renderers in Awake, so no wiring needed.
			root.AddComponent<GhostController>();

			// CodexGhostBrain — drives the behavior per floor
			root.AddComponent<CodexGhostBrain>();

			// Glide bob for the rigless mesh
			var glide = root.AddComponent<CodexHorrorGhostGlide>();
			var so = new SerializedObject(glide);
			var vr = so.FindProperty("visualRoot");
			if (vr != null) { vr.objectReferenceValue = visual.transform; so.ApplyModifiedProperties(); }

			// Make sure the prefab folder exists
			if (!AssetDatabase.IsValidFolder(PrefabFolder))
				AssetDatabase.CreateFolder("Assets", "Prefabs");

			PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
			Debug.Log($"[HorrorGhost] Prefab saved at {PrefabPath}");
		}
		finally
		{
			Object.DestroyImmediate(root);
		}

		AssetDatabase.SaveAssets();
		AssetDatabase.Refresh();
		EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
	}

	[MenuItem("Tools/Codex/Horror Ghost/Replace Demo Ghosts In Scene")]
	public static void ReplaceDemoGhosts()
	{
		var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
		if (fbx == null)
		{
			Debug.LogError($"[HorrorGhost] FBX not found at {FbxPath}");
			return;
		}

		// Find Demo_Ghost objects in the open scene(s)
		var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		var targets = new List<Transform>();
		foreach (var t in all)
		{
			if (t == null) continue;
			if (t.name.StartsWith("Demo_Ghost") && t.parent != null && !t.name.Contains("Visual"))
			{
				// Only take the top-level Demo_Ghost objects (skip nested children)
				if (t.GetComponent<CodexGhostBrain>() != null || t.GetComponentInChildren<MeshRenderer>() != null || t.GetComponentInChildren<SkinnedMeshRenderer>() != null)
					targets.Add(t);
			}
		}
		// Also catch root-level Demo_Ghost objects (parent may be scene root, parent == null)
		foreach (var t in all)
		{
			if (t == null) continue;
			if (t.name.StartsWith("Demo_Ghost") && t.parent == null)
				if (!targets.Contains(t)) targets.Add(t);
		}

		if (targets.Count == 0)
		{
			Debug.LogWarning("[HorrorGhost] No Demo_Ghost objects found in the open scene.");
			return;
		}

		int swapped = 0;
		foreach (var t in targets)
		{
			// Remove existing visual children
			var existingRenderers = t.GetComponentsInChildren<Renderer>(true);
			var visualParents = new HashSet<Transform>();
			foreach (var r in existingRenderers)
			{
				// Walk up to a direct child of t and mark for removal
				Transform p = r.transform;
				while (p.parent != null && p.parent != t) p = p.parent;
				if (p != t) visualParents.Add(p);
			}
			foreach (var vp in visualParents)
			{
				Undo.DestroyObjectImmediate(vp.gameObject);
			}

			// Add horror visual under this ghost
			var visual = (GameObject)PrefabUtility.InstantiatePrefab(fbx, t);
			visual.name = "HorrorVisual";
			visual.transform.localPosition = Vector3.zero;
			visual.transform.localRotation = Quaternion.identity;
			visual.transform.localScale = Vector3.one;

			// Make sure glide is present
			if (t.GetComponent<CodexHorrorGhostGlide>() == null)
			{
				var glide = Undo.AddComponent<CodexHorrorGhostGlide>(t.gameObject);
				var so = new SerializedObject(glide);
				var vr = so.FindProperty("visualRoot");
				if (vr != null) { vr.objectReferenceValue = visual.transform; so.ApplyModifiedProperties(); }
			}

			// Refresh GhostController's renderer cache by re-adding-style trick:
			// it picks up children in Awake at runtime, so nothing needed here.
			swapped++;
		}

		Debug.Log($"[HorrorGhost] Replaced visuals on {swapped} Demo_Ghost objects.");
	}

	// Configure the imported FBX as Generic-rig (none), no animation, real-scale.
	private static bool ConfigureFbxImport()
	{
		var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
		if (importer == null)
		{
			Debug.LogError($"[HorrorGhost] No ModelImporter at {FbxPath} — Unity hasn't imported the FBX yet. Refresh Assets and try again.");
			return false;
		}
		bool changed = false;
		if (importer.animationType != ModelImporterAnimationType.None)
		{
			importer.animationType = ModelImporterAnimationType.None;
			changed = true;
		}
		if (importer.importAnimation)
		{
			importer.importAnimation = false;
			changed = true;
		}
		if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
		{
			importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
			changed = true;
		}
		// CRITICAL: ignore FBX-embedded scale so the character isn't 100x huge.
		// Transforms are already applied in Blender; vertex positions are in meters.
		if (importer.useFileScale)
		{
			importer.useFileScale = false;
			changed = true;
		}
		if (Mathf.Abs(importer.globalScale - 1f) > 0.0001f)
		{
			importer.globalScale = 1f;
			changed = true;
		}
		if (changed)
		{
			importer.SaveAndReimport();
			Debug.Log("[HorrorGhost] FBX import settings configured (Generic, no anim, scale=1, useFileScale=false).");
		}
		return true;
	}
}
