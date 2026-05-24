using UnityEngine;

// Lives on the Player. Ghosts read IsHidden to give up the chase.
// Locks player movement + first-person look while hidden.
[DisallowMultipleComponent]
public class CodexPlayerHide : MonoBehaviour
{
	public bool IsHidden { get; private set; }

	private Vector3 originalCamLocalPos;
	private Transform cameraTransform;
	private MonoBehaviour[] disabledControllers;
	private CharacterController cc;
	private bool ccWasEnabled;
	private AudioSource sfxSource;

	private void Awake()
	{
		var cam = GetComponentInChildren<Camera>();
		if (cam != null)
		{
			cameraTransform = cam.transform;
			originalCamLocalPos = cameraTransform.localPosition;
		}
		cc = GetComponent<CharacterController>();
		sfxSource = GetComponent<AudioSource>();
		if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
		sfxSource.spatialBlend = 0f;
	}

	public void SetHidden(bool hidden, Vector3 hideAnchor, Vector3 camOffset, AudioClip sfx)
	{
		if (IsHidden == hidden) return;
		IsHidden = hidden;

		if (hidden)
		{
			// Snap player to the hide anchor
			if (cc != null)
			{
				ccWasEnabled = cc.enabled;
				cc.enabled = false;
			}
			transform.position = new Vector3(hideAnchor.x, transform.position.y, hideAnchor.z);

			// Disable other movement controllers so player can't walk while hidden
			disabledControllers = GetComponents<MonoBehaviour>();
			foreach (var m in disabledControllers)
			{
				if (m == this || m == null) continue;
				var n = m.GetType().Name;
				if (n.Contains("Move") || n.Contains("Controller") || n.Contains("Walk"))
					m.enabled = false;
			}

			if (cameraTransform != null)
				cameraTransform.localPosition = originalCamLocalPos + camOffset;
		}
		else
		{
			if (cc != null) cc.enabled = ccWasEnabled;
			if (disabledControllers != null)
			{
				foreach (var m in disabledControllers)
				{
					if (m == this || m == null) continue;
					var n = m.GetType().Name;
					if (n.Contains("Move") || n.Contains("Controller") || n.Contains("Walk"))
						m.enabled = true;
				}
			}
			if (cameraTransform != null)
				cameraTransform.localPosition = originalCamLocalPos;
		}

		if (sfx != null && sfxSource != null) sfxSource.PlayOneShot(sfx, 0.8f);
	}
}
