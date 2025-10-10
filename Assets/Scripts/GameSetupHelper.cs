using UnityEngine;
using WhisperingShadows.Systems;
using WhisperingShadows.Audio;
using WhisperingShadows.UI;

namespace WhisperingShadows
{
	/// <summary>
	/// Helper script to quickly set up all game systems in the scene
	/// Attach this to an empty GameObject and configure in inspector
	/// </summary>
	public class GameSetupHelper : MonoBehaviour
	{
		[Header("Scene Setup")]
		[SerializeField] private bool setupOnStart = true;
		[SerializeField] private bool createPlayerIfMissing = true;
		[SerializeField] private bool createGameManagerIfMissing = true;
		[SerializeField] private bool createAudioManagerIfMissing = true;
		[SerializeField] private bool createUIControllerIfMissing = true;
		[SerializeField] private bool createEnvironmentControllerIfMissing = true;
		
		[Header("Player Settings")]
		[SerializeField] private Vector3 playerSpawnPosition = Vector3.zero;
		[SerializeField] private GameObject playerPrefab;
		
		[Header("Audio Settings")]
		[SerializeField] private AudioClip ambientMusic;
		[SerializeField] private AudioClip windSound;
		[SerializeField] private AudioClip whisperSound;
		
		private void Start()
		{
			if (setupOnStart)
				SetupGame();
		}
		
		[ContextMenu("Setup Game")]
		public void SetupGame()
		{
			if (createGameManagerIfMissing)
				SetupGameManager();
			
			if (createPlayerIfMissing)
				SetupPlayer();
			
			if (createAudioManagerIfMissing)
				SetupAudioManager();
			
			if (createUIControllerIfMissing)
				SetupUIController();
			
			if (createEnvironmentControllerIfMissing)
				SetupEnvironmentController();
			
			Debug.Log("Game setup complete!");
		}
		
		private void SetupGameManager()
		{
			if (GameManager.Instance != null) return;
			
			GameObject gmObj = new GameObject("GameManager");
			GameManager gm = gmObj.AddComponent<GameManager>();
			
			// Find player and inventory
			GameObject player = GameObject.FindGameObjectWithTag("Player");
			if (player != null)
			{
				gm.player = player;
				gm.playerInventory = player.GetComponent<Inventory>();
			}
			
			// Find UI controller
			UIController ui = FindObjectOfType<UIController>();
			if (ui != null)
				gm.uiController = ui;
		}
		
		private void SetupPlayer()
		{
			GameObject existingPlayer = GameObject.FindGameObjectWithTag("Player");
			if (existingPlayer != null) return;
			
			GameObject player;
			
			if (playerPrefab != null)
			{
				player = Instantiate(playerPrefab, playerSpawnPosition, Quaternion.identity);
			}
			else
			{
				player = new GameObject("Player");
				player.transform.position = playerSpawnPosition;
				player.tag = "Player";
				
				// Add CharacterController
				CharacterController cc = player.AddComponent<CharacterController>();
				cc.height = 2f;
				cc.radius = 0.5f;
				cc.center = new Vector3(0, 1, 0);
				
				// Add PlayerController
				player.AddComponent<PlayerController>();
				
				// Add PlayerSetup
				player.AddComponent<PlayerSetup>();
			}
		}
		
		private void SetupAudioManager()
		{
			if (EnhancedAudioManager.Instance != null) return;
			
			GameObject audioObj = new GameObject("AudioManager");
			EnhancedAudioManager audioManager = audioObj.AddComponent<EnhancedAudioManager>();
			
			// Configure audio clips if assigned
			if (ambientMusic != null || windSound != null || whisperSound != null)
			{
				// Use reflection or public methods to set clips
				// For now, assign in inspector
			}
		}
		
		private void SetupUIController()
		{
			if (FindObjectOfType<UIController>() != null) return;
			
			GameObject uiObj = new GameObject("UIController");
			uiObj.AddComponent<UIController>();
			
			// Create Canvas if it doesn't exist
			Canvas canvas = FindObjectOfType<Canvas>();
			if (canvas == null)
			{
				GameObject canvasObj = new GameObject("Canvas");
				canvas = canvasObj.AddComponent<Canvas>();
				canvas.renderMode = RenderMode.ScreenSpaceOverlay;
				canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
				canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
			}
		}
		
		private void SetupEnvironmentController()
		{
			if (FindObjectOfType<HorrorEnvironmentController>() != null) return;
			
			GameObject envObj = new GameObject("HorrorEnvironmentController");
			envObj.AddComponent<HorrorEnvironmentController>();
		}
	}
}


