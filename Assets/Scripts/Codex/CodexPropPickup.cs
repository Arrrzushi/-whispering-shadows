using UnityEngine;
using WhisperingShadows.Interaction;

/// <summary>
/// World-prop pickup — torch / gun / meat / dropped-camera.
/// Player presses E -> CodexHeldItemSwap.Equip(slot) -> this prop destroys itself.
/// Meat is handled by CodexMeatPickup separately.
/// </summary>
[DisallowMultipleComponent]
public class CodexPropPickup : MonoBehaviour, IInteractable
{
	public enum PickupKind { Torch, Gun, Camera, Meat, Crossbow }

	[Tooltip("What kind of item this prop represents. Drives which slot it equips.")]
	public PickupKind kind = PickupKind.Torch;

	[Tooltip("Optional custom prompt. Leave blank for default per-kind prompt.")]
	[SerializeField] private string customPrompt = "";

	[Tooltip("Seconds after spawn during which this prop ignores Interact() — prevents a freshly dropped prop from being instantly picked back up when the camera is still pointed at the drop spot.")]
	[SerializeField] private float interactGraceAfterSpawn = 0.5f;

	private float spawnedAt;

	private void Awake()
	{
		spawnedAt = Time.time;
	}

	private void OnEnable()
	{
		// Treat re-activation as a fresh spawn so the grace window applies after a drop.
		spawnedAt = Time.time;
	}

	/// <summary>Reset the grace window — called by CodexHeldItemSwap when reviving a dropped prop.</summary>
	public void ResetSpawnedAt()
	{
		spawnedAt = Time.time;
	}

	public string PromptText
	{
		get
		{
			if (!string.IsNullOrEmpty(customPrompt)) return customPrompt;
			switch (kind)
			{
				case PickupKind.Torch:    return "E to pick up Torch";
				case PickupKind.Gun:      return "E to pick up Gun (drops crossbow)";
				case PickupKind.Camera:   return "E to pick up Camera (needs both hands)";
				case PickupKind.Crossbow: return "E to pick up Crossbow (drops gun)";
				case PickupKind.Meat:     return "E to take Meat";
			}
			return "E to pick up";
		}
	}

	public void Interact(GameObject interactor)
	{
		// Grace period — ignore E during the brief window after spawn so a "drop in front of
		// camera + immediate Interact ray hit" can't ping-pong into an infinite swap loop.
		if (Time.time - spawnedAt < interactGraceAfterSpawn) return;

		var swap = CodexHeldItemSwap.Instance;
		switch (kind)
		{
			case PickupKind.Torch:
				// Hand off the SAME world GameObject to the swap system — it stays in the scene
				// (deactivated) and gets re-activated at the drop position later. NO cloning.
				if (swap != null) swap.RememberPickupTemplate(CodexHeldItemSwap.Slot.Torch, gameObject);
				if (swap != null) swap.Equip(CodexHeldItemSwap.Slot.Torch);
				gameObject.SetActive(false);
				break;

			case PickupKind.Gun:
				if (swap != null) swap.RememberPickupTemplate(CodexHeldItemSwap.Slot.Gun, gameObject);
				if (swap != null) swap.Equip(CodexHeldItemSwap.Slot.Gun);
				var gun = (interactor != null ? interactor.GetComponent<CodexGunController>() : null)
				       ?? Object.FindObjectOfType<CodexGunController>();
				if (gun != null) gun.OnGunPickedUp();
				gameObject.SetActive(false);
				break;

			case PickupKind.Camera:
				if (swap != null) swap.RememberPickupTemplate(CodexHeldItemSwap.Slot.Camera, gameObject);
				if (swap != null) swap.Equip(CodexHeldItemSwap.Slot.Camera);
				var camCtrl = (interactor != null ? interactor.GetComponentInChildren<CodexPhotoCameraController>(true) : null)
				           ?? Object.FindObjectOfType<CodexPhotoCameraController>();
				if (camCtrl != null && !camCtrl.HasCamera)
					camCtrl.GiveCamera();
				gameObject.SetActive(false);
				break;

			case PickupKind.Crossbow:
				if (swap != null) swap.RememberPickupTemplate(CodexHeldItemSwap.Slot.Crossbow, gameObject);
				if (swap != null) swap.Equip(CodexHeldItemSwap.Slot.Crossbow);
				var crossbow = (interactor != null ? interactor.GetComponent<CodexCrossbowController>() : null)
				            ?? Object.FindObjectOfType<CodexCrossbowController>();
				if (crossbow != null) crossbow.GiveCrossbow(null); // load ammo; the whole prop deactivates below
				gameObject.SetActive(false);
				break;

			case PickupKind.Meat:
				// Meat is consumed (a count) — it really does go away.
				var meatHolder = (interactor != null ? interactor.GetComponent<CodexMeatHolder>() : null)
				              ?? Object.FindObjectOfType<CodexMeatHolder>();
				if (meatHolder == null && interactor != null)
					meatHolder = interactor.AddComponent<CodexMeatHolder>();
				if (meatHolder != null) meatHolder.AddMeat(1);
				Destroy(gameObject);
				break;
		}
	}
}
