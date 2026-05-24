using UnityEditor;
using UnityEngine;

public static class CodexGhostAudit
{
	[MenuItem("Tools/Codex/Horror Kid/Audit Ghosts In Scene")]
	public static void AuditGhosts()
	{
		Debug.Log("=== GHOST AUDIT ===");
		var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		int demoCount = 0;
		int kidCount = 0;
		foreach (var t in all)
		{
			if (t == null || t.parent != null) continue;
			if (t.name.StartsWith("Demo_Ghost"))
			{
				demoCount++;
				Debug.Log($"  [DemoGhost] {t.name}  active={t.gameObject.activeSelf}  pos=(x:{t.position.x:F2}, y:{t.position.y:F2}, z:{t.position.z:F2})");
			}
			if (t.name.StartsWith("HorrorKid"))
			{
				kidCount++;
				Debug.Log($"  [HorrorKid] {t.name}  active={t.gameObject.activeSelf}  pos=(x:{t.position.x:F2}, y:{t.position.y:F2}, z:{t.position.z:F2})");
			}
		}
		Debug.Log($"=== TOTAL: {demoCount} Demo_Ghost objects, {kidCount} HorrorKid objects ===");
	}

	[MenuItem("Tools/Codex/Keep Only Floor 1 and Floor 2 Ghosts")]
	public static void KeepOnlyF1F2()
	{
		var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		foreach (var t in all)
		{
			if (t == null || t.parent != null) continue;
			if (!t.name.StartsWith("Demo_Ghost")) continue;

			float y = t.position.y;
			bool isFloor1 = y < -7f;

			if (!isFloor1)
			{
				// Disable all non-Floor-1 Demo_Ghosts (Floor 2 uses HorrorKid instead)
				Undo.RecordObject(t.gameObject, "Disable Ghost");
				t.gameObject.SetActive(false);
				EditorUtility.SetDirty(t.gameObject);
				Debug.Log($"[GhostAudit] Disabled {t.name} at Y={y:F2}");
			}
			else
			{
				// Floor 1: enable it, strip the humanoid HorrorVisual, add floating ghost
				if (!t.gameObject.activeSelf)
				{
					Undo.RecordObject(t.gameObject, "Enable Ghost");
					t.gameObject.SetActive(true);
				}

				StripHorrorVisual(t);
				PlaceFloatingGhost(t);
				EditorUtility.SetDirty(t.gameObject);
				Debug.Log($"[GhostAudit] Floor 1 ghost {t.name}: stripped humanoid, placed floating_ghost.glb");
			}
		}
	}

	private static void StripHorrorVisual(Transform ghost)
	{
		var toDelete = new System.Collections.Generic.List<GameObject>();
		foreach (Transform c in ghost)
		{
			if (c.name == "PointOfView") continue;
			if (c.name == "HorrorVisual" || c.name == "Visual")
				toDelete.Add(c.gameObject);
		}
		foreach (var go in toDelete)
			Undo.DestroyObjectImmediate(go);
	}

	private static void PlaceFloatingGhost(Transform ghost)
	{
		// Skip if already has the floating ghost
		foreach (Transform c in ghost)
		{
			if (c.name == "FloatingGhostVisual") return;
		}

		var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Models/floating_ghost.glb");
		if (prefab == null)
		{
			Debug.LogError("[GhostAudit] floating_ghost.glb not found at Assets/Resources/Models/floating_ghost.glb!");
			return;
		}

		var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ghost);
		visual.name = "FloatingGhostVisual";
		visual.transform.localPosition = Vector3.zero;
		visual.transform.localRotation = Quaternion.identity;
		Undo.RegisterCreatedObjectUndo(visual, "Add Floating Ghost Visual");

		// Auto-scale to ~1.8m
		var renderers = visual.GetComponentsInChildren<Renderer>();
		if (renderers.Length > 0)
		{
			var bounds = renderers[0].bounds;
			for (int i = 1; i < renderers.Length; i++)
				bounds.Encapsulate(renderers[i].bounds);
			float h = bounds.size.y;
			if (h > 0.01f)
			{
				float scale = 1.8f / h;
				visual.transform.localScale = Vector3.one * scale;
				Debug.Log($"[GhostAudit] Floating ghost scaled {scale:F2}x (original height {h:F2}m)");
			}
		}

		// Remove colliders from model
		foreach (var col in visual.GetComponentsInChildren<Collider>())
			Object.DestroyImmediate(col);
	}
}
