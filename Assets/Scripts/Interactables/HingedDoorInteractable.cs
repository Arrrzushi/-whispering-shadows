using System.Collections;
using UnityEngine;
using WhisperingShadows.Interaction;

namespace WhisperingShadows.Interactables
{
	/// <summary>
	/// Simple hinge-door interactable. Put this on the hinge parent (e.g. *_Hinge created by CodexDoorPivotTool).
	/// </summary>
	public class HingedDoorInteractable : MonoBehaviour, IInteractable, IInteractableIconProvider
	{
		[Header("Door")]
		[SerializeField] private float openAngle = 90f;
		[SerializeField] private float speed = 180f; // degrees/second
		[SerializeField] private bool startOpen = false;

		[Header("Audio")]
		[SerializeField] private AudioClip openSound;
		[SerializeField] private AudioClip closeSound;
		[Range(0f, 1f)]
		[SerializeField] private float volume = 0.9f;

		[Header("HUD Icon")]
		[SerializeField] private Sprite openIcon;
		[SerializeField] private Sprite closeIcon;

		private bool _isOpen;
		private bool _isMoving;
		private Quaternion _closedLocalRot;
		private Quaternion _openLocalRot;

		/// <summary>When locked the door stays SOLID (collider kept on) but cannot be opened; the
		/// prompt reads "Locked". Used by CodexFloor4RoomLock to gate F4 rooms until F3 is cleared.</summary>
		public bool Locked { get; set; }

		public string PromptText => Locked ? "Locked" : (_isOpen ? "Close Door" : "Open Door");
		public Sprite PromptIcon => _isOpen ? closeIcon : openIcon;
		public bool IsOpen => _isOpen;
		public bool IsMoving => _isMoving;

		private void Awake()
		{
			_closedLocalRot = transform.localRotation;
			_openLocalRot = _closedLocalRot * Quaternion.Euler(0f, openAngle, 0f);

			_isOpen = startOpen;
			if (startOpen)
				transform.localRotation = _openLocalRot;

			if (openSound == null)
				openSound = Resources.Load<AudioClip>("Audio/Player/door_open");
			if (closeSound == null)
				closeSound = Resources.Load<AudioClip>("Audio/Player/door_close");
		}

		public void Interact(GameObject interactor)
		{
			Toggle();
		}

		public void Toggle()
		{
			if (_isMoving || Locked) return;
			_isOpen = !_isOpen;

			CodexNoiseSystem.ReportNoise(transform.position, loudness: 1.0f, source: gameObject);

			if (_isOpen && openSound != null)
				AudioSource.PlayClipAtPoint(openSound, transform.position, volume);
			else if (!_isOpen && closeSound != null)
				AudioSource.PlayClipAtPoint(closeSound, transform.position, volume);

			StartCoroutine(RotateRoutine(_isOpen));
		}

		private IEnumerator RotateRoutine(bool opening)
		{
			_isMoving = true;
			var from = transform.localRotation;
			var to = opening ? _openLocalRot : _closedLocalRot;

			float angle = Quaternion.Angle(from, to);
			float duration = speed <= 1f ? 0.01f : angle / speed;
			duration = Mathf.Max(0.02f, duration);

			float t = 0f;
			while (t < duration)
			{
				t += Time.deltaTime;
				float u = Mathf.Clamp01(t / duration);
				u = u * u * (3f - 2f * u);
				transform.localRotation = Quaternion.Slerp(from, to, u);
				yield return null;
			}

			transform.localRotation = to;
			_isMoving = false;
		}
	}
}
