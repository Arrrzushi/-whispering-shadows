using UnityEngine;

namespace WhisperingShadows.Systems
{
	public class FlashlightController : MonoBehaviour
	{
		[SerializeField] private Light flashlight;
		[SerializeField] private AudioSource audioSource;
		[SerializeField] private AudioClip toggleSfx;
		[SerializeField] private bool startsOn = true;
		[SerializeField] private float randomFlickerChance = 0.02f;
		[SerializeField] private float flickerDuration = 0.15f;

		private float _flickerTimer;

		private void Start()
		{
			SetFlashlight(startsOn);
		}

		private void Update()
		{
			if (Input.GetKeyDown(KeyCode.F))
			{
				SetFlashlight(!flashlight.enabled);
			}

			// occasional subtle flicker when on
			if (flashlight.enabled && Random.value < randomFlickerChance * Time.deltaTime)
			{
				_flickerTimer = flickerDuration;
				flashlight.enabled = false;
			}
			if (_flickerTimer > 0f)
			{
				_flickerTimer -= Time.deltaTime;
				if (_flickerTimer <= 0f) flashlight.enabled = true;
			}
		}

		private void SetFlashlight(bool on)
		{
			if (flashlight != null) flashlight.enabled = on;
			if (audioSource != null && toggleSfx != null) audioSource.PlayOneShot(toggleSfx);
		}
	}
}


