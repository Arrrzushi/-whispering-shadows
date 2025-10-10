using UnityEngine;
using WhisperingShadows.Interaction;
using WhisperingShadows.Systems;
using WhisperingShadows.UI;

namespace WhisperingShadows.Interactables
{
	public class KeyItem : MonoBehaviour, IInteractable
	{
		[SerializeField] private string keyName = "Key";
		[SerializeField] private AudioClip pickupSfx;
		[SerializeField] private GameObject visual;

		public string PromptText => $"Pick up {keyName}";

		public void Interact(GameObject interactor)
		{
			// Try multiple ways to find inventory
			Inventory inventory = null;
			
			// Method 1: From interactor
			if (interactor != null)
			{
				inventory = interactor.GetComponent<Inventory>();
				if (inventory == null)
					inventory = interactor.GetComponentInParent<Inventory>();
			}
			
			// Method 2: From GameManager
			if (inventory == null && GameManager.Instance != null)
			{
				if (GameManager.Instance.player != null)
					inventory = GameManager.Instance.player.GetComponent<Inventory>();
				
				if (inventory == null)
					inventory = GameManager.Instance.playerInventory;
			}
			
			// Method 3: Find player directly
			if (inventory == null)
			{
				GameObject player = GameObject.FindGameObjectWithTag("Player");
				if (player != null)
					inventory = player.GetComponent<Inventory>();
			}
			
			if (inventory == null)
			{
				Debug.LogWarning("Could not find Inventory! Make sure Player has Inventory component.");
				return;
			}

			inventory.AddKey();
			
			// Show message (try both UI versions)
			if (SimpleOnScreenUI.Instance != null)
				SimpleOnScreenUI.Instance.ShowMessage("Collected " + keyName + "!", 2f);
			else if (SimpleOnScreenUI_NoTMP.Instance != null)
				SimpleOnScreenUI_NoTMP.Instance.ShowMessage("Collected " + keyName + "!", 2f);
			
			if (pickupSfx != null)
			{
				AudioSource.PlayClipAtPoint(pickupSfx, transform.position);
			}
			if (GameManager.Instance != null)
			{
				GameManager.Instance.OnKeyCollected();
			}
			if (visual != null) visual.SetActive(false);
			else gameObject.SetActive(false);
		}
	}
}


