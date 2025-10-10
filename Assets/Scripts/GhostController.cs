using UnityEngine;

namespace WhisperingShadows
{
	public class GhostController : MonoBehaviour
	{
		[Header("Visual")]
		[SerializeField] private Renderer[] ghostRenderers;
		[SerializeField] private float fadeInDuration = 0.3f;
		[SerializeField] private float fadeOutDuration = 0.5f;
		[SerializeField] private float visibleDuration = 1.0f;
		[SerializeField] private float flickerSpeed = 10f;
		[SerializeField] private float flickerAmount = 0.3f;
		
		[Header("Animation")]
		[SerializeField] private Animator animator;
		[SerializeField] private string appearTrigger = "Appear";
		[SerializeField] private string disappearTrigger = "Disappear";
		
		[Header("Audio")]
		[SerializeField] private AudioSource audioSource;
		[SerializeField] private AudioClip appearSound;
		[SerializeField] private AudioClip whisperSound;
		
		[Header("Effects")]
		[SerializeField] private ParticleSystem appearParticles;
		[SerializeField] private Light ghostLight;
		[SerializeField] private float lightIntensity = 2f;
		
		private bool isVisible = false;
		private float visibilityTimer = 0f;
		private Material[] ghostMaterials;
		private Color[] originalColors;
		
		private void Awake()
		{
			// Get all renderers if not assigned
			if (ghostRenderers == null || ghostRenderers.Length == 0)
				ghostRenderers = GetComponentsInChildren<Renderer>();
			
			// Get animator if not assigned
			if (animator == null)
				animator = GetComponent<Animator>();
			
			// Get audio source if not assigned
			if (audioSource == null)
				audioSource = GetComponent<AudioSource>();
			
			// Initialize materials for transparency
			if (ghostRenderers != null && ghostRenderers.Length > 0)
			{
				ghostMaterials = new Material[ghostRenderers.Length];
				originalColors = new Color[ghostRenderers.Length];
				
				for (int i = 0; i < ghostRenderers.Length; i++)
				{
					if (ghostRenderers[i] != null)
					{
						// Create instance material to avoid modifying shared material
						ghostMaterials[i] = new Material(ghostRenderers[i].material);
						ghostRenderers[i].material = ghostMaterials[i];
						
						if (ghostMaterials[i] != null)
						{
							originalColors[i] = ghostMaterials[i].color;
							// Make material transparent
							ghostMaterials[i].SetFloat("_Mode", 3); // Transparent mode
							ghostMaterials[i].SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
							ghostMaterials[i].SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
							ghostMaterials[i].SetInt("_ZWrite", 0);
							ghostMaterials[i].DisableKeyword("_ALPHATEST_ON");
							ghostMaterials[i].EnableKeyword("_ALPHABLEND_ON");
							ghostMaterials[i].DisableKeyword("_ALPHAPREMULTIPLY_ON");
							ghostMaterials[i].renderQueue = 3000;
							
							// Start invisible
							Color c = originalColors[i];
							c.a = 0f;
							ghostMaterials[i].color = c;
						}
					}
				}
			}
			
			// Start visible (ghost should be seen)
			SetVisibility(true);
			// Make it semi-transparent but visible
			if (ghostMaterials != null && ghostMaterials.Length > 0 && ghostMaterials[0] != null)
			{
				Color c = originalColors[0];
				c.a = 0.7f; // Semi-transparent but visible
				ghostMaterials[0].color = c;
			}
		}
		
		public void Appear(float duration = -1f)
		{
			if (isVisible) return;
			
			isVisible = true;
			visibilityTimer = duration > 0 ? duration : visibleDuration;
			
			// Fade in
			StartCoroutine(FadeIn());
			
			// Play animation
			if (animator != null)
				animator.SetTrigger(appearTrigger);
			
			// Play sound
			if (audioSource != null && appearSound != null)
				audioSource.PlayOneShot(appearSound);
			
			// Play particles
			if (appearParticles != null)
				appearParticles.Play();
			
			// Enable light
			if (ghostLight != null)
			{
				ghostLight.enabled = true;
				ghostLight.intensity = lightIntensity;
			}
		}
		
		public void Disappear()
		{
			if (!isVisible) return;
			
			isVisible = false;
			visibilityTimer = 0f;
			
			// Fade out
			StartCoroutine(FadeOut());
			
			// Play animation
			if (animator != null)
				animator.SetTrigger(disappearTrigger);
			
			// Disable light
			if (ghostLight != null)
				ghostLight.enabled = false;
		}
		
		private System.Collections.IEnumerator FadeIn()
		{
			float t = 0f;
			while (t < fadeInDuration)
			{
				t += Time.deltaTime;
				float alpha = Mathf.Lerp(0f, 1f, t / fadeInDuration);
				SetAlpha(alpha);
				yield return null;
			}
			SetAlpha(1f);
		}
		
		private System.Collections.IEnumerator FadeOut()
		{
			float t = 0f;
			float startAlpha = GetCurrentAlpha();
			while (t < fadeOutDuration)
			{
				t += Time.deltaTime;
				float alpha = Mathf.Lerp(startAlpha, 0f, t / fadeOutDuration);
				SetAlpha(alpha);
				yield return null;
			}
			SetAlpha(0f);
		}
		
		private void Update()
		{
			if (isVisible)
			{
				// Flicker effect
				float flicker = 1f + Mathf.Sin(Time.time * flickerSpeed) * flickerAmount;
				if (ghostLight != null)
					ghostLight.intensity = lightIntensity * flicker;
				
				// Auto disappear after duration
				visibilityTimer -= Time.deltaTime;
				if (visibilityTimer <= 0f)
				{
					Disappear();
				}
			}
		}
		
		private void SetAlpha(float alpha)
		{
			if (ghostMaterials == null) return;
			for (int i = 0; i < ghostMaterials.Length; i++)
			{
				if (ghostMaterials[i] != null)
				{
					Color c = originalColors[i];
					c.a = alpha;
					ghostMaterials[i].color = c;
				}
			}
		}
		
		private float GetCurrentAlpha()
		{
			if (ghostMaterials != null && ghostMaterials.Length > 0 && ghostMaterials[0] != null)
				return ghostMaterials[0].color.a;
			return 0f;
		}
		
		private void SetVisibility(bool visible)
		{
			if (ghostRenderers == null) return;
			foreach (var renderer in ghostRenderers)
			{
				if (renderer != null)
					renderer.enabled = visible;
			}
		}
		
		public void PlayWhisper()
		{
			if (audioSource != null && whisperSound != null)
				audioSource.PlayOneShot(whisperSound);
		}
	}
}
