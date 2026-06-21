using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Floor 4 weapon: crossbow. HUD-only (crosshair + loaded-bolt indicator + ammo), no FPS arms —
/// consistent with the torch/gun. Left-click fires a real CodexArrowProjectile that flies + sticks.
/// Bolts make the wall-crawler spider recoil (it can't be killed by weapons), damage F3 patients,
/// and stun demo-ghost brains. R reloads.
/// </summary>
[DisallowMultipleComponent]
public class CodexCrossbowController : MonoBehaviour
{
	[SerializeField] private bool hasCrossbow = false;

	[Header("Ballistics")]
	[SerializeField] private int magazineSize = 5;
	[SerializeField] private int reservesAtPickup = 15;
	[SerializeField] private float arrowSpeed = 38f;
	[SerializeField] private float arrowDamage = 2f;
	[SerializeField] private float fireRate = 1.5f;     // bolts/sec
	[SerializeField] private float reloadDuration = 1.2f;

	[Header("Controls")]
	[SerializeField] private int shootMouseButton = 0;
	[SerializeField] private KeyCode reloadKey = KeyCode.R;

	[Header("Arrow")]
	[Tooltip("Optional bolt prefab. If null, a thin bolt primitive is built at runtime.")]
	[SerializeField] private GameObject arrowPrefab;

	[Header("Audio (Resources)")]
	[SerializeField] private string fireClip = "Audio/Player/gun_fire";
	[SerializeField] private string reloadClipPath = "Audio/Player/gun_reload";
	[SerializeField] private string emptyClipPath = "Audio/Player/gun_empty_click";

	public bool HasCrossbow => hasCrossbow;

	private Camera viewCam;
	private int magazine;
	private int reserves;
	private float nextShotTime;
	private float reloadProgress;
	private bool reloading;
	private bool isHeld;
	private AudioSource sfx;

	public bool IsHeld => isHeld;

	// HUD
	private Canvas hud;
	private Image crosshair;
	private Text ammoText;
	private Text loadedText;
	private Image reloadFill;

	private void Awake()
	{
		viewCam = GetComponentInChildren<Camera>(true);
		if (viewCam == null) viewCam = Camera.main;

		sfx = GetComponent<AudioSource>();
		if (sfx == null) sfx = gameObject.AddComponent<AudioSource>();
		sfx.playOnAwake = false; sfx.spatialBlend = 0f;
	}

	public void GiveCrossbow(GameObject modelRoot)
	{
		hasCrossbow = true;
		if (magazine == 0 && reserves == 0) { magazine = magazineSize; reserves = reservesAtPickup; }

		// HUD-only weapon (like the gun/torch): hide the world crossbow model rather than yanking
		// it into the camera — a world-scale Sketchfab model in front of the camera blocks the view.
		// The crosshair + "loaded" indicator + flying bolt represent the weapon on screen.
		if (modelRoot != null)
		{
			foreach (var l in modelRoot.GetComponentsInChildren<Light>(true)) l.enabled = false;
			foreach (var c in modelRoot.GetComponentsInChildren<Camera>(true)) c.enabled = false;
			modelRoot.SetActive(false);
		}
		// HUD visibility / firing is gated by the held state (SetHeld), so the gun and crossbow can't
		// both be active at once. The inventory equips the crossbow right after this, which calls SetHeld(true).
	}

	/// <summary>Held = active in hand (HUD shown, can fire). Stowed = put away when you switch to the gun.</summary>
	public void SetHeld(bool held)
	{
		isHeld = held;
		if (!held) { reloading = false; if (hud != null) hud.enabled = false; return; }
		EnsureHud();
		if (hud != null) hud.enabled = true;
	}

	private void Update()
	{
		if (!hasCrossbow || !isHeld) return;
		if (hud == null) EnsureHud();

		if (!reloading && IsShootPressedThisFrame() && Time.time >= nextShotTime)
			TryShoot();

		if (!reloading && Input.GetKeyDown(reloadKey) && magazine < magazineSize && reserves > 0)
			StartReload();

		if (reloading)
		{
			reloadProgress += Time.deltaTime / reloadDuration;
			if (reloadProgress >= 1f) FinishReload();
		}

		UpdateHud();
	}

	private void TryShoot()
	{
		if (magazine <= 0) { PlayClip(emptyClipPath, 0.7f); nextShotTime = Time.time + 0.3f; return; }
		magazine--;
		nextShotTime = Time.time + 1f / Mathf.Max(0.1f, fireRate);
		PlayClip(fireClip, 0.9f);

		var cam = viewCam != null ? viewCam : Camera.main;
		if (cam == null) return;

		Vector3 origin = cam.transform.position + cam.transform.forward * 0.5f;
		Vector3 dir = cam.transform.forward;

		GameObject go;
		if (arrowPrefab != null)
		{
			go = Instantiate(arrowPrefab, origin, Quaternion.LookRotation(dir, Vector3.up));
		}
		else
		{
			go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
			go.transform.localScale = new Vector3(0.03f, 0.25f, 0.03f);
			// Cylinder's long axis is Y; rotate so it points along travel (forward).
			go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
			var r = go.GetComponent<Renderer>();
			if (r != null) r.material.color = new Color(0.5f, 0.35f, 0.2f);
			var col = go.GetComponent<Collider>();
			if (col != null) Destroy(col); // the projectile does its own raycast hit test
		}
		go.name = "CrossbowBolt";

		var proj = go.GetComponent<CodexArrowProjectile>();
		if (proj == null) proj = go.AddComponent<CodexArrowProjectile>();
		proj.Launch(origin, dir, transform, arrowSpeed, arrowDamage);
	}

