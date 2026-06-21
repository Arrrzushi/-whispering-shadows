using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Two-hand inventory HUD. A small "ITEMS [I]" indicator (bottom-left) always shows what you're holding.
/// Press I to open a panel where you can DISCARD an item — it drops at your feet (never through a wall,
/// reusing CodexHeldItemSwap's wall-safe drop). While the panel is open the cursor is freed, look/move is
/// disabled and time is paused so you can click. Built entirely at runtime; reads CodexHeldItemSwap. No
/// scene edits, no asset files.
/// </summary>
[DisallowMultipleComponent]
public class CodexHandInventoryHUD : MonoBehaviour
{
	[SerializeField] private KeyCode toggleKey = KeyCode.I;

	private Canvas canvas;
	private Font font;

	private Image indicatorBg;
	private Text indicatorText;

	private GameObject panel;
	private RectTransform listRoot;

	private bool open;
	private PlayerController player;

	private void Start()
	{
		font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
		player = GetComponent<PlayerController>();
		if (player == null) player = GetComponentInChildren<PlayerController>(true);

		EnsureEventSystem();
		BuildCanvas();
		BuildIndicator();
		BuildPanel();

		CodexHeldItemSwap.OnHandsChanged += RefreshIndicator;
		RefreshIndicator();
	}

	private void OnDestroy()
	{
		CodexHeldItemSwap.OnHandsChanged -= RefreshIndicator;
	}

	private void Update()
	{
		if (WhisperingShadows.UI.WSTransition.InProgress) return;
		if (Input.GetKeyDown(toggleKey))
		{
			if (open) Close();
			else if (Time.timeScale > 0f) Open();   // don't open over another pause (ESC menu / death)
		}
	}

	// ─────────────────────────── OPEN / CLOSE ───────────────────────────
	private void Open()
	{
		open = true;
		RefreshPanel();
		panel.SetActive(true);
		Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
		if (player != null) player.enabled = false;   // stop look/move so the freed cursor can click
		Time.timeScale = 0f;
	}

	private void Close()
	{
		open = false;
		panel.SetActive(false);
		Time.timeScale = 1f;
		if (player != null) player.enabled = true;
		Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
	}

	// ─────────────────────────── BUILD ───────────────────────────
	private void EnsureEventSystem()
	{
		if (FindObjectOfType<EventSystem>() == null)
		{
			var es = new GameObject("EventSystem");
			es.AddComponent<EventSystem>();
			es.AddComponent<StandaloneInputModule>();
		}
	}

