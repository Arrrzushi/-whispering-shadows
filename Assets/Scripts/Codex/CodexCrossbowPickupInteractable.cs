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

		var model = crossbowModelRoot != null ? crossbowModelRoot : gameObject;
		controller.GiveCrossbow(model);

		foreach (var col in GetComponentsInChildren<Collider>(true))
			col.enabled = false;

		enabled = false;
	}
}

