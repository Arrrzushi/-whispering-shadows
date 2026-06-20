using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WhisperingShadows.UI
{
	/// <summary>
	/// In-game pause / quit-to-menu, spawned at runtime by WSTransition when the game scene loads. Lives on a
	/// DontDestroyOnLoad object with its OWN canvas (sortingOrder 4000) — it is NOT part of the F4 scene file
	/// and edits nothing inside it. ESC toggles a PAUSED overlay with RESUME / QUIT TO MENU / QUIT GAME.
	///
	/// Cursor is set only on the toggle frame (in LateUpdate, after every Update has run) so it cleanly wins
	/// over GameManager's own ESC cursor-toggle instead of fighting it every frame.
	/// </summary>
	public class WSPause : MonoBehaviour
	{
		static WSPause _instance;

		string menuScene = "MainMenu";
		Canvas canvas;
		GameObject panel;
		Font font;
		bool paused;
		bool applyCursor;

		public static void Spawn(string menuSceneName)
		{
			if (_instance != null) return;
			var go = new GameObject("WSPause");
			DontDestroyOnLoad(go);
			_instance = go.AddComponent<WSPause>();
			_instance.menuScene = menuSceneName;
			_instance.Build();
		}

		void Build()
		{
			font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

			if (FindObjectOfType<EventSystem>() == null)
			{
				var es = new GameObject("EventSystem");
				DontDestroyOnLoad(es);
				es.AddComponent<EventSystem>();
				es.AddComponent<StandaloneInputModule>();
			}

			canvas = gameObject.AddComponent<Canvas>();
			canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			canvas.sortingOrder = 4000;
			var scaler = gameObject.AddComponent<CanvasScaler>();
			scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			scaler.referenceResolution = new Vector2(1920, 1080);
			scaler.matchWidthOrHeight = 0.5f;
			gameObject.AddComponent<GraphicRaycaster>();

			panel = new GameObject("PausePanel");
			panel.transform.SetParent(transform, false);
			var prt = panel.AddComponent<RectTransform>(); Stretch(prt);
			var dim = panel.AddComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.82f); // blocks clicks to the game

			var title = AddText(panel.transform, "PAUSED", 64, new Vector2(0f, 230f));
			title.fontStyle = FontStyle.Bold; title.color = new Color(0.93f, 0.9f, 0.88f);
			var sh = title.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0.4f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2, -2);

			MakeButton(panel.transform, "RESUME",       new Vector2(0f, 70f),   Resume);
			MakeButton(panel.transform, "QUIT TO MENU", new Vector2(0f, -20f),  QuitToMenu);
			MakeButton(panel.transform, "QUIT GAME",    new Vector2(0f, -110f), QuitGame);

			var hint = AddText(panel.transform, "ESC  resume", 20, new Vector2(0f, -210f));
			hint.color = new Color(1f, 1f, 1f, 0.35f);

			panel.SetActive(false);
		}

		void Update()
		{
			// Don't pause on the menu, or while a transition (story / cold-open) is mid-flight.
			if (WSTransition.InProgress) return;
			if (SceneManager.GetActiveScene().name == menuScene) return;

			if (Input.GetKeyDown(KeyCode.Escape))
			{
				if (paused) Resume(); else Pause();
			}
		}

		void LateUpdate()
		{
			if (!applyCursor) return;
			applyCursor = false;
			Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
			Cursor.visible = paused;
		}

		void Pause()
		{
			paused = true; applyCursor = true;
			panel.SetActive(true);
			Time.timeScale = 0f;
		}

		void Resume()
		{
			paused = false; applyCursor = true;
			panel.SetActive(false);
			Time.timeScale = 1f;
		}

		void QuitToMenu()
		{
			Time.timeScale = 1f;
			Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
			_instance = null;
			SceneManager.LoadScene(menuScene);
			Destroy(gameObject);
		}

		void QuitGame()
		{
#if UNITY_EDITOR
			UnityEditor.EditorApplication.isPlaying = false;
#else
			Application.Quit();
#endif
		}

		// ─────────── tiny self-contained widgets (dark theme, red hover) ───────────
		Text AddText(Transform parent, string text, int size, Vector2 pos)
		{
			var go = new GameObject("Text"); go.transform.SetParent(parent, false);
			var rt = go.AddComponent<RectTransform>();
			rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
			rt.sizeDelta = new Vector2(900f, 90f); rt.anchoredPosition = pos;
			var t = go.AddComponent<Text>();
			t.font = font; t.text = text; t.fontSize = size; t.alignment = TextAnchor.MiddleCenter;
			t.color = new Color(0.9f, 0.88f, 0.86f); t.raycastTarget = false;
			return t;
		}

		void MakeButton(Transform parent, string label, Vector2 pos, System.Action onClick)
		{
			var go = new GameObject("Btn_" + label); go.transform.SetParent(parent, false);
			var rt = go.AddComponent<RectTransform>();
			rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
			rt.sizeDelta = new Vector2(420f, 74f); rt.anchoredPosition = pos;

			var img = go.AddComponent<Image>(); img.color = new Color(0.12f, 0.12f, 0.16f, 0.95f);
			var btn = go.AddComponent<Button>(); btn.targetGraphic = img;
			var cb = btn.colors;
			cb.normalColor = Color.white; cb.highlightedColor = new Color(1f, 0.55f, 0.45f);
			cb.pressedColor = new Color(0.8f, 0.3f, 0.25f); cb.fadeDuration = 0.08f; btn.colors = cb;
			btn.onClick.AddListener(() => onClick?.Invoke());

			var tgo = new GameObject("Label"); tgo.transform.SetParent(go.transform, false);
			Stretch(tgo.AddComponent<RectTransform>());
			var t = tgo.AddComponent<Text>();
			t.font = font; t.text = label; t.fontSize = 28; t.fontStyle = FontStyle.Bold;
			t.alignment = TextAnchor.MiddleCenter; t.color = new Color(0.95f, 0.92f, 0.9f); t.raycastTarget = false;
		}

		static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
	}
}
