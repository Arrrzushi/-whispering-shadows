using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public class CodexKillSequence : MonoBehaviour
{
	private bool dead;
	private Canvas canvas;
	private Image overlay;
	private Image flashOverlay;
	private Text deathText;
	private Text restartText;
	private AudioSource audioSource;
	private Transform killer;

	public bool IsDead => dead;

	private void Awake()
	{
		audioSource = GetComponent<AudioSource>();
		if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
		audioSource.playOnAwake = false;
		audioSource.spatialBlend = 0f;
		audioSource.loop = false;
	}

	private void Update()
	{
		if (!dead) return;

		bool restart = false;
#if ENABLE_INPUT_SYSTEM
		try
		{
			var kb = UnityEngine.InputSystem.Keyboard.current;
			if (kb != null && kb.rKey.wasPressedThisFrame)
				restart = true;
		}
		catch { }
#endif
		try { if (Input.GetKeyDown(KeyCode.R)) restart = true; } catch { }

		if (restart)
		{
			Time.timeScale = 1f;
			SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
		}
	}

	public void Kill(AudioClip jumpscare) => Kill(jumpscare, null);

	public void Kill(AudioClip jumpscare, Transform killerTransform)
	{
		if (dead) return;
		dead = true;
		killer = killerTransform;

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
		var cam = Camera.main;

		// --- PHASE 1: Snap ghost in your face ---
		if (killer != null && cam != null)
		{
			Vector3 inFront = cam.transform.position + cam.transform.forward * 0.6f;
			killer.position = inFront;

			Vector3 lookDir = cam.transform.position - killer.position;
			lookDir.y = 0f;
			if (lookDir.sqrMagnitude > 0.001f)
				killer.rotation = Quaternion.LookRotation(lookDir);
		}

		// --- PHASE 2: White flash ---
		if (flashOverlay != null)
			flashOverlay.color = new Color(1f, 1f, 1f, 0.95f);

		float t = 0f;
		while (t < 0.12f)
		{
			t += Time.unscaledDeltaTime;
			yield return null;
		}

		// --- PHASE 3: Red tint + hold ghost in face + screen shake ---
		if (flashOverlay != null)
			flashOverlay.color = new Color(0.6f, 0f, 0f, 0.5f);

		Time.timeScale = 0f;
		t = 0f;
		float shakeDuration = 0.6f;
		Vector3 originalCamLocalPos = cam != null ? cam.transform.localPosition : Vector3.zero;

		while (t < shakeDuration)
		{
			t += Time.unscaledDeltaTime;

			if (cam != null)
			{
				float intensity = 0.08f * (1f - t / shakeDuration);
				Vector3 shake = new Vector3(
					Random.Range(-intensity, intensity),
					Random.Range(-intensity, intensity),
					0f
				);
				cam.transform.localPosition = originalCamLocalPos + shake;
			}

			// Pulse the red tint
			float pulse = 0.4f + Mathf.PingPong(t * 8f, 0.3f);
			if (flashOverlay != null)
				flashOverlay.color = new Color(0.6f, 0f, 0f, pulse);

			yield return null;
		}

		if (cam != null)
			cam.transform.localPosition = originalCamLocalPos;

		// --- PHASE 4: Second white flash ---
		if (flashOverlay != null)
			flashOverlay.color = new Color(1f, 1f, 1f, 0.9f);

		t = 0f;
		while (t < 0.08f)
		{
			t += Time.unscaledDeltaTime;
			yield return null;
		}

		// --- PHASE 5: Fade to black ---
		if (killer != null)
			killer.gameObject.SetActive(false);

		t = 0f;
		float fadeDuration = 0.8f;
		while (t < fadeDuration)
		{
			t += Time.unscaledDeltaTime;
			float a = Mathf.Clamp01(t / fadeDuration);
			if (overlay != null) overlay.color = new Color(0f, 0f, 0f, a);
			if (flashOverlay != null)
			{
				float fa = Mathf.Lerp(0.9f, 0f, a);
				flashOverlay.color = new Color(1f, 1f, 1f, fa);
			}
			yield return null;
		}

		if (overlay != null) overlay.color = Color.black;
		if (flashOverlay != null) flashOverlay.color = Color.clear;

		// --- PHASE 6: Death screen ---
		if (deathText != null) deathText.enabled = true;
		if (restartText != null) restartText.enabled = true;

		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		Time.timeScale = 1f;
	}

	private void EnsureOverlay()
	{
		if (canvas != null) return;

		var root = new GameObject("KillOverlay");
		root.transform.SetParent(transform, false);

		canvas = root.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 2000;

		var scaler = root.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		root.AddComponent<GraphicRaycaster>();

		// Flash overlay (white/red flashes — on top of everything)
		var fl = new GameObject("Flash");
		fl.transform.SetParent(root.transform, false);
		var flRt = fl.AddComponent<RectTransform>();
		flRt.anchorMin = Vector2.zero;
		flRt.anchorMax = Vector2.one;
		flRt.offsetMin = Vector2.zero;
		flRt.offsetMax = Vector2.zero;
		flashOverlay = fl.AddComponent<Image>();
		flashOverlay.color = Color.clear;
		flashOverlay.raycastTarget = false;

		// Black overlay (starts transparent — used for fade to black)
		var ov = new GameObject("Overlay");
		ov.transform.SetParent(root.transform, false);
		var rt = ov.AddComponent<RectTransform>();
		rt.anchorMin = Vector2.zero;
		rt.anchorMax = Vector2.one;
		rt.offsetMin = Vector2.zero;
		rt.offsetMax = Vector2.zero;
		overlay = ov.AddComponent<Image>();
		overlay.color = new Color(0f, 0f, 0f, 0f);
		overlay.raycastTarget = false;

		deathText = CreateDeathText("YOU DIED", root.transform, 72, new Vector2(0f, 40f));
		deathText.color = new Color(0.85f, 0.05f, 0.05f);
		deathText.enabled = false;

		restartText = CreateDeathText("Press R to restart", root.transform, 26, new Vector2(0f, -40f));
		restartText.color = new Color(0.7f, 0.7f, 0.7f);
		restartText.enabled = false;
	}

	private Text CreateDeathText(string content, Transform parent, int fontSize, Vector2 offset)
	{
		var go = new GameObject(content);
		go.transform.SetParent(parent, false);
		var rt = go.AddComponent<RectTransform>();
		rt.anchorMin = new Vector2(0.5f, 0.5f);
		rt.anchorMax = new Vector2(0.5f, 0.5f);
		rt.pivot = new Vector2(0.5f, 0.5f);
		rt.sizeDelta = new Vector2(800f, 120f);
		rt.anchoredPosition = offset;

		var t = go.AddComponent<Text>();
		t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
		      ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
		t.fontSize = fontSize;
		t.alignment = TextAnchor.MiddleCenter;
		t.text = content;
		t.raycastTarget = false;
		return t;
	}
}
