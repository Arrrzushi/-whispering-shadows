using UnityEngine;

namespace WhisperingShadows.UI
{
	public class PauseMenu : MonoBehaviour
	{
		[SerializeField] private GameObject panel;
		private bool _open;

		private void Update()
		{
			if (Input.GetKeyDown(KeyCode.Escape))
			{
				if (_open) Resume(); else Pause();
			}
		}

		public void Pause()
		{
			_open = true;
			if (panel != null) panel.SetActive(true);
			Time.timeScale = 0f;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}

		public void Resume()
		{
			_open = false;
			if (panel != null) panel.SetActive(false);
			Time.timeScale = 1f;
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
		}

		public void Quit()
		{
			#if UNITY_EDITOR
			UnityEditor.EditorApplication.isPlaying = false;
			#else
			Application.Quit();
			#endif
		}
	}
}


