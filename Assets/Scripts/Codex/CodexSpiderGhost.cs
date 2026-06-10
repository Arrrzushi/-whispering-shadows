using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Floor 4 spider. Patrols. On LOS + sight → chase. Eats thrown meat 45s, then back to patrol.
/// Bullets do nothing. Touch kills at 1.4m.
/// </summary>
[DisallowMultipleComponent]
public class CodexSpiderGhost : MonoBehaviour
{
	public enum State { Patrolling, Chasing, EatingMeat, Returning }

	[Header("Speeds")]
	[SerializeField] private float walkSpeed = 1.6f;
	[SerializeField] private float chaseSpeed = 3.0f;

	[Header("Detection")]
	[SerializeField] private float sightDistance = 9f;
	[SerializeField] private float fovDegrees = 90f;
	[SerializeField] private float killDistance = 1.4f;
	[SerializeField] private LayerMask losMask = ~0;

	[Header("Meat")]
	[SerializeField] private float meatSenseRadius = 4f;
	[SerializeField] private float meatEatSeconds = 45f;

	[Header("Animator")]
	[SerializeField] private string speedParam = "Speed";
	[SerializeField] private string eatBool = "Eating";

	[Header("Audio (Resources)")]
	[SerializeField] private string skitterLoop = "Audio/Scares/spider_skitter_loop";
	[SerializeField] private string hissClip    = "Audio/Scares/spider_attack_hiss";
	[SerializeField] private string eatLoop     = "Audio/Scares/spider_eat_wet";

	private State state;
	private NavMeshAgent agent;
	private Animator anim;
	private Transform player;
	private CodexKillSequence kill;
	private Vector3 spawnPos;

	private CodexMeatBait targetBait;
	private float eatTimer;
	private float repathTimer;
	private float waitTimer;

	private AudioSource srcSkitter;
	private AudioSource srcEat;
	private AudioSource srcOneShot;

	private void Awake()
	{
		anim = GetComponentInChildren<Animator>();
		// Agent drives movement — root motion would fight it (jitter/snap-back).
		if (anim != null) anim.applyRootMotion = false;
		agent = GetComponent<NavMeshAgent>();
		if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();
		agent.speed = walkSpeed;
		agent.angularSpeed = 540f;
		agent.acceleration = 14f;
		agent.radius = 0.4f;
		agent.height = 0.8f;
		agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance; // smooth, no jitter
		agent.autoBraking = false;

		var rb = GetComponent<Rigidbody>();
		if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

		spawnPos = transform.position;
		srcSkitter = MakeSource(true, 0f, 18f);
		srcEat = MakeSource(true, 0f, 12f);
		srcOneShot = MakeSource(false, 1f, 25f);

		var sk = Resources.Load<AudioClip>(skitterLoop);
		if (sk != null) { srcSkitter.clip = sk; srcSkitter.Play(); }
		var ea = Resources.Load<AudioClip>(eatLoop);
		if (ea != null) { srcEat.clip = ea; }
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

		state = State.Patrolling;
	}

	private void Update()
	{
		if (player == null) return;

		bool differentFloor = Mathf.Abs(player.position.y - transform.position.y) > 2f;
		if (differentFloor)
		{
			if (srcSkitter != null) srcSkitter.volume = 0f;
			if (srcEat != null) srcEat.volume = 0f;
			return;
		}

		float speedNow = agent != null ? agent.velocity.magnitude : 0f;
		if (srcSkitter != null)
			srcSkitter.volume = Mathf.Lerp(srcSkitter.volume, Mathf.Clamp01(speedNow / chaseSpeed) * 0.85f, Time.deltaTime * 3f);
		if (anim != null && !string.IsNullOrEmpty(speedParam))
			anim.SetFloat(speedParam, speedNow);

		float d = Vector3.Distance(transform.position, player.position);

		// Meat sense — eating overrides everything except Dying/death
		if (state != State.EatingMeat)
		{
			var bait = FindNearestBait();
			if (bait != null)
			{
				targetBait = bait;
				EnterEating();
				return;
			}
		}

		switch (state)
		{
			case State.Patrolling: TickPatrol(d); break;
			case State.Chasing:    TickChasing(d); break;
			case State.EatingMeat: TickEating(); break;
			case State.Returning:  TickReturning(); break;
		}
	}

