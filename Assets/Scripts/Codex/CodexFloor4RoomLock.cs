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
		// Rooms unlock when all Floor-3 evidence is collected (per design doc).
		CodexFloorGateSystem.OnFloor3EvidenceComplete += HandleF3Cleared;
		CodexFloorGateSystem.OnF3CompletedAllPatientsKilled += HandleF3Cleared; // harmless secondary trigger
	}

	private void OnDisable()
	{
		CodexFloorGateSystem.OnFloor3EvidenceComplete -= HandleF3Cleared;
		CodexFloorGateSystem.OnF3CompletedAllPatientsKilled -= HandleF3Cleared;
	}

	private void HandleF3Cleared()
	{
		ApplyPhase(Phase.Phase2Unlocked);
	}

	[Header("Safety")]
	[Tooltip("Master switch — uncheck to disable F4 room locking entirely.")]
	[SerializeField] private bool enableLock = true;

	[Tooltip("Only lock F4 doors once the player has actually been on F4 at least once. Prevents touching anything before then.")]
	[SerializeField] private bool waitForPlayerToReachF4 = true;

	private bool hasIndexed;
	private bool hasLockedOnce;
	private bool playerHasReachedF4;
	private Transform player;

	private void Start()
	{
		// Defer indexing until player actually reaches F4 — see Update().
		// This prevents locking F4 doors at scene-load (which could look like nothing changed
		// but was the cause of doors "vanishing" from player interaction tests).
	}

	private void Update()
	{
		if (!enableLock) return;

		if (player == null)
		{
			var p = GameObject.FindGameObjectWithTag("Player");
			if (p != null) player = p.transform;
			return;
		}

		if (!playerHasReachedF4 && player.position.y >= floor4MinY)
			playerHasReachedF4 = true;

		if (waitForPlayerToReachF4 && !playerHasReachedF4) return;

		if (!hasIndexed)
		{
			IndexF4Doors();
			hasIndexed = true;
		}
		if (!hasLockedOnce && currentPhase == Phase.Phase1Locked)
		{
			ApplyPhase(Phase.Phase1Locked);
			hasLockedOnce = true;
		}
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
		// Locked F4 doors must stay SOLID (collider ON) but un-openable with a "Locked" prompt.
		// Previously this disabled the collider, which let the player walk straight THROUGH closed
		// doors with no prompt — exactly the bug being fixed.
		var door = doorGo.GetComponentInParent<WhisperingShadows.Interactables.HingedDoorInteractable>();
		if (door != null)
		{
			door.Locked = locked;
			// Keep the door's colliders enabled so it remains a solid barrier in BOTH states.
			foreach (var col in door.GetComponentsInChildren<Collider>(true))
				col.enabled = true;
			return;
		}

		// No HingedDoorInteractable present: at least keep the door solid (never disable colliders).
		foreach (var col in doorGo.GetComponentsInChildren<Collider>(true))
			col.enabled = true;
	}
}
