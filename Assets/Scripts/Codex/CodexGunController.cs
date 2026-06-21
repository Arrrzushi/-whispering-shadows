using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD-only gun. No FPS hand model.
/// When held: shows crosshair + ammo "X / Y" + reload bar overlay.
/// Left click to shoot (Physics.Raycast from camera). R to reload.
/// Damages anything with CodexShootableTarget.
/// </summary>
[DisallowMultipleComponent]
public class CodexGunController : MonoBehaviour
{
	[Header("Ballistics")]
	[SerializeField] private int magazineSize = 6;
	[SerializeField] private int reservesAtPickup = 18;
	[SerializeField] private float damagePerShot = 1f;
	[SerializeField] private float fireRate = 3f; // shots per second
	[SerializeField] private float maxShootDistance = 30f;
	[SerializeField] private float reloadDuration = 1.4f;

	[Header("Controls")]
	[SerializeField] private KeyCode reloadKey = KeyCode.R;
	[SerializeField] private int shootMouseButton = 0;

	[Header("Audio (Resources)")]
	[SerializeField] private string fireClip = "Audio/Player/gun_fire";
	[SerializeField] private string emptyClipPath = "Audio/Player/gun_empty_click";
	[SerializeField] private string reloadClipPath = "Audio/Player/gun_reload";
	[SerializeField] private string cockClipPath = "Audio/Player/gun_cock";

	private bool isHeld;
	private int magazine;
	private int reserves;
	private float nextShotTime;
	private float reloadProgress01; // 0..1 when reloading
	private bool reloading;

	private AudioSource sfx;
	private Canvas hudCanvas;
	private Image crosshair;
	private Text ammoText;
	private Image reloadBarFill;

	public bool IsHeld => isHeld;
	public int Magazine => magazine;
	public int Reserves => reserves;

	private void Awake()
	{
		sfx = GetComponent<AudioSource>();
		if (sfx == null) sfx = gameObject.AddComponent<AudioSource>();
		sfx.spatialBlend = 0f;
		sfx.playOnAwake = false;
	}

	public void OnGunPickedUp()
	{
		// First time picking up the gun: load it.
		if (magazine == 0 && reserves == 0)
		{
			magazine = magazineSize;
			reserves = reservesAtPickup;
			PlayClip(cockClipPath, 0.8f);
		}
	}

	public void SetHeld(bool held)
	{
		isHeld = held;
		if (!held)
		{
			reloading = false;
			HideHud();
			return;
		}
		EnsureHud();
	}

	private void Update()
	{
		if (!isHeld) return;

		// Shoot
		if (!reloading && Input.GetMouseButtonDown(shootMouseButton) && Time.time >= nextShotTime)
			TryShoot();

		// Reload
		if (!reloading && Input.GetKeyDown(reloadKey) && magazine < magazineSize && reserves > 0)
			StartReload();

		if (reloading)
		{
			reloadProgress01 += Time.deltaTime / reloadDuration;
			if (reloadProgress01 >= 1f)
				FinishReload();
		}

		UpdateHud();
	}

	private void TryShoot()
	{
		if (magazine <= 0)
		{
			PlayClip(emptyClipPath, 0.7f);
			nextShotTime = Time.time + 0.25f;
			return;
		}

		magazine--;
		nextShotTime = Time.time + 1f / fireRate;
		PlayClip(fireClip, 0.95f);

		var cam = Camera.main;
		if (cam == null) return;

		var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
		if (Physics.Raycast(ray, out var hit, maxShootDistance, ~0, QueryTriggerInteraction.Ignore))
		{
			// Patients (and other shootables) take damage and die.
			var target = hit.collider.GetComponentInParent<CodexShootableTarget>();
			if (target != null)
				target.ApplyHit(damagePerShot, hit.point, hit.normal, gameObject);

			// The F4 spider can't be killed by bullets — it gets knocked back and enraged instead.
			var spider = hit.collider.GetComponentInParent<CodexWallCrawlerGhost>();
			if (spider != null) spider.HitByBullet(transform.position);
		}
	}

	private void StartReload()
	{
		reloading = true;
		reloadProgress01 = 0f;
		PlayClip(reloadClipPath, 0.85f);
	}

