using System;
using UnityEngine;

/// <summary>
/// Floor 3/4 single-hand inventory.
/// The player can hold exactly ONE of: Camera / Torch / Gun.
/// Picking up a new item drops the current one to the world (physical drops, backtrack model).
/// </summary>
[DisallowMultipleComponent]
public class CodexHeldItemSwap : MonoBehaviour
{
	public enum Slot { None, Camera, Torch, Gun }

	public static CodexHeldItemSwap Instance { get; private set; }
	public static event Action<Slot, Slot> OnSlotChanged; // (oldSlot, newSlot)

	[Header("Current state")]
	[SerializeField] private Slot currentSlot = Slot.None;

	[Header("World-prop prefabs (dropped when swapped)")]
	[Tooltip("If left null, the dropper will instantiate a primitive placeholder at the drop position.")]
	[SerializeField] private GameObject torchWorldPrefab;
	[SerializeField] private GameObject gunWorldPrefab;
	[SerializeField] private GameObject cameraWorldPrefab;

	[Header("Drop tuning")]
	[SerializeField] private float dropForwardDistance = 1.2f;
	[SerializeField] private float dropDownOffset = 0.4f;

	private CodexPhotoCameraController cameraCtrl;
	private CodexTorchController torchCtrl;
	private CodexGunController gunCtrl;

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

		// If the player already had the camera from F1/F2, sync the slot.
		if (cameraCtrl != null && cameraCtrl.HasCamera)
			currentSlot = Slot.Camera;
	}

	/// <summary>Pickup point of view: drop whatever is currently held, then hold the new item.</summary>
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
				SpawnWorldProp(cameraWorldPrefab, dropPos, "DroppedCamera", CodexPropPickup.PickupKind.Camera);
				if (cameraCtrl != null) cameraCtrl.SetStowed(true);
				break;

			case Slot.Torch:
				SpawnWorldProp(torchWorldPrefab, dropPos, "DroppedTorch", CodexPropPickup.PickupKind.Torch);
				if (torchCtrl != null) torchCtrl.SetHeld(false);
				break;

			case Slot.Gun:
				SpawnWorldProp(gunWorldPrefab, dropPos, "DroppedGun", CodexPropPickup.PickupKind.Gun);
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

	private Vector3 GetDropPosition()
	{
		var cam = Camera.main;
		Vector3 forward = cam != null ? cam.transform.forward : transform.forward;
		Vector3 origin = cam != null ? cam.transform.position : transform.position + Vector3.up;
		Vector3 pos = origin + forward * dropForwardDistance + Vector3.down * dropDownOffset;
		return pos;
	}

	private void SpawnWorldProp(GameObject prefab, Vector3 pos, string nameTag, CodexPropPickup.PickupKind kind)
	{
		GameObject go;
		if (prefab != null)
		{
			go = Instantiate(prefab, pos, Quaternion.identity);
		}
		else
		{
			// Placeholder primitive — small colored cube so the user can see + pick up
			go = GameObject.CreatePrimitive(PrimitiveType.Cube);
			go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
			go.transform.position = pos;
			var r = go.GetComponent<Renderer>();
			if (r != null)
			{
				switch (kind)
				{
					case CodexPropPickup.PickupKind.Torch: r.material.color = new Color(1f, 1f, 0.4f); break;
					case CodexPropPickup.PickupKind.Gun: r.material.color = new Color(0.4f, 0.4f, 0.4f); break;
					case CodexPropPickup.PickupKind.Camera: r.material.color = new Color(0.15f, 0.15f, 0.15f); break;
				}
			}
		}
		go.name = nameTag;

		var pickup = go.GetComponent<CodexPropPickup>();
		if (pickup == null) pickup = go.AddComponent<CodexPropPickup>();
		pickup.kind = kind;

		// Ensure it has a collider for interact
		if (go.GetComponent<Collider>() == null)
			go.AddComponent<BoxCollider>();
	}
}
