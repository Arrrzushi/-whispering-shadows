using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class CodexKillSequence : MonoBehaviour
{
	[SerializeField] private float freezeSeconds = 2.2f;
	[SerializeField] private float overlayAlpha = 0.92f;

	private bool dead;
	private Canvas canvas;
	private Image overlay;
	private AudioSource audioSource;

	public bool IsDead => dead;

	private void Awake()
	{
		audioSource = GetComponent<AudioSource>();
		if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
		audioSource.playOnAwake = false;
		audioSource.spatialBlend = 0f;
		audioSource.loop = false;
	}

	public void Kill(AudioClip jumpscare)
	{
		if (dead) return;
		dead = true;

		var pc = GetComponent<PlayerController>();
		if (pc != null) pc.enabled = false;

		var interactor = GetComponentInChildren<WhisperingShadows.Player.PlayerInteractor>(true);
		if (interactor != null) interactor.enabled = false;

		if (jumpscare != null)
			audioSource.PlayOneShot(jumpscare, 1f);

		EnsureOverlay();
		StartCoroutine(KillRoutine());
	}

	private IEnumerator KillRoutine()
	{
		Time.timeScale = 0f;
		float t = 0f;
		while (t < freezeSeconds)
		{
			t += Time.unscaledDeltaTime;
			yield return null;
		}
		// stay frozen; user can restart play mode
	}

	private void EnsureOverlay()
	{
		if (canvas != null) return;

		var root = new GameObject("KillOverlay");
		root.transform.SetParent(transform, false);

		canvas = root.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 2000;
		root.AddComponent<CanvasScaler>();
		root.AddComponent<GraphicRaycaster>();

		var ov = new GameObject("Overlay");
		ov.transform.SetParent(root.transform, false);
		var rt = ov.AddComponent<RectTransform>();
		rt.anchorMin = Vector2.zero;
		rt.anchorMax = Vector2.one;
		rt.offsetMin = Vector2.zero;
		rt.offsetMax = Vector2.zero;

		overlay = ov.AddComponent<Image>();
		overlay.color = new Color(0f, 0f, 0f, overlayAlpha);
		overlay.raycastTarget = false;
	}
}

