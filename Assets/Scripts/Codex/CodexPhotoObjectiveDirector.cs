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
				if (!Physics.Raycast(ray, out var hit, dist + 0.2f, ~0, QueryTriggerInteraction.Ignore))
					continue;

				var hitTarget = hit.collider != null ? hit.collider.GetComponentInParent<CodexPhotoTarget>() : null;
				if (hitTarget != t) continue;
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
