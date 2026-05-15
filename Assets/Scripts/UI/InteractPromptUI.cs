using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace WhisperingShadows.UI
{
	public class InteractPromptUI : MonoBehaviour
	{
		[SerializeField] private CanvasGroup group;
		[SerializeField] private Image iconImage;
		[SerializeField] private Text label; // Legacy UI Text
		[SerializeField] private TextMeshProUGUI labelTMP; // TextMeshPro

		[Header("Formatting")]
		[SerializeField] private bool appendKeyHint = true;
		[SerializeField] private string keyHint = "E";

		public void Show(string text) => Show(text, null);

		public void Show(string text, Sprite icon)
		{
			string displayText = appendKeyHint ? $"{text} ({keyHint})" : text;

			if (labelTMP != null)
				labelTMP.text = displayText;
			else if (label != null)
				label.text = displayText;

			if (iconImage != null)
			{
				iconImage.sprite = icon;
				iconImage.enabled = icon != null;
			}

			if (group != null)
			{
				group.alpha = 1f;
				group.blocksRaycasts = false;
			}
		}

		public void Hide()
		{
			if (iconImage != null) iconImage.enabled = false;

			if (group != null)
			{
				group.alpha = 0f;
				group.blocksRaycasts = false;
			}
		}
	}
}

