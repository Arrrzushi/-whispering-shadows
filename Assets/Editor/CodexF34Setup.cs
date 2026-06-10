using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// One-stop pipeline for Floor 3 + Floor 4 content.
/// Mirrors the CodexChildGhostSetup convention (numbered menu steps).
///
/// Steps:
///   1. Configure FBX rigs (Generic, scale 1, loop where appropriate).
///   2. Build Animator Controllers — Nurse, Spider, Patient base + AnimatorOverrideController.
///   3. Build Prefabs — characters + pickup props.
///   4. Place Entities In Scene — patients on F3 beds, nurse on F3, spider on F4,
///      torch on F2, gun in F4 gun-room, meat around F4.
///
/// All output goes under Assets/Prefabs/F34/.
/// Re-running any step is safe — assets are overwritten in place.
/// Never touches F1/F2 ghosts, kid, or scene objects outside the placement step.
/// </summary>
public static class CodexF34Setup
{
	private const string FbxNurse         = "Assets/Resources/Models/Nurse_Walk.fbx";
	private const string FbxNurseWalkAnim = "Assets/Resources/Models/Walking.fbx"; // nurse walk animation (Mixamo)
	private const string FbxPatient      = "Assets/Resources/Models/Patient.fbx";
	private const string FbxPatientDying = "Assets/Resources/Models/Patient_Dying.fbx";
	private const string FbxPatientCrawl = "Assets/Resources/Models/patient_crawl.fbx"; // chase = crawl on floor
	private const string FbxPatientDie   = "Assets/Resources/Models/patient_die.fbx";   // death animation
	private const string FbxSpider       = "Assets/Resources/Models/Spider_Crawl.fbx";
	private const string FbxTorch        = "Assets/Resources/Models/Torch.fbx";
	private const string GlbGun          = "Assets/Resources/Models/GunAndAmmo.glb";
	private const string GlbMeat         = "Assets/Resources/Models/Meat.glb";
	private const string FbxKidRun       = "Assets/Resources/Models/Mixamo/anim_run.fbx";

	private const string DirF34          = "Assets/Prefabs/F34";

	private const string NurseController       = DirF34 + "/NurseWalk.controller";
	private const string SpiderController      = DirF34 + "/SpiderCrawl.controller";
	private const string PatientBaseController = DirF34 + "/PatientBase.controller";
	private const string PatientOverride       = DirF34 + "/PatientOverride.overrideController";

	private const string PrefabNurse   = DirF34 + "/HorrorNurse.prefab";
	private const string PrefabPatient = DirF34 + "/HorrorPatient.prefab";
	private const string PrefabSpider  = DirF34 + "/HorrorSpider.prefab";
	private const string PrefabTorch   = DirF34 + "/TorchPickup.prefab";
	private const string PrefabGun     = DirF34 + "/GunPickup.prefab";
	private const string PrefabMeat    = DirF34 + "/MeatPickup.prefab";

	private const float F2_MaxY = -4f;
	private const float F3_MaxY = -1f;

	// ============================================================
	// STEP 1 — Configure FBX rigs
	// ============================================================
	[MenuItem("Tools/Codex/F34/1. Configure FBX Rigs")]
	public static void ConfigureRigs()
	{
		// Nurse body = Humanoid (provides avatar); Walking.fbx = Humanoid walk clip that retargets onto her.
		ConfigureGenericRig(FbxNurse,         "NurseWalk",     loop: true, humanoid: true);
		ConfigureGenericRig(FbxNurseWalkAnim, "NurseWalkAnim", loop: true, humanoid: true, useFileScale: true);
		// Patient body + its animations are HUMANOID so clips from separate FBX (seizure/crawl/die)
		// all retarget onto the one patient avatar. Generic couldn't bind cross-file -> crawl didn't play.
		ConfigureGenericRig(FbxPatient,      "Seizure",      loop: true,  humanoid: true);
		ConfigureGenericRig(FbxPatientDying, "Dying",        loop: false, humanoid: true);
		ConfigureGenericRig(FbxPatientCrawl, "PatientCrawl", loop: true,  humanoid: true);
		ConfigureGenericRig(FbxPatientDie,   "PatientDie",   loop: false, humanoid: true);
		ConfigureGenericRig(FbxSpider,       "Crawl",        loop: true);
		Debug.Log("[F34Setup] STEP 1 OK — rigs configured (patient set = Humanoid for retargeting).");
	}

