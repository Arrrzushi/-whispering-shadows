using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The game's WIN condition + ending cinematic. Fires once the player has photographed ALL evidence
/// (every CodexPhotoTarget captured) AND collected ALL keys (Inventory.KeysCollected >= required).
/// On win it takes over the camera for an adrenaline "YOU SURVIVED" sweep of the hall, then returns to
/// the main menu. Runtime singleton (added by CodexRuntimeSanity); touches nothing until the win fires.
/// </summary>
[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
public class CodexWinDirector : MonoBehaviour
{
	public static CodexWinDirector Instance { get; private set; }
	public static bool Won { get; private set; }

	[SerializeField] private string menuScene = "MainMenu";
	[SerializeField] private float cinematicSeconds = 8.5f;

	private bool triggered;
	private float checkTimer = 2f;
	private Transform player;
	private WhisperingShadows.Systems.Inventory inv;

	private void Awake()
	{
		if (Instance != null && Instance != this) { Destroy(this); return; }
		Instance = this;
		Won = false;
	}

	private void Update()
	{
		if (triggered) return;

#if UNITY_EDITOR
		// TEST: press F10 in the editor to preview the ending cinematic without collecting everything.
		if (Input.GetKeyDown(KeyCode.F10))
		{
			if (player == null) { var pp = GameObject.FindGameObjectWithTag("Player"); if (pp != null) player = pp.transform; }
			triggered = true; Won = true; StartCoroutine(EndingCinematic());
			return;
		}
#endif

		checkTimer -= Time.deltaTime;
		if (checkTimer > 0f) return;
		checkTimer = 1f;

		if (player == null)
		{
			var p = GameObject.FindGameObjectWithTag("Player");
			if (p == null) return;
			player = p.transform;
			inv = p.GetComponent<WhisperingShadows.Systems.Inventory>();
		}

		if (AllKeysCollected() && AllEvidenceCollected())
		{
			triggered = true;
			Won = true;
			StartCoroutine(EndingCinematic());
		}
	}

	private bool AllKeysCollected()
	{
		if (inv == null) inv = player != null ? player.GetComponent<WhisperingShadows.Systems.Inventory>() : null;
		return inv != null && inv.KeysCollected >= inv.TotalKeysRequired;
	}

	private bool AllEvidenceCollected()
	{
		var targets = FindObjectsOfType<CodexPhotoTarget>(true);
		if (targets.Length == 0) return false;
		foreach (var t in targets)
			if (t != null && !t.Captured) return false;
		return true;
	}

	// ─────────────────────────── CINEMATIC ───────────────────────────
	private IEnumerator EndingCinematic()
	{
		Time.timeScale = 1f;
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible = false;

		NeutraliseGameplay();

		var cam = Camera.main;
		var overlay = BuildOverlay(out var fade, out var bars, out var title, out var subtitle);

		// Audio: a pounding heartbeat that resolves into a wind + chopper swell (relief / escape).
		var heart = MakeAudio(Resources.Load<AudioClip>("Audio/Player/heartbeat"), true, 0f);
		var wind = MakeAudio(Resources.Load<AudioClip>("Audio/World/wind_rooftop"), true, 0f);
		var chopper = MakeAudio(Resources.Load<AudioClip>("Audio/World/chopper_loop"), true, 0f);
		if (heart != null) { heart.pitch = 1.35f; heart.volume = 0.7f; heart.Play(); }
		if (wind != null) wind.Play();
		if (chopper != null) chopper.Play();

		// Take the camera off the player so we can fly it.
		Transform ct = cam != null ? cam.transform : null;
		Vector3 startPos = ct != null ? ct.position : Vector3.zero;
		Quaternion startRot = ct != null ? ct.rotation : Quaternion.identity;
		float startFov = cam != null ? cam.fieldOfView : 60f;
		if (ct != null) ct.SetParent(null, true);

		float t = 0f;
		float dur = Mathf.Max(4f, cinematicSeconds);
		while (t < dur)
		{
			t += Time.unscaledDeltaTime;
			float k = Mathf.Clamp01(t / dur);

			// Letterbox bars slide in over the first 0.6s.
			float bar = Mathf.Clamp01(t / 0.6f) * 110f;
			bars[0].sizeDelta = new Vector2(0f, bar);
			bars[1].sizeDelta = new Vector2(0f, bar);

			// Camera sweep: a slow survey of the hall (yaw) while rising, finishing with a hopeful tilt up.
			if (ct != null)
			{
				float yaw = 150f * k;                          // survey ~150° across the room
				float rise = Mathf.SmoothStep(0f, 1.6f, k);    // lift up 1.6m
				float pitch = Mathf.SmoothStep(0f, -18f, k);   // tilt up toward the sky at the end (neg = up)
				ct.position = startPos + Vector3.up * rise;
				ct.rotation = startRot * Quaternion.Euler(pitch, yaw, 0f);
			}
			if (cam != null) cam.fieldOfView = Mathf.Lerp(startFov, startFov + 12f, Mathf.SmoothStep(0f, 1f, k));

			// Audio swell: heartbeat fades as wind+chopper rise.
			if (heart != null) heart.volume = Mathf.Lerp(0.7f, 0f, Mathf.Clamp01((k - 0.35f) / 0.4f));
			if (wind != null) wind.volume = Mathf.Lerp(0f, 0.5f, Mathf.Clamp01(k / 0.5f));
			if (chopper != null) chopper.volume = Mathf.Lerp(0f, 0.55f, Mathf.Clamp01((k - 0.25f) / 0.5f));

			// Title slams in at ~30%, subtitle follows.
			title.color = FadeAlpha(title.color, Mathf.Clamp01((k - 0.3f) / 0.25f) * 1f);
			float titleScale = Mathf.Lerp(1.3f, 1f, Mathf.Clamp01((k - 0.3f) / 0.2f));
			title.rectTransform.localScale = Vector3.one * titleScale;
			subtitle.color = FadeAlpha(subtitle.color, Mathf.Clamp01((k - 0.5f) / 0.3f) * 0.9f);

			// Fade to black over the last 1.6s.
			float fadeA = Mathf.Clamp01((t - (dur - 1.6f)) / 1.6f);
			fade.color = new Color(0f, 0f, 0f, fadeA);

			yield return null;
		}
		fade.color = Color.black;

		// Record the win for the menu Profile / Continue.
		PlayerPrefs.SetInt("WS_HasPlayed", 1);
		PlayerPrefs.SetInt("WS_BestFloor", Mathf.Max(4, PlayerPrefs.GetInt("WS_BestFloor", 0)));
		PlayerPrefs.SetInt("WS_Wins", PlayerPrefs.GetInt("WS_Wins", 0) + 1);
		PlayerPrefs.Save();

		yield return new WaitForSecondsRealtime(0.4f);

		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		Time.timeScale = 1f;
		if (Application.CanStreamedLevelBeLoaded(menuScene)) SceneManager.LoadScene(menuScene);
		else SceneManager.LoadScene(0);
	}

	/// <summary>Disable player control + every threat so nothing can kill the player mid-cinematic.</summary>
	private void NeutraliseGameplay()
	{
		if (player != null)
		{
			var pc = player.GetComponent<PlayerController>();
			if (pc != null) pc.enabled = false;
			foreach (var c in player.GetComponentsInChildren<MonoBehaviour>(true))
			{
				if (c == null) continue;
				string n = c.GetType().Name;
				if (n == "CodexGunController" || n == "CodexCrossbowController" || n == "CodexPhotoCameraController")
					c.enabled = false;   // clear weapon/camera HUDs during the cinematic (torch stays as light)
			}
		}

		foreach (var mb in FindObjectsOfType<MonoBehaviour>(true))
		{
			if (mb == null) continue;
			string n = mb.GetType().Name;
			if (n == "CodexWallCrawlerGhost" || n == "CodexSpiderGhost" || n == "CodexPatientNPC"
			    || n == "CodexNurseGhost" || n == "CodexGhostBrain" || n == "CodexChildGhost"
			    || n == "CodexTerraceEscape" || n == "CodexKillSequence")
				mb.enabled = false;
		}
	}

	// ─────────────────────────── OVERLAY ───────────────────────────
	private GameObject BuildOverlay(out Image fade, out RectTransform[] bars, out Text title, out Text subtitle)
	{
		var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

		var go = new GameObject("CodexWinCinematic");
		var canvas = go.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 4500;
		var scaler = go.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920, 1080);

		bars = new RectTransform[2];
		bars[0] = MakeBar(go.transform, true);
		bars[1] = MakeBar(go.transform, false);

		title = MakeText(go.transform, font, "YOU SURVIVED", 96, FontStyle.Bold, new Vector2(0f, 40f), new Color(0.95f, 0.92f, 0.9f, 0f), 1500f);
		var sh = title.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0.4f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(3, -3);
		subtitle = MakeText(go.transform, font, "You walked out of the Whispering Shadows.", 30, FontStyle.Italic, new Vector2(0f, -52f), new Color(0.8f, 0.76f, 0.74f, 0f), 1500f);

		// Full-screen fade (on top of everything, starts clear).
		var fgo = new GameObject("Fade"); fgo.transform.SetParent(go.transform, false);
		var frt = fgo.AddComponent<RectTransform>(); frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
		fade = fgo.AddComponent<Image>(); fade.color = new Color(0f, 0f, 0f, 0f); fade.raycastTarget = false;

		return go;
	}

	private RectTransform MakeBar(Transform parent, bool top)
	{
		var go = new GameObject(top ? "BarTop" : "BarBottom"); go.transform.SetParent(parent, false);
		var rt = go.AddComponent<RectTransform>();
		rt.anchorMin = new Vector2(0f, top ? 1f : 0f); rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
		rt.pivot = new Vector2(0.5f, top ? 1f : 0f); rt.sizeDelta = Vector2.zero;
		var img = go.AddComponent<Image>(); img.color = Color.black; img.raycastTarget = false;
		return rt;
	}

	private Text MakeText(Transform parent, Font font, string text, int size, FontStyle style, Vector2 pos, Color color, float width)
	{
		var go = new GameObject("T_" + text); go.transform.SetParent(parent, false);
		var rt = go.AddComponent<RectTransform>();
		rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
		rt.sizeDelta = new Vector2(width, 160f); rt.anchoredPosition = pos;
		var t = go.AddComponent<Text>();
		t.font = font; t.text = text; t.fontSize = size; t.fontStyle = style;
		t.alignment = TextAnchor.MiddleCenter; t.color = color; t.raycastTarget = false;
		return t;
	}

	private static Color FadeAlpha(Color c, float a) { c.a = a; return c; }

	private AudioSource MakeAudio(AudioClip clip, bool loop, float vol)
	{
		if (clip == null) return null;
		var s = gameObject.AddComponent<AudioSource>();
		s.clip = clip; s.loop = loop; s.volume = vol; s.spatialBlend = 0f; s.playOnAwake = false;
		return s;
	}
}
