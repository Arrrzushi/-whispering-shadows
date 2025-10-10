using UnityEngine;

namespace WhisperingShadows.Triggers
{
	public class DoorSlamTrigger : MonoBehaviour
	{
		[SerializeField] private GameObject doorToSlam;
		[SerializeField] private Transform doorClosedPosition;
		[SerializeField] private float slamSpeed = 10f;
		[SerializeField] private AudioClip slamSound;
		[SerializeField] private AudioClip creakSound;
		[SerializeField] private Light flickerLight;
		[SerializeField] private float flickerDuration = 0.5f;
		[SerializeField] private ParticleSystem dustParticles;
		
		private bool hasTriggered = false;
		private Vector3 doorOpenPosition;
		private bool isSlamming = false;
		
		private void Start()
		{
			if (doorToSlam != null)
				doorOpenPosition = doorToSlam.transform.position;
		}
		
		private void OnTriggerEnter(Collider other)
		{
			if (hasTriggered) return;
			if (!other.CompareTag("Player")) return;
			
			hasTriggered = true;
			SlamDoor();
		}
		
		private void SlamDoor()
		{
			if (doorToSlam == null || doorClosedPosition == null) return;
			
			isSlamming = true;
			
			// Play creak sound before slam
			if (creakSound != null)
				AudioSource.PlayClipAtPoint(creakSound, doorToSlam.transform.position);
			
			// Start slamming animation
			StartCoroutine(SlamAnimation());
			
			// Flicker lights
			if (flickerLight != null)
				StartCoroutine(FlickerLights());
			
			// Play dust particles
			if (dustParticles != null)
				dustParticles.Play();
		}
		
		private System.Collections.IEnumerator SlamAnimation()
		{
			Vector3 startPos = doorToSlam.transform.position;
			Vector3 endPos = doorClosedPosition.position;
			
			float distance = Vector3.Distance(startPos, endPos);
			float duration = distance / slamSpeed;
			float t = 0f;
			
			while (t < duration)
			{
				t += Time.deltaTime;
				float progress = Mathf.Clamp01(t / duration);
				// Ease out for impact effect
				progress = 1f - Mathf.Pow(1f - progress, 3f);
				doorToSlam.transform.position = Vector3.Lerp(startPos, endPos, progress);
				yield return null;
			}
			
			doorToSlam.transform.position = endPos;
			
			// Play slam sound at impact
			if (slamSound != null)
				AudioSource.PlayClipAtPoint(slamSound, endPos, 1.5f);
			
			// Shake camera effect (if player has camera shake script)
			Camera mainCam = Camera.main;
			if (mainCam != null)
			{
				StartCoroutine(CameraShake(mainCam.transform, 0.2f, 0.1f));
			}
			
			isSlamming = false;
		}
		
		private System.Collections.IEnumerator FlickerLights()
		{
			float endTime = Time.time + flickerDuration;
			bool originalState = flickerLight.enabled;
			
			while (Time.time < endTime)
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


