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

			// Classify by the floor band the renderer's CENTRE sits in (using the player-detection
			// boundaries). Tall things (walls/props) belong to exactly that one floor.
			int centreFloor = FloorBandOfY(b.center.y);

			floorRenderers[centreFloor].Add(r);
			floorCounts[centreFloor]++;

			// SHARED SLAB FIX: a thin, wide, horizontal slab is a floor/ceiling tile. The slab that
			// is floor N's FLOOR is also floor N-1's CEILING — so it must also be visible from the
			// floor BELOW, or that floor's ceiling looks transparent. (This is the bug where every
			// floor had a see-through roof: the ceiling slab sits in the upper floor's Y band.)
			bool thinSlab = b.size.y < 0.8f && (b.size.x > 1.5f || b.size.z > 1.5f);
			if (thinSlab && centreFloor > 1)
			{
				floorRenderers[centreFloor - 1].Add(r);
				floorCounts[centreFloor - 1]++;
			}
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
		// Kept for reference — not used after the bounds-overlap rewrite.
		if (centreY < floor1MaxY + boundaryTolerance) return 1;
		if (centreY < floor2MaxY + boundaryTolerance) return 2;
		if (centreY < floor3MaxY + boundaryTolerance) return 3;
		return 4;
	}

	// Geometry-classification boundaries = the actual FLOOR LEVELS of the floors above
	// (F2 floor, F3 floor, F4 floor). These are NOT the mid-gap player-detection boundaries
	// (-7/-4/-1). A wall centred at -6.8 lives in the F1 ROOM (floor -8.82, ceiling -5.94);
	// the old -7 boundary wrongly read it as F2 and hid hallway walls when standing on F1.
	[Header("Geometry room boundaries (floor levels above)")]
	[SerializeField] private float roomBoundF1F2 = -5.94f;
	[SerializeField] private float roomBoundF2F3 = -3.01f;
	[SerializeField] private float roomBoundF3F4 = 0.06f;

	/// <summary>Which ROOM (floor) a renderer's centre sits in, by floor-level boundaries.</summary>
	private int FloorBandOfY(float y)
	{
		if (y < roomBoundF1F2) return 1; // F1 room: below the F2 floor
		if (y < roomBoundF2F3) return 2; // F2 room
		if (y < roomBoundF3F4) return 3; // F3 room
		return 4;                        // F4 room
	}

	private float FloorBottomYInclusive(int floor)
	{
		switch (floor)
		{
			case 1: return -1000f;
			case 2: return floor1MaxY;
			case 3: return floor2MaxY;
			case 4: return floor3MaxY;
			default: return 0f;
		}
	}

	private float FloorTopYInclusive(int floor)
	{
		switch (floor)
		{
			case 1: return floor1MaxY;
			case 2: return floor2MaxY;
			case 3: return floor3MaxY;
			case 4: return 1000f;
			default: return 0f;
		}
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

	private readonly HashSet<Renderer> _visibleSet = new HashSet<Renderer>();

	private void UpdateVisibility(int newFloor)
	{
		currentFloor = newFloor;

		// Use feet Y (same as floor detection) for boundary-blend distance.
		float y = transform.position.y;
		if (Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore))
			y = hit.point.y + 0.1f;

		bool nearBottom = newFloor > 1 && Mathf.Abs(y - FloorBottomY(newFloor)) < boundaryBlend;
		bool nearTop = newFloor < 4 && Mathf.Abs(y - FloorTopY(newFloor)) < boundaryBlend;

		// PHASE 1 — collect every renderer that any "visible" floor tags. A renderer tagged for
		// multiple floors (shared ceiling/floor slab) shows up if ANY of its floors is visible.
		_visibleSet.Clear();
		for (int f = 1; f <= 4; f++)
		{
			bool floorVisible = (f == newFloor)
				|| (nearBottom && f == newFloor - 1)
				|| (nearTop && f == newFloor + 1);
			if (!floorVisible) continue;
			var list = floorRenderers[f];
			if (list == null) continue;
			for (int i = 0; i < list.Count; i++)
				if (list[i] != null) _visibleSet.Add(list[i]);
		}

		// PHASE 2 — single pass over every tracked renderer. Show = membership in _visibleSet.
		// This handles multi-floor-tagged renderers correctly: a shared slab tagged F1+F2 stays
		// enabled when EITHER floor is visible, instead of being toggled per-floor and ending
		// the loop disabled.
		for (int f = 1; f <= 4; f++)
		{
			var list = floorRenderers[f];
			if (list == null) continue;
			for (int i = 0; i < list.Count; i++)
			{
				var r = list[i];
				if (r == null) continue;
				bool show = _visibleSet.Contains(r);
				if (r.enabled != show) r.enabled = show;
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