	private void FinishReload()
	{
		int needed = Mathf.Min(magazineSize - magazine, reserves);
		magazine += needed;
		reserves -= needed;
		reloading = false;
		reloadProgress01 = 0f;
	}

	// --- HUD ---

	private void EnsureHud()
	{
		if (hudCanvas != null) { hudCanvas.enabled = true; return; }

		var go = new GameObject("CodexGunHUD");
		go.transform.SetParent(transform, false);
		hudCanvas = go.AddComponent<Canvas>();
		hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
		hudCanvas.sortingOrder = 860;

		var scaler = go.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		go.AddComponent<GraphicRaycaster>();

		// Crosshair — center
		var crossGo = new GameObject("Crosshair");
		crossGo.transform.SetParent(go.transform, false);
		var crt = crossGo.AddComponent<RectTransform>();
		crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
		crt.pivot = new Vector2(0.5f, 0.5f);
		crt.sizeDelta = new Vector2(8f, 8f);
		crt.anchoredPosition = Vector2.zero;
		crosshair = crossGo.AddComponent<Image>();
		crosshair.color = new Color(1f, 1f, 1f, 0.9f);

		// Ammo text — bottom-right
		var ammoGo = new GameObject("AmmoText");
		ammoGo.transform.SetParent(go.transform, false);
		var art = ammoGo.AddComponent<RectTransform>();
		art.anchorMin = art.anchorMax = new Vector2(1f, 0f);
		art.pivot = new Vector2(1f, 0.5f);
		art.sizeDelta = new Vector2(300f, 50f);
		art.anchoredPosition = new Vector2(-40f, 80f);
		ammoText = ammoGo.AddComponent<Text>();
		ammoText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
		             ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
		ammoText.fontSize = 32;
		ammoText.alignment = TextAnchor.MiddleRight;
		ammoText.color = new Color(1f, 0.85f, 0.4f, 0.95f);
		ammoText.raycastTarget = false;

		// Reload bar — under ammo
		var barBg = new GameObject("ReloadBarBg");
		barBg.transform.SetParent(go.transform, false);
		var bgrt = barBg.AddComponent<RectTransform>();
		bgrt.anchorMin = bgrt.anchorMax = new Vector2(1f, 0f);
		bgrt.pivot = new Vector2(1f, 0.5f);
		bgrt.sizeDelta = new Vector2(220f, 8f);
		bgrt.anchoredPosition = new Vector2(-40f, 50f);
		var bgImg = barBg.AddComponent<Image>();
		bgImg.color = new Color(0.2f, 0.2f, 0.2f, 0.6f);

		var barFill = new GameObject("ReloadBarFill");
		barFill.transform.SetParent(barBg.transform, false);
		var frt = barFill.AddComponent<RectTransform>();
		frt.anchorMin = new Vector2(0f, 0f);
		frt.anchorMax = new Vector2(0f, 1f);
		frt.pivot = new Vector2(0f, 0.5f);
		frt.sizeDelta = new Vector2(0f, 0f);
		frt.anchoredPosition = Vector2.zero;
		reloadBarFill = barFill.AddComponent<Image>();
		reloadBarFill.color = new Color(1f, 0.6f, 0.2f, 0.95f);
	}

	private void UpdateHud()
	{
		if (ammoText != null)
			ammoText.text = reloading ? "RELOADING…" : $"{magazine} / {reserves}";

		if (reloadBarFill != null)
		{
			var rt = reloadBarFill.rectTransform;
			var parentRt = rt.parent as RectTransform;
			float w = parentRt != null ? parentRt.rect.width : 220f;
			rt.sizeDelta = new Vector2(w * (reloading ? reloadProgress01 : 0f), rt.sizeDelta.y);
		}
	}

	private void HideHud()
	{
		if (hudCanvas != null) hudCanvas.enabled = false;
	}

	private void PlayClip(string path, float vol)
	{
		if (string.IsNullOrEmpty(path) || sfx == null) return;
		var c = Resources.Load<AudioClip>(path);
		if (c != null) sfx.PlayOneShot(c, vol);
	}
}
