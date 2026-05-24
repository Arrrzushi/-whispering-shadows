using UnityEngine;

// Adds eerie floating bob + slight roll while the ghost moves so the rigless
// horror character does not look like a static T-pose statue sliding around.
// Driven by the NavMeshAgent's velocity (if present) — falls back to time-based bob.
[DisallowMultipleComponent]
public class CodexHorrorGhostGlide : MonoBehaviour
{
	[SerializeField] private Transform visualRoot;
	[SerializeField] private float bobAmplitude = 0.06f;
	[SerializeField] private float bobSpeed = 1.8f;
	[SerializeField] private float swayAmplitude = 4f;     // degrees
	[SerializeField] private float swaySpeed = 1.2f;
	[SerializeField] private float lean = 6f;              // forward lean while moving

	private UnityEngine.AI.NavMeshAgent agent;
	private Vector3 visualBasePos;
	private Quaternion visualBaseRot;
	private float t;

	private void Awake()
	{
		if (visualRoot == null)
		{
			// pick the first child that has a Renderer underneath
			foreach (Transform c in transform)
			{
				if (c.GetComponentInChildren<Renderer>() != null)
				{
					visualRoot = c;
					break;
				}
			}
		}
		if (visualRoot != null)
		{
			visualBasePos = visualRoot.localPosition;
			visualBaseRot = visualRoot.localRotation;
		}
		agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
	}

	private void Update()
	{
		if (visualRoot == null) return;
		t += Time.deltaTime;

		float speedFactor = 1f;
		if (agent != null && agent.isOnNavMesh)
		{
			float v = agent.velocity.magnitude;
			speedFactor = Mathf.Clamp01(v / Mathf.Max(0.01f, agent.speed));
		}

		float bob = Mathf.Sin(t * bobSpeed * Mathf.PI) * bobAmplitude * (0.6f + 0.4f * speedFactor);
		float sway = Mathf.Sin(t * swaySpeed * Mathf.PI) * swayAmplitude * speedFactor;
		float forwardLean = lean * speedFactor;

		visualRoot.localPosition = visualBasePos + new Vector3(0f, bob, 0f);
		visualRoot.localRotation = visualBaseRot * Quaternion.Euler(forwardLean, 0f, sway);
	}
}
