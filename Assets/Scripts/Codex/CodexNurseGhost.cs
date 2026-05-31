using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Floor 3 nurse. Free-roams halls + rooms (no DoorRoom restriction).
/// On sight + LOS: scream + 2x walk-anim speed + broadcast SummonGlobal -> patients wake.
/// No weakness — bullets do nothing. Touch kills.
/// </summary>
[DisallowMultipleComponent]
public class CodexNurseGhost : MonoBehaviour
{
	public enum State { Patrolling, Hunting }

	[Header("Speeds")]
	[SerializeField] private float walkSpeed = 2.4f;
	[SerializeField] private float huntSpeed = 3.8f;

	[Header("Animator")]
	[SerializeField] private string speedParam = "Speed";
	[SerializeField] private float patrolAnimSpeed = 1f;
	[SerializeField] private float huntAnimSpeed = 2.0f;

	[Header("Detection")]
	[SerializeField] private float seeDistance = 12f;
	[SerializeField] private float fovDegrees = 80f;
	[SerializeField] private float killDistance = 1.6f;
	[SerializeField] private LayerMask losMask = ~0;

	[Header("Patrol")]
	[SerializeField] private float minWaitAtWaypoint = 1f;
	[SerializeField] private float maxWaitAtWaypoint = 3f;
	[SerializeField] private float patrolRadius = 14f;

	[Header("Audio (Resources)")]
	[SerializeField] private string footstepsLoop = "Audio/Scares/nurse_footsteps_tile";
	[SerializeField] private string trayClink     = "Audio/Scares/nurse_tray_clink";
	[SerializeField] private string breathingLoop = "Audio/Scares/nurse_breathing";
	[SerializeField] private string screamClip    = "Audio/Scares/nurse_scream";

	public static event System.Action OnNurseSummonGlobal;

	private State state;
	private NavMeshAgent agent;
	private Animator anim;
	private Transform player;
	private CodexKillSequence kill;
	private Vector3 spawnPos;

	private float waitTimer;
	private float repathTimer;
	private float clinkTimer;
	private bool hasScreamed;

	private AudioSource srcFootsteps;
	private AudioSource srcBreath;
	private AudioSource srcOneShot;

	private void Awake()
	{
		anim = GetComponentInChildren<Animator>();
		agent = GetComponent<NavMeshAgent>();
		if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();
		agent.speed = walkSpeed;
		agent.angularSpeed = 360f;
		agent.acceleration = 10f;
		agent.radius = 0.3f;
		agent.height = 1.8f;
		agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
		agent.autoBraking = true;

		var rb = GetComponent<Rigidbody>();
		if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

		spawnPos = transform.position;
		srcFootsteps = MakeSource(true, 0f, 18f);
		srcBreath = MakeSource(true, 0f, 8f);
		srcOneShot = MakeSource(false, 1f, 40f);

		var fs = Resources.Load<AudioClip>(footstepsLoop);
		if (fs != null) { srcFootsteps.clip = fs; srcFootsteps.Play(); }
		var br = Resources.Load<AudioClip>(breathingLoop);
		if (br != null) { srcBreath.clip = br; srcBreath.Play(); }
	}

	private void Start()
	{
		var p = GameObject.FindGameObjectWithTag("Player");
		if (p != null)
		{
			player = p.transform;
			kill = p.GetComponent<CodexKillSequence>();
		}

		if (agent != null && !agent.isOnNavMesh)
		{
			if (NavMesh.SamplePosition(transform.position, out var hit, 4f, NavMesh.AllAreas))
				agent.Warp(hit.position);
		}

		EnterPatrolling();
	}

