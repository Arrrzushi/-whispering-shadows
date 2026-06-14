using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using WhisperingShadows.Interaction;

/// <summary>
/// Floor 4 feeding bowl. Bring meat (CodexMeatHolder), stand near the bowl, press E to feed:
/// a 3-second feed animation (progress ring) plays, one meat is consumed and dropped into the bowl,
/// and the bowl becomes an active LURE for 15 seconds — the wall-crawler spider abandons its chase,
/// comes to the bowl, and feeds, buying the player time.
///
/// Place this on a bowl prop in an F4 hallway corner. Self-contained; reads the player's
/// CodexMeatHolder and exposes a static Active lure that CodexWallCrawlerGhost polls.
/// </summary>
[DisallowMultipleComponent]
public class CodexFeedingBowl : MonoBehaviour, IInteractable
{
	/// <summary>The bowl currently luring the spider (null if none). The spider polls this.</summary>
	public static CodexFeedingBowl Active { get; private set; }

	[Header("Timing")]
	[Tooltip("Seconds the player must feed before the meat is placed.")]
	[SerializeField] private float feedSeconds = 3f;
	[Tooltip("Seconds the spider stays distracted at the bowl after feeding.")]
	[SerializeField] private float lureSeconds = 15f;
	[Tooltip("Player must stay within this distance of the bowl or the feed cancels.")]
	[SerializeField] private float feedRange = 3.5f;

	[Header("Optional visuals")]
	[Tooltip("A meat model that becomes visible in the bowl once fed (optional).")]
	[SerializeField] private GameObject meatInBowlVisual;

	public bool IsLuring { get; private set; }
	public Vector3 EatPoint => transform.position;

	private bool feeding;
	private float lureTimer;
	private CodexMeatHolder holderCache;

	// HUD
	private Canvas hud;
	private Image ringBg;
	private Image ringFill;
	private Text label;

	public string PromptText
	{
		get
		{
			if (feeding) return "Feeding…";
			if (IsLuring) return "Bowl is full";
			var h = Holder();
			if (h != null && h.MeatCount > 0) return "Press E to feed the bowl (3s)";
			return "Bring meat to feed";
		}
	}

	private void Awake()
	{
		if (meatInBowlVisual != null) meatInBowlVisual.SetActive(false);
	}

	private CodexMeatHolder Holder()
	{
		if (holderCache == null) holderCache = FindObjectOfType<CodexMeatHolder>();
		return holderCache;
	}

	public void Interact(GameObject interactor)
	{
		if (feeding || IsLuring) return;

		var h = interactor != null ? interactor.GetComponent<CodexMeatHolder>() : null;
		if (h == null) h = Holder();
		if (h == null || h.MeatCount <= 0) return;

		StartCoroutine(FeedRoutine(h));
	}

	private IEnumerator FeedRoutine(CodexMeatHolder h)
	{
		feeding = true;
		EnsureHud();
		hud.enabled = true;

		Transform p = h.transform;
		float t = 0f;
		while (t < feedSeconds)
		{
			// Cancel if the player walks away mid-feed.
			if (p != null && Vector3.Distance(p.position, transform.position) > feedRange)
			{
				feeding = false;
				if (hud != null) hud.enabled = false;
				yield break;
			}
			t += Time.deltaTime;
			if (ringFill != null) ringFill.fillAmount = Mathf.Clamp01(t / feedSeconds);
			yield return null;
		}

		feeding = false;
		if (hud != null) hud.enabled = false;

		if (h.TryConsume(1))
		{
			if (meatInBowlVisual != null) meatInBowlVisual.SetActive(true);
			BeginLure();
		}
	}

	private void BeginLure()
	{
		IsLuring = true;
		Active = this;
		lureTimer = lureSeconds;
		Debug.Log("[FeedingBowl] Fed — spider lured for " + lureSeconds + "s.");
	}

	private void Update()
	{
		if (!IsLuring) return;
		lureTimer -= Time.deltaTime;
		if (lureTimer <= 0f)
		{
			IsLuring = false;
			if (Active == this) Active = null;
			if (meatInBowlVisual != null) meatInBowlVisual.SetActive(false);
		}
	}

	private void EnsureHud()
	{
		if (hud != null) return;

		var go = new GameObject("CodexFeedHUD");
		go.transform.SetParent(transform, false);
		hud = go.AddComponent<Canvas>();
		hud.renderMode = RenderMode.ScreenSpaceOverlay;
		hud.sortingOrder = 870;
		var scaler = go.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		go.AddComponent<GraphicRaycaster>();

		// Radial progress ring, screen-center.
		var bg = new GameObject("RingBg"); bg.transform.SetParent(go.transform, false);
		var bgrt = bg.AddComponent<RectTransform>();
		bgrt.anchorMin = bgrt.anchorMax = new Vector2(0.5f, 0.5f);
		bgrt.sizeDelta = new Vector2(120f, 120f);
		ringBg = bg.AddComponent<Image>();
		ringBg.sprite = BuiltinKnob();
		ringBg.type = Image.Type.Filled;
		ringBg.fillMethod = Image.FillMethod.Radial360;
		ringBg.fillAmount = 1f;
		ringBg.color = new Color(0f, 0f, 0f, 0.45f);

		var fill = new GameObject("RingFill"); fill.transform.SetParent(go.transform, false);
		var frt = fill.AddComponent<RectTransform>();
		frt.anchorMin = frt.anchorMax = new Vector2(0.5f, 0.5f);
		frt.sizeDelta = new Vector2(120f, 120f);
		ringFill = fill.AddComponent<Image>();
		ringFill.sprite = BuiltinKnob();
		ringFill.type = Image.Type.Filled;
		ringFill.fillMethod = Image.FillMethod.Radial360;
		ringFill.fillClockwise = true;
		ringFill.fillAmount = 0f;
		ringFill.color = new Color(0.95f, 0.4f, 0.3f, 0.95f);

		label = new GameObject("Label").AddComponent<Text>();
		label.transform.SetParent(go.transform, false);
		var lrt = label.rectTransform;
		lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f);
		lrt.sizeDelta = new Vector2(300f, 40f);
		lrt.anchoredPosition = new Vector2(0f, -90f);
		label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
		label.fontSize = 24;
		label.alignment = TextAnchor.MiddleCenter;
		label.color = new Color(1f, 0.9f, 0.8f, 0.95f);
		label.text = "Feeding…";
	}

	private static Sprite BuiltinKnob()
	{
		// "UISprite"/"Knob" are the built-in UI sprites; Knob is round and works well for a radial fill.
		var tex = Resources.GetBuiltinResource<Texture2D>("UI/Skin/Knob.psd");
		if (tex == null) return null;
		return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
	}
}
