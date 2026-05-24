using UnityEngine;
using WhisperingShadows.UI;

[DisallowMultipleComponent]
public class CodexPhotoObjectiveDirector : MonoBehaviour
{
	[SerializeField] private float maxCaptureDistance = 12f;
	[SerializeField] private bool requireLineOfSight = true;

	private Camera viewCam;

	private void Awake()
	{
		viewCam = GetComponentInChildren<Camera>(true);
		if (viewCam == null) viewCam = Camera.main;
	}

	private void OnEnable()
	{
		CodexPhotoCameraController.OnPhotoTakenGlobal += OnPhotoTaken;
	}

	private void OnDisable()
	{
		CodexPhotoCameraController.OnPhotoTakenGlobal -= OnPhotoTaken;
	}

	private void OnPhotoTaken(CodexPhotoCameraController controller)
	{
		if (controller == null) return;
		if (viewCam == null) viewCam = Camera.main;
		if (viewCam == null) return;

		var targets = FindObjectsOfType<CodexPhotoTarget>(true);
		if (targets == null || targets.Length == 0) return;

		int capturedNow = 0;

		for (int i = 0; i < targets.Length; i++)
		{
			var t = targets[i];
			if (t == null || t.Captured) continue;

			Vector3 pos = t.transform.position;
			Vector3 to = pos - viewCam.transform.position;
			float dist = to.magnitude;
			if (dist > maxCaptureDistance) continue;

			Vector3 vp = viewCam.WorldToViewportPoint(pos);
			if (vp.z <= 0.01f) continue;
			if (vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) continue;

			if (requireLineOfSight)
			{
				var ray = new Ray(viewCam.transform.position, to.normalized);
				var hits = Physics.RaycastAll(ray, dist + 0.5f, ~0, QueryTriggerInteraction.Collide);
				if (hits == null || hits.Length == 0) continue;

				float targetHitDist = float.MaxValue;
				bool targetHit = false;
				for (int j = 0; j < hits.Length; j++)
				{
					var hitTarget = hits[j].collider.GetComponentInParent<CodexPhotoTarget>();
					if (hitTarget == t) { targetHitDist = hits[j].distance; targetHit = true; break; }
				}
				if (!targetHit) continue;

				bool blocked = false;
				for (int j = 0; j < hits.Length; j++)
				{
					if (hits[j].collider.isTrigger) continue;
					var hitTarget = hits[j].collider.GetComponentInParent<CodexPhotoTarget>();
					if (hitTarget != null) continue;
					if (hits[j].distance < targetHitDist - 0.5f) { blocked = true; break; }
				}
				if (blocked) continue;
			}

			t.MarkCaptured();
			capturedNow++;
			if (SimpleOnScreenUI.Instance != null)
				SimpleOnScreenUI.Instance.ShowMessage("Photo captured: " + t.TargetId, 2f);
		}

		if (capturedNow > 0)
		{
			Debug.Log("[CodexPhotoObjectiveDirector] Captured " + capturedNow + " target(s).");
		}
	}
}
