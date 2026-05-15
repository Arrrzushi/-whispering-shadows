using System.Text;
using UnityEditor;
using UnityEngine;

public static class CodexHorrorApartmentDiagnostics
{
    [MenuItem("Tools/Codex/Horror Apartment/Print Player Setup Summary")]
    public static void Print()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== Codex Horror Apartment: Player Setup Summary ===");

        GameObject player = null;
        try { player = GameObject.FindGameObjectWithTag("Player"); } catch { }
        if (player == null)
            player = Object.FindObjectOfType<PlayerController>(true)?.gameObject;

        if (player == null)
        {
            sb.AppendLine("Player: <not found>");
            Debug.Log(sb.ToString());
            return;
        }

        sb.AppendLine($"Player: {GetPath(player.transform)} active={player.activeInHierarchy}");

        var cc = player.GetComponent<CharacterController>();
        sb.AppendLine($"CharacterController: {(cc ? "YES" : "NO")} enabled={(cc ? cc.enabled : false)}");

        var pc = player.GetComponent<PlayerController>();
        sb.AppendLine($"PlayerController: {(pc ? "YES" : "NO")} enabled={(pc ? pc.enabled : false)} moveSpeed={(pc ? pc.moveSpeed : 0f):0.###} cameraTransform={(pc && pc.cameraTransform ? GetPath(pc.cameraTransform) : "<null>")}");

        var spawn = player.GetComponent<CodexSpawnInRoom>();
        sb.AppendLine($"CodexSpawnInRoom: {(spawn ? "YES" : "NO")} enabled={(spawn ? spawn.enabled : false)}");

        var photo = player.GetComponent<CodexPhotoCameraController>();
        sb.AppendLine($"CodexPhotoCameraController: {(photo ? "YES" : "NO")} enabled={(photo ? photo.enabled : false)}");

        var rig = player.GetComponent<CodexPlayerAudioRig>();
        sb.AppendLine($"CodexPlayerAudioRig: {(rig ? "YES" : "NO")} enabled={(rig ? rig.enabled : false)}");

        if (photo != null)
        {
            var so = new SerializedObject(photo);
            var shutter = so.FindProperty("shutterClip")?.objectReferenceValue as AudioClip;
            sb.AppendLine($"  Photo shutterClip: {(shutter ? shutter.name : "<null>")}");
        }

        if (rig != null)
        {
            var so = new SerializedObject(rig);
            sb.AppendLine($"  Audio walkingLoop: {(so.FindProperty("walkingLoop")?.objectReferenceValue as AudioClip)?.name ?? "<null>"}");
            sb.AppendLine($"  Audio breathingLoop: {(so.FindProperty("breathingLoop")?.objectReferenceValue as AudioClip)?.name ?? "<null>"}");
            sb.AppendLine($"  Audio heartbeatLoop: {(so.FindProperty("heartbeatLoop")?.objectReferenceValue as AudioClip)?.name ?? "<null>"}");
            sb.AppendLine($"  Audio backgroundLoop: {(so.FindProperty("backgroundLoop")?.objectReferenceValue as AudioClip)?.name ?? "<null>"}");
        }

        var cam = player.GetComponentInChildren<Camera>(true);
        sb.AppendLine($"First Camera in Player children: {(cam ? GetPath(cam.transform) : "<none>")} enabled={(cam ? cam.enabled : false)} tag={(cam ? cam.tag : "<none>")}");

        var listeners = player.GetComponentsInChildren<AudioListener>(true);
        sb.AppendLine($"AudioListeners under Player: {listeners.Length}");
        foreach (var l in listeners)
            sb.AppendLine($"- {GetPath(l.transform)} enabled={l.enabled} active={l.gameObject.activeInHierarchy}");

        Debug.Log(sb.ToString());
    }

    private static string GetPath(Transform t)
    {
        if (t == null) return "<null>";
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }
}

