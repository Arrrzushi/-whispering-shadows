using System;
using UnityEngine;
using WhisperingShadows.Interaction;

/// <summary>
/// Two-hand inventory.
///   • CAMERA uses BOTH hands — picking it up drops the torch AND the gun.
///   • TORCH and GUN use ONE hand each — so you can carry torch + gun at the same time.
/// Picking up an item that needs a free hand drops only what it has to. Dropped items revive as the
/// SAME world prop they were picked up as (re-pickable). Discard() lets the UI drop a single item.
/// </summary>
[DisallowMultipleComponent]
public class CodexHeldItemSwap : MonoBehaviour
{
	public enum Slot { None, Camera, Torch, Gun, Crossbow }

	public static CodexHeldItemSwap Instance { get; private set; }

	/// <summary>Fired only when an item is ACQUIRED (equipped). (previousRepresentative, equippedSlot).
	/// Kept for CodexFloorGateSystem which latches hasTorch/hasGun off the equipped slot.</summary>
	public static event Action<Slot, Slot> OnSlotChanged;

	/// <summary>Fired after ANY change to what's in hand (equip OR discard). For HUD refresh.</summary>
	public static event Action OnHandsChanged;

	[Header("World-prop fallback prefabs")]
	[Tooltip("Optional defaults — used ONLY if the player drops a slot they never picked up at runtime (no template captured).")]
	[SerializeField] private GameObject torchWorldPrefab;
	[SerializeField] private GameObject gunWorldPrefab;
	[SerializeField] private GameObject cameraWorldPrefab;

	[Header("Drop placement")]
	[Tooltip("How far in front of the camera the dropped item appears, max. We raycast forward — if a wall is closer, we drop just before it.")]
	[SerializeField] private float dropForwardDistance = 1.0f;
	[Tooltip("How far we cast down from the forward point to find a floor to settle on.")]
	[SerializeField] private float dropFloorSearch = 3f;
	[Tooltip("Layer mask used for the drop raycasts (avoids the player capsule).")]
	[SerializeField] private LayerMask dropMask = ~0;

	private CodexPhotoCameraController cameraCtrl;
	private CodexTorchController torchCtrl;
	private CodexGunController gunCtrl;
	private CodexCrossbowController crossbowCtrl;

	// REAL WORLD INSTANCES — when the player picks up X, the world prop is DEACTIVATED (not destroyed)
	// and stored here. On drop we reactivate it at the drop position. NO cloning, NO Instantiate.
	private GameObject torchWorldInstance;
	private GameObject gunWorldInstance;
	private GameObject cameraWorldInstance;
	private GameObject crossbowWorldInstance;

	// What's currently in hand. Rules: camera uses BOTH hands (exclusive). Torch uses one hand. Gun and
	// crossbow each use the one WEAPON hand and are mutually exclusive (only one weapon at a time).
	private bool holdingCamera, holdingTorch, holdingGun, holdingCrossbow;

	public bool HoldingCamera => holdingCamera;
	public bool HoldingTorch => holdingTorch;
	public bool HoldingGun => holdingGun;
	public bool HoldingCrossbow => holdingCrossbow;
	public bool HandsEmpty => !holdingCamera && !holdingTorch && !holdingGun && !holdingCrossbow;

	/// <summary>Backwards-compatible "primary" slot (camera &gt; gun &gt; crossbow &gt; torch &gt; none).</summary>
	public Slot CurrentSlot => holdingCamera ? Slot.Camera : holdingGun ? Slot.Gun : holdingCrossbow ? Slot.Crossbow : holdingTorch ? Slot.Torch : Slot.None;

	private void Awake()
	{
		if (Instance != null && Instance != this) { Destroy(this); return; }
		Instance = this;
	}

	private void Start()
	{
		cameraCtrl = GetComponent<CodexPhotoCameraController>();

		torchCtrl = GetComponent<CodexTorchController>();
		if (torchCtrl == null) torchCtrl = gameObject.AddComponent<CodexTorchController>();

		gunCtrl = GetComponent<CodexGunController>();
		if (gunCtrl == null) gunCtrl = gameObject.AddComponent<CodexGunController>();

		crossbowCtrl = GetComponent<CodexCrossbowController>();
		if (crossbowCtrl == null) crossbowCtrl = gameObject.AddComponent<CodexCrossbowController>();

		// The Floor-1 camera pickup gives the camera directly (not via Equip), so sync that here.
		holdingCamera = cameraCtrl != null && cameraCtrl.HasCamera;
		holdingTorch = false;
		holdingGun = false;
		holdingCrossbow = false;

		ApplyState();
		OnHandsChanged?.Invoke();
	}

