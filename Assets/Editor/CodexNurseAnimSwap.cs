using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// One-shot: make the nurse's "Walk" state use the imported Walking.fbx clip, looped.
// Done in-engine so we don't have to guess take names / fileIDs in YAML.
public static class CodexNurseAnimSwap
{
    const string WalkingPath = "Assets/Resources/Models/Walking.fbx";
    const string NurseCtrlPath = "Assets/Prefabs/F34/NurseWalk.controller";
    const string NurseModelPath = "Assets/Resources/Models/Nurse_Walk.fbx";

    [MenuItem("Tools/Codex/F34/Nurse: Use Walking.fbx Animation")]
    public static void SwapNurseWalk()
    {
        var outPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "CodexAnimSwap.txt");
        void Log(string s) { File.AppendAllText(outPath, s + "\n"); Debug.Log("[NurseAnimSwap] " + s); }
        File.WriteAllText(outPath, "=== NURSE ANIM SWAP ===\n");

        var importer = AssetImporter.GetAtPath(WalkingPath) as ModelImporter;
        if (importer == null) { Log("ERROR: Walking.fbx not found / not a model at " + WalkingPath); return; }

        // Match the nurse's rig type, and copy her avatar so the Generic clip retargets onto her skeleton.
        importer.animationType = ModelImporterAnimationType.Generic;
        var nurseAvatar = AssetDatabase.LoadAllAssetsAtPath(NurseModelPath).OfType<Avatar>().FirstOrDefault();
        if (nurseAvatar != null)
        {
            importer.sourceAvatar = nurseAvatar;
            Log($"Copied avatar from nurse: '{nurseAvatar.name}'");
        }
        else Log("WARN: no Avatar found on Nurse_Walk.fbx — relying on matching bone paths.");

        // Take the auto-detected clip(s) and force loopTime on, then reimport.
        var clips = importer.defaultClipAnimations;
        Log($"defaultClipAnimations: {clips.Length}");
        for (int i = 0; i < clips.Length; i++)
        {
            clips[i].loopTime = true;
            Log($"  clip[{i}] name='{clips[i].name}' take='{clips[i].takeName}' frames={clips[i].firstFrame}-{clips[i].lastFrame} -> loopTime=true");
        }
        if (clips.Length > 0) importer.clipAnimations = clips;
        importer.SaveAndReimport();

        // Grab the resulting AnimationClip sub-asset.
        var clip = AssetDatabase.LoadAllAssetsAtPath(WalkingPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => c != null && !c.name.StartsWith("__preview"));
        if (clip == null) { Log("ERROR: no AnimationClip imported from Walking.fbx"); return; }
        Log($"Using clip '{clip.name}' length={clip.length:F2}s loop={clip.isLooping}");

        // Point the nurse controller's "Walk" state at it.
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(NurseCtrlPath);
        if (ac == null) { Log("ERROR: controller not found at " + NurseCtrlPath); return; }

