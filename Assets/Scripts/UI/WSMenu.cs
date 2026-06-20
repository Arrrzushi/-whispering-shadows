using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WhisperingShadows.UI
{
	/// <summary>
	/// Whispering Shadows front-end (PC/itch build). One self-contained, code-built menu:
	/// Splash → Main Menu → Settings / Profile. No prefabs required — drop a GameObject with this
	/// component into an otherwise-empty scene and it builds the whole UI at runtime.
	///
	/// ART AUTO-SWAP: if these exist under Resources/Menu/ they are used automatically, otherwise
	/// clean code-drawn placeholders are shown:
	///   Menu/menu_bg      (1920x1080 background)
	///   Menu/splash_bg    (splash backdrop)
	///   Menu/logo         (title logo)
	///   Menu/btn_normal   (button background sprite, 9-sliced-ish)
	/// Settings/profile persist via PlayerPrefs. Play loads the game scene by name.
	/// </summary>
	[DisallowMultipleComponent]
	public class WSMenu : MonoBehaviour
	{
		[Header("Scene")]
		[Tooltip("Build-settings scene name the Play/Continue buttons load.")]
		[SerializeField] private string gameSceneName = "F4";

		[Header("Identity")]
		[SerializeField] private string versionText = "v0.1";

		// PlayerPrefs keys
		const string K_Music = "WS_Music", K_Sfx = "WS_Sfx", K_Sens = "WS_Sens", K_Quality = "WS_Quality";
		const string K_Name = "WS_Name", K_Runs = "WS_Runs", K_Deaths = "WS_Deaths", K_Best = "WS_BestFloor", K_Played = "WS_HasPlayed";

		Canvas canvas;
		GameObject splashPanel, mainPanel, settingsPanel, profilePanel, howToPanel;
		AudioSource music;
		AudioSource sfx;
		AudioClip clickClip, hoverClip;
		Font font;

		Sprite bgSprite, splashSprite, logoSprite, btnSprite;

		void Awake()
		{
			Debug.Log("[WSMenu] Awake — building menu UI…");
			font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

			// Procedural UI sounds so buttons feel alive — generated in-engine, no asset files added.
			sfx = gameObject.AddComponent<AudioSource>();
			sfx.playOnAwake = false; sfx.spatialBlend = 0f;
			clickClip = MakeClickClip();
			hoverClip = MakeHoverClip();
			// Use the artist's files if present, otherwise generate original atmospheric art in-engine.
			bgSprite     = Resources.Load<Sprite>("Menu/menu_bg")   ?? MakeBackground(512, 288, false);
			splashSprite = Resources.Load<Sprite>("Menu/splash_bg") ?? MakeBackground(512, 288, true);
			logoSprite   = Resources.Load<Sprite>("Menu/logo");
			btnSprite    = Resources.Load<Sprite>("Menu/btn_normal") ?? MakeButton();

			EnsureCameraAndEventSystem();
			BuildCanvas();
			BuildSplash();
			BuildMainMenu();
			BuildSettings();
			BuildProfile();
			BuildHowTo();

			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
			Time.timeScale = 1f;
			Debug.Log($"[WSMenu] UI built — canvas={(canvas != null)}, panels(splash/main/settings/profile)={(splashPanel!=null)}/{(mainPanel!=null)}/{(settingsPanel!=null)}/{(profilePanel!=null)}, logo={(logoSprite!=null)}");
		}

		void Start()
		{
			// Menu music (reuse the existing horror bed unless a dedicated menu track is added).
			var clip = Resources.Load<AudioClip>("Menu/menu_music") ?? Resources.Load<AudioClip>("Audio/Player/horror_background");
			music = gameObject.AddComponent<AudioSource>();
			music.clip = clip; music.loop = true; music.playOnAwake = false; music.spatialBlend = 0f;
			music.volume = PlayerPrefs.GetFloat(K_Music, 0.7f);
			if (clip != null) music.Play();

			AudioListener.volume = 1f;
			QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt(K_Quality, QualitySettings.GetQualityLevel()), 0, QualitySettings.names.Length - 1), true);

			StartCoroutine(SplashRoutine());
		}

		// ─────────────────────────── SPLASH ───────────────────────────
		IEnumerator SplashRoutine()
		{
			ShowOnly(splashPanel);
			var cg = splashPanel.GetComponent<CanvasGroup>();
			cg.alpha = 0f;

			float t = 0f;
			while (t < 1f) { t += Time.deltaTime / 0.9f; cg.alpha = Mathf.Clamp01(t); if (Skip()) break; yield return null; }
			cg.alpha = 1f;

			float hold = 1.4f;
			while (hold > 0f && !Skip()) { hold -= Time.deltaTime; yield return null; }

			t = 0f;
			while (t < 1f) { t += Time.deltaTime / 0.5f; cg.alpha = 1f - Mathf.Clamp01(t); yield return null; }

			GoMain();
		}

		static bool Skip() => Input.anyKeyDown || Input.GetMouseButtonDown(0);

		// ─────────────────────────── NAV ───────────────────────────
		void GoMain()     { ShowOnly(mainPanel); }
		void GoSettings() { ShowOnly(settingsPanel); }
		void GoProfile()  { ShowOnly(profilePanel); }
		void GoHowTo()    { ShowOnly(howToPanel); }

		void ShowOnly(GameObject panel)
		{
			splashPanel.SetActive(panel == splashPanel);
			mainPanel.SetActive(panel == mainPanel);
			settingsPanel.SetActive(panel == settingsPanel);
			profilePanel.SetActive(panel == profilePanel);
			howToPanel.SetActive(panel == howToPanel);
		}

		void Play(bool isContinue)
		{
			// CONTINUE only makes sense once a run exists; ignore it on a fresh profile.
			if (isContinue && PlayerPrefs.GetInt(K_Played, 0) == 0) return;

			PlayerPrefs.SetInt(K_Played, 1);
			PlayerPrefs.SetInt(K_Runs, PlayerPrefs.GetInt(K_Runs, 0) + 1);
			PlayerPrefs.Save();
			if (Application.CanStreamedLevelBeLoaded(gameSceneName))
				WSTransition.Begin(gameSceneName, music, showStory: !isContinue);   // story intro on new game; cinematic fade + cold-open either way
			else
				Debug.LogError($"[WSMenu] Scene '{gameSceneName}' is not in Build Settings — add it (File ▸ Build Settings).");
		}

		void Quit()
		{
#if UNITY_EDITOR
			UnityEditor.EditorApplication.isPlaying = false;
#else
			Application.Quit();
#endif
		}

		// ─────────────────────────── BUILD ───────────────────────────
		void EnsureCameraAndEventSystem()
		{
			if (Camera.main == null)
			{
				var camGo = new GameObject("MenuCamera");
				var cam = camGo.AddComponent<Camera>();
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.02f, 0.02f, 0.03f);
				cam.tag = "MainCamera";
				camGo.AddComponent<AudioListener>();
			}
			if (FindObjectOfType<EventSystem>() == null)
			{
				var es = new GameObject("EventSystem");
				es.AddComponent<EventSystem>();
				es.AddComponent<StandaloneInputModule>();
			}
		}

		void BuildCanvas()
		{
			var go = new GameObject("MenuCanvas");
			go.transform.SetParent(transform, false);
			canvas = go.AddComponent<Canvas>();
			canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			canvas.sortingOrder = 100;
			var scaler = go.AddComponent<CanvasScaler>();
			scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			scaler.referenceResolution = new Vector2(1920, 1080);
			scaler.matchWidthOrHeight = 0.5f;
			go.AddComponent<GraphicRaycaster>();
		}

		GameObject BuildPanel(string name, Sprite bg, Color fallback)
		{
			var go = new GameObject(name);
			go.transform.SetParent(canvas.transform, false);
			var rt = go.AddComponent<RectTransform>();
			Stretch(rt);
			var img = go.AddComponent<Image>();
			if (bg != null) { img.sprite = bg; img.color = Color.white; img.type = Image.Type.Simple; img.preserveAspect = false; }
			else img.color = fallback;
			go.AddComponent<CanvasGroup>();
			// Dark scrim over the background art so text always reads.
			var scrim = new GameObject("Scrim"); scrim.transform.SetParent(go.transform, false);
			Stretch(scrim.AddComponent<RectTransform>());
			scrim.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.28f);
			return go;
		}

		void BuildSplash()
		{
			splashPanel = BuildPanel("Splash", splashSprite, new Color(0.02f, 0.02f, 0.03f));
			AddLogo(splashPanel.transform, new Vector2(0f, 40f), 1.0f);
			var hint = AddText(splashPanel.transform, "press any key", 22, new Vector2(0.5f, 0f), new Vector2(0f, 90f), TextAnchor.MiddleCenter);
			hint.color = new Color(1f, 1f, 1f, 0.35f);
		}

		void BuildMainMenu()
		{
			mainPanel = BuildPanel("MainMenu", bgSprite, new Color(0.04f, 0.04f, 0.06f));
			AddLogo(mainPanel.transform, new Vector2(0f, -150f), 0.85f, anchorTop: true);

			float y = 70f; float step = -84f;
			MakeButton(mainPanel.transform, "PLAY",        new Vector2(0f, y + step * 0f), () => Play(false));
			var cont = MakeButton(mainPanel.transform, "CONTINUE", new Vector2(0f, y + step * 1f), () => Play(true));
			if (PlayerPrefs.GetInt(K_Played, 0) == 0) cont.interactable = false;   // dim until there's a run to continue
			MakeButton(mainPanel.transform, "HOW TO PLAY", new Vector2(0f, y + step * 2f), GoHowTo);
			MakeButton(mainPanel.transform, "SETTINGS",    new Vector2(0f, y + step * 3f), GoSettings);
			MakeButton(mainPanel.transform, "PROFILE",     new Vector2(0f, y + step * 4f), GoProfile);
			MakeButton(mainPanel.transform, "QUIT",        new Vector2(0f, y + step * 5f), Quit);

			var ver = AddText(mainPanel.transform, versionText, 20, new Vector2(1f, 0f), new Vector2(-26f, 24f), TextAnchor.LowerRight);
			ver.color = new Color(1f, 1f, 1f, 0.4f);
		}

		void BuildSettings()
		{
			settingsPanel = BuildPanel("Settings", bgSprite, new Color(0.04f, 0.04f, 0.06f));
			AddHeader(settingsPanel.transform, "SETTINGS");

			float y = 170f;
			AddSlider(settingsPanel.transform, "Music", y, PlayerPrefs.GetFloat(K_Music, 0.7f), v => { PlayerPrefs.SetFloat(K_Music, v); if (music != null) music.volume = v; });
			AddSlider(settingsPanel.transform, "SFX",   y - 90f, PlayerPrefs.GetFloat(K_Sfx, 0.8f), v => PlayerPrefs.SetFloat(K_Sfx, v));
			AddSlider(settingsPanel.transform, "Look Sensitivity", y - 180f, PlayerPrefs.GetFloat(K_Sens, 0.5f), v => PlayerPrefs.SetFloat(K_Sens, v));

			// Quality cycle
			int q = Mathf.Clamp(PlayerPrefs.GetInt(K_Quality, QualitySettings.GetQualityLevel()), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
			var qLabel = AddText(settingsPanel.transform, "", 26, new Vector2(0.5f, 0.5f), new Vector2(120f, y - 270f), TextAnchor.MiddleLeft);
			System.Action refreshQ = () => qLabel.text = "Quality:  " + QualitySettings.names[Mathf.Clamp(q, 0, QualitySettings.names.Length - 1)];
			refreshQ();
			MakeButton(settingsPanel.transform, "Quality ▶", new Vector2(-220f, y - 270f), () =>
			{
				q = (q + 1) % QualitySettings.names.Length;
				QualitySettings.SetQualityLevel(q, true);
				PlayerPrefs.SetInt(K_Quality, q); PlayerPrefs.Save();
				refreshQ();
			}, width: 300f);

			MakeButton(settingsPanel.transform, "BACK", new Vector2(0f, -360f), () => { PlayerPrefs.Save(); GoMain(); });
		}

		void BuildProfile()
		{
			profilePanel = BuildPanel("Profile", bgSprite, new Color(0.04f, 0.04f, 0.06f));
			AddHeader(profilePanel.transform, "PROFILE");

			// Name field
			AddText(profilePanel.transform, "Name", 24, new Vector2(0.5f, 0.5f), new Vector2(-260f, 170f), TextAnchor.MiddleLeft);
			var field = MakeInput(profilePanel.transform, new Vector2(120f, 170f), PlayerPrefs.GetString(K_Name, "Guest"));
			field.onEndEdit.AddListener(s => { PlayerPrefs.SetString(K_Name, string.IsNullOrWhiteSpace(s) ? "Guest" : s.Trim()); PlayerPrefs.Save(); });

			int runs = PlayerPrefs.GetInt(K_Runs, 0), deaths = PlayerPrefs.GetInt(K_Deaths, 0), best = PlayerPrefs.GetInt(K_Best, 0);
			AddText(profilePanel.transform, $"Runs played:   {runs}", 26, new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), TextAnchor.MiddleCenter);
			AddText(profilePanel.transform, $"Deaths:        {deaths}", 26, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), TextAnchor.MiddleCenter);
			AddText(profilePanel.transform, $"Best floor:    {(best > 0 ? best.ToString() : "-")}", 26, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), TextAnchor.MiddleCenter);

			MakeButton(profilePanel.transform, "RESET STATS", new Vector2(0f, -150f), () =>
			{
				PlayerPrefs.SetInt(K_Runs, 0); PlayerPrefs.SetInt(K_Deaths, 0); PlayerPrefs.SetInt(K_Best, 0); PlayerPrefs.Save();
				// Rebuild to refresh numbers.
				Destroy(profilePanel); BuildProfile(); GoProfile();
			}, width: 360f);
			MakeButton(profilePanel.transform, "BACK", new Vector2(0f, -250f), GoMain);
		}

		void BuildHowTo()
		{
			howToPanel = BuildPanel("HowTo", bgSprite, new Color(0.04f, 0.04f, 0.06f));
			AddHeader(howToPanel.transform, "HOW TO PLAY");

			var objLabel = AddText(howToPanel.transform, "OBJECTIVE", 22, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), TextAnchor.MiddleCenter);
			objLabel.color = new Color(0.95f, 0.55f, 0.45f); objLabel.fontStyle = FontStyle.Bold;
			var obj = AddText(howToPanel.transform,
				"Explore the building and photograph the evidence on each floor. Find the keys,\nride the elevator up — then escape by helicopter from the roof.",
				24, new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), TextAnchor.MiddleCenter);
			obj.rectTransform.sizeDelta = new Vector2(1500f, 80f);

			var ctrlLabel = AddText(howToPanel.transform, "CONTROLS", 22, new Vector2(0.5f, 0.5f), new Vector2(0f, 180f), TextAnchor.MiddleCenter);
			ctrlLabel.color = new Color(0.95f, 0.55f, 0.45f); ctrlLabel.fontStyle = FontStyle.Bold;

			float ry = 130f, rs = -44f; int i = 0;
			AddRow(howToPanel.transform, "WASD / Arrows",  "Move",                              ry + rs * i++);
			AddRow(howToPanel.transform, "Mouse",          "Look around",                       ry + rs * i++);
			AddRow(howToPanel.transform, "Left Ctrl",      "Crouch",                            ry + rs * i++);
			AddRow(howToPanel.transform, "E",              "Interact  /  use elevator  /  hide", ry + rs * i++);
			AddRow(howToPanel.transform, "F",              "Flashlight",                        ry + rs * i++);
			AddRow(howToPanel.transform, "C  /  Left-Click", "Raise camera  /  take photo",     ry + rs * i++);
			AddRow(howToPanel.transform, "Tab",            "Journal  /  evidence",              ry + rs * i++);
			AddRow(howToPanel.transform, "G",              "Throw bait",                        ry + rs * i++);
			AddRow(howToPanel.transform, "Esc",            "Pause",                             ry + rs * i++);
			AddRow(howToPanel.transform, "R",              "Reload  /  restart when caught",    ry + rs * i++);

			var rule = AddText(howToPanel.transform,
				"ONE LIFE.  If it catches you, you die — press R to wake and try again.",
				24, new Vector2(0.5f, 0.5f), new Vector2(0f, ry + rs * i - 24f), TextAnchor.MiddleCenter);
			rule.color = new Color(0.85f, 0.3f, 0.28f); rule.fontStyle = FontStyle.Bold;
			rule.rectTransform.sizeDelta = new Vector2(1500f, 60f);

			MakeButton(howToPanel.transform, "BACK", new Vector2(0f, -430f), GoMain);
		}

		void AddRow(Transform parent, string key, string action, float y)
		{
			var k = new GameObject("Key"); k.transform.SetParent(parent, false);
			var krt = k.AddComponent<RectTransform>();
			krt.anchorMin = krt.anchorMax = new Vector2(0.5f, 0.5f); krt.pivot = new Vector2(1f, 0.5f);
			krt.sizeDelta = new Vector2(460f, 40f); krt.anchoredPosition = new Vector2(-26f, y);
			var kt = k.AddComponent<Text>();
			kt.font = font; kt.text = key; kt.fontSize = 24; kt.fontStyle = FontStyle.Bold;
			kt.alignment = TextAnchor.MiddleRight; kt.color = new Color(0.95f, 0.55f, 0.45f); kt.raycastTarget = false;

			var a = new GameObject("Action"); a.transform.SetParent(parent, false);
			var art = a.AddComponent<RectTransform>();
			art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f); art.pivot = new Vector2(0f, 0.5f);
			art.sizeDelta = new Vector2(640f, 40f); art.anchoredPosition = new Vector2(26f, y);
			var at = a.AddComponent<Text>();
			at.font = font; at.text = action; at.fontSize = 24;
			at.alignment = TextAnchor.MiddleLeft; at.color = new Color(0.88f, 0.86f, 0.84f); at.raycastTarget = false;
		}

		// ─────────────────────────── PROCEDURAL ART ───────────────────────────
		// Original, generated in-engine — no external files, no licensing. Dark, foggy, faint red.
		static Sprite MakeBackground(int w, int h, bool splash)
		{
			var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
			var px = new Color[w * h];
			Vector2 c = new Vector2(w * 0.5f, h * 0.5f);
			float maxD = Mathf.Sqrt(c.x * c.x + c.y * c.y);
			float seed = splash ? 31.7f : 4.3f;

			for (int y = 0; y < h; y++)
			for (int x = 0; x < w; x++)
			{
				float vY = (float)y / h;                                   // 0 bottom .. 1 top
				// Base: a near-black blue-grey, darker toward the top.
				Color col = Color.Lerp(new Color(0.07f, 0.07f, 0.10f), new Color(0.015f, 0.015f, 0.03f), vY);

				// Layered fog/grunge via two Perlin octaves.
				float n = Mathf.PerlinNoise(x * 0.018f + seed, y * 0.018f) * 0.6f
				        + Mathf.PerlinNoise(x * 0.055f, y * 0.055f + seed) * 0.4f;
				float fog = (n - 0.5f) * (splash ? 0.05f : 0.075f);
				col.r += fog; col.g += fog; col.b += fog;

				// Menu only: a faint red glow rising from the bottom-centre (dread).
				if (!splash)
				{
					float dx = (x - c.x) / (w * 0.5f);
					float fromBottom = vY;
					float glow = Mathf.Clamp01(1f - Mathf.Abs(dx) * 1.5f) * Mathf.Clamp01(1f - fromBottom * 1.7f);
					col.r += glow * 0.11f; col.g += glow * 0.012f;
				}

				// Vignette — pull the edges into darkness.
				float d = Vector2.Distance(new Vector2(x, y), c) / maxD;
				float vig = Mathf.Clamp01(1f - Mathf.Pow(d, splash ? 1.5f : 1.9f) * (splash ? 1.5f : 1.15f));
				col.r *= vig; col.g *= vig; col.b *= vig;
				col.a = 1f;
				px[y * w + x] = col;
			}
			tex.SetPixels(px); tex.Apply();
			return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
		}

		static Sprite MakeButton()
		{
			int w = 64, h = 36, b = 14;
			var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
			var px = new Color[w * h];
			for (int y = 0; y < h; y++)
			for (int x = 0; x < w; x++)
			{
				// Dark weathered plate, slightly lighter at the top (subtle bevel).
				float vY = (float)y / h;
				Color col = Color.Lerp(new Color(0.07f, 0.07f, 0.10f), new Color(0.13f, 0.12f, 0.15f), vY);
				// Faint red glow toward the edges.
				float edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
				float border = Mathf.Clamp01(1f - edge / (float)b);
				col.r += border * 0.30f; col.g += border * 0.04f; col.b += border * 0.04f;
				col.a = 0.93f;
				px[y * w + x] = col;
			}
			tex.SetPixels(px); tex.Apply();
			return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
		}

		// ─────────────────────────── WIDGET HELPERS ───────────────────────────
		static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }

		void AddLogo(Transform parent, Vector2 pos, float scale, bool anchorTop = false)
		{
			var go = new GameObject("Logo"); go.transform.SetParent(parent, false);
			var rt = go.AddComponent<RectTransform>();
			rt.anchorMin = rt.anchorMax = new Vector2(0.5f, anchorTop ? 1f : 0.5f);
			rt.pivot = new Vector2(0.5f, anchorTop ? 1f : 0.5f);
			rt.anchoredPosition = pos;
			if (logoSprite != null)
			{
				var img = go.AddComponent<Image>();
				img.sprite = logoSprite; img.preserveAspect = true;
				rt.sizeDelta = new Vector2(720f * scale, 405f * scale);
			}
			else
			{
				// Text fallback title. (No Image added above, so Text is the sole Graphic.)
				var t = go.AddComponent<Text>();
				t.font = font; t.text = "WHISPERING\nSHADOWS"; t.fontSize = Mathf.RoundToInt(80 * scale);
				t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = new Color(0.92f, 0.9f, 0.88f);
				rt.sizeDelta = new Vector2(900f, 320f);
				var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0.4f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(3, -3);
			}
		}

		void AddHeader(Transform parent, string text)
		{
			var t = AddText(parent, text, 54, new Vector2(0.5f, 1f), new Vector2(0f, -90f), TextAnchor.MiddleCenter);
			t.fontStyle = FontStyle.Bold; t.color = new Color(0.92f, 0.9f, 0.88f);
			var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0.4f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2, -2);
		}

		Text AddText(Transform parent, string text, int size, Vector2 anchor, Vector2 pos, TextAnchor align)
		{
			var go = new GameObject("Text"); go.transform.SetParent(parent, false);
			var rt = go.AddComponent<RectTransform>();
			rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor;
			rt.sizeDelta = new Vector2(900f, 80f); rt.anchoredPosition = pos;
			var t = go.AddComponent<Text>();
			t.font = font; t.text = text; t.fontSize = size; t.alignment = align;
			t.color = new Color(0.9f, 0.88f, 0.86f); t.raycastTarget = false;
			return t;
		}

		Button MakeButton(Transform parent, string label, Vector2 pos, System.Action onClick, float width = 420f)
		{
			var go = new GameObject("Btn_" + label); go.transform.SetParent(parent, false);
			var rt = go.AddComponent<RectTransform>();
			rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
			rt.sizeDelta = new Vector2(width, 74f); rt.anchoredPosition = pos;

			var img = go.AddComponent<Image>();
			if (btnSprite != null) { img.sprite = btnSprite; img.type = Image.Type.Sliced; img.color = Color.white; }
			else img.color = new Color(0.12f, 0.12f, 0.16f, 0.92f);

			var btn = go.AddComponent<Button>();
			btn.targetGraphic = img;
			var cb = btn.colors;
			cb.normalColor = Color.white; cb.highlightedColor = new Color(1f, 0.55f, 0.45f);
			cb.pressedColor = new Color(0.8f, 0.3f, 0.25f); cb.selectedColor = new Color(1f, 0.7f, 0.6f);
			cb.fadeDuration = 0.08f; btn.colors = cb;
			btn.onClick.AddListener(() => onClick?.Invoke());

			var tgo = new GameObject("Label"); tgo.transform.SetParent(go.transform, false);
			Stretch(tgo.AddComponent<RectTransform>());
			var t = tgo.AddComponent<Text>();
			t.font = font; t.text = label; t.fontSize = 30; t.fontStyle = FontStyle.Bold;
			t.alignment = TextAnchor.MiddleCenter; t.color = new Color(0.95f, 0.92f, 0.9f); t.raycastTarget = false;

			// Hover/click feedback: subtle scale-up + UI sounds. Makes the menu feel responsive.
			go.AddComponent<WSButtonFX>().Init(sfx, hoverClip, clickClip);
			return btn;
		}

		// ─────────────────────────── PROCEDURAL UI SOUND ───────────────────────────
		// Short, dry, low-key sounds built in-engine so the menu reacts to input without shipping audio files.
		static AudioClip MakeClickClip()
		{
			const int sr = 44100; int n = sr / 13;          // ~77 ms
			var data = new float[n];
			for (int i = 0; i < n; i++)
			{
				float ti = (float)i / sr;
				float env = Mathf.Exp(-ti * 34f);
				float body = Mathf.Sin(2f * Mathf.PI * 170f * ti) * 0.6f + (Random.value * 2f - 1f) * 0.4f;
				data[i] = body * env * 0.5f;
			}
			var c = AudioClip.Create("ui_click", n, 1, sr, false); c.SetData(data, 0); return c;
		}

		static AudioClip MakeHoverClip()
		{
			const int sr = 44100; int n = sr / 20;          // ~50 ms
			var data = new float[n];
			for (int i = 0; i < n; i++)
			{
				float ti = (float)i / sr;
				float env = Mathf.Exp(-ti * 52f);
				data[i] = Mathf.Sin(2f * Mathf.PI * 430f * ti) * env * 0.16f;
			}
			var c = AudioClip.Create("ui_hover", n, 1, sr, false); c.SetData(data, 0); return c;
		}

		Slider AddSlider(Transform parent, string label, float y, float value, System.Action<float> onChange)
		{
			AddText(parent, label, 24, new Vector2(0.5f, 0.5f), new Vector2(-260f, y), TextAnchor.MiddleLeft);

			var go = new GameObject("Slider_" + label); go.transform.SetParent(parent, false);
			var rt = go.AddComponent<RectTransform>();
			rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
			rt.sizeDelta = new Vector2(360f, 26f); rt.anchoredPosition = new Vector2(160f, y);

			var bg = go.AddComponent<Image>(); bg.color = new Color(0.18f, 0.18f, 0.22f, 0.95f);
			var slider = go.AddComponent<Slider>();

			var fillArea = new GameObject("Fill Area"); fillArea.transform.SetParent(go.transform, false);
			var fart = fillArea.AddComponent<RectTransform>(); Stretch(fart); fart.offsetMin = new Vector2(4, 4); fart.offsetMax = new Vector2(-4, -4);
			var fill = new GameObject("Fill"); fill.transform.SetParent(fillArea.transform, false);
			var frt = fill.AddComponent<RectTransform>(); frt.anchorMin = new Vector2(0, 0); frt.anchorMax = new Vector2(1, 1); frt.sizeDelta = Vector2.zero;
			var fimg = fill.AddComponent<Image>(); fimg.color = new Color(0.85f, 0.3f, 0.25f, 0.95f);

			var handle = new GameObject("Handle"); handle.transform.SetParent(go.transform, false);
			var hrt = handle.AddComponent<RectTransform>(); hrt.sizeDelta = new Vector2(18f, 30f);
			var himg = handle.AddComponent<Image>(); himg.color = new Color(0.95f, 0.92f, 0.9f);

			slider.fillRect = frt; slider.handleRect = hrt; slider.targetGraphic = himg;
			slider.minValue = 0f; slider.maxValue = 1f; slider.value = value;
			slider.onValueChanged.AddListener(v => onChange?.Invoke(v));
			return slider;
		}

		InputField MakeInput(Transform parent, Vector2 pos, string value)
		{
			var go = new GameObject("Input"); go.transform.SetParent(parent, false);
			var rt = go.AddComponent<RectTransform>();
			rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
			rt.sizeDelta = new Vector2(320f, 56f); rt.anchoredPosition = pos;
			var img = go.AddComponent<Image>(); img.color = new Color(0.16f, 0.16f, 0.2f, 0.95f);

			var tgo = new GameObject("Text"); tgo.transform.SetParent(go.transform, false);
			var trt = tgo.AddComponent<RectTransform>(); Stretch(trt); trt.offsetMin = new Vector2(12, 4); trt.offsetMax = new Vector2(-12, -4);
			var txt = tgo.AddComponent<Text>(); txt.font = font; txt.fontSize = 26; txt.alignment = TextAnchor.MiddleLeft; txt.color = new Color(0.95f, 0.92f, 0.9f);
			txt.supportRichText = false;

			var input = go.AddComponent<InputField>();
			input.textComponent = txt; input.text = value; input.characterLimit = 16;
			return input;
		}
	}

	/// <summary>
	/// Per-button feedback: a subtle scale-up on hover plus hover/click UI sounds. Added at runtime by
	/// WSMenu.MakeButton; reads the live SFX volume from PlayerPrefs so the Settings slider applies instantly.
	/// </summary>
	public class WSButtonFX : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
	{
		const string K_Sfx = "WS_Sfx";
		AudioSource sfx; AudioClip hover, click; Button btn; Vector3 baseScale;

		public void Init(AudioSource s, AudioClip hoverClip, AudioClip clickClip)
		{
			sfx = s; hover = hoverClip; click = clickClip;
			btn = GetComponent<Button>();
			baseScale = transform.localScale;
			if (btn != null) btn.onClick.AddListener(() => Play(click));
		}

		public void OnPointerEnter(PointerEventData e)
		{
			if (btn != null && !btn.interactable) return;
			transform.localScale = baseScale * 1.05f;
			Play(hover);
		}

		public void OnPointerExit(PointerEventData e)
		{
			transform.localScale = baseScale;
		}

		void Play(AudioClip c)
		{
			if (sfx == null || c == null) return;
			sfx.PlayOneShot(c, Mathf.Clamp01(PlayerPrefs.GetFloat(K_Sfx, 0.8f)));
		}
	}
}
