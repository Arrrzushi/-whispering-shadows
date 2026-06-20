using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Floor 4 lighting director.
///   Phase 1 (default): pitch-black. All non-directional lights on F4 are forced OFF.
///                      Player relies on torch.
///   Phase 2 (after F3 cleared): lights come back, with CodexLightFlicker on each.
/// Touches only objects whose bounds are in F4 (Y > -1). Never touches F1/F2/F3.
/// </summary>
[DisallowMultipleComponent]
public class CodexFloor4DarkDirector : MonoBehaviour
{
	public enum Phase { Dark, Flicker }

	[SerializeField] private float floor4MinY = -1f;
	[Tooltip("Any light whose name (or a parent's name) contains this is treated as a Floor-4 light, regardless of height. Rename your F4 lights/rig to include this for a guaranteed catch.")]
	[SerializeField] private string f4NameMarker = "F4";
	[SerializeField] private Phase currentPhase = Phase.Dark;

	private readonly List<Light> f4Lights = new List<Light>();
	private readonly Dictionary<Light, float> originalIntensity = new Dictionary<Light, float>();
	private bool indexed;

	public static CodexFloor4DarkDirector Instance { get; private set; }

	private void Awake()
	{
		if (Instance != null && Instance != this) { Destroy(this); return; }
		Instance = this;
	}

	[Header("Safety")]
	[Tooltip("Master switch. ON by design: Floor 4 is pitch-black until ALL Floor-3 evidence is photographed — the player must take the torch (F2) and grab the gun (F4) in the dark. Uncheck only to leave F4 lights as-authored.")]
	[SerializeField] private bool enableDirector = true;

	[Tooltip("DESIGN INTENT: F4 must be pitch black BEFORE the player ever arrives — that's the whole point (player needs the torch). Set FALSE to apply Dark at scene-load. Set TRUE only if F4 lights bleed visibly through floor gaps in the editor.")]
	[SerializeField] private bool onlyWhilePlayerOnF4 = false;

	private bool darkApplied;
	private bool f3Cleared;
	private Transform player;

	// Ambient/environment capture — killing these (only while on F4) turns "dim" into true pitch black.
	private bool ambientCaptured;
	private bool ambientDark;
	private UnityEngine.Rendering.AmbientMode savedAmbientMode;
	private Color savedAmbientLight, savedAmbientSky, savedAmbientEquator, savedAmbientGround;
	private float savedAmbientIntensity, savedReflectionIntensity;

	private void OnEnable()
	{
		// Pitch-black stays until ALL Floor-3 EVIDENCE is collected (per design doc), not just patients killed.
		CodexFloorGateSystem.OnFloor3EvidenceComplete += HandleF3Cleared;
		CodexFloorGateSystem.OnF3CompletedAllPatientsKilled += HandleF3Cleared; // harmless secondary trigger
	}

	private void OnDisable()
	{
		CodexFloorGateSystem.OnFloor3EvidenceComplete -= HandleF3Cleared;
		CodexFloorGateSystem.OnF3CompletedAllPatientsKilled -= HandleF3Cleared;
	}

	private void HandleF3Cleared()
	{
		f3Cleared = true;
		ApplyPhase(Phase.Flicker);
	}

	private void Start()
	{
		// Capture ambient/environment BEFORE any change so we can restore it off F4.
		savedAmbientMode = RenderSettings.ambientMode;
		savedAmbientLight = RenderSettings.ambientLight;
		savedAmbientSky = RenderSettings.ambientSkyColor;
		savedAmbientEquator = RenderSettings.ambientEquatorColor;
		savedAmbientGround = RenderSettings.ambientGroundColor;
		savedAmbientIntensity = RenderSettings.ambientIntensity;
		savedReflectionIntensity = RenderSettings.reflectionIntensity;
		ambientCaptured = true;

		IndexF4Lights();
		// F4 is pitch black by design. Apply Dark on scene load so the player arrives to a dead floor.
		if (enableDirector && !onlyWhilePlayerOnF4)
		{
			ApplyPhase(Phase.Dark);
			darkApplied = true;
		}
	}

