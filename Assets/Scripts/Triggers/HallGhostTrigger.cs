using UnityEngine;

namespace WhisperingShadows.Triggers
{
	public class HallGhostTrigger : MonoBehaviour
	{
		[SerializeField] private GameObject ghostPrefab;
		[SerializeField] private Transform startPoint;
		[SerializeField] private Transform endPoint;
		[SerializeField] private float runDuration = 0.8f;
		[SerializeField] private AudioClip runSfx;
		[SerializeField] private AudioClip whisperSfx;
		[SerializeField] private AnimationCurve speedCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
		[SerializeField] private Light[] flickerLights;
		[SerializeField] private float flickerDuration = 0.5f;

		private bool _fired;

		private void OnTriggerEnter(Collider other)
		{
			if (_fired) return;
			if (!other.CompareTag("Player")) return;
			_fired = true;
			RunAcross();
		}

		private void RunAcross()
		{
			if (ghostPrefab == null || startPoint == null || endPoint == null) return;
			
			var ghostObj = Instantiate(ghostPrefab, startPoint.position, startPoint.rotation);
			var ghostController = ghostObj.GetComponent<GhostController>();
			
			// Make ghost visible during run
			if (ghostController != null)
			{
				ghostController.Appear(runDuration + 0.5f);
			}
			
			StartCoroutine(MoveGhost(ghostObj));
			
			// Play sounds
			if (runSfx != null) 
				AudioSource.PlayClipAtPoint(runSfx, startPoint.position, 1.2f);
			if (whisperSfx != null)
				AudioSource.PlayClipAtPoint(whisperSfx, startPoint.position, 0.8f);
			
			// Flicker lights
			if (flickerLights != null && flickerLights.Length > 0)
				StartCoroutine(FlickerLights());
		}

		private System.Collections.IEnumerator MoveGhost(GameObject ghost)
		{
			float t = 0f;
			Vector3 startPos = startPoint.position;
			Vector3 endPos = endPoint.position;
			
			// Look at end point
			ghost.transform.LookAt(endPoint);
			
			while (t < runDuration)
			{
				t += Time.deltaTime;
				float n = Mathf.Clamp01(t / runDuration);
				float k = speedCurve.Evaluate(n);
				ghost.transform.position = Vector3.Lerp(startPos, endPos, k);
				yield return null;
			}
			
			// Fade out ghost
			var ghostController = ghost.GetComponent<GhostController>();
			if (ghostController != null)
			{
				ghostController.Disappear();
				yield return new WaitForSeconds(0.5f);
			}
			
			Destroy(ghost);
		}
		
		private System.Collections.IEnumerator FlickerLights()
		{
			float endTime = Time.time + flickerDuration;
			bool[] originalStates = new bool[flickerLights.Length];
			
			for (int i = 0; i < flickerLights.Length; i++)
			{
				if (flickerLights[i] != null)
					originalStates[i] = flickerLights[i].enabled;
			}
			
			while (Time.time < endTime)
			{
				foreach (var light in flickerLights)
				{
					if (light != null)
						light.enabled = !light.enabled;
				}
				yield return new WaitForSeconds(Random.Range(0.05f, 0.15f));
			}
			
			// Restore original states
			for (int i = 0; i < flickerLights.Length; i++)
			{
				if (flickerLights[i] != null)
					flickerLights[i].enabled = originalStates[i];
			}
		}
	}
}


