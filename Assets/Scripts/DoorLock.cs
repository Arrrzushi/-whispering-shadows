using UnityEngine;
using WhisperingShadows.Interaction;
using WhisperingShadows.Systems;

public class DoorLock : MonoBehaviour, IInteractable
{
	[SerializeField] private int requiredKeys = 3;
	[SerializeField] private string code = "371"; // default 3-digit code
	[SerializeField] private Animator doorAnimator;
	[SerializeField] private UIController uiController;
	[SerializeField] private string promptText = "Use Door";

	private bool isOpen;

	public string PromptText => promptText;

	public void Interact(GameObject interactor)
	{
		if (isOpen) return;
		Inventory inv = interactor.GetComponent<Inventory>();
		int have = inv != null ? inv.KeysCollected : 0;
		if (have < requiredKeys)
		{
			uiController?.ShowCenterMessage($"Need {requiredKeys - have} more key(s)");
			return;
		}
		uiController?.ShowCodePanel(code, OnCodeEntered);
	}

	private void OnCodeEntered(string entered)
	{
		if (entered == code)
		{
			OpenDoor();
		}
		else
		{
			uiController?.ShowCenterMessage("Wrong code");
		}
	}

	private void OpenDoor()
	{
		isOpen = true;
		if (doorAnimator != null)
		{
			doorAnimator.SetTrigger("Open");
		}
		else
		{
			// fallback: disable collider to simulate open
			Collider c = GetComponent<Collider>();
			if (c != null) c.enabled = false;
		}
		uiController?.ShowCenterMessage("You escaped!");
		
		if (GameManager.Instance != null)
		{
			GameManager.Instance.OnGameWon();
		}
	}
}



