using UnityEngine;
using WhisperingShadows.Interaction;

[DisallowMultipleComponent]
public class CodexCrossbowPickupInteractable : MonoBehaviour, IInteractable, IInteractableIconProvider
{
	[SerializeField] private string promptText = "Pick up Crossbow";
	[SerializeField] private Sprite promptIcon;
	[SerializeField] private CodexCrossbowController targetController;
	[SerializeField] private GameObject crossbowModelRoot;

	public string PromptText => promptText;
	public Sprite PromptIcon => promptIcon;

	public void Interact(GameObject interactor)
	{
		var controller = targetController;
		if (controller == null && interactor != null)
			controller = interactor.GetComponentInChildren<CodexCrossbowController>(true);

		if (controller == null)
		{
			Debug.LogWarning("[CodexCrossbowPickupInteractable] Missing CodexCrossbowController on player.");
			return;
		}

		// Route through the two-hand inventory so the crossbow obeys the "one weapon at a time" rule
		// (picking it drops the gun) and can be dropped/discarded + re-picked like the other items.
		var swap = CodexHeldItemSwap.Instance;
		if (swap != null) swap.RememberPickupTemplate(CodexHeldItemSwap.Slot.Crossbow, gameObject);
		controller.GiveCrossbow(null);   // load ammo; the whole prop deactivates below (no separate model to hide)
		if (swap != null) swap.Equip(CodexHeldItemSwap.Slot.Crossbow);

		foreach (var col in GetComponentsInChildren<Collider>(true))
			col.enabled = false;

		gameObject.SetActive(false);
		enabled = false;
	}
}

