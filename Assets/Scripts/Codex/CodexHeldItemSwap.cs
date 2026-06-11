using System;
using UnityEngine;
using WhisperingShadows.Interaction;

/// <summary>
/// Floor 3/4 single-hand inventory.
/// The player can hold exactly ONE of: Camera / Torch / Gun.
/// Picking up a new item drops the current one to the world as the SAME MODEL it was picked up as.
/// </summary>
[DisallowMultipleComponent]
public class CodexHeldItemSwap : MonoBehaviour
{
	public enum Slot { None, Camera, Torch, Gun }

	public static CodexHeldItemSwap Instance { get; private set; }
	public static event Action<Slot, Slot> OnSlotChanged;

	[Header("Current state")]
	[SerializeField] private Slot currentSlot = Slot.None;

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

	// REAL WORLD INSTANCES — when the player picks up X, the world prop is DEACTIVATED (not
	// destroyed) and the reference is stored here. On drop we reactivate it and move it to the
	// drop position. NO cloning, NO Instantiate, NO template parented to player — that whole
	// approach was triggering camera-blocking artifacts with FBX models that had complex
	// hierarchies (lights, skinned meshes, transform helpers, etc).
	private GameObject torchWorldInstance;
	private GameObject gunWorldInstance;
	private GameObject cameraWorldInstance;

	public Slot CurrentSlot => currentSlot;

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
		torchCtrl.SetHeld(false);

		gunCtrl = GetComponent<CodexGunController>();
		if (gunCtrl == null) gunCtrl = gameObject.AddComponent<CodexGunController>();
		gunCtrl.SetHeld(false);

