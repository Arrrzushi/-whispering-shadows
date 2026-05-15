using UnityEngine;
using WhisperingShadows.Interaction;

namespace WhisperingShadows.Player
{
	[RequireComponent(typeof(Camera))]
	public class PlayerInteractor : MonoBehaviour
	{
		[SerializeField] private float interactDistance = 3f;
		[SerializeField] private float sphereRadius = 0.18f;
		[SerializeField] private LayerMask interactableMask = ~0;
		[SerializeField] private UI.InteractPromptUI promptUI;
		[SerializeField] private Transform playerRoot;

		private Camera _camera;
		private IInteractable _hovered;

		private void Awake()
		{
			_camera = GetComponent<Camera>();

			if (promptUI == null)
				promptUI = FindObjectOfType<UI.InteractPromptUI>(true);

			if (promptUI == null)
				TryCreatePromptUI();

			if (playerRoot == null)
			{
				var controller = GetComponentInParent<PlayerController>();
				if (controller != null)
					playerRoot = controller.transform;
				else
					playerRoot = transform.root;
			}
		}

		private void Update()
		{
			UpdateHover();
			if (IsInteractPressedThisFrame())
			{
				TryInteract();
			}
		}

		private void UpdateHover()
		{
			_hovered = null;
			if (_camera != null)
			{
				var ray = _camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

				// SphereCast makes small pickups (like the camera model) much easier to hit.
				if (sphereRadius > 0.0001f && Physics.SphereCast(ray, sphereRadius, out var sphereHit, interactDistance, interactableMask, QueryTriggerInteraction.Collide))
					_hovered = sphereHit.collider.GetComponentInParent<IInteractable>();

				// Fallback raycast
				if (_hovered == null && Physics.Raycast(ray, out var hitInfo, interactDistance, interactableMask, QueryTriggerInteraction.Collide))
					_hovered = hitInfo.collider.GetComponentInParent<IInteractable>();

				// Fallback: if something blocks the ray, scan a few hits and pick the closest interactable.
				if (_hovered == null)
				{
					var hits = Physics.RaycastAll(ray, interactDistance, interactableMask, QueryTriggerInteraction.Collide);
					if (hits != null && hits.Length > 0)
					{
						System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
						for (int i = 0; i < hits.Length; i++)
						{
							var col = hits[i].collider;
							if (col == null) continue;
							var it = col.GetComponentInParent<IInteractable>();
							if (it != null)
							{
								_hovered = it;
								break;
							}
						}
					}
				}
			}

			if (promptUI == null) return;

			if (_hovered != null && !string.IsNullOrEmpty(_hovered.PromptText))
			{
				Sprite icon = null;
				if (_hovered is IInteractableIconProvider iconProvider)
					icon = iconProvider.PromptIcon;

				promptUI.Show(_hovered.PromptText, icon);
			}
			else
			{
				// Null PromptText means "don't interact right now" (e.g. elevator doors open)
				if (_hovered != null && string.IsNullOrEmpty(_hovered.PromptText))
					_hovered = null;
				promptUI.Hide();
			}
		}

		private void TryInteract()
		{
			if (_hovered == null) return;
			GameObject source = playerRoot != null ? playerRoot.gameObject : gameObject;
			_hovered.Interact(source);
		}

		private bool IsInteractPressedThisFrame()
		{
#if ENABLE_INPUT_SYSTEM
			try
			{
				var kb = UnityEngine.InputSystem.Keyboard.current;
				if (kb != null && kb.eKey.wasPressedThisFrame)
					return true;
			}
			catch { }
#endif

			try
			{
				return Input.GetKeyDown(KeyCode.E);
			}
			catch
			{
				// Legacy Input disabled (Active Input Handling = New only)
				return false;
			}
		}

		private void TryCreatePromptUI()
		{
			var canvas = FindObjectOfType<Canvas>(true);
			if (canvas == null)
			{
				var go = new GameObject("Canvas");
				canvas = go.AddComponent<Canvas>();
				canvas.renderMode = RenderMode.ScreenSpaceOverlay;
				go.AddComponent<UnityEngine.UI.CanvasScaler>();
				go.AddComponent<UnityEngine.UI.GraphicRaycaster>();
			}

			var setup = canvas.GetComponent<UI.InteractPromptSetup>();
			if (setup == null) setup = canvas.gameObject.AddComponent<UI.InteractPromptSetup>();
			setup.CreateInteractPrompt();

			promptUI = FindObjectOfType<UI.InteractPromptUI>(true);
		}
	}
}
