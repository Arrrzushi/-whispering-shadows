using UnityEngine;
using WhisperingShadows.UI;
using WhisperingShadows.Player;

namespace WhisperingShadows
{
	/// <summary>
	/// Quick setup script to create interact UI and connect it to PlayerInteractor
	/// Add this to Canvas and run from context menu
	/// </summary>
	public class QuickSetupInteractUI : MonoBehaviour
	{
		[ContextMenu("Setup Interact UI")]
		public void SetupInteractUI()
		{
			Canvas canvas = GetComponent<Canvas>();
			if (canvas == null)
				canvas = FindObjectOfType<Canvas>();
			
			if (canvas == null)
			{
				Debug.LogError("No Canvas found!");
				return;
			}
			
			// Create interact prompt if it doesn't exist
			InteractPromptUI existingPrompt = canvas.GetComponentInChildren<InteractPromptUI>();
			if (existingPrompt == null)
			{
				InteractPromptSetup setup = canvas.gameObject.AddComponent<InteractPromptSetup>();
				setup.CreateInteractPrompt();
			}
			
			// Find PlayerInteractor and connect prompt
			PlayerInteractor interactor = FindObjectOfType<PlayerInteractor>();
			if (interactor != null)
			{
				InteractPromptUI prompt = canvas.GetComponentInChildren<InteractPromptUI>();
				if (prompt != null)
				{
					// Use reflection to set the promptUI field
					var field = typeof(PlayerInteractor).GetField("promptUI", 
						System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
					if (field != null)
					{
						field.SetValue(interactor, prompt);
						Debug.Log("Connected InteractPromptUI to PlayerInteractor!");
					}
				}
			}
			else
			{
				Debug.LogWarning("PlayerInteractor not found! Make sure Player Camera has PlayerInteractor component.");
			}
		}
	}
}


