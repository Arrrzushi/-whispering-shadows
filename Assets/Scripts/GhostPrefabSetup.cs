using UnityEngine;

namespace WhisperingShadows
{
	/// <summary>
	/// Attach this to a ghost GameObject to automatically set it up with GhostController
	/// </summary>
	public class GhostPrefabSetup : MonoBehaviour
	{
		[Header("Auto Setup")]
		[SerializeField] private bool setupOnAwake = true;
		
		[Header("Ghost Settings")]
		[SerializeField] private float fadeInDuration = 0.3f;
		[SerializeField] private float fadeOutDuration = 0.5f;
		[SerializeField] private float visibleDuration = 1.0f;
		
		[Header("Audio")]
		[SerializeField] private AudioClip appearSound;
		[SerializeField] private AudioClip whisperSound;
		
		private void Awake()
		{
			if (setupOnAwake)
				SetupGhost();
		}
		
		[ContextMenu("Setup Ghost")]
		public void SetupGhost()
		{
			// Add GhostController if not present
			GhostController ghostController = GetComponent<GhostController>();
			if (ghostController == null)
			{
				ghostController = gameObject.AddComponent<GhostController>();
			}
			
			// Add AudioSource if not present
			AudioSource audioSource = GetComponent<AudioSource>();
			if (audioSource == null)
			{
				audioSource = gameObject.AddComponent<AudioSource>();
				audioSource.spatialBlend = 1f; // 3D sound
				audioSource.maxDistance = 15f;
				audioSource.volume = 0.8f;
			}
			
			// Add Animator if model has one but not configured
			Animator animator = GetComponent<Animator>();
			if (animator == null)
			{
				// Check children
				animator = GetComponentInChildren<Animator>();
			}
			
			// Add light for ghost glow effect
			Light ghostLight = GetComponentInChildren<Light>();
			if (ghostLight == null)
			{
				GameObject lightObj = new GameObject("GhostLight");
				lightObj.transform.SetParent(transform);
				lightObj.transform.localPosition = Vector3.zero;
				ghostLight = lightObj.AddComponent<Light>();
				ghostLight.type = LightType.Point;
				ghostLight.range = 5f;
				ghostLight.intensity = 2f;
				ghostLight.color = new Color(0.8f, 0.9f, 1f, 1f);
				ghostLight.shadows = LightShadows.Soft;
				ghostLight.enabled = false;
			}
			
			// Add particle system for appear effect
			ParticleSystem particles = GetComponentInChildren<ParticleSystem>();
			if (particles == null)
			{
				GameObject particleObj = new GameObject("AppearParticles");
				particleObj.transform.SetParent(transform);
				particleObj.transform.localPosition = Vector3.zero;
				particles = particleObj.AddComponent<ParticleSystem>();
				
				var main = particles.main;
				main.startLifetime = 1f;
				main.startSpeed = 2f;
				main.startSize = 0.2f;
				main.startColor = new Color(0.8f, 0.9f, 1f, 0.5f);
				main.maxParticles = 50;
				
				var emission = particles.emission;
				emission.rateOverTime = 0;
				emission.SetBursts(new ParticleSystem.Burst[] {
					new ParticleSystem.Burst(0f, 50)
				});
				
				var shape = particles.shape;
				shape.shapeType = ParticleSystemShapeType.Sphere;
				shape.radius = 1f;
			}
			
			// Start invisible
			Renderer[] renderers = GetComponentsInChildren<Renderer>();
			foreach (var renderer in renderers)
			{
				if (renderer != null)
				{
					Material mat = renderer.material;
					if (mat != null)
					{
						// Make material support transparency
						mat.SetFloat("_Mode", 3);
						mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
						mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
						mat.SetInt("_ZWrite", 0);
						mat.DisableKeyword("_ALPHATEST_ON");
						mat.EnableKeyword("_ALPHABLEND_ON");
						mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
						mat.renderQueue = 3000;
						
						Color c = mat.color;
						c.a = 0f;
						mat.color = c;
					}
				}
			}
			
			Debug.Log($"Ghost '{gameObject.name}' setup complete!");
		}
	}
}


