using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Floor 3 patient. Lies on bed seizing until the nurse screams.
/// On summon: stands + chases player. Dies to bullets.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CodexShootableTarget))]
public class CodexPatientNPC : MonoBehaviour
{
	public enum State { Seizing, Falling, Chasing, Dying, Dead }

	[Header("Detection / Kill")]
	[Tooltip("Slow crawl. Halved from 2.6.")]
	[SerializeField] private float chaseSpeed = 1.3f;
	[SerializeField] private float killDistance = 1.6f;
	[SerializeField] private float repathInterval = 0.4f;

	[Header("Animator params (set on Patient.fbx animator)")]
	[SerializeField] private string speedParam = "Speed";
	[SerializeField] private string wakeTrigger = "Wake";
	[SerializeField] private string dieTrigger = "Die";

	[Header("Audio (Resources)")]
	[SerializeField] private string idleMoanClip = "Audio/Scares/patient_idle_moan";
	[SerializeField] private string screamClip   = "Audio/Scares/patient_scream";
	[SerializeField] private string growlClip    = "Audio/Scares/patient_lunge_growl";
	[SerializeField] private string deathClip    = "Audio/Scares/patient_death";

	private State state;
	private Animator anim;
	private NavMeshAgent agent;
	private Transform player;
	private CodexKillSequence kill;
	private CodexShootableTarget target;
	private float repathTimer;

	private AudioSource srcLoop;
	private AudioSource srcOneShot;

	// Cached once — StickToGround runs every crawl frame, and GetComponentsInChildren
	// allocates a fresh array each call (GC spikes during the summon swarm).
	private Collider[] cachedCols;
	private bool[] cachedColWas;
	private Renderer[] cachedRends;
	private float groundSnapTimer;
	private bool waking;
	private bool useAgent; // true once we've placed the agent on the NavMesh after falling

	private void Awake()
	{
		anim = GetComponentInChildren<Animator>();
		// Agent drives movement; root motion would fight it (jitter/snap-back).
		if (anim != null) anim.applyRootMotion = false;
		agent = GetComponent<NavMeshAgent>();
		if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();
		agent.speed = chaseSpeed;
		agent.angularSpeed = 540f;
		agent.acceleration = 14f;
		agent.radius = 0.3f;
		agent.height = 1.8f;
		agent.baseOffset = 0f;
		agent.acceleration = 20f;
		agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance; // smooth, no jitter
		agent.autoBraking = false;
		// NOTE: do NOT set agent.isStopped here — the agent isn't on the NavMesh yet,
		// and isStopped throws "can only be called on an active agent" (per-patient log spam).
		// IMPORTANT: keep agent DISABLED while patient is on the bed.
		// Enabling it triggers an auto-snap to NavMesh which yanks the patient off the bed.
		agent.enabled = false;

		target = GetComponent<CodexShootableTarget>();
		target.OnKilled += _ => Die();

		var rb = GetComponent<Rigidbody>();
		if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

		cachedCols = GetComponentsInChildren<Collider>();
		cachedColWas = new bool[cachedCols.Length];
		cachedRends = GetComponentsInChildren<Renderer>();

		srcLoop = MakeSource(true, 0.6f, 14f);
		srcOneShot = MakeSource(false, 1f, 25f);
	}

	private void OnEnable()
	{
		CodexNurseGhost.OnNurseSummonGlobal += HandleSummon;
	}

	private void OnDisable()
	{
		CodexNurseGhost.OnNurseSummonGlobal -= HandleSummon;
	}

	private void Start()
	{
		var p = GameObject.FindGameObjectWithTag("Player");
		if (p != null)
		{
			player = p.transform;
			kill = p.GetComponent<CodexKillSequence>();

			// Don't physically shove the player (was pushing them through walls / out of the building).
			// Colliders stay solid so bullets still hit — we only ignore patient<->player contact.
			var cc = p.GetComponent<CharacterController>();
			if (cc != null && cachedCols != null)
				foreach (var col in cachedCols)
					if (col != null) Physics.IgnoreCollision(col, cc, true);
		}

		EnterSeizing();
		// Seize EXACTLY where placed (on the bed). They only drop to the floor when summoned,
		// via the roll-off-bed sequence in WakeAndFall(). No start snap = no "lifted off bed" look.
	}

