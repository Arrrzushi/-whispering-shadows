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
	private enum State { Seeking, Crawling, Descending, Eating, Returning, GroundChase, LuredToBowl, Downed, CeilingStalk }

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

	[Header("Movement mode")]
	[Tooltip("GROUND MODE (default): reliable NavMesh hallway movement (no fragile wall-corner crawling). Leave ON.")]
	[SerializeField] private bool groundMode = true;

	[Tooltip("CEILING STALK: while in ground mode, the spider spends part of its time hanging from the CEILING tracking you overhead (creepy), and only DROPS to the floor to attack/kill or to eat. Off = pure floor chaser (reliable — current default).")]
	[SerializeField] private bool useCeilingStalk = false;
	[Tooltip("Seconds it stalks on the ceiling before dropping to a floor-chase stint.")]
	[SerializeField] private float ceilingStintSeconds = 9f;
	[Tooltip("Seconds it chases on the floor before climbing back up to the ceiling.")]
	[SerializeField] private float floorStintSeconds = 8f;
	[Tooltip("How far below the ceiling surface the body hangs (so the model doesn't clip into the ceiling).")]
	[SerializeField] private float ceilingHang = 0.35f;
	[Tooltip("Ceiling stalk speed (XZ tracking toward the player).")]
	[SerializeField] private float ceilingStalkSpeed = 2.2f;

	private float ceilingStintTimer, floorStintTimer, ceilingProgressTimer;
	private Vector3 ceilingLastPos;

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

	[Header("Containment (anti-escape, wall mode only)")]
	[Tooltip("Highest the ghost may climb above the floor (keeps it under the roof so it can't wrap over a wall-top to the exterior). Ceiling is auto-detected; this is the fallback/cap.")]
	[SerializeField] private float maxClimbHeight = 3.4f;

	private float boundMinY, boundMaxY;
	private bool boundsInit;
	private float recoverDebounce;

	[Header("Animator")]
	[SerializeField] private string speedParam = "Speed";
	[SerializeField] private string eatBool = "Eating";
	[SerializeField] private string deadBool = "Dead";

	[Header("Crossbow takedown")]
	[Tooltip("Seconds the spider stays downed (dead animation) after a crossbow bolt before reviving.")]
	[SerializeField] private float downedSeconds = 30f;
	private float downedTimer;

	[Header("Gun response (bullets can't kill it)")]
	[Tooltip("How far a bullet shoves the spider straight back (wall-clamped).")]
	[SerializeField] private float knockbackDistance = 1.6f;
	[Tooltip("Seconds the spider stays enraged (faster + more direct) after being shot.")]
	[SerializeField] private float enrageDuration = 5f;
	[Tooltip("Speed multiplier while enraged (crawl / ground-chase / ceiling).")]
	[SerializeField] private float enrageSpeedMul = 1.6f;
	[Tooltip("Stalk-bias multiplier while enraged (how hard it homes toward you).")]
	[SerializeField] private float enrageStalkBiasMul = 2f;
	private float enrageTimer;
	private bool enraged;
	private float baseCrawlSpeed, baseGroundChaseSpeed, baseStalkBias, baseCeilingStalkSpeed;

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

		// Remember base speeds so the gun's temporary "enrage" can multiply then cleanly restore them.
		baseCrawlSpeed = crawlSpeed;
		baseGroundChaseSpeed = groundChaseSpeed;
		baseStalkBias = stalkBias;
		baseCeilingStalkSpeed = ceilingStalkSpeed;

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

		if (groundMode)
		{
			// Start by stalking from the ceiling if enabled (creepy), else just chase on the floor.
			if (useCeilingStalk && EnterCeilingStalk()) { /* up top */ }
			else EnterGroundChase();
		}
		else
		{
			// Experimental wall/ceiling crawl.
			if (AcquireSurface(out var hit)) AttachToSurface(hit);
			else { state = State.Seeking; retryTimer = retryInterval; }
		}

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
		if (enraged) { enrageTimer -= dt; if (enrageTimer <= 0f) ApplyEnrage(false); }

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
			case State.CeilingStalk: TickCeilingStalk(dt); break;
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
		floorStintTimer = floorStintSeconds;
		// Stand the spider upright as it drops to the floor (no longer belly-to-wall).
		surfaceNormal = Vector3.up;
		SetAgent(true);
		PlayOneShot(hissClip, 0.7f);
	}

	// ───────────────────────── CEILING STALK ─────────────────────────

	/// <summary>Climb to the ceiling above the spider and start stalking the player from up there.
	/// Returns false (and does nothing) if there's no ceiling overhead — caller falls back to ground.</summary>
	private bool EnterCeilingStalk()
	{
		if (!FindCeilingAbove(transform.position, out float ceilY)) return false;
		state = State.CeilingStalk;
		ceilingStintTimer = ceilingStintSeconds;
		ceilingProgressTimer = 0f;
		ceilingLastPos = transform.position;
		SetAgent(false);             // ceiling movement is transform-driven, not NavMesh
		surfaceNormal = Vector3.down; // belly to the ceiling
		return true;
	}

	private void TickCeilingStalk(float dt)
	{
		// Attack chance: if the player is roughly beneath us and close, DROP to kill (the only reason
		// to come down besides eating). Reuses the tested lunge.
		Vector3 gXZ = transform.position; gXZ.y = 0f;
		Vector3 pXZ = player.position; pXZ.y = 0f;
		float xz = Vector3.Distance(gXZ, pXZ);
		if (xz <= attackTriggerDistance && cooldownTimer <= 0f) { EnterDescending(); return; }

		// Hold to the ceiling above our current XZ; if none, drop to a floor chase (reliable).
		if (!FindCeilingAbove(transform.position, out float ceilY)) { EnterGroundChase(); return; }
		Vector3 pos = transform.position;
		pos.y = Mathf.MoveTowards(pos.y, ceilY, 4f * dt);

		// Track the player's XZ — but only step where there's still ceiling (don't drift into a gap).
		Vector3 toPlayer = pXZ - gXZ;
		if (toPlayer.sqrMagnitude > 0.04f)
		{
			Vector3 dir = toPlayer.normalized;
			Vector3 cand = pos + dir * ceilingStalkSpeed * dt;
			if (FindCeilingAbove(cand, out float candCeil))
			{
				cand.y = Mathf.MoveTowards(pos.y, candCeil, 4f * dt);
				pos = cand;
			}
			// Face travel direction (yaw only; it hangs upside down via surfaceNormal=down).
			Vector3 face = dir; face.y = 0f;
			if (face.sqrMagnitude > 0.01f)
				transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), Mathf.Clamp01(turnSpeed * dt));
		}
		transform.position = pos;

		// Anti-stuck on the ceiling (e.g. wedged at a ceiling gap): drop to a floor chase.
		ceilingProgressTimer += dt;
		if ((transform.position - ceilingLastPos).sqrMagnitude > 0.09f) { ceilingLastPos = transform.position; ceilingProgressTimer = 0f; }
		else if (ceilingProgressTimer > 2f) { EnterGroundChase(); return; }

		// End of the ceiling stint → drop down and chase on the floor for a while.
		ceilingStintTimer -= dt;
		if (ceilingStintTimer <= 0f) EnterGroundChase();
	}

	/// <summary>Raycast up to find the ceiling above a point. Skips player/own/doors.</summary>
	private bool FindCeilingAbove(Vector3 fromXZ, out float ceilingHangY)
	{
		ceilingHangY = 0f;
		Vector3 origin = new Vector3(fromXZ.x, Mathf.Max(transform.position.y, f4FloorY + 0.3f), fromXZ.z);
		var hits = Physics.RaycastAll(origin, Vector3.up, 6f, ~0, QueryTriggerInteraction.Ignore);
		float best = float.MaxValue;
		bool found = false;
		for (int i = 0; i < hits.Length; i++)
		{
			var h = hits[i];
			var t = h.transform;
			if (t == null) continue;
			if (player != null && (t == player || t.IsChildOf(player))) continue;
			if (t.IsChildOf(transform)) continue;
			if (IsDoor(t)) continue;
			if (h.normal.y > -0.4f) continue;        // must face DOWN = a ceiling, not a wall
			if (h.point.y < best) { best = h.point.y; found = true; }
		}
		if (found) ceilingHangY = best - ceilingHang;
		return found;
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

		// Come DOWN to kill: if the player is close (even on the lower floor across the drop) and in
		// sight, lunge — a transform-driven homing drop that doesn't need a NavMesh path.
		if (ShouldDescend()) { EnterDescending(); return; }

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
			// Not on the NavMesh yet — keep retrying the warp (don't fall back to wall-seeking,
			// which is what kept getting the spider stuck). Ground mode never climbs walls.
			SetAgent(true);
			if (!groundMode && agent != null && !agent.isOnNavMesh)
			{
				SetAgent(false);
				state = State.Seeking;
				retryTimer = retryInterval;
			}
			return;
		}

		// Hybrid: after a floor-chase stint, climb back to the ceiling to stalk again (creepy cadence).
		if (groundMode && useCeilingStalk)
		{
			floorStintTimer -= dt;
			if (floorStintTimer <= 0f)
			{
				if (!EnterCeilingStalk()) floorStintTimer = 3f; // no ceiling here — keep chasing, retry soon
			}
		}
		// Only the experimental wall mode ever climbs an arbitrary wall.
		else if (!groundMode)
		{
			groundTimer -= dt;
			if (groundTimer <= 0f)
			{
				if (AcquireSurface(out var h)) { SetAgent(false); AttachToSurface(h); }
				else groundTimer = 2.5f;
			}
		}
	}

	private Vector3 lureFloorPoint;

	private void EnterLure(CodexFeedingBowl bowl)
	{
		luredBowl = bowl;
		state = State.LuredToBowl;
		PlayOneShot(hissClip, 0.6f);

		if (groundMode)
		{
			// Crawl directly to the eat-point (transform-driven). This crosses the terrace->floor
			// drop where there's NO NavMesh path — so it always reaches the food. No NavMesh touched.
			lurePhase = 3;
			SetAgent(false);
			return;
		}

		lurePhase = 0;             // descend to the floor first (visible drop)
		lureDescendTimer = 2.5f;   // hard cap on the descent
		SetAgent(false);           // descent is transform-driven
		// Compute the floor point UNDER the spider up front, robustly — this is what guarantees it
		// always comes down (the ceiling case used to leave it stuck up high).
		lureFloorPoint = FindFloorUnderMe();
	}

	/// <summary>
	/// Finds the real floor directly below the spider. Uses RaycastAll downward and SKIPS the
	/// surface it's currently clinging to (the ceiling/wall, within ~1m) so it doesn't mistake that
	/// for the floor — then takes the lowest upward-facing hit. Falls back to f4FloorY.
	/// </summary>
	private Vector3 FindFloorUnderMe()
	{
		Vector3 xz = transform.position;
		float floorY = f4FloorY;
		var hits = Physics.RaycastAll(transform.position + Vector3.up * 0.1f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore);
		float lowest = float.MaxValue;
		bool found = false;
		for (int i = 0; i < hits.Length; i++)
		{
			var h = hits[i];
			var t = h.transform;
			if (t == null) continue;
			if (player != null && (t == player || t.IsChildOf(player))) continue;
			if (t.IsChildOf(transform)) continue;       // own collider
			if (h.distance < 1.0f) continue;             // the surface we're clinging to (ceiling/wall)
			if (h.normal.y < 0.4f) continue;             // must face up = a floor, not a wall/ceiling underside
			if (h.point.y < lowest) { lowest = h.point.y; found = true; }
		}
		if (found) floorY = lowest;
		return new Vector3(xz.x, floorY + 0.05f, xz.z);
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

		// PHASE 3 (ground mode) — crawl straight to the eat-point beside the plate, dropping across
		// the terrace->floor ledge as needed. Pure transform movement: no NavMesh, crosses any gap.
		if (lurePhase == 3)
		{
			Vector3 tgt = luredBowl.EatPoint;
			transform.position = Vector3.MoveTowards(transform.position, tgt, crawlSpeed * dt);
			surfaceNormal = Vector3.up;
			Vector3 face = tgt - transform.position; face.y = 0f;
			if (face.sqrMagnitude > 0.01f)
				transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), Mathf.Clamp01(turnSpeed * dt));
			if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false);
			if (Vector3.Distance(transform.position, tgt) <= 0.7f) lurePhase = 2;
			return;
		}

		// PHASE 0 — DROP to the floor. Lerp straight down to the pre-computed floor point (works the
		// same whether on a wall or the ceiling), playing the crawl anim. Guaranteed to land.
		if (lurePhase == 0)
		{
			lureDescendTimer -= dt;
			Vector3 p = transform.position;
			p.x = lureFloorPoint.x; p.z = lureFloorPoint.z;
			p.y = Mathf.MoveTowards(p.y, lureFloorPoint.y, 6f * dt);
			transform.position = p;

			// Right itself upright as it comes down.
			surfaceNormal = Vector3.up;
			Vector3 fwd = transform.forward; fwd.y = 0f;
			if (fwd.sqrMagnitude > 0.01f)
				transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(fwd.normalized, Vector3.up), dt * 6f);
			if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false);

			if (transform.position.y <= lureFloorPoint.y + 0.05f || lureDescendTimer <= 0f)
			{
				transform.position = lureFloorPoint;
				lurePhase = 1;
				SetAgent(true);
			}
			return;
		}

		Vector3 target = luredBowl.EatPoint;
		float d = Vector3.Distance(transform.position, target);

		// PHASE 1 — crawl through the hallway to the dedicated eat-point beside the plate.
		if (lurePhase == 1)
		{
			if (agent != null && agent.isActiveAndEnabled)
			{
				if (!agent.isOnNavMesh) SetAgent(true); // retry the warp-to-floor if it missed
				if (agent.isOnNavMesh)
				{
					// Path to the eat-point, snapped onto the NavMesh so the route always resolves.
					Vector3 dest = target;
					if (NavMesh.SamplePosition(target, out var nh, 3f, NavMesh.AllAreas)) dest = nh.position;
					agent.isStopped = false;
					agent.SetDestination(dest);
					Vector3 v = agent.velocity; v.y = 0f;
					if (v.sqrMagnitude > 0.04f)
						transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(v.normalized, Vector3.up), Mathf.Clamp01(turnSpeed * dt));
				}
			}
			if (anim != null && !string.IsNullOrEmpty(eatBool)) anim.SetBool(eatBool, false);
			if (srcEat != null) srcEat.volume = Mathf.Lerp(srcEat.volume, 0f, dt * 3f);
			// Eat once it has actually arrived AT the eat-point (right next to the plate), on the floor.
			float flatD = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(target.x, target.z));
			if (flatD <= 1.1f && transform.position.y <= f4FloorY + 0.9f) lurePhase = 2;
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

		// LOS from an "eye" above the body — works whether it's on the floor, a wall, or the ceiling.
		Vector3 origin = transform.position + Vector3.up * 0.6f;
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
		// Ground mode never goes back to a wall — it just resumes the hallway chase.
		if (groundMode) { EnterGroundChase(); return; }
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

	/// <summary>
	/// Called by a GUN bullet. Bullets can't kill the spider — instead it gets shoved back a few steps
	/// (wall-clamped so it never punches through geometry) and ENRAGES for a few seconds: faster and
	/// homing harder toward you. A downed/dead spider ignores bullets.
	/// </summary>
	public void HitByBullet(Vector3 shooterPos)
	{
		if (handledKill || state == State.Downed) return;

		// Knockback: shove straight back along the horizontal shooter→spider direction.
		Vector3 away = transform.position - shooterPos; away.y = 0f;
		if (away.sqrMagnitude < 0.01f) away = -transform.forward;
		away.Normalize();
		float dist = knockbackDistance;
		if (CastWall(transform.position + Vector3.up * 0.4f, away, knockbackDistance + 0.3f, out var wh))
			dist = Mathf.Max(0f, wh.distance - 0.3f);
		Vector3 newPos = transform.position + away * dist;
		if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Warp(newPos);
		else transform.position = newPos;

		// Enrage (refreshes the timer on every hit).
		enrageTimer = enrageDuration;
		ApplyEnrage(true);
		PlayOneShot(hissClip, 0.9f);
	}

	private void ApplyEnrage(bool on)
	{
		enraged = on;
		crawlSpeed = on ? baseCrawlSpeed * enrageSpeedMul : baseCrawlSpeed;
		groundChaseSpeed = on ? baseGroundChaseSpeed * enrageSpeedMul : baseGroundChaseSpeed;
		stalkBias = on ? baseStalkBias * enrageStalkBiasMul : baseStalkBias;
		ceilingStalkSpeed = on ? baseCeilingStalkSpeed * enrageSpeedMul : baseCeilingStalkSpeed;
		if (agent != null) agent.speed = groundChaseSpeed;
	}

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
		// Ground mode is contained by the NavMesh itself — the anti-escape recovery (which teleported
		// the spider next to the player) must NOT run here. Only the experimental wall-crawl needs it.
		if (groundMode) return;

		if (!boundsInit) InitBounds();

		if (recoverDebounce > 0f) recoverDebounce -= Time.deltaTime;

		// "Escaped" = genuine GEOMETRY escape only (climbed over the roof / fell below the floor).
		// The old horizontal player-distance leash was removed: being far from the player is NORMAL,
		// and teleporting to spawn when spawn is also far from the player looped forever.
		bool escaped =
			transform.position.y > boundMaxY + 0.6f ||
			transform.position.y < boundMinY - 0.6f;

		if (escaped && recoverDebounce <= 0f)
		{
			recoverDebounce = 1f; // never recover more than once per second (extra loop guard)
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
		// Bring it back to its SPAWN point (never on top of the player — that was the jump-scare bug),
		// then reacquire a wall from there.
		SetAgent(false);
		transform.position = spawnPos;
		if (AcquireSurface(out var h)) AttachToSurface(h);
		else { state = State.Seeking; retryTimer = retryInterval; }
		cooldownTimer = Mathf.Max(cooldownTimer, 0.5f);
		Debug.Log("[WallCrawler] Out of bounds — recovered to spawn.");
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
