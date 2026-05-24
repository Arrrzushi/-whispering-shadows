using UnityEngine;
using WhisperingShadows.Interaction;

[DisallowMultipleComponent]
public class CodexBedHideInteractable : MonoBehaviour, IInteractable
{
	[SerializeField] private Vector3 camOffset = new Vector3(0f, -0.55f, 0f);
	[SerializeField] private float mouseSensitivity = 2f;
	[SerializeField] private AudioClip hideSound;

	private CodexPlayerHide playerHide;
	private Transform playerTransform;
	private Transform camTransform;
	private CharacterController playerCC;
	private bool playerIsHere;
	private float inputCooldown;
	private float xRotation;
	private Vector3 enterPosition;

	public string PromptText
	{
		get
		{
			if (playerIsHere) return null;

			// Check actual distance to the bed center — not collider edge
			var player = GameObject.FindGameObjectWithTag("Player");
			if (player == null) return null;
			float dist = Vector3.Distance(player.transform.position, transform.position);
			if (dist > 2.5f) return null;

			// Wall check — cast from player to bed center, ignore bed's own collider
			Vector3 from = player.transform.position + Vector3.up * 0.5f;
			Vector3 to = transform.position + Vector3.up * 0.3f;
			var hits = Physics.RaycastAll(from, (to - from).normalized, dist);
			if (hits != null)
			{
				for (int i = 0; i < hits.Length; i++)
				{
					var h = hits[i];
					if (h.transform == transform || h.transform.IsChildOf(transform)) continue;
					if (h.transform.CompareTag("Player")) continue;
					if (h.collider.isTrigger) continue;
					// Something solid between player and bed — wall
					return null;
				}
			}

			return "Hide under bed (E)";
		}
	}

	private void Awake()
	{
		if (hideSound == null)
			hideSound = Resources.Load<AudioClip>("Audio/Scares/cloth_rustle");
	}

	private void Update()
	{
		if (!playerIsHere) return;

		inputCooldown -= Time.deltaTime;

		// E to get out
		if (inputCooldown <= 0f && Input.GetKeyDown(KeyCode.E))
		{
			GetOut();
			return;
		}

		// Mouse look while hidden
		float mx = Input.GetAxis("Mouse X");
		float my = Input.GetAxis("Mouse Y");

#if ENABLE_INPUT_SYSTEM
		if (Mathf.Abs(mx) < 0.0001f && Mathf.Abs(my) < 0.0001f)
		{
			var mouse = UnityEngine.InputSystem.Mouse.current;
			if (mouse != null)
			{
				Vector2 d = mouse.delta.ReadValue();
				mx = d.x * 0.02f;
				my = d.y * 0.02f;
			}
		}
#endif

		xRotation -= my * mouseSensitivity;
		xRotation = Mathf.Clamp(xRotation, -40f, 30f);

		if (camTransform != null)
			camTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

		if (playerTransform != null)
			playerTransform.Rotate(Vector3.up * mx * mouseSensitivity);
	}

	public void Interact(GameObject interactor)
	{
		if (playerIsHere) return;

		// Block interaction if player is too far or wall is between them
		var playerObj = GameObject.FindGameObjectWithTag("Player");
		if (playerObj == null) return;
		float dist = Vector3.Distance(playerObj.transform.position, transform.position);
		if (dist > 2.5f) return;

		Vector3 from = playerObj.transform.position + Vector3.up * 0.5f;
		Vector3 to = transform.position + Vector3.up * 0.3f;
		var wallHits = Physics.RaycastAll(from, (to - from).normalized, dist);
		if (wallHits != null)
		{
			for (int i = 0; i < wallHits.Length; i++)
			{
				var h = wallHits[i];
				if (h.transform == transform || h.transform.IsChildOf(transform)) continue;
				if (h.transform.CompareTag("Player")) continue;
				if (h.collider.isTrigger) continue;
				return; // wall blocking — reject
			}
		}

		if (playerHide == null)
		{
			playerHide = playerObj.GetComponent<CodexPlayerHide>();
			if (playerHide == null) playerHide = playerObj.AddComponent<CodexPlayerHide>();
		}
		if (playerHide == null) return;

		playerTransform = playerHide.transform;
		playerCC = playerTransform.GetComponent<CharacterController>();

		var cam = playerTransform.GetComponentInChildren<Camera>();
		if (cam != null) camTransform = cam.transform;

		if (camTransform != null)
		{
			xRotation = camTransform.localEulerAngles.x;
			if (xRotation > 180f) xRotation -= 360f;
		}

		// Remember where the player was standing so we can put them back
		enterPosition = playerTransform.position;

		playerIsHere = true;
		inputCooldown = 0.8f;

		playerHide.SetHidden(true, transform.position, camOffset, hideSound);
	}

	private void GetOut()
	{
		playerIsHere = false;
		inputCooldown = 0.8f;

		if (playerHide != null)
			playerHide.SetHidden(false, Vector3.zero, Vector3.zero, hideSound);

		// Move player back to where they were standing before hiding
		if (playerTransform != null && playerCC != null)
		{
			playerCC.enabled = false;
			playerTransform.position = enterPosition;
			playerCC.enabled = true;
		}
	}

	private void OnGUI()
	{
		if (!playerIsHere) return;

		var style = new GUIStyle(GUI.skin.label)
		{
			fontSize = 18,
			alignment = TextAnchor.MiddleCenter,
			normal = { textColor = Color.white }
		};

		float w = 200f, h = 35f;
		var rect = new Rect((Screen.width - w) * 0.5f, Screen.height - 80f, w, h);
		GUI.Label(rect, "Get out (E)", style);
	}
}
