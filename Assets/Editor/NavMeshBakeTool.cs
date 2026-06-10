using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.AI.Navigation;

public static class NavMeshBakeTool
{
    [MenuItem("Tools/NavMesh/Bake Scene NavMesh")]
    public static void BakeSceneNavMesh()
    {
        try
        {
            var surface = Object.FindObjectOfType<NavMeshSurface>();

            if (surface == null)
            {
                var go = new GameObject("NavMeshSurface");
                Undo.RegisterCreatedObjectUndo(go, "Create NavMeshSurface");
                surface = go.AddComponent<NavMeshSurface>();
            }

            // Use physics colliders so walls/props actually block the NavMesh
            // (RenderMeshes caused floor-1 ghost to compute paths through walls)
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            var settings = surface.GetBuildSettings();
            settings.agentRadius = 0.3f;
            settings.agentHeight = 1.8f;
            settings.agentSlope = 45f;
            settings.agentClimb = 0.4f;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.1f;

            // Temporarily disable all door colliders so doorways are open during bake.
            // Find doors by hinge name since HingedDoorInteractable is only added at runtime.
            var disabledColliders = new List<Collider>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t == null) continue;
                var n = t.name;
                if (!n.EndsWith("_Hinge", System.StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("Door", System.StringComparison.OrdinalIgnoreCase)) continue;

                foreach (var col in t.GetComponentsInChildren<Collider>(true))
                {
                    if (col.enabled)
                    {
                        col.enabled = false;
                        disabledColliders.Add(col);
                    }
                }
            }

            Debug.Log($"[NavMeshBake] Disabled {disabledColliders.Count} door colliders for bake.");

            surface.BuildNavMesh();

            // Re-enable door colliders
            foreach (var col in disabledColliders)
            {
                if (col != null) col.enabled = true;
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[NavMeshBake] SUCCESS — NavMesh baked with doorways open. Ghosts can pathfind through doors.");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[NavMeshBake] Failed: " + e.Message + "\n" + e.StackTrace);
        }
    }

    [MenuItem("Tools/NavMesh/Remove NavMesh Surface")]
    public static void RemoveNavMeshSurface()
    {
        var surfaces = Object.FindObjectsOfType<NavMeshSurface>();
        foreach (var s in surfaces)
            Undo.DestroyObjectImmediate(s.gameObject);
        Debug.Log($"[NavMeshBake] Removed {surfaces.Length} NavMeshSurface(s).");
    }

    // One NavMeshSurface per floor, each restricted to its own Y band via a bounding Volume.
    // Stacked floors in a SINGLE bake make agents stutter (they path toward overlapping
    // wrong-floor polygons, then snap back). Per-floor volumes keep each floor isolated.
    // Bands tile exactly at the floor detection boundaries (-7 / -4 / -1).
    [MenuItem("Tools/NavMesh/Bake Per-Floor NavMesh (F1-F4)")]
    public static void BakePerFloorNavMesh()
    {
        // (name, volume center Y, volume height) — bands: F1<-7, F2 -7..-4, F3 -4..-1, F4>-1
        var floors = new (string name, float centerY, float height)[]
        {
            ("F1", -8.9f, 3.8f),  // -10.8 .. -7.0
            ("F2", -5.5f, 3.0f),  //  -7.0 .. -4.0
            ("F3", -2.5f, 3.0f),  //  -4.0 .. -1.0
            ("F4",  1.0f, 4.0f),  //  -1.0 .. +3.0
        };

        try
        {
            // Remove any existing surfaces (old single all-floor bake or a previous per-floor run).
            foreach (var s in Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(s.gameObject);

            // Open all doorways during the bake (doors are runtime-added, so find by hinge/door name).
            var disabledColliders = new List<Collider>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t == null) continue;
                var n = t.name;
                if (!n.EndsWith("_Hinge", System.StringComparison.OrdinalIgnoreCase)
                    && !n.StartsWith("Door", System.StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var col in t.GetComponentsInChildren<Collider>(true))
                    if (col.enabled) { col.enabled = false; disabledColliders.Add(col); }
            }

            var parent = new GameObject("NavMeshSurfaces_PerFloor");

            foreach (var f in floors)
            {
                var go = new GameObject("NavMeshSurface_" + f.name);
                go.transform.SetParent(parent.transform);
                var surface = go.AddComponent<NavMeshSurface>();

                // Only bake geometry inside this floor's Y band.
                surface.collectObjects = CollectObjects.Volume;
                surface.center = new Vector3(0f, f.centerY, 0f);
                surface.size = new Vector3(300f, f.height, 300f);
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

                var settings = surface.GetBuildSettings();
                settings.agentRadius = 0.3f;
                settings.agentHeight = 1.8f;
                settings.agentSlope = 45f;
                settings.agentClimb = 0.4f;
                surface.overrideVoxelSize = true;
                surface.voxelSize = 0.1f;

                surface.BuildNavMesh();
                Debug.Log($"[NavMeshBake] Baked floor {f.name} (Y {f.centerY - f.height / 2f:F1}..{f.centerY + f.height / 2f:F1}).");
            }

            foreach (var col in disabledColliders)
                if (col != null) col.enabled = true;

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[NavMeshBake] PER-FLOOR SUCCESS — {floors.Length} isolated NavMeshSurfaces baked with doorways open. Save the scene to keep them.");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[NavMeshBake] Per-floor bake failed: " + e.Message + "\n" + e.StackTrace);
        }
    }
}
