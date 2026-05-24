using UnityEngine;
using UnityEngine.AI;
using WhisperingShadows.Interactables;

[DisallowMultipleComponent]
public class CodexGhostDoorOpener : MonoBehaviour
{
	[SerializeField] private float detectRadius = 1.2f;
	[SerializeField] private float detectAhead = 0.8f;
	[SerializeField] private float cooldown = 2f;

	private NavMeshAgent agent;
	private float cooldownTimer;

	private void Awake()
	{
		agent = GetComponent<NavMeshAgent>();
	}

	private void Update()
	{
		cooldownTimer -= Time.deltaTime;
		if (cooldownTimer > 0f) return;

		if (agent == null || !agent.isOnNavMesh) return;
		if (!agent.hasPath || agent.remainingDistance < 0.3f) return;

		// Only open doors when path is partially blocked
		if (agent.pathStatus == NavMeshPathStatus.PathComplete && agent.velocity.sqrMagnitude > 0.5f)
			return;

		Vector3 center = transform.position + transform.forward * detectAhead + Vector3.up * 0.8f;
		var cols = Physics.OverlapSphere(center, detectRadius);
		if (cols == null) return;

		for (int i = 0; i < cols.Length; i++)
		{
			if (cols[i] == null) continue;
			var t = cols[i].transform;
			while (t != null)
			{
				var door = t.GetComponent<HingedDoorInteractable>();
				if (door != null && !door.IsOpen && !door.IsMoving)
				{
					door.Toggle();
					cooldownTimer = cooldown;
					return;
				}
				t = t.parent;
			}
		}
	}
}
