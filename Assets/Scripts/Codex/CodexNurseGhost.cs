using System.IO;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Floor 3 nurse. Plain NavMeshAgent walker — same reliable approach as the other ghosts.
/// Patrols near spawn; on sight + LOS she screams, summons the patients once, then chases.
/// Hide / break line of sight for loseSightSeconds and she gives up and goes back to patrol.
/// No weakness. Touch kills.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
public class CodexNurseGhost : MonoBehaviour
{
	public enum State { Patrolling, Hunting }

	[Header("Speeds")]
	[SerializeField] private float walkSpeed = 0.8f;
	[SerializeField] private float huntSpeed = 1.2f;

	[Header("Animator")]
	[SerializeField] private string speedParam = "Speed";
	[SerializeField] private float patrolAnimSpeed = 1f;
	[SerializeField] private float huntAnimSpeed = 1.6f;
	[Tooltip("Drive the walk-clip cadence from her REAL velocity so her feet match the ground (no moonwalk/slide). " +
		"If her feet still slide forward, raise this; if they shuffle too fast, lower it.")]
	[SerializeField] private bool matchAnimToVelocity = true;
	[Tooltip("Multiplier on velocity → animator Speed. Tune live until her feet stop sliding (~0.6–1.2 is typical).")]
	[SerializeField] private float animStrideScale = 1f;

	[Header("Detection")]
	[SerializeField] private float seeDistance = 12f;
	[SerializeField] private float fovDegrees = 80f;
	[SerializeField] private float killDistance = 1.6f;
	[SerializeField] private LayerMask losMask = ~0;
	[Tooltip("Once hunting, she gives up after this many seconds without sight of you (hide = safe).")]
	[SerializeField] private float loseSightSeconds = 5f;

	[Header("Debug")]
	[Tooltip("Append a time-series of her position/velocity/path status to CodexNurseTrack.txt in the project root. Turn off for builds.")]
	[SerializeField] private bool trackMovement = true;

	[Header("Patrol")]
	[SerializeField] private float minWaitAtWaypoint = 1f;
	[SerializeField] private float maxWaitAtWaypoint = 3f;
	[SerializeField] private float patrolRadius = 12f;

	[Header("Audio (Resources)")]
	[SerializeField] private string footstepsLoop = "Audio/Scares/nurse_footsteps_tile";
	[SerializeField] private string trayClink     = "Audio/Scares/nurse_tray_clink";
	[SerializeField] private string breathingLoop = "Audio/Scares/nurse_breathing";
	[SerializeField] private string screamClip    = "Audio/Scares/nurse_scream";

	public static event System.Action OnNurseSummonGlobal;
	/// <summary>True after she first screams. Patients poll this as a fallback wake.</summary>
	public static bool HasSummoned { get; private set; }

	private State state;
	private NavMeshAgent agent;
	private Animator anim;
	private Transform player;
	private CodexKillSequence kill;
	private CodexPlayerHide playerHide;
	private Vector3 spawnPos;
	private Vector3 lastKnownPlayerPos;

	private float waitTimer;
	private float repathTimer;
	private float clinkTimer;
	private float lostSightTimer;
	private float offMeshRetryTimer;
	private float trackTimer;
	private bool trackHeaderWritten;
	private float agentSpeedScale = 1f;
	private bool hasScreamed;

	private AudioSource srcFootsteps;
	private AudioSource srcBreath;
	private AudioSource srcOneShot;

	private void Awake()
	{
		HasSummoned = false; // reset so a stale static can't wake patients on respawn

		anim = GetComponentInChildren<Animator>();
		if (anim != null) anim.applyRootMotion = false; // agent drives movement, NOT root motion

		agent = GetComponent<NavMeshAgent>();
		if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();

		// A NavMeshAgent's movement is multiplied by its transform's WORLD scale. This nurse
		// is scaled down in the scene (~0.125), so a walkSpeed of 1.6 became ~0.2 m/s — the
		// "lagging, creeping forward" look. Divide by the scale so her real speed matches the
		// inspector values regardless of where the scaling comes from (parent or instance).
		float scl = transform.lossyScale.x;
		agentSpeedScale = (scl > 0.001f) ? 1f / scl : 1f;
		agent.speed = walkSpeed * agentSpeedScale;
		agent.angularSpeed = 720f;
		agent.acceleration = 24f * agentSpeedScale;
		agent.radius = 0.3f;
		agent.height = 1.8f;
		agent.baseOffset = 0f;
		agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance; // no jitter
		agent.autoBraking = false;
		agent.stoppingDistance = killDistance * 0.6f;

		var rb = GetComponent<Rigidbody>();
		if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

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
			playerHide = p.GetComponent<CodexPlayerHide>();

			// Don't physically shove the player around (kept solid for bullets via raycast).
			var cc = p.GetComponent<CharacterController>();
			if (cc != null)
				foreach (var col in GetComponentsInChildren<Collider>())
					if (col != null) Physics.IgnoreCollision(col, cc, true);
		}

