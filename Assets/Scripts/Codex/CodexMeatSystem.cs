using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Floor 4 meat system. Three small components in one file:
///  - CodexMeatHolder: how many meat chunks the player holds (separate from main slot).
///  - CodexMeatThrowable: player input — press G to throw a meat forward.
///  - CodexMeatBait: world-space meat after landing. Spider checks for these.
/// </summary>

[DisallowMultipleComponent]
public class CodexMeatHolder : MonoBehaviour
{
	[SerializeField] private int meatCount;
	[SerializeField] private int maxCarry = 6;

	public int MeatCount => meatCount;
	public int MaxCarry => maxCarry;

	private Canvas hud;
	private Text countText;

	private void Start()
	{
		EnsureHud();
		UpdateHud();
	}

	public void AddMeat(int n)
	{
		meatCount = Mathf.Clamp(meatCount + n, 0, maxCarry);
		UpdateHud();
	}

	public bool TryConsume(int n = 1)
	{
		if (meatCount < n) return false;
		meatCount -= n;
		UpdateHud();
		return true;
	}

	private void EnsureHud()
	{
		if (hud != null) return;
		var go = new GameObject("CodexMeatHUD");
		go.transform.SetParent(transform, false);
		hud = go.AddComponent<Canvas>();
		hud.renderMode = RenderMode.ScreenSpaceOverlay;
		hud.sortingOrder = 855;

		var scaler = go.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		go.AddComponent<GraphicRaycaster>();

		var tGo = new GameObject("MeatCountText");
		tGo.transform.SetParent(go.transform, false);
		var rt = tGo.AddComponent<RectTransform>();
		rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
		rt.pivot = new Vector2(0f, 0.5f);
		rt.sizeDelta = new Vector2(220f, 40f);
		rt.anchoredPosition = new Vector2(40f, 130f);
		countText = tGo.AddComponent<Text>();
		countText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
		              ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
		countText.fontSize = 22;
		countText.alignment = TextAnchor.MiddleLeft;
		countText.color = new Color(0.9f, 0.35f, 0.35f, 0.9f);
		countText.raycastTarget = false;
	}

	private void UpdateHud()
	{
		if (countText != null)
			countText.text = $"MEAT  x{meatCount}";
	}
}

[DisallowMultipleComponent]
public class CodexMeatThrowable : MonoBehaviour
{
	[SerializeField] private KeyCode throwKey = KeyCode.G;
	[SerializeField] private float throwForwardForce = 8f;
	[SerializeField] private float throwUpForce = 2.5f;
	[SerializeField] private GameObject meatBaitPrefab;

	private CodexMeatHolder holder;

	private void Awake()
	{
		holder = GetComponent<CodexMeatHolder>();
		if (holder == null) holder = gameObject.AddComponent<CodexMeatHolder>();
	}

	private void Update()
	{
		if (Input.GetKeyDown(throwKey) && holder.MeatCount > 0)
			Throw();
	}

	private void Throw()
	{
		if (!holder.TryConsume(1)) return;

		var cam = Camera.main;
		Vector3 origin = cam != null ? cam.transform.position + cam.transform.forward * 0.6f : transform.position + transform.forward;
		Vector3 forward = cam != null ? cam.transform.forward : transform.forward;

		GameObject bait;
		if (meatBaitPrefab != null)
		{
			bait = Instantiate(meatBaitPrefab, origin, Quaternion.identity);
		}
		else
		{
			bait = GameObject.CreatePrimitive(PrimitiveType.Sphere);
			bait.transform.localScale = new Vector3(0.25f, 0.18f, 0.25f);
			bait.transform.position = origin;
			var r = bait.GetComponent<Renderer>();
			if (r != null) r.material.color = new Color(0.55f, 0.18f, 0.18f);
		}
		bait.name = "ThrownMeat";

		var rb = bait.GetComponent<Rigidbody>();
		if (rb == null) rb = bait.AddComponent<Rigidbody>();
		rb.mass = 0.4f;
		rb.linearVelocity = forward * throwForwardForce + Vector3.up * throwUpForce;

		if (bait.GetComponent<CodexMeatBait>() == null) bait.AddComponent<CodexMeatBait>();
	}
}

[DisallowMultipleComponent]
public class CodexMeatBait : MonoBehaviour
{
	public static readonly List<CodexMeatBait> All = new List<CodexMeatBait>();

	private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
	private void OnDisable() { All.Remove(this); }
}
