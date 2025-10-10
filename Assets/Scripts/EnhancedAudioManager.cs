using UnityEngine;
using System.Collections.Generic;
using System.Linq; // Add this line

namespace WhisperingShadows.Audio
{
	public class EnhancedAudioManager : MonoBehaviour
	{
		[System.Serializable]
		public class SoundEffect
		{
			public string name;
			public AudioClip clip;
			[Range(0f, 1f)]
			public float volume = 1f;
		}
		
		[Header("Ambient Audio")]
		[SerializeField] private AudioSource ambienceSource;
		[SerializeField] private AudioClip ambientLoop;
		[SerializeField] private AudioClip windSound;
		[SerializeField] private AudioClip whisperLoop;
		[Range(0f, 1f)]
		[SerializeField] private float ambientVolume = 0.4f;
		
		[Header("Sound Effects")]
		[SerializeField] private List<SoundEffect> soundEffects = new List<SoundEffect>();
		[SerializeField] private AudioSource sfxSource;
		[SerializeField] private int maxSimultaneousSounds = 10;
		
		[Header("3D Audio")]
		[SerializeField] private GameObject audioSourcePrefab;
		
		private Dictionary<string, AudioClip> soundDict = new Dictionary<string, AudioClip>();
		private Queue<AudioSource> audioSourcePool = new Queue<AudioSource>();
		private List<AudioSource> activeSources = new List<AudioSource>();
		
		public static EnhancedAudioManager Instance { get; private set; }
		
		private void Awake()
		{
			if (Instance == null)
			{
				Instance = this;
				DontDestroyOnLoad(gameObject);
			}
			else
			{
				Destroy(gameObject);
				return;
			}
			
			// Create SFX source if not assigned
			if (sfxSource == null)
			{
				GameObject sfxObj = new GameObject("SFX Source");
				sfxObj.transform.SetParent(transform);
				sfxSource = sfxObj.AddComponent<AudioSource>();
			}
			
			// Build sound dictionary
			foreach (var sfx in soundEffects)
			{
				if (sfx.clip != null && !string.IsNullOrEmpty(sfx.name))
					soundDict[sfx.name] = sfx.clip;
			}
		}
		
		private void Start()
		{
			PlayAmbient();
		}
		
		private void Update()
		{
			// Clean up finished audio sources
			for (int i = activeSources.Count - 1; i >= 0; i--)
			{
				if (activeSources[i] == null || !activeSources[i].isPlaying)
				{
					if (activeSources[i] != null)
					{
						audioSourcePool.Enqueue(activeSources[i]);
						activeSources[i].gameObject.SetActive(false);
					}
					activeSources.RemoveAt(i);
				}
			}
		}
		
		public void PlayAmbient()
		{
			if (ambienceSource == null) return;
			
			// Play main ambient loop
			if (ambientLoop != null)
			{
				ambienceSource.clip = ambientLoop;
				ambienceSource.loop = true;
				ambienceSource.volume = ambientVolume;
				ambienceSource.Play();
			}
			
			// Play wind as secondary layer
			if (windSound != null)
			{
				AudioSource windSource = gameObject.AddComponent<AudioSource>();
				windSource.clip = windSound;
				windSource.loop = true;
				windSource.volume = ambientVolume * 0.6f;
				windSource.Play();
			}
			
			// Play whispers as tertiary layer
			if (whisperLoop != null)
			{
				AudioSource whisperSource = gameObject.AddComponent<AudioSource>();
				whisperSource.clip = whisperLoop;
				whisperSource.loop = true;
				whisperSource.volume = ambientVolume * 0.3f;
				whisperSource.Play();
			}
		}
		
		public void PlaySound(string soundName, float volumeMultiplier = 1f)
		{
			if (!soundDict.ContainsKey(soundName))
			{
				Debug.LogWarning($"Sound '{soundName}' not found!");
				return;
			}
			
			AudioClip clip = soundDict[soundName];
			SoundEffect sfx = soundEffects.FirstOrDefault(s => s.name == soundName); // Changed from Find to FirstOrDefault
			float volume = sfx != null ? sfx.volume * volumeMultiplier : volumeMultiplier;
			
			if (sfxSource != null)
				sfxSource.PlayOneShot(clip, volume);
		}
		
		public void PlaySound3D(string soundName, Vector3 position, float volumeMultiplier = 1f)
		{
			if (!soundDict.ContainsKey(soundName))
			{
				Debug.LogWarning($"Sound '{soundName}' not found!");
				return;
			}
			
			AudioClip clip = soundDict[soundName];
			SoundEffect sfx = soundEffects.FirstOrDefault(s => s.name == soundName); // Changed from Find to FirstOrDefault
			float volume = sfx != null ? sfx.volume * volumeMultiplier : volumeMultiplier;
			
			AudioSource source = GetPooledAudioSource();
			source.transform.position = position;
			source.clip = clip;
			source.volume = volume;
			source.spatialBlend = 1f; // 3D sound
			source.maxDistance = 20f;
			source.Play();
			
			activeSources.Add(source);
		}
		
		private AudioSource GetPooledAudioSource()
		{
			AudioSource source;
			
			if (audioSourcePool.Count > 0)
			{
				source = audioSourcePool.Dequeue();
				source.gameObject.SetActive(true);
			}
			else
			{
				GameObject obj = audioSourcePrefab != null ? 
					Instantiate(audioSourcePrefab) : 
					new GameObject("3D Audio Source");
				obj.transform.SetParent(transform);
				source = obj.GetComponent<AudioSource>();
				if (source == null)
					source = obj.AddComponent<AudioSource>();
			}
			
			return source;
		}
		
		public void StopAmbient()
		{
			if (ambienceSource != null)
				ambienceSource.Stop();
		}
		
		public void SetAmbientVolume(float volume)
		{
			ambientVolume = Mathf.Clamp01(volume);
			if (ambienceSource != null)
				ambienceSource.volume = ambientVolume;
		}
	}
}

