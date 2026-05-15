using UnityEngine;

[DisallowMultipleComponent]
public class CodexLightFlicker : MonoBehaviour
{
	[SerializeField] private Light target;
	[SerializeField] private float intensityJitter = 0.55f;
	[SerializeField] private float speed = 18f;
	[SerializeField] private float minMultiplier = 0.25f;
	[SerializeField] private float maxMultiplier = 1.15f;

	private float baseIntensity;
	private float seed;

	private void Awake()
	{
		if (target == null) target = GetComponent<Light>();
		if (target != null) baseIntensity = target.intensity;
		seed = Random.Range(0f, 1000f);
	}

	private void Update()
	{
		if (target == null) return;

		float n = Mathf.PerlinNoise(seed, Time.time * speed);
		float m = Mathf.Lerp(minMultiplier, maxMultiplier, n);
		float j = 1f + Mathf.Sin((Time.time + seed) * speed) * intensityJitter;
		target.intensity = Mathf.Max(0f, baseIntensity * m * j);
	}
}