	[Header("Placement / ground")]
	[Tooltip("On spawn, drop the patient onto the floor below (fixes the 'floating' look). Uncheck to keep exact placement.")]
	[SerializeField] private bool snapToGroundOnStart = true;
	[Tooltip("Y offset from the floor hit point. 0 = pivot exactly on the floor. Tweak if the crawl pose sits high/low.")]
	[SerializeField] private float groundedYOffset = 0f;
	[Tooltip("Skip these surfaces when finding the floor (so patients land on the floor, not the mattress).")]
	[SerializeField] private string[] groundIgnoreNameContains = { "Bed" };

	// Sets the patient's Y to the floor directly below (ignoring its own colliders and beds).
	private void StickToGround()
	{
		if (!TryFindFloorY(out float floorY)) return;
		// Ground the MESH BOTTOM to the floor, not the pivot — the crawl pose's body can sit far
		// from the transform pivot, which is what made them "float in the air" while chasing.
		float meshOffset = ComputeMeshGroundOffset();
		transform.position = new Vector3(transform.position.x, floorY + groundedYOffset + meshOffset, transform.position.z);
	}

	// Distance the transform pivot sits above the lowest point of the visible mesh (current pose).
	private float ComputeMeshGroundOffset()
	{
		if (cachedRends == null || cachedRends.Length == 0) return 0f;
		bool any = false;
		Bounds b = default;
		for (int i = 0; i < cachedRends.Length; i++)
		{
			if (cachedRends[i] == null) continue;
			if (!any) { b = cachedRends[i].bounds; any = true; }
			else b.Encapsulate(cachedRends[i].bounds);
		}
		if (!any) return 0f;
		return transform.position.y - b.min.y;
	}

	// Raycasts down (ignoring own colliders + beds) to find the floor Y below the patient.
	private bool TryFindFloorY(out float floorY)
	{
		floorY = 0f;
		var cols = cachedCols;
		if (cols == null) return false;
		for (int i = 0; i < cols.Length; i++)
		{
			if (cols[i] == null) continue;
			cachedColWas[i] = cols[i].enabled;
			cols[i].enabled = false;
		}

		var hits = Physics.RaycastAll(transform.position + Vector3.up * 1.2f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);

		for (int i = 0; i < cols.Length; i++) if (cols[i] != null) cols[i].enabled = cachedColWas[i];

		float bestDist = float.MaxValue;
		bool found = false;
		foreach (var h in hits)
		{
			if (h.collider == null) continue;
			if (IsIgnoredGround(h.collider)) continue;
			if (h.distance < bestDist) { bestDist = h.distance; floorY = h.point.y; found = true; }
		}
		return found;
	}