	/// <summary>Called by pickup interactables BEFORE Equip — stores the world instance for later drop.</summary>
	public void RememberPickupTemplate(Slot slot, GameObject worldInstance)
	{
		if (worldInstance == null) return;
		switch (slot)
		{
			case Slot.Torch:    torchWorldInstance    = worldInstance; break;
			case Slot.Gun:      gunWorldInstance      = worldInstance; break;
			case Slot.Camera:   cameraWorldInstance   = worldInstance; break;
			case Slot.Crossbow: crossbowWorldInstance = worldInstance; break;
		}
	}

	/// <summary>
	/// Pick up / equip an item, applying the hand rules:
	///   Camera → frees BOTH hands (drops torch + whatever weapon).
	///   Torch  → frees its one hand (drops camera). Keeps the weapon.
	///   Gun / Crossbow → the ONE weapon hand: drops camera AND the other weapon (only one weapon at a time).
	///                    Keeps the torch.
	/// </summary>
	public void Equip(Slot newSlot)
	{
		Slot prev = CurrentSlot;

		switch (newSlot)
		{
			case Slot.Camera:
				if (holdingCamera) return;
				if (holdingTorch)    DropWorldProp(Slot.Torch);
				if (holdingGun)      DropWorldProp(Slot.Gun);
				if (holdingCrossbow) DropWorldProp(Slot.Crossbow);
				holdingTorch = false; holdingGun = false; holdingCrossbow = false;
				holdingCamera = true;
				break;

			case Slot.Torch:
				if (holdingTorch) return;
				if (holdingCamera) { DropWorldProp(Slot.Camera); holdingCamera = false; }
				holdingTorch = true;
				break;

			case Slot.Gun:
				if (holdingGun) return;
				if (holdingCamera) { DropWorldProp(Slot.Camera); holdingCamera = false; }
				if (holdingCrossbow) { DropWorldProp(Slot.Crossbow); holdingCrossbow = false; } // only one weapon
				holdingGun = true;
				break;

			case Slot.Crossbow:
				if (holdingCrossbow) return;
				if (holdingCamera) { DropWorldProp(Slot.Camera); holdingCamera = false; }
				if (holdingGun) { DropWorldProp(Slot.Gun); holdingGun = false; } // only one weapon
				holdingCrossbow = true;
				break;

			default:
				return;
		}

		ApplyState();
		OnSlotChanged?.Invoke(prev, newSlot);
		OnHandsChanged?.Invoke();
	}

	/// <summary>Drop a single held item to the world (used by the inventory UI). Other hand is untouched.</summary>
	public void Discard(Slot slot)
	{
		bool changed = false;
		switch (slot)
		{
			case Slot.Camera:   if (holdingCamera)   { DropWorldProp(Slot.Camera);   holdingCamera   = false; changed = true; } break;
			case Slot.Torch:    if (holdingTorch)    { DropWorldProp(Slot.Torch);    holdingTorch    = false; changed = true; } break;
			case Slot.Gun:      if (holdingGun)      { DropWorldProp(Slot.Gun);      holdingGun      = false; changed = true; } break;
			case Slot.Crossbow: if (holdingCrossbow) { DropWorldProp(Slot.Crossbow); holdingCrossbow = false; changed = true; } break;
		}
		if (!changed) return;

		ApplyState();
		OnHandsChanged?.Invoke();
	}

	private void ApplyState()
	{
		if (cameraCtrl != null)
		{
			if (holdingCamera)
				cameraCtrl.SetStowed(false);
			else if (cameraCtrl.HasCamera || cameraCtrl.IsStowed)
				cameraCtrl.SetStowed(true);
			// else: the camera isn't owned yet — leave it alone. Stowing a non-existent camera makes
			// the controller "remember" it had none, which would wipe a freshly picked-up camera on un-stow.
		}
		if (torchCtrl != null)    torchCtrl.SetHeld(holdingTorch);
		if (gunCtrl != null)      gunCtrl.SetHeld(holdingGun);
		if (crossbowCtrl != null) crossbowCtrl.SetHeld(holdingCrossbow);
	}

	// ── world-prop drop machinery (unchanged behaviour) ───────────────────────────────

	private void DropWorldProp(Slot slot)
	{
		EnsureWorldInstance(slot);
		Vector3 dropPos = GetDropPosition();
		switch (slot)
		{
			case Slot.Camera:   ReviveWorldInstance(cameraWorldInstance,   dropPos, "DroppedCamera",   CodexPropPickup.PickupKind.Camera);   break;
			case Slot.Torch:    ReviveWorldInstance(torchWorldInstance,    dropPos, "DroppedTorch",    CodexPropPickup.PickupKind.Torch);    break;
			case Slot.Gun:      ReviveWorldInstance(gunWorldInstance,      dropPos, "DroppedGun",      CodexPropPickup.PickupKind.Gun);      break;
			case Slot.Crossbow: ReviveWorldInstance(crossbowWorldInstance, dropPos, "DroppedCrossbow", CodexPropPickup.PickupKind.Crossbow); break;
		}
	}

