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
	[Tooltip("Master switch — uncheck to disable this director entirely (lights stay as-is). DEFAULT OFF: user manually lit F4 bright; the director would override that to pitch-black on Play. Toggle on only if you want the original 'F4 is dark until F3 is cleared' design beat back.")]
	[SerializeField] private bool enableDirector = false;

	[Tooltip("DESIGN INTENT: F4 must be pitch black BEFORE the player ever arrives — that's the whole point (player needs the torch). Set FALSE to apply Dark at scene-load. Set TRUE only if F4 lights bleed visibly through floor gaps in the editor.")]
	[SerializeField] private bool onlyWhilePlayerOnF4 = false;

	private bool darkApplied;
	private bool f3Cleared;
	private Transform player;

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
		if (f3Cleared) return;

		if (player == null)
		{
			var p = GameObject.FindGameObjectWithTag("Player");
			if (p != null) player = p.transform;
			return;
		}

		bool playerOnF4 = player.position.y >= floor4MinY;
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
		foreach (var l in allLights)
		{
			if (l == null) continue;
			if (l.type == LightType.Directional) continue; // never touch sun/skybox light
			if (l.transform.position.y < floor4MinY) continue; // strictly F4

			f4Lights.Add(l);
			originalIntensity[l] = l.intensity;
		}

		indexed = true;
	}
}
