using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace WhisperingShadows.UI
{
	public class MainMenu : MonoBehaviour
	{
		[Header("UI References")]
		[SerializeField] private Button startButton;
		[SerializeField] private Button quitButton;
		[SerializeField] private TextMeshProUGUI titleText;
		[SerializeField] private GameObject menuPanel;
		
		[Header("Audio")]
		[SerializeField] private AudioSource audioSource;
		[SerializeField] private AudioClip menuMusic;
		[SerializeField] private AudioClip buttonClickSfx;
		
		[Header("Effects")]
		[SerializeField] private GameObject backgroundParticles;
		[SerializeField] private Light flickerLight;
		[SerializeField] private float flickerIntensity = 0.5f;
		
		private void Start()
		{
			if (startButton != null)
				startButton.onClick.AddListener(OnStartClicked);
			
			if (quitButton != null)
				quitButton.onClick.AddListener(OnQuitClicked);
			
			if (audioSource != null && menuMusic != null)
			{
				audioSource.clip = menuMusic;
				audioSource.loop = true;
				audioSource.Play();
			}
			
			if (backgroundParticles != null)
				backgroundParticles.SetActive(true);
			
			// Start flickering light effect
			if (flickerLight != null)
				StartCoroutine(FlickerLight());
			
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		
		private void OnStartClicked()
		{
			PlayButtonSound();
			// Load the main game scene
			SceneManager.LoadScene("WhisperingShadows");
		}
		
		private void OnQuitClicked()
		{
			PlayButtonSound();
			#if UNITY_EDITOR
			UnityEditor.EditorApplication.isPlaying = false;
			#else
			Application.Quit();
			#endif
		}
		
		private void PlayButtonSound()
		{
			if (audioSource != null && buttonClickSfx != null)
				audioSource.PlayOneShot(buttonClickSfx);
		}
		
		private System.Collections.IEnumerator FlickerLight()
		{
			float originalIntensity = flickerLight.intensity;
			while (true)
			{
				float flicker = Random.Range(0.7f, 1.0f);
				flickerLight.intensity = originalIntensity * flicker;
				yield return new WaitForSeconds(Random.Range(0.1f, 0.3f));
			}
		}
	}
}


