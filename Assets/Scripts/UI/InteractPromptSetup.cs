using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace WhisperingShadows.UI
{
	/// <summary>
	/// Automatically creates and sets up the interact prompt UI.
	/// Attach to Canvas or run from context menu.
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

			InteractPromptUI existing = canvas.GetComponentInChildren<InteractPromptUI>(true);
			if (existing != null)
			{
				Debug.Log("InteractPromptUI already exists!");
				return;
			}

			GameObject promptObj = new GameObject("InteractPrompt");
			promptObj.transform.SetParent(canvas.transform, false);

			RectTransform rect = promptObj.AddComponent<RectTransform>();
			rect.anchorMin = new Vector2(0.5f, 0.2f);
			rect.anchorMax = new Vector2(0.5f, 0.2f);
			rect.sizeDelta = new Vector2(520, 64);
			rect.anchoredPosition = Vector2.zero;

			CanvasGroup group = promptObj.AddComponent<CanvasGroup>();
			group.alpha = 0f;
			group.blocksRaycasts = false;
			group.interactable = false;

			Image bg = promptObj.AddComponent<Image>();
			bg.color = new Color(0, 0, 0, 0.7f);

			GameObject iconObj = new GameObject("Icon");
			iconObj.transform.SetParent(promptObj.transform, false);
			RectTransform iconRect = iconObj.AddComponent<RectTransform>();
			iconRect.anchorMin = new Vector2(0f, 0.5f);
			iconRect.anchorMax = new Vector2(0f, 0.5f);
			iconRect.pivot = new Vector2(0f, 0.5f);
			iconRect.sizeDelta = new Vector2(44, 44);
			iconRect.anchoredPosition = new Vector2(10f, 0f);

			Image iconImage = iconObj.AddComponent<Image>();
			iconImage.color = Color.white;
			iconImage.preserveAspect = true;
			iconImage.enabled = false;
			iconImage.raycastTarget = false;

			GameObject textObj = new GameObject("Text");
			textObj.transform.SetParent(promptObj.transform, false);

			RectTransform textRect = textObj.AddComponent<RectTransform>();
			textRect.anchorMin = Vector2.zero;
			textRect.anchorMax = Vector2.one;
			textRect.offsetMin = new Vector2(60f, 0f);
			textRect.offsetMax = new Vector2(-10f, 0f);

			TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
			text.text = "Press E to Interact";
			text.fontSize = 24;
			text.color = Color.white;
			text.alignment = TextAlignmentOptions.Center;
			text.raycastTarget = false;

			InteractPromptUI promptUI = promptObj.AddComponent<InteractPromptUI>();

			var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
			typeof(InteractPromptUI).GetField("group", flags)?.SetValue(promptUI, group);
			typeof(InteractPromptUI).GetField("iconImage", flags)?.SetValue(promptUI, iconImage);
			typeof(InteractPromptUI).GetField("labelTMP", flags)?.SetValue(promptUI, text);

			Debug.Log("InteractPromptUI created successfully!");
		}
	}
}

