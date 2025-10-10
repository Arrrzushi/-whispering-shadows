using UnityEngine;
using WhisperingShadows.Systems;
using WhisperingShadows.Interaction;

namespace WhisperingShadows
{
	[RequireComponent(typeof(CharacterController))]
	[RequireComponent(typeof(PlayerController))]
	public class PlayerSetup : MonoBehaviour
	{
		[Header("Camera")]
		[SerializeField] private Camera playerCamera;
		[SerializeField] private float fov = 75f;
		
		[Header("Flashlight")]
		[SerializeField] private Light flashlight;
		[SerializeField] private Transform flashlightParent;
		[SerializeField] private float flashlightRange = 15f;
		[SerializeField] private float flashlightIntensity = 2f;
		[SerializeField] private Color flashlightColor = Color.white;
		
		[Header("Components")]
		[SerializeField] private Inventory inventory;
		[SerializeField] private WhisperingShadows.Player.PlayerInteractor interactor;
		[SerializeField] private FlashlightController flashlightController;
		
		[Header("Audio")]
		[SerializeField] private AudioSource footstepSource;
		[SerializeField] private AudioClip[] footstepSounds;
		[SerializeField] private float footstepInterval = 0.5f;
		
		private CharacterController characterController;
		private PlayerController playerController;
		private float footstepTimer = 0f;
		
		private void Awake()
		{
			characterController = GetComponent<CharacterController>();
			playerController = GetComponent<PlayerController>();
			
			SetupCamera();
			SetupFlashlight();
			SetupComponents();
			SetupAudio();
		}
		
		private void SetupCamera()
		{
			if (playerCamera == null)
			{
				playerCamera = GetComponentInChildren<Camera>();
				if (playerCamera == null)
				{
					GameObject camObj = new GameObject("Player Camera");
					camObj.transform.SetParent(transform);
					camObj.transform.localPosition = new Vector3(0, 1.6f, 0);
					playerCamera = camObj.AddComponent<Camera>();
				}
			}
			
			playerCamera.fieldOfView = fov;
			playerCamera.tag = "MainCamera";
			
			// Set camera as main
			if (Camera.main == null || Camera.main != playerCamera)
			{
				playerCamera.gameObject.tag = "MainCamera";
			}
		}
		
		private void SetupFlashlight()
		{
			if (flashlight == null)
			{
				if (flashlightParent == null)
				{
					flashlightParent = playerCamera.transform;
				}
				
				GameObject flashlightObj = new GameObject("Flashlight");
				flashlightObj.transform.SetParent(flashlightParent);
				flashlightObj.transform.localPosition = new Vector3(0.3f, -0.2f, 0.5f);
				flashlightObj.transform.localRotation = Quaternion.identity;
				
				flashlight = flashlightObj.AddComponent<Light>();
				flashlight.type = LightType.Spot;
				flashlight.range = flashlightRange;
				flashlight.intensity = flashlightIntensity;
				flashlight.color = flashlightColor;
				flashlight.spotAngle = 45f;
				flashlight.shadows = LightShadows.Soft;
			}
			
			// Add flashlight controller if not present
			if (flashlightController == null)
			{
				flashlightController = gameObject.AddComponent<FlashlightController>();
				// Use reflection to set private fields if needed
			}
		}
		
		private void SetupComponents()
		{
			// Add inventory if not present
			if (inventory == null)
			{
				inventory = GetComponent<Inventory>();
				if (inventory == null)
					inventory = gameObject.AddComponent<Inventory>();
			}
			
			// Add interactor to camera, not player
			if (interactor == null)
			{
				interactor = playerCamera.GetComponent<WhisperingShadows.Player.PlayerInteractor>();
				if (interactor == null && playerCamera != null)
					interactor = playerCamera.gameObject.AddComponent<WhisperingShadows.Player.PlayerInteractor>();
			}
			
			// Tag as Player
			if (!gameObject.CompareTag("Player"))
				gameObject.tag = "Player";
		}
		
		private void SetupAudio()
		{
			if (footstepSource == null)
			{
				GameObject audioObj = new GameObject("Footstep Audio");
				audioObj.transform.SetParent(transform);
				footstepSource = audioObj.AddComponent<AudioSource>();
				footstepSource.spatialBlend = 0f; // 2D sound
				footstepSource.volume = 0.3f;
			}
		}
		
		private void Update()
		{
			PlayFootsteps();
		}
		
		private void PlayFootsteps()
		{
			if (footstepSounds == null || footstepSounds.Length == 0) return;
			if (footstepSource == null) return;
			
			Vector3 velocity = characterController.velocity;
			velocity.y = 0f; // Ignore vertical movement
			
			if (velocity.magnitude > 0.1f && characterController.isGrounded)
			{
				footstepTimer -= Time.deltaTime;
				if (footstepTimer <= 0f)
				{
					AudioClip clip = footstepSounds[Random.Range(0, footstepSounds.Length)];
					if (clip != null)
						footstepSource.PlayOneShot(clip);
					
					footstepTimer = footstepInterval;
				}
			}
			else
			{
				footstepTimer = 0f;
			}
		}
	}
}

