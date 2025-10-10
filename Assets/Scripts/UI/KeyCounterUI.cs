using UnityEngine;
using UnityEngine.UI;

namespace WhisperingShadows.UI
{
	public class KeyCounterUI : MonoBehaviour
	{
		[SerializeField] private Text label;

		public void UpdateCount(int current, int total)
		{
			if (label != null) label.text = $"Keys: {current}/{total}";
		}
	}
}


