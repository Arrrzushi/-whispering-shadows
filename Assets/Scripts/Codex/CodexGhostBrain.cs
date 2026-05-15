using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
[RequireComponent(typeof(WhisperingShadows.GhostController))]
public class CodexGhostBrain : MonoBehaviour
{
	public enum FloorBehavior
	{
		Floor1_NoiseHunter,
		Floor2_PatrolPressure,
		Floor3_CloseRangeStalker
	}

	[SerializeField] private int floorNumber = 0; // 0 = auto
	[SerializeField] private FloorBehavior behavior = FloorBehavior.Floor1_NoiseHunter;

	[Header("Ranges")]
	[SerializeField] private float detectDistance = 8f;
	[SerializeField] private float killDistance = 1.8f;
	[SerializeField] private float floor1NoiseDelaySeconds = 3f;

	[Header("Movement")]
	[SerializeField] private float moveSpeed = 2.5f;
	[SerializeField] private float patrolRadius = 4.0f;

	[Header("SFX (Resources/Audio/Ghost/)")]
	[SerializeField] private string[] jumpscareResourceNames = { "jumpscare1", "jumpscare2", "jumpscare3" };

	private Transform player;
	private CodexPlayerStance stance;
	private CodexKillSequence kill;
	private NavMeshAgent agent;
	private Vector3 home;
	private Vector3 patrolTarget;
	private bool hasPatrolTarget;
	private float nextPatrolPickTime;

	private void Awake()
	{
		home = transform.position;
		agent = GetComponent<NavMeshAgent>();
		if (agent != null)
		{
			agent.speed = moveSpeed;
			agent.stoppingDistance = 0.2f;
			agent.angularSpeed = 360f;
		}
	}

	private void OnEnable()
	{
		CodexNoiseSystem.OnNoise += OnNoise;
	}

	private void OnDisable()
	{
		CodexNoiseSystem.OnNoise -= OnNoise;
	}

	private void Start()
	{
		var p = GameObject.FindGameObjectWithTag("Player");
		if (p != null)
		{
			player = p.transform;
			stance = p.GetComponent<CodexPlayerStance>();
			kill = p.GetComponent<CodexKillSequence>();
			if (kill == null) kill = p.AddComponent<CodexKillSequence>();
			if (stance == null) stance = p.AddComponent<CodexPlayerStance>();
		}

		if (floorNumber == 0)
			floorNumber = GuessFloorFromY(transform.position.y);

		behavior = floorNumber switch
		{
			1 => FloorBehavior.Floor1_NoiseHunter,
			2 => FloorBehavior.Floor2_PatrolPressure,
			3 => FloorBehavior.Floor3_CloseRangeStalker,
			_ => FloorBehavior.Floor2_PatrolPressure
		};
	}

	private void Update()
	{
		if (player == null) return;

		float d = Vector3.Distance(transform.position, player.position);

		switch (behavior)
		{
			case FloorBehavior.Floor1_NoiseHunter:
				// Only hunts when noise happens (handled in OnNoise).
				LookAtPlayerIfClose(d, 6f);
				// Kills only if player is standing (not crouching).
				if (d <= killDistance && (stance == null || !stance.IsCrouching))
					DoKill();
				break;

			case FloorBehavior.Floor2_PatrolPressure:
				Patrol();
				LookAtPlayerIfClose(d, 10f);
				// If player is inside a room, let them "hide" and stop chasing.
				if (IsPlayerInRoom())
				{
					// Walk away towards home.
					if (Vector3.Distance(transform.position, home) > 0.8f)
						Chase(home);
					break;
				}

				if (d <= detectDistance)
				{
					Chase(player.position);
					if (d <= killDistance)
						DoKill();
				}
				break;

			case FloorBehavior.Floor3_CloseRangeStalker:
				// Stalker: doesn't chase unless very close.
				Patrol();
				LookAtPlayerIfClose(d, 10f);
				if (d <= 1.5f)
				{
					Chase(player.position);
					if (d <= killDistance)
						DoKill();
				}
				break;
		}
	}

