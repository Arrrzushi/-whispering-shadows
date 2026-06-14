using UnityEngine;
using UnityEngine.AI; // only to DISABLE any NavMeshAgent — this ghost never uses NavMesh

/// <summary>
/// Floor 4 wall-crawling ghost. Fully transform-driven (NO NavMesh): it glues to wall/ceiling
/// surfaces via raycasts and crawls along them in a creepy way, stalking the player overhead.
/// It only DROPS to the floor to lunge-kill when the player is close, then re-attaches to a wall.
///
/// ISOLATION: this is a standalone component that replaces CodexSpiderGhost on the F4 HorrorSpider.
/// It touches nothing on F1/F2/F3, never queries/modifies the NavMesh, adds no statics, and goes
/// fully inert + silent whenever the player is not on Floor 4 (player.y &lt;= f4FloorMinY).
/// Swap: on HorrorSpider prefab/instance, Remove CodexSpiderGhost, Add this. (It also defensively
/// disables a CodexSpiderGhost found on the same object so two brains never fight one transform.)
/// </summary>
[DisallowMultipleComponent]
public class CodexWallCrawlerGhost : MonoBehaviour
{
	private enum State { Seeking, Crawling, Descending, Eating, Returning, GroundChase, LuredToBowl, Downed }

	[Header("Crawl")]
	[SerializeField] private float crawlSpeed = 1.4f;
	[SerializeField] private float turnSpeed = 9f;
	[Tooltip("Gap kept between the pivot and the wall. If the body clips into the wall, raise it; if it floats off, lower it.")]
	[SerializeField] private float hoverDistance = 0.12f;
	[Tooltip("How strongly the crawl direction is nudged toward the player's XZ each second (0 = pure meander).")]
	[SerializeField] private float stalkBias = 0.4f;

	[Header("Creepy")]
	[SerializeField] private float twitchAmount = 0.5f;
	[SerializeField] private float twitchFreq = 2.5f;
	[SerializeField] private Vector2 freezeIntervalRange = new Vector2(3f, 7f);
	[SerializeField] private float freezeDuration = 0.4f;

	[Header("Probes")]
	[SerializeField] private float glueExtra = 0.5f;
	[SerializeField] private float forwardProbe = 0.6f;
	[SerializeField] private float edgeProbeAhead = 0.35f;
	[Tooltip("Minimum angle between current and detected normal to treat as a real corner (avoids jitter on faceted walls).")]
	[SerializeField] private float cornerNormalDeg = 22f;

	[Header("Acquire")]
	[SerializeField] private float acquireRadius = 6f;
	[SerializeField] private float ceilingProbe = 3.4f;
	[SerializeField] private float retryInterval = 0.5f;
	[SerializeField] private float reattachSnap = 0.5f;

	[Header("Attack")]
	[SerializeField] private float attackTriggerDistance = 3.5f;
	[SerializeField] private float verticalSlack = 1.6f;
	[SerializeField] private float lungeSpeed = 7f;
	[SerializeField] private float maxLungeSeconds = 1.5f;
	[SerializeField] private float attackCooldown = 2f;
	[SerializeField] private float killDistance = 1.4f;

	[Header("Meat")]
	[SerializeField] private float meatSenseRadius = 4f;
	[SerializeField] private float meatEatSeconds = 45f;

	[Header("Doors / ground chase")]
	[Tooltip("If the spider can't reach you on the walls (you ducked into a room, or it got pinned), it drops to the floor and chases on the NavMesh — opening unlocked doors on the way — then climbs a wall again.")]
	[SerializeField] private float groundChaseSpeed = 3f;
	[Tooltip("Max seconds spent ground-chasing before it tries to climb a wall again.")]
	[SerializeField] private float maxGroundSeconds = 9f;
	[Tooltip("Radius within which the spider creepily swings open closed (unlocked) doors.")]
	[SerializeField] private float doorOpenRange = 3f;
	[Tooltip("Seconds of barely moving on a wall before it gives up that spot and drops to a ground chase (anti-stuck).")]
	[SerializeField] private float stuckSeconds = 1.3f;
	[SerializeField] private float stuckProgress = 0.35f;

	[Header("Floor / isolation")]
	[Tooltip("Player must be ABOVE this Y (i.e. on Floor 4) for the ghost to do anything. Below it the ghost is inert + silent.")]
	[SerializeField] private float f4FloorMinY = -1f;
	[Tooltip("Hard floor clamp for the lunge target Y so a bad cast can never sink the ghost below the floor.")]
	[SerializeField] private float f4FloorY = 0.06f;
	[SerializeField] private LayerMask wallMask = ~0;

	[Header("Containment (anti-escape)")]
	[Tooltip("If the ghost ever gets further than this (XZ) from the player, it has escaped the building — it is snapped back onto an interior wall near the player.")]
	[SerializeField] private float maxLeashFromPlayer = 24f;
	[Tooltip("Highest the ghost may climb above the floor (keeps it under the roof so it can't wrap over a wall-top to the exterior). Ceiling is auto-detected; this is the fallback/cap.")]
	[SerializeField] private float maxClimbHeight = 3.4f;

	private float boundMinY, boundMaxY;
	private bool boundsInit;

