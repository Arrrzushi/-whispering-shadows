using UnityEngine;

namespace WhisperingShadows.Triggers
{
	public class MirrorScareTrigger : MonoBehaviour
	{
		[SerializeField] private GameObject ghostPrefab;
		[SerializeField] private Transform spawnPoint;
		[SerializeField] private float visibleDuration = 1.5f;
		[SerializeField] private AudioClip scareSfx;
		[SerializeField] private AudioClip screamSfx;
		[SerializeField] private Light flickerLight;
		[SerializeField] private float flickerTime = 0.5f;
		[SerializeField] private ParticleSystem scareParticles;
		[SerializeField] private Camera playerCamera;

		private bool _fired;

		private void OnTriggerEnter(Collider other)
		{
			if (_fired) return;
			if (!other.CompareTag("Player")) return;
			_fired = true;
			TriggerScare();
		}

		private void TriggerScare()
		{
			if (ghostPrefab != null && spawnPoint != null)
			{
				var ghostObj = Instantiate(ghostPrefab, spawnPoint.position, spawnPoint.rotation);
				var ghostController = ghostObj.GetComponent<GhostController>();
				
				if (ghostController != null)
				{
					// Use enhanced ghost controller
					ghostController.Appear(visibleDuration);
					ghostController.PlayWhisper();
				}
				else
				{
					// Fallback to old method
					var renderer = ghostObj.GetComponentInChildren<Renderer>();
					if (renderer != null) renderer.enabled = true;
					Destroy(ghostObj, visibleDuration);
				}
			}

			// Play scare sounds
			if (scareSfx != null) 
				AudioSource.PlayClipAtPoint(scareSfx, transform.position, 1.5f);
			if (screamSfx != null)
				AudioSource.PlayClipAtPoint(screamSfx, transform.position, 1.2f);
			
			// Flicker lights
			if (flickerLight != null) 
				StartCoroutine(Flicker());
			
			// Play particles
			if (scareParticles != null)
				scareParticles.Play();
			
			// Camera shake
			if (playerCamera == null)
				playerCamera = Camera.main;
			
			if (playerCamera != null)
				StartCoroutine(CameraShake(playerCamera.transform, 0.3f, 0.15f));
		}

		private System.Collections.IEnumerator Flicker()
		{
			float end = Time.time + flickerTime;
			bool originalState = flickerLight.enabled;
			while (Time.time < end)
			{
				flickerLight.enabled = !flickerLight.enabled;
				yield return new WaitForSeconds(Random.Range(0.05f, 0.15f));
			}
			flickerLight.enabled = originalState;
		}
		
		private System.Collections.IEnumerator CameraShake(Transform cameraTransform, float duration, float magnitude)
		{
			Vector3 originalPos = cameraTransform.localPosition;
			float elapsed = 0f;
			
			while (elapsed < duration)
			{
				float x = Random.Range(-1f, 1f) * magnitude;
				float y = Random.Range(-1f, 1f) * magnitude;
				cameraTransform.localPosition = originalPos + new Vector3(x, y, 0);
				elapsed += Time.deltaTime;
				yield return null;
			}
			
			cameraTransform.localPosition = originalPos;
		}
	}
}


