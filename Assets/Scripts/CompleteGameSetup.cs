using UnityEngine;
using UnityEngine.SceneManagement;
using WhisperingShadows.Systems;
using WhisperingShadows.Audio;
using WhisperingShadows.UI;

namespace WhisperingShadows
{
	/// <summary>
	/// Complete one-click setup for the entire horror game
	/// Attach to empty GameObject and run SetupCompleteGame() from context menu or inspector
	/// </summary>
	public class CompleteGameSetup : MonoBehaviour
	{
		[Header("Setup Options")]
		[SerializeField] private bool setupOnStart = false;
		[SerializeField] private bool createIntroScene = true;
		
		[Header("Player Settings")]
		[SerializeField] private Vector3 playerSpawnPosition = new Vector3(0, 1, 0);
		
		[Header("Audio Clips")]
		[SerializeField] private AudioClip ambientMusic;
		[SerializeField] private AudioClip windSound;
		[SerializeField] private AudioClip whisperSound;
		[SerializeField] private AudioClip footstepSound1;
		[SerializeField] private AudioClip footstepSound2;
		[SerializeField] private AudioClip doorSlamSound;
		[SerializeField] private AudioClip screamSound;
		[SerializeField] private AudioClip keyPickupSound;
		
		private void Start()
		{
			if (setupOnStart)
				SetupCompleteGame();
		}
		
		[ContextMenu("Setup Complete Game")]
		public void SetupCompleteGame()
		{
			Debug.Log("Starting complete game setup...");
			
			SetupGameManager();
			SetupPlayer();
			SetupAudioManager();
			SetupUIController();
			SetupEnvironmentController();
			SetupGhostPrefab();
			
			Debug.Log("Complete game setup finished!");
		}
		
		private void SetupGameManager()
		{
			if (GameManager.Instance != null)
			{
				Debug.Log("GameManager already exists");
				return;
			}
			
			GameObject gmObj = new GameObject("GameManager");
			GameManager gm = gmObj.AddComponent<GameManager>();
			Debug.Log("GameManager created");
		}
		
		private void SetupPlayer()
		{
			GameObject existingPlayer = GameObject.FindGameObjectWithTag("Player");
			if (existingPlayer != null)
			{
				Debug.Log("Player already exists");
				return;
			}
			
			GameObject player = new GameObject("Player");
			player.transform.position = playerSpawnPosition;
			player.tag = "Player";
			player.layer = LayerMask.NameToLayer("Default");
			
			// CharacterController
			CharacterController cc = player.AddComponent<CharacterController>();
			cc.height = 2f;
			cc.radius = 0.5f;
			cc.center = new Vector3(0, 1, 0);
			cc.slopeLimit = 45f;
			cc.stepOffset = 0.3f;
			
			// PlayerController
			PlayerController pc = player.AddComponent<PlayerController>();
			pc.moveSpeed = 4f;
			pc.mouseSensitivity = 2f;
			
			// PlayerSetup (will add camera, flashlight, etc.)
			PlayerSetup ps = player.AddComponent<PlayerSetup>();
			
			// Inventory
			Inventory inv = player.AddComponent<Inventory>();
			
			Debug.Log("Player created at " + playerSpawnPosition);
		}
		
		private void SetupAudioManager()
		{
			if (EnhancedAudioManager.Instance != null)
			{
				Debug.Log("AudioManager already exists");
				return;
			}
			
			GameObject audioObj = new GameObject("AudioManager");
			EnhancedAudioManager audioManager = audioObj.AddComponent<EnhancedAudioManager>();
			
			// Create ambient source
			GameObject ambientObj = new GameObject("AmbientSource");
			ambientObj.transform.SetParent(audioObj.transform);
			AudioSource ambientSource = ambientObj.AddComponent<AudioSource>();
			ambientSource.loop = true;
			ambientSource.volume = 0.4f;
			ambientSource.spatialBlend = 0f;
			
			// Create SFX source
			GameObject sfxObj = new GameObject("SFXSource");
			sfxObj.transform.SetParent(audioObj.transform);
			AudioSource sfxSource = sfxObj.AddComponent<AudioSource>();
			sfxSource.volume = 0.8f;
			sfxSource.spatialBlend = 0f;
			
			Debug.Log("AudioManager created");
		}
		
		private void SetupUIController()
		{
			if (FindObjectOfType<UIController>() != null)
			{
				Debug.Log("UIController already exists");
				return;
			}
			
			// Create Canvas
			Canvas canvas = FindObjectOfType<Canvas>();
			if (canvas == null)
			{
				GameObject canvasObj = new GameObject("Canvas");
				canvas = canvasObj.AddComponent<Canvas>();
				canvas.renderMode = RenderMode.ScreenSpaceOverlay;
				canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
				canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
			}
			
			// Create UIController
			GameObject uiObj = new GameObject("UIController");
			uiObj.transform.SetParent(canvas.transform);
			UIController uiController = uiObj.AddComponent<UIController>();
			
			// Create UI elements (simplified - user can enhance in editor)
			CreateUIElements(canvas);
			
			Debug.Log("UIController created");
		}
		