		if (cameraCtrl != null && cameraCtrl.HasCamera)
			currentSlot = Slot.Camera;
	}

	/// <summary>
	/// Called by pickup interactables: STORE THE WORLD INSTANCE. We don't clone, we don't
	/// reparent. The picked-up GameObject lives on in the scene, just deactivated, ready to be
	/// re-activated at a new position when the player drops this slot.
	/// </summary>
	public void RememberPickupTemplate(Slot slot, GameObject worldInstance)
	{
		if (worldInstance == null) return;

		switch (slot)
		{
			case Slot.Torch:  torchWorldInstance  = worldInstance; break;
			case Slot.Gun:    gunWorldInstance    = worldInstance; break;
			case Slot.Camera: cameraWorldInstance = worldInstance; break;
		}
	}

	public void Equip(Slot newSlot)
	{
		if (newSlot == currentSlot) return;

		Slot old = currentSlot;
		DropCurrent();

		currentSlot = newSlot;
		ApplySlot();

		OnSlotChanged?.Invoke(old, newSlot);
	}

	/// <summary>
	/// If we never captured the world instance (e.g. camera was auto-given via test spawn),
	/// find any matching world prop of this kind and adopt it.
	/// </summary>
	private void EnsureWorldInstance(Slot slot)
	{
		GameObject existing = slot == Slot.Torch ? torchWorldInstance
			: slot == Slot.Gun ? gunWorldInstance
			: cameraWorldInstance;
		if (existing != null) return;

		CodexPropPickup.PickupKind kind = slot == Slot.Torch ? CodexPropPickup.PickupKind.Torch
			: slot == Slot.Gun ? CodexPropPickup.PickupKind.Gun
			: CodexPropPickup.PickupKind.Camera;

		foreach (var p in FindObjectsOfType<CodexPropPickup>(true))
		{
			if (p == null || p.kind != kind) continue;
			RememberPickupTemplate(slot, p.gameObject);
			return;
		}

		if (slot == Slot.Camera)
		{
			var camPickup = FindObjectOfType<CodexCameraPickupInteractable>(true);
			if (camPickup != null)
				RememberPickupTemplate(slot, camPickup.gameObject);
		}
	}

	private void DropCurrent()
	{
		if (currentSlot == Slot.None) return;

		EnsureWorldInstance(currentSlot);
		Vector3 dropPos = GetDropPosition();

		switch (currentSlot)
		{
			case Slot.Camera:
				ReviveWorldInstance(cameraWorldInstance, dropPos, "DroppedCamera", CodexPropPickup.PickupKind.Camera);
				if (cameraCtrl != null) cameraCtrl.SetStowed(true);
				break;

			case Slot.Torch:
				ReviveWorldInstance(torchWorldInstance, dropPos, "DroppedTorch", CodexPropPickup.PickupKind.Torch);
				if (torchCtrl != null) torchCtrl.SetHeld(false);
				break;

			case Slot.Gun:
				ReviveWorldInstance(gunWorldInstance, dropPos, "DroppedGun", CodexPropPickup.PickupKind.Gun);
				if (gunCtrl != null) gunCtrl.SetHeld(false);
				break;
		}
	}

	/// <summary>
	/// Bring the deactivated world prop back at a new position. NO cloning — same exact GameObject
	/// the player originally picked up, with the same model + same scale.
	/// </summary>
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

		// Make sure the dropped prop is interactable for re-pickup
		var pickup = instance.GetComponent<CodexPropPickup>();
		if (pickup == null) pickup = instance.AddComponent<CodexPropPickup>();
		pickup.kind = kind;
		pickup.enabled = true;

		// Re-stamp spawnedAt so the grace window applies (prevents instant re-pickup)
		pickup.ResetSpawnedAt();

		foreach (var col in instance.GetComponentsInChildren<Collider>(true))
			col.enabled = true;
	}

	private void ApplySlot()
	{
		switch (currentSlot)
		{
			case Slot.Camera:
				if (cameraCtrl != null) cameraCtrl.SetStowed(false);
				if (torchCtrl != null) torchCtrl.SetHeld(false);
				if (gunCtrl != null) gunCtrl.SetHeld(false);
				break;

			case Slot.Torch:
				if (cameraCtrl != null) cameraCtrl.SetStowed(true);
				if (torchCtrl != null) torchCtrl.SetHeld(true);
				if (gunCtrl != null) gunCtrl.SetHeld(false);
				break;

			case Slot.Gun:
				if (cameraCtrl != null) cameraCtrl.SetStowed(true);
				if (torchCtrl != null) torchCtrl.SetHeld(false);
				if (gunCtrl != null) gunCtrl.SetHeld(true);
				break;

			case Slot.None:
				if (cameraCtrl != null) cameraCtrl.SetStowed(true);
				if (torchCtrl != null) torchCtrl.SetHeld(false);
				if (gunCtrl != null) gunCtrl.SetHeld(false);
				break;
		}
	}

	/// <summary>
	/// Drop the item AT THE PLAYER'S FEET, offset forward horizontally — never inside the camera frustum.
	/// We use a horizontal forward (Y-zeroed) so looking up/down doesn't put the drop in the floor or ceiling.
	/// Raycast forward to avoid wall clipping, then down to find the floor.
	/// </summary>
	private Vector3 GetDropPosition()
	{
		var cam = Camera.main;
		Vector3 forward = cam != null ? cam.transform.forward : transform.forward;
		forward.y = 0f;
		if (forward.sqrMagnitude < 0.01f) forward = transform.forward;
		forward.Normalize();

		// Cast from the player's CHEST (not the camera eye) so the drop never lands behind the camera.
		Vector3 castStart = transform.position + Vector3.up * 1.0f;

		float dist = Mathf.Max(dropForwardDistance, 1.4f); // ensure it's well outside the near clip
		if (Physics.Raycast(castStart, forward, out var fwdHit, dist, dropMask, QueryTriggerInteraction.Ignore))
			dist = Mathf.Max(0.6f, fwdHit.distance - 0.3f);

		Vector3 forwardPoint = castStart + forward * dist;

		// Drop straight down from there onto the floor
		if (Physics.Raycast(forwardPoint, Vector3.down, out var floorHit, dropFloorSearch + 2f, dropMask, QueryTriggerInteraction.Ignore))
			return floorHit.point + Vector3.up * 0.05f;

		// Fallback — at player feet, forward
		return forwardPoint + Vector3.down * 0.4f;
	}

}