	private void Update()
	{
		if (player == null) return;

		bool differentFloor = Mathf.Abs(player.position.y - transform.position.y) > 2f;
		if (differentFloor)
		{
			if (srcFootsteps != null) srcFootsteps.volume = 0f;
			if (srcBreath != null) srcBreath.volume = 0f;
			return;
		}

		float d = Vector3.Distance(transform.position, player.position);

		// Footstep + breath volume
		float speedNow = agent != null ? agent.velocity.magnitude : 0f;
		if (srcFootsteps != null)
			srcFootsteps.volume = Mathf.Lerp(srcFootsteps.volume, Mathf.Clamp01(speedNow / huntSpeed) * 0.8f, Time.deltaTime * 3f);
		if (srcBreath != null)
			srcBreath.volume = Mathf.Lerp(srcBreath.volume, d < 5f ? 0.4f : 0f, Time.deltaTime * 2f);

		// Intermittent tray clink while walking
		clinkTimer -= Time.deltaTime;
		if (speedNow > 0.5f && clinkTimer <= 0f)
		{
			clinkTimer = Random.Range(2.5f, 5f);
			PlayOneShot(trayClink, 0.65f);
		}

		// Animator speed
		if (anim != null && !string.IsNullOrEmpty(speedParam))
			anim.SetFloat(speedParam, state == State.Hunting ? huntAnimSpeed : patrolAnimSpeed);

		switch (state)
		{
			case State.Patrolling: TickPatrolling(d); break;
			case State.Hunting:    TickHunting(d); break;
		}
	}

	private void TickPatrolling(float d)
	{
		// See player?
		if (CanSeePlayer())
		{
			Scream();
			EnterHunting();
			return;
		}

		// Move along patrol points
		if (agent != null && agent.isOnNavMesh)
		{
			if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f)
			{
				waitTimer -= Time.deltaTime;
				if (waitTimer <= 0f)
				{
					Vector3 pick = RandomNavMeshPoint(transform.position, patrolRadius);
					agent.SetDestination(pick);
					waitTimer = Random.Range(minWaitAtWaypoint, maxWaitAtWaypoint);
				}
			}
		}
	}

	private void TickHunting(float d)
	{
		if (d <= killDistance)
		{
			if (kill != null && !kill.IsDead) kill.Kill(null, transform);
			return;
		}

		repathTimer -= Time.deltaTime;
		if (repathTimer <= 0f && agent != null && agent.isOnNavMesh)
		{
			repathTimer = 0.35f;
			agent.SetDestination(player.position);
		}
	}

	private bool CanSeePlayer()
	{
		if (player == null) return false;
		Vector3 head = transform.position + Vector3.up * 1.6f;
		Vector3 target = player.position + Vector3.up * 1.2f;
		Vector3 to = target - head;
		float dist = to.magnitude;
		if (dist > seeDistance) return false;

		Vector3 dir = to / dist;
		float dot = Vector3.Dot(transform.forward, dir);
		if (dot < Mathf.Cos(fovDegrees * 0.5f * Mathf.Deg2Rad)) return false;

		if (Physics.Raycast(head, dir, out var hit, dist, losMask, QueryTriggerInteraction.Ignore))
		{
			if (!hit.transform.IsChildOf(player) && hit.transform != player) return false;
		}
		return true;
	}

	private void EnterPatrolling()
	{
		state = State.Patrolling;
		if (agent != null) agent.speed = walkSpeed;
		waitTimer = 0f;
	}

	private void EnterHunting()
	{
		state = State.Hunting;
		if (agent != null) agent.speed = huntSpeed;
	}

	private void Scream()
	{
		if (hasScreamed) return;
		hasScreamed = true;
		PlayOneShot(screamClip, 1f);
		OnNurseSummonGlobal?.Invoke();
		Debug.Log("[CodexNurseGhost] Saw player — SCREAM + summon patients.");
	}

	private Vector3 RandomNavMeshPoint(Vector3 around, float radius)
	{
		Vector3 dir = Random.insideUnitSphere * radius;
		dir.y = 0f;
		if (NavMesh.SamplePosition(around + dir, out var hit, 4f, NavMesh.AllAreas))
			return hit.position;
		return around;
	}

	private AudioSource MakeSource(bool loop, float vol, float maxDist)
	{
		var s = gameObject.AddComponent<AudioSource>();
		s.playOnAwake = false;
		s.spatialBlend = 1f;
		s.loop = loop;
		s.volume = vol;
		s.minDistance = 1f;
		s.maxDistance = maxDist;
		s.rolloffMode = AudioRolloffMode.Linear;
		return s;
	}

	private void PlayOneShot(string path, float vol)
	{
		if (string.IsNullOrEmpty(path) || srcOneShot == null) return;
		var c = Resources.Load<AudioClip>(path);
		if (c != null) srcOneShot.PlayOneShot(c, vol);
	}
}
