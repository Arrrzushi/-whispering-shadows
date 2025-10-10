using UnityEngine;
using UnityEngine.SceneManagement;

namespace WhisperingShadows
{
	/// <summary>
	/// Simple scene loader for menu navigation
	/// </summary>
	public class SceneLoader : MonoBehaviour
	{
		[SerializeField] private string gameSceneName = "WhisperingShadows";
		
		public void LoadGame()
		{
			if (string.IsNullOrEmpty(gameSceneName))
			{
				Debug.LogError("Game scene name not set!");
				return;
			}
			
			SceneManager.LoadScene(gameSceneName);
		}
		
		public void QuitGame()
		{
			#if UNITY_EDITOR
			UnityEditor.EditorApplication.isPlaying = false;
			#else
			Application.Quit();
			#endif
		}
	}
}


