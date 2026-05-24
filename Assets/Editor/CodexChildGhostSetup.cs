using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

// One-click setup for the Floor 2 "counting kid" horror entity:
//   - Configures the rigged Mixamo FBX (horror_kid.fbx) as Humanoid
//   - Configures animation FBXs (run / turn / crawl) to share the kid avatar
//   - Builds an AnimatorController at Assets/Prefabs/HorrorKid.controller
//   - Builds HorrorKid.prefab with NavMeshAgent + CodexChildGhost + Animator
//   - "Place" action drops it into the open scene at Floor 2 and disables the
//     Floor 2 Demo_Ghost so the kid is the floor 2 entity.
public static class CodexChildGhostSetup
{
	private const string FbxKid       = "Assets/Resources/Models/Mixamo/horror_kid.fbx";
	private const string FbxRun       = "Assets/Resources/Models/Mixamo/anim_run.fbx";
	private const string FbxTurn      = "Assets/Resources/Models/Mixamo/anim_turn.fbx";
	private const string FbxCrawl     = "Assets/Resources/Models/Mixamo/anim_crawl.fbx";
	private const string ControllerPath = "Assets/Prefabs/HorrorKid.controller";
	private const string PrefabPath     = "Assets/Prefabs/HorrorKid.prefab";

	[MenuItem("Tools/Codex/Horror Kid/1. Configure FBX Rigs")]
	public static void ConfigureRigs()
	{
		var kidImporter = GetImporter(FbxKid);
		if (kidImporter == null) return;
		bool kidChanged = false;
		if (kidImporter.animationType != ModelImporterAnimationType.Human)
		{
			kidImporter.animationType = ModelImporterAnimationType.Human;
			kidImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
			kidChanged = true;
		}
		if (kidImporter.useFileScale) { kidImporter.useFileScale = false; kidChanged = true; }
		if (Mathf.Abs(kidImporter.globalScale - 1f) > 0.001f) { kidImporter.globalScale = 1f; kidChanged = true; }
		// Make sure we generate clips that loop nicely if any are baked in
		if (kidChanged) kidImporter.SaveAndReimport();

		var kidAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(FbxKid);
		if (kidAvatar == null)
		{
			Debug.LogError("[HorrorKid] Could not get Avatar from horror_kid.fbx after import. Open the FBX importer manually and confirm the rig is Humanoid.");
			return;
		}

		foreach (var path in new[] { FbxRun, FbxTurn, FbxCrawl })
		{
			var imp = GetImporter(path);
			if (imp == null) continue;
			bool changed = false;
			if (imp.animationType != ModelImporterAnimationType.Human) { imp.animationType = ModelImporterAnimationType.Human; changed = true; }
			if (imp.avatarSetup != ModelImporterAvatarSetup.CopyFromOther) { imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; changed = true; }
			if (imp.sourceAvatar != kidAvatar) { imp.sourceAvatar = kidAvatar; changed = true; }
			if (imp.useFileScale) { imp.useFileScale = false; changed = true; }
			if (Mathf.Abs(imp.globalScale - 1f) > 0.001f) { imp.globalScale = 1f; changed = true; }

			// Loop the animations and rename to something human
			var clips = imp.defaultClipAnimations;
			if (clips != null && clips.Length > 0)
			{
				string newName = path == FbxRun ? "Run" : (path == FbxTurn ? "Turn" : "Crawl");
				bool loop = path == FbxRun || path == FbxCrawl;
				if (clips[0].name != newName || clips[0].loopTime != loop)
				{
					clips[0].name = newName;
					clips[0].loopTime = loop;
					imp.clipAnimations = clips;
					changed = true;
				}
			}
			if (changed) imp.SaveAndReimport();
		}

		Debug.Log("[HorrorKid] Rigs configured: kid=Humanoid, animations CopyFromOther + looped where appropriate.");
	}