	private static void ConfigureGenericRig(string fbxPath, string clipName, bool loop, bool humanoid = false, bool useFileScale = false)
	{
		var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
		if (imp == null) { Debug.LogWarning($"[F34Setup] No importer for {fbxPath}"); return; }

		bool changed = false;
		var wantType = humanoid ? ModelImporterAnimationType.Human : ModelImporterAnimationType.Generic;
		if (imp.animationType != wantType)
		{
			imp.animationType = wantType;
			changed = true;
		}
		if (humanoid && imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
		{
			imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
			changed = true;
		}
		// Raw Mixamo FBX are in cm — they need Use File Scale, else they import 100x too big and the
		// Humanoid avatar fails (huge position errors -> retargeted character explodes / vanishes).
		if (imp.useFileScale != useFileScale) { imp.useFileScale = useFileScale; changed = true; }
		if (!useFileScale && Mathf.Abs(imp.globalScale - 1f) > 0.001f) { imp.globalScale = 1f; changed = true; }

		var clips = imp.defaultClipAnimations;
		if (clips != null && clips.Length > 0)
		{
			if (clips[0].name != clipName || clips[0].loopTime != loop)
			{
				clips[0].name = clipName;
				clips[0].loopTime = loop;
				imp.clipAnimations = clips;
				changed = true;
			}
		}

		if (changed) imp.SaveAndReimport();
	}

	// ============================================================
	// STEP 2 — Build Animator Controllers
	// ============================================================
	[MenuItem("Tools/Codex/F34/2. Build Animator Controllers")]
	public static void BuildControllers()
	{
		EnsureDir(DirF34);

		BuildNurseController();
		BuildSpiderController();
		BuildPatientControllerAndOverride();

		AssetDatabase.SaveAssets();
		AssetDatabase.Refresh();
		Debug.Log("[F34Setup] STEP 2 OK — Animator Controllers built (Nurse, Spider, Patient base + override).");
	}

	private static void BuildNurseController()
	{
		var ctrl = AnimatorController.CreateAnimatorControllerAtPath(NurseController);
		ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);

		var sm = ctrl.layers[0].stateMachine;
		var walkClip = LoadClipFromFbx(FbxNurseWalkAnim) ?? LoadClipFromFbx(FbxNurse);
		if (walkClip == null) { Debug.LogWarning("[F34Setup] Nurse walk clip not found."); return; }

		var walk = sm.AddState("Walk");
		walk.motion = walkClip;
		walk.speed = 1f; // CodexNurseGhost sets anim.SetFloat("Speed", x) but we drive playback speed via state speed multiplier — see SpeedMultiplierParameter
		// Drive playback speed by the "Speed" parameter so hunt = 2x.
		walk.speedParameter = "Speed";
		walk.speedParameterActive = true;

		sm.defaultState = walk;
	}

	private static void BuildSpiderController()
	{
		var ctrl = AnimatorController.CreateAnimatorControllerAtPath(SpiderController);
		ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
		ctrl.AddParameter("Eating", AnimatorControllerParameterType.Bool);

		var sm = ctrl.layers[0].stateMachine;
		var crawlClip = LoadClipFromFbx(FbxSpider);
		if (crawlClip == null) { Debug.LogWarning("[F34Setup] Spider crawl clip not found."); return; }

		var crawl = sm.AddState("Crawl");
		crawl.motion = crawlClip;
		crawl.speedParameter = "Speed";
		crawl.speedParameterActive = true;
		sm.defaultState = crawl;

		// "Eating" state — same crawl clip but slow + we'll use eatBool on the spider script
		var eat = sm.AddState("Eating");
		eat.motion = crawlClip;
		eat.speed = 0.25f; // slowed-down crawl as a placeholder for an "eat" loop until a dedicated clip exists

		var toEat = crawl.AddTransition(eat);
		toEat.AddCondition(AnimatorConditionMode.If, 0f, "Eating");
		toEat.hasExitTime = false;
		toEat.duration = 0.15f;

		var fromEat = eat.AddTransition(crawl);
		fromEat.AddCondition(AnimatorConditionMode.IfNot, 0f, "Eating");
		fromEat.hasExitTime = false;
		fromEat.duration = 0.15f;
	}

