using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns and paces haunt events across all 4 floors.
/// Follows quiet → build → peak → cooldown rhythm.
/// Events are spread across the floor's rooms and hallways.
/// </summary>
[DisallowMultipleComponent]
public class CodexHauntDirector : MonoBehaviour
{
    [Header("Pacing")]
    [SerializeField] private float quietPhaseDuration = 12f;
    [SerializeField] private float buildPhaseDuration = 20f;
    [SerializeField] private float peakPhaseDuration = 12f;
    [SerializeField] private float cooldownPhaseDuration = 15f;

    [Header("Spawn")]
    [SerializeField] private float eventSpreadRadius = 12f;

    public static CodexHauntDirector Instance { get; private set; }

    private enum Phase { Quiet, Build, Peak, Cooldown }
    private Phase currentPhase = Phase.Quiet;
    private float phaseTimer;
    private float eventCooldown;
    private bool spawned;

    // 5 visual photographable evidence per floor (20 total)
    // ALL are decal textures projected onto walls/floors — permanent until photographed
    private static readonly CodexHauntEvent.EventType[][] FloorEvents = new[]
    {
        // Floor 1 — subtle, first signs of horror
        new[] {
            CodexHauntEvent.EventType.F1_GetOut,          // "GET OUT" blood text on wall
            CodexHauntEvent.EventType.F1_Handprint,       // Single bloody handprint on wall
            CodexHauntEvent.EventType.F1_ScratchMarks,    // Scratch marks on wall
            CodexHauntEvent.EventType.F1_BloodSplatter,   // Blood splatter on floor
            CodexHauntEvent.EventType.F1_DriedStain        // Dried blood stain on floor
        },
        // Floor 2 — something happened to a child here
        new[] {
            CodexHauntEvent.EventType.F2_HelpMe,          // "HELP ME" blood text on wall
            CodexHauntEvent.EventType.F2_ChildHandprint,  // Child handprint on wall
            CodexHauntEvent.EventType.F2_GhostFootprints, // Ghost footprints on floor
            CodexHauntEvent.EventType.F2_TallyMarks,      // Tally marks counting days
            CodexHauntEvent.EventType.F2_FootprintTrail    // Bloody footprint trail
        },
        // Floor 3 — ritualistic, violent
        new[] {
            CodexHauntEvent.EventType.F3_DontLookBack,    // "DON'T LOOK BACK" on wall
            CodexHauntEvent.EventType.F3_DragTrail,       // Blood drag trail on floor
            CodexHauntEvent.EventType.F3_Pentagram,       // Pentagram on floor
            CodexHauntEvent.EventType.F3_BloodDrips,      // Blood drips on wall
            CodexHauntEvent.EventType.F3_EyeSymbol         // Eye symbol on wall
        },
        // Floor 4 — it knows you're here
        new[] {
            CodexHauntEvent.EventType.F4_ItSeesYou,       // "IT SEES YOU" on wall
            CodexHauntEvent.EventType.F4_HandprintsMulti,  // Chaotic multiple handprints
            CodexHauntEvent.EventType.F4_BloodPool,        // Blood pool on floor
            CodexHauntEvent.EventType.F4_CrossSymbol,      // Cross scratched on wall
            CodexHauntEvent.EventType.F4_DragHandprint     // Drag trail on floor
        }
    };

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void Start()
    {
        phaseTimer = quietPhaseDuration;

        // Only spawn evidence at runtime if none exist in the scene already
        // (editor tool Tools > Evidence > Spawn All places them under EVIDENCE_ROOT)
        var existing = FindObjectsOfType<CodexPhotoTarget>(true);
        if (existing != null && existing.Length > 0)
            Debug.Log($"[HauntDirector] {existing.Length} evidence pieces already in scene — skipping runtime spawn.");
        else
            SpawnAllEvents();
    }

    private void Update()
    {
        phaseTimer -= Time.deltaTime;
        if (eventCooldown > 0f) eventCooldown -= Time.deltaTime;

        if (phaseTimer <= 0f)
            AdvancePhase();
    }

    private void AdvancePhase()
    {
        currentPhase = currentPhase switch
        {
            Phase.Quiet => Phase.Build,
            Phase.Build => Phase.Peak,
            Phase.Peak => Phase.Cooldown,
            _ => Phase.Quiet
        };

        phaseTimer = currentPhase switch
        {
            Phase.Quiet => quietPhaseDuration,
            Phase.Build => buildPhaseDuration,
            Phase.Peak => peakPhaseDuration,
            Phase.Cooldown => cooldownPhaseDuration,
            _ => quietPhaseDuration
        };
    }

    public bool CanTriggerEvent()
    {
        // Always allow — no waiting, no phases, no cooldown.
        // Walk near it = it triggers immediately.
        return true;
    }

