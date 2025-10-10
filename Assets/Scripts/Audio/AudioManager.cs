using UnityEngine;

namespace WhisperingShadows.Audio
{
	public class AudioManager : MonoBehaviour
	{
		[SerializeField] private AudioSource ambienceSource;
		[SerializeField] private AudioClip ambienceLoop;
		[SerializeField] private float targetVolume = 0.4f;
		[SerializeField] private float fadeTime = 1.5f;

		private void Start()
		{
			if (ambienceSource != null && ambienceLoop != null)
			{
				ambienceSource.clip = ambienceLoop;
				ambienceSource.loop = true;
				ambienceSource.volume = 0f;
				ambienceSource.Play();
				StartCoroutine(FadeIn());
			}
		}

		private System.Collections.IEnumerator FadeIn()
		{
			float t = 0f;
			while (t < fadeTime)
			{
				t += Time.deltaTime;
				ambienceSource.volume = Mathf.Lerp(0f, targetVolume, t / fadeTime);
				yield return null;
			}
			ambienceSource.volume = targetVolume;
		}
	}
}