        int rewired = 0;
        foreach (var layer in ac.layers)
            foreach (var cs in layer.stateMachine.states)
                if (cs.state.name == "Walk" || cs.state == layer.stateMachine.defaultState)
                {
                    cs.state.motion = clip;
                    rewired++;
                    Log($"Rewired state '{cs.state.name}' -> clip '{clip.name}'");
                }

        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Log(rewired > 0 ? $"DONE — rewired {rewired} state(s). Press Play to test." : "ERROR: no 'Walk' state found to rewire.");
    }

    const string NursePrefabPath = "Assets/Prefabs/F34/HorrorNurse.prefab";

    // Fix for "she just slides": convert BOTH the nurse model and the walk clip to Humanoid so
    // the animation retargets via the muscle system (ignores bone-name/hierarchy mismatches),
    // then assign her generated Avatar to the Animator (required for humanoid retargeting).
    [MenuItem("Tools/Codex/F34/Nurse: Humanoid Retarget Walk (fix sliding)")]
    public static void HumanoidRetarget()
    {
        var outPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "CodexAnimSwap.txt");
        void Log(string s) { File.AppendAllText(outPath, s + "\n"); Debug.Log("[NurseAnimSwap] " + s); }
        File.WriteAllText(outPath, "=== NURSE HUMANOID RETARGET ===\n");

        // 1) Nurse model -> Humanoid, auto-create avatar from its own Mixamo skeleton.
        var nurseImp = AssetImporter.GetAtPath(NurseModelPath) as ModelImporter;
        if (nurseImp == null) { Log("ERROR: nurse model not found at " + NurseModelPath); return; }
        nurseImp.animationType = ModelImporterAnimationType.Human;
        nurseImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        nurseImp.SaveAndReimport();

        var nurseAvatar = AssetDatabase.LoadAllAssetsAtPath(NurseModelPath).OfType<Avatar>().FirstOrDefault();
        if (nurseAvatar == null) { Log("ERROR: nurse avatar was not created — rig may not auto-map to Humanoid."); return; }
        Log($"Nurse avatar '{nurseAvatar.name}' valid={nurseAvatar.isValid} human={nurseAvatar.isHuman}");

        // 2) Walking.fbx -> Humanoid (its own avatar), loop the clip.
        var walkImp = AssetImporter.GetAtPath(WalkingPath) as ModelImporter;
        if (walkImp == null) { Log("ERROR: Walking.fbx not found at " + WalkingPath); return; }
        walkImp.animationType = ModelImporterAnimationType.Human;
        walkImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        var clips = walkImp.defaultClipAnimations;
        for (int i = 0; i < clips.Length; i++) clips[i].loopTime = true;
        if (clips.Length > 0) walkImp.clipAnimations = clips;
        walkImp.SaveAndReimport();

        var clip = AssetDatabase.LoadAllAssetsAtPath(WalkingPath)
            .OfType<AnimationClip>().FirstOrDefault(c => c != null && !c.name.StartsWith("__preview"));
        if (clip == null) { Log("ERROR: no AnimationClip from Walking.fbx"); return; }
        Log($"Walk clip '{clip.name}' len={clip.length:F2}s loop={clip.isLooping} human={clip.isHumanMotion}");

        // 3) Point the controller's Walk state at the humanoid clip.
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(NurseCtrlPath);
        if (ac == null) { Log("ERROR: controller missing at " + NurseCtrlPath); return; }
        foreach (var layer in ac.layers)
            foreach (var cs in layer.stateMachine.states)
                if (cs.state.name == "Walk" || cs.state == layer.stateMachine.defaultState)
                    cs.state.motion = clip;
        EditorUtility.SetDirty(ac);

        // 4) Assign the nurse avatar to the Animator — required, or humanoid clips won't retarget.
        int animsFixed = 0;
        var prefabRoot = PrefabUtility.LoadPrefabContents(NursePrefabPath);
        if (prefabRoot != null)
        {
            foreach (var an in prefabRoot.GetComponentsInChildren<Animator>(true))
            {
                an.avatar = nurseAvatar;
                if (an.runtimeAnimatorController == null) an.runtimeAnimatorController = ac;
                animsFixed++;
            }
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, NursePrefabPath);
            PrefabUtility.UnloadPrefabContents(prefabRoot);
            Log($"Prefab: set avatar on {animsFixed} Animator(s).");
        }
        else Log("WARN: could not load nurse prefab to set avatar.");

        // Also fix the live scene instance(s) so you don't have to re-place anything.
        int sceneFixed = 0;
        foreach (var go in Object.FindObjectsByType<CodexNurseGhost>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (var an in go.GetComponentsInChildren<Animator>(true))
            {
                an.avatar = nurseAvatar;
                if (an.runtimeAnimatorController == null) an.runtimeAnimatorController = ac;
                EditorUtility.SetDirty(an);
                sceneFixed++;
            }
        if (sceneFixed > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.Refresh();
        Log($"DONE — scene Animators fixed={sceneFixed}. Press Play; her legs should drive now.");
    }
}
