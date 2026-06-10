using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Player vision damage. Patients don't kill — each touch calls RegisterHit(), which stacks blur.
/// Each hit's effect lasts <see cref="hitLifetime"/> seconds then fades; <see cref="maxHits"/>
/// simultaneous hits = vision fully gone (heavy blur + near-black). Recovers if you avoid hits.
/// Lives on the Player (added by CodexRuntimeSanity). Mirrors CodexFearEffects' URP-Volume blur.
/// </summary>
[DisallowMultipleComponent]
public class CodexVisionBlur : MonoBehaviour
{
	public static CodexVisionBlur Instance { get; private set; }

	[Header("Tuning")]
	[Tooltip("Hits needed for vision to go completely.")]
	[SerializeField] private int maxHits = 8;
	[Tooltip("How long a single hit's blur lasts before it fades out.")]
	[SerializeField] private float hitLifetime = 30f;
	[Tooltip("Minimum seconds between registered hits (so one touch = one hit, not a burst).")]
	[SerializeField] private float hitCooldown = 1.2f;
	[Tooltip("Seconds for the blur to fully ramp in/out (visual smoothing).")]
	[SerializeField] private float rampSeconds = 1.2f;

	[Header("Audio (Resources)")]
	[SerializeField] private string hitClip = "Audio/Scares/patient_lunge_growl";
	[Tooltip("Looping ambient that swells louder as vision fades — the disorientation 'feel'.")]
	[SerializeField] private string ambientClip = "Audio/Player/heartbeat";
	[SerializeField] private float ambientMaxVolume = 0.95f;
	[Tooltip("Pitch dips as you lose vision (woozy). 1 = no change.")]
	[SerializeField] private float ambientMinPitch = 0.8f;

	private readonly List<float> hits = new List<float>();
	private float lastHitTime = -999f;
	private float current; // smoothed 0..1

	private Camera cam;
	private Volume volume;
	private VolumeProfile profile;
	private DepthOfField dof;
	private Vignette vignette;
	private ChromaticAberration chroma;

	private Canvas darkCanvas;
	private Image darkImg;
	private AudioSource sfx;
	private AudioSource ambient;

	/// <summary>Current active hit count (after pruning expired hits), capped at maxHits.</summary>
	public int ActiveHits { get { Prune(); return Mathf.Min(hits.Count, maxHits); } }
	public float Blurriness01 => current;

	private void Awake()
	{
		if (Instance != null && Instance != this) { Destroy(this); return; }
		Instance = this;

		cam = GetComponentInChildren<Camera>(true);
		if (cam == null) cam = Camera.main;

		// Post-processing MUST be on for Depth of Field to render.
		if (cam != null)
		{
			var camData = cam.GetUniversalAdditionalCameraData();
			if (camData != null) camData.renderPostProcessing = true;
		}

		sfx = gameObject.AddComponent<AudioSource>();
		sfx.spatialBlend = 0f;
		sfx.playOnAwake = false;

		// Rising ambient loop (2D) — swells with blur for the "going under" feel.
		ambient = gameObject.AddComponent<AudioSource>();
		ambient.spatialBlend = 0f;
		ambient.loop = true;
		ambient.playOnAwake = false;
		ambient.volume = 0f;
		var amb = string.IsNullOrEmpty(ambientClip) ? null : Resources.Load<AudioClip>(ambientClip);
		if (amb != null) { ambient.clip = amb; ambient.Play(); }

		EnsureVolume();
		EnsureOverlay();
		Debug.Log($"[CodexVisionBlur] Ready. cam={(cam != null ? cam.name : "<null>")} volume={(volume != null)}");
	}

	private void EnsureVolume()
	{
		if (cam == null) return;
		var go = new GameObject("CodexVisionBlurVolume");
		go.transform.SetParent(cam.transform, false);

		volume = go.AddComponent<Volume>();
		volume.isGlobal = true;
		volume.priority = 100; // above CodexFearEffects (50)
		volume.weight = 0f;

		profile = ScriptableObject.CreateInstance<VolumeProfile>();
		volume.sharedProfile = profile;

		dof = profile.Add<DepthOfField>(true);
		dof.mode.Override(DepthOfFieldMode.Gaussian);
		dof.gaussianStart.Override(0f);
		dof.gaussianEnd.Override(0.6f);     // blur everything past 0.6m = whole view blurs
		dof.gaussianMaxRadius.Override(1.5f);

		vignette = profile.Add<Vignette>(true);
		vignette.intensity.Override(0.5f);
		vignette.smoothness.Override(0.9f);
		vignette.color.Override(Color.black);

		chroma = profile.Add<ChromaticAberration>(true);
		chroma.intensity.Override(0.7f);
	}

	private void EnsureOverlay()
	{
		var go = new GameObject("CodexVisionDarkOverlay");
		go.transform.SetParent(transform, false);
		darkCanvas = go.AddComponent<Canvas>();
		darkCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
		darkCanvas.sortingOrder = 950;

		var imgGo = new GameObject("Dark");
		imgGo.transform.SetParent(go.transform, false);
		darkImg = imgGo.AddComponent<Image>();
		var rt = darkImg.rectTransform;
		rt.anchorMin = Vector2.zero;
		rt.anchorMax = Vector2.one;
		rt.offsetMin = Vector2.zero;
		rt.offsetMax = Vector2.zero;
		darkImg.color = new Color(0f, 0f, 0f, 0f);
		darkImg.raycastTarget = false;
	}

	/// <summary>Call when a patient touches the player. Cooldown-gated so one touch = one stack.</summary>
	public void RegisterHit()
	{
		if (Time.time - lastHitTime < hitCooldown) return;
		lastHitTime = Time.time;
		hits.Add(Time.time);
		Debug.Log($"[CodexVisionBlur] HIT — stacks {Mathf.Min(hits.Count, maxHits)}/{maxHits}");

		if (!string.IsNullOrEmpty(hitClip))
		{
			var c = Resources.Load<AudioClip>(hitClip);
			if (c != null && sfx != null) sfx.PlayOneShot(c, 0.7f);
		}
	}

	private void Prune()
	{
		float now = Time.time;
		for (int i = hits.Count - 1; i >= 0; i--)
			if (now - hits[i] > hitLifetime) hits.RemoveAt(i);
	}

	private void Update()
	{
		Prune();
		float target = maxHits > 0 ? Mathf.Clamp01(Mathf.Min(hits.Count, maxHits) / (float)maxHits) : 0f;
		current = Mathf.MoveTowards(current, target, Time.deltaTime / Mathf.Max(0.05f, rampSeconds));

		// sqrt curve so even the first hit produces a clearly visible blur (1/8 -> ~0.35 weight).
		if (volume != null) volume.weight = Mathf.Sqrt(current);
		if (darkImg != null)
		{
			// Darkness ramps in over the back half so 8/8 reads as "vision gone".
			float dark = Mathf.Clamp01((current - 0.4f) / 0.6f) * 0.95f;
			darkImg.color = new Color(0f, 0f, 0f, dark);
		}
		if (ambient != null)
		{
			// Sound swells + pitch dips as vision fades.
			ambient.volume = current * ambientMaxVolume;
			ambient.pitch = Mathf.Lerp(1f, ambientMinPitch, current);
		}
	}
}