	private void OnNoise(CodexNoiseSystem.NoiseEvent e)
	{
		if (behavior != FloorBehavior.Floor1_NoiseHunter) return;
		if (player == null) return;

		// If noise is on another floor (far in Y), ignore.
		if (Mathf.Abs(e.position.y - transform.position.y) > 3.5f) return;
		StartCoroutine(Floor1HuntRoutine(e.position));
	}

	private IEnumerator Floor1HuntRoutine(Vector3 noisePos)
	{
		yield return new WaitForSeconds(floor1NoiseDelaySeconds);
		Chase(noisePos);
	}

	private void Patrol()
	{
		if (Time.time < nextPatrolPickTime) return;
		nextPatrolPickTime = Time.time + 2.5f;

		if (agent == null || !agent.isOnNavMesh)
		{
			// Fallback: simple circle-ish wander if NavMesh isn't baked.
			Vector3 dir = (transform.position - home);
			dir.y = 0f;
			if (dir.sqrMagnitude < 0.001f) dir = transform.right;
			Vector3 tangent = Vector3.Cross(Vector3.up, dir.normalized);
			Vector3 target = home + tangent * patrolRadius;
			Chase(target);
			return;
		}

		if (!hasPatrolTarget || Vector3.Distance(transform.position, patrolTarget) < 0.5f)
		{
			hasPatrolTarget = true;
			Vector2 r = Random.insideUnitCircle * patrolRadius;
			patrolTarget = home + new Vector3(r.x, 0f, r.y);
			agent.SetDestination(patrolTarget);
		}
	}

	private void Chase(Vector3 pos)
	{
		if (agent != null && agent.isOnNavMesh)
		{
			agent.speed = moveSpeed;
			agent.SetDestination(pos);
		}
		else
		{
			// Fallback move (no navmesh)
			Vector3 dir = (pos - transform.position);
			dir.y = 0f;
			if (dir.sqrMagnitude > 0.001f)
				transform.position += dir.normalized * (moveSpeed * Time.deltaTime);
		}
	}

	private void LookAtPlayerIfClose(float distance, float range)
	{
		if (distance > range) return;
		Vector3 dir = player.position - transform.position;
		dir.y = 0f;
		if (dir.sqrMagnitude < 0.001f) return;
		transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized), Time.deltaTime * 4f);
	}

	private void DoKill()
	{
		if (kill == null || kill.IsDead) return;
		kill.Kill(LoadRandomJumpscare());
	}

	private AudioClip LoadRandomJumpscare()
	{
		if (jumpscareResourceNames == null || jumpscareResourceNames.Length == 0) return null;
		string name = jumpscareResourceNames[Random.Range(0, jumpscareResourceNames.Length)];
		return Resources.Load<AudioClip>("Audio/Ghost/" + name);
	}

	private static int GuessFloorFromY(float y)
	{
		// Very rough heuristic for stacked floors. Adjust if your floor spacing differs.
		if (y < 4f) return 1;
		if (y < 10f) return 2;
		return 3;
	}

	private bool IsPlayerInRoom()
	{
		if (player == null) return false;
		var cols = Physics.OverlapSphere(player.position, 1.35f, ~0, QueryTriggerInteraction.Collide);
		if (cols == null || cols.Length == 0) return false;

		for (int i = 0; i < cols.Length; i++)
		{
			var c = cols[i];
			if (c == null) continue;
			var t = c.transform;
			while (t != null)
			{
				var n = t.name;
				if (!string.IsNullOrEmpty(n) && n.IndexOf("P_Module_DoorRoom_", System.StringComparison.OrdinalIgnoreCase) >= 0)
					return true;
				t = t.parent;
			}
		}
		return false;
	}
}
