using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tracks photo evidence per floor and gates elevator access.
/// Player must capture 5 photos on each floor before traveling to the next.
/// Attaches to the Player object (added by CodexRuntimeSanity).
/// </summary>
[DisallowMultipleComponent]
public class CodexFloorGateSystem : MonoBehaviour
{
    [SerializeField] private int requiredPhotosPerFloor = 5;

    private int[] floorEvidence = new int[5]; // index 0 = floor 1
    private int highestUnlockedFloor = 1; // Start with only floor 1 accessible

    // --- Floor 3/4 sub-objectives (additive, never read by F1/F2 systems) ---
    private bool hasTorch;
    private bool hasGun;
    private int patientsKilled;
    public static event System.Action OnF3CompletedAllPatientsKilled;
    public static event System.Action OnFloor3EvidenceComplete; // all 5 F3 photos captured -> F4 lights + rooms unlock
    public static event System.Action OnGunAcquired;
    private bool f3EvidenceDone;
    public bool HasTorch => hasTorch;
    public bool HasGun => hasGun;
    public int PatientsKilled => patientsKilled;

    // HUD
    private Canvas gateCanvas;
    private Text evidenceText;
    private Text floorUnlockText;
    private float unlockMessageTimer;

    public static CodexFloorGateSystem Instance { get; private set; }

    public int HighestUnlockedFloor => highestUnlockedFloor;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void OnEnable()
    {
        CodexPhotoCameraController.OnPhotoTakenGlobal += OnPhotoTaken;
        CodexPatientNPC.OnPatientKilledGlobal += OnPatientKilled;
        CodexHeldItemSwap.OnSlotChanged += OnSlotChanged;
    }

    private void OnDisable()
    {
        CodexPhotoCameraController.OnPhotoTakenGlobal -= OnPhotoTaken;
        CodexPatientNPC.OnPatientKilledGlobal -= OnPatientKilled;
        CodexHeldItemSwap.OnSlotChanged -= OnSlotChanged;
    }

    private void OnSlotChanged(CodexHeldItemSwap.Slot oldSlot, CodexHeldItemSwap.Slot newSlot)
    {
        if (newSlot == CodexHeldItemSwap.Slot.Torch) hasTorch = true;
        if (newSlot == CodexHeldItemSwap.Slot.Gun && !hasGun)
        {
            hasGun = true;
            OnGunAcquired?.Invoke();
            Debug.Log("[FloorGate] Gun acquired — F4 phase 1 cleared.");
        }
    }

    private void OnPatientKilled(CodexPatientNPC who)
    {
        patientsKilled++;
        Debug.Log($"[FloorGate] Patient killed ({patientsKilled} total).");
        // F3 is cleared when all 5 patients are down.
        if (patientsKilled >= 5)
        {
            OnF3CompletedAllPatientsKilled?.Invoke();
            Debug.Log("[FloorGate] All 5 F3 patients down — F4 transitions to Phase 2.");
        }
    }

    private void Start()
    {
        EnsureHud();
        UpdateHud();
    }

    private void Update()
    {
        if (unlockMessageTimer > 0f)
        {
            unlockMessageTimer -= Time.deltaTime;
            if (unlockMessageTimer <= 0f && floorUnlockText != null)
                floorUnlockText.enabled = false;
        }
    }

    /// <summary>
    /// Called by ElevatorButtonTrigger to check if travel is allowed.
    /// </summary>
    public bool CanTravelToFloor(int targetFloor)
    {
        return targetFloor <= highestUnlockedFloor;
    }

    public void UnlockUpToFloor(int floor)
    {
        if (floor > highestUnlockedFloor)
        {
            highestUnlockedFloor = floor;
            UpdateHud();
            Debug.Log($"[FloorGate] Test unlock: floors 1-{floor} accessible.");
        }
    }

    public int GetEvidenceOnFloor(int floor)
    {
        int idx = floor - 1;
        if (idx < 0 || idx >= floorEvidence.Length) return 0;
        return floorEvidence[idx];
    }

