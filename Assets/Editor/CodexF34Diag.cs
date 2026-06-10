using System.Text;
using UnityEditor;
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
		sb.AppendLine("=== Pickup transforms (Torch/Gun/Meat) ===");
		foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (t == null || t.name == null) continue;
			string n = t.name;
			if (!(n.IndexOf("TorchPickup", System.StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("GunPickup", System.StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("MeatPickup", System.StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("GunAndAmmo", System.StringComparison.OrdinalIgnoreCase) >= 0))
				continue;

			var p = t.position;
			var lp = t.localPosition;
			var ls = t.localScale;
			var lr = t.localRotation.eulerAngles;
			sb.AppendLine($"\n'{n}'  path={GetFullPath(t)}");
			sb.AppendLine($"   worldPos = ({p.x:F2}, {p.y:F2}, {p.z:F2})");
			sb.AppendLine($"   localPos = ({lp.x:F2}, {lp.y:F2}, {lp.z:F2})");
			sb.AppendLine($"   localScale = ({ls.x:F3}, {ls.y:F3}, {ls.z:F3})");
			sb.AppendLine($"   localEuler = ({lr.x:F1}, {lr.y:F1}, {lr.z:F1})");
		}
		Debug.Log(sb.ToString());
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
