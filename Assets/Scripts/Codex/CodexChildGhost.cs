using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public class CodexChildGhost : MonoBehaviour
{
	public enum State { Counting, Turning, Chasing, Stunned, CheckingBed, Returning }

	[Header("Detection")]
	[SerializeField] private float seeDistance = 20f;
	[SerializeField] private float frustumDot = 0.35f;
	[SerializeField] private float killDistance = 1.6f;
	[SerializeField] private float giveUpSeconds = 8f;

	[Header("Movement")]
	[SerializeField] private float walkSpeed = 1.8f;
	[SerializeField] private float chaseSpeed = 5.5f;
	[SerializeField] private float turnDuration = 1.3f;

	[Header("Camera Weakness")]
	[SerializeField] private float cameraSlowMultiplier = 0.1f;
	[SerializeField] private float stunDuration = 4f;
	[SerializeField] private float bedCheckRadius = 15f;

	[Header("Anim parameters")]
	[SerializeField] private string speedParam = "Speed";
	[SerializeField] private string turnTrigger = "Turn";

	[Header("Audio")]
	[SerializeField] private AudioClip countingLoop;
	[SerializeField] private AudioClip screamClip;
	[SerializeField] private AudioClip footstepsLoop;
	[SerializeField] private AudioClip stunCryClip;

	private NavMeshAgent agent;
	private Animator anim;
	private Transform player;
	private CodexPlayerHide playerHide;
	private CodexKillSequence kill;
	private CodexPlayerStance stance;
	private CodexPhotoCameraController photoCam;

	private Vector3 spawnPos;
	private Quaternion spawnRot;
	private State state;
	private float stateTimer;
	private bool cameraAimedAtMe;
	private bool wasHiddenLastFrame;

	private List<CodexBedHideInteractable> bedsToCheck = new List<CodexBedHideInteractable>();
	private int currentBedIndex;
	private float bedLookTimer;
	private bool atBedside;

	private AudioSource srcCounting;
	private AudioSource srcFootsteps;
	private AudioSource srcOneShot;

	private void Awake()
	{
		anim = GetComponent<Animator>();

		var rb = GetComponent<Rigidbody>();
		if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

		agent = GetComponent<NavMeshAgent>();
		if (agent == null)
			agent = gameObject.AddComponent<NavMeshAgent>();

		agent.speed = walkSpeed;
		agent.angularSpeed = 360f;
		agent.acceleration = 12f;
		agent.radius = 0.3f;
		agent.height = 1.8f;
		agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
		agent.autoBraking = false;

		spawnPos = transform.position;
		spawnRot = transform.rotation;

		srcCounting = MakeSource(loop: true, vol: 0.85f, maxDist: 22f);
		srcFootsteps = MakeSource(loop: true, vol: 0f, maxDist: 18f);
		srcOneShot = MakeSource(loop: false, vol: 1f, maxDist: 30f);

		if (countingLoop == null) countingLoop = Resources.Load<AudioClip>("Audio/Scares/kid_counting");
		if (countingLoop == null) countingLoop = Resources.Load<AudioClip>("Audio/Scares/whisper_ambient");
		if (footstepsLoop == null) footstepsLoop = Resources.Load<AudioClip>("Audio/Scares/kid_footsteps");
		if (footstepsLoop == null) footstepsLoop = Resources.Load<AudioClip>("Audio/Scares/ghost_footsteps");
		if (screamClip == null) screamClip = Resources.Load<AudioClip>("Audio/Scares/kid_scream");
		if (screamClip == null) screamClip = Resources.Load<AudioClip>("Audio/Scares/scream");
		if (stunCryClip == null) stunCryClip = Resources.Load<AudioClip>("Audio/Scares/kid_cry");
		if (stunCryClip == null) stunCryClip = screamClip;

		if (countingLoop != null) { srcCounting.clip = countingLoop; srcCounting.Play(); }
		if (footstepsLoop != null) { srcFootsteps.clip = footstepsLoop; srcFootsteps.Play(); }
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

	private void Start()
	{
		var p = GameObject.FindGameObjectWithTag("Player");
		if (p != null)
		{
			player = p.transform;
			playerHide = p.GetComponent<CodexPlayerHide>() ?? p.AddComponent<CodexPlayerHide>();
			stance = p.GetComponent<CodexPlayerStance>();
			kill = p.GetComponent<CodexKillSequence>();
			if (kill == null) kill = p.AddComponent<CodexKillSequence>();
			photoCam = p.GetComponent<CodexPhotoCameraController>();
		}

		// Only warp to NavMesh if it's on the SAME floor (don't teleport to Floor 1)
		if (agent != null && !agent.isOnNavMesh)
		{
			if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
			{
				if (Mathf.Abs(hit.position.y - transform.position.y) < 1.5f)
				{
					agent.Warp(hit.position);
					Debug.Log($"[CodexChildGhost] Warped to NavMesh at {hit.position}");
				}
				else
				{
					Debug.LogWarning($"[CodexChildGhost] Nearest NavMesh is on a different floor (Y={hit.position.y:F1} vs {transform.position.y:F1}). Staying put.");
				}
			}
		}

		Debug.Log($"[CodexChildGhost] Started -- onNavMesh={agent != null && agent.isOnNavMesh} player={player != null} pos={transform.position}");
		EnterState(State.Counting);
	}

	private void OnEnable()
	{
		CodexPhotoCameraController.OnPhotoTakenGlobal += OnPhotoTaken;
	}

	private void OnDisable()
	{
		CodexPhotoCameraController.OnPhotoTakenGlobal -= OnPhotoTaken;
	}

	private void Update()
	{
		if (player == null) return;
		if (kill != null && kill.IsDead) return;

		float d = Vector3.Distance(transform.position, player.position);

		bool differentFloor = Mathf.Abs(player.position.y - transform.position.y) > 2f;
		if (differentFloor)
		{
			if (srcCounting != null) srcCounting.volume = 0f;
			if (srcFootsteps != null) srcFootsteps.volume = 0f;
			if (srcOneShot != null) srcOneShot.volume = 0f;
			return;
		}

		if (srcCounting != null && srcCounting.isPlaying && state == State.Counting)
			srcCounting.volume = Mathf.Lerp(srcCounting.volume, 0.85f, Time.deltaTime * 3f);

		if (srcFootsteps != null)
		{
			float vel = 0f;
			if (state == State.Chasing) vel = cameraAimedAtMe ? chaseSpeed * cameraSlowMultiplier : chaseSpeed;
			else if (state == State.CheckingBed || state == State.Returning) vel = walkSpeed;
			if (anim != null && !string.IsNullOrEmpty(speedParam))
				anim.SetFloat(speedParam, vel);
			srcFootsteps.volume = Mathf.Lerp(srcFootsteps.volume, Mathf.Clamp01(vel / chaseSpeed) * 0.9f, Time.deltaTime * 4f);
		}

		cameraAimedAtMe = IsCameraAimedAtMe();

		switch (state)
		{
			case State.Counting:    TickCounting(d); break;
			case State.Turning:     break;
			case State.Chasing:     TickChasing(d); break;
			case State.Stunned:     TickStunned(); break;
			case State.CheckingBed: TickCheckingBed(d); break;
			case State.Returning:   TickReturning(); break;
		}

		wasHiddenLastFrame = playerHide != null && playerHide.IsHidden;
	}

	// --- MOVEMENT (NavMeshAgent, direct fallback when no path) ---

	private void MoveTo(Vector3 target, float speed)
	{
		if (agent != null && agent.isOnNavMesh)
		{
			agent.isStopped = false;
			agent.speed = speed;
			agent.SetDestination(target);

			// NavMesh path works — let agent handle it
			if (agent.hasPath)
				return;
		}

		// No path — nudge directly toward target with wall check
		Vector3 dir = target - transform.position;
		dir.y = 0f;
		if (dir.sqrMagnitude < 0.25f) return;
		dir = dir.normalized;

		Vector3 rayOrigin = transform.position + Vector3.up * 0.5f;
		if (Physics.Raycast(rayOrigin, dir, out RaycastHit hit, 0.5f) && !hit.collider.isTrigger)
		{
			var door = hit.collider.GetComponentInParent<WhisperingShadows.Interactables.HingedDoorInteractable>();
			if (door != null)
			{
				if (!door.IsOpen && !door.IsMoving)
					door.Toggle();
			}
			else
			{
				Vector3 slide = Vector3.ProjectOnPlane(dir, hit.normal).normalized;
				if (slide.sqrMagnitude > 0.01f)
					dir = slide;
				else
					return;
			}
		}

		// Move and sync agent position so it doesn't fight
		Vector3 newPos = transform.position + dir * speed * Time.deltaTime;
		if (agent != null && agent.isOnNavMesh)
			agent.Warp(newPos);
		else
			transform.position = newPos;

		Vector3 faceDir = target - transform.position;
		faceDir.y = 0f;
		if (faceDir.sqrMagnitude > 0.01f)
			transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(faceDir), Time.deltaTime * 6f);
	}

	private void StopMoving()
	{
		if (agent == null || !agent.isOnNavMesh) return;
		agent.isStopped = true;
		agent.ResetPath();
	}

	// --- CAMERA INTERACTION ---

	private bool IsCameraAimedAtMe()
	{
		if (photoCam == null || !photoCam.CameraModeActive) return false;

		var cam = Camera.main;
		if (cam == null) return false;

		Vector3 toKid = (transform.position + Vector3.up * 1.0f) - cam.transform.position;
		float dist = toKid.magnitude;
		if (dist > seeDistance) return false;

		Vector3 dirN = toKid / dist;
		return Vector3.Dot(cam.transform.forward, dirN) > frustumDot;
	}

	private void OnPhotoTaken(CodexPhotoCameraController controller)
	{
		if (state == State.Counting || state == State.Stunned) return;
		if (!IsCameraAimedAtMe()) return;

		float dist = Vector3.Distance(transform.position, player.position);
		if (dist > seeDistance) return;

		EnterState(State.Stunned);
	}

	// --- STATE: COUNTING ---

	private void TickCounting(float d)
	{
		bool hidden = playerHide != null && playerHide.IsHidden;
		if (!hidden && d <= killDistance)
		{
			DoKill();
			return;
		}

		if (PlayerCanSeeMe(d))
			StartCoroutine(TurnRoutine());
	}

	private IEnumerator TurnRoutine()
	{
		state = State.Turning;
		StopMoving();
		if (anim != null && !string.IsNullOrEmpty(turnTrigger)) anim.SetTrigger(turnTrigger);
		if (srcOneShot != null && screamClip != null) srcOneShot.PlayOneShot(screamClip, 1f);
		if (srcCounting != null) srcCounting.Stop();

		float t = 0f;
		while (t < turnDuration)
		{
			t += Time.deltaTime;
			if (player != null)
			{
				Vector3 dir = player.position - transform.position;
				dir.y = 0f;
				if (dir.sqrMagnitude > 0.001f)
				{
					Quaternion target = Quaternion.LookRotation(dir.normalized);
					transform.rotation = Quaternion.Slerp(transform.rotation, target, Time.deltaTime * 4f);
				}
			}
			yield return null;
		}

		EnterState(State.Chasing);
	}

	// --- STATE: CHASING ---

	private void TickChasing(float d)
	{
		if (kill != null && kill.IsDead) return;

		bool hidden = playerHide != null && playerHide.IsHidden;

		if (hidden && !wasHiddenLastFrame && HasLineOfSight())
		{
			EnterState(State.CheckingBed);
			return;
		}

		if (hidden)
		{
			stateTimer += Time.deltaTime;
			if (stateTimer >= giveUpSeconds)
			{
				EnterState(State.Returning);
				return;
			}
		}
		else
		{
			stateTimer = 0f;
		}

		if (!hidden && d > seeDistance * 1.5f)
		{
			EnterState(State.Returning);
			return;
		}

		float currentSpeed = cameraAimedAtMe ? chaseSpeed * cameraSlowMultiplier : chaseSpeed;

		if (hidden)
		{
			// Player is hidden — stop chasing, don't walk up to them
			StopMoving();
		}
		else
		{
			MoveTo(player.position, currentSpeed);

			if (d <= killDistance)
				DoKill();
		}

		if (Time.frameCount % 60 == 0)
			Debug.Log($"[CodexChildGhost] CHASING dist={d:F1} speed={currentSpeed:F1} hidden={hidden}");
	}

	// --- STATE: STUNNED ---

	private void TickStunned()
	{
		stateTimer -= Time.deltaTime;
		if (stateTimer <= 0f)
			EnterState(State.Returning);
	}

	// --- STATE: CHECKING BEDS ---

	private void TickCheckingBed(float d)
	{
		if (kill != null && kill.IsDead) return;

		bool hidden = playerHide != null && playerHide.IsHidden;
		if (!hidden)
		{
			atBedside = false;
			EnterState(State.Chasing);
			return;
		}

		if (bedsToCheck.Count == 0 || currentBedIndex >= bedsToCheck.Count)
		{
			atBedside = false;
			EnterState(State.Returning);
			return;
		}

		var bed = bedsToCheck[currentBedIndex];
		if (bed == null)
		{
			atBedside = false;
			currentBedIndex++;
			return;
		}

		Vector3 bedPos = bed.transform.position;
		Vector3 dirToBed = bedPos - transform.position;
		dirToBed.y = 0f;
		float distToBed = dirToBed.magnitude;

		if (!atBedside)
		{
			// Walk toward the bed, stop 1.8m away
			Vector3 stopPos = distToBed > 1.8f
				? bedPos - dirToBed.normalized * 1.8f
				: transform.position;

			float distToStop = Vector3.Distance(transform.position, stopPos);
			if (distToStop > 0.4f)
			{
				float currentSpeed = cameraAimedAtMe ? walkSpeed * cameraSlowMultiplier : walkSpeed;
				MoveTo(stopPos, currentSpeed);
				return;
			}

			// Arrived at bedside — start looking around
			atBedside = true;
			bedLookTimer = 5.5f;
			StopMoving();
		}

		// At bedside — idle and look around
		StopMoving();
		if (anim != null && !string.IsNullOrEmpty(speedParam))
			anim.SetFloat(speedParam, 0f);

		// Slowly look left and right (ping-pong rotation)
		float lookAngle = Mathf.Sin(bedLookTimer * 1.8f) * 55f;
		Vector3 bedDir = dirToBed.magnitude > 0.1f ? dirToBed.normalized : transform.forward;
		Quaternion baseRot = Quaternion.LookRotation(bedDir);
		Quaternion lookRot = baseRot * Quaternion.Euler(0f, lookAngle, 0f);
		transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, Time.deltaTime * 3f);

		bedLookTimer -= Time.deltaTime;

		// Halfway through the look, check if player is under THIS bed
		if (bedLookTimer <= 2.5f && bedLookTimer > 2.3f)
		{
			float playerDistToBed = Vector3.Distance(player.position, bedPos);
			if (hidden && playerDistToBed < 3f)
			{
				DoKill(true);
				return;
			}
		}

		if (bedLookTimer <= 0f)
		{
			atBedside = false;
			currentBedIndex++;
		}
	}

	// --- STATE: RETURNING ---

	private void TickReturning()
	{
		MoveTo(spawnPos, walkSpeed);

		if (Vector3.Distance(transform.position, spawnPos) < 1f)
			StartCoroutine(SnapToSpawnAndCount());
	}

	private IEnumerator SnapToSpawnAndCount()
	{
		state = State.Turning;
		StopMoving();

		float t = 0f;
		while (t < 0.6f)
		{
			t += Time.deltaTime;
			transform.rotation = Quaternion.Slerp(transform.rotation, spawnRot, Time.deltaTime * 5f);
			yield return null;
		}

		if (agent != null && agent.isOnNavMesh)
			agent.Warp(spawnPos);
		else
			transform.position = spawnPos;

		transform.rotation = spawnRot;
		EnterState(State.Counting);
	}

	// --- STATE ENTRY ---

	private void EnterState(State s)
	{
		state = s;
		stateTimer = 0f;

		switch (s)
		{
			case State.Counting:
				StopMoving();
				if (srcCounting != null && countingLoop != null && !srcCounting.isPlaying)
					srcCounting.Play();
				break;

			case State.Chasing:
				if (srcCounting != null) srcCounting.Stop();
				break;

			case State.Stunned:
				stateTimer = stunDuration;
				StopMoving();
				if (srcCounting != null) srcCounting.Stop();
				if (srcOneShot != null && stunCryClip != null)
					srcOneShot.PlayOneShot(stunCryClip, 1f);
				break;

			case State.CheckingBed:
				if (srcCounting != null) srcCounting.Stop();
				GatherNearbyBeds();
				currentBedIndex = 0;
				atBedside = false;
				break;

			case State.Returning:
				if (srcCounting != null) srcCounting.Stop();
				break;
		}
	}

	// --- DETECTION ---

	private bool PlayerCanSeeMe(float d)
	{
		if (d > seeDistance) return false;
		if (playerHide != null && playerHide.IsHidden) return false;

		var cam = Camera.main;
		if (cam == null) return false;
		Vector3 toKid = (transform.position + Vector3.up * 1.0f) - cam.transform.position;
		float dist = toKid.magnitude;
		if (dist > seeDistance) return false;
		Vector3 dirN = toKid / dist;
		if (Vector3.Dot(cam.transform.forward, dirN) < frustumDot) return false;

		if (Physics.Raycast(cam.transform.position, dirN, out RaycastHit hit, dist + 0.2f))
			return hit.transform == transform || hit.transform.IsChildOf(transform);

		return true;
	}

	private bool HasLineOfSight()
	{
		if (player == null) return false;
		Vector3 origin = transform.position + Vector3.up * 1.0f;
		Vector3 target = player.position + Vector3.up * 0.5f;
		Vector3 dir = target - origin;

		if (Physics.Raycast(origin, dir.normalized, out RaycastHit hit, dir.magnitude))
			return hit.transform.root == player.root || hit.transform.CompareTag("Player");

		return true;
	}

	// --- BED SEARCHING ---

	private void GatherNearbyBeds()
	{
		bedsToCheck.Clear();
		var allBeds = FindObjectsOfType<CodexBedHideInteractable>(true);
		if (allBeds == null) return;

		for (int i = 0; i < allBeds.Length; i++)
		{
			if (allBeds[i] == null) continue;
			float dist = Vector3.Distance(transform.position, allBeds[i].transform.position);
			if (dist <= bedCheckRadius && Mathf.Abs(allBeds[i].transform.position.y - transform.position.y) < 2f)
				bedsToCheck.Add(allBeds[i]);
		}

		bedsToCheck.Sort((a, b) =>
			Vector3.Distance(transform.position, a.transform.position)
			.CompareTo(Vector3.Distance(transform.position, b.transform.position)));
	}

	// --- KILL ---

	private void DoKill(bool ignoreHidden = false)
	{
		if (kill == null || kill.IsDead) return;
		if (!ignoreHidden && playerHide != null && playerHide.IsHidden) return;
		kill.Kill(screamClip, transform);
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = Color.cyan;
		Gizmos.DrawWireSphere(transform.position, seeDistance);
		Gizmos.color = Color.red;
		Gizmos.DrawWireSphere(transform.position, killDistance);
		Gizmos.color = Color.yellow;
		Gizmos.DrawWireSphere(transform.position, bedCheckRadius);
	}
}
