using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WhisperingShadows
{
	public class HorrorEnvironmentController : MonoBehaviour
	{
		[Header("Fog Settings")]
		[SerializeField] private bool enableFog = true;
		[SerializeField] private Color fogColor = new Color(0.1f, 0.1f, 0.15f);
		[SerializeField] private float fogDensity = 0.02f;
		
		[Header("Particle Effects")]
		[SerializeField] private GameObject dustParticlesPrefab;
		[SerializeField] private GameObject fogParticlesPrefab;
		[SerializeField] private int particleCount = 5;
		
		[Header("Lighting")]
		[SerializeField] private Light[] flickeringLights;
		[SerializeField] private float flickerChance = 0.05f;
		[SerializeField] private float flickerDuration = 0.2f;
		[SerializeField] private float minIntensity = 0.3f;
		[SerializeField] private float maxIntensity = 1.0f;
		
		[Header("Post Processing")]
		[SerializeField] private Volume postProcessVolume;
		[SerializeField] private float vignetteIntensity = 0.4f;
		[SerializeField] private float colorGradingTemperature = -20f;
		
		private float[] originalIntensities;
		
		private void Start()
		{
			SetupFog();
			SpawnParticles();
			SetupFlickeringLights();
			SetupPostProcessing();
		}
		
		private void SetupFog()
		{
			if (!enableFog) return;
			
			RenderSettings.fog = true;
			RenderSettings.fogColor = fogColor;
			RenderSettings.fogMode = FogMode.ExponentialSquared;
			RenderSettings.fogDensity = fogDensity;
		}
		
		private void SpawnParticles()
		{
			// Spawn dust particles in corners
			if (dustParticlesPrefab != null)
			{
				for (int i = 0; i < particleCount; i++)
				{
					Vector3 randomPos = new Vector3(
						Random.Range(-10f, 10f),
						Random.Range(0.5f, 2f),
						Random.Range(-10f, 10f)
					);
					Instantiate(dustParticlesPrefab, randomPos, Quaternion.identity);
				}
			}
			
			// Spawn fog particles
			if (fogParticlesPrefab != null)
			{
				for (int i = 0; i < particleCount / 2; i++)
				{
					Vector3 randomPos = new Vector3(
						Random.Range(-15f, 15f),
						0.1f,
						Random.Range(-15f, 15f)
					);
					Instantiate(fogParticlesPrefab, randomPos, Quaternion.identity);
				}
			}
		}
		
		private void SetupFlickeringLights()
		{
			if (flickeringLights == null || flickeringLights.Length == 0)
			{
				// Auto-find lights in scene
				flickeringLights = FindObjectsOfType<Light>();
			}
			
			originalIntensities = new float[flickeringLights.Length];
			for (int i = 0; i < flickeringLights.Length; i++)
			{
				if (flickeringLights[i] != null)
					originalIntensities[i] = flickeringLights[i].intensity;
			}
		}
		
		private void Update()
		{
			FlickerLights();
		}
		
		private void FlickerLights()
		{
			if (flickeringLights == null) return;
			
			for (int i = 0; i < flickeringLights.Length; i++)
			{
				if (flickeringLights[i] == null) continue;
				
				// Random flicker chance
				if (Random.value < flickerChance * Time.deltaTime)
				{
					StartCoroutine(FlickerLight(i));
				}
			}
		}
		
		private System.Collections.IEnumerator FlickerLight(int index)
		{
			Light light = flickeringLights[index];
			if (light == null) yield break;
			
			float originalIntensity = originalIntensities[index];
			float flickerIntensity = Random.Range(minIntensity, maxIntensity) * originalIntensity;
			
			light.intensity = flickerIntensity;
			yield return new WaitForSeconds(flickerDuration);
			light.intensity = originalIntensity;
		}
		
		private void SetupPostProcessing()
		{
			if (postProcessVolume == null)
			{
				postProcessVolume = FindObjectOfType<Volume>();
				if (postProcessVolume == null) return;
			}
			
			// Setup Vignette
			if (postProcessVolume.profile.TryGet<Vignette>(out var vignette))
			{
				vignette.intensity.value = vignetteIntensity;
				vignette.active = true;
			}
			else
			{
				// Create new vignette override
				var newVignette = postProcessVolume.profile.Add<Vignette>();
				if (newVignette != null)
				{
					newVignette.intensity.value = vignetteIntensity;
					newVignette.active = true;
				}
			}
			
			// Setup Color Grading
			Color colorTint = TemperatureToTint(colorGradingTemperature);
			if (postProcessVolume.profile.TryGet<ColorAdjustments>(out var colorGrading))
			{
				colorGrading.colorFilter.value = colorTint;
				colorGrading.active = true;
			}
			else
			{
				// Create new color adjustments override
				var newColorGrading = postProcessVolume.profile.Add<ColorAdjustments>();
				if (newColorGrading != null)
				{
					newColorGrading.colorFilter.value = colorTint;
					newColorGrading.active = true;
				}
			}
		}

		private Color TemperatureToTint(float temperature)
		{
			float clamped = Mathf.Clamp(temperature, -50f, 50f);
			float t = Mathf.InverseLerp(-50f, 50f, clamped);
			Color cool = new Color(0.6f, 0.75f, 1f);
			Color warm = new Color(1f, 0.85f, 0.7f);
			return Color.Lerp(cool, warm, t);
		}
	}
}

