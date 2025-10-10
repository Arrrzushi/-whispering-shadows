using UnityEditor;
using UnityEngine;

public class URPBatchConvert : Editor
{
    [MenuItem("Tools/URP/Convert Selected Materials")]
    static void ConvertSelected()
    {
        var mats = Selection.GetFiltered<Material>(SelectionMode.DeepAssets);
        if (mats.Length == 0) { Debug.Log("No materials selected."); return; }

        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var partUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        foreach (var m in mats)
        {
            string n = m.name.ToLower();

            // Particles
            if (n.Contains("dust") || n.Contains("halo") || n.Contains("particle") || n.Contains("fx") || n.Contains("debugquad"))
            {
                m.shader = partUnlit;
                m.SetFloat("_Surface", 1f); // Transparent
                continue;
            }

            // Leaves/branches/bushes (Tree Creator style)
            if (n.Contains("leaf") || n.Contains("branch") || n.Contains("bush") || n.Contains("foliage"))
            {
                m.shader = lit;
                m.SetFloat("_Surface", 0f);    // Opaque
                m.SetFloat("_AlphaClip", 1f);  // Enable alpha clipping
                m.SetFloat("_Cutoff", 0.5f);   // Tweak later if needed
                m.SetFloat("_Cull", 0f);       // Double-sided
                continue;
            }

            // Everything else → URP Lit opaque
            m.shader = lit;
            m.SetFloat("_Surface", 0f);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"Converted {mats.Length} materials.");
    }
}
