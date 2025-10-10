using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace WhisperingShadows.UI
{
	/// <summary>
	/// Automatically creates and sets up the interact prompt UI
	/// Attach to Canvas or run from context menu
	/// </summary>
	public class InteractPromptSetup : MonoBehaviour
	{
		[ContextMenu("Create Interact Prompt UI")]
		public void CreateInteractPrompt()
		{
			Canvas canvas = GetComponent<Canvas>();
			if (canvas == null)
				canvas = FindObjectOfType<Canvas>();
			
			if (canvas == null)
			{
				Debug.LogError("No Canvas found! Create a Canvas first.");
				return;
			}
			
			// Check if already exists
			InteractPromptUI existing = canvas.GetComponentInChildren<InteractPromptUI>();
			if (existing != null)
			{
				Debug.Log("InteractPromptUI already exists!");
				return;
			}
			
			// Create prompt GameObject
			GameObject promptObj = new GameObject("InteractPrompt");
			promptObj.transform.SetParent(canvas.transform, false);
			
			// Add RectTransform
			RectTransform rect = promptObj.AddComponent<RectTransform>();
			rect.anchorMin = new Vector2(0.5f, 0.2f);
			rect.anchorMax = new Vector2(0.5f, 0.2f);
			rect.sizeDelta = new Vector2(400, 50);
			rect.anchoredPosition = Vector2.zero;
			
			// Add CanvasGroup for fade
			CanvasGroup group = promptObj.AddComponent<CanvasGroup>();
			group.alpha = 0f;
			group.blocksRaycasts = false;
			group.interactable = false;
			
			// Add background image
			Image bg = promptObj.AddComponent<Image>();
			bg.color = new Color(0, 0, 0, 0.7f);
			
			// Create text child
			GameObject textObj = new GameObject("Text");
			textObj.transform.SetParent(promptObj.transform, false);
			
			RectTransform textRect = textObj.AddComponent<RectTransform>();
			textRect.anchorMin = Vector2.zero;
			textRect.anchorMax = Vector2.one;
			textRect.sizeDelta = Vector2.zero;
			textRect.anchoredPosition = Vector2.zero;
			
			TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
			text.text = "Press E to Interact";
			text.fontSize = 24;
			text.color = Color.white;
			text.alignment = TextAlignmentOptions.Center;
			
			// Add InteractPromptUI component
			InteractPromptUI promptUI = promptObj.AddComponent<InteractPromptUI>();
			
			// Use reflection to set private fields
			var groupField = typeof(InteractPromptUI).GetField("group", 
				System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
			var labelField = typeof(InteractPromptUI).GetField("label", 
				System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
			
			if (groupField != null)
				groupField.SetValue(promptUI, group);
			if (labelField != null)
				labelField.SetValue(promptUI, text);
			
			Debug.Log("InteractPromptUI created successfully!");
		}
	}
}