		private void CreateUIElements(Canvas canvas)
		{
			// Create Interact Prompt
			GameObject promptObj = new GameObject("InteractPrompt");
			promptObj.transform.SetParent(canvas.transform);
			RectTransform promptRect = promptObj.AddComponent<RectTransform>();
			promptRect.anchorMin = new Vector2(0.5f, 0.2f);
			promptRect.anchorMax = new Vector2(0.5f, 0.2f);
			promptRect.sizeDelta = new Vector2(400, 50);
			promptRect.anchoredPosition = Vector2.zero;
			
			UnityEngine.UI.Text promptText = promptObj.AddComponent<UnityEngine.UI.Text>();
			promptText.text = "Press E to Interact";
			promptText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
			promptText.fontSize = 24;
			promptText.color = Color.white;
			promptText.alignment = TextAnchor.MiddleCenter;
			promptObj.SetActive(false);
			
			// Create Center Message
			GameObject centerMsgObj = new GameObject("CenterMessage");
			centerMsgObj.transform.SetParent(canvas.transform);
			RectTransform centerRect = centerMsgObj.AddComponent<RectTransform>();
			centerRect.anchorMin = new Vector2(0.5f, 0.5f);
			centerRect.anchorMax = new Vector2(0.5f, 0.5f);
			centerRect.sizeDelta = new Vector2(600, 100);
			centerRect.anchoredPosition = Vector2.zero;
			
			UnityEngine.UI.Text centerText = centerMsgObj.AddComponent<UnityEngine.UI.Text>();
			centerText.text = "";
			centerText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
			centerText.fontSize = 32;
			centerText.color = Color.white;
			centerText.alignment = TextAnchor.MiddleCenter;
			centerMsgObj.SetActive(false);
			
			// Create Key Counter
			GameObject keyCounterObj = new GameObject("KeyCounter");
			keyCounterObj.transform.SetParent(canvas.transform);
			RectTransform keyRect = keyCounterObj.AddComponent<RectTransform>();
			keyRect.anchorMin = new Vector2(0.05f, 0.9f);
			keyRect.anchorMax = new Vector2(0.05f, 0.9f);
			keyRect.sizeDelta = new Vector2(200, 50);
			keyRect.anchoredPosition = Vector2.zero;
			
			UnityEngine.UI.Text keyText = keyCounterObj.AddComponent<UnityEngine.UI.Text>();
			keyText.text = "Keys: 0/3";
			keyText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
			keyText.fontSize = 20;
			keyText.color = Color.yellow;
			keyText.alignment = TextAnchor.MiddleLeft;
		}
		
		private void SetupEnvironmentController()
		{
			if (FindObjectOfType<HorrorEnvironmentController>() != null)
			{
				Debug.Log("HorrorEnvironmentController already exists");
				return;
			}
			
			GameObject envObj = new GameObject("HorrorEnvironmentController");
			envObj.AddComponent<HorrorEnvironmentController>();
			Debug.Log("HorrorEnvironmentController created");
		}
		
		private void SetupGhostPrefab()
		{
			// Try to find Demo_Ghost prefab
			GameObject ghostPrefab = Resources.Load<GameObject>("Demo_Ghost");

			#if UNITY_EDITOR
			if (ghostPrefab == null)
			{
				// Try to load from asset path (Editor only)
				ghostPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
					"Assets/_3DStealthGame/Tutorial_Demo/Demo_Prefabs/Demo_Ghost.prefab");
			}
			#endif
			
			if (ghostPrefab != null)
			{
				// Add GhostPrefabSetup to prefab if in editor
				#if UNITY_EDITOR
				GameObject prefabInstance = UnityEditor.PrefabUtility.InstantiatePrefab(ghostPrefab) as GameObject;
				if (prefabInstance != null)
				{
					GhostPrefabSetup setup = prefabInstance.AddComponent<GhostPrefabSetup>();
					setup.SetupGhost();
					UnityEditor.PrefabUtility.SaveAsPrefabAsset(prefabInstance, 
						"Assets/_3DStealthGame/Tutorial_Demo/Demo_Prefabs/Demo_Ghost_Enhanced.prefab");
					DestroyImmediate(prefabInstance);
					Debug.Log("Enhanced ghost prefab created!");
				}
				#endif
			}
			else
			{
				Debug.LogWarning("Demo_Ghost prefab not found. Create ghost manually and add GhostController component.");
			}
		}
	}
}