	private void TickPatrol(float d)
	{
		if (CanSeePlayer())
		{
			EnterChasing();
			return;
		}

		if (agent != null && agent.isOnNavMesh)
		{
			if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f)
			{
				waitTimer -= Time.deltaTime;
				if (waitTimer <= 0f)
				{
					Vector3 p = RandomNavMeshPoint(spawnPos, 12f);
					agent.SetDestination(p);
					waitTimer = Random.Range(1f, 2.5f);
				}
			}
		}
	}

	private void TickChasing(float d)
	{
		if (d <= killDistance)
		{
			if (kill != null && !kill.IsDead) kill.Kill(null, transform);
			return;
		}

		repathTimer -= Time.deltaTime;
		if (repathTimer <= 0f && agent != null && agent.isOnNavMesh)
		{
			repathTimer = 0.3f;
			agent.SetDestination(player.position);
		}

		if (!CanSeePlayer() && d > sightDistance * 1.5f)
		{
			EnterReturning();
		}
	}

	private void TickEating()
	{
		eatTimer -= Time.deltaTime;
		if (eatTimer <= 0f || targetBait == null)
		{
			if (targetBait != null)
			{
				Destroy(targetBait.gameObject);
				targetBait = null;
			}
			EnterPatrolling();
		}
	}

	private void TickReturning()
	{
		if (CanSeePlayer())
		{
			EnterChasing();
			return;
		}

		if (agent != null && agent.isOnNavMesh)
		{
			agent.SetDestination(spawnPos);
			if (!agent.pathPending && agent.remainingDistance < 0.6f)
				EnterPatrolling();
		}
	}

	private void EnterPatrolling()
	{
		state = State.Patrolling;
		if (agent != null && agent.isOnNavMesh) { agent.isStopped = false; agent.speed = walkSpeed; }
		if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false);
		if (srcEat != null) srcEat.Stop();
	}

	private void EnterChasing()
	{
		state = State.Chasing;
		if (agent != null && agent.isOnNavMesh) { agent.isStopped = false; agent.speed = chaseSpeed; }
		PlayOneShot(hissClip, 0.95f);
	}

	private void EnterEating()
	{
		state = State.EatingMeat;
		eatTimer = meatEatSeconds;
		if (agent != null && agent.isOnNavMesh && targetBait != null)
			agent.SetDestination(targetBait.transform.position);
		if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, true);
		if (srcEat != null) srcEat.volume = 0.85f;
		if (srcEat != null && srcEat.clip != null && !srcEat.isPlaying) srcEat.Play();
	}

	private void EnterReturning()
	{
		state = State.Returning;
		if (agent != null && agent.isOnNavMesh) { agent.isStopped = false; agent.speed = walkSpeed; }
	}

	private bool CanSeePlayer()
	{
		if (player == null) return false;
		Vector3 head = transform.position + Vector3.up * 0.6f;
		Vector3 target = player.position + Vector3.up * 1f;
		Vector3 to = target - head;
		float dist = to.magnitude;
		if (dist > sightDistance) return false;

		Vector3 dir = to / dist;
		float dot = Vector3.Dot(transform.forward, dir);
		if (dot < Mathf.Cos(fovDegrees * 0.5f * Mathf.Deg2Rad)) return false;

		if (Physics.Raycast(head, dir, out var hit, dist, losMask, QueryTriggerInteraction.Ignore))
		{
			if (!hit.transform.IsChildOf(player) && hit.transform != player) return false;
		}
		return true;
	}

	private CodexMeatBait FindNearestBait()
	{
		CodexMeatBait best = null;
		float bestSq = meatSenseRadius * meatSenseRadius;
		var baits = CodexMeatBait.All;
		for (int i = 0; i < baits.Count; i++)
		{
			var b = baits[i];
			if (b == null) continue;
			float sq = (b.transform.position - transform.position).sqrMagnitude;
			if (sq < bestSq) { bestSq = sq; best = b; }
		}
		return best;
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
