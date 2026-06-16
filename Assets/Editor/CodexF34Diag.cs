using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

public static class CodexF34Diag
{
	// Deep movement diagnostic — run IN PLAY MODE. Compares the nurse to the ghosts that work,
	// measures actual NavMesh coverage/path status, and detects duplicate movers.
	[MenuItem("Tools/Codex/F34/Diag: Movement Deep (PLAY)")]
	public static void DiagMovementDeep()
	{
		if (!Application.isPlaying) { Debug.LogWarning("[MoveDiag] Press PLAY first, then run this."); return; }

		var sb = new StringBuilder();
		sb.AppendLine("=== MOVEMENT DEEP DIAG ===");
		var player = GameObject.FindGameObjectWithTag("Player");
		Vector3 ppos = player != null ? player.transform.position : Vector3.zero;
		sb.AppendLine($"Player pos={ppos:F2}");

		var tri = NavMesh.CalculateTriangulation();
		sb.AppendLine($"Whole NavMesh: verts={tri.vertices.Length} tris={tri.indices.Length / 3}");

		DumpMover(sb, "NURSE",  Object.FindObjectsByType<CodexNurseGhost>(FindObjectsInactive.Include, FindObjectsSortMode.None), ppos);
		DumpMover(sb, "SPIDER", Object.FindObjectsByType<CodexSpiderGhost>(FindObjectsInactive.Include, FindObjectsSortMode.None), ppos);
		DumpMover(sb, "CHILD",  Object.FindObjectsByType<CodexChildGhost>(FindObjectsInactive.Include, FindObjectsSortMode.None), ppos);
		DumpMover(sb, "PATIENT",Object.FindObjectsByType<CodexPatientNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None), ppos);