	private bool IsIgnoredGround(Collider c)
	{
		if (groundIgnoreNameContains == null) return false;
		string n = c.name;
		string rootN = c.transform.root != null ? c.transform.root.name : "";
		foreach (var tok in groundIgnoreNameContains)
		{
			if (string.IsNullOrEmpty(tok)) continue;
			if (n.IndexOf(tok, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
			if (rootN.IndexOf(tok, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
		}
		return false;
	}

	private void Update()
	{
		if (state == State.Dead || state == State.Dying) return;
		if (player == null) return;

		// Fallback wake — in case the nurse's summon event was missed (timing/subscription).
		if (state == State.Seizing && CodexNurseGhost.HasSummoned)
			BeginWake();

		float d = Vector3.Distance(transform.position, player.position);

		// Mute audio if player is on a different floor
		bool differentFloor = Mathf.Abs(player.position.y - transform.position.y) > 2f;
		if (differentFloor)
		{
			if (srcLoop != null) srcLoop.volume = 0f;
			return;
		}

		switch (state)
		{
			case State.Seizing:
				if (srcLoop != null) srcLoop.volume = Mathf.Lerp(srcLoop.volume, 0.45f, Time.deltaTime * 2f);
				break;

			case State.Chasing:
				if (useAgent && agent != null && agent.isOnNavMesh)
					AgentChase();
				else
					CrawlTowardPlayer();

				// Crawl clip plays at a steady loop rate.
				if (anim != null && !string.IsNullOrEmpty(speedParam))
					anim.SetFloat(speedParam, 1f);

				if (d <= killDistance)
					ApplyBlurHit();
				break;
		}
	}

	private void EnterSeizing()
	{
		state = State.Seizing;
		if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
		if (anim != null && !string.IsNullOrEmpty(speedParam))
			anim.SetFloat(speedParam, 0f);

		var clip = Resources.Load<AudioClip>(idleMoanClip);
		if (clip != null && srcLoop != null) { srcLoop.clip = clip; srcLoop.Play(); }
	}

	private void HandleSummon()
	{
		if (state != State.Seizing) return;
		BeginWake();
	}

	private void BeginWake()
	{
		if (waking || state != State.Seizing) return;
		waking = true;
		StartCoroutine(WakeAndFall());
	}

	// Roll/fall off the bed onto the floor, THEN start crawling toward the player.
	private IEnumerator WakeAndFall()
	{
		state = State.Falling;
		// F3 has no usable NavMesh here, and an off-mesh agent pins the transform — crawl by transform.
		if (agent != null) agent.enabled = false;

		if (anim != null && !string.IsNullOrEmpty(wakeTrigger))
			anim.SetTrigger(wakeTrigger);
		PlayOneShot(screamClip, 1f);

		Vector3 startPos = transform.position;
		Vector3 endPos = startPos;
		if (TryFindFloorY(out float fy)) endPos.y = fy + groundedYOffset;

		// Tumble off the bed edge — toward the player if known, else sideways.
		Vector3 off = transform.right;
		if (player != null)
		{
			Vector3 toP = player.position - transform.position; toP.y = 0f;
			if (toP.sqrMagnitude > 0.01f) off = toP.normalized;
		}
		endPos += off * 0.6f;

		Quaternion startRot = transform.rotation;
		Quaternion endRot = (off.sqrMagnitude > 0.01f)
			? Quaternion.LookRotation(new Vector3(off.x, 0f, off.z))
			: startRot;

		float dur = 0.7f, t = 0f;
		while (t < dur)
		{
			t += Time.deltaTime;
			float k = t / dur;
			transform.position = Vector3.Lerp(startPos, endPos, k);
			// Pitch forward, peaking mid-fall, then settle upright for the crawl pose = "rolls off the bed".
			float pitch = Mathf.Sin(k * Mathf.PI) * 70f;
			transform.rotation = Quaternion.Slerp(startRot, endRot, k) * Quaternion.Euler(pitch, 0f, 0f);
			yield return null;
		}

		transform.position = endPos;
		transform.rotation = endRot;
		StickToGround(); // land the mesh bottom flush on the floor

		OpenNearestDoor(5f);

		// Now on the floor — hand movement to the NavMeshAgent (pathfinds out the door, around
		// walls, and stays grounded — same as the nurse). Falls back to transform crawl if there's
		// no NavMesh where we landed.
		useAgent = false;
		if (agent != null && NavMesh.SamplePosition(transform.position, out var navHit, 5f, NavMesh.AllAreas))
		{
			agent.enabled = true;
			agent.Warp(navHit.position);
			if (agent.isOnNavMesh)
			{
				agent.speed = chaseSpeed;
				agent.isStopped = false;
				useAgent = true;
			}
		}

		state = State.Chasing;
		Invoke(nameof(QueueGrowl), 1.0f);
	}

	// Transform-driven crawl toward the player (no NavMesh). Opens doors, slides along walls,
	// and sticks to the floor every frame so the patient crawls along the ground.
	private void CrawlTowardPlayer()
	{
		if (player == null) return;

		Vector3 dir = player.position - transform.position;
		dir.y = 0f;
		if (dir.sqrMagnitude > 0.0025f)
		{
			dir.Normalize();

			// Door / wall ahead?
			Vector3 origin = transform.position + Vector3.up * 0.5f;
			if (Physics.Raycast(origin, dir, out var hit, 0.9f, ~0, QueryTriggerInteraction.Ignore))
			{
				var door = hit.collider.GetComponentInParent<WhisperingShadows.Interactables.HingedDoorInteractable>();
				if (door != null)
				{
					if (!door.IsOpen && !door.IsMoving) door.Toggle();
				}
				else
				{
					Vector3 slide = Vector3.ProjectOnPlane(dir, hit.normal);
					slide.y = 0f;
					if (slide.sqrMagnitude > 0.01f) dir = slide.normalized;
				}
			}

			transform.position += dir * chaseSpeed * Time.deltaTime;
			transform.rotation = Quaternion.Slerp(transform.rotation,
				Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z)), Time.deltaTime * 6f);
		}

		// Re-snap to the floor on a fixed cadence rather than every frame — same look,
		// far fewer RaycastAll calls when the whole ward is crawling at once.
		groundSnapTimer -= Time.deltaTime;
		if (groundSnapTimer <= 0f)
		{
			groundSnapTimer = 0.08f;
			StickToGround();
		}
	}

	// NavMesh chase (preferred): pathfinds out the door + around walls, and stays grounded.
	private void AgentChase()
	{
		repathTimer -= Time.deltaTime;
		if (repathTimer <= 0f)
		{
			repathTimer = repathInterval;
			agent.SetDestination(player.position);
		}
		TryOpenDoorAhead();
	}

	// The NavMesh was baked with doorways open, so the path runs through doors — open the
	// physical door in our way so we visibly come THROUGH it instead of clipping the closed slab.
	private void TryOpenDoorAhead()
	{
		Vector3 dir = agent.desiredVelocity;
		dir.y = 0f;
		if (dir.sqrMagnitude < 0.04f) return;
		dir.Normalize();
		if (Physics.Raycast(transform.position + Vector3.up * 0.5f, dir, out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
		{
			var door = hit.collider.GetComponentInParent<WhisperingShadows.Interactables.HingedDoorInteractable>();
			if (door != null && !door.IsOpen && !door.IsMoving) door.Toggle();
		}
	}

	private void OpenNearestDoor(float radius)
	{
		var doors = FindObjectsOfType<WhisperingShadows.Interactables.HingedDoorInteractable>();
		WhisperingShadows.Interactables.HingedDoorInteractable best = null;
		float bestSq = radius * radius;
		foreach (var dr in doors)
		{
			if (dr == null) continue;
			float sq = (dr.transform.position - transform.position).sqrMagnitude;
			if (sq < bestSq) { bestSq = sq; best = dr; }
		}
		if (best != null && !best.IsOpen && !best.IsMoving) best.Toggle();
	}

	private void QueueGrowl()
	{
		if (state == State.Chasing) PlayOneShot(growlClip, 0.85f);
	}

	// Patients no longer kill — each touch blurs the player's vision (8 hits = blind, 30s per hit).
	private void ApplyBlurHit()
	{
		var vb = CodexVisionBlur.Instance;
		if (vb == null && player != null) vb = player.GetComponent<CodexVisionBlur>();
		if (vb != null) vb.RegisterHit();
	}

	private void Die()
	{
		state = State.Dying;
		if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
		if (anim != null && !string.IsNullOrEmpty(dieTrigger))
			anim.SetTrigger(dieTrigger);
		if (srcLoop != null) srcLoop.Stop();
		PlayOneShot(deathClip, 1f);

		// Notify the gate system so it can mark this room as "cleared"
		CodexPatientNPC.OnPatientKilledGlobal?.Invoke(this);

		Invoke(nameof(FinalizeDead), 2.5f);
	}

	public static event System.Action<CodexPatientNPC> OnPatientKilledGlobal;

	private void FinalizeDead()
	{
		state = State.Dead;
		// Leave the body in place — disable collider so player can walk through.
		var cols = GetComponentsInChildren<Collider>();
		foreach (var c in cols) c.enabled = false;
		if (agent != null) agent.enabled = false;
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
