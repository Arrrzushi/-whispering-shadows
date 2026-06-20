using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WhisperingShadows.UI
{
	/// <summary>
	/// Cinematic front-end loader. Replaces the instant SceneManager.LoadScene cut with a full handoff:
	///   duck music + fade to black → STORY intro (skippable narrative slides) → loading beat →
	///   async-activate the game → cold-open fade-in → ARRIVAL title card (letterbox + location + objective).
	///
	/// Lives on a DontDestroyOnLoad object with its OWN ScreenSpaceOverlay canvas (sortingOrder 5000), so it
	/// survives the scene swap and renders over the game while fading in. It never adds, removes or edits
	/// anything inside the game scene — purely an outer wrapper around the load.
	///
	/// ART AUTO-SWAP (all optional — text-only works out of the box):
	///   Resources/Story/story_1, story_2, …   → full-screen background per story beat (in order)
	///   Resources/Menu/logo                    → used on the loading screen
	/// Edit STORY / arrival text below to tell your tale; drop images in Resources/Story to illustrate it.
	/// </summary>
	public class WSTransition : MonoBehaviour
	{
		const string K_Sfx = "WS_Sfx";

		// ─────────── EDIT YOUR STORY HERE (one entry = one slide; add/remove freely) ───────────
		static readonly string[] STORY =
		{
			"Block Seven was condemned thirteen years ago.\nThe residents were never relocated.\nThey simply stopped being reported.",
			"You came for the story — a photographer chasing\na building that appears on no city record.",
			"The door locked behind you.\nFour floors above, something is awake…\nand it has been waiting for a guest.",
			"Document what you find. The truth is in the evidence.\nReach the roof, and the helicopter,\nbefore it reaches you.",
			"Whatever you hear in the walls…\ndo not answer it.",
		};

		// ─────────── ARRIVAL CARD (shown as you gain control) ───────────
		const string ARRIVAL_TITLE = "BLOCK SEVEN";
		const string ARRIVAL_SUB   = "Ground Floor";
		const string ARRIVAL_OBJ   = "Find the evidence.   Reach the roof.   Survive.";

		static readonly string[] LOADING_TIPS =
		{
			"It hears you breathing.",
			"Don't look back.",
			"Some doors are locked from the inside.",
			"Keep moving — it feeds on the still.",
			"The whispers are not in your head.",
		};

		static bool _busy;

		/// <summary>True while a menu→game transition (story / loading / cold-open) is running.</summary>
		public static bool InProgress => _busy;

		Canvas canvas;
		Image fade;            // full-screen black fader (blocks stray clicks until gameplay begins)
		AudioSource heart;
		AudioSource menuMusic;
		string sceneName;
		bool showStory;

		public static void Begin(string scene, AudioSource menuMusic = null, bool showStory = true)
		{
			if (_busy) return;
			if (!Application.CanStreamedLevelBeLoaded(scene))
			{
				Debug.LogError($"[WSTransition] Scene '{scene}' is not in Build Settings — add it (File ▸ Build Settings).");
				return;
			}
			_busy = true;
			var go = new GameObject("WSTransition");
			DontDestroyOnLoad(go);
			var t = go.AddComponent<WSTransition>();
			t.sceneName = scene;
			t.menuMusic = menuMusic;
			t.showStory = showStory;
			t.BuildCore();
			t.StartCoroutine(t.Run());
		}

		void BuildCore()
		{
			canvas = gameObject.AddComponent<Canvas>();
			canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			canvas.sortingOrder = 5000;
			var scaler = gameObject.AddComponent<CanvasScaler>();
			scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			scaler.referenceResolution = new Vector2(1920, 1080);
			scaler.matchWidthOrHeight = 0.5f;
			gameObject.AddComponent<GraphicRaycaster>();

			// Full-screen black fader. raycastTarget true so clicks don't leak to the game mid-fade.
			var fgo = new GameObject("Fade");
			fgo.transform.SetParent(transform, false);
			Stretch(fgo.AddComponent<RectTransform>());
			fade = fgo.AddComponent<Image>();
			fade.color = new Color(0f, 0f, 0f, 0f);

			// Faint heartbeat bed (the transition owns this; the game's audio is never touched).
			var hb = Resources.Load<AudioClip>("Audio/Player/heartbeat");
			if (hb != null)
			{
				heart = gameObject.AddComponent<AudioSource>();
				heart.clip = hb; heart.loop = true; heart.spatialBlend = 0f; heart.playOnAwake = false; heart.volume = 0f;
			}
		}

		IEnumerator Run()
		{
			float sfx = PlayerPrefs.GetFloat(K_Sfx, 0.8f);
			float hVol = Mathf.Clamp01(sfx * 0.5f);
			float mVol = menuMusic != null ? menuMusic.volume : 0f;

			// 1) Fade to black, duck the menu music out, bring the heartbeat up.
			if (heart != null) heart.Play();
			yield return Fade(0f, 1f, mVol, 0f, 0f, hVol, 0.55f);
			if (menuMusic != null) menuMusic.Stop();

			// 2) Kick off the load now so it streams in behind the story / loading screen.
			var op = SceneManager.LoadSceneAsync(sceneName);
			op.allowSceneActivation = false;

			// 3a) STORY intro (new game only). Skippable. The level loads in the background meanwhile.
			if (showStory)
			{
				yield return StoryRoutine();
				while (op.progress < 0.9f) yield return null;   // ensure the level is actually ready
			}
			// 3b) Otherwise show the atmospheric loading screen held for a minimum beat.
			else
			{
				yield return LoadingRoutine(op);
			}

			// 4) Activate the game scene, then hold the black for a silent beat.
			op.allowSceneActivation = true;
			while (!op.isDone) yield return null;
			WSPause.Spawn("MainMenu");   // in-game ESC pause / quit-to-menu (runtime overlay; never edits F4)
			float hold = 0.5f; while (hold > 0f) { hold -= Time.unscaledDeltaTime; yield return null; }

			// 5) Cold open: slow fade from black into live gameplay, heartbeat fading out with it.
			fade.raycastTarget = false;   // hand input to the game; the arrival card is non-blocking
			yield return Fade(1f, 0f, 0f, 0f, hVol, 0f, 1.4f);

			// 6) Cinematic arrival card over the live game (letterbox + location + objective).
			yield return ArrivalRoutine();

			_busy = false;
			Destroy(gameObject);
		}

		// ─────────────────────────── STORY ───────────────────────────
		IEnumerator StoryRoutine()
		{
			var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

			// Background image (per beat) + scrim + text live in a fading "beat" group.
			var beatGo = new GameObject("StoryBeat"); beatGo.transform.SetParent(transform, false);
			Stretch(beatGo.AddComponent<RectTransform>());
			var beat = beatGo.AddComponent<CanvasGroup>(); beat.alpha = 0f; beat.blocksRaycasts = false;

			var imgGo = new GameObject("StoryImage"); imgGo.transform.SetParent(beatGo.transform, false);
			Stretch(imgGo.AddComponent<RectTransform>());
			var storyImg = imgGo.AddComponent<Image>(); storyImg.color = new Color(1, 1, 1, 0); storyImg.raycastTarget = false;

			var scrimGo = new GameObject("StoryScrim"); scrimGo.transform.SetParent(beatGo.transform, false);
			Stretch(scrimGo.AddComponent<RectTransform>());
			scrimGo.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);

			var txtGo = new GameObject("StoryText"); txtGo.transform.SetParent(beatGo.transform, false);
			var trt = txtGo.AddComponent<RectTransform>();
			trt.anchorMin = new Vector2(0.5f, 0.5f); trt.anchorMax = new Vector2(0.5f, 0.5f); trt.pivot = new Vector2(0.5f, 0.5f);
			trt.sizeDelta = new Vector2(1400f, 500f); trt.anchoredPosition = Vector2.zero;
			var storyText = txtGo.AddComponent<Text>();
			storyText.font = font; storyText.fontSize = 38; storyText.lineSpacing = 1.25f;
			storyText.alignment = TextAnchor.MiddleCenter; storyText.color = new Color(0.92f, 0.9f, 0.88f);
			var sh = txtGo.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2, -2);

			// Persistent skip hint (outside the beat group so it stays put).
			var hintGo = new GameObject("StoryHint"); hintGo.transform.SetParent(transform, false);
			var hrt = hintGo.AddComponent<RectTransform>();
			hrt.anchorMin = new Vector2(0.5f, 0f); hrt.anchorMax = new Vector2(0.5f, 0f); hrt.pivot = new Vector2(0.5f, 0f);
			hrt.sizeDelta = new Vector2(900f, 40f); hrt.anchoredPosition = new Vector2(0f, 50f);
			var hint = hintGo.AddComponent<Text>();
			hint.font = font; hint.fontSize = 20; hint.alignment = TextAnchor.MiddleCenter;
			hint.color = new Color(1f, 1f, 1f, 0.35f); hint.text = "SPACE  ▸  continue          ESC  skip";

			bool skipAll = false;
			for (int i = 0; i < STORY.Length && !skipAll; i++)
			{
				storyText.text = STORY[i];
				var img = Resources.Load<Sprite>($"Story/story_{i + 1}");
				storyImg.sprite = img;
				storyImg.color = new Color(1, 1, 1, img != null ? 1f : 0f);

				// Fade beat in.
				yield return BeatFade(beat, 0f, 1f, 0.6f, () => Advance() || (skipAll = SkipAll()));
				if (skipAll) break;

				// Hold (scales with text length so longer beats read comfortably). Advance/skip cut it short.
				float readT = Mathf.Clamp(2.6f + STORY[i].Length * 0.035f, 3f, 7.5f);
				while (readT > 0f)
				{
					readT -= Time.unscaledDeltaTime;
					if (Advance()) break;
					if (SkipAll()) { skipAll = true; break; }
					yield return null;
				}

				// Fade beat out.
				yield return BeatFade(beat, 1f, 0f, 0.4f, () => false);
			}

			Destroy(beatGo);
			Destroy(hintGo);
		}

		IEnumerator BeatFade(CanvasGroup g, float from, float to, float dur, System.Func<bool> interrupt)
		{
			float t = 0f;
			while (t < dur)
			{
				t += Time.unscaledDeltaTime;
				g.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / dur));
				if (interrupt != null && interrupt()) { g.alpha = to; yield break; }
				yield return null;
			}
			g.alpha = to;
		}

		static bool Advance() => Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0);
		static bool SkipAll() => Input.GetKeyDown(KeyCode.Escape);

		// ─────────────────────────── LOADING (continue / no-story path) ───────────────────────────
		IEnumerator LoadingRoutine(AsyncOperation op)
		{
			var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

			var go = new GameObject("Loading"); go.transform.SetParent(transform, false);
			Stretch(go.AddComponent<RectTransform>());
			var grp = go.AddComponent<CanvasGroup>(); grp.alpha = 0f; grp.blocksRaycasts = false;

			var logo = Resources.Load<Sprite>("Menu/logo");
			var lgo = new GameObject("Logo"); lgo.transform.SetParent(go.transform, false);
			var lrt = lgo.AddComponent<RectTransform>();
			lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f); lrt.pivot = new Vector2(0.5f, 0.5f);
			lrt.anchoredPosition = new Vector2(0f, 120f);
			if (logo != null) { var im = lgo.AddComponent<Image>(); im.sprite = logo; im.preserveAspect = true; lrt.sizeDelta = new Vector2(560f, 315f); }
			else
			{
				var tt = lgo.AddComponent<Text>(); tt.font = font; tt.text = "WHISPERING SHADOWS"; tt.fontSize = 56; tt.fontStyle = FontStyle.Bold;
				tt.alignment = TextAnchor.MiddleCenter; tt.color = new Color(0.9f, 0.88f, 0.86f); lrt.sizeDelta = new Vector2(1200f, 120f);
			}

			var tgo = new GameObject("Tip"); tgo.transform.SetParent(go.transform, false);
			var trt = tgo.AddComponent<RectTransform>();
			trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f); trt.pivot = new Vector2(0.5f, 0.5f);
			trt.anchoredPosition = new Vector2(0f, -50f); trt.sizeDelta = new Vector2(1200f, 60f);
			var tx = tgo.AddComponent<Text>(); tx.font = font; tx.text = LOADING_TIPS[Random.Range(0, LOADING_TIPS.Length)];
			tx.fontSize = 30; tx.fontStyle = FontStyle.Italic; tx.alignment = TextAnchor.MiddleCenter; tx.color = new Color(0.78f, 0.74f, 0.72f);

			var barBg = new GameObject("Bar"); barBg.transform.SetParent(go.transform, false);
			var brt = barBg.AddComponent<RectTransform>();
			brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0f); brt.pivot = new Vector2(0.5f, 0f);
			brt.anchoredPosition = new Vector2(0f, 120f); brt.sizeDelta = new Vector2(640f, 8f);
			barBg.AddComponent<Image>().color = new Color(0.14f, 0.14f, 0.17f, 0.9f);
			var fillGo = new GameObject("Fill"); fillGo.transform.SetParent(barBg.transform, false);
			Stretch(fillGo.AddComponent<RectTransform>());
			var barFill = fillGo.AddComponent<Image>();
			barFill.color = new Color(0.8f, 0.25f, 0.2f, 0.95f);
			barFill.type = Image.Type.Filled; barFill.fillMethod = Image.FillMethod.Horizontal;
			barFill.fillOrigin = (int)Image.OriginHorizontal.Left; barFill.fillAmount = 0f;

			yield return BeatFade(grp, 0f, 1f, 0.3f, () => false);

			float shown = 0f; const float minShow = 2.6f;
			while (true)
			{
				shown += Time.unscaledDeltaTime;
				float p = Mathf.Clamp01(op.progress / 0.9f);
				barFill.fillAmount = Mathf.Max(barFill.fillAmount, Mathf.Min(p, shown / minShow));
				if (op.progress >= 0.9f && shown >= minShow) break;
				yield return null;
			}
			barFill.fillAmount = 1f;
			yield return BeatFade(grp, 1f, 0f, 0.3f, () => false);
			Destroy(go);
		}

		// ─────────────────────────── ARRIVAL ───────────────────────────
		IEnumerator ArrivalRoutine()
		{
			var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

			// Letterbox bars (cinematic). Non-blocking so the player can look around during the card.
			var top = MakeBar(true);
			var bot = MakeBar(false);

			// Title group.
			var grpGo = new GameObject("ArrivalText"); grpGo.transform.SetParent(transform, false);
			Stretch(grpGo.AddComponent<RectTransform>());
			var grp = grpGo.AddComponent<CanvasGroup>(); grp.alpha = 0f; grp.blocksRaycasts = false;

			MakeArrivalText(grpGo.transform, font, ARRIVAL_TITLE, 70, FontStyle.Bold, new Vector2(0f, 30f), new Color(0.93f, 0.9f, 0.88f), red: true);
			MakeArrivalText(grpGo.transform, font, ARRIVAL_SUB, 30, FontStyle.Normal, new Vector2(0f, -34f), new Color(0.78f, 0.74f, 0.72f), red: false);
			MakeArrivalText(grpGo.transform, font, ARRIVAL_OBJ, 24, FontStyle.Italic, new Vector2(0f, -96f), new Color(0.7f, 0.66f, 0.64f), red: false);

			// Bars slide in.
			yield return BarSlide(top, bot, 0f, 110f, 0.5f);
			// Title fades in, holds, fades out.
			yield return BeatFade(grp, 0f, 1f, 0.6f, () => false);
			float hold = 2.6f; while (hold > 0f) { hold -= Time.unscaledDeltaTime; yield return null; }
			yield return BeatFade(grp, 1f, 0f, 0.6f, () => false);
			// Bars retract.
			yield return BarSlide(top, bot, 110f, 0f, 0.5f);
		}

		RectTransform MakeBar(bool top)
		{
			var go = new GameObject(top ? "LetterboxTop" : "LetterboxBottom");
			go.transform.SetParent(transform, false);
			var rt = go.AddComponent<RectTransform>();
			rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
			rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
			rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
			rt.sizeDelta = new Vector2(0f, 0f);
			var img = go.AddComponent<Image>(); img.color = Color.black; img.raycastTarget = false;
			return rt;
		}

		IEnumerator BarSlide(RectTransform top, RectTransform bot, float from, float to, float dur)
		{
			float t = 0f;
			while (t < dur)
			{
				t += Time.unscaledDeltaTime;
				float h = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur)));
				top.sizeDelta = new Vector2(0f, h); bot.sizeDelta = new Vector2(0f, h);
				yield return null;
			}
			top.sizeDelta = new Vector2(0f, to); bot.sizeDelta = new Vector2(0f, to);
		}

		void MakeArrivalText(Transform parent, Font font, string text, int size, FontStyle style, Vector2 pos, Color color, bool red)
		{
			var go = new GameObject("T_" + text); go.transform.SetParent(parent, false);
			var rt = go.AddComponent<RectTransform>();
			rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
			rt.sizeDelta = new Vector2(1500f, 120f); rt.anchoredPosition = pos;
			var t = go.AddComponent<Text>();
			t.font = font; t.text = text; t.fontSize = size; t.fontStyle = style;
			t.alignment = TextAnchor.MiddleCenter; t.color = color; t.raycastTarget = false;
			var sh = go.AddComponent<Shadow>();
			sh.effectColor = red ? new Color(0.4f, 0f, 0f, 0.9f) : new Color(0f, 0f, 0f, 0.85f);
			sh.effectDistance = new Vector2(2, -2);
		}

		// ─────────────────────────── SHARED ───────────────────────────
		IEnumerator Fade(float aFrom, float aTo, float mFrom, float mTo, float hFrom, float hTo, float dur)
		{
			float t = 0f;
			while (t < dur)
			{
				t += Time.unscaledDeltaTime;
				float k = dur > 0f ? Mathf.Clamp01(t / dur) : 1f;
				if (fade != null) { var c = fade.color; c.a = Mathf.Lerp(aFrom, aTo, k); fade.color = c; }
				if (menuMusic != null) menuMusic.volume = Mathf.Lerp(mFrom, mTo, k);
				if (heart != null) heart.volume = Mathf.Lerp(hFrom, hTo, k);
				yield return null;
			}
			if (fade != null) { var c = fade.color; c.a = aTo; fade.color = c; }
			if (menuMusic != null) menuMusic.volume = mTo;
			if (heart != null) heart.volume = hTo;
		}

		static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
	}
}