	private static void BuildPatientControllerAndOverride()
	{
		// --- BASE CONTROLLER: states with placeholder clips ---
		var ctrl = AnimatorController.CreateAnimatorControllerAtPath(PatientBaseController);
		ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
		ctrl.AddParameter("Wake",  AnimatorControllerParameterType.Trigger);
		ctrl.AddParameter("Die",   AnimatorControllerParameterType.Trigger);

		var sm = ctrl.layers[0].stateMachine;

		var seizureClip = LoadClipFromFbx(FbxPatient);
		// Chase = crawl on the floor (new asset). Falls back to kid-run if the crawl clip is missing.
		var crawlClip   = LoadClipFromFbx(FbxPatientCrawl) ?? LoadClipFromFbx(FbxKidRun);
		// Death = new patient_die clip, fall back to Patient_Dying.
		var deathClip   = LoadClipFromFbx(FbxPatientDie) ?? LoadClipFromFbx(FbxPatientDying);

		var seizing = sm.AddState("Seizing");
		seizing.motion = seizureClip;
		seizing.speed = 0.8f; // slightly slowed seizure = creepier

		var chase = sm.AddState("Chase");
		chase.motion = crawlClip; // crawl-on-floor
		chase.speedParameter = "Speed";
		chase.speedParameterActive = true;

		var dying = sm.AddState("Dying");
		dying.motion = deathClip;
		dying.speed = 1f;

		sm.defaultState = seizing;

		var seizeToChase = seizing.AddTransition(chase);
		seizeToChase.AddCondition(AnimatorConditionMode.If, 0f, "Wake");
		seizeToChase.hasExitTime = false;
		seizeToChase.duration = 0.2f;

		var chaseToDying = chase.AddTransition(dying);
		chaseToDying.AddCondition(AnimatorConditionMode.If, 0f, "Die");
		chaseToDying.hasExitTime = false;
		chaseToDying.duration = 0.1f;

		// Also allow Die from Seizing (in case patient is shot while still on bed)
		var seizeToDying = seizing.AddTransition(dying);
		seizeToDying.AddCondition(AnimatorConditionMode.If, 0f, "Die");
		seizeToDying.hasExitTime = false;
		seizeToDying.duration = 0.1f;

		// --- OVERRIDE CONTROLLER: same clips, but ready for per-variant overrides ---
		var over = new AnimatorOverrideController(ctrl);
		AssetDatabase.CreateAsset(over, PatientOverride);
	}

	private static Avatar LoadAvatar(string fbxPath)
	{
		foreach (var a in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
			if (a is Avatar av) return av;
		return null;
	}

	private static AnimationClip LoadClipFromFbx(string fbxPath)
	{
		var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
		foreach (var a in assets)
		{
			if (a is AnimationClip clip && !clip.name.StartsWith("__preview__"))
				return clip;
		}
		Debug.LogWarning($"[F34Setup] No AnimationClip found inside {fbxPath}");
		return null;
	}

	// ============================================================
	// STEP 3 — Build Prefabs
	// ============================================================
	[MenuItem("Tools/Codex/F34/3. Build Prefabs")]
	public static void BuildPrefabs()
	{
		EnsureDir(DirF34);

		BuildNursePrefab();
		BuildPatientPrefab();
		BuildSpiderPrefab();
		BuildPickupPrefab(FbxTorch, PrefabTorch, "TorchPickup", CodexPropPickup.PickupKind.Torch, 0.25f);
		BuildPickupPrefab(GlbGun,   PrefabGun,   "GunPickup",   CodexPropPickup.PickupKind.Gun,   0.4f);
		BuildPickupPrefab(GlbMeat,  PrefabMeat,  "MeatPickup",  CodexPropPickup.PickupKind.Meat,  0.18f);

		AssetDatabase.SaveAssets();
		AssetDatabase.Refresh();
		Debug.Log("[F34Setup] STEP 3 OK — Prefabs built under " + DirF34);
	}

	// Unity's `??` operator does NOT respect destroyed-object checks — use this helper.
	private static T GetOrAdd<T>(GameObject go) where T : Component
	{
		var c = go.GetComponent<T>();
		if (c == null) c = go.AddComponent<T>();
		return c;
	}

	/// <summary>
	/// Instantiates a model-FBX into the scene and FULLY UNPACKS it so AddComponent works.
	/// Model-prefab instances are restricted — without unpacking, AddComponent silently fails.
	/// </summary>
	private static GameObject InstantiateAndUnpack(GameObject modelAsset)
	{
		var go = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
		if (PrefabUtility.IsPartOfAnyPrefab(go))
		{
			PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
		}
		return go;
	}

	private static void BuildNursePrefab()
	{
		var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxNurse);
		if (model == null) { Debug.LogWarning("[F34Setup] Nurse FBX missing."); return; }

		var go = InstantiateAndUnpack(model);
		go.name = "HorrorNurse";
		go.transform.position = Vector3.zero;

		var anim = GetOrAdd<Animator>(go);
		anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(NurseController);
		// Humanoid avatar so the Walking.fbx clip retargets onto the nurse body.
		var nurseAvatar = LoadAvatar(FbxNurse);
		if (nurseAvatar != null) anim.avatar = nurseAvatar;

		AddCommonNpcComponents(go, isSpider: false);
		go.AddComponent<CodexNurseGhost>();

		PrefabUtility.SaveAsPrefabAsset(go, PrefabNurse);
		Object.DestroyImmediate(go);
	}

