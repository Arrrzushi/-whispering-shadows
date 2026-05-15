using UnityEditor;
using UnityEngine;

public static class CodexCrossbowPlacer
{
	[MenuItem("Tools/Codex/Horror Apartment/Place Crossbow On Floor 3")]
	public static void Place()
	{
		const string assetPath = "Assets/Weapons/crossbow.glb";
		var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
		if (prefab == null)
		{
			Debug.LogWarning("[CodexCrossbowPlacer] Missing crossbow asset at " + assetPath);
			return;
		}

		var existing = GameObject.Find("crossbow");
		if (existing != null)
		{
			Debug.Log("[CodexCrossbowPlacer] crossbow already exists in scene.");
			Selection.activeGameObject = existing;
			return;
		}

		Vector3 pos = Vector3.zero;
		Quaternion rot = Quaternion.identity;

		var rigs = Object.FindObjectsOfType<ElevatorFloorRig>(true);
		if (rigs != null)
		{
			foreach (var r in rigs)
			{
				if (r == null) continue;
				if (r.FloorNumber != 3) continue;
				var t = r.OutsideSpawn != null ? r.OutsideSpawn : r.transform;
				pos = t.position + t.forward * 0.8f;
				rot = Quaternion.LookRotation(t.forward, Vector3.up);
				break;
			}
		}

		var go = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
		if (go == null)
		{
			go = Object.Instantiate(prefab);
		}

		go.name = "crossbow";
		Undo.RegisterCreatedObjectUndo(go, "Place Crossbow");
		go.transform.SetPositionAndRotation(pos, rot);
		go.layer = 0;

		var col = go.GetComponentInChildren<Collider>(true);
		if (col == null)
		{
			var box = Undo.AddComponent<BoxCollider>(go);
			box.isTrigger = false;
			box.center = Vector3.zero;
			box.size = new Vector3(0.6f, 0.3f, 0.6f);
		}

		if (go.GetComponent<CodexCrossbowPickupInteractable>() == null)
			Undo.AddComponent<CodexCrossbowPickupInteractable>(go);

		Debug.Log("[CodexCrossbowPlacer] Placed crossbow on floor 3 (near elevator).");
		Selection.activeGameObject = go;
	}
}

