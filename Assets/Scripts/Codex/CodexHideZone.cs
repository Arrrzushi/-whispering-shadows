using UnityEngine;
using UnityEngine.InputSystem;

// Trigger volume the player can hide in. Press E while inside to enter/exit.
// While the player is hidden:
//   - their camera is offset down slightly (crouched in a closet feel)
//   - CodexPlayerHide.IsHidden = true (read by ghost AIs)
//   - their MovementController (if any) is locked
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class CodexHideZone : MonoBehaviour
{
	[SerializeField] private Vector3 hideCameraOffset = new Vector3(0f, -0.4f, 0f);
	[SerializeField] private AudioClip enterSound;
	[SerializeField] private AudioClip exitSound;

	private bool playerInside;
	private CodexPlayerHide playerHide;

	private void Reset()
	{
		var c = GetComponent<Collider>();
		if (c != null) c.isTrigger = true;
	}

	private void OnTriggerEnter(Collider other)
	{
		if (!other.CompareTag("Player")) return;
		playerInside = true;
		playerHide = other.GetComponent<CodexPlayerHide>() ?? other.gameObject.AddComponent<CodexPlayerHide>();
		CodexInteractPromptHook.Show("[E] Hide");
	}

	private void OnTriggerExit(Collider other)
	{
		if (!other.CompareTag("Player")) return;
		playerInside = false;
		// If they leave while hidden, force unhide
		if (playerHide != null && playerHide.IsHidden)
			playerHide.SetHidden(false, transform.position, Vector3.zero, exitSound);
		CodexInteractPromptHook.Hide();
	}

	private void Update()
	{
		if (!playerInside || playerHide == null) return;
		var kb = Keyboard.current;
		if (kb == null) return;
		if (kb.eKey.wasPressedThisFrame)
		{
			bool nowHidden = !playerHide.IsHidden;
			playerHide.SetHidden(nowHidden, transform.position, hideCameraOffset, nowHidden ? enterSound : exitSound);
			CodexInteractPromptHook.Show(nowHidden ? "[E] Come Out" : "[E] Hide");
		}
	}
}
