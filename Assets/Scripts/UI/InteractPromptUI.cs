using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace WhisperingShadows.UI
{
	public class InteractPromptUI : MonoBehaviour
	{
		[SerializeField] private CanvasGroup group;
		[SerializeField] private Text label; // Legacy UI Text
		[SerializeField] private TextMeshProUGUI labelTMP; // TextMeshPro

		public void Show(string text)
		{
			string displayText = text + " (E)";
			
			if (labelTMP != null)
				labelTMP.text = displayText;
			else if (label != null)
				label.text = displayText;
			
			if (group != null)
			{
				group.alpha = 1f;
				group.blocksRaycasts = false;
			}
		}

		public void Hide()
		{
			if (group != null)
			{
				group.alpha = 0f;
				group.blocksRaycasts = false;
			}
		}
	}
}