    private void SpawnAllEvents()
    {
        if (spawned) return;
        spawned = true;

        int totalSpawned = 0;

        for (int floor = 1; floor <= 4; floor++)
        {
            int idx = floor - 1;
            if (idx >= FloorEvents.Length) continue;

            var events = FloorEvents[idx];

            // Get all possible spawn positions on this floor
            var spawnPoints = FindSpawnPositionsOnFloor(floor, events.Length);

            for (int i = 0; i < events.Length; i++)
            {
                string id = $"Haunt_F{floor}_{events[i]}_{i}";
                if (GameObject.Find(id) != null) continue;

                var go = new GameObject(id);
                go.layer = 0;

                // Use distributed spawn points so events are spread across the floor
                Vector3 pos;
                if (i < spawnPoints.Count)
                    pos = spawnPoints[i];
                else
                {
                    Vector3 anchor = GetFloorAnchor(floor);
                    Vector2 offset = Random.insideUnitCircle * eventSpreadRadius;
                    pos = anchor + new Vector3(offset.x, 1.2f, offset.y);
                }

                pos = DropToGround(pos);

                // Force Y into the correct floor range so events don't leak to other floors
                float floorY = GetFloorBaseY(floor);
                pos.y = floorY + 1.0f; // 1m above floor level

                go.transform.position = pos;

                var evt = go.AddComponent<CodexHauntEvent>();
                evt.Configure(events[i], floor, id);
                totalSpawned++;

                Debug.LogWarning($"[HauntDirector] SPAWNED: {id} at ({pos.x:F1}, {pos.y:F1}, {pos.z:F1}) Floor={floor}");
            }
        }

        Debug.Log($"[HauntDirector] Spawned {totalSpawned} haunt events across 4 floors. Check positions above ^");
    }

    /// <summary>
    /// Finds good spawn positions on a floor by looking for room doorways and hallway intersections.
    /// Falls back to random offsets from the elevator anchor if nothing found.
    /// </summary>
    private List<Vector3> FindSpawnPositionsOnFloor(int floor, int count)
    {
        var positions = new List<Vector3>();
        Vector3 anchor = GetFloorAnchor(floor);

        if (anchor == Vector3.zero)
        {
            // Fallback: use Y-based estimation
            float y = floor switch
            {
                1 => -8.5f,
                2 => -5.5f,
                3 => -2.5f,
                4 => 0.5f,
                _ => 0f
            };
            anchor = new Vector3(-20f, y, -3f);
        }

        // Find door rooms on this floor (they indicate rooms the player can explore)
        var allTransforms = Object.FindObjectsOfType<Transform>(true);
        var floorRooms = new List<Vector3>();

        foreach (var t in allTransforms)
        {
            if (t == null || !t.gameObject.scene.IsValid()) continue;
            if (!t.name.StartsWith("P_Module_DoorRoom_", System.StringComparison.OrdinalIgnoreCase)) continue;

            // Check if this room is on the right floor (Y range)
            float roomY = t.position.y;
            bool onFloor = floor switch
            {
                1 => roomY < -7f,
                2 => roomY >= -7f && roomY < -4f,
                3 => roomY >= -4f && roomY < -1f,
                4 => roomY >= -1f,
                _ => false
            };

            if (onFloor)
                floorRooms.Add(t.position + Vector3.up * 1f);
        }

        if (floorRooms.Count > 0)
        {
            // Pick room positions spread out, plus some hallway points
            Shuffle(floorRooms);
            for (int i = 0; i < Mathf.Min(count, floorRooms.Count); i++)
                positions.Add(floorRooms[i]);
        }

        // Fill remaining with hallway positions (offsets from anchor)
        while (positions.Count < count)
        {
            Vector2 r = Random.insideUnitCircle * eventSpreadRadius;
            Vector3 pos = anchor + new Vector3(r.x, 1.2f, r.y);
            positions.Add(pos);
        }

        return positions;
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static float GetFloorBaseY(int floor)
    {
        // Actual floor Y positions based on elevator positions
        return floor switch
        {
            1 => -8.8f,
            2 => -5.9f,
            3 => -3.0f,
            4 => 0.1f,
            _ => 0f
        };
    }

    private static Vector3 GetFloorAnchor(int floor)
    {
        var rigs = Object.FindObjectsOfType<ElevatorFloorRig>(true);
        if (rigs != null)
        {
            foreach (var r in rigs)
            {
                if (r != null && r.FloorNumber == floor)
                {
                    if (r.OutsideSpawn != null) return r.OutsideSpawn.position;
                    return r.transform.position;
                }
            }
        }
        return Vector3.zero;
    }

    private static Vector3 DropToGround(Vector3 pos)
    {
        if (Physics.Raycast(pos + Vector3.up * 4f, Vector3.down, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point + Vector3.up * 0.1f;
        return pos;
    }
}
