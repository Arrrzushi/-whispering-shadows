using System;
using UnityEngine;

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

	// Hidden templates — when the player picks up X in the world, we keep a deactivated
	// clone so we can re-spawn that same mesh later when they drop X. That makes the dropped
	// item LOOK like the one they picked up (the actual camera/gun/torch model), not a primitive.
	private GameObject torchTemplate;
	private GameObject gunTemplate;
	private GameObject cameraTemplate;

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

	/// <summary>Called by pickup interactables: save a deactivated clone of the world prop so we can re-drop it later.</summary>
	public void RememberPickupTemplate(Slot slot, GameObject sourceInScene)
	{
		if (sourceInScene == null) return;

		// Save the local transform so the drop looks right (scale especially — Sketchfab GLBs vary wildly).
		var clone = Instantiate(sourceInScene);
		clone.SetActive(false);
		clone.transform.SetParent(transform, false);
		clone.name = $"_PropTemplate_{slot}";

		// Disable any AI/interactable behaviour on the template so it doesn't tick while parked.
		foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
			if (mb != null) mb.enabled = false;
		foreach (var rb in clone.GetComponentsInChildren<Rigidbody>(true))
			rb.isKinematic = true;
		// Strip any Lights that accidentally tagged along with the model — they belong to the
		// held-item HUD (torch beam), not the world prop.
		foreach (var lt in clone.GetComponentsInChildren<Light>(true))
			Destroy(lt);

		switch (slot)
		{
			case Slot.Torch:  if (torchTemplate != null)  Destroy(torchTemplate);  torchTemplate = clone;  break;
			case Slot.Gun:    if (gunTemplate != null)    Destroy(gunTemplate);    gunTemplate = clone;    break;
			case Slot.Camera: if (cameraTemplate != null) Destroy(cameraTemplate); cameraTemplate = clone; break;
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

	private void DropCurrent()
	{
		if (currentSlot == Slot.None) return;

		Vector3 dropPos = GetDropPosition();

		switch (currentSlot)
		{
			case Slot.Camera:
				SpawnWorldProp(cameraTemplate, cameraWorldPrefab, dropPos, "DroppedCamera", CodexPropPickup.PickupKind.Camera);
				if (cameraCtrl != null) cameraCtrl.SetStowed(true);
				break;

			case Slot.Torch:
				SpawnWorldProp(torchTemplate, torchWorldPrefab, dropPos, "DroppedTorch", CodexPropPickup.PickupKind.Torch);
				if (torchCtrl != null) torchCtrl.SetHeld(false);
				break;

			case Slot.Gun:
				SpawnWorldProp(gunTemplate, gunWorldPrefab, dropPos, "DroppedGun", CodexPropPickup.PickupKind.Gun);
				if (gunCtrl != null) gunCtrl.SetHeld(false);
				break;
		}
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
	/// Drop in front of the camera in eyesight. Raycast forward — if a wall is closer than
	/// dropForwardDistance, drop just before the wall. Then raycast straight down so the item
	/// settles on the actual floor (not floating, not falling through).
	/// </summary>
	private Vector3 GetDropPosition()
	{
		var cam = Camera.main;
		Vector3 forward = cam != null ? cam.transform.forward : transform.forward;
		Vector3 origin  = cam != null ? cam.transform.position : transform.position + Vector3.up * 1.5f;

		// Step 1 — forward raycast to avoid dropping through walls
		float dist = dropForwardDistance;
		if (Physics.Raycast(origin, forward, out var fwdHit, dropForwardDistance, dropMask, QueryTriggerInteraction.Ignore))
			dist = Mathf.Max(0.3f, fwdHit.distance - 0.3f);

		Vector3 forwardPoint = origin + forward * dist;

		// Step 2 — drop the item onto whatever floor is below the forward point
		if (Physics.Raycast(forwardPoint + Vector3.up * 0.1f, Vector3.down, out var floorHit, dropFloorSearch, dropMask, QueryTriggerInteraction.Ignore))
			return floorHit.point + Vector3.up * 0.05f;

		// Fallback — slightly below forward point if no floor was found
		return forwardPoint + Vector3.down * 0.4f;
	}

	private void SpawnWorldProp(GameObject template, GameObject prefabFallback, Vector3 pos, string nameTag, CodexPropPickup.PickupKind kind)
	{
		GameObject go;
		if (template != null)
		{
			go = Instantiate(template, pos, Quaternion.identity);
			go.SetActive(true);
			foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
				if (mb != null) mb.enabled = true;
		}
		else if (prefabFallback != null)
		{
			go = Instantiate(prefabFallback, pos, Quaternion.identity);
		}
		else
		{
			// Last-resort primitive
			go = GameObject.CreatePrimitive(PrimitiveType.Cube);
			go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
			go.transform.position = pos;
			var r = go.GetComponent<Renderer>();
			if (r != null)
			{
				switch (kind)
				{
					case CodexPropPickup.PickupKind.Torch:  r.material.color = new Color(1f, 1f, 0.4f); break;
					case CodexPropPickup.PickupKind.Gun:    r.material.color = new Color(0.4f, 0.4f, 0.4f); break;
					case CodexPropPickup.PickupKind.Camera: r.material.color = new Color(0.15f, 0.15f, 0.15f); break;
				}
			}
		}

		go.name = nameTag;
		go.transform.position = pos;

		// Make sure the dropped prop is interactable
		var pickup = go.GetComponent<CodexPropPickup>();
		if (pickup == null) pickup = go.AddComponent<CodexPropPickup>();
		pickup.kind = kind;
		pickup.enabled = true;

		if (go.GetComponent<Collider>() == null)
			go.AddComponent<BoxCollider>();
		foreach (var col in go.GetComponentsInChildren<Collider>(true))
			col.enabled = true;

		// Belt-and-braces: any Light that snuck onto a dropped prop is killed (the bright-light bug).
		foreach (var lt in go.GetComponentsInChildren<Light>(true))
			Destroy(lt);
	}
}
