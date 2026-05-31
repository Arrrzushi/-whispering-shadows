using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Locks every F4 hinged door EXCEPT the named "gun room" during Phase 1.
/// Unlocks them all in Phase 2 (after F3 cleared).
/// Looks up doors via HingedDoorInteractable (runtime-added by RuntimeSanity).
/// Hooks the door's IsLocked via the Lock()/Unlock() API if present, else falls back to disabling the collider.
/// </summary>
[DisallowMultipleComponent]
public class CodexFloor4RoomLock : MonoBehaviour
{
	public enum Phase { Phase1Locked, Phase2Unlocked }

	[Header("Floor 4 detection")]
	[SerializeField] private float floor4MinY = -1f;

	[Header("Gun room — the ONE room that stays unlocked in Phase 1")]
	[Tooltip("GameObject NAME (or name-substring) of the F4 room that holds the gun.")]
	[SerializeField] private string gunRoomNameContains = "GunRoom";

	[Header("State")]
	[SerializeField] private Phase currentPhase = Phase.Phase1Locked;

	private readonly List<GameObject> lockedDoors = new List<GameObject>();
	private bool indexed;

	public static CodexFloor4RoomLock Instance { get; private set; }

	private void Awake()
	{
		if (Instance != null && Instance != this) { Destroy(this); return; }
		Instance = this;
	}

	private void OnEnable()
	{
		CodexFloorGateSystem.OnF3CompletedAllPatientsKilled += HandleF3Cleared;
	}

	private void OnDisable()
	{
		CodexFloorGateSystem.OnF3CompletedAllPatientsKilled -= HandleF3Cleared;
	}

	private void HandleF3Cleared()
	{
		ApplyPhase(Phase.Phase2Unlocked);
	}

	private void Start()
	{
		IndexF4Doors();
		ApplyPhase(currentPhase);
	}

	[ContextMenu("Apply Phase 1 (locked)")]
	public void ApplyPhase1() => ApplyPhase(Phase.Phase1Locked);

	[ContextMenu("Apply Phase 2 (unlocked)")]
	public void ApplyPhase2() => ApplyPhase(Phase.Phase2Unlocked);

	public void ApplyPhase(Phase p)
	{
		currentPhase = p;
		if (!indexed) IndexF4Doors();

		foreach (var door in lockedDoors)
		{
			if (door == null) continue;
			SetDoorLocked(door, p == Phase.Phase1Locked);
		}

		Debug.Log($"[Floor4RoomLock] Phase = {p}. Doors affected: {lockedDoors.Count}");
	}

	private void IndexF4Doors()
	{
		lockedDoors.Clear();

		var allTs = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		foreach (var t in allTs)
		{
			if (t == null) continue;
			if (t.position.y < floor4MinY) continue;

			string n = t.name;
			bool looksLikeDoor = n.EndsWith("_Hinge", System.StringComparison.OrdinalIgnoreCase)
				|| n.StartsWith("Door", System.StringComparison.OrdinalIgnoreCase);
			if (!looksLikeDoor) continue;

			// Skip if this door is the gun room — find by climbing parents
			if (IsInsideGunRoom(t)) continue;

			lockedDoors.Add(t.gameObject);
		}

		indexed = true;
	}

	private bool IsInsideGunRoom(Transform t)
	{
		if (string.IsNullOrEmpty(gunRoomNameContains)) return false;
		Transform cur = t;
		while (cur != null)
		{
			if (cur.name.IndexOf(gunRoomNameContains, System.StringComparison.OrdinalIgnoreCase) >= 0)
				return true;
			cur = cur.parent;
		}
		return false;
	}

	private void SetDoorLocked(GameObject doorGo, bool locked)
	{
		// Try the project's HingedDoor API by reflection (avoid hard ref so file compiles even if renamed)
		var door = doorGo.GetComponentInParent<WhisperingShadows.Interactables.HingedDoorInteractable>();
		if (door != null)
		{
			var prop = door.GetType().GetProperty("IsLocked");
			if (prop != null && prop.CanWrite)
			{
				prop.SetValue(door, locked);
				return;
			}

			var field = door.GetType().GetField("isLocked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			if (field != null)
			{
				field.SetValue(door, locked);
				return;
			}
		}

		// Fallback — disable the collider so the door cannot be interacted with at all.
		foreach (var col in doorGo.GetComponentsInChildren<Collider>(true))
			col.enabled = !locked;
	}
}