	private void StartReload() { reloading = true; reloadProgress = 0f; PlayClip(reloadClipPath, 0.85f); }

	private void FinishReload()
	{
		int needed = Mathf.Min(magazineSize - magazine, reserves);
		magazine += needed; reserves -= needed;
		reloading = false; reloadProgress = 0f;
	}

	// ── HUD ──
	private void EnsureHud()
	{
		if (hud != null) { hud.enabled = true; return; }

		var go = new GameObject("CodexCrossbowHUD");
		go.transform.SetParent(transform, false);
		hud = go.AddComponent<Canvas>();
		hud.renderMode = RenderMode.ScreenSpaceOverlay;
		hud.sortingOrder = 865;
		var scaler = go.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		go.AddComponent<GraphicRaycaster>();

		// Crosshair (aim) — center.
		var ch = new GameObject("Crosshair"); ch.transform.SetParent(go.transform, false);
		var crt = ch.AddComponent<RectTransform>();
		crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
		crt.sizeDelta = new Vector2(10f, 10f);
		crosshair = ch.AddComponent<Image>();
		crosshair.color = new Color(1f, 1f, 1f, 0.9f);

		// Loaded-bolt indicator (just under the crosshair).
		loadedText = MakeText(go.transform, "Loaded", new Vector2(0.5f, 0.5f), new Vector2(0f, -34f), 20, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.45f, 0.95f));

		// Ammo bottom-right.
		ammoText = MakeText(go.transform, "Ammo", new Vector2(1f, 0f), new Vector2(-40f, 80f), 30, TextAnchor.MiddleRight, new Color(1f, 0.85f, 0.4f, 0.95f));

		// Reload bar under ammo.
		var bg = new GameObject("ReloadBg"); bg.transform.SetParent(go.transform, false);
		var bgrt = bg.AddComponent<RectTransform>();
		bgrt.anchorMin = bgrt.anchorMax = new Vector2(1f, 0f); bgrt.pivot = new Vector2(1f, 0.5f);
		bgrt.sizeDelta = new Vector2(220f, 8f); bgrt.anchoredPosition = new Vector2(-40f, 52f);
		bg.AddComponent<Image>().color = new Color(0.2f, 0.2f, 0.2f, 0.6f);
		var fill = new GameObject("ReloadFill"); fill.transform.SetParent(bg.transform, false);
		var frt = fill.AddComponent<RectTransform>();
		frt.anchorMin = new Vector2(0f, 0f); frt.anchorMax = new Vector2(0f, 1f); frt.pivot = new Vector2(0f, 0.5f);
		frt.sizeDelta = Vector2.zero;
		reloadFill = fill.AddComponent<Image>(); reloadFill.color = new Color(1f, 0.6f, 0.2f, 0.95f);
	}

	private Text MakeText(Transform parent, string name, Vector2 anchor, Vector2 pos, int size, TextAnchor align, Color color)
	{
		var go = new GameObject(name); go.transform.SetParent(parent, false);
		var rt = go.AddComponent<RectTransform>();
		rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
		rt.sizeDelta = new Vector2(320f, 44f); rt.anchoredPosition = pos;
		var t = go.AddComponent<Text>();
		t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
		t.fontSize = size; t.alignment = align; t.color = color; t.raycastTarget = false;
		return t;
	}

	private void UpdateHud()
	{
		if (ammoText != null) ammoText.text = reloading ? "RELOADING…" : $"BOLTS {magazine} / {reserves}";
		if (loadedText != null) loadedText.text = (!reloading && magazine > 0) ? "▲ loaded" : "";
		if (reloadFill != null)
		{
			var parent = reloadFill.rectTransform.parent as RectTransform;
			float w = parent != null ? parent.rect.width : 220f;
			reloadFill.rectTransform.sizeDelta = new Vector2(w * (reloading ? reloadProgress : 0f), reloadFill.rectTransform.sizeDelta.y);
		}
	}

	private bool IsShootPressedThisFrame()
	{
#if ENABLE_INPUT_SYSTEM
		try
		{
			var mouse = UnityEngine.InputSystem.Mouse.current;
			if (mouse != null && shootMouseButton == 0 && mouse.leftButton.wasPressedThisFrame) return true;
		}
		catch { }
#endif
		try { return Input.GetMouseButtonDown(shootMouseButton); } catch { return false; }
	}

	private void PlayClip(string path, float vol)
	{
		if (string.IsNullOrEmpty(path) || sfx == null) return;
		var c = Resources.Load<AudioClip>(path);
		if (c != null) sfx.PlayOneShot(c, vol);
	}
}
