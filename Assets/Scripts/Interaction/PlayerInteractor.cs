using UnityEngine;
using WhisperingShadows.Interaction;

namespace WhisperingShadows.Player
{
	[RequireComponent(typeof(Camera))]
	public class PlayerInteractor : MonoBehaviour
	{
		[SerializeField] private float interactDistance = 2.5f;
		[SerializeField] private LayerMask interactableMask = ~0;
		[SerializeField] private UI.InteractPromptUI promptUI;
		[SerializeField] private Transform playerRoot;

		private Camera _camera;
		private IInteractable _hovered;

		private void Awake()
		{
			_camera = GetComponent<Camera>();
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
			if (Input.GetKeyDown(KeyCode.E))
			{
				TryInteract();
			}
		}

		private void UpdateHover()
		{
			_hovered = null;
			if (Physics.Raycast(_camera.transform.position, _camera.transform.forward, out var hitInfo, interactDistance, interactableMask))
			{
				_hovered = hitInfo.collider.GetComponentInParent<IInteractable>();
			}

			if (promptUI != null)
			{
				if (_hovered != null)
				{
					promptUI.Show(_hovered.PromptText);
				}
				else
				{
					promptUI.Hide();
				}
			}
		}

		private void TryInteract()
		{
			if (_hovered == null) return;
			GameObject source = playerRoot != null ? playerRoot.gameObject : gameObject;
			_hovered.Interact(source);
		}
	}
}


