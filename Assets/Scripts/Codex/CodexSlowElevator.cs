using System.Collections;
using UnityEngine;

/// <summary>
/// Listens to ElevatorSystem.OnTravelStart. When destination is Floor 3, plays a 15-second
/// scripted scare timeline (audio + light flicker on the lift cabin) in parallel with travel.
/// Does not modify ElevatorSystem. If base travel finishes before timeline does, the timeline
/// continues playing — by then the player is on F3, but the audio/flicker still lands.
/// </summary>
[DisallowMultipleComponent]
public class CodexSlowElevator : MonoBehaviour
{
	[Header("Targets")]
	[Tooltip("Floor numbers whose travel triggers the scripted 15s ride.")]
	[SerializeField] private int[] slowRideFloors = { 3 };

	[Header("Audio (2D, played on a self-contained source)")]
	// Reuse existing clips in Resources/Audio/Elevator/ (no new audio required).
	// motorloop = hum; elevetording = ding/bang; elevetorbuttonpress = click for flicker.
	[SerializeField] private string flickerBuzzClip = "Audio/Elevator/elevetorbuttonpress";
	[SerializeField] private string creakClip       = "Audio/Elevator/motorloop";
	[SerializeField] private string bangClip        = "Audio/Elevator/elevetording";

	private AudioSource sfx2D;
	private bool subscribed;

	private void Awake()
	{
		sfx2D = gameObject.AddComponent<AudioSource>();
		sfx2D.playOnAwake = false;
		sfx2D.spatialBlend = 0f;
		sfx2D.volume = 0.85f;
	}

	private void Start()
	{
		TrySubscribe();
	}

	private void Update()
	{
		// ElevatorSystem.Instance is set lazily by its own bootstrap; keep retrying until subscribed.
		if (!subscribed) TrySubscribe();
	}

	private void TrySubscribe()
	{
		var sys = ElevatorSystem.Instance;
		if (sys == null) return;
		sys.OnTravelStart += HandleTravelStart;
		subscribed = true;
		Debug.Log("[CodexSlowElevator] Subscribed to ElevatorSystem.OnTravelStart.");
	}

	private void OnDestroy()
	{
		if (ElevatorSystem.Instance != null && subscribed)
			ElevatorSystem.Instance.OnTravelStart -= HandleTravelStart;
	}

	private void HandleTravelStart(int targetFloor)
	{
		foreach (var f in slowRideFloors)
		{
			if (targetFloor == f)
			{
				StartCoroutine(ScriptedRide(targetFloor));
				return;
			}
		}
	}

	private IEnumerator ScriptedRide(int targetFloor)
	{
		Debug.Log($"[CodexSlowElevator] Scripted ride to F{targetFloor} START");

		// t=0..3s: low hum + occasional creak
		PlayOneShot(creakClip, 0.7f);
		yield return new WaitForSeconds(1.2f);
		PlayOneShot(creakClip, 0.6f);
		yield return new WaitForSeconds(1.8f);

		// t=3..4s: flicker out (blackout)
		PlayOneShot(flickerBuzzClip, 1f);
		LiftLightsSetEnabled(false);
		yield return new WaitForSeconds(1f);

		// t=4..6s: lights back on, dim
		LiftLightsSetEnabled(true);
		LiftLightsScaleIntensity(0.6f);
		yield return new WaitForSeconds(2f);

		// t=6..9s: tension build
		PlayOneShot(creakClip, 0.85f);
		yield return new WaitForSeconds(3f);

		// t=9s: BANG
		PlayOneShot(bangClip, 1f);
		yield return new WaitForSeconds(0.4f);

		// t=9.4..12s: lights flicker red-ish (we just dim further; per-light color is up to FloorDirector)
		LiftLightsScaleIntensity(0.35f);
		yield return new WaitForSeconds(2.6f);

		// t=12..15s: lights restore
		LiftLightsScaleIntensity(1f);
		yield return new WaitForSeconds(3f);

		Debug.Log($"[CodexSlowElevator] Scripted ride to F{targetFloor} END");
	}

	// Helpers: find lights that are children of any lift_model in the scene
	private void LiftLightsSetEnabled(bool enabled)
	{
		foreach (var l in FindLiftLights())
			if (l != null) l.enabled = enabled;
	}

	private void LiftLightsScaleIntensity(float scale)
	{
		foreach (var l in FindLiftLights())
		{
			if (l == null) continue;
			// Re-pull the intensity from current value so chained calls accumulate predictably.
			l.intensity = Mathf.Max(0.1f, l.intensity) * scale;
		}
	}

	private Light[] FindLiftLights()
	{
		var lifts = GameObject.FindObjectsOfType<GameObject>();
		var result = new System.Collections.Generic.List<Light>();
		foreach (var go in lifts)
		{
			if (go == null) continue;
			if (go.name.IndexOf("lift_model", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
			foreach (var l in go.GetComponentsInChildren<Light>(true))
				result.Add(l);
		}
		return result.ToArray();
	}

	private void PlayOneShot(string resourcePath, float vol)
	{
		if (string.IsNullOrEmpty(resourcePath) || sfx2D == null) return;
		var c = Resources.Load<AudioClip>(resourcePath);
		if (c != null) sfx2D.PlayOneShot(c, vol);
	}
}
