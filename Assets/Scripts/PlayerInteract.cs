using UnityEngine;

public class PlayerInteract : MonoBehaviour
{
	[SerializeField] private float interactDistance = 3f;
	[SerializeField] private LayerMask interactMask = ~0;
	[SerializeField] private KeyCode interactKey = KeyCode.E;
	[SerializeField] private Camera playerCamera;
	[SerializeField] private UIController uiController;

	private void Awake()
	{
		if (playerCamera == null)
		{
			playerCamera = GetComponentInChildren<Camera>(true);
		}
	}

	private void Update()
	{
		ShowPromptIfAny();
		if (Input.GetKeyDown(interactKey))
		{
			TryInteract();
		}
	}

	private void ShowPromptIfAny()
	{
		Interactable target = RaycastForInteractable();
		if (uiController == null) return;
		if (target != null) uiController.ShowPrompt(target.PromptText);
		else uiController.HidePrompt();
	}

	private void TryInteract()
	{
		Interactable target = RaycastForInteractable();
		if (target != null)
		{
			target.Interact(gameObject);
		}
	}

	private Interactable RaycastForInteractable()
	{
		if (playerCamera == null) return null;
		Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
		if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, interactMask, QueryTriggerInteraction.Ignore))
		{
			return hit.collider.GetComponentInParent<Interactable>();
		}
		return null;
	}
}



