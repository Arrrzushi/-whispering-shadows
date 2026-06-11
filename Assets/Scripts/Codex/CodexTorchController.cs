using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD-only torch. No FPS hand model.
/// When held: spawns a spot Light on Main Camera + draws battery % overlay.
/// Toggle: F key (matches existing Flashlight.cs convention).
/// Drains battery while ON.
/// </summary>
[DisallowMultipleComponent]
public class CodexTorchController : MonoBehaviour
{
	[Header("Light")]
	[SerializeField] private float spotAngle = 55f;
	[SerializeField] private float lightRange = 18f;
	[SerializeField] private float lightIntensity = 2.4f;
	[SerializeField] private Color lightColor = new Color(1f, 0.95f, 0.78f);

	[Header("Battery")]
	[SerializeField] private float maxBattery = 100f;
	[SerializeField] private float drainPerSecond = 0.6f; // ~167s = ~2.8 min full charge
	[SerializeField] private float battery = 100f;

	[Header("Controls")]
	[SerializeField] private KeyCode toggleKey = KeyCode.F;

	private bool isHeld;
	private bool isOn;
	private Light torchLight;
	private Camera attachedCam;
	private AudioSource sfx;

	// HUD
	private Canvas hudCanvas;
	private Text batteryText;
	private Image batteryBar;

	public bool IsHeld => isHeld;
	public bool IsOn => isOn;
	public float BatteryPercent => battery;

	private void Awake()
	{
		sfx = GetComponent<AudioSource>();
		if (sfx == null) sfx = gameObject.AddComponent<AudioSource>();
		sfx.spatialBlend = 0f;
		sfx.playOnAwake = false;
	}

	public void SetHeld(bool held)
	{
		isHeld = held;

		if (!held)
		{
			SetOn(false);
			DestroyLight();
			HideHud();
			return;
		}

		EnsureLight();
		EnsureHud();
		SetOn(true);
		PlayClip("Audio/Player/torch_click_on", 0.7f);
	}

	private void Update()
	{
		if (!isHeld) return;

		if (Input.GetKeyDown(toggleKey))
			SetOn(!isOn);

		if (isOn)
		{
			battery = Mathf.Max(0f, battery - drainPerSecond * Time.deltaTime);
			if (battery <= 0f) SetOn(false);
		}

		if (batteryText != null)
			batteryText.text = $"TORCH  {Mathf.RoundToInt(battery)}%";
		if (batteryBar != null)
		{
			var rt = batteryBar.rectTransform;
			rt.localScale = new Vector3(Mathf.Clamp01(battery / maxBattery), 1f, 1f);
			batteryBar.color = battery < 20f
				? new Color(1f, 0.3f, 0.2f, 0.85f)
				: new Color(1f, 0.9f, 0.4f, 0.85f);
		}
	}

	private void SetOn(bool on)
	{
		isOn = on && battery > 0f;
		if (torchLight != null) torchLight.enabled = isOn;
		PlayClip(isOn ? "Audio/Player/torch_click_on" : "Audio/Player/torch_click_off", 0.6f);
	}

	private void EnsureLight()
	{
		var cam = Camera.main;
		if (cam == null) return;
		attachedCam = cam;

		// If we previously parented a torch light, reuse it.
		var existing = cam.transform.Find("CodexTorchLight");
		if (existing != null)
			torchLight = existing.GetComponent<Light>();

		if (torchLight == null)
		{
			var go = new GameObject("CodexTorchLight");
			go.transform.SetParent(cam.transform, false);
			go.transform.localPosition = Vector3.zero;
			go.transform.localRotation = Quaternion.identity;
			torchLight = go.AddComponent<Light>();
		}

		torchLight.type = LightType.Spot;
		torchLight.spotAngle = spotAngle;
		torchLight.range = lightRange;
		torchLight.intensity = lightIntensity;
		torchLight.color = lightColor;
		// NO shadows. The scene's URP shadow atlas is already saturated by the building point
		// lights (URP logs "too many shadowed additional punctual lights" every frame). Adding
		// a shadow-casting spot here corrupts the atlas and renders as flashing artifacts.
		torchLight.shadows = LightShadows.None;
	}

	private void DestroyLight()
	{
		if (torchLight != null)
		{
			Destroy(torchLight.gameObject);
			torchLight = null;
		}
	}

	private void EnsureHud()
	{
		if (hudCanvas != null) { hudCanvas.enabled = true; return; }

		var go = new GameObject("CodexTorchHUD");
		go.transform.SetParent(transform, false);
		hudCanvas = go.AddComponent<Canvas>();
		hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
		hudCanvas.sortingOrder = 850;

		var scaler = go.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		go.AddComponent<GraphicRaycaster>();

		// Battery text — bottom-left
		batteryText = CreateText("BatteryText", go.transform, new Vector2(0f, 0f), new Vector2(140f, 50f), 22, new Color(1f, 0.95f, 0.7f, 0.9f));
		batteryText.alignment = TextAnchor.MiddleLeft;

		// Battery bar — under text
		var barGo = new GameObject("BatteryBar");
		barGo.transform.SetParent(go.transform, false);
		var rt = barGo.AddComponent<RectTransform>();
		rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
		rt.pivot = new Vector2(0f, 0.5f);
		rt.sizeDelta = new Vector2(200f, 6f);
		rt.anchoredPosition = new Vector2(40f, 30f);
		batteryBar = barGo.AddComponent<Image>();
		batteryBar.color = new Color(1f, 0.9f, 0.4f, 0.85f);
	}

	private void HideHud()
	{
		if (hudCanvas != null) hudCanvas.enabled = false;
	}

	private Text CreateText(string name, Transform parent, Vector2 anchor, Vector2 offset, int size, Color color)
	{
		var go = new GameObject(name);
		go.transform.SetParent(parent, false);
		var rt = go.AddComponent<RectTransform>();
		rt.anchorMin = rt.anchorMax = anchor;
		rt.pivot = new Vector2(0f, 0.5f);
		rt.sizeDelta = new Vector2(300f, 50f);
		rt.anchoredPosition = offset + new Vector2(40f, 60f);

		var t = go.AddComponent<Text>();
		t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
		      ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
		t.fontSize = size;
		t.color = color;
		t.raycastTarget = false;
		return t;
	}

	private void PlayClip(string resourcePath, float vol)
	{
		if (sfx == null) return;
		var clip = Resources.Load<AudioClip>(resourcePath);
		if (clip != null) sfx.PlayOneShot(clip, vol);
	}
}
