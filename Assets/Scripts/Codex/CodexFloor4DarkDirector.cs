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

	private void OnEnable()
	{
		CodexFloorGateSystem.OnF3CompletedAllPatientsKilled += HandleF3Cleared;
	}

	private void OnDisable()
	{
		CodexFloorGateSystem.OnF3CompletedAllPatientsKilled -= HandleF3Cleared;
	}

	private void HandleF3Cleared()
	{
		ApplyPhase(Phase.Flicker);
	}

	private void Start()
	{
		IndexF4Lights();
		ApplyPhase(currentPhase);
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
