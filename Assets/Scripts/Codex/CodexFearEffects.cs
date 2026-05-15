using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
public class CodexFearEffects : MonoBehaviour
{
	[SerializeField] private float effectDistance = 8f;
	[SerializeField] private float roomSafeDistance = 1.4f;
	[SerializeField] private float shakeMaxDegrees = 1.8f;
	[SerializeField] private float shakeSpeed = 18f;

	private Camera cam;
	private Transform camT;

	private Volume volume;
	private VolumeProfile profile;
	private Vignette vignette;
	private ChromaticAberration chroma;
	private DepthOfField dof;
	private ColorAdjustments colorAdj;

	private Quaternion baseRot;

	private void Awake()
	{
		cam = GetComponentInChildren<Camera>(true);
		if (cam == null) cam = Camera.main;
		if (cam != null) camT = cam.transform;
		if (camT != null) baseRot = camT.localRotation;

		EnsureVolume();
	}

	private void EnsureVolume()
	{
		if (cam == null) return;
		var go = new GameObject("CodexFearVolume");
		go.transform.SetParent(cam.transform, false);

		volume = go.AddComponent<Volume>();
		volume.isGlobal = true;
		volume.priority = 50;
		volume.weight = 0f;

		profile = ScriptableObject.CreateInstance<VolumeProfile>();
		volume.sharedProfile = profile;

		vignette = profile.Add<Vignette>(true);
		vignette.intensity.Override(0.45f);
		vignette.smoothness.Override(0.8f);
		vignette.color.Override(new Color(0.2f, 0f, 0f));

		chroma = profile.Add<ChromaticAberration>(true);
		chroma.intensity.Override(0.35f);

		dof = profile.Add<DepthOfField>(true);
		dof.mode.Override(DepthOfFieldMode.Gaussian);
		dof.gaussianStart.Override(0.25f);
		dof.gaussianEnd.Override(1.2f);
		dof.gaussianMaxRadius.Override(1.0f);

		colorAdj = profile.Add<ColorAdjustments>(true);
		colorAdj.saturation.Override(-15f);
		colorAdj.contrast.Override(10f);
	}

	private void LateUpdate()
	{
		if (camT == null) return;
		if (volume == null) return;

		int floor = GetCurrentFloor();
		if (floor != 2)
		{
			// Not on floor 2 — fade out post-processing, NO camera rotation changes
			volume.weight = Mathf.MoveTowards(volume.weight, 0f, Time.deltaTime * 2.5f);
			return;
		}

		bool safe = IsInsideRoom();
		float d = DistanceToClosestGhost();

		float t = 0f;
		if (!safe && d > 0.01f && d < effectDistance)
			t = 1f - Mathf.Clamp01(d / effectDistance);

		volume.weight = Mathf.MoveTowards(volume.weight, t, Time.deltaTime * 3.5f);

		// Apply shake ADDITIVELY on top of current camera rotation
		// (PlayerController sets localRotation in Update, this runs after in LateUpdate)
		float shake = (safe ? 0f : t) * shakeMaxDegrees;
		if (shake > 0.001f)
		{
			float sx = Mathf.Sin(Time.time * shakeSpeed) * shake;
			float sy = Mathf.Cos(Time.time * (shakeSpeed * 0.87f)) * shake;
			camT.localRotation = camT.localRotation * Quaternion.Euler(sx, sy, 0f);
		}
	}

	private float DistanceToClosestGhost()
	{
		var ghosts = FindObjectsOfType<WhisperingShadows.GhostController>(true);
		if (ghosts == null || ghosts.Length == 0) return float.PositiveInfinity;

		float best = float.PositiveInfinity;
		Vector3 p = transform.position;
		for (int i = 0; i < ghosts.Length; i++)
		{
			var g = ghosts[i];
			if (g == null) continue;
			float d = Vector3.Distance(p, g.transform.position);
			if (d < best) best = d;
		}
		return best;
	}

	private int GetCurrentFloor()
	{
		if (ElevatorSystem.Instance != null)
			return ElevatorSystem.Instance.CurrentFloorNumber;

		float y = transform.position.y;
		if (y < 4f) return 1;
		if (y < 10f) return 2;
		if (y < 16f) return 3;
		return 4;
	}

	private bool IsInsideRoom()
	{
		var cols = Physics.OverlapSphere(transform.position, roomSafeDistance, ~0, QueryTriggerInteraction.Collide);
		if (cols == null || cols.Length == 0) return false;

		for (int i = 0; i < cols.Length; i++)
		{
			var c = cols[i];
			if (c == null) continue;

			var t = c.transform;
			while (t != null)
			{
				var n = t.name;
				if (!string.IsNullOrEmpty(n) && n.IndexOf("P_Module_DoorRoom_", System.StringComparison.OrdinalIgnoreCase) >= 0)
					return true;
				t = t.parent;
			}
		}

		return false;
	}
}

