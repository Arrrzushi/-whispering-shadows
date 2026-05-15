using UnityEngine;

[DisallowMultipleComponent]
public class CodexAbnormalityEvent : MonoBehaviour
{
	[SerializeField] private int floorNumber = 0;
	[SerializeField] private string targetId = "abnormal";

	[Header("Visual")]
	[SerializeField] private GameObject visualRoot;
	[SerializeField] private Light glowLight;

	[Header("Trigger")]
	[SerializeField] private float triggerRadius = 1.35f;
	[SerializeField] private bool autoStartVisible = false;

	[Header("Audio (Resources/Audio/World/)")]
	[SerializeField] private string triggerSfxResourceName = "floorcracking";
	[SerializeField] private float triggerVolume = 0.85f;

	private SphereCollider trigger;
	private CodexPhotoTarget photoTarget;
	private bool started;

	private void Awake()
	{
		EnsureSetup();
	}

	private void EnsureSetup()
	{
		if (visualRoot == null)
		{
			visualRoot = new GameObject("Visual");
			visualRoot.transform.SetParent(transform, false);

			var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
			sphere.name = "Orb";
			sphere.transform.SetParent(visualRoot.transform, false);
			sphere.transform.localScale = Vector3.one * 0.25f;
			var orbCol = sphere.GetComponent<SphereCollider>();
			if (orbCol != null)
			{
				orbCol.isTrigger = false;
				orbCol.radius = 0.5f;
			}

			var r = sphere.GetComponent<Renderer>();
			if (r != null)
			{
				var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
				mat.SetColor("_BaseColor", new Color(0.65f, 1f, 0.85f, 1f));
				mat.EnableKeyword("_EMISSION");
				mat.SetColor("_EmissionColor", new Color(0.2f, 1f, 0.6f, 1f) * 2.5f);
				r.material = mat;
			}

			var lightGo = new GameObject("GlowLight");
			lightGo.transform.SetParent(visualRoot.transform, false);
			glowLight = lightGo.AddComponent<Light>();
			glowLight.type = LightType.Point;
			glowLight.range = 3.2f;
			glowLight.intensity = 2.4f;
			glowLight.color = new Color(0.3f, 1f, 0.6f);
			glowLight.shadows = LightShadows.None;
		}

		photoTarget = GetComponent<CodexPhotoTarget>();
		if (photoTarget == null) photoTarget = gameObject.AddComponent<CodexPhotoTarget>();
		photoTarget.Configure(floorNumber, targetId);

		trigger = GetComponent<SphereCollider>();
		if (trigger == null) trigger = gameObject.AddComponent<SphereCollider>();
		trigger.isTrigger = true;
		trigger.radius = Mathf.Max(0.25f, triggerRadius);

		if (visualRoot != null)
			visualRoot.SetActive(autoStartVisible);
	}

	private void Update()
	{
		// Hide if already captured.
		if (photoTarget != null && photoTarget.Captured && visualRoot != null && visualRoot.activeSelf)
			visualRoot.SetActive(false);
	}

	private void OnTriggerEnter(Collider other)
	{
		if (started) return;
		if (other == null) return;
		if (!other.CompareTag("Player")) return;

		started = true;
		if (visualRoot != null) visualRoot.SetActive(true);

		var sfx = Resources.Load<AudioClip>("Audio/World/" + triggerSfxResourceName);
		if (sfx != null)
			AudioSource.PlayClipAtPoint(sfx, transform.position, Mathf.Clamp01(triggerVolume));

		CodexNoiseSystem.ReportNoise(transform.position, loudness: 1.2f, source: gameObject);
	}
}