	[Header("Animator")]
	[SerializeField] private string speedParam = "Speed";
	[SerializeField] private string eatBool = "Eating";
	[SerializeField] private string deadBool = "Dead";

	[Header("Crossbow takedown")]
	[Tooltip("Seconds the spider stays downed (dead animation) after a crossbow bolt before reviving.")]
	[SerializeField] private float downedSeconds = 30f;
	private float downedTimer;

	[Header("Audio (Resources)")]
	[SerializeField] private string skitterLoop = "Audio/Scares/spider_skitter_loop";
	[SerializeField] private string hissClip = "Audio/Scares/spider_attack_hiss";
	[SerializeField] private string eatLoop = "Audio/Scares/spider_eat_wet";

	// --- runtime ---
	private State state;
	private Transform player;
	private CodexKillSequence kill;
	private Animator anim;

	private Vector3 surfaceNormal = Vector3.up;
	private Vector3 crawlTangent = Vector3.forward;
	private Vector3 spawnPos;
	private Vector3 lastPos;
	private float bodyExtent = 0.9f; // distance from pivot to outer body edge along the surface normal
	private float seed;
	private bool handledKill;

	private float retryTimer, freezeTimer, freezeCountdown;
	private float lungeTimer, cooldownTimer, eatTimer, wrapDebounce;
	private int lostStreak;
	private CodexMeatBait targetBait;

	private NavMeshAgent agent;        // disabled while wall-crawling; enabled for ground chase
	private float groundTimer, groundRepath, doorScanTimer;
	private Vector3 stuckCheckPos;
	private float stuckTimer;
	private CodexFeedingBowl luredBowl;
	private int lurePhase;            // 0 = crawl down wall, 1 = walk to bowl, 2 = eat
	private float lureDescendTimer;
	private float lureLastY, lureProgressTimer;

	private AudioSource srcSkitter, srcEat, srcOneShot;
	private readonly RaycastHit[] castBuf = new RaycastHit[16];
	private readonly Collider[] doorBuf = new Collider[16];

