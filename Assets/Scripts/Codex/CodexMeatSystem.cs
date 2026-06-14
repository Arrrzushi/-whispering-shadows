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
		rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); // top-left, clear of weapon/torch HUD
		rt.pivot = new Vector2(0f, 1f);
		rt.sizeDelta = new Vector2(520f, 54f);
		rt.anchoredPosition = new Vector2(34f, -120f);
		countText = tGo.AddComponent<Text>();
		countText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
		              ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
		countText.fontSize = 30;
		countText.fontStyle = FontStyle.Bold;
		countText.alignment = TextAnchor.MiddleLeft;
		countText.color = new Color(1f, 0.45f, 0.32f, 1f);
		countText.raycastTarget = false;
		// Dark outline so it reads on any background.
		var sh = tGo.AddComponent<Shadow>();
		sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
		sh.effectDistance = new Vector2(2f, -2f);
	}

	private void UpdateHud()
	{
		if (countText == null) return;
		if (meatCount > 0)
			countText.text = $"MEAT PACKS x{meatCount}   (take to the bowl, press E to feed)";
		else
			countText.text = "";
	}
}

[DisallowMultipleComponent]
public class CodexMeatThrowable : MonoBehaviour
{
	[Header("Controls")]
	[Tooltip("HOLD to aim (a trajectory arc appears), RELEASE to throw the meat along the arc.")]
	[SerializeField] private KeyCode throwKey = KeyCode.G;

	[Header("Throw power")]
	[SerializeField] private float throwForwardForce = 9f;
	[SerializeField] private float throwUpForce = 3f;
	[SerializeField] private GameObject meatBaitPrefab;

	[Header("Aim arc")]
	[SerializeField] private int arcPoints = 34;
	[SerializeField] private float arcTimeStep = 0.06f;
	[SerializeField] private Color arcColor = new Color(0.95f, 0.35f, 0.3f, 0.95f);
	[SerializeField] private float arcWidth = 0.05f;

	private CodexMeatHolder holder;
	private bool aiming;
	private LineRenderer arc;
	private Transform landMarker;

	private void Awake()
	{
		holder = GetComponent<CodexMeatHolder>();
		if (holder == null) holder = gameObject.AddComponent<CodexMeatHolder>();
	}

	private void Update()
	{
		bool have = holder.MeatCount > 0;

		// Begin aiming on key-down (only if we have meat).
		if (have && Input.GetKeyDown(throwKey))
		{
			aiming = true;
			EnsureArc();
		}

		if (!aiming) return;

		// Cancel cleanly if meat ran out.
		if (!have) { EndAim(false); return; }

		DrawArc();

		// Release to throw.
		if (Input.GetKeyUp(throwKey))
			EndAim(true);
	}

	private void GetLaunch(out Vector3 origin, out Vector3 velocity)
	{
		var cam = Camera.main;
		if (cam != null)
		{
			origin = cam.transform.position + cam.transform.forward * 0.6f;
			velocity = cam.transform.forward * throwForwardForce + Vector3.up * throwUpForce;
		}
		else
		{
			origin = transform.position + transform.forward;
			velocity = transform.forward * throwForwardForce + Vector3.up * throwUpForce;
		}
	}

	private void DrawArc()
	{
		if (arc == null) return;
		GetLaunch(out Vector3 origin, out Vector3 v);

		Vector3 g = Physics.gravity;
		Vector3 prev = origin;
		int used = 1;
		arc.positionCount = arcPoints;
		arc.SetPosition(0, origin);
		Vector3 landAt = origin;

		for (int i = 1; i < arcPoints; i++)
		{
			float t = i * arcTimeStep;
			Vector3 p = origin + v * t + 0.5f * g * t * t;
			// Stop the arc where it would hit geometry (ignore player + triggers).
			if (Physics.Linecast(prev, p, out var hit, ~0, QueryTriggerInteraction.Ignore)
				&& !hit.collider.transform.IsChildOf(transform))
			{
				arc.SetPosition(i, hit.point);
				used = i + 1;
				landAt = hit.point;
				break;
			}
			arc.SetPosition(i, p);
			prev = p;
			used = i + 1;
			landAt = p;
		}
		arc.positionCount = used;

		if (landMarker != null)
		{
			landMarker.gameObject.SetActive(true);
			landMarker.position = landAt;
		}
	}

	private void EndAim(bool doThrow)
	{
		aiming = false;
		if (arc != null) arc.positionCount = 0;
		if (landMarker != null) landMarker.gameObject.SetActive(false);
		if (doThrow) Throw();
	}

	private void Throw()
	{
		if (!holder.TryConsume(1)) return;
		GetLaunch(out Vector3 origin, out Vector3 velocity);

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
		rb.linearVelocity = velocity;

		if (bait.GetComponent<CodexMeatBait>() == null) bait.AddComponent<CodexMeatBait>();
	}

	private void EnsureArc()
	{
		if (arc == null)
		{
			var go = new GameObject("CodexMeatAimArc");
			go.transform.SetParent(transform, false);
			arc = go.AddComponent<LineRenderer>();
			arc.widthMultiplier = arcWidth;
			arc.numCornerVertices = 2;
			arc.numCapVertices = 2;
			arc.material = new Material(Shader.Find("Sprites/Default"));
			arc.startColor = arc.endColor = arcColor;
			arc.textureMode = LineTextureMode.Stretch;
			arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			arc.receiveShadows = false;
			arc.positionCount = 0;
		}
		if (landMarker == null)
		{
			var m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
			m.name = "CodexMeatLandMarker";
			Destroy(m.GetComponent<Collider>());
			m.transform.localScale = Vector3.one * 0.18f;
			var mr = m.GetComponent<Renderer>();
			if (mr != null) { mr.material = new Material(Shader.Find("Sprites/Default")); mr.material.color = arcColor; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
			landMarker = m.transform;
			landMarker.gameObject.SetActive(false);
		}
	}
}

[DisallowMultipleComponent]
public class CodexMeatBait : MonoBehaviour
{
	public static readonly List<CodexMeatBait> All = new List<CodexMeatBait>();

	private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
	private void OnDisable() { All.Remove(this); }
}
