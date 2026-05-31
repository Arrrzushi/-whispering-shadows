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
	public enum State { Seizing, Chasing, Dying, Dead }

	[Header("Detection / Kill")]
	[SerializeField] private float chaseSpeed = 3.2f;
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

	private void Awake()
	{
		anim = GetComponentInChildren<Animator>();
		agent = GetComponent<NavMeshAgent>();
		if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();
		agent.speed = chaseSpeed;
		agent.angularSpeed = 540f;
		agent.acceleration = 14f;
		agent.radius = 0.3f;
		agent.height = 1.8f;
		agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
		agent.autoBraking = true;
		agent.isStopped = true;

		target = GetComponent<CodexShootableTarget>();
		target.OnKilled += _ => Die();

		var rb = GetComponent<Rigidbody>();
		if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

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
		}

		EnterSeizing();

		// Warp to NavMesh if floating
		if (agent != null && !agent.isOnNavMesh)
		{
			if (NavMesh.SamplePosition(transform.position, out var hit, 3f, NavMesh.AllAreas))
				agent.Warp(hit.position);
		}
	}

	private void Update()
	{
		if (state == State.Dead || state == State.Dying) return;
		if (player == null) return;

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
				repathTimer -= Time.deltaTime;
				if (repathTimer <= 0f && agent != null && agent.isOnNavMesh)
				{
					repathTimer = repathInterval;
					agent.SetDestination(player.position);
				}

				if (anim != null && !string.IsNullOrEmpty(speedParam))
					anim.SetFloat(speedParam, agent != null ? agent.velocity.magnitude : chaseSpeed);

				if (d <= killDistance)
					DoKill();
				break;
		}
	}

	private void EnterSeizing()
	{
		state = State.Seizing;
		if (agent != null) { agent.isStopped = true; agent.ResetPath(); }
		if (anim != null && !string.IsNullOrEmpty(speedParam))
			anim.SetFloat(speedParam, 0f);

		var clip = Resources.Load<AudioClip>(idleMoanClip);
		if (clip != null && srcLoop != null) { srcLoop.clip = clip; srcLoop.Play(); }
	}

	private void HandleSummon()
	{
		if (state != State.Seizing) return;
		EnterChasing();
	}

	private void EnterChasing()
	{
		state = State.Chasing;
		if (agent != null)
		{
			agent.speed = chaseSpeed;
			agent.isStopped = false;
		}

		if (anim != null && !string.IsNullOrEmpty(wakeTrigger))
			anim.SetTrigger(wakeTrigger);

		PlayOneShot(screamClip, 1f);
		Invoke(nameof(QueueGrowl), 1.2f);
	}

	private void QueueGrowl()
	{
		if (state == State.Chasing) PlayOneShot(growlClip, 0.85f);
	}

	private void DoKill()
	{
		if (kill != null && !kill.IsDead) kill.Kill(null, transform);
	}

	private void Die()
	{
		state = State.Dying;
		if (agent != null) { agent.isStopped = true; agent.ResetPath(); }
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
