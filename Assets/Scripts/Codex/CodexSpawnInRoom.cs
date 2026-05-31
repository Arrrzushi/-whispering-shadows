using System.Collections;
using UnityEngine;

[DefaultExecutionOrder(-1000)]
[DisallowMultipleComponent]
public class CodexSpawnInRoom : MonoBehaviour
{
    [SerializeField] private string roomName = "P_Module_DoorRoom_01 (6)";
    [SerializeField] private float yOffset = 1.2f;
    [SerializeField] private bool onlyOnce = true;

    [Header("Testing — set to 0 to use roomName, or 1-4 to spawn at that floor's elevator")]
    [SerializeField] private int testFloor = 0;

    private static readonly float[] floorY = { 0f, -8.82f, -5.94f, -3.01f, 0.06f };

    private static bool spawned;

    private void Start()
    {
        if (onlyOnce && spawned) return;

        if (testFloor >= 1 && testFloor <= 4)
        {
            var room = GameObject.Find(roomName);
            Vector3 pos;
            if (room != null)
            {
                pos = ComputeSpawnPosition(room);
                pos.y = floorY[testFloor] + yOffset;
            }
            else
            {
                pos = new Vector3(transform.position.x, floorY[testFloor] + yOffset, transform.position.z);
            }
            TeleportTo(pos);
            spawned = true;

            // Auto-give camera on test floors so you can test immediately
            var cam = GetComponent<CodexPhotoCameraController>();
            if (cam != null && !cam.HasCamera)
                cam.GiveCamera();

            // Unlock all floors up to testFloor so evidence counter works
            StartCoroutine(UnlockTestFloors(testFloor));

            Debug.Log($"[CodexSpawnInRoom] Test spawn on Floor {testFloor} at {pos} (camera given, floors unlocked)");
            return;
        }

        var target = GameObject.Find(roomName);
        if (target == null)
        {
            Debug.LogWarning($"[CodexSpawnInRoom] Could not find room '{roomName}'.");
            return;
        }

        var spawnPos = ComputeSpawnPosition(target);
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

    private IEnumerator UnlockTestFloors(int upToFloor)
    {
        yield return null;
        yield return null;

        var gate = CodexFloorGateSystem.Instance;
        if (gate == null)
            gate = FindObjectOfType<CodexFloorGateSystem>(true);
        if (gate == null)
        {
            Debug.LogWarning("[CodexSpawnInRoom] No FloorGateSystem found — can't unlock test floors.");
            yield break;
        }

        gate.UnlockUpToFloor(upToFloor);
        Debug.Log($"[CodexSpawnInRoom] Test mode: unlocked floors 1-{upToFloor}");
    }
}