	private void Awake()
	{
		anim = GetComponentInChildren<Animator>();
		if (anim != null) anim.applyRootMotion = false;

		// Keep a reference to the NavMeshAgent. It's DISABLED while wall-crawling (so it can't snap
		// the transform back to the floor), and re-enabled only for the ground-chase / door-entry mode.
		agent = GetComponent<NavMeshAgent>();
		if (agent != null)
		{
			agent.speed = groundChaseSpeed;
			agent.angularSpeed = 540f;
			agent.acceleration = 16f;
			agent.autoBraking = false;
			agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
			agent.enabled = false;
		}

		// Defensive: if the old floor-spider brain is still on this object, silence it — two brains
		// driving one transform/Animator/AudioSource set would fight.
		var legacy = GetComponent<CodexSpiderGhost>();
		if (legacy != null) legacy.enabled = false;

		var rb = GetComponent<Rigidbody>();
		if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

		// Body extent along the surface normal, derived from the actual collider (radius 0.45,
		// center y 0.4 on the prefab) so the down-cast can originate OUTSIDE the capsule and the
		// body never buries itself in the wall. Scaled by lossyScale for safety.
		var cap = GetComponent<CapsuleCollider>();
		float s = Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z));
		if (cap != null) bodyExtent = (cap.radius + Mathf.Abs(cap.center.y)) * s;
		else bodyExtent = 0.9f * s;

		seed = Random.value * 100f;

		srcSkitter = MakeSource(true, 0f, 18f);
		srcEat = MakeSource(true, 0f, 12f);
		srcOneShot = MakeSource(false, 1f, 25f);
		var sk = Resources.Load<AudioClip>(skitterLoop);
		if (sk != null) { srcSkitter.clip = sk; srcSkitter.Play(); }
		var ea = Resources.Load<AudioClip>(eatLoop);
		if (ea != null) srcEat.clip = ea;
	}

	private void Start()
	{
		var p = GameObject.FindGameObjectWithTag("Player");
		if (p != null)
		{
			player = p.transform;
			kill = p.GetComponent<CodexKillSequence>();
			// Don't physically shove the player (we still kill via CodexKillSequence on touch).
			var cc = p.GetComponent<CharacterController>();
			if (cc != null)
				foreach (var col in GetComponentsInChildren<Collider>())
					if (col != null) Physics.IgnoreCollision(col, cc, true);
		}

		spawnPos = transform.position;
		lastPos = transform.position;

		// Try to grab a wall immediately; otherwise seek one.
		if (AcquireSurface(out var hit)) AttachToSurface(hit);
		else { state = State.Seeking; retryTimer = retryInterval; }

		freezeCountdown = Random.Range(freezeIntervalRange.x, freezeIntervalRange.y);
	}

	private void Update()
	{
		if (handledKill) return;          // after a kill, stop driving the transform (let KillRoutine snap us)
		if (player == null) return;

		// PER-FLOOR ISOLATION: only act while the player is on Floor 4. Otherwise inert + silent.
		bool playerOnF4 = player.position.y > f4FloorMinY;
		if (!playerOnF4)
		{
			if (srcSkitter != null) srcSkitter.volume = 0f;
			if (srcEat != null) srcEat.volume = 0f;
			return;
		}

		float dt = Time.deltaTime;
		if (cooldownTimer > 0f) cooldownTimer -= dt;
		if (wrapDebounce > 0f) wrapDebounce -= dt;

		// While DOWNED (crossbow takedown) the spider does nothing else — no lure, no chase, no kill.
		if (state != State.Downed)
		{
			// TOP PRIORITY: a fed feeding bowl lures the spider from anywhere — it abandons the chase,
			// goes to the bowl, and eats for the bowl's lure window. Overrides everything except a kill.
			var bowl = CodexFeedingBowl.Active;
			if (bowl != null && bowl.IsLuring)
			{
				if (state != State.LuredToBowl) EnterLure(bowl);
			}
			else if (state == State.LuredToBowl)
			{
				if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false);
				if (srcEat != null) srcEat.Stop();
				luredBowl = null;
				EnterReturning();
			}

			// Thrown-meat bait override — but never during a kill lunge, an active eat, or a bowl lure.
			if (state != State.Eating && state != State.Descending && state != State.LuredToBowl)
			{
				var bait = FindNearestBait();
				if (bait != null) { targetBait = bait; EnterEating(); }
			}
		}

		// Anti-stuck: if a wall-state has barely moved for a while, it's pinned at an edge/corner.
		// Drop to a ground chase (robust NavMesh) so it can never stay stuck on a wall.
		if (state == State.Crawling || state == State.Returning)
		{
			stuckTimer += dt;
			if ((transform.position - stuckCheckPos).sqrMagnitude > stuckProgress * stuckProgress)
			{
				stuckCheckPos = transform.position;
				stuckTimer = 0f;
			}
			else if (stuckTimer > stuckSeconds)
			{
				stuckTimer = 0f;
				EnterGroundChase();
			}
		}
		else
		{
			stuckCheckPos = transform.position;
			stuckTimer = 0f;
		}

		switch (state)
		{
			case State.Seeking:     TickSeeking(dt); break;
			case State.Crawling:    TickCrawling(dt); break;
			case State.Descending:  TickDescending(dt); break;
			case State.Eating:      TickEating(dt); break;
			case State.Returning:   TickReturning(dt); break;
			case State.GroundChase: TickGroundChase(dt); break;
			case State.LuredToBowl: TickLure(dt); break;
			case State.Downed:      TickDowned(dt); break;
		}

		EnforceBounds(); // anti-escape safety net — runs after all movement

		// Animator speed + skitter volume from ACTUAL per-frame displacement (no agent.velocity).
		float disp = (transform.position - lastPos).magnitude;
		float spd = dt > 0f ? disp / dt : 0f;
		if (anim != null && !string.IsNullOrEmpty(speedParam))
			anim.SetFloat(speedParam, spd);
		if (srcSkitter != null)
			srcSkitter.volume = Mathf.Lerp(srcSkitter.volume, Mathf.Clamp01(spd / Mathf.Max(0.1f, crawlSpeed)) * 0.85f, dt * 3f);
		lastPos = transform.position;
	}

	// ───────────────────────── CRAWL (wall adherence) ─────────────────────────

	private void TickCrawling(float dt)
	{
		if (ShouldDescend()) { EnterDescending(); return; }

		// If you've slipped behind a closed (unlocked) door, come DOWN off the wall and go through it.
		doorScanTimer -= dt;
		if (doorScanTimer <= 0f)
		{
			doorScanTimer = 0.5f;
			if (Vector3.Distance(transform.position, player.position) < 12f && PathToPlayerBlockedByDoor())
			{
				EnterGroundChase();
				return;
			}
		}

		// Creepy micro-pause (Crawling ONLY — never stalls a lunge/eat).
		freezeCountdown -= dt;
		if (freezeTimer > 0f) { freezeTimer -= dt; OrientToSurface(dt); return; }
		if (freezeCountdown <= 0f)
		{
			freezeTimer = freezeDuration;
			freezeCountdown = Random.Range(freezeIntervalRange.x, freezeIntervalRange.y);
			OrientToSurface(dt);
			return;
		}

		float probeLen = bodyExtent + glueExtra * 2f + hoverDistance;

		// 1) STAY-GLUED down cast — originate OUTSIDE the body so we never self-hit / start in geometry.
		Vector3 probeStart = transform.position + surfaceNormal * (bodyExtent + glueExtra);
		if (!CastWall(probeStart, -surfaceNormal, probeLen, out var downHit))
		{
			HandleSurfaceLost(dt);
			OrientToSurface(dt);
			return;
		}
		lostStreak = 0;
		transform.position = downHit.point + downHit.normal * hoverDistance;
		surfaceNormal = Vector3.Slerp(surfaceNormal, downHit.normal, Mathf.Clamp01(dt * 10f));
		ReorthoTangent();

		// Stalk bias toward the player's XZ, projected onto the surface (guarded against collapse).
		Vector3 toPlayer = player.position - transform.position; toPlayer.y = 0f;
		Vector3 stalk = Vector3.ProjectOnPlane(toPlayer, surfaceNormal);
		if (stalk.sqrMagnitude > 0.02f)
		{
			crawlTangent = Vector3.Slerp(crawlTangent, stalk.normalized, Mathf.Clamp01(stalkBias * dt)).normalized;
			ReorthoTangent();
		}

		// Creepy lurching speed.
		float twitch = (Mathf.PerlinNoise(Time.time * twitchFreq, seed) - 0.5f) * twitchAmount;
		float curSpeed = crawlSpeed * (1f + twitch);
		Vector3 candidate = transform.position + crawlTangent * curSpeed * dt;

		// 2) FORWARD inner-corner cast (wall meets us head-on, e.g. wall→ceiling). Only commit on a
		//    real angle difference so faceted seams don't trigger spurious rotations.
		if (CastWall(transform.position, crawlTangent, forwardProbe, out var fwdHit))
		{
			if (Vector3.Angle(surfaceNormal, fwdHit.normal) > cornerNormalDeg)
			{
				surfaceNormal = fwdHit.normal;
				transform.position = fwdHit.point + surfaceNormal * hoverDistance;
				ReorthoTangent();
				OrientToSurface(dt);
				return;
			}
		}

		// 3) FEELER outer-corner cast (surface ends ahead → wrap over the lip). Debounced.
		Vector3 feelStart = candidate + surfaceNormal * (bodyExtent + glueExtra);
		if (wrapDebounce <= 0f && !CastWall(feelStart, -surfaceNormal, probeLen, out _))
		{
			WrapOverEdge();
			OrientToSurface(dt);
			return;
		}

		// Commit the advance.
		transform.position = candidate;
		OrientToSurface(dt);
	}

	private void WrapOverEdge()
	{
		// Fold over the lip: old travel dir becomes the new outward normal; old normal becomes new travel.
		Vector3 newNormal = crawlTangent;
		Vector3 newTangent = -surfaceNormal;

		Vector3 lip = transform.position + crawlTangent * edgeProbeAhead;
		Vector3 confirmStart = lip + newNormal * (bodyExtent + glueExtra);
		float probeLen = bodyExtent + glueExtra * 2f + hoverDistance;

		if (CastWall(confirmStart, -newNormal, probeLen, out var ch))
		{
			surfaceNormal = ch.normal;
			transform.position = ch.point + surfaceNormal * hoverDistance;
			crawlTangent = Vector3.ProjectOnPlane(newTangent, surfaceNormal);
			ReorthoTangent();
		}
		else
		{
			// Nothing to wrap onto (free edge / doorway gap) → turn back; debounce so we don't ping-pong.
			crawlTangent = Quaternion.AngleAxis(Random.Range(120f, 200f), surfaceNormal) * crawlTangent;
			ReorthoTangent();
			wrapDebounce = 0.5f;
		}
	}

	private void HandleSurfaceLost(float dt)
	{
		// Down-cast missed entirely. Try to grab any nearby surface; else reflect; else give up to Seeking.
		if (AcquireSurface(out var h))
		{
			surfaceNormal = h.normal;
			transform.position = h.point + surfaceNormal * hoverDistance;
			ReorthoTangent();
			lostStreak = 0;
			return;
		}
		lostStreak++;
		if (lostStreak > 4)
		{
			state = State.Seeking;
			retryTimer = retryInterval;
			lostStreak = 0;
			return;
		}
		// Back up a touch and turn so we crawl back onto the face we left.
		transform.position -= crawlTangent * (crawlSpeed * dt);
		crawlTangent = Quaternion.AngleAxis(Random.Range(120f, 200f), surfaceNormal) * crawlTangent;
		ReorthoTangent();
		wrapDebounce = 0.5f;
	}

	private void ReorthoTangent()
	{
		crawlTangent = Vector3.ProjectOnPlane(crawlTangent, surfaceNormal);
		if (crawlTangent.sqrMagnitude < 0.0001f) crawlTangent = Vector3.ProjectOnPlane(Vector3.forward, surfaceNormal);
		if (crawlTangent.sqrMagnitude < 0.0001f) crawlTangent = Vector3.ProjectOnPlane(Vector3.right, surfaceNormal);
		if (crawlTangent.sqrMagnitude < 0.0001f) crawlTangent = Vector3.ProjectOnPlane(Vector3.up, surfaceNormal);
		crawlTangent.Normalize();
	}

	private void OrientToSurface(float dt)
	{
		if (surfaceNormal.sqrMagnitude < 0.0001f) return;
		Vector3 t = Vector3.ProjectOnPlane(crawlTangent, surfaceNormal);
		if (t.sqrMagnitude < 0.0001f) return;
		t.Normalize();
		Quaternion target = Quaternion.LookRotation(t, surfaceNormal);
		transform.rotation = Quaternion.Slerp(transform.rotation, target, Mathf.Clamp01(turnSpeed * dt));
	}

	// ───────────────────────── SEEK / ACQUIRE ─────────────────────────

	private void TickSeeking(float dt)
	{
		retryTimer -= dt;
		if (retryTimer <= 0f)
		{
			retryTimer = retryInterval;
			if (AcquireSurface(out var h)) { AttachToSurface(h); return; }
		}
		// Drift slowly toward spawn (which was near walls) so it doesn't sit dead in the open.
		transform.position = Vector3.MoveTowards(transform.position, spawnPos, crawlSpeed * 0.5f * dt);
	}

	private bool AcquireSurface(out RaycastHit best)
	{
		best = default;
		float bestDist = float.MaxValue;
		bool found = false;
		Vector3 o = transform.position;

		Vector3[] dirs =
		{
			Vector3.forward, Vector3.back, Vector3.right, Vector3.left,
			(Vector3.forward + Vector3.right).normalized, (Vector3.forward + Vector3.left).normalized,
			(Vector3.back + Vector3.right).normalized, (Vector3.back + Vector3.left).normalized,
		};
		for (int i = 0; i < dirs.Length; i++)
			if (CastWall(o, dirs[i], acquireRadius, out var h) && h.distance < bestDist) { bestDist = h.distance; best = h; found = true; }

		if (CastWall(o, Vector3.up, ceilingProbe, out var hu) && hu.distance < bestDist) { bestDist = hu.distance; best = hu; found = true; }
		return found;
	}

	// ───────────────────────── GROUND CHASE / DOORS ─────────────────────────

	/// <summary>Enable/disable the NavMeshAgent. Wall-crawl needs it OFF (transform-driven);
	/// ground chase needs it ON.</summary>
	private void SetAgent(bool on)
	{
		if (agent == null) return;
		if (on)
		{
			if (!agent.enabled) agent.enabled = true;
			// Generous radius so a spider high on a wall/ceiling can find the floor below and "drop" onto it.
			if (agent.isActiveAndEnabled && !agent.isOnNavMesh
				&& NavMesh.SamplePosition(transform.position, out var h, 12f, NavMesh.AllAreas))
				agent.Warp(h.position);
			if (agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = false;
			agent.speed = groundChaseSpeed;
		}
		else if (agent.enabled)
		{
			agent.enabled = false;
		}
	}

	private void EnterGroundChase()
	{
		state = State.GroundChase;
		groundTimer = maxGroundSeconds;
		groundRepath = 0f;
		stuckTimer = 0f;
		// Stand the spider upright as it drops to the floor (no longer belly-to-wall).
		surfaceNormal = Vector3.up;
		SetAgent(true);
		PlayOneShot(hissClip, 0.7f);
	}

	private void TickGroundChase(float dt)
	{
		// Touch-kill on the floor too.
		if (Vector3.Distance(transform.position, player.position) <= killDistance)
		{
			if (kill != null && !kill.IsDead) { kill.Kill(null, transform); handledKill = true; }
			return;
		}

		OpenNearbyDoors();

		if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
		{
			groundRepath -= dt;
			if (groundRepath <= 0f) { groundRepath = 0.3f; agent.SetDestination(player.position); }
			// Face travel direction.
			Vector3 v = agent.velocity; v.y = 0f;
			if (v.sqrMagnitude > 0.04f)
				transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(v.normalized, Vector3.up), Mathf.Clamp01(turnSpeed * dt));
		}
		else
		{
			// Couldn't get on the NavMesh — bail back to seeking a wall.
			SetAgent(false);
			state = State.Seeking;
			retryTimer = retryInterval;
			return;
		}

		// After a while, climb a wall again for variety (only if the player is reachable/open).
		groundTimer -= dt;
		if (groundTimer <= 0f)
		{
			if (AcquireSurface(out var h)) { SetAgent(false); AttachToSurface(h); }
			else groundTimer = 2.5f;
		}
	}

	private void EnterLure(CodexFeedingBowl bowl)
	{
		luredBowl = bowl;
		state = State.LuredToBowl;
		lurePhase = 0;             // crawl DOWN the wall first (visible descent)
		lureDescendTimer = 3.5f;   // fallback: if it can't crawl down (e.g. on the ceiling), drop after this
		SetAgent(false);           // descent is transform-driven on the wall
		lureLastY = transform.position.y;
		lureProgressTimer = 0f;
		PlayOneShot(hissClip, 0.6f);
	}

	private void TickLure(float dt)
	{
		if (luredBowl == null || !luredBowl.IsLuring)
		{
			if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false);
			if (srcEat != null) srcEat.Stop();
			luredBowl = null;
			EnterReturning();
			return;
		}

		// PHASE 0 — crawl down to the floor. If it can't make downward progress (it's on the CEILING,
		// where "down" isn't along the surface, or it's wedged), bail to the NavMesh which warps it
		// down to the floor — so it never gets stuck eating up high.
		if (lurePhase == 0)
		{
			lureDescendTimer -= dt;
			lureProgressTimer += dt;
			if (lureLastY - transform.position.y > 0.15f) { lureLastY = transform.position.y; lureProgressTimer = 0f; }
			bool reachedFloor = transform.position.y <= f4FloorY + 0.5f;
			bool notDescending = lureProgressTimer > 0.8f; // stuck / on a ceiling
			if (reachedFloor || notDescending || lureDescendTimer <= 0f)
			{
				// GUARANTEE it lands on the floor: raycast straight down and place it on that surface,
				// then hand off to the NavMesh. (Relying on the agent warp alone sometimes missed,
				// leaving it eating up high — this makes coming down deterministic.)
				if (CastWall(transform.position + Vector3.up * 0.5f, Vector3.down, 40f, out var floorHit))
					transform.position = floorHit.point + Vector3.up * 0.05f;
				surfaceNormal = Vector3.up;
				Vector3 fwd = transform.forward; fwd.y = 0f;
				if (fwd.sqrMagnitude > 0.01f)
					transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
				lurePhase = 1;
				SetAgent(true);
				return;
			}
			DescendWallStep(dt);
			return;
		}

		Vector3 target = luredBowl.EatPoint;
		float d = Vector3.Distance(transform.position, target);

		// PHASE 1 — walk across the floor to the bowl.
		if (lurePhase == 1)
		{
			if (agent != null && agent.isActiveAndEnabled)
			{
				if (!agent.isOnNavMesh) SetAgent(true); // retry the warp-to-floor if it missed
				if (agent.isOnNavMesh)
				{
					agent.isStopped = false;
					agent.SetDestination(target);
					Vector3 v = agent.velocity; v.y = 0f;
					if (v.sqrMagnitude > 0.04f)
						transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(v.normalized, Vector3.up), Mathf.Clamp01(turnSpeed * dt));
				}
			}
			if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false);
			if (srcEat != null) srcEat.volume = Mathf.Lerp(srcEat.volume, 0f, dt * 3f);
			// Only start eating once it's actually DOWN near the floor at the bowl (never eat up high).
			if (d <= 1.7f && transform.position.y <= f4FloorY + 0.9f) lurePhase = 2;
			return;
		}

		// PHASE 2 — at the bowl: STOP (pause) and start the eating timer. The spider just pauses by
		// the bowl — no separate eat anim. Stopping drives Speed->0 so the crawl pose freezes (paused).
		// (No touch-kill anywhere in the lure states, so the spider never attacks while distracted.)
		luredBowl.NotifyEating();
		if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = true;
		if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false); // stay in Crawl; pause via Speed 0
		if (srcEat != null) { srcEat.volume = 0.85f; if (srcEat.clip != null && !srcEat.isPlaying) srcEat.Play(); }
		Vector3 fb = target - transform.position; fb.y = 0f;
		if (fb.sqrMagnitude > 0.01f)
			transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(fb.normalized, Vector3.up), Mathf.Clamp01(turnSpeed * dt));
	}

	/// <summary>One frame of crawling straight down the current wall (stays glued via the down-cast).</summary>
	private void DescendWallStep(float dt)
	{
		float probeLen = bodyExtent + glueExtra * 2f + hoverDistance;
		Vector3 probeStart = transform.position + surfaceNormal * (bodyExtent + glueExtra);
		if (CastWall(probeStart, -surfaceNormal, probeLen, out var downHit))
		{
			transform.position = downHit.point + downHit.normal * hoverDistance;
			surfaceNormal = Vector3.Slerp(surfaceNormal, downHit.normal, Mathf.Clamp01(dt * 10f));
		}
		// Travel direction = world-down projected onto the wall plane.
		Vector3 t = Vector3.ProjectOnPlane(Vector3.down, surfaceNormal);
		if (t.sqrMagnitude < 0.0001f) t = Vector3.ProjectOnPlane(transform.forward, surfaceNormal); // ceiling fallback
		crawlTangent = t.sqrMagnitude > 0.0001f ? t.normalized : crawlTangent;
		transform.position += crawlTangent * crawlSpeed * dt;
		OrientToSurface(dt);
		if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false);
	}

	private void OpenNearbyDoors()
	{
		int n = Physics.OverlapSphereNonAlloc(transform.position, doorOpenRange, doorBuf, ~0, QueryTriggerInteraction.Collide);
		for (int i = 0; i < n; i++)
		{
			if (doorBuf[i] == null) continue;
			var d = doorBuf[i].GetComponentInParent<WhisperingShadows.Interactables.HingedDoorInteractable>();
			if (d != null && !d.IsOpen && !d.IsMoving && !d.Locked)
				d.Toggle(); // creepy: the door swings open as the spider arrives
		}
	}

	/// <summary>True if the first solid thing between the spider and the player is a DOOR (you ducked into a room).</summary>
	private bool PathToPlayerBlockedByDoor()
	{
		Vector3 origin = transform.position - surfaceNormal * (bodyExtent * 0.5f);
		Vector3 to = (player.position + Vector3.up * 0.5f) - origin;
		float dist = to.magnitude;
		if (dist < 0.1f) return false;

		int n = Physics.RaycastNonAlloc(origin, to.normalized, castBuf, dist, wallMask, QueryTriggerInteraction.Ignore);
		float bestDist = float.MaxValue;
		Transform bt = null;
		for (int i = 0; i < n; i++)
		{
			var t = castBuf[i].transform;
			if (t == null) continue;
			if (player != null && (t == player || t.IsChildOf(player))) continue;
			if (t.IsChildOf(transform)) continue;
			if (castBuf[i].distance < bestDist) { bestDist = castBuf[i].distance; bt = t; }
		}
		return bt != null && IsDoor(bt);
	}

	private void AttachToSurface(RaycastHit hit)
	{
		SetAgent(false);
		surfaceNormal = hit.normal;
		transform.position = hit.point + surfaceNormal * hoverDistance;
		// Prefer an upward-along-wall tangent so it climbs creepily; fall back to horizontal.
		Vector3 t = Vector3.ProjectOnPlane(Vector3.up, surfaceNormal);
		if (t.sqrMagnitude < 0.01f) t = Vector3.ProjectOnPlane(transform.forward, surfaceNormal);
		if (t.sqrMagnitude < 0.01f) t = Vector3.ProjectOnPlane(Vector3.forward, surfaceNormal);
		crawlTangent = t.normalized;
		ReorthoTangent();
		lostStreak = 0;
		state = State.Crawling;
	}

	// ───────────────────────── DESCEND / ATTACK ─────────────────────────

	private bool ShouldDescend()
	{
		if (cooldownTimer > 0f) return false;

		Vector3 g = transform.position; g.y = 0f;
		Vector3 p = player.position; p.y = 0f;
		if (Vector3.Distance(g, p) > attackTriggerDistance) return false;
		if (Vector3.Distance(transform.position, player.position) > attackTriggerDistance * verticalSlack) return false;

		// LOS: origin clearly off the surface (away from the wall/ceiling so we don't self-block).
		Vector3 origin = transform.position - surfaceNormal * (bodyExtent * 0.5f);
		Vector3 to = (player.position + Vector3.up) - origin;
		if (CastWall(origin, to.normalized, to.magnitude, out _)) return false; // a wall is between us
		return true;
	}

	private void EnterDescending()
	{
		SetAgent(false);
		state = State.Descending;
		lungeTimer = maxLungeSeconds;
		PlayOneShot(hissClip, 0.95f);
		if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false);
	}

	private void TickDescending(float dt)
	{
		lungeTimer -= dt;

		// Touch-kill.
		if (Vector3.Distance(transform.position, player.position) <= killDistance)
		{
			if (kill != null && !kill.IsDead) { kill.Kill(null, transform); handledKill = true; }
			return;
		}

		// Homing lunge to a clean floor point under the player (clamped so we never sink through).
		Vector3 target = player.position;
		if (CastWall(player.position + Vector3.up * 1f, Vector3.down, 4f, out var fh))
			target.y = Mathf.Max(fh.point.y + 0.1f, f4FloorY);
		else
			target.y = Mathf.Max(player.position.y - 0.8f, f4FloorY);

		transform.position = Vector3.MoveTowards(transform.position, target, lungeSpeed * dt);

		Vector3 vel = target - transform.position; vel.y = 0f;
		if (vel.sqrMagnitude > 0.001f)
			transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(vel.normalized, Vector3.up), Mathf.Clamp01(turnSpeed * dt));

		Vector3 gxz = transform.position; gxz.y = 0f;
		Vector3 pxz = player.position; pxz.y = 0f;
		bool escaped = Vector3.Distance(gxz, pxz) > attackTriggerDistance * 2f;
		if (lungeTimer <= 0f || escaped || Vector3.Distance(transform.position, target) < 0.3f)
		{
			cooldownTimer = attackCooldown;
			EnterReturning();
		}
	}

	private void EnterReturning()
	{
		SetAgent(false);
		state = State.Returning;
	}

	private void TickReturning(float dt)
	{
		if (ShouldDescend()) { EnterDescending(); return; }

		if (AcquireSurface(out var h))
		{
			Vector3 target = h.point + h.normal * hoverDistance;
			transform.position = Vector3.MoveTowards(transform.position, target, crawlSpeed * dt);
			Vector3 face = target - transform.position; face.y = 0f;
			if (face.sqrMagnitude > 0.001f)
				transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), Mathf.Clamp01(turnSpeed * dt));
			if (Vector3.Distance(transform.position, target) <= reattachSnap)
				AttachToSurface(h);
		}
		else
		{
			transform.position = Vector3.MoveTowards(transform.position, spawnPos, crawlSpeed * dt);
		}
	}

	// ───────────────────────── MEAT ─────────────────────────

	private void EnterEating()
	{
		SetAgent(false);
		state = State.Eating;
		eatTimer = meatEatSeconds;
		if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false); // pause via Speed 0, not a slow-crawl state
		if (srcEat != null) { srcEat.volume = 0.85f; if (srcEat.clip != null && !srcEat.isPlaying) srcEat.Play(); }
	}

	private void TickEating(float dt)
	{
		if (targetBait != null)
			transform.position = Vector3.MoveTowards(transform.position, targetBait.transform.position, crawlSpeed * dt);

		eatTimer -= dt;
		if (eatTimer <= 0f || targetBait == null)
		{
			if (targetBait != null) Destroy(targetBait.gameObject);
			targetBait = null;
			if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false);
			if (srcEat != null) srcEat.Stop();
			EnterReturning();
		}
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

	/// <summary>
	/// Called by a crossbow bolt hit. The spider is taken DOWN: it drops to the floor, plays the
	/// death animation, and lies there for downedSeconds — then revives and resumes hunting.
	/// (Meat is still the longer/safer distraction; the crossbow is a quick temporary takedown.)
	/// </summary>
	public void HitByBolt()
	{
		if (handledKill || state == State.Downed) return;
		EnterDowned();
	}

	// Back-compat alias (older callers referenced Flinch).
	public void Flinch() => HitByBolt();

	private void EnterDowned()
	{
		state = State.Downed;
		downedTimer = downedSeconds;
		SetAgent(false);
		if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false);
		if (anim != null && !string.IsNullOrEmpty(deadBool)) anim.SetBool(deadBool, true);
		if (srcEat != null) srcEat.Stop();
		if (srcSkitter != null) srcSkitter.volume = 0f;
		PlayOneShot(hissClip, 1f);
		luredBowl = null;
		Debug.Log("[WallCrawler] Hit by bolt — downed for " + downedSeconds + "s.");
	}

	private void TickDowned(float dt)
	{
		downedTimer -= dt;

		// Slump to the floor and lie there (upright-on-ground orientation).
		Vector3 origin = transform.position + Vector3.up * 0.3f;
		if (CastWall(origin, Vector3.down, 6f, out var floor))
		{
			Vector3 p = transform.position;
			p.y = Mathf.MoveTowards(p.y, floor.point.y, 3f * dt);
			transform.position = p;
		}
		Vector3 flatFwd = transform.forward; flatFwd.y = 0f;
		if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
		transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flatFwd.normalized, Vector3.up), dt * 4f);

		if (downedTimer <= 0f)
		{
			if (anim != null && !string.IsNullOrEmpty(deadBool)) anim.SetBool(deadBool, false);
			cooldownTimer = Mathf.Max(cooldownTimer, 1f); // brief grace before it can lunge again
			EnterReturning(); // get back on a wall and resume hunting
		}
	}

	// ───────────────────────── CONTAINMENT ─────────────────────────

	private void InitBounds()
	{
		boundMinY = f4FloorY - 0.5f;
		float ceil = spawnPos.y + maxClimbHeight;
		// Auto-detect the real ceiling above spawn so the ghost can crawl the ceiling but not above it.
		if (CastWall(spawnPos + Vector3.up * 0.2f, Vector3.up, maxClimbHeight + 2f, out var ch))
			ceil = ch.point.y;
		boundMaxY = ceil + 0.2f;
		boundsInit = true;
	}

	private void EnforceBounds()
	{
		if (!boundsInit) InitBounds();

		Vector3 a = transform.position; a.y = 0f;
		Vector3 b = player.position; b.y = 0f;
		bool escaped =
			transform.position.y > boundMaxY + 0.6f ||  // climbed over the roof
			transform.position.y < boundMinY - 0.6f ||  // fell below the floor
			Vector3.Distance(a, b) > maxLeashFromPlayer; // wandered out of the building

		if (escaped)
		{
			RecoverIntoBounds();
			return;
		}

		// Soft Y clamp so a normal crawl can never creep above the ceiling / under the floor.
		var p = transform.position;
		float cy = Mathf.Clamp(p.y, boundMinY, boundMaxY);
		if (!Mathf.Approximately(cy, p.y)) { p.y = cy; transform.position = p; }
	}

	private void RecoverIntoBounds()
	{
		// Snap back into play: reattach onto a wall near the player (creepy reappearance), or
		// fall back to spawn. Never leaves the spider drifting in the void.
		SetAgent(false);
		transform.position = player.position + Vector3.up * 1.0f;
		if (AcquireSurface(out var h))
		{
			AttachToSurface(h);
		}
		else
		{
			transform.position = spawnPos;
			state = State.Seeking;
			retryTimer = retryInterval;
		}
		cooldownTimer = Mathf.Max(cooldownTimer, 0.5f); // brief grace so it doesn't instantly lunge on respawn
		Debug.Log("[WallCrawler] Escaped building — recovered onto a wall near the player.");
	}

	// ───────────────────────── HELPERS ─────────────────────────

	/// <summary>Raycast that rejects the player, the ghost's own colliders, AND doors. Returns nearest valid wall hit.</summary>
	private bool CastWall(Vector3 origin, Vector3 dir, float dist, out RaycastHit best)
	{
		best = default;
		if (dir.sqrMagnitude < 0.0001f) return false;
		float bestDist = float.MaxValue;
		bool found = false;
		int n = Physics.RaycastNonAlloc(origin, dir.normalized, castBuf, dist, wallMask, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < n; i++)
		{
			var h = castBuf[i];
			var t = h.transform;
			if (t == null) continue;
			if (player != null && (t == player || t.IsChildOf(player))) continue;
			if (t.IsChildOf(transform)) continue;
			if (IsDoor(t)) continue; // never adhere to a door — it gets stuck clinging to the panel
			if (h.distance < bestDist) { bestDist = h.distance; best = h; found = true; }
		}
		return found;
	}

	/// <summary>
	/// True if this collider is a door (a hinge pivot, a door panel, or anything carrying a
	/// HingedDoorInteractable). The wall-crawler must IGNORE doors so it only sticks to structural
	/// walls/ceiling — otherwise it clings to a closed door and oscillates at the panel edges
	/// ("stuck on the door"). Note: structural walls named like "Wall_Door_01" start with "Wall"
	/// and are NOT excluded.
	/// </summary>
	private static bool IsDoor(Transform t)
	{
		Transform cur = t;
		int depth = 0;
		while (cur != null && depth < 6)
		{
			if (cur.GetComponent<WhisperingShadows.Interactables.HingedDoorInteractable>() != null) return true;
			string n = cur.name;
			if (n.EndsWith("_Hinge", System.StringComparison.OrdinalIgnoreCase)) return true;
			if (n.StartsWith("Door", System.StringComparison.OrdinalIgnoreCase)) return true; // "Door_01_Base"
			cur = cur.parent;
			depth++;
		}
		return false;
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
