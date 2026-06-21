using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class CodexFloorDirector : MonoBehaviour
{
	[SerializeField] private bool applyFloorLighting = true;
	[SerializeField] private bool spawnAbnormalities = false; // Replaced by HauntDirector
	[SerializeField] private bool spawnKeys = true;
	[SerializeField] private bool spawnCrossbow = true;

	[Header("Abnormalities")]
	[SerializeField] private int abnormalitiesPerFloor = 5;
	[SerializeField] private float abnormalityOffsetRadius = 4.2f;

	[Header("Keys")]
	[SerializeField] private int totalKeys = 3;
	[SerializeField] private float keyOffsetRadius = 6.5f;

	private bool initialized;

	private void Start()
	{
		if (initialized) return;
		initialized = true;

		if (applyFloorLighting)
			ApplyLighting();

		if (spawnAbnormalities)
			SpawnAbnormalitiesForFloors();

		if (spawnKeys)
			SpawnKeys();

		if (spawnCrossbow)
			SpawnCrossbowFloor4();
	}

	private void ApplyLighting()
	{
		var floor2 = FindRootByName("floor2");
		if (floor2 != null)
		{
			foreach (var l in floor2.GetComponentsInChildren<Light>(true))
			{
				if (l == null) continue;
				l.color = new Color(1f, 0.15f, 0.15f);
				l.intensity = Mathf.Max(l.intensity, 1.6f);
				if (l.type != LightType.Directional) l.shadows = LightShadows.None;
			}
		}

		var floor3 = FindRootByName("floor3");
		if (floor3 != null)
		{
			foreach (var l in floor3.GetComponentsInChildren<Light>(true))
			{
				if (l == null) continue;
				if (l.type != LightType.Directional) l.shadows = LightShadows.None;
				if (l.GetComponent<CodexLightFlicker>() == null)
					l.gameObject.AddComponent<CodexLightFlicker>();
			}
		}
	}

	private void SpawnAbnormalitiesForFloors()
	{
		for (int floor = 1; floor <= 3; floor++)
		{
			for (int i = 1; i <= abnormalitiesPerFloor; i++)
			{
				string name = $"Codex_Abnormal_F{floor}_{i}";
				if (GameObject.Find(name) != null) continue;

				var go = new GameObject(name);
				go.layer = 0;
				go.tag = "Untagged";

				Vector3 pos = GetSpawnAnchor(floor);
				pos += Random.insideUnitSphere * abnormalityOffsetRadius;
				pos.y += 1.2f;
				pos = DropToGround(pos, fallbackY: pos.y - 1.1f);

				go.transform.position = pos;

				var ev = go.AddComponent<CodexAbnormalityEvent>();
				SetField(ev, "floorNumber", floor);
				SetField(ev, "targetId", $"Floor{floor}_Abnormal_{i}");
			}
		}
	}

	private void SpawnKeys()
	{
		for (int i = 1; i <= totalKeys; i++)
		{
			string name = $"Codex_Key_{i}";
			if (GameObject.Find(name) != null) continue;

			int floor = Mathf.Clamp(i, 1, 3);
			var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
			go.name = name;
			go.transform.localScale = new Vector3(0.18f, 0.05f, 0.18f);
			go.layer = 0;

			var r = go.GetComponent<Renderer>();
			if (r != null)
			{
				var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
				mat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.25f, 1f));
				mat.EnableKeyword("_EMISSION");
				mat.SetColor("_EmissionColor", new Color(1f, 0.7f, 0.15f) * 1.6f);
				r.material = mat;
			}

			Vector3 pos = GetSpawnAnchor(floor);
			pos += Random.onUnitSphere * keyOffsetRadius;
			pos.y += 1.8f;
			pos = DropToGround(pos, fallbackY: pos.y - 1.6f);

			go.transform.position = pos;
			go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

			// Replace primitive collider with a better pickup collider.
			var col = go.GetComponent<Collider>();
			if (col != null) Object.Destroy(col);
			var box = go.AddComponent<BoxCollider>();
			box.isTrigger = false;
			box.center = Vector3.zero;
			box.size = new Vector3(0.5f, 0.4f, 0.5f);

			var pickup = go.AddComponent<CodexKeyPickupInteractable>();
			SetField(pickup, "keyName", $"Key {i}");
			SetField(pickup, "visualRoot", go);

			// Small glow light so keys are visible in the dark
			var lightGo = new GameObject("KeyGlow");
			lightGo.transform.SetParent(go.transform, false);
			lightGo.transform.localPosition = Vector3.up * 0.15f;
			var keyLight = lightGo.AddComponent<Light>();
			keyLight.type = LightType.Point;
			keyLight.color = new Color(1f, 0.9f, 0.4f);
			keyLight.range = 2f;
			keyLight.intensity = 0.5f;
			keyLight.shadows = LightShadows.None;
		}
	}

	// Floor 4 weapon = crossbow. (Gun is the Floor 3 weapon.) Placed on the F4 FLOOR near the lift.
	// The old version cast DropToGround from anchor+2m, which on F4 landed the bolt on a CEILING.
	private const float Floor4Y = 0.06f;

	private void SpawnCrossbowFloor4()
	{
		const string name = "Codex_Crossbow";
		if (GameObject.Find(name) != null) return;

		var prefab = Resources.Load<GameObject>("Models/crossbow");
		GameObject go;
		if (prefab != null)
		{
			go = Instantiate(prefab);
			go.name = name;
		}
		else
		{
			go = GameObject.CreatePrimitive(PrimitiveType.Cube);
			go.name = name;
			go.transform.localScale = new Vector3(0.45f, 0.12f, 0.25f);
		}

		go.layer = 0;

		// Sketchfab GLBs routinely bake hidden Lights/Cameras — strip them so the crossbow doesn't
		// light the room or hijack the view.
		foreach (var l in go.GetComponentsInChildren<Light>(true)) Object.Destroy(l);
		foreach (var c in go.GetComponentsInChildren<Camera>(true)) Object.Destroy(c);

		// Anchor at the F4 lift, offset in front, then drop to the F4 FLOOR specifically
		// (cast starts just above the F4 floor band so it can't catch a ceiling above).
		Vector3 anchor = GetSpawnAnchor(4);
		Vector3 pos = new Vector3(anchor.x + 2.5f, Floor4Y + 2f, anchor.z + 0.4f);
		if (Physics.Raycast(pos, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
			pos = hit.point + Vector3.up * 0.1f;
		else
			pos.y = Floor4Y + 0.1f;
		go.transform.position = pos;
		go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

		var existing = go.GetComponentInChildren<Collider>(true);
		if (existing == null)
		{
			var box = go.AddComponent<BoxCollider>();
			box.isTrigger = false;
			box.center = Vector3.zero;
			box.size = new Vector3(0.6f, 0.25f, 0.35f);
		}

		// Route the crossbow through the unified prop-pickup so it joins the two-hand inventory (one weapon
		// at a time: picking it drops the gun, and vice-versa) and drops/revives cleanly like the gun.
		if (go.GetComponent<CodexPropPickup>() == null && go.GetComponent<CodexCrossbowPickupInteractable>() == null)
		{
			var pk = go.AddComponent<CodexPropPickup>();
			pk.kind = CodexPropPickup.PickupKind.Crossbow;
		}
	}

	private static Vector3 DropToGround(Vector3 pos, float fallbackY)
	{
		var origin = pos + Vector3.up * 4f;
		if (Physics.Raycast(origin, Vector3.down, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore))
			return hit.point + Vector3.up * 0.08f;
		pos.y = fallbackY;
		return pos;
	}

	private static Vector3 GetSpawnAnchor(int floorNumber)
	{
		var rigs = Object.FindObjectsOfType<ElevatorFloorRig>(true);
		if (rigs != null)
		{
			for (int i = 0; i < rigs.Length; i++)
			{
				var r = rigs[i];
				if (r == null) continue;
				if (r.FloorNumber != floorNumber) continue;
				if (r.OutsideSpawn != null) return r.OutsideSpawn.position;
				return r.transform.position;
			}
		}

		var floorRoot = FindRootByName("floor" + floorNumber);
		if (floorRoot != null) return floorRoot.transform.position;

		return Vector3.zero;
	}

	private static GameObject FindRootByName(string name)
	{
		try
		{
			foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
			{
				if (t == null) continue;
				if (!t.gameObject.scene.IsValid()) continue;
				if (t.parent != null) continue;
				if (!string.Equals(t.name, name, System.StringComparison.OrdinalIgnoreCase)) continue;
				return t.gameObject;
			}
		}
		catch { }

		return GameObject.Find(name);
	}

	private static void SetField<T>(T obj, string fieldName, object value)
	{
		if (obj == null) return;
		var f = typeof(T).GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
		if (f == null) return;
		f.SetValue(obj, value);
	}
}
