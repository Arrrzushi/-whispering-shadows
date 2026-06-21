using UnityEngine;

/// <summary>
/// A crossbow bolt. Flies straight + fast (transform-driven, raycast-swept so it can't tunnel),
/// leaves a trail, and on impact: sticks into the surface, damages a CodexShootableTarget,
/// stuns a CodexGhostBrain, and makes a CodexWallCrawlerGhost (F4 spider) recoil. Self-destructs
/// after a lifetime so bolts don't pile up. Spawned by CodexCrossbowController.
/// </summary>
[DisallowMultipleComponent]
public class CodexArrowProjectile : MonoBehaviour
{
	private float speed = 38f;
	private float damage = 2f;
	private float life = 6f;
	private Transform owner;          // the player — ignored by the hit raycast
	private bool stuck;
	private float stuckLife = 4f;

	public void Launch(Vector3 origin, Vector3 dir, Transform shooter, float speed, float damage)
	{
		transform.position = origin;
		transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
		this.speed = speed;
		this.damage = damage;
		owner = shooter;

		// A bright trail so the bolt is clearly visible flying by.
		var trail = gameObject.AddComponent<TrailRenderer>();
		trail.time = 0.25f;
		trail.startWidth = 0.05f;
		trail.endWidth = 0f;
		trail.material = new Material(Shader.Find("Sprites/Default"));
		trail.startColor = new Color(1f, 0.95f, 0.7f, 0.9f);
		trail.endColor = new Color(1f, 0.95f, 0.7f, 0f);
		trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
	}

	private void Update()
	{
		if (stuck)
		{
			stuckLife -= Time.deltaTime;
			if (stuckLife <= 0f) Destroy(gameObject);
			return;
		}

		life -= Time.deltaTime;
		if (life <= 0f) { Destroy(gameObject); return; }

		float step = speed * Time.deltaTime;
		Vector3 dir = transform.forward;

		// Swept hit test so a fast bolt never tunnels through thin walls.
		if (Physics.Raycast(transform.position, dir, out var hit, step + 0.1f, ~0, QueryTriggerInteraction.Ignore))
		{
			var t = hit.collider.transform;
			if (owner != null && (t == owner || t.IsChildOf(owner)))
			{
				// Ignore the shooter — keep flying.
				transform.position += dir * step;
				return;
			}
			OnImpact(hit);
			return;
		}

		transform.position += dir * step;
	}

	private void OnImpact(RaycastHit hit)
	{
		// SPIDER-ONLY weapon: the bolt's only effect is to take down the F4 wall-crawler spider
		// (faint for 30s). It deliberately does NOT damage patients or stun any other ghost — the gun
		// is the weapon for patients; the crossbow exists purely to neutralise the spider.
		var spider = hit.collider.GetComponentInParent<CodexWallCrawlerGhost>();
		if (spider != null) spider.HitByBolt();

		// Stick the bolt into whatever it hit (purely visual).
		stuck = true;
		transform.position = hit.point;
		transform.SetParent(hit.collider.transform, true);
		var tr = GetComponent<TrailRenderer>();
		if (tr != null) tr.emitting = false;
	}
}