		// Put her firmly on the NavMesh — the agent keeps her grounded from here on.
		if (agent.isActiveAndEnabled && !agent.isOnNavMesh
			&& NavMesh.SamplePosition(transform.position, out var hit, 10f, NavMesh.AllAreas))
			agent.Warp(hit.position);

		spawnPos = transform.position;
		Debug.Log($"[CodexNurseGhost] Start — onNavMesh={agent.isOnNavMesh} pos={transform.position:F1}");

		EnterPatrolling();
	}

	private void Update()
	{
		if (player == null) return;

		if (trackMovement) TrackMovement();

		// Safety net: if she's off the NavMesh (e.g. F3 mesh baked thin near a floor seam),
		// the old code returned forever and she stood frozen. Keep retrying to snap her onto
		// the nearest mesh with a generous radius instead of giving up for the whole session.
		if (!agent.isActiveAndEnabled) return;
		if (!agent.isOnNavMesh)
		{
			offMeshRetryTimer -= Time.deltaTime;
			if (offMeshRetryTimer <= 0f)
			{
				offMeshRetryTimer = 0.5f;
				if (NavMesh.SamplePosition(transform.position, out var snap, 20f, NavMesh.AllAreas))
					agent.Warp(snap.position);
			}
			return; // still off mesh this frame — don't run movement logic (avoids floating)
		}

		bool differentFloor = Mathf.Abs(player.position.y - transform.position.y) > 2.5f;
		if (differentFloor)
		{
			if (srcFootsteps != null) srcFootsteps.volume = 0f;
			if (srcBreath != null) srcBreath.volume = 0f;
			return;
		}

		float d = Vector3.Distance(transform.position, player.position);
		float speedNow = agent.velocity.magnitude;

		if (srcFootsteps != null)
			srcFootsteps.volume = Mathf.Lerp(srcFootsteps.volume, Mathf.Clamp01(speedNow / huntSpeed) * 0.8f, Time.deltaTime * 3f);
		if (srcBreath != null)
			srcBreath.volume = Mathf.Lerp(srcBreath.volume, d < 5f ? 0.4f : 0f, Time.deltaTime * 2f);

		clinkTimer -= Time.deltaTime;
		if (speedNow > 0.4f && clinkTimer <= 0f) { clinkTimer = Random.Range(2.5f, 5f); PlayOneShot(trayClink, 0.65f); }

		if (anim != null && !string.IsNullOrEmpty(speedParam))
		{
			// Foot cadence should track how fast she's ACTUALLY moving, or her feet slide
			// across the floor ("lag"/moonwalk). This is what the kid does and why he looks right.
			float animSpeed;
			if (matchAnimToVelocity)
			{
				float groundSpeed = new Vector3(agent.velocity.x, 0f, agent.velocity.z).magnitude;
				animSpeed = groundSpeed * animStrideScale;
			}
			else animSpeed = state == State.Hunting ? huntAnimSpeed : patrolAnimSpeed;
			anim.SetFloat(speedParam, animSpeed);
		}

		switch (state)
		{
			case State.Patrolling: TickPatrolling(); break;
			case State.Hunting:    TickHunting(d); break;
		}
	}

	private void TickPatrolling()
	{
		if (CanSeePlayer()) { Scream(); EnterHunting(); return; }

		if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f)
		{
			waitTimer -= Time.deltaTime;
			if (waitTimer <= 0f)
			{
				agent.SetDestination(RandomNavMeshPoint(spawnPos, patrolRadius));
				waitTimer = Random.Range(minWaitAtWaypoint, maxWaitAtWaypoint);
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

		bool sees = CanSeePlayer();
		if (sees) { lostSightTimer = 0f; lastKnownPlayerPos = player.position; }
		else lostSightTimer += Time.deltaTime;

		if (lostSightTimer >= loseSightSeconds)
		{
			Debug.Log("[CodexNurseGhost] Lost the player — back to patrol.");
			EnterPatrolling();
			return;
		}

		repathTimer -= Time.deltaTime;
		if (repathTimer <= 0f)
		{
			repathTimer = 0.25f;
			agent.SetDestination(sees ? player.position : lastKnownPlayerPos);
		}
	}

	private bool CanSeePlayer()
	{
		if (player == null) return false;
		if (playerHide != null && playerHide.IsHidden) return false; // hidden = invisible to her

		Vector3 head = transform.position + Vector3.up * 1.6f;
		Vector3 target = player.position + Vector3.up * 1.2f;
		Vector3 to = target - head;
		float dist = to.magnitude;
		if (dist > seeDistance) return false;

		Vector3 dir = to / dist;
		if (Vector3.Dot(transform.forward, dir) < Mathf.Cos(fovDegrees * 0.5f * Mathf.Deg2Rad)) return false;

		// LOS — ignore her own colliders (otherwise her body/tray blocks the ray and she's blind).
		var hits = Physics.RaycastAll(head, dir, dist, losMask, QueryTriggerInteraction.Ignore);
		float closest = float.MaxValue;
		Transform blocker = null;
		foreach (var h in hits)
		{
			if (h.transform == null || h.transform.IsChildOf(transform)) continue;
			if (h.distance < closest) { closest = h.distance; blocker = h.transform; }
		}
		if (blocker != null && blocker != player && !blocker.IsChildOf(player)) return false;
		return true;
	}

	private void EnterPatrolling()
	{
		state = State.Patrolling;
		agent.speed = walkSpeed * agentSpeedScale;
		agent.autoBraking = true;
		waitTimer = 0f;
	}

	private void EnterHunting()
	{
		state = State.Hunting;
		lostSightTimer = 0f;
		if (player != null) lastKnownPlayerPos = player.position;
		agent.speed = huntSpeed * agentSpeedScale;
		agent.autoBraking = false;
		repathTimer = 0f;
	}

	private void Scream()
	{
		PlayOneShot(screamClip, 1f);
		if (!hasScreamed)
		{
			hasScreamed = true;
			HasSummoned = true;
			OnNurseSummonGlobal?.Invoke();
			Debug.Log("[CodexNurseGhost] First sight — SCREAM + summon ALL patients.");
		}
	}

	private Vector3 RandomNavMeshPoint(Vector3 around, float radius)
	{
		for (int i = 0; i < 5; i++)
		{
			Vector3 r = Random.insideUnitSphere * radius;
			r.y = 0f;
			if (NavMesh.SamplePosition(around + r, out var hit, 4f, NavMesh.AllAreas))
				return hit.position;
		}
		return transform.position;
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

	// Diagnostic only: append a 5-per-second snapshot of her movement to a file so the lag
	// pattern is readable (off-mesh = frozen; vel~0 with PathPartial = stuck at a mesh edge;
	// pos jumping then snapping = the classic stutter). Reset the file once per play session.
	private string TrackPath => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "CodexNurseTrack.txt");

	private void TrackMovement()
	{
		trackTimer -= Time.deltaTime;
		if (trackTimer > 0f) return;
		trackTimer = 0.2f;

		try
		{
			if (!trackHeaderWritten)
			{
				trackHeaderWritten = true;
				File.WriteAllText(TrackPath,
					$"# nurse track | scale={transform.lossyScale.x:F3} agentSpeedScale={agentSpeedScale:F2} setSpeed={agent.speed:F2}\n" +
					$"# t | pos(x,y,z) | onMesh | vel | pathStatus | remaining | state | distToPlayer\n");
			}

			bool onMesh = agent.isOnNavMesh;
			string pathStatus = onMesh ? agent.pathStatus.ToString() : "OFF_MESH";
			float remaining = (onMesh && !agent.pathPending) ? agent.remainingDistance : -1f;
			float vel = onMesh ? agent.velocity.magnitude : 0f;
			float dist = player != null ? Vector3.Distance(transform.position, player.position) : -1f;
			Vector3 p = transform.position;

			File.AppendAllText(TrackPath,
				$"{Time.time,6:F1} | ({p.x,7:F2},{p.y,6:F2},{p.z,7:F2}) | {(onMesh ? "ON " : "OFF")} | " +
				$"{vel,5:F2} | {pathStatus,-12} | {remaining,6:F2} | {state,-10} | {dist,6:F2}\n");
		}
		catch { /* diagnostic only — never let logging break gameplay */ }
	}
}
