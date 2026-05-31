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
}
