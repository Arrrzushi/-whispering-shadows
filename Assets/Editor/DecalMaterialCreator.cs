using UnityEngine;
using UnityEditor;
using System.IO;

/// <summary>
/// Creates proper saved Material assets for each decal texture.
/// Uses Unlit shader with alpha clipping — saved to disk so keywords persist.
/// Menu: Tools/Setup/Create Decal Materials
/// </summary>
public static class DecalMaterialCreator
{
    private static readonly string[] DecalNames = {
        "get_out", "help_me", "it_sees_you", "dont_look_back",
        "handprint_single", "handprints_multi", "scratch_marks", "handprint_child",
        "footprint_single", "footprints_trail", "footprints_ghost", "drag_trail",
        "tally_marks", "pentagram", "eye_symbol", "cross_symbol",
        "blood_splatter", "blood_pool", "blood_drips", "dried_stain"
    };

    [MenuItem("Tools/Setup/Create Decal Materials")]
    public static void CreateAll()
    {
        // Fix texture imports
        foreach (var name in DecalNames)
        {
            string texPath = $"Assets/Resources/Decals/{name}.png";
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer == null) continue;

            bool changed = false;
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
            if (importer.alphaSource != TextureImporterAlphaSource.FromInput) { importer.alphaSource = TextureImporterAlphaSource.FromInput; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }

            if (changed) importer.SaveAndReimport();
        }

        // Create material folder
        string matDir = "Assets/Resources/DecalMaterials";
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(matDir))
            AssetDatabase.CreateFolder("Assets/Resources", "DecalMaterials");

        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            Debug.LogError("[DecalMaterials] Cannot find URP Unlit shader!");
            return;
        }

        int created = 0;
        foreach (var name in DecalNames)
        {
            string texPath = $"Assets/Resources/Decals/{name}.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) { Debug.LogWarning($"Texture not found: {texPath}"); continue; }

            string matPath = $"{matDir}/Decal_{name}.mat";

            // Delete old material if exists
            if (File.Exists(matPath))
                AssetDatabase.DeleteAsset(matPath);

            // Create fresh material
            var mat = new Material(shader);
            mat.name = $"Decal_{name}";

            // Set the texture
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);

            // Surface type: Transparent
            mat.SetFloat("_Surface", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            // Alpha clipping
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.1f);
            mat.EnableKeyword("_ALPHATEST_ON");

            // Blend mode: Alpha
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);

            // Render just after opaque geometry — prevents z-fighting with walls
            mat.renderQueue = 2001;
            mat.doubleSidedGI = false;

            // Save to disk
            AssetDatabase.CreateAsset(mat, matPath);
            created++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[DecalMaterials] Created {created} materials. Now test with Tools > Demo > Spawn Decal Demo");
    }
}
