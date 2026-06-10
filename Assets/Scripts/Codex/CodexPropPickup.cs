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
	public enum PickupKind { Torch, Gun, Camera, Meat }

	[Tooltip("What kind of item this prop represents. Drives which slot it equips.")]
	public PickupKind kind = PickupKind.Torch;

	[Tooltip("Optional custom prompt. Leave blank for default per-kind prompt.")]
	[SerializeField] private string customPrompt = "";

	public string PromptText
	{
		get
		{
			if (!string.IsNullOrEmpty(customPrompt)) return customPrompt;
			switch (kind)
			{
				case PickupKind.Torch:  return "E to pick up Torch (drops current item)";
				case PickupKind.Gun:    return "E to pick up Gun (drops current item)";
				case PickupKind.Camera: return "E to pick up Camera (drops current item)";
				case PickupKind.Meat:   return "E to take Meat";
			}
			return "E to pick up";
		}
	}

	public void Interact(GameObject interactor)
	{
		var swap = CodexHeldItemSwap.Instance;
		switch (kind)
		{
			case PickupKind.Torch:
				// Save THIS world prop as the template — so when the player drops the torch later
				// it spawns the same model (not a primitive cube).
				if (swap != null) swap.RememberPickupTemplate(CodexHeldItemSwap.Slot.Torch, gameObject);
				if (swap != null) swap.Equip(CodexHeldItemSwap.Slot.Torch);
				Destroy(gameObject);
				break;

			case PickupKind.Gun:
				if (swap != null) swap.RememberPickupTemplate(CodexHeldItemSwap.Slot.Gun, gameObject);
				if (swap != null) swap.Equip(CodexHeldItemSwap.Slot.Gun);
				var gun = (interactor != null ? interactor.GetComponent<CodexGunController>() : null)
				       ?? Object.FindObjectOfType<CodexGunController>();
				if (gun != null) gun.OnGunPickedUp();
				Destroy(gameObject);
				break;

			case PickupKind.Camera:
				if (swap != null) swap.RememberPickupTemplate(CodexHeldItemSwap.Slot.Camera, gameObject);
				if (swap != null) swap.Equip(CodexHeldItemSwap.Slot.Camera);
				Destroy(gameObject);
				break;

			case PickupKind.Meat:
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