	private void Update()
	{
		if (!enableDirector) return;

		if (f3Cleared)
		{
			if (ambientDark) ApplyAmbientDark(false);   // F3 cleared → lights/ambient return
			return;
		}

		if (player == null)
		{
			var p = GameObject.FindGameObjectWithTag("Player");
			if (p != null) player = p.transform;
			return;
		}

		bool playerOnF4 = player.position.y >= floor4MinY;

		// Ambient kill — ONLY while the player is on F4, so F1/F2/F3 keep their lighting. This is what
		// turns "lights off but still dim" into genuine pitch black.
		if (playerOnF4 && !ambientDark) ApplyAmbientDark(true);
		else if (!playerOnF4 && ambientDark) ApplyAmbientDark(false);

		if (onlyWhilePlayerOnF4 && !playerOnF4)
		{
			if (darkApplied)
			{
				// Player left F4 — restore lights
				ApplyPhase(Phase.Flicker);
				darkApplied = false;
			}
			return;
		}

		if (!darkApplied)
		{
			ApplyPhase(Phase.Dark);
			darkApplied = true;
		}
	}

	private void ApplyAmbientDark(bool dark)
	{
		if (!ambientCaptured) return;
		if (dark)
		{
			RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
			RenderSettings.ambientLight = Color.black;
			RenderSettings.ambientSkyColor = Color.black;
			RenderSettings.ambientEquatorColor = Color.black;
			RenderSettings.ambientGroundColor = Color.black;
			RenderSettings.ambientIntensity = 0f;
			RenderSettings.reflectionIntensity = 0f;
			ambientDark = true;
		}
		else
		{
			RenderSettings.ambientMode = savedAmbientMode;
			RenderSettings.ambientLight = savedAmbientLight;
			RenderSettings.ambientSkyColor = savedAmbientSky;
			RenderSettings.ambientEquatorColor = savedAmbientEquator;
			RenderSettings.ambientGroundColor = savedAmbientGround;
			RenderSettings.ambientIntensity = savedAmbientIntensity;
			RenderSettings.reflectionIntensity = savedReflectionIntensity;
			ambientDark = false;
		}
	}

	[ContextMenu("Set Phase Dark")]
	public void SetDark() => ApplyPhase(Phase.Dark);

	[ContextMenu("Set Phase Flicker")]
	public void SetFlicker() => ApplyPhase(Phase.Flicker);

	public void ApplyPhase(Phase p)
	{
		currentPhase = p;
		if (!indexed) IndexF4Lights();

		foreach (var l in f4Lights)
		{
			if (l == null) continue;

			if (p == Phase.Dark)
			{
				l.enabled = false;
				var flick = l.GetComponent<CodexLightFlicker>();
				if (flick != null) flick.enabled = false;
			}
			else
			{
				l.enabled = true;
				if (originalIntensity.TryGetValue(l, out var orig))
					l.intensity = orig;
				if (l.GetComponent<CodexLightFlicker>() == null)
					l.gameObject.AddComponent<CodexLightFlicker>();
				else
					l.GetComponent<CodexLightFlicker>().enabled = true;
			}
		}

		Debug.Log($"[Floor4Dark] Phase = {p}. Affected lights: {f4Lights.Count}");
	}

	private void IndexF4Lights()
	{
		f4Lights.Clear();
		originalIntensity.Clear();

		var allLights = FindObjectsOfType<Light>(true);
		var sb = new System.Text.StringBuilder();
		int total = 0, picked = 0;
		foreach (var l in allLights)
		{
			if (l == null) continue;
			if (l.type == LightType.Directional) continue; // never touch sun/skybox light
			total++;

			bool byPos = l.transform.position.y >= floor4MinY;
			bool byName = NameMarksF4(l.transform);
			bool isF4 = byPos || byName;

			if (isF4)
			{
				f4Lights.Add(l);
				originalIntensity[l] = l.intensity;
				picked++;
			}

			if (sb.Length < 3500)
				sb.AppendLine($"  {(isF4 ? "[F4]" : "[  ]")} '{l.name}' y={l.transform.position.y:F2} type={l.type} byPos={byPos} byName={byName}");
		}

		indexed = true;
		Debug.Log($"[Floor4Dark] Indexed {picked}/{total} non-directional lights as F4 (minY={floor4MinY}, marker='{f4NameMarker}'). If F4 still looks lit with 0 picked, the glow is from emissive materials or scene ambient, not Light components.\n{sb}");
	}

	private bool NameMarksF4(Transform t)
	{
		if (string.IsNullOrEmpty(f4NameMarker)) return false;
		for (var cur = t; cur != null; cur = cur.parent)
			if (cur.name.IndexOf(f4NameMarker, System.StringComparison.OrdinalIgnoreCase) >= 0)
				return true;
		return false;
	}
}