		Debug.Log(sb.ToString());
	}

	private static void DumpMover(StringBuilder sb, string label, Object[] comps, Vector3 ppos)
	{
		sb.AppendLine($"\n===== {label}: {comps.Length} instance(s) =====");
		foreach (var comp in comps)
		{
			var mb = comp as MonoBehaviour;
			if (mb == null) continue;
			var go = mb.gameObject;
			var t = go.transform;
			sb.AppendLine($"-- {go.name}  pos={t.position:F2} scale={t.lossyScale:F2} active={go.activeInHierarchy} enabled={mb.enabled}");

			var anims = go.GetComponentsInChildren<Animator>(true);
			foreach (var a in anims)
				sb.AppendLine($"   Animator '{a.name}' applyRootMotion={a.applyRootMotion} ctrl={(a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "<none>")}");

			var rb = go.GetComponent<Rigidbody>();
			if (rb != null) sb.AppendLine($"   Rigidbody kinematic={rb.isKinematic} vel={rb.linearVelocity:F2}");

			var ag = go.GetComponent<NavMeshAgent>();
			if (ag != null) sb.AppendLine($"   Agent enabled={ag.enabled} onMesh={(ag.enabled && ag.isOnNavMesh)} updatePos={ag.updatePosition} vel={ag.velocity:F2}");
			else sb.AppendLine("   Agent <none>");

			bool under = NavMesh.SamplePosition(t.position, out var hit, 2f, NavMesh.AllAreas);
			sb.AppendLine($"   NavMesh under it: {(under ? "YES dist=" + Vector3.Distance(t.position, hit.position).ToString("F2") : "NONE within 2m")}");

			var path = new NavMeshPath();
			NavMesh.CalculatePath(t.position, ppos, NavMesh.AllAreas, path);
			sb.AppendLine($"   Path to player: status={path.status} corners={path.corners.Length}");

			int on = 0, total = 0;
			for (int dx = -10; dx <= 10; dx += 2)
				for (int dz = -10; dz <= 10; dz += 2)
				{
					total++;
					if (NavMesh.SamplePosition(new Vector3(t.position.x + dx, t.position.y, t.position.z + dz), out _, 1.5f, NavMesh.AllAreas)) on++;
				}
			sb.AppendLine($"   NavMesh coverage ±10m: {on}/{total} points (higher = more room to walk)");
		}
	}

	[MenuItem("Tools/Codex/F34/Diag: Player State (in Play mode)")]
	public static void DumpPlayerState()
	{
		if (!Application.isPlaying)
		{
			Debug.LogWarning("[Diag] Not in Play mode. Press Play first, then run this.");
			return;
		}

		var sb = new StringBuilder();
		sb.AppendLine($"Time.timeScale = {Time.timeScale}");
		sb.AppendLine($"Cursor.lockState = {Cursor.lockState}  visible={Cursor.visible}");
		sb.AppendLine($"AudioListener.pause = {AudioListener.pause}");

		var player = GameObject.FindGameObjectWithTag("Player");
		if (player == null)
		{
			sb.AppendLine("NO PLAYER FOUND (tag=Player)");
			Debug.Log(sb.ToString());
			return;
		}
		sb.AppendLine($"\nPlayer GO '{player.name}' active={player.activeInHierarchy}");

		foreach (var c in player.GetComponents<MonoBehaviour>())
		{
			if (c == null) continue;
			sb.AppendLine($"  {c.GetType().Name}  enabled={c.enabled}");
		}

		var cam = Camera.main;
		sb.AppendLine($"\nMain Camera = {(cam != null ? cam.name : "<null>")}");
		if (cam != null)
		{
			foreach (var c in cam.GetComponents<MonoBehaviour>())
			{
				if (c == null) continue;
				sb.AppendLine($"  {c.GetType().Name}  enabled={c.enabled}");
			}
		}

		// Note overlay open?
		var overlay = GameObject.Find("CodexNoteOverlay");
		sb.AppendLine($"\nCodexNoteOverlay in scene = {(overlay != null ? "YES active=" + overlay.activeInHierarchy : "NO")}");

		Debug.Log(sb.ToString());
	}


	[MenuItem("Tools/Codex/F34/Diag: Scene State (edit OR play)")]
	public static void DumpSceneState()
	{
		var sb = new StringBuilder();
		sb.AppendLine($"=== DIAG (isPlaying={Application.isPlaying}, time={System.DateTime.Now:HH:mm:ss}) ===");
		sb.AppendLine($"Time.timeScale = {Time.timeScale}   AudioListener.pause = {AudioListener.pause}");
		if (Application.isPlaying)
			sb.AppendLine($"Cursor.lockState = {Cursor.lockState}  visible={Cursor.visible}");

		// Player
		var player = GameObject.FindGameObjectWithTag("Player");
		if (player == null)
			sb.AppendLine("\n!! NO PLAYER tagged 'Player' in scene !!");
		else
		{
			var p = player.transform.position;
			sb.AppendLine($"\nPlayer '{player.name}' active={player.activeInHierarchy}");
			sb.AppendLine($"  position=({p.x:F2}, {p.y:F2}, {p.z:F2})");
			int floor = p.y < -7f ? 1 : p.y < -4f ? 2 : p.y < -1f ? 3 : 4;
			sb.AppendLine($"  detected floor = F{floor}");
			foreach (var c in player.GetComponents<MonoBehaviour>())
			{
				if (c == null) continue;
				sb.AppendLine($"    {c.GetType().Name}  enabled={c.enabled}");
			}
			var spawn = player.GetComponent<CodexSpawnInRoom>();
			if (spawn != null)
			{
				var so = new SerializedObject(spawn);
				var tf = so.FindProperty("testFloor");
				var rn = so.FindProperty("roomName");
				sb.AppendLine($"  testFloor = {(tf != null ? tf.intValue.ToString() : "?")}   roomName='{(rn != null ? rn.stringValue : "?")}'");
			}
		}

		// F34_Entities
		var root = GameObject.Find("F34_Entities");
		sb.AppendLine($"\nF34_Entities = {(root != null ? "YES, " + root.transform.childCount + " children" : "NO")}");
		if (root != null)
		{
			foreach (Transform ch in root.transform)
				sb.AppendLine($"  - {ch.name}  pos=({ch.position.x:F1},{ch.position.y:F1},{ch.position.z:F1})  active={ch.gameObject.activeInHierarchy}");
		}

		// Lift positions
		for (int i = 1; i <= 4; i++)
		{
			var lift = GameObject.Find($"lift_model ({i})");
			if (lift != null)
				sb.AppendLine($"  lift_model ({i}) at Y={lift.transform.position.y:F2}");
		}

		// FloorCuller
		var fc = Object.FindObjectOfType<CodexFloorCuller>();
		sb.AppendLine($"\nCodexFloorCuller = {(fc != null ? "present" : "NOT present")}");

		Debug.Log(sb.ToString());
	}

	[MenuItem("Tools/Codex/F34/Diag: WHAT IS BLOCKING THE CAMERA")]
	public static void WhatIsBlockingTheCamera()
	{
		var sb = new StringBuilder();
		sb.AppendLine($"=== WHAT IS BLOCKING THE CAMERA (isPlaying={Application.isPlaying}) ===");

		var cam = Camera.main;
		if (cam == null)
		{
			sb.AppendLine("!! No Camera.main in scene.");
			Debug.Log(sb.ToString());
			return;
		}
		sb.AppendLine($"Camera.main = '{cam.name}'  worldPos={cam.transform.position}  forward={cam.transform.forward}");

		// A) Raycast forward — every collider in front of the camera within 5m
		sb.AppendLine("\n[A] Forward raycast (5m, every collider):");
		var hits = Physics.RaycastAll(cam.transform.position, cam.transform.forward, 5f, ~0, QueryTriggerInteraction.Collide);
		System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
		if (hits.Length == 0) sb.AppendLine("   (nothing within 5m)");
		else
		{
			for (int i = 0; i < hits.Length; i++)
				sb.AppendLine($"   [{i + 1}] @ {hits[i].distance:F2}m  '{hits[i].collider.gameObject.name}'  path={GetFullPath(hits[i].collider.transform)}");
		}

		// B) Every recursive child of Main Camera
		sb.AppendLine("\n[B] Recursive children of Main Camera:");
		int childCount = 0;
		WalkChildren(cam.transform, sb, "   ", ref childCount);
		if (childCount == 0) sb.AppendLine("   (no children)");

		// C) Every active ScreenSpaceOverlay Canvas + its full-screen Image children
		sb.AppendLine("\n[C] ScreenSpaceOverlay canvases (visible only in Game view):");
		var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
		int overlayCount = 0;
		foreach (var c in canvases)
		{
			if (c == null) continue;
			if (c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
			overlayCount++;
			sb.AppendLine($"   Canvas '{c.name}' sortOrder={c.sortingOrder}  path={GetFullPath(c.transform)}");
			foreach (var img in c.GetComponentsInChildren<UnityEngine.UI.Image>(true))
			{
				if (img == null) continue;
				var rt = img.rectTransform;
				var rect = rt.rect;
				sb.AppendLine($"     Image '{img.name}'  rect=({rect.width:F0}x{rect.height:F0})  alpha={img.color.a:F2}  sprite={(img.sprite != null ? img.sprite.name : "<null>")}  active={img.gameObject.activeInHierarchy}");
			}
		}
		if (overlayCount == 0) sb.AppendLine("   (none active)");

		// D) Specific known prop / overlay / template names
		sb.AppendLine("\n[D] Named props / overlays / templates in scene:");
		string[] suspects = {
			"DroppedCamera", "DroppedTorch", "DroppedGun",
			"_PropTemplate_Torch", "_PropTemplate_Gun", "_PropTemplate_Camera",
			"CodexTorchLight", "CodexTorchHUD", "CodexGunHUD", "CodexMeatHUD",
			"CodexVisionDarkOverlay", "CodexNoteOverlay"
		};
		bool foundAny = false;
		foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (t == null) continue;
			string n = t.name;
			foreach (var s in suspects)
			{
				if (n.Equals(s, System.StringComparison.OrdinalIgnoreCase) || n.StartsWith(s, System.StringComparison.OrdinalIgnoreCase))
				{
					foundAny = true;
					var p = t.position;
					var ls = t.lossyScale;
					sb.AppendLine($"   '{n}'  active={t.gameObject.activeInHierarchy}  worldPos=({p.x:F2},{p.y:F2},{p.z:F2})  worldScale=({ls.x:F2},{ls.y:F2},{ls.z:F2})  parent={(t.parent != null ? GetFullPath(t.parent) : "<root>")}");
					break;
				}
			}
		}
		if (!foundAny) sb.AppendLine("   (no suspect objects present)");

		// E) Every active Renderer with bounds.center within 1m of the camera
		sb.AppendLine("\n[E] Renderers with bounds.center within 1.0m of camera:");
		int closeCount = 0;
		foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
		{
			if (r == null || !r.enabled) continue;
			float d = Vector3.Distance(r.bounds.center, cam.transform.position);
			if (d > 1.0f) continue;
			closeCount++;
			sb.AppendLine($"   @ {d:F2}m  '{r.gameObject.name}'  bounds.size=({r.bounds.size.x:F2},{r.bounds.size.y:F2},{r.bounds.size.z:F2})  path={GetFullPath(r.transform)}");
		}
		if (closeCount == 0) sb.AppendLine("   (no renderers within 1m of camera)");

		Debug.Log(sb.ToString());
	}

	private static void WalkChildren(Transform t, StringBuilder sb, string indent, ref int count)
	{
		for (int i = 0; i < t.childCount; i++)
		{
			var ch = t.GetChild(i);
			count++;
			bool hasRenderer = ch.GetComponent<Renderer>() != null;
			bool hasMesh = ch.GetComponent<MeshFilter>() != null;
			bool hasCanvas = ch.GetComponent<Canvas>() != null;
			bool hasLight = ch.GetComponent<Light>() != null;
			var lp = ch.localPosition;
			sb.AppendLine($"{indent}'{ch.name}'  active={ch.gameObject.activeInHierarchy}  localPos=({lp.x:F2},{lp.y:F2},{lp.z:F2})  hasRenderer={hasRenderer} hasMesh={hasMesh} hasCanvas={hasCanvas} hasLight={hasLight}");
			WalkChildren(ch, sb, indent + "   ", ref count);
		}
	}

	[MenuItem("Tools/Codex/F34/Diag: Find Rogue Lights (F3/F4)")]
	public static void FindRogueLights()
	{
		var sb = new StringBuilder();
		sb.AppendLine("=== Rogue Light Hunt (F3/F4 only — Y > -4) ===");
		sb.AppendLine("These are non-directional lights whose ancestor doesn't look like a building module.");
		sb.AppendLine("");

		int rogueCount = 0;
		foreach (var lt in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (lt == null) continue;
			if (lt.type == LightType.Directional) continue;
			if (lt.transform.position.y < -4f) continue; // skip F1/F2

			// Walk up parents — is this light inside a known building module / lift / fixture?
			bool insideKnown = false;
			Transform cur = lt.transform;
			while (cur != null)
			{
				string n = cur.name;
				if (n.IndexOf("P_Module", System.StringComparison.OrdinalIgnoreCase) >= 0
					|| n.IndexOf("lift_model", System.StringComparison.OrdinalIgnoreCase) >= 0
					|| n.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) >= 0
					|| n.IndexOf("Lamp", System.StringComparison.OrdinalIgnoreCase) >= 0
					|| n.IndexOf("Light_", System.StringComparison.OrdinalIgnoreCase) >= 0
					|| n.IndexOf("Ceiling", System.StringComparison.OrdinalIgnoreCase) >= 0)
				{
					insideKnown = true;
					break;
				}
				cur = cur.parent;
			}

			if (!insideKnown)
			{
				rogueCount++;
				var p = lt.transform.position;
				sb.AppendLine($"[{rogueCount}] '{lt.gameObject.name}'  type={lt.type}  intensity={lt.intensity:F1}");
				sb.AppendLine($"       path = {GetFullPath(lt.transform)}");
				sb.AppendLine($"       pos  = ({p.x:F1}, {p.y:F1}, {p.z:F1})");
			}
		}

		if (rogueCount == 0)
			sb.AppendLine("No rogue lights found on F3/F4.");
		else
			sb.AppendLine($"\nFound {rogueCount} candidate(s). Use Step 'Kill Rogue Lights' to delete them, or click each path in console to inspect.");

		Debug.Log(sb.ToString());
	}

	[MenuItem("Tools/Codex/F34/Diag: Kill F34 Pickup Lights ONLY")]
	public static void KillF34PickupLights()
	{
		// SAFE — only deletes Lights that live inside a TorchPickup/GunPickup/MeatPickup instance.
		// Won't touch real scene lights, player flashlight, or building fixtures.
		int killed = 0;
		var sb = new StringBuilder();
		foreach (var lt in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (lt == null) continue;

			bool insidePickup = false;
			Transform cur = lt.transform;
			while (cur != null)
			{
				string n = cur.name;
				if (n.IndexOf("TorchPickup", System.StringComparison.OrdinalIgnoreCase) >= 0
					|| n.IndexOf("GunPickup", System.StringComparison.OrdinalIgnoreCase) >= 0
					|| n.IndexOf("MeatPickup", System.StringComparison.OrdinalIgnoreCase) >= 0)
				{
					insidePickup = true;
					break;
				}
				cur = cur.parent;
			}

			if (insidePickup)
			{
				sb.AppendLine($"  killed '{lt.gameObject.name}' (intensity={lt.intensity}) at {GetFullPath(lt.transform)}");
				Object.DestroyImmediate(lt);
				killed++;
			}
		}

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Killed {killed} Light(s) from F34 pickup instances. Scene SAVED.\n{sb}");
	}

	[MenuItem("Tools/Codex/F34/Diag: Kill Rogue Lights (F3/F4) — OLD/DANGEROUS")]
	public static void KillRogueLights()
	{
		if (!EditorUtility.DisplayDialog("Kill rogue lights?",
			"This will DELETE every non-directional light on F3/F4 (Y > -4) whose parent name doesn't contain 'P_Module', 'lift_model', 'Floor', 'Lamp', 'Light_', or 'Ceiling'. Continue?",
			"Yes, delete", "Cancel"))
			return;

		int killed = 0;
		foreach (var lt in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (lt == null) continue;
			if (lt.type == LightType.Directional) continue;
			if (lt.transform.position.y < -4f) continue;

			bool insideKnown = false;
			Transform cur = lt.transform;
			while (cur != null)
			{
				string n = cur.name;
				if (n.IndexOf("P_Module", System.StringComparison.OrdinalIgnoreCase) >= 0
					|| n.IndexOf("lift_model", System.StringComparison.OrdinalIgnoreCase) >= 0
					|| n.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) >= 0
					|| n.IndexOf("Lamp", System.StringComparison.OrdinalIgnoreCase) >= 0
					|| n.IndexOf("Light_", System.StringComparison.OrdinalIgnoreCase) >= 0
					|| n.IndexOf("Ceiling", System.StringComparison.OrdinalIgnoreCase) >= 0)
				{
					insideKnown = true;
					break;
				}
				cur = cur.parent;
			}

			if (!insideKnown)
			{
				// If the Light is the ONLY meaningful component on its GameObject, destroy the GameObject.
				// Otherwise just remove the Light component so we don't lose any siblings.
				var go = lt.gameObject;
				var others = go.GetComponents<Component>();
				bool onlyTransformAndLight = others.Length <= 2;
				if (onlyTransformAndLight && go.transform.childCount == 0)
					Object.DestroyImmediate(go);
				else
					Object.DestroyImmediate(lt);
				killed++;
			}
		}

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Killed {killed} rogue light(s). Scene saved.");
	}

	private static string GetFullPath(Transform t)
	{
		if (t == null) return "<null>";
		var s = t.name;
		while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
		return s;
	}

	private static bool IsInsidePickupHierarchy(Transform t)
	{
		Transform cur = t;
		while (cur != null)
		{
			string n = cur.name;
			if (n.IndexOf("TorchPickup", System.StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("GunPickup", System.StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("MeatPickup", System.StringComparison.OrdinalIgnoreCase) >= 0)
				return true;
			cur = cur.parent;
		}
		return false;
	}

	[MenuItem("Tools/Codex/F34/Sync Real Pickups To Test Versions")]
	public static void SyncRealPickupsToTest()
	{
		var sb = new StringBuilder();

		// 1) Apply test torch (TorchPickup_TEST_F3) scale + rotation to real F2 torch
		var testTorch = GameObject.Find("F34_Entities/TorchPickup_TEST_F3");
		var realTorch = GameObject.Find("F34_Entities/TorchPickup_F2");
		if (testTorch == null) { sb.AppendLine("!! No TorchPickup_TEST_F3 found — skipping torch sync."); }
		else if (realTorch == null) { sb.AppendLine("!! No TorchPickup_F2 found — skipping torch sync."); }
		else
		{
			Undo.RecordObject(realTorch.transform, "Sync Torch Scale/Rot");
			realTorch.transform.localScale = testTorch.transform.localScale;
			realTorch.transform.localRotation = testTorch.transform.localRotation;
			sb.AppendLine($"TorchPickup_F2 synced: scale={testTorch.transform.localScale}, rot={testTorch.transform.localRotation.eulerAngles}");
		}

		// 2) Place a real GunPickup_F4 on F4 using GunPickup_F3's scale + rotation
		var testGun = GameObject.Find("F34_Entities/GunPickup_F3");
		var realGun = GameObject.Find("F34_Entities/GunPickup_F4");
		if (testGun == null) { sb.AppendLine("!! No GunPickup_F3 found — skipping F4 gun placement."); }
		else
		{
			Vector3 scale = testGun.transform.localScale;
			Quaternion rot = testGun.transform.localRotation;

			if (realGun == null)
			{
				// Build a new one
				var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/F34/GunPickup.prefab");
				GameObject g;
				if (prefab != null)
				{
					g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
				}
				else
				{
					g = Object.Instantiate(testGun);
				}
				foreach (var lt in g.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(lt);

				var root = GameObject.Find("F34_Entities");
				if (root == null) root = new GameObject("F34_Entities");
				g.transform.SetParent(root.transform, true);
				g.name = "GunPickup_F4";
				realGun = g;
				sb.AppendLine("Created GunPickup_F4 (didn't exist before).");
			}

			// Use F4 ground level (lift Y 0.06, meat is at 0.02). Pick an X/Z near where the F4
			// MeatPickups are clustered so it's reachable; user can drag elsewhere.
			Vector3 f4Pos = new Vector3(-5.20f, 0.02f, -1.00f);
			Undo.RecordObject(realGun.transform, "Place F4 Gun");
			realGun.transform.position = f4Pos;
			realGun.transform.localScale = scale;
			realGun.transform.localRotation = rot;
			sb.AppendLine($"GunPickup_F4 placed at {f4Pos}, scale={scale}, rot={rot.eulerAngles}");
		}

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Sync complete. Scene SAVED.\n{sb}");
	}

	[MenuItem("Tools/Codex/F34/Diag: Dump All Pickup Transforms")]
	public static void DumpPickupTransforms()
	{
		var sb = new StringBuilder();
		sb.AppendLine($"=== Pickup transforms (active scene: '{UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().name}') ===");
		foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (t == null || t.name == null) continue;
			string n = t.name;
			if (!(n.IndexOf("TorchPickup", System.StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("GunPickup", System.StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("Meat", System.StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("GunAndAmmo", System.StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("FeedingBowl", System.StringComparison.OrdinalIgnoreCase) >= 0))
				continue;

			var p = t.position;
			var ls = t.lossyScale;
			var rends = t.GetComponentsInChildren<Renderer>(true);
			int rcount = rends.Length;
			int renabled = 0;
			Vector3 bsize = Vector3.zero;
			if (rcount > 0)
			{
				Bounds b = rends[0].bounds;
				for (int i = 0; i < rcount; i++) { if (rends[i].enabled) renabled++; b.Encapsulate(rends[i].bounds); }
				bsize = b.size;
			}
			sb.AppendLine($"\n'{n}'  active={t.gameObject.activeInHierarchy}  path={GetFullPath(t)}");
			sb.AppendLine($"   worldPos = ({p.x:F2}, {p.y:F2}, {p.z:F2})  lossyScale=({ls.x:F3},{ls.y:F3},{ls.z:F3})");
			sb.AppendLine($"   renderers={rcount} (enabled={renabled})  worldBoundsSize=({bsize.x:F2},{bsize.y:F2},{bsize.z:F2})");
		}
		Debug.Log(sb.ToString());
	}

	private const float BowlTargetSize = 0.5f; // metres, max horizontal dimension
	private const float MeatTargetSize = 0.18f;

	// Scale a freshly-instantiated model so its largest renderer-bounds dimension == targetMax metres.
	private static void ResizeToMax(GameObject go, float targetMax)
	{
		var rends = go.GetComponentsInChildren<Renderer>(true);
		if (rends == null || rends.Length == 0) return;
		Bounds b = rends[0].bounds;
		for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
		float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
		if (maxDim > 0.0001f)
			go.transform.localScale *= targetMax / maxDim;
	}

	private static void StripImportLightsCameras(string resourcePath)
	{
		string assetPath = "Assets/Resources/" + resourcePath + ".glb";
		var imp = UnityEditor.AssetImporter.GetAtPath(assetPath) as UnityEditor.ModelImporter;
		if (imp == null) return;
		bool changed = false;
		if (imp.importLights) { imp.importLights = false; changed = true; }
		if (imp.importCameras) { imp.importCameras = false; changed = true; }
		if (changed) imp.SaveAndReimport();
	}

	[MenuItem("Tools/Codex/F34/Place Meat Packs On F4")]
	public static void PlaceMeatPacks()
	{
		StripImportLightsCameras("Models/meat_pack");
		// Force a fresh reimport of the pickup-meat asset.
		AssetDatabase.ImportAsset("Assets/Resources/Models/meat_pack.glb", ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);

		// Delete ALL meat pickers (our packs + the old empty-mesh MeatPickup_F4_* prefab instances).
		foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (t == null) continue;
			if (t.name.StartsWith("MeatPack_F4", System.StringComparison.OrdinalIgnoreCase)
				|| t.name.StartsWith("MeatPickup_F4", System.StringComparison.OrdinalIgnoreCase))
				Object.DestroyImmediate(t.gameObject);
		}

		// Pickup packs use the DEDICATED pickup-meat model (meat_pack.glb), NOT the big in-bowl Meat.glb.
		var meatModel = Resources.Load<GameObject>("Models/meat_pack");

		var lift4 = GameObject.Find("lift_model (4)");
		Vector3 baseP = lift4 != null ? lift4.transform.position : new Vector3(0f, 0.06f, 0f);

		// A few scattered spots around the F4 hallway near the lift. Drag them wherever you like.
		Vector2[] offs = { new Vector2(3f, -2f), new Vector2(5f, 1.5f), new Vector2(2f, 3f), new Vector2(6.5f, -3f) };
		int placed = 0;

		foreach (var o in offs)
		{
			GameObject go;
			if (meatModel != null) go = (GameObject)PrefabUtility.InstantiatePrefab(meatModel);
			else { go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.transform.localScale = Vector3.one * 0.2f; var r = go.GetComponent<Renderer>(); if (r != null) r.material.color = new Color(0.55f, 0.18f, 0.18f); }

			go.name = $"MeatPack_F4_{placed + 1}";
			ResizeToMax(go, 0.25f);

			Vector3 pos = new Vector3(baseP.x + o.x, baseP.y + 2f, baseP.z + o.y);
			if (Physics.Raycast(pos, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
				pos = hit.point + Vector3.up * 0.08f;
			else pos.y = baseP.y + 0.1f;
			go.transform.position = pos;
			go.layer = 0;

			foreach (var l in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
			foreach (var c in go.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c);

			// INTERACT HIT-ZONE: the pack is scaled down (~0.135), so a local-size collider would be
			// a tiny ~0.04m speck the interact ray can't hit -> no "pick up" prompt. Size the box so
			// its WORLD size is ~0.5m and center it on the actual mesh, then make it a trigger so it
			// doesn't physically block the player.
			foreach (var oldCol in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(oldCol);
			var bc = go.AddComponent<BoxCollider>();
			bc.isTrigger = true;
			float ls = Mathf.Max(0.0001f, go.transform.lossyScale.x);
			var rends2 = go.GetComponentsInChildren<Renderer>(true);
			if (rends2.Length > 0)
			{
				Bounds wb = rends2[0].bounds;
				for (int ri = 1; ri < rends2.Length; ri++) wb.Encapsulate(rends2[ri].bounds);
				bc.center = go.transform.InverseTransformPoint(wb.center);
			}
			bc.size = Vector3.one * (0.5f / ls); // ~0.5m world hit-zone, easy to target

			var pickup = go.GetComponent<CodexPropPickup>();
			if (pickup == null) pickup = go.AddComponent<CodexPropPickup>();
			pickup.kind = CodexPropPickup.PickupKind.Meat;

			// MATERIAL SAFETY NET — if the GLB imported with no/broken material, the mesh renders
			// invisible. Force a visible URP material so the pack is always seen. Log what we found.
			string matInfo = "none";
			foreach (var r in go.GetComponentsInChildren<Renderer>(true))
			{
				var mats = r.sharedMaterials;
				bool bad = mats == null || mats.Length == 0;
				if (!bad)
					foreach (var m in mats)
						if (m == null || m.shader == null || m.shader.name.Contains("InternalError") || m.shader.name.Contains("Hidden"))
							bad = true;
				matInfo = bad ? "MISSING->replaced" : (mats[0] != null ? mats[0].shader.name : "null");
				if (bad)
				{
					var lit = new Material(Shader.Find("Universal Render Pipeline/Lit"));
					lit.color = new Color(0.6f, 0.15f, 0.12f); // raw-meat red
					var arr = new Material[Mathf.Max(1, mats != null ? mats.Length : 1)];
					for (int mi = 0; mi < arr.Length; mi++) arr[mi] = lit;
					r.sharedMaterials = arr;
				}
			}
			Debug.Log($"[F34Diag]   MeatPack_F4_{placed + 1} at {go.transform.position} material={matInfo}");

			placed++;
		}

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Placed {placed} meat packs on F4 (scene '{scene.name}'). Pick them up (E) and feed the bowl. Scene SAVED.");
	}

	[MenuItem("Tools/Codex/F34/Place Feeding Bowl On F4")]
	public static void PlaceFeedingBowl()
	{
		const string name = "Codex_FeedingBowl";

		// Strip any baked lights/cameras from the user's GLB exports first.
		StripImportLightsCameras("Models/feeding_bowl");
		StripImportLightsCameras("Models/Meat");

		// Remove a previous bowl so we re-place cleanly with the real model + correct size.
		var prev = GameObject.Find(name);
		if (prev != null) Object.DestroyImmediate(prev);

		// Position: F4 floor near the lift, nudged toward a corner. User can drag it anywhere on F4.
		var lift4 = GameObject.Find("lift_model (4)");
		Vector3 basePos = lift4 != null ? lift4.transform.position : new Vector3(0f, 0.06f, 0f);
		Vector3 pos = new Vector3(basePos.x + 4f, basePos.y + 2f, basePos.z - 3f);
		if (Physics.Raycast(pos, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
			pos = hit.point + Vector3.up * 0.02f;
		else
			pos.y = 0.08f;

		// --- Bowl ---
		GameObject bowl;
		var bowlModel = Resources.Load<GameObject>("Models/feeding_bowl") ?? Resources.Load<GameObject>("Models/bowl");
		bool real = bowlModel != null;
		if (real)
			bowl = (GameObject)PrefabUtility.InstantiatePrefab(bowlModel);
		else
		{
			bowl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
			bowl.transform.localScale = new Vector3(0.4f, 0.07f, 0.4f);
			var r = bowl.GetComponent<Renderer>();
			if (r != null) { r.material = new Material(Shader.Find("Universal Render Pipeline/Lit")); r.material.color = new Color(0.45f, 0.3f, 0.2f); }
		}
		bowl.name = name;
		if (real) ResizeToMax(bowl, BowlTargetSize);
		bowl.transform.position = pos;
		bowl.transform.rotation = Quaternion.identity;
		bowl.layer = 0;

		foreach (var l in bowl.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
		foreach (var c in bowl.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c);

		// INTERACT HIT-ZONE: the bowl is scaled to ~0.24, so a local-size collider becomes a tiny
		// ~0.12m speck the interact ray can't hit -> no "feed" prompt. Build a trigger box sized in
		// WORLD space (~0.7m wide, 0.6m tall) centered on the mesh so it's easy to walk up and feed.
		foreach (var oldCol in bowl.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(oldCol);
		{
			var bc = bowl.AddComponent<BoxCollider>();
			bc.isTrigger = true;
			float ls = Mathf.Max(0.0001f, bowl.transform.lossyScale.x);
			var brends = bowl.GetComponentsInChildren<Renderer>(true);
			Vector3 worldCenter = bowl.transform.position;
			if (brends.Length > 0)
			{
				Bounds wb = brends[0].bounds;
				for (int ri = 1; ri < brends.Length; ri++) wb.Encapsulate(brends[ri].bounds);
				worldCenter = wb.center;
			}
			bc.center = bowl.transform.InverseTransformPoint(worldCenter) + new Vector3(0f, 0.2f / ls, 0f);
			bc.size = new Vector3(0.7f / ls, 0.6f / ls, 0.7f / ls);
		}

		var feeder = bowl.GetComponent<CodexFeedingBowl>();
		if (feeder == null) feeder = bowl.AddComponent<CodexFeedingBowl>();

		// --- Meat in bowl (the "fed" visual) ---
		// This is the dedicated BOWL meat (Meat.glb, imported with the bowl) — NOT the pickup meat
		// (meat_pack.glb). Sized in WORLD space AFTER parenting (sizing before parenting under the
		// 0.24-scaled bowl shrank it to ~0.04m = invisible).
		var meatModel = Resources.Load<GameObject>("Models/Meat");
		if (meatModel != null)
		{
			var meat = (GameObject)PrefabUtility.InstantiatePrefab(meatModel);
			meat.name = "MeatInBowl";
			meat.transform.SetParent(bowl.transform, true);   // keep world; size + place in world space
			ResizeToMax(meat, 0.16f);                          // ~0.16m world — clearly visible in the bowl
			meat.transform.position = bowl.transform.position + Vector3.up * 0.08f; // sit it in the bowl
			meat.transform.rotation = Quaternion.identity;
			foreach (var l in meat.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
			foreach (var c in meat.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c);
			foreach (var col in meat.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
			// Leave ACTIVE in the editor so you can see + position it by hand. CodexFeedingBowl.Awake
			// hides it at runtime — it only reappears when the bowl is actually fed.
			meat.SetActive(true);

			// Wire it into CodexFeedingBowl.meatInBowlVisual (private SerializeField).
			var so = new SerializedObject(feeder);
			var prop = so.FindProperty("meatInBowlVisual");
			if (prop != null) { prop.objectReferenceValue = meat; so.ApplyModifiedProperties(); }
		}

		// --- Eat-point: the exact floor spot the spider walks to and eats from, ~0.6m beside the
		// bowl, snapped onto the F4 floor. The spider paths here (through the hallway) to feed. ---
		{
			var ep = new GameObject("EatPoint");
			ep.transform.SetParent(bowl.transform, true);
			Vector3 side = bowl.transform.position + bowl.transform.forward * 0.6f;
			// Drop it to the floor under that spot.
			if (Physics.Raycast(side + Vector3.up * 1.5f, Vector3.down, out var fh, 6f, ~0, QueryTriggerInteraction.Ignore))
				side = fh.point;
			else
				side.y = bowl.transform.position.y;
			ep.transform.position = side + Vector3.up * 0.02f;

			var soEp = new SerializedObject(feeder);
			var epProp = soEp.FindProperty("eatPoint");
			if (epProp != null) { epProp.objectReferenceValue = ep.transform; soEp.ApplyModifiedProperties(); }
		}

		Selection.activeGameObject = bowl;
		EditorGUIUtility.PingObject(bowl);

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Feeding bowl ({(real ? "REAL model" : "placeholder")}) placed at {pos}, sized to ~{BowlTargetSize}m, meat-in-bowl wired. Drag to your corner. Bring meat + press E (3s) -> spider lured 15s. Scene SAVED.");
	}

	[MenuItem("Tools/Codex/F34/Spider: Add Bowl Eat-Point (next to plate)")]
	public static void AddBowlEatPoint()
	{
		var feeder = Object.FindObjectOfType<CodexFeedingBowl>();
		if (feeder == null) { Debug.LogError("[F34Diag] No CodexFeedingBowl in the scene — place the bowl first."); return; }
		var bowl = feeder.transform;

		// Reuse an existing EatPoint child or make one.
		Transform ep = bowl.Find("EatPoint");
		if (ep == null)
		{
			var go = new GameObject("EatPoint");
			go.transform.SetParent(bowl, true);
			ep = go.transform;
		}

		// Place it ~0.6m in front of the bowl, dropped to the floor below that spot.
		Vector3 side = bowl.position + bowl.forward * 0.6f;
		if (Physics.Raycast(side + Vector3.up * 1.5f, Vector3.down, out var fh, 6f, ~0, QueryTriggerInteraction.Ignore))
			side = fh.point;
		else
			side.y = bowl.position.y;
		ep.position = side + Vector3.up * 0.02f;

		var so = new SerializedObject(feeder);
		var prop = so.FindProperty("eatPoint");
		if (prop != null) { prop.objectReferenceValue = ep; so.ApplyModifiedProperties(); }

		Selection.activeGameObject = ep.gameObject;
		EditorGUIUtility.PingObject(ep.gameObject);
		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path)) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
		Debug.Log($"[F34Diag] Eat-point placed at {ep.position} (beside the bowl) and wired. The spider now walks here to eat. Nudge 'EatPoint' if you want it elsewhere. Scene SAVED.");
	}

	[MenuItem("Tools/Codex/F34/Spider: Wire Crossbow Takedown (dead anim)")]
	public static void WireCrossbowTakedown()
	{
		const string deadFbx = "Assets/Resources/Models/spider_ded.fbx";

		// Import the death clip as Humanoid (own avatar) so it retargets onto the spider, and DON'T
		// loop it (play once + hold the dead pose for the 30s downed window).
		var imp = AssetImporter.GetAtPath(deadFbx) as ModelImporter;
		if (imp != null)
		{
			imp.animationType = ModelImporterAnimationType.Human;
			imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
			imp.SaveAndReimport();
			var clips = imp.defaultClipAnimations;
			if (clips != null && clips.Length > 0) { for (int i = 0; i < clips.Length; i++) clips[i].loopTime = false; imp.clipAnimations = clips; imp.SaveAndReimport(); }
		}
		AnimationClip dead = null;
		foreach (var a in AssetDatabase.LoadAllAssetsAtPath(deadFbx)) if (a is AnimationClip c && !c.name.StartsWith("__preview")) { dead = c; break; }
		if (dead == null) { Debug.LogError("[F34Diag] No AnimationClip in spider_ded.fbx."); return; }

		var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Prefabs/F34/SpiderChar.controller");
		if (ctrl == null) { Debug.LogError("[F34Diag] SpiderChar.controller not found — run 'Restore My Character' first."); return; }

		bool hasDead = false;
		foreach (var p in ctrl.parameters) if (p.name == "Dead") hasDead = true;
		if (!hasDead) ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);

		var sm = ctrl.layers[0].stateMachine;
		AnimatorState crawl = null, deadState = null;
		foreach (var s in sm.states) { if (s.state.name == "Crawl") crawl = s.state; if (s.state.name == "Dead") deadState = s.state; }
		if (deadState == null) deadState = sm.AddState("Dead");
		deadState.motion = dead;
		deadState.speedParameterActive = false;

		// Rebuild the two transitions cleanly (remove any old ones first to avoid duplicates).
		if (crawl != null)
		{
			for (int i = crawl.transitions.Length - 1; i >= 0; i--)
				if (crawl.transitions[i].destinationState == deadState) crawl.RemoveTransition(crawl.transitions[i]);
			var toDead = crawl.AddTransition(deadState);
			toDead.hasExitTime = false; toDead.duration = 0.05f;
			toDead.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
		}
		for (int i = deadState.transitions.Length - 1; i >= 0; i--)
			deadState.RemoveTransition(deadState.transitions[i]);
		if (crawl != null)
		{
			var toCrawl = deadState.AddTransition(crawl);
			toCrawl.hasExitTime = false; toCrawl.duration = 0.15f;
			toCrawl.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
		}

		EditorUtility.SetDirty(ctrl);
		AssetDatabase.SaveAssets();
		Debug.Log($"[F34Diag] Crossbow takedown wired: 'Dead' state ('{dead.name}') + Dead bool on SpiderChar.controller. Bolt -> spider drops + plays dead for 30s.");
	}

	[MenuItem("Tools/Codex/F34/Spider: Restore My Character + New Crawl (Humanoid)")]
	public static void RestoreCharacterWithNewCrawl()
	{
		const string charFbx = "Assets/Resources/Models/Spider_Crawl.fbx";   // the user's original character
		const string animFbx = "Assets/Resources/Models/spider_crawling.fbx"; // the new Mixamo crawl

		var model = AssetDatabase.LoadAssetAtPath<GameObject>(charFbx);
		if (model == null) { Debug.LogError("[F34Diag] Spider_Crawl.fbx (your character) not found."); return; }

		// 1) Make the CHARACTER a Humanoid so any Mixamo humanoid clip can retarget onto it.
		var impChar = AssetImporter.GetAtPath(charFbx) as ModelImporter;
		if (impChar != null)
		{
			impChar.animationType = ModelImporterAnimationType.Human;
			impChar.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
			impChar.SaveAndReimport();
		}
		Avatar charAvatar = null;
		foreach (var a in AssetDatabase.LoadAllAssetsAtPath(charFbx)) if (a is Avatar av) { charAvatar = av; break; }

		// 2) Make the NEW CRAWL clip Humanoid with its OWN avatar (CopyFromOther dropped the clip).
		//    Humanoid clips retarget onto ANY humanoid Animator, so this plays on the character.
		AnimationClip clip = null;
		var impAnim = AssetImporter.GetAtPath(animFbx) as ModelImporter;
		if (impAnim != null)
		{
			impAnim.animationType = ModelImporterAnimationType.Human;
			impAnim.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
			impAnim.SaveAndReimport(); // pass 1: build its own humanoid avatar + clip
			// pass 2: loop the freshly-imported humanoid clip
			var clips = impAnim.defaultClipAnimations;
			if (clips != null && clips.Length > 0)
			{
				for (int i = 0; i < clips.Length; i++) clips[i].loopTime = true;
				impAnim.clipAnimations = clips;
				impAnim.SaveAndReimport();
			}
		}
		foreach (var a in AssetDatabase.LoadAllAssetsAtPath(animFbx)) if (a is AnimationClip c && !c.name.StartsWith("__preview")) { clip = c; break; }

		bool humanoidOK = charAvatar != null && clip != null;
		if (!humanoidOK)
		{
			// Fallback: use the character's OWN original Crawl clip so it at least animates.
			foreach (var a in AssetDatabase.LoadAllAssetsAtPath(charFbx)) if (a is AnimationClip c && !c.name.StartsWith("__preview")) { clip = c; break; }
			Debug.LogWarning("[F34Diag] Humanoid retarget unavailable — falling back to the character's original Crawl clip.");
		}

		// 3) Controller: Crawl state, speed-driven (walks while moving, pauses at the bowl).
		const string ctrlPath = "Assets/Prefabs/F34/SpiderChar.controller";
		AssetDatabase.DeleteAsset(ctrlPath);
		var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
		ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
		ctrl.AddParameter("Eating", AnimatorControllerParameterType.Bool);
		var sm = ctrl.layers[0].stateMachine;
		var crawl = sm.AddState("Crawl");
		crawl.motion = clip;
		crawl.speedParameterActive = true;
		crawl.speedParameter = "Speed";
		sm.defaultState = crawl;

		// 4) Replace whatever spider is in the scene now (wolf or otherwise), reusing its transform.
		GameObject old = GameObject.Find("F34_Entities/HorrorSpider_F4");
		if (old == null)
			foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
				if (t != null && t.name.IndexOf("HorrorSpider", System.StringComparison.OrdinalIgnoreCase) >= 0) { old = t.gameObject; break; }
		Vector3 pos = old != null ? old.transform.position : new Vector3(-9.4f, 0.02f, -10.9f);
		Quaternion rot = old != null ? old.transform.rotation : Quaternion.identity;
		Transform parent = old != null ? old.transform.parent : null;
		if (old != null) Object.DestroyImmediate(old);

		// 5) Build from the HorrorSpider PREFAB (keeps the textured materials + the spider-profile
		//    collider the wall-crawler was tuned for). Falls back to the raw FBX only if missing.
		var spawnSource = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/F34/HorrorSpider.prefab") ?? model;
		var go = (GameObject)PrefabUtility.InstantiatePrefab(spawnSource);
		if (PrefabUtility.IsPartOfAnyPrefab(go))
			PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
		go.name = "HorrorSpider_F4";
		if (parent != null) go.transform.SetParent(parent, true);
		go.transform.position = pos;
		go.transform.rotation = rot;
		go.layer = 0;
		foreach (var l in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
		foreach (var c in go.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c);

		// Drop any legacy floor-spider brain so it can't fight the wall-crawler.
		var legacy = go.GetComponent<CodexSpiderGhost>();
		if (legacy != null) Object.DestroyImmediate(legacy);

		var anim = go.GetComponentInChildren<Animator>();
		if (anim == null) anim = go.AddComponent<Animator>();
		if (humanoidOK) anim.avatar = charAvatar;
		anim.runtimeAnimatorController = ctrl;
		anim.applyRootMotion = false;

		var agent = go.GetComponent<NavMeshAgent>();
		if (agent == null) agent = go.AddComponent<NavMeshAgent>();
		agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance; agent.autoBraking = false;

		var rb = go.GetComponent<Rigidbody>();
		if (rb == null) rb = go.AddComponent<Rigidbody>();
		rb.isKinematic = true; rb.useGravity = false;

		// Keep the prefab's spider-profile capsule (radius 0.45 / height 0.8 / center y 0.4) — that's
		// the bodyExtent the wall-crawler hover/probes are tuned for. Only add one if entirely missing.
		var cap = go.GetComponent<CapsuleCollider>();
		if (cap == null)
		{
			cap = go.AddComponent<CapsuleCollider>();
			cap.radius = 0.45f; cap.height = 0.8f; cap.center = new Vector3(0f, 0.4f, 0f);
		}

		if (go.GetComponent<CodexWallCrawlerGhost>() == null) go.AddComponent<CodexWallCrawlerGhost>();

		Selection.activeGameObject = go;
		EditorGUIUtility.PingObject(go);
		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path)) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Restored YOUR character (Spider_Crawl) at {pos}. Animation='{(clip != null ? clip.name : "<none>")}' humanoidRetarget={humanoidOK}. Scene SAVED.");
	}

	[MenuItem("Tools/Codex/F34/Spider: Rebuild From Wolf Spider Model")]
	public static void RebuildSpiderFromWolf()
	{
		const string glb = "Assets/Resources/Models/wolf_spider.glb";
		var model = AssetDatabase.LoadAssetAtPath<GameObject>(glb);
		if (model == null) { Debug.LogError("[F34Diag] wolf_spider.glb not found at " + glb); return; }

		// 1) Pick a crawl/walk clip authored for THIS spider's own rig (guaranteed to play).
		AnimationClip walk = null;
		foreach (var a in AssetDatabase.LoadAllAssetsAtPath(glb))
			if (a is AnimationClip c && !c.name.StartsWith("__preview")
				&& c.name.IndexOf("walking", System.StringComparison.OrdinalIgnoreCase) >= 0
				&& c.name.IndexOf("backword", System.StringComparison.OrdinalIgnoreCase) < 0
				&& c.name.IndexOf("fast", System.StringComparison.OrdinalIgnoreCase) < 0)
			{ walk = c; break; }
		if (walk == null)
			foreach (var a in AssetDatabase.LoadAllAssetsAtPath(glb))
				if (a is AnimationClip c && !c.name.StartsWith("__preview")) { walk = c; break; }
		if (walk == null) { Debug.LogError("[F34Diag] No AnimationClip in wolf_spider.glb."); return; }

		// 2) Looped editable copy (GLB clips don't loop by default).
		const string loopPath = "Assets/Prefabs/F34/WolfSpiderWalk_loop.anim";
		AssetDatabase.DeleteAsset(loopPath);
		var loop = Object.Instantiate(walk);
		var setS = AnimationUtility.GetAnimationClipSettings(loop);
		setS.loopTime = true;
		AnimationUtility.SetAnimationClipSettings(loop, setS);
		AssetDatabase.CreateAsset(loop, loopPath);

		// 3) Controller: single Crawl state, playback speed driven by the "Speed" float
		//    (so it walks when moving and FREEZES = pauses at the bowl when Speed hits 0).
		const string ctrlPath = "Assets/Prefabs/F34/WolfSpider.controller";
		AssetDatabase.DeleteAsset(ctrlPath);
		var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
		ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
		ctrl.AddParameter("Eating", AnimatorControllerParameterType.Bool);
		var sm = ctrl.layers[0].stateMachine;
		var crawl = sm.AddState("Crawl");
		crawl.motion = loop;
		crawl.speedParameterActive = true;
		crawl.speedParameter = "Speed";
		sm.defaultState = crawl;

		// 4) Where is the current spider? Reuse its transform + parent.
		GameObject old = GameObject.Find("F34_Entities/HorrorSpider_F4");
		if (old == null)
			foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
				if (t != null && t.name.IndexOf("HorrorSpider", System.StringComparison.OrdinalIgnoreCase) >= 0) { old = t.gameObject; break; }
		Vector3 pos = old != null ? old.transform.position : new Vector3(-30f, 0.06f, 2.5f);
		Quaternion rot = old != null ? old.transform.rotation : Quaternion.identity;
		Transform parent = old != null ? old.transform.parent : null;
		if (old != null) Object.DestroyImmediate(old);

		// 5) Build the new spider from the rigged model.
		var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
		if (PrefabUtility.IsPartOfAnyPrefab(go))
			PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
		go.name = "HorrorSpider_F4";
		if (parent != null) go.transform.SetParent(parent, true);
		go.transform.position = pos;
		go.transform.rotation = rot;
		go.layer = 0;
		foreach (var l in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
		foreach (var c in go.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c);

		ResizeToMax(go, 1.0f); // ~1m spider; tune by hand after

		var anim = go.GetComponentInChildren<Animator>();
		if (anim == null) anim = go.AddComponent<Animator>();
		anim.runtimeAnimatorController = ctrl;
		anim.applyRootMotion = false;

		var agent = go.GetComponent<NavMeshAgent>();
		if (agent == null) agent = go.AddComponent<NavMeshAgent>();
		agent.radius = 0.4f; agent.height = 0.8f; agent.baseOffset = 0f;
		agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance; agent.autoBraking = false;

		var rb = go.GetComponent<Rigidbody>();
		if (rb == null) rb = go.AddComponent<Rigidbody>();
		rb.isKinematic = true; rb.useGravity = false;

		// Capsule sized so CodexWallCrawlerGhost derives a sane bodyExtent.
		var cap = go.GetComponent<CapsuleCollider>();
		if (cap == null) cap = go.AddComponent<CapsuleCollider>();
		cap.radius = 0.45f; cap.height = 0.8f; cap.center = new Vector3(0f, 0.35f, 0f);

		if (go.GetComponent<CodexWallCrawlerGhost>() == null) go.AddComponent<CodexWallCrawlerGhost>();

		Selection.activeGameObject = go;
		EditorGUIUtility.PingObject(go);

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Rebuilt HorrorSpider_F4 from wolf_spider.glb at {pos}, anim='{walk.name}' (looped), wall-crawler attached. Scene SAVED.");
	}

	[MenuItem("Tools/Codex/F34/Diag: Inspect Spider Models + Anims")]
	public static void InspectSpiderModels()
	{
		string[] paths = {
			"Assets/Resources/Models/wolf_spider.glb",
			"Assets/Resources/Models/spider_crawling.fbx",
			"Assets/Resources/Models/Spider_Crawl.fbx",
		};
		var sb = new StringBuilder();
		sb.AppendLine("=== Spider model + animation inspection ===");
		foreach (var p in paths)
		{
			sb.AppendLine($"\n--- {p} ---");
			var imp = AssetImporter.GetAtPath(p) as ModelImporter;
			if (imp == null) { sb.AppendLine("   (not found / not a ModelImporter — may be a ScriptedImporter GLB)"); }
			else sb.AppendLine($"   animationType={imp.animationType}  importAnimation={imp.importAnimation}");

			var assets = AssetDatabase.LoadAllAssetsAtPath(p);
			int clips = 0, meshes = 0; bool hasAvatar = false;
			var clipNames = new System.Collections.Generic.List<string>();
			foreach (var a in assets)
			{
				if (a is AnimationClip c && !c.name.StartsWith("__preview")) { clips++; clipNames.Add(c.name); }
				else if (a is Mesh) meshes++;
				else if (a is Avatar) hasAvatar = true;
			}
			sb.AppendLine($"   meshes={meshes}  avatar={hasAvatar}  animationClips={clips}: {string.Join(", ", clipNames)}");

			// Report the skeleton root bone names (first few) to compare rigs.
			var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
			if (go != null)
			{
				var names = new System.Collections.Generic.List<string>();
				foreach (var t in go.GetComponentsInChildren<Transform>(true)) { names.Add(t.name); if (names.Count >= 8) break; }
				sb.AppendLine($"   first transforms: {string.Join(" / ", names)}");
				var skin = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
				sb.AppendLine($"   hasSkinnedMesh={skin != null}");
			}
		}
		Debug.Log(sb.ToString());
	}

	[MenuItem("Tools/Codex/F34/Spider: Restore Original Crawl Animation")]
	public static void RestoreOriginalSpiderCrawlAnim()
	{
		const string fbx = "Assets/Resources/Models/Spider_Crawl.fbx";
		AnimationClip clip = null;
		foreach (var a in AssetDatabase.LoadAllAssetsAtPath(fbx))
			if (a is AnimationClip c && !c.name.StartsWith("__preview")) { clip = c; break; }
		if (clip == null) { Debug.LogError("[F34Diag] No AnimationClip in Spider_Crawl.fbx — can't restore."); return; }

		var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Prefabs/F34/SpiderCrawl.controller");
		if (ctrl == null) { Debug.LogError("[F34Diag] SpiderCrawl.controller not found."); return; }
		int set = 0;
		foreach (var layer in ctrl.layers)
			foreach (var st in layer.stateMachine.states)
				if (st.state.name == "Crawl" || st.state.name == "Eating") { st.state.motion = clip; set++; }
		EditorUtility.SetDirty(ctrl);
		AssetDatabase.SaveAssets();
		Debug.Log($"[F34Diag] Restored ORIGINAL crawl clip '{clip.name}' from Spider_Crawl.fbx on {set} state(s). Spider should animate again.");
	}

	[MenuItem("Tools/Codex/F34/Spider: Use New Crawl Animation")]
	public static void UseNewSpiderCrawlAnim()
	{
		const string fbx = "Assets/Resources/Models/spider_crawling.fbx";

		// Configure the import: Generic rig + loop the crawl clip.
		var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
		if (imp == null) { Debug.LogError("[F34Diag] spider_crawling.fbx not found / not a model at " + fbx); return; }
		imp.animationType = ModelImporterAnimationType.Generic;
		imp.importLights = false;
		imp.importCameras = false;
		var clips = imp.defaultClipAnimations;
		if (clips != null && clips.Length > 0)
		{
			for (int i = 0; i < clips.Length; i++) clips[i].loopTime = true;
			imp.clipAnimations = clips;
		}
		imp.SaveAndReimport();

		// Find the crawl AnimationClip in the FBX.
		AnimationClip clip = null;
		foreach (var a in AssetDatabase.LoadAllAssetsAtPath(fbx))
			if (a is AnimationClip c && !c.name.StartsWith("__preview"))
			{ clip = c; break; }
		if (clip == null) { Debug.LogError("[F34Diag] No AnimationClip inside spider_crawling.fbx."); return; }

		// Assign it to the Crawl (and Eating) states of the spider controller.
		var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Prefabs/F34/SpiderCrawl.controller");
		if (ctrl == null) { Debug.LogError("[F34Diag] SpiderCrawl.controller not found."); return; }
		int set = 0;
		foreach (var layer in ctrl.layers)
			foreach (var st in layer.stateMachine.states)
				if (st.state.name == "Crawl" || st.state.name == "Eating")
				{ st.state.motion = clip; set++; }
		EditorUtility.SetDirty(ctrl);
		AssetDatabase.SaveAssets();

		Debug.Log($"[F34Diag] Spider crawl animation set to '{clip.name}' on {set} state(s) of SpiderCrawl.controller. Eat = pause (spider stops at the bowl).");
	}

	[MenuItem("Tools/Codex/F34/Spider: Swap To Wall-Crawler AI")]
	public static void SwapSpiderToWallCrawler()
	{
		int changed = 0;

		// 1) Scene instance(s) named *Spider*
		foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (t == null) continue;
			if (t.name.IndexOf("HorrorSpider", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
			var go = t.gameObject;
			var legacy = go.GetComponent<CodexSpiderGhost>();
			if (legacy != null) Object.DestroyImmediate(legacy);
			if (go.GetComponent<CodexWallCrawlerGhost>() == null) go.AddComponent<CodexWallCrawlerGhost>();
			Debug.Log($"[F34Diag] Scene spider '{GetFullPath(t)}' swapped to CodexWallCrawlerGhost.");
			changed++;
		}

		// 2) The prefab asset (so a rebuild / future placement keeps the new brain)
		const string prefabPath = "Assets/Prefabs/F34/HorrorSpider.prefab";
		var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
		if (prefab != null)
		{
			var contents = PrefabUtility.LoadPrefabContents(prefabPath);
			var legacy = contents.GetComponent<CodexSpiderGhost>();
			if (legacy != null) Object.DestroyImmediate(legacy, true);
			if (contents.GetComponent<CodexWallCrawlerGhost>() == null) contents.AddComponent<CodexWallCrawlerGhost>();
			PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
			PrefabUtility.UnloadPrefabContents(contents);
			Debug.Log($"[F34Diag] Prefab {prefabPath} swapped to CodexWallCrawlerGhost.");
			changed++;
		}

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Spider -> Wall-Crawler swap complete ({changed} object(s)). Scene SAVED.");
	}

	[MenuItem("Tools/Codex/F34/Light: Brighten F4 + Disable Dark Director")]
	public static void BrightenF4AndDisableDarkDirector()
	{
		const float intensityMultiplier = 1.6f;
		const float floor4MinY = -1f;

		// 1) Disable the dark director so it stops turning F4 lights off on Play.
		int directorsDisabled = 0;
		foreach (var d in Object.FindObjectsByType<CodexFloor4DarkDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (d == null) continue;
			var so = new SerializedObject(d);
			var prop = so.FindProperty("enableDirector");
			if (prop != null && prop.boolValue)
			{
				prop.boolValue = false;
				so.ApplyModifiedProperties();
				directorsDisabled++;
			}
		}

		// 2) Boost every non-directional F4 light's intensity.
		int boosted = 0;
		foreach (var lt in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (lt == null) continue;
			if (lt.type == LightType.Directional) continue;
			if (lt.transform.position.y < floor4MinY) continue;

			Undo.RecordObject(lt, "Brighten F4 Light");
			lt.intensity *= intensityMultiplier;
			lt.enabled = true;
			boosted++;
		}

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] F4 brightness — disabled {directorsDisabled} dark director(s), boosted {boosted} F4 light(s) by {intensityMultiplier:F1}x. Scene SAVED.");
	}

	[MenuItem("Tools/Codex/F34/Finalize: Remove F3 Test Pickups + Place Gun Near F4 Lift")]
	public static void FinalizeScenePickups()
	{
		// 1) Remove F3 test placements (torch, cube, gun)
		string[] doomed = {
			"F34_Entities/TorchPickup_TEST_F3",
			"F34_Entities/TorchPickup_CUBETEST",
			"F34_Entities/GunPickup_F3",
		};
		int removed = 0;
		foreach (var n in doomed)
		{
			var go = GameObject.Find(n);
			if (go != null)
			{
				Object.DestroyImmediate(go);
				Debug.Log($"[F34Diag] Removed {n}");
				removed++;
			}
		}

		// 2) Reposition / create F4 gun near lift_model (4)
		var lift4 = GameObject.Find("lift_model (4)");
		Vector3 gunPos;
		if (lift4 != null)
		{
			// Place gun ~3m in front of the lift door, at F4 ground level
			Vector3 liftPos = lift4.transform.position;
			gunPos = new Vector3(liftPos.x + 3f, liftPos.y + 0.02f, liftPos.z);
			Debug.Log($"[F34Diag] lift_model (4) at {liftPos}, placing gun at {gunPos}");
		}
		else
		{
			gunPos = new Vector3(0f, 0.06f, 3f);
			Debug.LogWarning($"[F34Diag] lift_model (4) not found — using fallback {gunPos}");
		}

		var realGun = GameObject.Find("F34_Entities/GunPickup_F4");
		if (realGun == null)
		{
			var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/F34/GunPickup.prefab");
			if (prefab != null)
			{
				realGun = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
				realGun.name = "GunPickup_F4";
				var root = GameObject.Find("F34_Entities");
				if (root == null) root = new GameObject("F34_Entities");
				realGun.transform.SetParent(root.transform, true);
				Debug.Log("[F34Diag] Created GunPickup_F4");
			}
		}
		if (realGun != null)
		{
			realGun.transform.position = gunPos;
			realGun.transform.localScale = Vector3.one;
			realGun.transform.localRotation = Quaternion.Euler(2.25f, 270f, 90f);
			foreach (var lt in realGun.GetComponentsInChildren<Light>(true))
				Object.DestroyImmediate(lt);
		}

		// 3) Verify F2 torch is present
		var f2Torch = GameObject.Find("F34_Entities/TorchPickup_F2");
		Debug.Log($"[F34Diag] TorchPickup_F2 exists: {f2Torch != null}");

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Finalize done. Removed {removed} test pickups. F4 gun placed near lift. Scene SAVED.");
	}

	[MenuItem("Tools/Codex/F34/Fix: Disable Light + Camera Import On Torch/Gun/Meat FBX")]
	public static void DisableLightImportOnPickupModels()
	{
		string[] paths = {
			"Assets/Resources/Models/Torch.fbx",
			"Assets/Resources/Models/GunAndAmmo.glb",
			"Assets/Resources/Models/Meat.glb",
		};
		int touched = 0;
		foreach (var p in paths)
		{
			var imp = AssetImporter.GetAtPath(p) as ModelImporter;
			if (imp == null)
			{
				Debug.LogWarning($"[F34Diag] Not a ModelImporter (or missing): {p}");
				continue;
			}
			bool changed = false;
			if (imp.importLights)   { imp.importLights = false;   changed = true; }
			if (imp.importCameras)  { imp.importCameras = false;  changed = true; }
			if (changed)
			{
				imp.SaveAndReimport();
				touched++;
				Debug.Log($"[F34Diag] Disabled light/camera import on {p}");
			}
			else
			{
				Debug.Log($"[F34Diag] Already clean: {p}");
			}
		}

		// Re-strip any lights + cameras inside the F34 prefabs themselves (they were built from the
		// FBX before we changed the import settings, so the cached components are still in the prefab assets).
		string[] prefabs = {
			"Assets/Prefabs/F34/TorchPickup.prefab",
			"Assets/Prefabs/F34/GunPickup.prefab",
			"Assets/Prefabs/F34/MeatPickup.prefab",
		};
		foreach (var prefPath in prefabs)
		{
			var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefPath);
			if (prefab == null) continue;
			var contents = PrefabUtility.LoadPrefabContents(prefPath);
			int killedLights = 0;
			int killedCams = 0;
			foreach (var lt in contents.GetComponentsInChildren<Light>(true))
			{
				Object.DestroyImmediate(lt, true);
				killedLights++;
			}
			foreach (var c in contents.GetComponentsInChildren<Camera>(true))
			{
				// Also kill the URP additional-camera data first if present (component order matters)
				var addCamData = c.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
				if (addCamData != null) Object.DestroyImmediate(addCamData, true);
				Object.DestroyImmediate(c, true);
				killedCams++;
			}
			if (killedLights > 0 || killedCams > 0)
			{
				PrefabUtility.SaveAsPrefabAsset(contents, prefPath);
				Debug.Log($"[F34Diag] Stripped {killedLights} Light(s) + {killedCams} Camera(s) from prefab {prefPath}");
			}
			PrefabUtility.UnloadPrefabContents(contents);
		}

		// Also nuke Light + Camera components still living in F34 scene instances right now
		foreach (var lt in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (lt == null) continue;
			if (IsInsidePickupHierarchy(lt.transform))
			{
				Debug.Log($"[F34Diag] Stripped Light from scene instance: {GetFullPath(lt.transform)}");
				Object.DestroyImmediate(lt);
			}
		}
		foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (c == null) continue;
			if (IsInsidePickupHierarchy(c.transform))
			{
				Debug.Log($"[F34Diag] Stripped Camera from scene instance: {GetFullPath(c.transform)}");
				var addCamData = c.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
				if (addCamData != null) Object.DestroyImmediate(addCamData);
				Object.DestroyImmediate(c);
			}
		}

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Done. Touched {touched} FBX/GLB import settings. Future Step 3 prefab rebuilds will be light-free.");
	}

	[MenuItem("Tools/Codex/F34/Test: Restore Real Torch (remove cube, place real Torch.fbx)")]
	public static void RestoreRealTorchInSpawnRoom()
	{
		Vector3 anchor = new Vector3(-12.10f, -3.05f, 6.33f);

		// 1) Nuke any TEST/CUBE/F3 torches at the spawn anchor
		string[] doomed = { "F34_Entities/TorchPickup_TEST_F3", "F34_Entities/TorchPickup_CUBETEST" };
		foreach (var name in doomed)
		{
			var doomedGo = GameObject.Find(name);
			if (doomedGo != null)
			{
				anchor = doomedGo.transform.position; // use last-known position
				Object.DestroyImmediate(doomedGo);
				Debug.Log($"[F34Diag] Removed {name} (was at {anchor})");
			}
		}

		// 2) Place real torch from the F34 prefab
		var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/F34/TorchPickup.prefab");
		if (prefab == null)
		{
			Debug.LogError("[F34Diag] TorchPickup.prefab not found — can't restore.");
			return;
		}
		var torch = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
		torch.name = "TorchPickup_TEST_F3";
		torch.transform.position = anchor;
		// Match the user-tuned transform from earlier in the session
		torch.transform.localScale = new Vector3(0.118f, 0.118f, 0.118f);
		torch.transform.localRotation = Quaternion.Euler(27.7f, 0f, 0f);

		// Strip any Lights that the FBX might re-introduce
		foreach (var lt in torch.GetComponentsInChildren<Light>(true))
			Object.DestroyImmediate(lt);

		var root = GameObject.Find("F34_Entities");
		if (root == null) root = new GameObject("F34_Entities");
		torch.transform.SetParent(root.transform, true);

		Selection.activeGameObject = torch;
		EditorGUIUtility.PingObject(torch);

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Restored real TorchPickup_TEST_F3 at {anchor} (scale 0.118, rot (27.7,0,0)). Scene SAVED.");
	}

	[MenuItem("Tools/Codex/F34/Test: Replace Test Torch With CUBE (isolation test)")]
	public static void ReplaceTestTorchWithCube()
	{
		// 1) Find + remove existing test torch
		var existing = GameObject.Find("F34_Entities/TorchPickup_TEST_F3");
		Vector3 anchor;
		if (existing != null)
		{
			anchor = existing.transform.position;
			Object.DestroyImmediate(existing);
			Debug.Log($"[F34Diag] Removed TorchPickup_TEST_F3 (was at {anchor})");
		}
		else
		{
			// Fall back to the documented test position
			anchor = new Vector3(-12.10f, -3.05f, 6.33f);
			Debug.LogWarning($"[F34Diag] TorchPickup_TEST_F3 not found — placing cube at default {anchor}");
		}

		// 2) Create a plain cube primitive — NO lights, NO children, NO weird scale, NO Sketchfab GLB junk.
		var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
		cube.name = "TorchPickup_CUBETEST";
		cube.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f);
		cube.transform.position = anchor;

		// Paint it bright yellow so it's obvious in-game
		var rend = cube.GetComponent<Renderer>();
		if (rend != null)
		{
			var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			mat.color = new Color(1f, 0.85f, 0.2f);
			rend.sharedMaterial = mat;
		}

		// 3) Wire the SAME pickup script as a real torch
		var pickup = cube.AddComponent<CodexPropPickup>();
		pickup.kind = CodexPropPickup.PickupKind.Torch;

		// 4) Parent under F34_Entities for tidiness
		var root = GameObject.Find("F34_Entities");
		if (root == null) root = new GameObject("F34_Entities");
		cube.transform.SetParent(root.transform, true);

		Selection.activeGameObject = cube;
		EditorGUIUtility.PingObject(cube);

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Placed plain CUBE (0.3m, yellow, CodexPropPickup kind=Torch) at {anchor}. " +
			$"If picking THIS up still blocks your vision -> bug is in CodexHeldItemSwap/CodexPropPickup logic. " +
			$"If picking THIS works fine -> bug is in the torch FBX (rogue lights/children/scale).");
	}

	[MenuItem("Tools/Codex/F34/Test: Place Torch Near Player Spawn")]
	public static void PlaceTestTorchNearSpawn()
	{
		// Find the spawn room used by CodexSpawnInRoom
		var spawner = Object.FindFirstObjectByType<CodexSpawnInRoom>();
		if (spawner == null)
		{
			Debug.LogWarning("[F34Diag] No CodexSpawnInRoom in scene.");
			return;
		}
		var so = new SerializedObject(spawner);
		var roomNameProp = so.FindProperty("roomName");
		var testFloorProp = so.FindProperty("testFloor");
		var yOffsetProp = so.FindProperty("yOffset");
		string roomName = roomNameProp != null ? roomNameProp.stringValue : "P_Module_DoorRoom_01 (6)";
		int testFloor = testFloorProp != null ? testFloorProp.intValue : 3;
		float yOffset = yOffsetProp != null ? yOffsetProp.floatValue : 1.2f;

		var room = GameObject.Find(roomName);
		if (room == null)
		{
			Debug.LogWarning($"[F34Diag] Spawn room '{roomName}' not found.");
			return;
		}

		// Reproduce CodexSpawnInRoom's logic — spawn at bounds.center XZ, at F3's Y
		var renderers = room.GetComponentsInChildren<Renderer>(true);
		Vector3 spawnPos = room.transform.position;
		if (renderers != null && renderers.Length > 0)
		{
			var b = renderers[0].bounds;
			for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
			spawnPos = new Vector3(b.center.x, b.min.y + yOffset, b.center.z);
		}

		float[] floorY = { 0f, -8.82f, -5.94f, -3.01f, 0.06f };
		if (testFloor >= 1 && testFloor <= 4)
			spawnPos.y = floorY[testFloor] + yOffset;

		// Place torch 1.5m forward, slightly down (so it's on the floor, not at chest height)
		Vector3 torchPos = spawnPos + Vector3.forward * 1.5f + Vector3.down * 1.0f;

		// Get/duplicate prefab — prefer the asset, fall back to scene instance
		var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/F34/TorchPickup.prefab");
		GameObject torch;
		if (prefab != null)
		{
			torch = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
		}
		else
		{
			var existing = GameObject.Find("F34_Entities/TorchPickup_F2");
			if (existing == null) { Debug.LogWarning("[F34Diag] No TorchPickup prefab or scene instance found."); return; }
			torch = Object.Instantiate(existing);
		}

		// Strip any Lights that may still be inside (belt-and-braces)
		foreach (var lt in torch.GetComponentsInChildren<Light>(true))
			Object.DestroyImmediate(lt);

		// Parent under F34_Entities for tidiness
		var root = GameObject.Find("F34_Entities");
		if (root == null) { root = new GameObject("F34_Entities"); }
		torch.transform.SetParent(root.transform, true);
		torch.name = $"TorchPickup_TEST_F{testFloor}";
		torch.transform.position = torchPos;

		Selection.activeGameObject = torch;
		EditorGUIUtility.PingObject(torch);

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Diag] Placed TEST torch at {torchPos} (spawn was at {spawnPos}). Scene SAVED.");
	}

	[MenuItem("Tools/Codex/F34/Diag: Dump Materials")]
	public static void DumpMaterials()
	{
		var sb = new StringBuilder();
		string[] fbxes = {
			"Assets/Resources/Models/Nurse_Walk.fbx",
			"Assets/Resources/Models/Patient.fbx",
			"Assets/Resources/Models/Spider_Crawl.fbx",
			"Assets/Resources/Models/Patient_Dying.fbx",
		};
		string[] prefabs = {
			"Assets/Prefabs/F34/HorrorNurse.prefab",
			"Assets/Prefabs/F34/HorrorPatient.prefab",
			"Assets/Prefabs/F34/HorrorSpider.prefab",
		};

		foreach (var fbx in fbxes)
		{
			sb.AppendLine($"\n=== FBX: {fbx} ===");
			var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
			if (imp != null)
				sb.AppendLine($"  materialLocation={imp.materialLocation}  materialImportMode={imp.materialImportMode}");
			var subs = AssetDatabase.LoadAllAssetsAtPath(fbx);
			foreach (var a in subs)
			{
				if (a is Material m)
					sb.AppendLine($"  MAT  '{m.name}'  shader='{m.shader.name}'  mainTex={(m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null ? m.GetTexture("_MainTex").name : "<none>")}");
				else if (a is Texture t)
					sb.AppendLine($"  TEX  '{t.name}'  type={a.GetType().Name}");
			}
		}

		foreach (var p in prefabs)
		{
			sb.AppendLine($"\n=== PREFAB: {p} ===");
			var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
			if (go == null) { sb.AppendLine("  <missing>"); continue; }
			foreach (var r in go.GetComponentsInChildren<Renderer>(true))
			{
				sb.AppendLine($"  Renderer ({r.GetType().Name}) on '{r.gameObject.name}' (materials={r.sharedMaterials.Length}):");
				foreach (var m in r.sharedMaterials)
				{
					if (m == null) { sb.AppendLine("    NULL material"); continue; }
					string tex = (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) ? m.GetTexture("_BaseMap").name :
					             (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) ? m.GetTexture("_MainTex").name : "<none>";
					string baseC = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString("F2") : "<no _BaseColor>";
					string col   = m.HasProperty("_Color") ? m.GetColor("_Color").ToString("F2") : "<no _Color>";
					sb.AppendLine($"    MAT '{m.name}'  shader='{m.shader.name}'");
					sb.AppendLine($"      _BaseColor={baseC}  _Color={col}  tex={tex}");
				}
			}
		}

		// Also dump scene instances
		sb.AppendLine("\n=== SCENE INSTANCES ===");
		foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (t == null || t.name == null) continue;
			if (!(t.name.StartsWith("HorrorPatient") || t.name.StartsWith("HorrorNurse") || t.name.StartsWith("HorrorSpider"))) continue;
			foreach (var r in t.GetComponentsInChildren<Renderer>(true))
			{
				foreach (var m in r.sharedMaterials)
				{
					if (m == null) { sb.AppendLine($"  {t.name}: NULL material"); continue; }
					string baseC = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString("F2") : "?";
					sb.AppendLine($"  {t.name} -> '{m.name}' shader='{m.shader.name}' _BaseColor={baseC}");
				}
			}
		}

		Debug.Log(sb.ToString());
	}
}
