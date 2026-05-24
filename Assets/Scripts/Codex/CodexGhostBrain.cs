using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public class CodexGhostBrain : MonoBehaviour
{
	public enum GhostState
	{
		Patrolling,
		Investigating,
		Chasing,
		SearchingLastSeen,
		LingeringAtDoor,
		Returning
	}

	[Header("Detection")]
	[SerializeField] private float sightRange = 14f;
	[SerializeField] private float sightRangeCrouching = 7f;
	[SerializeField] private float hearingRange = 20f;
	[SerializeField] private float killDistance = 1.8f;
	[SerializeField] private float searchDuration = 5f;
	[SerializeField] private float doorLingerDuration = 5f;

	[Header("Movement")]
	[SerializeField] private float walkSpeed = 2.2f;
	[SerializeField] private float investigateSpeed = 3.0f;
	[SerializeField] private float chaseSpeed = 5.5f;
	[SerializeField] private float patrolRadius = 25f;

	[Header("SFX")]
	[SerializeField] private string[] jumpscareResourceNames = { "jumpscare1", "jumpscare2", "jumpscare3" };

	// State machine
	private GhostState currentState;
	private float stateTimer;
	private Vector3 investigateTarget;
	private Vector3 lastSeenPosition;

	// References
	private Transform player;
	private CodexPlayerStance stance;
	private CodexPlayerHide playerHide;
	private CodexKillSequence kill;
	private NavMeshAgent agent;

	// Patrol
	private float patrolWaitTimer;
	private bool waitingAtPatrolPoint;

	// Door detection
	private bool doorLingerTriggered;
	private float doorCheckCooldown;

	// Audio
	private AudioSource whisperSource;

	private void Awake()
	{
		agent = GetComponent<NavMeshAgent>();
		if (agent == null)
			agent = gameObject.AddComponent<NavMeshAgent>();

		agent.speed = walkSpeed;
		agent.acceleration = 8f;
		agent.stoppingDistance = 0.3f;
		agent.angularSpeed = 360f;
		agent.radius = 0.5f;
		agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;

		// Ghost CAN open doors to check rooms
		var doorOpener = GetComponent<CodexGhostDoorOpener>();
		if (doorOpener == null) gameObject.AddComponent<CodexGhostDoorOpener>();

		// Whisper audio — hearable from far away
		whisperSource = gameObject.AddComponent<AudioSource>();
		whisperSource.playOnAwake = false;
		whisperSource.spatialBlend = 1f;
		whisperSource.minDistance = 2f;
		whisperSource.maxDistance = 25f;
		whisperSource.rolloffMode = AudioRolloffMode.Linear;
		whisperSource.loop = true;
		whisperSource.volume = 0f;
		var clip = Resources.Load<AudioClip>("Audio/Scares/whisper_ambient");
		if (clip != null)
		{
			whisperSource.clip = clip;
			whisperSource.Play();
		}
	}

	private void OnEnable()
	{
		CodexNoiseSystem.OnNoise += OnNoise;
	}

	private void OnDisable()
	{
		CodexNoiseSystem.OnNoise -= OnNoise;
		if (agent != null && agent.isOnNavMesh)
			agent.ResetPath();
	}

	private void Start()
	{
		var p = GameObject.FindGameObjectWithTag("Player");
		if (p != null)
		{
			player = p.transform;
			stance = p.GetComponent<CodexPlayerStance>();
			if (stance == null) stance = p.AddComponent<CodexPlayerStance>();
			kill = p.GetComponent<CodexKillSequence>();
			if (kill == null) kill = p.AddComponent<CodexKillSequence>();
			playerHide = p.GetComponent<CodexPlayerHide>();
			if (playerHide == null) playerHide = p.AddComponent<CodexPlayerHide>();
		}

		StartCoroutine(TryPlaceOnNavMesh());
	}

	private IEnumerator TryPlaceOnNavMesh()
	{
		yield return null;
		yield return null;

		for (int attempt = 0; attempt < 5; attempt++)
		{
			if (agent != null && !agent.isOnNavMesh)
			{
				if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 20f, NavMesh.AllAreas))
				{
					agent.Warp(hit.position);
					Debug.Log($"[GhostBrain] Warped {gameObject.name} onto NavMesh at {hit.position} (attempt {attempt + 1})");
					SetState(GhostState.Patrolling);
					yield break;
				}
			}
			else
			{
				SetState(GhostState.Patrolling);
				yield break;
			}
			yield return new WaitForSeconds(2f);
		}
		Debug.LogWarning($"[GhostBrain] Could not place {gameObject.name} on NavMesh after 5 attempts.");
	}

	// ─── STATE MACHINE ────────────────────────────────────────────

	private void SetState(GhostState newState)
	{
		if (currentState == newState) return;

		currentState = newState;
		stateTimer = 0f;
		waitingAtPatrolPoint = false;

		if (newState != GhostState.LingeringAtDoor)
			doorLingerTriggered = false;

		switch (newState)
		{
			case GhostState.Patrolling:
				agent.speed = walkSpeed;
				PickRandomPatrolPoint();
				break;

			case GhostState.Investigating:
				agent.speed = investigateSpeed;
				if (agent.isOnNavMesh)
					agent.SetDestination(investigateTarget);
				break;

			case GhostState.Chasing:
				agent.speed = chaseSpeed;
				break;

			case GhostState.SearchingLastSeen:
				agent.speed = walkSpeed;
				stateTimer = searchDuration;
				if (agent.isOnNavMesh)
					agent.SetDestination(lastSeenPosition);
				break;

			case GhostState.LingeringAtDoor:
				if (agent.isOnNavMesh) agent.ResetPath();
				agent.speed = 0f;
				stateTimer = doorLingerDuration;
				doorLingerTriggered = true;
				break;

			case GhostState.Returning:
				agent.speed = walkSpeed;
				PickRandomPatrolPoint();
				break;
		}
	}

	// ─── UPDATE ────────────────────────────────────────────────────

	private void Update()
	{
		if (player == null) return;
		if (kill != null && kill.IsDead) return;

		float dist = Vector3.Distance(transform.position, player.position);

		// 1. Kill check — only if ghost is FACING the player (can sneak behind it)
		bool hidden = playerHide != null && playerHide.IsHidden;
		if (!hidden && dist <= killDistance && IsFacingPlayer() && HasLineOfSight())
		{
			bool crouching = stance != null && stance.IsCrouching;
			if (!crouching || dist < 1f)
			{
				DoKill();
				return;
			}
		}

		// 2. Y-distance gate — different floor, skip behavior
		if (Mathf.Abs(player.position.y - transform.position.y) > 2.5f)
		{
			if (whisperSource != null) whisperSource.volume = 0f;
			return;
		}

		// 3. Whisper audio
		UpdateWhisper(dist);

		// 4. Sight detection — from any state except lingering at door
		if (currentState != GhostState.LingeringAtDoor && CheckSightDetection(dist))
			SetState(GhostState.Chasing);

		// 5. Door blocking check
		CheckDoorBlocking();

		// 6. State-specific behavior
		switch (currentState)
		{
			case GhostState.Patrolling:       UpdatePatrolling(); break;
			case GhostState.Investigating:    UpdateInvestigating(); break;
			case GhostState.Chasing:          UpdateChasing(dist); break;
			case GhostState.SearchingLastSeen: UpdateSearching(); break;
			case GhostState.LingeringAtDoor:  UpdateLingering(); break;
			case GhostState.Returning:        UpdateReturning(); break;
		}
	}

	// ─── STATE HANDLERS ────────────────────────────────────────────

	private void UpdatePatrolling()
	{
		if (!agent.isOnNavMesh) return;

		if (waitingAtPatrolPoint)
		{
			patrolWaitTimer -= Time.deltaTime;
			if (patrolWaitTimer <= 0f)
			{
				waitingAtPatrolPoint = false;
				PickRandomPatrolPoint();
			}
			return;
		}

		if (!agent.pathPending && agent.remainingDistance < 1f)
		{
			waitingAtPatrolPoint = true;
			patrolWaitTimer = Random.Range(2f, 5f);
		}
	}

	private void UpdateInvestigating()
	{
		if (!agent.isOnNavMesh) return;

		if (!agent.pathPending && agent.remainingDistance < 1.5f)
		{
			lastSeenPosition = investigateTarget;
			SetState(GhostState.SearchingLastSeen);
		}
	}

	private void UpdateChasing(float dist)
	{
		if (player == null) return;

		lastSeenPosition = player.position;

		if (agent.isOnNavMesh)
			agent.SetDestination(player.position);

		LookAtPlayer();

		float effectiveRange = (stance != null && stance.IsCrouching) ? sightRange * 1.5f : sightRange * 1.5f;
		if (!HasLineOfSight() || dist > effectiveRange)
			SetState(GhostState.SearchingLastSeen);
	}

	private void UpdateSearching()
	{
		if (!agent.isOnNavMesh) return;

		stateTimer -= Time.deltaTime;
		if (stateTimer <= 0f)
		{
			SetState(GhostState.Patrolling);
			return;
		}

		if (!agent.pathPending && agent.remainingDistance < 1f)
		{
			Vector2 r = Random.insideUnitCircle * 5f;
			Vector3 searchPt = lastSeenPosition + new Vector3(r.x, 0f, r.y);
			if (NavMesh.SamplePosition(searchPt, out NavMeshHit hit, 6f, NavMesh.AllAreas))
				agent.SetDestination(hit.position);
		}
	}

	private void UpdateLingering()
	{
		if (agent.isOnNavMesh && agent.hasPath)
			agent.ResetPath();

		stateTimer -= Time.deltaTime;

		// Face toward where the player was last seen
		Vector3 dir = lastSeenPosition - transform.position;
		dir.y = 0f;
		if (dir.sqrMagnitude > 0.01f)
			transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 3f);

		if (stateTimer <= 0f)
			SetState(GhostState.Returning);
	}

	private void UpdateReturning()
	{
		if (!agent.isOnNavMesh) return;

		if (!agent.pathPending && agent.remainingDistance < 1.5f)
			SetState(GhostState.Patrolling);
	}

	// ─── DETECTION ─────────────────────────────────────────────────

	private bool CheckSightDetection(float dist)
	{
		if (player == null) return false;
		if (playerHide != null && playerHide.IsHidden) return false;

		float effectiveRange = (stance != null && stance.IsCrouching) ? sightRangeCrouching : sightRange;
		if (dist > effectiveRange) return false;

		if (!HasLineOfSight()) return false;

		lastSeenPosition = player.position;
		return true;
	}

	private bool IsFacingPlayer()
	{
		if (player == null) return false;
		Vector3 toPlayer = (player.position - transform.position);
		toPlayer.y = 0f;
		if (toPlayer.sqrMagnitude < 0.01f) return true;
		// Dot > 0 means player is in front of ghost (within 180° forward arc)
		return Vector3.Dot(transform.forward, toPlayer.normalized) > 0.2f;
	}

	private bool HasLineOfSight()
	{
		if (player == null) return false;
		Vector3 origin = transform.position + Vector3.up * 1.2f;
		Vector3 target = player.position + Vector3.up * 1.0f;
		Vector3 dir = target - origin;

		if (Physics.Raycast(origin, dir.normalized, out RaycastHit hit, dir.magnitude))
			return hit.transform.root == player.root || hit.transform.CompareTag("Player");

		return true;
	}

	private void OnNoise(CodexNoiseSystem.NoiseEvent e)
	{
		// Don't downgrade from chase or interrupt door linger
		if (currentState == GhostState.Chasing || currentState == GhostState.LingeringAtDoor) return;

		// Different floor
		if (Mathf.Abs(e.position.y - transform.position.y) > 2.5f) return;

		// Too far
		float dist = Vector3.Distance(transform.position, e.position);
		if (dist > hearingRange) return;

		investigateTarget = e.position;
		SetState(GhostState.Investigating);
	}

	// ─── DOOR DETECTION ────────────────────────────────────────────

	private void CheckDoorBlocking()
	{
		if (currentState == GhostState.LingeringAtDoor) return;
		if (doorLingerTriggered) return;
		if (agent == null || !agent.isOnNavMesh || !agent.hasPath) return;

		doorCheckCooldown -= Time.deltaTime;
		if (doorCheckCooldown > 0f) return;
		doorCheckCooldown = 0.3f;

		Vector3 origin = transform.position + Vector3.up * 0.5f;
		Vector3 target = agent.steeringTarget + Vector3.up * 0.5f;

		if (!Physics.Linecast(origin, target, out RaycastHit hit)) return;
		if (hit.transform.IsChildOf(transform)) return;
		if (hit.transform.CompareTag("Player")) return;

		var door = hit.transform.GetComponentInParent<WhisperingShadows.Interactables.HingedDoorInteractable>();
		if (door != null && !door.IsOpen && !door.IsMoving)
		{
			SetState(GhostState.LingeringAtDoor);
		}
		else if (door == null && hit.collider != null && !hit.collider.isTrigger && hit.collider.attachedRigidbody == null)
		{
			// Wall blocking patrol path — pick a new destination
			if (currentState == GhostState.Patrolling || currentState == GhostState.Returning)
				PickRandomPatrolPoint();
		}
	}

	// ─── PATROL ────────────────────────────────────────────────────

	private void PickRandomPatrolPoint()
	{
		if (agent == null || !agent.isOnNavMesh) return;

		// Pick from current position so ghost wanders across the whole floor
		for (int i = 0; i < 5; i++)
		{
			Vector2 r = Random.insideUnitCircle * Random.Range(5f, patrolRadius);
			Vector3 target = transform.position + new Vector3(r.x, 0f, r.y);

			if (NavMesh.SamplePosition(target, out NavMeshHit hit, patrolRadius, NavMesh.AllAreas))
			{
				agent.SetDestination(hit.position);
				return;
			}
		}
	}

	// ─── UTILITY ───────────────────────────────────────────────────

	private void LookAtPlayer()
	{
		if (player == null) return;
		Vector3 dir = player.position - transform.position;
		dir.y = 0f;
		if (dir.sqrMagnitude > 0.001f)
			transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 4f);
	}

	private void UpdateWhisper(float dist)
	{
		if (whisperSource == null) return;

		float targetVol;
		if (dist >= 25f)
			targetVol = 0f;
		else if (dist > 10f)
			targetVol = (1f - dist / 25f) * 0.3f;
		else
			targetVol = Mathf.Lerp(0.3f, 1f, 1f - dist / 10f);

		whisperSource.volume = Mathf.Lerp(whisperSource.volume, targetVol, Time.deltaTime * 2f);
	}

	private void DoKill()
	{
		if (kill == null || kill.IsDead) return;
		kill.Kill(LoadRandomJumpscare(), transform);
	}

	private AudioClip LoadRandomJumpscare()
	{
		var primary = Resources.Load<AudioClip>("Audio/Ghost/jumpscare");
		if (primary != null) return primary;
		if (jumpscareResourceNames == null || jumpscareResourceNames.Length == 0) return null;
		string name = jumpscareResourceNames[Random.Range(0, jumpscareResourceNames.Length)];
		return Resources.Load<AudioClip>("Audio/Ghost/" + name);
	}
}
