using UnityEngine;
using UnityEngine.UI;
using WhisperingShadows.Interaction;

/// <summary>
/// World prop "note" in the F2→F3 elevator. Player presses E → fullscreen overlay opens
/// with the note text + optional template image. Press E or Esc to close.
/// </summary>
[DisallowMultipleComponent]
public class CodexElevatorNote : MonoBehaviour, IInteractable
{
	[Header("Note content")]
	[TextArea(2, 8)]
	[SerializeField] private string noteText =
		"FOURTH FLOOR FIRST.\n" +
		"TORCH ON 2.\n" +
		"DON'T LOOK BACK.";

	[Tooltip("Optional template sprite drawn behind the text. Leave null for plain bg.")]
	[SerializeField] private Sprite templateSprite;

	[SerializeField] private string promptOverride = "E to read note";
	[SerializeField] private KeyCode closeKey = KeyCode.Escape;
	[SerializeField] private bool useEToClose = true;

	private static GameObject overlayRoot;
	private static Text overlayText;
	private static Image overlayBg;
	private static Image overlayTemplate;
	private static bool isOpen;
	private static float openedAt;

	public string PromptText => promptOverride;

	public void Interact(GameObject interactor)
	{
		if (isOpen) Close(); else Open();
	}

	private void Update()
	{
		if (!isOpen) return;
		// Guard so the same E press that opened it doesn't immediately close it.
		if (Time.unscaledTime - openedAt < 0.25f) return;
		if (Input.GetKeyDown(closeKey)) Close();
		if (useEToClose && Input.GetKeyDown(KeyCode.E)) Close();
	}

	private void Open()
	{
		EnsureOverlay();
		overlayRoot.SetActive(true);
		if (overlayText != null) overlayText.text = noteText;
		if (overlayTemplate != null)
		{
			overlayTemplate.sprite = templateSprite;
			overlayTemplate.enabled = templateSprite != null;
		}
		isOpen = true;
		openedAt = Time.unscaledTime;
	}

	private void Close()
	{
		if (overlayRoot != null) overlayRoot.SetActive(false);
		isOpen = false;
	}

	private void EnsureOverlay()
	{
		if (overlayRoot != null) return;

		overlayRoot = new GameObject("CodexNoteOverlay");
		DontDestroyOnLoad(overlayRoot);
		var canvas = overlayRoot.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 1500;

		var scaler = overlayRoot.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		overlayRoot.AddComponent<GraphicRaycaster>();

		// Full-screen dim background
		var bgGo = new GameObject("Bg");
		bgGo.transform.SetParent(overlayRoot.transform, false);
		var bgRt = bgGo.AddComponent<RectTransform>();
		bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
		bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
		overlayBg = bgGo.AddComponent<Image>();
		overlayBg.color = new Color(0f, 0f, 0f, 0.78f);

		// Template image (centered)
		var tplGo = new GameObject("Template");
		tplGo.transform.SetParent(overlayRoot.transform, false);
		var trt = tplGo.AddComponent<RectTransform>();
		trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
		trt.pivot = new Vector2(0.5f, 0.5f);
		trt.sizeDelta = new Vector2(700f, 900f);
		trt.anchoredPosition = Vector2.zero;
		overlayTemplate = tplGo.AddComponent<Image>();
		overlayTemplate.color = new Color(1f, 1f, 1f, 0.95f);
		overlayTemplate.preserveAspect = true;
		overlayTemplate.enabled = false;

		// Text
		var txtGo = new GameObject("NoteText");
		txtGo.transform.SetParent(overlayRoot.transform, false);
		var txtRt = txtGo.AddComponent<RectTransform>();
		txtRt.anchorMin = txtRt.anchorMax = new Vector2(0.5f, 0.5f);
		txtRt.pivot = new Vector2(0.5f, 0.5f);
		txtRt.sizeDelta = new Vector2(600f, 480f);
		txtRt.anchoredPosition = Vector2.zero;
		overlayText = txtGo.AddComponent<Text>();
		overlayText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
		                ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
		overlayText.fontSize = 40;
		overlayText.alignment = TextAnchor.MiddleCenter;
		overlayText.color = new Color(0.92f, 0.88f, 0.78f, 1f);
		overlayText.raycastTarget = false;
		overlayText.lineSpacing = 1.2f;

		// "press E to close" hint
		var hintGo = new GameObject("Hint");
		hintGo.transform.SetParent(overlayRoot.transform, false);
		var hrt = hintGo.AddComponent<RectTransform>();
		hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0f);
		hrt.pivot = new Vector2(0.5f, 0f);
		hrt.sizeDelta = new Vector2(600f, 40f);
		hrt.anchoredPosition = new Vector2(0f, 60f);
		var hint = hintGo.AddComponent<Text>();
		hint.font = overlayText.font;
		hint.fontSize = 18;
		hint.alignment = TextAnchor.MiddleCenter;
		hint.color = new Color(1f, 1f, 1f, 0.55f);
		hint.text = "Press E or Esc to close";

		overlayRoot.SetActive(false);
	}
}
