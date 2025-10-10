using UnityEngine;
using UnityEngine.UI;

namespace WhisperingShadows.Systems
{
	public class NoteUIController : MonoBehaviour
	{
		[SerializeField] private GameObject panel;
		[SerializeField] private Text noteText;

		private bool _isOpen;

		private void Update()
		{
			if (_isOpen && Input.GetKeyDown(KeyCode.Escape))
			{
				Hide();
			}
		}

		public void Show(string text)
		{
			_isOpen = true;
			if (panel != null) panel.SetActive(true);
			if (noteText != null) noteText.text = text;
			Time.timeScale = 0f;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}

		public void Hide()
		{
			_isOpen = false;
			if (panel != null) panel.SetActive(false);
			Time.timeScale = 1f;
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
		}
	}
}