    public int GetCurrentFloor()
    {
        float y = transform.position.y;
        if (y < -7f) return 1;
        if (y < -4f) return 2;
        if (y < -1f) return 3;
        return 4;
    }

    private void OnPhotoTaken(CodexPhotoCameraController controller)
    {
        // Count freshly captured targets by floor
        var targets = FindObjectsOfType<CodexPhotoTarget>(true);
        for (int f = 1; f <= 4; f++)
        {
            int count = 0;
            foreach (var t in targets)
            {
                if (t != null && t.Captured && t.FloorNumber == f)
                    count++;
            }
            int idx = f - 1;
            if (idx < floorEvidence.Length)
                floorEvidence[idx] = count;
        }

        // Floor 3 fully photographed -> Floor 4 leaves pitch-black and its rooms open.
        if (!f3EvidenceDone && floorEvidence[2] >= requiredPhotosPerFloor)
        {
            f3EvidenceDone = true;
            OnFloor3EvidenceComplete?.Invoke();
            Debug.Log("[FloorGate] All 5 Floor-3 evidence captured — Floor 4 lights + rooms unlock.");
        }

        // Check if we unlocked a new floor.
        // SPECIAL CASE: completing Floor 2's evidence unlocks BOTH Floor 3 AND Floor 4 at once
        // (design beat: player sees two lift buttons light up simultaneously — the misdirection
        // to F4 first via the elevator note).
        for (int f = 1; f <= 3; f++)
        {
            int idx = f - 1;
            if (floorEvidence[idx] >= requiredPhotosPerFloor && highestUnlockedFloor <= f)
            {
                int target = (f == 2) ? 4 : f + 1;
                highestUnlockedFloor = target;
                ShowFloorUnlockMessage(target);
                if (f == 2)
                    Debug.Log($"[FloorGate] Floors 3 + 4 UNLOCKED simultaneously! ({floorEvidence[idx]} evidence on floor 2)");
                else
                    Debug.Log($"[FloorGate] Floor {target} UNLOCKED! ({floorEvidence[idx]} evidence on floor {f})");
            }
        }

        UpdateHud();
    }

    private void ShowFloorUnlockMessage(int floor)
    {
        if (floorUnlockText == null) return;
        // Special copy for the F2 -> F3+F4 dual unlock
        floorUnlockText.text = (floor == 4 && highestUnlockedFloor == 4)
            ? "FLOORS 3 + 4 UNLOCKED"
            : $"FLOOR {floor} UNLOCKED";
        floorUnlockText.enabled = true;
        unlockMessageTimer = 3f;
    }

    private void UpdateHud()
    {
        if (evidenceText == null) return;
        int floor = GetCurrentFloor();
        int evidence = GetEvidenceOnFloor(floor);
        evidenceText.text = $"Evidence: {evidence}/{requiredPhotosPerFloor}  |  Floor {floor}";
    }

    private void EnsureHud()
    {
        if (gateCanvas != null) return;

        var go = new GameObject("FloorGateHUD");
        go.transform.SetParent(transform, false);

        gateCanvas = go.AddComponent<Canvas>();
        gateCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        gateCanvas.sortingOrder = 800;

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        go.AddComponent<GraphicRaycaster>();

        // Evidence counter (top-center)
        evidenceText = CreateHudText("EvidenceCount", go.transform,
            new Vector2(0.5f, 1f), new Vector2(0f, -50f), 22, new Color(0.9f, 0.9f, 0.9f, 0.8f));

        // Floor unlock message (center)
        floorUnlockText = CreateHudText("FloorUnlock", go.transform,
            new Vector2(0.5f, 0.65f), Vector2.zero, 36, new Color(0.2f, 1f, 0.3f, 0.95f));
        floorUnlockText.enabled = false;
    }

    private Text CreateHudText(string name, Transform parent, Vector2 anchor, Vector2 offset, int size, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(600f, 60f);
        rt.anchoredPosition = offset;

        var t = go.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
              ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        t.raycastTarget = false;
        return t;
    }
}
