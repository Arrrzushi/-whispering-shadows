using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class CodexFloorCuller : MonoBehaviour
{
	[Header("Master switch")]
	[Tooltip("Uncheck to disable per-floor culling entirely (everything stays visible).")]
	[SerializeField] private bool cullingEnabled = true;

	[Header("Floor Y boundaries (from CONTEXT.md)")]
	[SerializeField] private float floor1MaxY = -7f;
	[SerializeField] private float floor2MaxY = -4f;
	[SerializeField] private float floor3MaxY = -1f;

	[Header("Behavior")]
	[Tooltip("Renderers taller than this stay always-visible (shared walls, exterior shell, stairwells). Apartment walls are typically ~3m so use 5m+ to avoid making every wall always-visible.")]
	[SerializeField] private float spanAlwaysVisibleMeters = 5f;

	[Tooltip("Extra metres added to each floor's Y range when classifying a renderer's centre. MUST be small — at 1.0 the F2/F3 split lands at -3.0, exactly where the F3 floor sits, so the F3 floor got misclassified as F2 and culled (you could see straight down). 0.25 keeps each floor slab in its own band.")]
	[SerializeField] private float boundaryTolerance = 0.25f;

	[Tooltip("If the player Y is within this distance of a floor boundary, also keep the neighbouring floor visible (smooths elevator transit).")]
	[SerializeField] private float boundaryBlend = 1.5f;

	[Tooltip("If a classified floor ends up with fewer renderers than this, abort culling (something is wrong) and show everything.")]
	[SerializeField] private int safetyMinRenderersPerFloor = 30;

	[Tooltip("Substrings — renderers whose own name or any ancestor's name contains any of these stay always-visible.")]
	[SerializeField] private string[] alwaysVisibleNameContains =
	{
		"Player",
		"Main Camera",
		"lift_model",
		"Elevator",
		"Demo_Ghost",
		"HorrorKid",
		"horror_kid",
		"horror_ghost",
		"EVIDENCE_ROOT",
		"NavMeshSurface",
		"Light",
		"Directional",
		"ReflectionProbe",
		"Skybox",
		"Sky",
		// Floor 3/4 entities — must never be culled while traversing floors
		"Nurse",
		"Patient",
		"Spider",
		"Torch",
		"Gun",
		"Meat",
		"DroppedCamera",
		"DroppedTorch",
		"DroppedGun",
		"ThrownMeat",
		"CodexNoteOverlay"
	};

	private readonly List<Renderer>[] floorRenderers = new List<Renderer>[5]; // 1..4
	private readonly int[] floorCounts = new int[5];
	private int currentFloor = -1;
	private float crossingCooldown;
	private bool built;
	private bool safetyTripped;

	private void Start()
	{
		StartCoroutine(BuildNextFrame());
	}

	private IEnumerator BuildNextFrame()
	{
		// Wait two frames so runtime bootstrap finishes adding/disabling objects.
		yield return null;
		yield return null;
		Rebuild();
	}

	[ContextMenu("Rebuild Floor Index")]
	public void Rebuild()
	{
		for (int i = 0; i < floorRenderers.Length; i++)
		{
			floorRenderers[i] = new List<Renderer>();
			floorCounts[i] = 0;
		}

		var all = FindObjectsOfType<Renderer>(true);
		// FIRST PASS — re-enable every renderer so we start from a clean slate
		// (a previous, broken Cull pass may have left things disabled).
		foreach (var r in all)
			if (r != null && !r.enabled) r.enabled = true;

		int alwaysCount = 0;
		int skippedCount = 0;

		foreach (var r in all)
		{
			if (r == null) continue;
			if (!r.gameObject.activeInHierarchy) continue;
			if (IsAlwaysVisible(r.transform)) { alwaysCount++; continue; }

			Bounds b = r.bounds;
			if (b.size == Vector3.zero) { skippedCount++; continue; }

			float height = b.size.y;
			if (height > spanAlwaysVisibleMeters) { alwaysCount++; continue; }

			int floor = ClassifyByCentre(b.center.y);
			if (floor < 1 || floor > 4) { alwaysCount++; continue; }

			floorRenderers[floor].Add(r);
			floorCounts[floor]++;
		}

		built = true;
		currentFloor = -1;

		// Safety: if any non-empty floor has too few renderers, abort.
		safetyTripped = false;
		int playerFloor = GetPlayerFloor();
		if (floorCounts[playerFloor] < safetyMinRenderersPerFloor)
		{
			safetyTripped = true;
			Debug.LogWarning($"[FloorCuller] SAFETY TRIPPED — player floor F{playerFloor} only has {floorCounts[playerFloor]} renderers (min {safetyMinRenderersPerFloor}). Culling DISABLED. Counts: F1={floorCounts[1]} F2={floorCounts[2]} F3={floorCounts[3]} F4={floorCounts[4]} always={alwaysCount} skipped={skippedCount}");
			ShowAll();
			return;
		}

		Debug.Log($"[FloorCuller] Indexed — F1={floorCounts[1]} F2={floorCounts[2]} F3={floorCounts[3]} F4={floorCounts[4]} always-visible={alwaysCount} skipped(empty-bounds)={skippedCount}. PlayerFloor=F{playerFloor}");
		UpdateVisibility(playerFloor);
	}

	private int ClassifyByCentre(float centreY)
	{
		// Generous boundaries — a renderer's centre Y is checked against each floor's range
		// padded by boundaryTolerance.
		if (centreY < floor1MaxY + boundaryTolerance) return 1;
		if (centreY < floor2MaxY + boundaryTolerance) return 2;
		if (centreY < floor3MaxY + boundaryTolerance) return 3;
		return 4;
	}

	private bool IsAlwaysVisible(Transform t)
	{
		if (alwaysVisibleNameContains == null) return false;
		Transform cur = t;
		while (cur != null)
		{
			string n = cur.name;
			for (int i = 0; i < alwaysVisibleNameContains.Length; i++)
			{
				var token = alwaysVisibleNameContains[i];
				if (!string.IsNullOrEmpty(token) && n.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0)
					return true;
			}
			cur = cur.parent;
		}
		return false;
	}

	private int GetPlayerFloor()
	{
		// Use FEET, not camera/transform. Raycast down to find the actual floor the player is standing on.
		// Falls back to transform.position.y if no ground is found within 5m.
		float y = transform.position.y;
		if (Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore))
			y = hit.point.y + 0.1f;

		if (y < floor1MaxY) return 1;
		if (y < floor2MaxY) return 2;
		if (y < floor3MaxY) return 3;
		return 4;
	}

	private void Update()
	{
		if (!built) return;
		if (!cullingEnabled || safetyTripped)
		{
			if (currentFloor != 0) { ShowAll(); currentFloor = 0; }
			return;
		}

		crossingCooldown -= Time.deltaTime;
		int floor = GetPlayerFloor();
		if (floor == currentFloor) return;
		if (crossingCooldown > 0f) return;

		crossingCooldown = 0.1f;
		UpdateVisibility(floor);
	}

	private void ShowAll()
	{
		for (int f = 1; f <= 4; f++)
		{
			var list = floorRenderers[f];
			if (list == null) continue;
			for (int i = 0; i < list.Count; i++)
				if (list[i] != null && !list[i].enabled) list[i].enabled = true;
		}
	}

	private void UpdateVisibility(int newFloor)
	{
		currentFloor = newFloor;

		// Use feet Y (same as floor detection) for boundary-blend distance.
		float y = transform.position.y;
		if (Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore))
			y = hit.point.y + 0.1f;

		bool nearBottom = newFloor > 1 && Mathf.Abs(y - FloorBottomY(newFloor)) < boundaryBlend;
		bool nearTop = newFloor < 4 && Mathf.Abs(y - FloorTopY(newFloor)) < boundaryBlend;

		for (int f = 1; f <= 4; f++)
		{
			bool show = (f == newFloor)
				|| (nearBottom && f == newFloor - 1)
				|| (nearTop && f == newFloor + 1);

			var list = floorRenderers[f];
			if (list == null) continue;
			for (int i = 0; i < list.Count; i++)
			{
				var r = list[i];
				if (r != null && r.enabled != show) r.enabled = show;
			}
		}
	}

	private float FloorBottomY(int floor)
	{
		switch (floor)
		{
			case 2: return floor1MaxY;
			case 3: return floor2MaxY;
			case 4: return floor3MaxY;
			default: return -100f;
		}
	}

	private float FloorTopY(int floor)
	{
		switch (floor)
		{
			case 1: return floor1MaxY;
			case 2: return floor2MaxY;
			case 3: return floor3MaxY;
			default: return 100f;
		}
	}
}
