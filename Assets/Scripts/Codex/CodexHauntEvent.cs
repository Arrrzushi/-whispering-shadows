using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A single piece of evidence — a transparent textured quad placed flush
/// against a wall or floor. Always visible from game start.
/// No audio. No lights. Player must discover and photograph it.
/// Uses pre-made material assets from Resources/DecalMaterials/.
/// </summary>
[DisallowMultipleComponent]
public class CodexHauntEvent : MonoBehaviour
{
    public enum EventType
    {
        F1_GetOut, F1_Handprint, F1_ScratchMarks, F1_BloodSplatter, F1_DriedStain,
        F2_HelpMe, F2_ChildHandprint, F2_GhostFootprints, F2_TallyMarks, F2_FootprintTrail,
        F3_DontLookBack, F3_DragTrail, F3_Pentagram, F3_BloodDrips, F3_EyeSymbol,
        F4_ItSeesYou, F4_HandprintsMulti, F4_BloodPool, F4_CrossSymbol, F4_DragHandprint
    }

    [SerializeField] private EventType eventType;
    [SerializeField] private int floorNumber;
    [SerializeField] private string eventId;

    private CodexPhotoTarget photoTarget;

    public int FloorNumber => floorNumber;
    public string EventId => eventId;

    private static readonly Dictionary<EventType, (string tex, bool isFloor)> Config = new()
    {
        { EventType.F1_GetOut,          ("get_out",           false) },
        { EventType.F1_Handprint,       ("handprint_single",  false) },
        { EventType.F1_ScratchMarks,    ("scratch_marks",     false) },
        { EventType.F1_BloodSplatter,   ("blood_splatter",    true)  },
        { EventType.F1_DriedStain,      ("dried_stain",       true)  },
        { EventType.F2_HelpMe,          ("help_me",           false) },
        { EventType.F2_ChildHandprint,  ("handprint_child",   false) },
        { EventType.F2_GhostFootprints, ("footprints_ghost",  true)  },
        { EventType.F2_TallyMarks,      ("tally_marks",       false) },
        { EventType.F2_FootprintTrail,  ("footprints_trail",  true)  },
        { EventType.F3_DontLookBack,    ("dont_look_back",    false) },
        { EventType.F3_DragTrail,       ("drag_trail",        true)  },
        { EventType.F3_Pentagram,       ("pentagram",         true)  },
        { EventType.F3_BloodDrips,      ("blood_drips",       false) },
        { EventType.F3_EyeSymbol,       ("eye_symbol",        false) },
        { EventType.F4_ItSeesYou,       ("it_sees_you",       false) },
        { EventType.F4_HandprintsMulti, ("handprints_multi",  false) },
        { EventType.F4_BloodPool,       ("blood_pool",        true)  },
        { EventType.F4_CrossSymbol,     ("cross_symbol",      false) },
        { EventType.F4_DragHandprint,   ("drag_trail",        true)  },
    };

    public void Configure(EventType type, int floor, string id)
    {
        eventType = type;
        floorNumber = floor;
        eventId = id;
    }

    private void Start()
    {
        if (Config.TryGetValue(eventType, out var cfg))
            SpawnEvidence(cfg.tex, cfg.isFloor);
    }

    private void SpawnEvidence(string textureName, bool isFloor)
    {
        // Load the pre-made material (created by Tools > Setup > Create Decal Materials)
        var mat = Resources.Load<Material>("DecalMaterials/Decal_" + textureName);
        if (mat == null)
        {
            Debug.LogError($"[Evidence] MATERIAL NOT FOUND: DecalMaterials/Decal_{textureName} — run Tools > Setup > Create Decal Materials!");
            return;
        }

        // Create quad as CHILD of this event (so it's easy to find in hierarchy)
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = $"Evidence_{textureName}";
        quad.transform.SetParent(transform, true);
        Destroy(quad.GetComponent<Collider>());

        var r = quad.GetComponent<Renderer>();
        r.material = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        if (isFloor)
        {
            // Flat on floor — raycast down to find exact floor surface
            Vector3 floorPos = transform.position + Vector3.up * 0.5f;
            if (Physics.Raycast(floorPos, Vector3.down, out var floorHit, 3f, ~0, QueryTriggerInteraction.Ignore))
                floorPos = floorHit.point + Vector3.up * 0.001f;
            else
                floorPos = transform.position + Vector3.up * 0.001f;
            quad.transform.position = floorPos;
            quad.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            quad.transform.localScale = new Vector3(0.9f, 0.9f, 1f);
        }
        else
        {
            // Flush against nearest wall
            bool foundWall = FindNearestWall(transform.position, out Vector3 hitPoint, out Vector3 hitNormal);
            if (foundWall)
            {
                // Place FLUSH against wall — 1mm offset to prevent z-fighting
                quad.transform.position = hitPoint + hitNormal * 0.001f;
                quad.transform.rotation = Quaternion.LookRotation(-hitNormal, Vector3.up);
            }
            else
            {
                quad.transform.position = transform.position + Vector3.up * 1.3f;
                quad.transform.rotation = transform.rotation;
            }
            quad.transform.localScale = new Vector3(0.8f, 0.65f, 1f);
        }

        Debug.LogWarning($"[Evidence] {textureName} placed at ({quad.transform.position.x:F1}, {quad.transform.position.y:F1}, {quad.transform.position.z:F1}) isFloor={isFloor} matOK={mat != null}");

        // Collider for photo raycast
        var box = quad.AddComponent<BoxCollider>();
        box.isTrigger = false;
        box.center = Vector3.zero;
        box.size = new Vector3(1f, 1f, 0.05f);

        // Photo target on the quad
        photoTarget = quad.AddComponent<CodexPhotoTarget>();
        photoTarget.Configure(floorNumber, eventId);
    }

    private static bool FindNearestWall(Vector3 pos, out Vector3 hitPoint, out Vector3 hitNormal)
    {
        Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right,
                           new Vector3(1,0,1).normalized, new Vector3(-1,0,1).normalized,
                           new Vector3(1,0,-1).normalized, new Vector3(-1,0,-1).normalized };
        float bestDist = float.MaxValue;
        hitPoint = pos + Vector3.forward * 0.5f;
        hitNormal = -Vector3.forward;
        bool found = false;

        Vector3 origin = pos + Vector3.up * 1.3f;
        foreach (var d in dirs)
        {
            if (Physics.Raycast(origin, d, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    hitPoint = hit.point;
                    hitNormal = hit.normal;
                    found = true;
                }
            }
        }
        return found;
    }
}
