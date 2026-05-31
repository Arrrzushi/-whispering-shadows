using UnityEngine;
using WhisperingShadows.UI;

[DisallowMultipleComponent]
public class CodexPhotoObjectiveDirector : MonoBehaviour
{
	[SerializeField] private float maxCaptureDistance = 10f;

	private void OnEnable()
	{
		CodexPhotoCameraController.OnPhotoTakenGlobal += OnPhotoTaken;
	}

	private void OnDisable()
	{
		CodexPhotoCameraController.OnPhotoTakenGlobal -= OnPhotoTaken;
	}

	private int GetCurrentFloor()
	{
		float y = transform.position.y;
		if (y < -7f) return 1;
		if (y < -4f) return 2;
		if (y < -1f) return 3;
		return 4;
	}

	private void OnPhotoTaken(CodexPhotoCameraController controller)
	{
		if (controller == null) return;

		var cam = Camera.main;
		if (cam == null) return;

		Vector3 camPos = cam.transform.position;
		Vector3 camFwd = cam.transform.forward;
		int currentFloor = GetCurrentFloor();

		var targets = FindObjectsOfType<CodexPhotoTarget>(true);
		if (targets == null || targets.Length == 0) return;

		// Find the SINGLE best target: closest, in front, on this floor
		CodexPhotoTarget bestTarget = null;
		float bestDist = float.MaxValue;

		for (int i = 0; i < targets.Length; i++)
		{
			var t = targets[i];
			if (t == null || t.Captured) continue;

			// Must be on the same floor
			if (t.FloorNumber != currentFloor) continue;

			Vector3 pos = t.transform.position;
			Vector3 to = pos - camPos;
			float dist = to.magnitude;

			if (dist > maxCaptureDistance) continue;

			// Must be in front of camera (within ~45 degree cone)
			float dot = Vector3.Dot(camFwd, to.normalized);
			if (dot < 0.5f) continue;

			// Pick the closest qualifying target
			if (dist < bestDist)
			{
				bestDist = dist;
				bestTarget = t;
			}
		}

		if (bestTarget != null)
		{
			bestTarget.MarkCaptured();
			Debug.Log($"[PhotoCapture] CAPTURED: {bestTarget.TargetId} Floor={bestTarget.FloorNumber} dist={bestDist:F1}");
			if (SimpleOnScreenUI.Instance != null)
				SimpleOnScreenUI.Instance.ShowMessage("Evidence captured!", 2f);
		}
	}
}
