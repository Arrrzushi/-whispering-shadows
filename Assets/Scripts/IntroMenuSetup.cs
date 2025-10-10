using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace WhisperingShadows.UI
{
	/// <summary>
	/// Sets up the intro/main menu scene with buttons and title
	/// Attach to empty GameObject in menu scene
	/// </summary>
	public class IntroMenuSetup : MonoBehaviour
	{
		[Header("Scene Settings")]
		[SerializeField] private string gameSceneName = "WhisperingShadows";
		[SerializeField] private bool setupOnStart = true;
		
		[Header("Audio")]
		[SerializeField] private AudioClip menuMusic;
		[SerializeField] private AudioClip buttonClickSound;
		
		[Header("Visual")]
		[SerializeField] private Color backgroundColor = new Color(0.05f, 0.05f, 0.1f);
		[SerializeField] private GameObject backgroundParticles;
		
		private void Start()
		{
			if (setupOnStart)
				SetupMenu();
		}
		
		[ContextMenu("Setup Menu")]
		public void SetupMenu()
		{
			// Set background color
			Camera.main.backgroundColor = backgroundColor;
			
			// Create Canvas
			Canvas canvas = FindObjectOfType<Canvas>();
			if (canvas == null)
			{
				GameObject canvasObj = new GameObject("Canvas");
				canvas = canvasObj.AddComponent<Canvas>();
				canvas.renderMode = RenderMode.ScreenSpaceOverlay;
				canvasObj.AddComponent<CanvasScaler>();
				canvasObj.AddComponent<GraphicRaycaster>();
			}
			
			// Create Title
			CreateTitle(canvas);
			
			// Create Buttons
			CreateButtons(canvas);
			
			// Create Background Effects
			CreateBackgroundEffects();
			
			// Setup Audio
			SetupMenuAudio();
			
			// Add MainMenu component
			MainMenu mainMenu = FindObjectOfType<MainMenu>();
			if (mainMenu == null)
			{
				GameObject menuObj = new GameObject("MainMenu");
				mainMenu = menuObj.AddComponent<MainMenu>();
			}
			
			Debug.Log("Menu setup complete!");
		}
		
		private void CreateTitle(Canvas canvas)
		{
			GameObject titleObj = new GameObject("Title");
			titleObj.transform.SetParent(canvas.transform);
			
			RectTransform titleRect = titleObj.AddComponent<RectTransform>();
			titleRect.anchorMin = new Vector2(0.5f, 0.75f);
			titleRect.anchorMax = new Vector2(0.5f, 0.75f);
			titleRect.sizeDelta = new Vector2(800, 150);
			titleRect.anchoredPosition = Vector2.zero;
			
			TextMeshProUGUI titleText = titleObj.AddComponent<TextMeshProUGUI>();
			titleText.text = "WHISPERING SHADOWS";
			titleText.fontSize = 72;
			titleText.color = Color.white;
			titleText.alignment = TextAlignmentOptions.Center;
			titleText.fontStyle = FontStyles.Bold;
			
			// Add outline/shadow for visibility
			var outline = titleObj.AddComponent<Outline>();
			outline.effectColor = Color.black;
			outline.effectDistance = new Vector2(3, -3);
		}
		
		private void CreateButtons(Canvas canvas)
		{
			// Start Button
			GameObject startBtnObj = new GameObject("StartButton");
			startBtnObj.transform.SetParent(canvas.transform);
			
			RectTransform startRect = startBtnObj.AddComponent<RectTransform>();
			startRect.anchorMin = new Vector2(0.5f, 0.4f);
			startRect.anchorMax = new Vector2(0.5f, 0.4f);
			startRect.sizeDelta = new Vector2(300, 60);
			startRect.anchoredPosition = Vector2.zero;
			
			Image startImage = startBtnObj.AddComponent<Image>();
			startImage.color = new Color(0.2f, 0.2f, 0.3f, 0.8f);
			
			Button startButton = startBtnObj.AddComponent<Button>();
			startButton.targetGraphic = startImage;
			
			// Start Button Text
			GameObject startTextObj = new GameObject("Text");
			startTextObj.transform.SetParent(startBtnObj.transform);
			RectTransform startTextRect = startTextObj.AddComponent<RectTransform>();
			startTextRect.anchorMin = Vector2.zero;
			startTextRect.anchorMax = Vector2.one;
			startTextRect.sizeDelta = Vector2.zero;
			startTextRect.anchoredPosition = Vector2.zero;
			
			TextMeshProUGUI startText = startTextObj.AddComponent<TextMeshProUGUI>();
			startText.text = "START GAME";
			startText.fontSize = 32;
			startText.color = Color.white;
			startText.alignment = TextAlignmentOptions.Center;
			
			startButton.onClick.AddListener(() => {
				SceneManager.LoadScene(gameSceneName);
			});
			
			// Quit Button
			GameObject quitBtnObj = new GameObject("QuitButton");
			quitBtnObj.transform.SetParent(canvas.transform);
			
			RectTransform quitRect = quitBtnObj.AddComponent<RectTransform>();
			quitRect.anchorMin = new Vector2(0.5f, 0.3f);
			quitRect.anchorMax = new Vector2(0.5f, 0.3f);
			quitRect.sizeDelta = new Vector2(300, 60);
			quitRect.anchoredPosition = Vector2.zero;
			
			Image quitImage = quitBtnObj.AddComponent<Image>();
			quitImage.color = new Color(0.3f, 0.1f, 0.1f, 0.8f);
			
			Button quitButton = quitBtnObj.AddComponent<Button>();
			quitButton.targetGraphic = quitImage;
			
			// Quit Button Text
			GameObject quitTextObj = new GameObject("Text");
			quitTextObj.transform.SetParent(quitBtnObj.transform);
			RectTransform quitTextRect = quitTextObj.AddComponent<RectTransform>();
			quitTextRect.anchorMin = Vector2.zero;
			quitTextRect.anchorMax = Vector2.one;
			quitTextRect.sizeDelta = Vector2.zero;
			quitTextRect.anchoredPosition = Vector2.zero;
			
			TextMeshProUGUI quitText = quitTextObj.AddComponent<TextMeshProUGUI>();
			quitText.text = "QUIT";
			quitText.fontSize = 32;
			quitText.color = Color.white;
			quitText.alignment = TextAlignmentOptions.Center;
			
			quitButton.onClick.AddListener(() => {
				#if UNITY_EDITOR
				UnityEditor.EditorApplication.isPlaying = false;
				#else
				Application.Quit();
				#endif
			});
		}
		
		private void CreateBackgroundEffects()
		{
			// Create flickering light
			GameObject lightObj = new GameObject("MenuLight");
			Light menuLight = lightObj.AddComponent<Light>();
			menuLight.type = LightType.Directional;
			menuLight.color = new Color(0.8f, 0.7f, 0.6f);
			menuLight.intensity = 0.5f;
			lightObj.transform.rotation = Quaternion.Euler(50, -30, 0);
			
			// Add particles if prefab provided
			if (backgroundParticles != null)
			{
				Instantiate(backgroundParticles, Vector3.zero, Quaternion.identity);
			}
		}
		
		private void SetupMenuAudio()
		{
			GameObject audioObj = new GameObject("MenuAudio");
			AudioSource audioSource = audioObj.AddComponent<AudioSource>();
			audioSource.loop = true;
			audioSource.volume = 0.5f;
			
			if (menuMusic != null)
			{
				audioSource.clip = menuMusic;
				audioSource.Play();
			}
		}
	}
}