	private static void BuildPatientPrefab()
	{
		var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPatient);
		if (model == null) { Debug.LogWarning("[F34Setup] Patient FBX missing."); return; }

		var go = InstantiateAndUnpack(model);
		go.name = "HorrorPatient";
		go.transform.position = Vector3.zero;

		var anim = GetOrAdd<Animator>(go);
		anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(PatientOverride);
		// Assign the Humanoid avatar so the seizure/crawl/die clips retarget onto this body.
		var patientAvatar = LoadAvatar(FbxPatient);
		if (patientAvatar != null) anim.avatar = patientAvatar;
		else Debug.LogWarning("[F34Setup] No Humanoid avatar on Patient.fbx — run Step 1 first.");

		AddCommonNpcComponents(go, isSpider: false);
		go.AddComponent<CodexShootableTarget>();
		go.AddComponent<CodexPatientNPC>();

		PrefabUtility.SaveAsPrefabAsset(go, PrefabPatient);
		Object.DestroyImmediate(go);
	}

	private static void BuildSpiderPrefab()
	{
		var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxSpider);
		if (model == null) { Debug.LogWarning("[F34Setup] Spider FBX missing."); return; }

		var go = InstantiateAndUnpack(model);
		go.name = "HorrorSpider";
		go.transform.position = Vector3.zero;

		var anim = GetOrAdd<Animator>(go);
		anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(SpiderController);

		AddCommonNpcComponents(go, isSpider: true);
		go.AddComponent<CodexSpiderGhost>();

		PrefabUtility.SaveAsPrefabAsset(go, PrefabSpider);
		Object.DestroyImmediate(go);
	}

	private static void AddCommonNpcComponents(GameObject go, bool isSpider)
	{
		var agent = GetOrAdd<NavMeshAgent>(go);
		agent.radius = isSpider ? 0.4f : 0.3f;
		agent.height = isSpider ? 0.8f : 1.8f;
		agent.angularSpeed = 540f;
		agent.acceleration = 12f;

		var rb = GetOrAdd<Rigidbody>(go);
		rb.isKinematic = true;
		rb.useGravity = false;

		var col = GetOrAdd<CapsuleCollider>(go);
		col.height = isSpider ? 0.8f : 1.8f;
		col.radius = isSpider ? 0.45f : 0.35f;
		col.center = new Vector3(0f, isSpider ? 0.4f : 0.9f, 0f);
	}

	private static void BuildPickupPrefab(string modelPath, string outPath, string objName,
		CodexPropPickup.PickupKind kind, float colliderHalfSize)
	{
		var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
		if (model == null) { Debug.LogWarning($"[F34Setup] Model not found at {modelPath}"); return; }

		var go = InstantiateAndUnpack(model);
		go.name = objName;
		go.transform.position = Vector3.zero;

		// Strip any Light components the FBX brought along (Torch.fbx in particular ships a
		// spotlight inside its hierarchy → leaves a bright rogue light in the scene at whatever
		// position the prop sits). The held-torch beam is added at runtime by CodexTorchController.
		int killedLights = 0;
		foreach (var lt in go.GetComponentsInChildren<Light>(true))
		{
			Object.DestroyImmediate(lt);
			killedLights++;
		}
		if (killedLights > 0)
			Debug.Log($"[F34Setup] Stripped {killedLights} Light(s) from {objName} prefab.");

		var box = GetOrAdd<BoxCollider>(go);
		box.isTrigger = false;
		box.size = Vector3.one * (colliderHalfSize * 2f);

		var pickup = GetOrAdd<CodexPropPickup>(go);
		pickup.kind = kind;

		PrefabUtility.SaveAsPrefabAsset(go, outPath);
		Object.DestroyImmediate(go);
	}

	// ============================================================
	// STEP 4 — Place Entities In Scene
	// ============================================================
	[MenuItem("Tools/Codex/F34/4. Place Entities In Scene")]
	public static void PlaceInScene()
	{
		var nursePrefab   = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabNurse);
		var patientPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPatient);
		var spiderPrefab  = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabSpider);
		var torchPrefab   = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabTorch);
		var gunPrefab     = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabGun);
		var meatPrefab    = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabMeat);

		if (nursePrefab == null || patientPrefab == null || spiderPrefab == null
			|| torchPrefab == null || gunPrefab == null || meatPrefab == null)
		{
			Debug.LogError("[F34Setup] One or more prefabs missing. Run Step 3 (Build Prefabs) first.");
			return;
		}

		EnsureParent("F34_Entities", out var root);

		// --- F3 Patients on beds ---
		var bedsF3 = FindBedsInYRange(F2_MaxY, F3_MaxY);
		int placedPatients = 0;
		for (int i = 0; i < bedsF3.Count && placedPatients < 5; i++)
		{
			var bed = bedsF3[i];
			var p = (GameObject)PrefabUtility.InstantiatePrefab(patientPrefab, root.transform);
			p.name = $"HorrorPatient_F3_{i + 1}";
			// Place patient ON the bed, slight Y bump so they rest on top
			p.transform.position = bed.position + Vector3.up * 0.4f;
			p.transform.rotation = bed.rotation;
			placedPatients++;
		}

		// --- F3 Nurse ---
		Vector3 nursePos = SampleNavMeshAtFloor((F2_MaxY + F3_MaxY) * 0.5f);
		var nurse = (GameObject)PrefabUtility.InstantiatePrefab(nursePrefab, root.transform);
		nurse.name = "HorrorNurse_F3";
		nurse.transform.position = nursePos;

		// --- F4 Spider ---
		Vector3 spiderPos = SampleNavMeshAtFloor(F3_MaxY + 1.0f);
		var spider = (GameObject)PrefabUtility.InstantiatePrefab(spiderPrefab, root.transform);
		spider.name = "HorrorSpider_F4";
		spider.transform.position = spiderPos;

		// --- F2 Torch (on a bed surface for now — user can move) ---
		var bedsF2 = FindBedsInYRange(-7f, F2_MaxY);
		Vector3 torchPos = bedsF2.Count > 0
			? bedsF2[0].position + Vector3.up * 0.5f
			: SampleNavMeshAtFloor((-7f + F2_MaxY) * 0.5f);
		var torch = (GameObject)PrefabUtility.InstantiatePrefab(torchPrefab, root.transform);
		torch.name = "TorchPickup_F2";
		torch.transform.position = torchPos;

		// --- F4 Gun (place near nurse-room or first F4 NavMesh point) ---
		Vector3 gunPos = SampleNavMeshAtFloor(F3_MaxY + 1.2f, offset: new Vector3(2f, 0f, 2f));
		var gun = (GameObject)PrefabUtility.InstantiatePrefab(gunPrefab, root.transform);
		gun.name = "GunPickup_F4";
		gun.transform.position = gunPos;

		// --- F4 Meat (4 chunks scattered) ---
		for (int i = 0; i < 4; i++)
		{
			Vector3 mp = SampleNavMeshAtFloor(F3_MaxY + 0.8f, offset: new Vector3(
				Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f)));
			var meat = (GameObject)PrefabUtility.InstantiatePrefab(meatPrefab, root.transform);
			meat.name = $"MeatPickup_F4_{i + 1}";
			meat.transform.position = mp;
		}

		EditorUtility.SetDirty(root);
		var activeScene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(activeScene);
		// Force-save immediately so an unintended Play→Stop or scene reload can't lose this work.
		if (!string.IsNullOrEmpty(activeScene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(activeScene);

		Debug.Log($"[F34Setup] STEP 4 OK — placed {placedPatients} patients on F3 beds, " +
			$"1 nurse on F3, 1 spider on F4, 1 torch on F2, 1 gun on F4, 4 meat on F4. " +
			$"Parent: '{root.name}'. Scene SAVED to disk.");
	}

	// ============================================================
	// STEP 5 — Fix materials (extract from FBX + convert to URP)
	// ============================================================
	[MenuItem("Tools/Codex/F34/5. Fix Materials (URP)")]
	public static void FixMaterials()
	{
		var urpLit = Shader.Find("Universal Render Pipeline/Lit");
		if (urpLit == null)
		{
			Debug.LogError("[F34Setup] URP/Lit shader not found — is URP installed?");
			return;
		}

		// The 4 FBX have no textures embedded. Best path:
		//  1. Make sure they're set to InPrefab (so Unity creates embedded default materials)
		//  2. Build OUR OWN URP/Lit materials with sensible default colors
		//  3. Force-assign those materials to the F34 prefab renderers (overrides whatever the FBX provides)

		string[] fbxes = { FbxNurse, FbxPatient, FbxSpider, FbxPatientDying };
		foreach (var fbx in fbxes)
		{
			var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
			if (imp == null) continue;
			bool changed = false;
			if (imp.materialLocation != ModelImporterMaterialLocation.InPrefab)
			{
				imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
				changed = true;
			}
			if (changed) imp.SaveAndReimport();
		}

		EnsureDir(DirF34 + "/Materials");

		// SATURATED creepy-horror colors (previous pale colors looked white under scene lights)
		var nurseMat   = CreateOrLoadUrpMaterial(DirF34 + "/Materials/MAT_Nurse.mat",   new Color(0.55f, 0.05f, 0.05f), urpLit);   // blood-red dress
		var patientMat = CreateOrLoadUrpMaterial(DirF34 + "/Materials/MAT_Patient.mat", new Color(0.45f, 0.55f, 0.40f), urpLit);   // sickly green-grey
		var spiderMat  = CreateOrLoadUrpMaterial(DirF34 + "/Materials/MAT_Spider.mat",  new Color(0.02f, 0.02f, 0.02f), urpLit);   // near-pure-black chitin

		// Assign to F34 prefabs
		int patched = 0;
		patched += AssignMaterialToPrefab(PrefabNurse,   nurseMat);
		patched += AssignMaterialToPrefab(PrefabPatient, patientMat);
		patched += AssignMaterialToPrefab(PrefabSpider,  spiderMat);

		AssetDatabase.SaveAssets();
		AssetDatabase.Refresh();
		Debug.Log($"[F34Setup] STEP 5 OK — created 3 URP/Lit materials, patched {patched} renderer-material slots. " +
		          "Edit colors/textures in Assets/Prefabs/F34/Materials/ to taste.");
	}

	private static Material CreateOrLoadUrpMaterial(string path, Color baseColor, Shader shader)
	{
		var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
		if (existing != null)
		{
			existing.shader = shader;
			if (existing.HasProperty("_BaseColor")) existing.SetColor("_BaseColor", baseColor);
			EditorUtility.SetDirty(existing);
			return existing;
		}
		var mat = new Material(shader);
		if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
		if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
		if (mat.HasProperty("_Metallic"))   mat.SetFloat("_Metallic",   0f);
		AssetDatabase.CreateAsset(mat, path);
		return mat;
	}

	private static int AssignMaterialToPrefab(string prefabPath, Material mat)
	{
		var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
		if (prefab == null) return 0;

		// Open prefab for editing (PrefabUtility.LoadPrefabContents)
		var contents = PrefabUtility.LoadPrefabContents(prefabPath);
		int slots = 0;
		foreach (var r in contents.GetComponentsInChildren<Renderer>(true))
		{
			var arr = new Material[r.sharedMaterials.Length];
			for (int i = 0; i < arr.Length; i++) arr[i] = mat;
			r.sharedMaterials = arr;
			slots += arr.Length;
		}
		PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
		PrefabUtility.UnloadPrefabContents(contents);
		return slots;
	}

	private static bool ConvertToUrpLit(Material mat, Shader urpLit)
	{
		if (mat.shader == urpLit) return false;

		// Cache the most common slots BEFORE shader swap (Standard properties)
		Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
		Color baseColor = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
		Texture bumpTex = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
		float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
		float smoothness = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.5f;

		mat.shader = urpLit;

		if (mat.HasProperty("_BaseMap") && mainTex != null) mat.SetTexture("_BaseMap", mainTex);
		if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
		if (mat.HasProperty("_BumpMap") && bumpTex != null) mat.SetTexture("_BumpMap", bumpTex);
		if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
		if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

		EditorUtility.SetDirty(mat);
		return true;
	}

	// ============================================================
	// CLEANUP — delete orphan F34 entities (named without _F3/_F4 suffix)
	// ============================================================
	[MenuItem("Tools/Codex/F34/Cleanup Orphan Entities")]
	public static void CleanupOrphans()
	{
		int killed = 0;
		var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		foreach (var t in all)
		{
			if (t == null || t.name == null) continue;
			string n = t.name;
			// Match exact bare names (no suffix) — orphans from failed prefab builds
			bool isOrphan =
				(n == "HorrorNurse" || n == "HorrorPatient" || n == "HorrorSpider"
				 || n == "HorrorNurse(Clone)" || n == "HorrorPatient(Clone)" || n == "HorrorSpider(Clone)");
			if (!isOrphan) continue;

			// Don't delete the actual prefab in the Project window (only scene objects)
			if (!t.gameObject.scene.IsValid()) continue;

			Object.DestroyImmediate(t.gameObject);
			killed++;
		}

		var activeScene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(activeScene);
		if (!string.IsNullOrEmpty(activeScene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(activeScene);

		Debug.Log($"[F34Setup] Cleanup — deleted {killed} orphan F34 entit(ies). Scene SAVED.");
	}

	// ============================================================
	// STEP 6 — Place patients on specific beds, copying offset from existing patients
	// ============================================================
	[MenuItem("Tools/Codex/F34/6. Place Patients On Specific Beds")]
	public static void PlacePatientsOnSpecificBeds()
	{
		// User specified these 4 beds
		string[] targetBedNames = {
			"P_BedBedding (8)",
			"P_BedBedding (9)",
			"P_BedBedding (10)",
			"P_BedBedding (11)",
		};

		var patientPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPatient);
		if (patientPrefab == null) { Debug.LogError("[F34Setup] HorrorPatient prefab missing — run Step 3 first."); return; }

		EnsureParent("F34_Entities", out var root);

		// Find an existing placed-and-tuned patient to use as a TEMPLATE for offset
		Transform templatePatient = null;
		Transform templateBed = null;
		foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (t == null || t.name == null) continue;
			if (!t.name.StartsWith("HorrorPatient_F3_")) continue;

			// Find the nearest bed-named transform to this patient
			Transform bestBed = FindNearestBed(t.position);
			if (bestBed != null)
			{
				templatePatient = t;
				templateBed = bestBed;
				break;
			}
		}

		if (templatePatient == null || templateBed == null)
		{
			Debug.LogError("[F34Setup] Could not find an existing HorrorPatient_F3_* + nearest bed to use as the offset template. Hand-place at least one patient first.");
			return;
		}

		// Compute the patient-relative-to-bed offset in the bed's local space
		Vector3 localOffset = templateBed.InverseTransformPoint(templatePatient.position);
		Quaternion localRot = Quaternion.Inverse(templateBed.rotation) * templatePatient.rotation;

		Debug.Log($"[F34Setup] Template: '{templatePatient.name}' relative to bed '{templateBed.name}'. " +
		          $"localOffset={localOffset:F3}  localEuler={localRot.eulerAngles:F1}");

		// Place a patient on each named bed using that offset
		int placed = 0;
		int existingCount = CountExistingPatients();
		foreach (var bedName in targetBedNames)
		{
			var bed = GameObject.Find(bedName);
			if (bed == null) { Debug.LogWarning($"[F34Setup] Bed not found in scene: '{bedName}'"); continue; }

			var p = (GameObject)PrefabUtility.InstantiatePrefab(patientPrefab, root.transform);
			p.name = $"HorrorPatient_F3_{++existingCount}";

			p.transform.position = bed.transform.TransformPoint(localOffset);
			p.transform.rotation = bed.transform.rotation * localRot;
			placed++;
		}
	}

	private static int CountExistingPatients()
	{
		int n = 0;
		foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (t != null && t.name != null && t.name.StartsWith("HorrorPatient_F3_")) n++;
		}
		return n;
	}

	private static Transform FindNearestBed(Vector3 worldPos)
	{
		Transform best = null;
		float bestSq = 8f * 8f; // within 8m
		foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (t == null || t.name == null) continue;
			string n = t.name;
			bool isBed = n.IndexOf("BedBedding", System.StringComparison.OrdinalIgnoreCase) >= 0
				|| n.StartsWith("Bed_", System.StringComparison.OrdinalIgnoreCase)
				|| n.StartsWith("P_Bed", System.StringComparison.OrdinalIgnoreCase)
				|| string.Equals(n, "Bed", System.StringComparison.OrdinalIgnoreCase);
			if (!isBed) continue;
			float sq = (t.position - worldPos).sqrMagnitude;
			if (sq < bestSq) { bestSq = sq; best = t; }
		}
		return best;
	}

	// ============================================================
	// Move the gun pickup to the Floor-3 player spawn (so it's grabbable on spawn)
	// ============================================================
	[MenuItem("Tools/Codex/F34/Place Gun At F3 Spawn")]
	public static void PlaceGunAtF3Spawn()
	{
		GameObject gun = null;
		foreach (var pp in Object.FindObjectsByType<CodexPropPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
			if (pp.kind == CodexPropPickup.PickupKind.Gun) { gun = pp.gameObject; break; }
		if (gun == null) { Debug.LogError("[F34Setup] No Gun pickup in scene — run Step 4 (Place Entities) first."); return; }

		// Match the player's spawn room (CodexSpawnInRoom.roomName).
		string roomName = "P_Module_DoorRoom_01 (6)";
		var spawn = Object.FindFirstObjectByType<CodexSpawnInRoom>();
		if (spawn != null)
		{
			var so = new SerializedObject(spawn);
			var rn = so.FindProperty("roomName");
			if (rn != null && !string.IsNullOrEmpty(rn.stringValue)) roomName = rn.stringValue;
		}

		float cx = 0f, cz = 0f;
		var room = GameObject.Find(roomName);
		if (room != null)
		{
			var rends = room.GetComponentsInChildren<Renderer>(true);
			if (rends.Length > 0)
			{
				Bounds b = rends[0].bounds;
				for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
				cx = b.center.x; cz = b.center.z;
			}
			else { cx = room.transform.position.x; cz = room.transform.position.z; }
		}
		else Debug.LogWarning($"[F34Setup] Spawn room '{roomName}' not found — using world-origin XZ.");

		// Drop onto the F3 floor (band -4..-1) under that XZ.
		float gy = -3.0f + 0.3f;
		if (Physics.Raycast(new Vector3(cx, -1.0f, cz), Vector3.down, out var hit, 6f))
			gy = hit.point.y + 0.3f;

		Undo.RecordObject(gun.transform, "Place Gun F3");
		gun.transform.position = new Vector3(cx, gy, cz);
		gun.name = "GunPickup_F3";
		EditorUtility.SetDirty(gun);

		var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
		UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
		if (!string.IsNullOrEmpty(scene.path))
			UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);

		Debug.Log($"[F34Setup] Gun placed at F3 spawn ({cx:F1},{gy:F1},{cz:F1}) in room '{roomName}'. Scene SAVED.");
	}

	// ============================================================
	// Helpers
	// ============================================================
	private static void EnsureDir(string path)
	{
		if (!AssetDatabase.IsValidFolder(path))
		{
			var parent = Path.GetDirectoryName(path).Replace('\\', '/');
			var leaf = Path.GetFileName(path);
			if (!AssetDatabase.IsValidFolder(parent))
				EnsureDir(parent);
			AssetDatabase.CreateFolder(parent, leaf);
		}
	}

	private static void EnsureParent(string name, out GameObject root)
	{
		var existing = GameObject.Find(name);
		if (existing != null) { root = existing; return; }
		root = new GameObject(name);
	}

	private static List<Transform> FindBedsInYRange(float minY, float maxY)
	{
		var result = new List<Transform>();
		var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		foreach (var t in all)
		{
			if (t == null) continue;
			float y = t.position.y;
			if (y < minY || y > maxY) continue;

			string n = t.name;
			if (string.IsNullOrEmpty(n)) continue;
			bool isBed = string.Equals(n, "Bed", System.StringComparison.OrdinalIgnoreCase)
				|| n.StartsWith("Bed_", System.StringComparison.OrdinalIgnoreCase)
				|| n.StartsWith("P_Bed", System.StringComparison.OrdinalIgnoreCase)
				|| n.IndexOf("_Bed_", System.StringComparison.OrdinalIgnoreCase) >= 0;
			if (!isBed) continue;

			result.Add(t);
		}
		return result;
	}

	private static Vector3 SampleNavMeshAtFloor(float floorY, Vector3? offset = null)
	{
		Vector3 seed = (offset ?? Vector3.zero);
		seed.y = floorY;

		if (NavMesh.SamplePosition(seed, out var hit, 30f, NavMesh.AllAreas))
			return hit.position;

		// Fallback: return seed even if no NavMesh — user can move it.
		return seed;
	}
}