	private void BuildCanvas()
	{
		var go = new GameObject("CodexInventoryHUD");
		go.transform.SetParent(transform, false);
		canvas = go.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 900;   // above gameplay HUDs (800/860), below pause (4000) & kill (2000)
		var scaler = go.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920, 1080);
		scaler.matchWidthOrHeight = 0.5f;
		go.AddComponent<GraphicRaycaster>();
	}

	private void BuildIndicator()
	{
		var bg = new GameObject("InvIndicator");
		bg.transform.SetParent(canvas.transform, false);
		var rt = bg.AddComponent<RectTransform>();
		rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f); rt.pivot = new Vector2(0f, 0f);
		rt.anchoredPosition = new Vector2(28f, 28f);
		rt.sizeDelta = new Vector2(300f, 70f);
		indicatorBg = bg.AddComponent<Image>();
		indicatorBg.color = new Color(0.05f, 0.05f, 0.07f, 0.6f);
		indicatorBg.raycastTarget = false;

		var title = AddText(bg.transform, "ITEMS   [ I ]", 18, new Vector2(0f, 1f), new Vector2(14f, -8f), TextAnchor.UpperLeft, 272f);
		title.color = new Color(0.95f, 0.55f, 0.45f, 0.95f); title.fontStyle = FontStyle.Bold;

		indicatorText = AddText(bg.transform, "", 20, new Vector2(0f, 0f), new Vector2(14f, 12f), TextAnchor.LowerLeft, 272f);
		indicatorText.color = new Color(0.92f, 0.9f, 0.88f, 0.95f);
	}

	private void BuildPanel()
	{
		panel = new GameObject("InvPanel");
		panel.transform.SetParent(canvas.transform, false);
		var prt = panel.AddComponent<RectTransform>(); Stretch(prt);
		var dim = panel.AddComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.78f); // blocks clicks to game

		var box = new GameObject("Box"); box.transform.SetParent(panel.transform, false);
		var brt = box.AddComponent<RectTransform>();
		brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f); brt.pivot = new Vector2(0.5f, 0.5f);
		brt.sizeDelta = new Vector2(680f, 560f); brt.anchoredPosition = Vector2.zero;
		box.AddComponent<Image>().color = new Color(0.08f, 0.08f, 0.10f, 0.98f);

		var header = AddText(box.transform, "IN YOUR HANDS", 40, new Vector2(0.5f, 1f), new Vector2(0f, -54f), TextAnchor.MiddleCenter, 640f);
		header.fontStyle = FontStyle.Bold; header.color = new Color(0.93f, 0.9f, 0.88f);
		var sh = header.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0.4f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2, -2);

		var listGo = new GameObject("List"); listGo.transform.SetParent(box.transform, false);
		listRoot = listGo.AddComponent<RectTransform>();
		listRoot.anchorMin = new Vector2(0.5f, 0.5f); listRoot.anchorMax = new Vector2(0.5f, 0.5f); listRoot.pivot = new Vector2(0.5f, 0.5f);
		listRoot.anchoredPosition = new Vector2(0f, 30f); listRoot.sizeDelta = new Vector2(600f, 320f);

		MakeButton(box.transform, "CLOSE   [ I ]", new Vector2(0f, -230f), 320f, Close, accent: false);

		panel.SetActive(false);
	}

	// ─────────────────────────── REFRESH ───────────────────────────
	private void RefreshIndicator()
	{
		if (indicatorText == null) return;
		var s = CodexHeldItemSwap.Instance;
		string held = "—  (empty)";
		if (s != null)
		{
			if (s.HoldingCamera) held = "Camera  (both hands)";
			else
			{
				var parts = new System.Collections.Generic.List<string>();
				if (s.HoldingTorch) parts.Add("Torch");
				if (s.HoldingGun) parts.Add("Gun");
				if (s.HoldingCrossbow) parts.Add("Crossbow");
				held = parts.Count > 0 ? string.Join("  +  ", parts) : "—  (empty)";
			}
		}
		indicatorText.text = held;
	}

	private void RefreshPanel()
	{
		if (listRoot == null) return;
		for (int i = listRoot.childCount - 1; i >= 0; i--)
			Destroy(listRoot.GetChild(i).gameObject);

		var s = CodexHeldItemSwap.Instance;
		float y = 120f; const float step = -96f; int rows = 0;

		if (s != null && s.HoldingCamera)   { AddItemRow("Camera",   "uses both hands",       CodexHeldItemSwap.Slot.Camera,   y + step * rows++); }
		if (s != null && s.HoldingTorch)    { AddItemRow("Torch",    "lights the dark",       CodexHeldItemSwap.Slot.Torch,    y + step * rows++); }
		if (s != null && s.HoldingGun)      { AddItemRow("Gun",      "kills patients",        CodexHeldItemSwap.Slot.Gun,      y + step * rows++); }
		if (s != null && s.HoldingCrossbow) { AddItemRow("Crossbow", "faints the spider",     CodexHeldItemSwap.Slot.Crossbow, y + step * rows++); }

		if (rows == 0)
		{
			var t = AddText(listRoot, "Your hands are empty.", 26, new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, 600f);
			t.color = new Color(0.7f, 0.68f, 0.66f);
		}
	}

	private void AddItemRow(string name, string desc, CodexHeldItemSwap.Slot slot, float y)
	{
		var row = new GameObject("Row_" + name); row.transform.SetParent(listRoot, false);
		var rrt = row.AddComponent<RectTransform>();
		rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.5f); rrt.pivot = new Vector2(0.5f, 0.5f);
		rrt.sizeDelta = new Vector2(600f, 80f); rrt.anchoredPosition = new Vector2(0f, y);
		row.AddComponent<Image>().color = new Color(0.14f, 0.14f, 0.17f, 0.95f);

		var nameT = AddText(row.transform, name, 30, new Vector2(0f, 0.5f), new Vector2(24f, 12f), TextAnchor.LowerLeft, 360f);
		nameT.fontStyle = FontStyle.Bold; nameT.color = new Color(0.95f, 0.92f, 0.9f);
		var descT = AddText(row.transform, desc, 18, new Vector2(0f, 0.5f), new Vector2(24f, -14f), TextAnchor.UpperLeft, 360f);
		descT.color = new Color(0.7f, 0.68f, 0.66f);

		MakeButton(row.transform, "DISCARD", new Vector2(-130f, 0f), 180f, () =>
		{
			var s = CodexHeldItemSwap.Instance;
			if (s != null) s.Discard(slot);
			RefreshPanel();
			RefreshIndicator();
		}, accent: true, anchorRight: true);
	}

	// ─────────────────────────── WIDGETS ───────────────────────────
	private Text AddText(Transform parent, string text, int size, Vector2 anchor, Vector2 pos, TextAnchor align, float width)
	{
		var go = new GameObject("Text"); go.transform.SetParent(parent, false);
		var rt = go.AddComponent<RectTransform>();
		rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor;
		rt.sizeDelta = new Vector2(width, 40f); rt.anchoredPosition = pos;
		var t = go.AddComponent<Text>();
		t.font = font; t.text = text; t.fontSize = size; t.alignment = align;
		t.color = new Color(0.9f, 0.88f, 0.86f); t.raycastTarget = false;
		return t;
	}

	private void MakeButton(Transform parent, string label, Vector2 pos, float width, System.Action onClick, bool accent, bool anchorRight = false)
	{
		var go = new GameObject("Btn_" + label); go.transform.SetParent(parent, false);
		var rt = go.AddComponent<RectTransform>();
		Vector2 a = anchorRight ? new Vector2(1f, 0.5f) : new Vector2(0.5f, 0.5f);
		rt.anchorMin = rt.anchorMax = a; rt.pivot = a;
		rt.sizeDelta = new Vector2(width, 58f); rt.anchoredPosition = pos;

		var img = go.AddComponent<Image>();
		img.color = accent ? new Color(0.45f, 0.12f, 0.10f, 0.95f) : new Color(0.14f, 0.14f, 0.18f, 0.95f);
		var btn = go.AddComponent<Button>(); btn.targetGraphic = img;
		var cb = btn.colors;
		cb.normalColor = Color.white;
		cb.highlightedColor = accent ? new Color(1f, 0.5f, 0.42f) : new Color(1f, 0.7f, 0.6f);
		cb.pressedColor = new Color(0.8f, 0.3f, 0.25f); cb.fadeDuration = 0.08f; btn.colors = cb;
		btn.onClick.AddListener(() => onClick?.Invoke());

		var tgo = new GameObject("Label"); tgo.transform.SetParent(go.transform, false);
		Stretch(tgo.AddComponent<RectTransform>());
		var t = tgo.AddComponent<Text>();
		t.font = font; t.text = label; t.fontSize = 24; t.fontStyle = FontStyle.Bold;
		t.alignment = TextAnchor.MiddleCenter; t.color = new Color(0.95f, 0.92f, 0.9f); t.raycastTarget = false;
	}

	private static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
}
