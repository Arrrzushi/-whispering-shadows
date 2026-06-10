using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

// One-shot diagnostic: compares per-floor NavMesh coverage so we can tell whether
// the F3 surface actually got baked, or whether the per-floor Y-band clipped it.
// Writes to a text file in the project root so it works even when the MCP console
// read pipe is stale. Runs in EDIT mode (no play needed) — uses the baked surfaces.
public static class CodexNavCoverageDiag
{
    [MenuItem("Tools/Codex/F34/Diag: NavMesh Coverage To File")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"=== NAVMESH COVERAGE DIAG (isPlaying={Application.isPlaying}) ===");

        var tri = NavMesh.CalculateTriangulation();
        sb.AppendLine($"Whole NavMesh: verts={tri.vertices.Length} tris={tri.indices.Length / 3}");

        // Report every baked surface and its Y band.
        var surfaces = Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        sb.AppendLine($"\nNavMeshSurfaces in scene: {surfaces.Length}");
        foreach (var s in surfaces)
        {
            float yLo = s.center.y - s.size.y / 2f;
            float yHi = s.center.y + s.size.y / 2f;
            sb.AppendLine($"  '{s.name}' collect={s.collectObjects} centerY={s.center.y:F2} sizeY={s.size.y:F2} band=[{yLo:F2}..{yHi:F2}]");
        }

        // Coverage scan per floor band. Sample a wide XZ grid at the band mid-Y and
        // count how many points land on a NavMesh poly. Identical floors should match.
        var bands = new (string name, float lo, float hi)[]
        {
            ("F1", -10.8f, -7.0f),
            ("F2",  -7.0f, -4.0f),
            ("F3",  -4.0f, -1.0f),
            ("F4",  -1.0f,  3.0f),
        };
        sb.AppendLine("\n-- Coverage scan (XZ grid -60..60 step 3, sampled at band mid-Y) --");
        foreach (var b in bands)
        {
            float midY = (b.lo + b.hi) / 2f;
            int on = 0, total = 0;
            for (float x = -60f; x <= 60f; x += 3f)
                for (float z = -60f; z <= 60f; z += 3f)
                {
                    total++;
                    // Sample only within this band's vertical slice so neighbours don't bleed in.
                    if (NavMesh.SamplePosition(new Vector3(x, midY, z), out var hit, 1.4f, NavMesh.AllAreas)
                        && hit.position.y >= b.lo && hit.position.y <= b.hi)
                        on++;
                }
            sb.AppendLine($"  {b.name} (midY={midY:F2}): {on}/{total} navmesh points");
        }

        // Where does F3 floor geometry actually sit? List collider Y extents inside the F3 band.
        sb.AppendLine("\n-- Collider Y spread inside F3 band (-4..-1) --");
        float f3Min = float.MaxValue, f3Max = float.MinValue; int f3Count = 0;
        foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            float y = col.bounds.center.y;
            if (y >= -4f && y <= -1f)
            {
                f3Count++;
                if (col.bounds.min.y < f3Min) f3Min = col.bounds.min.y;
                if (col.bounds.max.y > f3Max) f3Max = col.bounds.max.y;
            }
        }
        sb.AppendLine(f3Count > 0
            ? $"  {f3Count} colliders, Y bounds span [{f3Min:F2}..{f3Max:F2}] (floor surface ~= {f3Min:F2})"
            : "  NONE found in band — F3 geometry may sit outside -4..-1!");

        // Nurse placement + navmesh under her.
        var nurse = Object.FindFirstObjectByType<CodexNurseGhost>(FindObjectsInactive.Include);
        if (nurse != null)
        {
            var t = nurse.transform;
            bool under = NavMesh.SamplePosition(t.position, out var nh, 3f, NavMesh.AllAreas);
            sb.AppendLine($"\nNurse '{nurse.name}' pos={t.position:F2}");
            sb.AppendLine(under
                ? $"  NavMesh under nurse: YES at Y={nh.position.y:F2} (dist={Vector3.Distance(t.position, nh.position):F2})"
                : "  NavMesh under nurse: NONE within 3m  <-- she is OFF the mesh");
        }
        else sb.AppendLine("\nNurse: not found in scene.");

        string outPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "CodexNavDiag.txt");
        File.WriteAllText(outPath, sb.ToString());
        Debug.Log($"[NavCoverageDiag] Wrote {outPath}");
    }
}