	private void EnsureWorldInstance(Slot slot)
	{
		GameObject existing = slot == Slot.Torch ? torchWorldInstance
			: slot == Slot.Gun ? gunWorldInstance
			: slot == Slot.Crossbow ? crossbowWorldInstance
			: cameraWorldInstance;
		if (existing != null) return;

		CodexPropPickup.PickupKind kind = slot == Slot.Torch ? CodexPropPickup.PickupKind.Torch
			: slot == Slot.Gun ? CodexPropPickup.PickupKind.Gun
			: slot == Slot.Crossbow ? CodexPropPickup.PickupKind.Crossbow
			: CodexPropPickup.PickupKind.Camera;

		foreach (var p in FindObjectsOfType<CodexPropPickup>(true))
		{
			if (p == null || p.kind != kind) continue;
			RememberPickupTemplate(slot, p.gameObject);
			return;
		}

		if (slot == Slot.Camera)
		{
			// The camera prop may have been auto-given (test spawn) without ever being picked up, so we
			// have no stored copy. Build a fresh full-size, visible copy from the scene's "camera" model.
			var camPickup = FindObjectOfType<CodexCameraPickupInteractable>(true);
			if (camPickup != null)
			{
				var copy = camPickup.SpawnDropCopy();
				if (copy != null) { RememberPickupTemplate(slot, copy); Debug.Log($"[HeldItemSwap] Built camera drop copy from '{camPickup.name}'."); return; }
			}
			Debug.LogWarning("[HeldItemSwap] No CodexCameraPickupInteractable in scene — cannot build a visible camera to drop.");
		}
		else if (slot == Slot.Crossbow)
		{
			// Crossbow may have been picked up via the legacy CodexCrossbowPickupInteractable without a
			// stored prop — fall back to any such interactable's GameObject so it can still drop.
			var cbPickup = FindObjectOfType<CodexCrossbowPickupInteractable>(true);
			if (cbPickup != null) RememberPickupTemplate(slot, cbPickup.gameObject);
		}
	}

	private void ReviveWorldInstance(GameObject instance, Vector3 pos, string nameTag, CodexPropPickup.PickupKind kind)
	{
		if (instance == null)
		{
			Debug.LogWarning($"[HeldItemSwap] No stored world instance to drop for {kind}. Slot ends empty.");
			return;
		}

		instance.transform.SetParent(null, true);
		instance.transform.position = pos;
		instance.SetActive(true);

		var pickup = instance.GetComponent<CodexPropPickup>();
		if (pickup == null) pickup = instance.AddComponent<CodexPropPickup>();
		pickup.kind = kind;
		pickup.enabled = true;
		pickup.ResetSpawnedAt();

		foreach (var col in instance.GetComponentsInChildren<Collider>(true))
			col.enabled = true;

		// Diagnostic — confirms WHAT actually dropped (renderers / scale), so an "invisible" drop is obvious.
		var rends = instance.GetComponentsInChildren<Renderer>(true);
		int enabledRends = 0; foreach (var r in rends) if (r.enabled) enabledRends++;
		Debug.Log($"[HeldItemSwap] Dropped {nameTag} '{instance.name}' at {pos} active={instance.activeSelf} lossyScale={instance.transform.lossyScale} renderers={rends.Length} (enabled {enabledRends})");
	}

	/// <summary>
	/// Drop AT THE PLAYER'S FEET, offset forward horizontally — never inside the camera frustum and never
	/// through a wall. Raycast forward (stop before any wall), then down to settle on the floor.
	/// </summary>
	private Vector3 GetDropPosition()
	{
		var cam = Camera.main;
		Vector3 forward = cam != null ? cam.transform.forward : transform.forward;
		forward.y = 0f;
		if (forward.sqrMagnitude < 0.01f) forward = transform.forward;
		forward.Normalize();

		Vector3 castStart = transform.position + Vector3.up * 1.0f;

		float dist = Mathf.Max(dropForwardDistance, 1.4f);
		if (Physics.Raycast(castStart, forward, out var fwdHit, dist, dropMask, QueryTriggerInteraction.Ignore))
			dist = Mathf.Max(0.6f, fwdHit.distance - 0.3f);

		Vector3 forwardPoint = castStart + forward * dist;

		if (Physics.Raycast(forwardPoint, Vector3.down, out var floorHit, dropFloorSearch + 2f, dropMask, QueryTriggerInteraction.Ignore))
			return floorHit.point + Vector3.up * 0.25f;   // sit clearly on the floor (avoid sinking a center-pivot model)

		return forwardPoint + Vector3.down * 0.4f;
	}
}
