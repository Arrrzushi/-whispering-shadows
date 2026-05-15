using UnityEngine;

[DefaultExecutionOrder(-1000)]
[DisallowMultipleComponent]
public class CodexSpawnInRoom : MonoBehaviour
{
    [SerializeField] private string roomName = "P_Module_DoorRoom_01 (6)";
    [SerializeField] private float yOffset = 1.2f;
    [SerializeField] private bool onlyOnce = true;

    private static bool spawned;

    private void Start()
    {
        if (onlyOnce && spawned) return;

        var room = GameObject.Find(roomName);
        if (room == null)
        {
            Debug.LogWarning($"[CodexSpawnInRoom] Could not find room '{roomName}'.");
            return;
        }

        var spawnPos = ComputeSpawnPosition(room);
        TeleportTo(spawnPos);

        spawned = true;
    }

    private Vector3 ComputeSpawnPosition(GameObject room)
    {
        var renderers = room.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
            return room.transform.position;

        var bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        return new Vector3(bounds.center.x, bounds.min.y + yOffset, bounds.center.z);
    }

    private void TeleportTo(Vector3 position)
    {
        var cc = GetComponent<CharacterController>();
        if (cc != null)
        {
            bool enabled = cc.enabled;
            cc.enabled = false;
            transform.position = position;
            cc.enabled = enabled;
        }
        else
        {
            transform.position = position;
        }
    }
}