	[MenuItem("Tools/Codex/Horror Kid/2. Build Animator Controller")]
	public static void BuildController()
	{
		EnsureFolder("Assets/Prefabs");

		var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
		ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
		ctrl.AddParameter("Turn", AnimatorControllerParameterType.Trigger);

		var sm = ctrl.layers[0].stateMachine;

		var runClip   = LoadClip(FbxRun,  "Run");
		var turnClip  = LoadClip(FbxTurn, "Turn");

		if (runClip == null || turnClip == null)
		{
			Debug.LogError($"[HorrorKid] Could not find Run/Turn clips. run={runClip} turn={turnClip}. Did step 1 succeed?");
			return;
		}

		// States
		var idle = sm.AddState("Idle"); idle.motion = runClip; idle.speed = 0f; // freeze the run pose as 'standing'
		var turn = sm.AddState("Turn"); turn.motion = turnClip; turn.speed = 1f;
		var run  = sm.AddState("Run");  run.motion  = runClip;  run.speed = 1f;

		sm.defaultState = idle;

		// Transitions
		// Idle → Turn  : Turn trigger
		var t1 = idle.AddTransition(turn);
		t1.hasExitTime = false;
		t1.duration = 0.05f;
		t1.AddCondition(AnimatorConditionMode.If, 0, "Turn");

		// Turn → Run   : after Turn finishes
		var t2 = turn.AddTransition(run);
		t2.hasExitTime = true;
		t2.exitTime = 0.9f;
		t2.duration = 0.1f;

		// Run → Idle   : Speed < 0.1
		var t3 = run.AddTransition(idle);
		t3.hasExitTime = false;
		t3.duration = 0.15f;
		t3.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

		// Idle → Run   : Speed > 0.1 (covers Returning state)
		var t4 = idle.AddTransition(run);
		t4.hasExitTime = false;
		t4.duration = 0.15f;
		t4.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

		AssetDatabase.SaveAssets();
		Debug.Log($"[HorrorKid] AnimatorController saved at {ControllerPath}");
	}

	[MenuItem("Tools/Codex/Horror Kid/3. Build Kid Prefab")]
	public static void BuildPrefab()
	{
		var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxKid);
		var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
		if (fbx == null) { Debug.LogError($"Missing {FbxKid}"); return; }
		if (controller == null) { Debug.LogError($"Missing {ControllerPath}. Run step 2 first."); return; }

