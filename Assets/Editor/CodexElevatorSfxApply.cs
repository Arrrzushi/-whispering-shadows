using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class CodexElevatorSfxApply
{
    [MenuItem("Tools/Codex/Elevator/Apply SFX To lift_model (2)")]
    public static void ApplyToLift2()
    {
        var lift2 = GameObject.Find("lift_model (2)");
        if (lift2 == null)
        {
            Debug.LogWarning("[CodexElevatorSfxApply] Could not find GameObject named 'lift_model (2)'.");
            return;
        }

        // Find the 4 mp3 clips we copied.
        var open = FindClipByNameContains("elevetoropen");
        var ding = FindClipByNameContains("elevetording");
        var press = FindClipByNameContains("elevetorbuttonpress");
        var motor = FindClipByNameContains("motorloop");

        if (open == null || ding == null || press == null || motor == null)
        {
            Debug.LogWarning("[CodexElevatorSfxApply] Missing one or more audio clips. Expected in Assets/Audio/Elevator/.");
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Apply Elevator SFX To Lift 2");
        int group = Undo.GetCurrentGroup();

        var sfx = lift2.GetComponent<ElevatorSfx>();
        if (sfx == null)
            sfx = Undo.AddComponent<ElevatorSfx>(lift2);

        sfx.SetClips(open, open, ding, press, motor);

        // Ensure FloorRig references the sfx.
        var rig = lift2.GetComponent<ElevatorFloorRig>();
        if (rig != null)
            rig.SetSfx(sfx);

        EditorUtility.SetDirty(lift2);
        Undo.CollapseUndoOperations(group);

        Debug.Log("[CodexElevatorSfxApply] Applied elevator sounds to lift_model (2) only.");
    }

    private static AudioClip FindClipByNameContains(string contains)
    {
        var guids = AssetDatabase.FindAssets("t:AudioClip");
        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.Contains("Assets/Audio/Elevator", StringComparison.OrdinalIgnoreCase))
                continue;

            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) continue;
            if (clip.name.IndexOf(contains, StringComparison.OrdinalIgnoreCase) >= 0)
                return clip;
        }

        return null;
    }
}
