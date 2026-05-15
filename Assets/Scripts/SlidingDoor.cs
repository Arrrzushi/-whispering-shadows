using UnityEngine;
using WhisperingShadows.Interaction;

namespace WhisperingShadows
{
	/// <summary>
	/// Sliding door that opens/closes when interacted with (E).
	/// </summary>
	public class SlidingDoor : MonoBehaviour, IInteractable, IInteractableIconProvider
	{
		[Header("Door Settings")]
		[SerializeField] private float slideDistance = 1.2f;
		[SerializeField] private float slideSpeed = 2f;
		[SerializeField] private bool startOpen = false;
		[SerializeField] private bool slideOnXAxis = true;

		[Header("Audio")]
		[SerializeField] private AudioClip openSound;
		[SerializeField] private AudioClip closeSound;

		[Header("HUD Icon")]
		[SerializeField] private Sprite openIcon;
		[SerializeField] private Sprite closeIcon;

		private Vector3 closedPosition;
		private Vector3 openPosition;
		private bool isOpen = false;
		private bool isMoving = false;

		public string PromptText => isOpen ? "Close Door" : "Open Door";
		public Sprite PromptIcon => isOpen ? closeIcon : openIcon;

		private void Start()
		{
			closedPosition = transform.position;

			openPosition = slideOnXAxis
				? closedPosition + new Vector3(slideDistance, 0, 0)
				: closedPosition + new Vector3(0, 0, slideDistance);

			isOpen = startOpen;
			if (startOpen)
				transform.position = openPosition;
		}

		public void Interact(GameObject interactor)
		{
			ToggleDoor();
		}

		public void ToggleDoor()
		{
			if (isMoving) return;

			isOpen = !isOpen;
			StartCoroutine(SlideDoor(isOpen));

			CodexNoiseSystem.ReportNoise(transform.position, loudness: 0.9f, source: gameObject);

			if (isOpen && openSound != null)
				AudioSource.PlayClipAtPoint(openSound, transform.position);
			else if (!isOpen && closeSound != null)
				AudioSource.PlayClipAtPoint(closeSound, transform.position);
		}

		private System.Collections.IEnumerator SlideDoor(bool opening)
		{
			isMoving = true;
			Vector3 startPos = transform.position;
			Vector3 targetPos = opening ? openPosition : closedPosition;

			float distance = Vector3.Distance(startPos, targetPos);
			float duration = distance / slideSpeed;
			float elapsed = 0f;

			while (elapsed < duration)
			{
				elapsed += Time.deltaTime;
				float t = Mathf.Clamp01(elapsed / duration);
				t = t * t * (3f - 2f * t);
				transform.position = Vector3.Lerp(startPos, targetPos, t);
				yield return null;
			}

			transform.position = targetPos;
			isMoving = false;
		}
	}
}