		var root = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
		root.name = "HorrorKid";
		try
		{
			// The root from the FBX has the Animator; ensure controller is assigned
			var anim = root.GetComponent<Animator>();
			if (anim == null) anim = root.AddComponent<Animator>();
			anim.runtimeAnimatorController = controller;
			anim.applyRootMotion = false;

			// Capsule collider
			var cap = root.GetComponent<CapsuleCollider>();
			if (cap == null) cap = root.AddComponent<CapsuleCollider>();
			cap.radius = 0.28f;
			cap.height = 1.7f;
			cap.center = new Vector3(0f, 0.85f, 0f);

			// Kinematic rigidbody
			var rb = root.GetComponent<Rigidbody>();
			if (rb == null) rb = root.AddComponent<Rigidbody>();
			rb.isKinematic = true;
			rb.useGravity = false;

			// NavMeshAgent
			var agent = root.GetComponent<NavMeshAgent>();
			if (agent == null) agent = root.AddComponent<NavMeshAgent>();
			agent.radius = 0.3f;
			agent.height = 1.7f;
			agent.speed = 1.8f;
			agent.acceleration = 12f;
			agent.angularSpeed = 540f;

			// Brain
			if (root.GetComponent<CodexChildGhost>() == null) root.AddComponent<CodexChildGhost>();

			EnsureFolder("Assets/Prefabs");
			PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
			Debug.Log($"[HorrorKid] Prefab saved at {PrefabPath}");
		}
		finally
		{
			Object.DestroyImmediate(root);
		}
		AssetDatabase.SaveAssets();
	}

	[MenuItem("Tools/Codex/Horror Kid/4. Place On Floor 2 + Disable Floor 2 Ghost")]
	public static void PlaceOnFloor2()
	{
		var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
		if (prefab == null) { Debug.LogError($"Missing {PrefabPath}. Run step 3 first."); return; }

		// Find Demo_Ghost closest to Y = -5.94 (per project memo, floor 2 lift)
		var ghosts = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		Transform floor2Ghost = null;
		float bestDy = float.MaxValue;
		foreach (var t in ghosts)
		{
			if (t == null || !t.name.StartsWith("Demo_Ghost") || t.parent != null) continue;
			float dy = Mathf.Abs(t.position.y - (-5.94f));
			if (dy < bestDy) { bestDy = dy; floor2Ghost = t; }
		}
		if (floor2Ghost == null)
		{
			Debug.LogWarning("[HorrorKid] No floor-2 Demo_Ghost found. Placing kid at world origin Y=-5.94.");
		}

		Vector3 spawnPos = floor2Ghost != null ? floor2Ghost.position : new Vector3(0f, -5.94f, 0f);
		Quaternion spawnRot = floor2Ghost != null ? floor2Ghost.rotation : Quaternion.identity;

		// Nudge into a corner: walk +Z 3m and snap to nearest wall? For now just keep ghost spawn.
		// Sample NavMesh
		if (NavMesh.SamplePosition(spawnPos, out var hit, 6f, NavMesh.AllAreas))
			spawnPos = hit.position;

		// Spawn the kid
		var kid = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
		kid.name = "HorrorKid_Floor2";
		kid.transform.position = spawnPos;
		kid.transform.rotation = spawnRot;
		Undo.RegisterCreatedObjectUndo(kid, "Place HorrorKid");

		// Disable floor 2 ghost so we only have the kid here
		if (floor2Ghost != null)
		{
			Undo.RecordObject(floor2Ghost.gameObject, "Disable Floor 2 Demo Ghost");
			floor2Ghost.gameObject.SetActive(false);
			Debug.Log($"[HorrorKid] Disabled {floor2Ghost.name} at Y={floor2Ghost.position.y:F2}");
		}

		Selection.activeGameObject = kid;
		EditorGUIUtility.PingObject(kid);
		Debug.Log($"[HorrorKid] Placed at {spawnPos}. Move it into the corner facing the wall manually in the Scene view.");
	}

	[MenuItem("Tools/Codex/Horror Kid/5. Run Full Setup (1→4)")]
	public static void RunAll()
	{
		ConfigureRigs();
		BuildController();
		BuildPrefab();
		PlaceOnFloor2();
	}

	[MenuItem("Tools/Codex/Horror Kid/Resize Kid To Child (0.65)")]
	public static void ResizeKidToChild()
	{
		const float scale = 0.65f; // ~1.13m tall — creepy small kid
		ApplyKidScale(scale);
	}

	[MenuItem("Tools/Codex/Horror Kid/Resize Kid To Adult (1.0)")]
	public static void ResizeKidToAdult()
	{
		ApplyKidScale(1f);
	}

	private static void ApplyKidScale(float scale)
	{
		// 1) Update prefab
		var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
		if (prefab != null)
		{
			var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
			contents.transform.localScale = Vector3.one * scale;
			// Rescale collider proportionally (capsule designed for 1.75m height)
			var cap = contents.GetComponent<CapsuleCollider>();
			if (cap != null)
			{
				cap.radius = 0.28f;
				cap.height = 1.7f;
				cap.center = new Vector3(0f, 0.85f, 0f);
			}
			// NavMeshAgent height/radius stay in world units, so they don't scale with transform.
			// Set them so the agent matches the visible character at the new scale.
			var agent = contents.GetComponent<NavMeshAgent>();
			if (agent != null)
			{
				agent.radius = 0.28f * scale;
				agent.height = 1.7f * scale;
			}
			PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
			PrefabUtility.UnloadPrefabContents(contents);
			Debug.Log($"[HorrorKid] Prefab scale set to {scale}");
		}

		// 2) Update any scene instances
		var instances = Object.FindObjectsByType<CodexChildGhost>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		foreach (var k in instances)
		{
			Undo.RecordObject(k.transform, "Resize Horror Kid");
			k.transform.localScale = Vector3.one * scale;
			var agent = k.GetComponent<NavMeshAgent>();
			if (agent != null)
			{
				agent.radius = 0.28f * scale;
				agent.height = 1.7f * scale;
			}
			EditorUtility.SetDirty(k.gameObject);
		}
		Debug.Log($"[HorrorKid] Resized {instances.Length} kid instance(s) in scene to scale {scale}.");
	}

	[MenuItem("Tools/Codex/Horror Kid/Spawn Hide Closet (at scene origin)")]
	public static void SpawnHideZone()
	{
		var go = new GameObject("HideZone_Closet");
		go.transform.position = Vector3.zero;
		var box = go.AddComponent<BoxCollider>();
		box.isTrigger = true;
		box.size = new Vector3(0.8f, 1.9f, 0.6f);
		box.center = new Vector3(0f, 0.95f, 0f);
		go.AddComponent<CodexHideZone>();
		Undo.RegisterCreatedObjectUndo(go, "Spawn HideZone");
		Selection.activeGameObject = go;
		EditorGUIUtility.PingObject(go);
		Debug.Log("[HorrorKid] Spawned HideZone_Closet at origin. Drag it into a closet/corner on Floor 2.");
	}

	[MenuItem("Tools/Codex/Horror Kid/Spawn Hide Closet Near Kid")]
	public static void SpawnHideZoneNearKid()
	{
		var kid = GameObject.Find("HorrorKid_Floor2");
		Vector3 pos = kid != null ? kid.transform.position + new Vector3(5f, 0f, 0f) : Vector3.zero;
		if (NavMesh.SamplePosition(pos, out var hit, 6f, NavMesh.AllAreas)) pos = hit.position;

		var go = new GameObject("HideZone_Closet");
		go.transform.position = pos;
		var box = go.AddComponent<BoxCollider>();
		box.isTrigger = true;
		box.size = new Vector3(0.8f, 1.9f, 0.6f);
		box.center = new Vector3(0f, 0.95f, 0f);
		go.AddComponent<CodexHideZone>();
		Undo.RegisterCreatedObjectUndo(go, "Spawn HideZone");
		Selection.activeGameObject = go;
		EditorGUIUtility.PingObject(go);
		Debug.Log($"[HorrorKid] Spawned HideZone_Closet ~5m from kid at {pos}. Reposition into the nearest doorway/corner.");
	}

	// ─── helpers ─────────────────────────────────────────────────
	private static ModelImporter GetImporter(string path)
	{
		var imp = AssetImporter.GetAtPath(path) as ModelImporter;
		if (imp == null) Debug.LogError($"[HorrorKid] No ModelImporter at {path}. Did the file copy + Refresh run?");
		return imp;
	}

	private static AnimationClip LoadClip(string fbxPath, string expectedName)
	{
		var objs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
		AnimationClip first = null;
		foreach (var o in objs)
		{
			if (o is AnimationClip c)
			{
				if (c.name == expectedName) return c;
				if (first == null && !c.name.StartsWith("__preview__")) first = c;
			}
		}
		return first;
	}

	private static void EnsureFolder(string path)
	{
		if (AssetDatabase.IsValidFolder(path)) return;
		var parent = Path.GetDirectoryName(path).Replace('\\', '/');
		var leaf = Path.GetFileName(path);
		if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
		AssetDatabase.CreateFolder(parent, leaf);
	}
}
