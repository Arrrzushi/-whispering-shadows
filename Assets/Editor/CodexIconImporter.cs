using System.Linq;
using UnityEditor;
using UnityEngine;

public static class CodexIconImporter
{
    [MenuItem("Tools/Codex/Horror Apartment/Set Rect Icon Import Settings")]
    public static void SetRectIconImportSettings()
    {
        const string path = "Assets/UI/Icons/whispering_shadows_rect_320x180.png";
        ApplySettings(path);
        Debug.Log("[CodexIconImporter] Set import settings for whispering_shadows_rect_320x180.png");
    }

    [MenuItem("Tools/Codex/Horror Apartment/Set UI Icon Import Settings (All)")]
    public static void SetAllIconImportSettings()
    {
        var paths = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/UI/Icons" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith(".png"))
            .ToArray();

        int changed = 0;
        foreach (var p in paths)
            changed += ApplySettings(p) ? 1 : 0;

        Debug.Log($"[CodexIconImporter] Updated import settings for {changed} icon(s) in Assets/UI/Icons.");
    }

    private static bool ApplySettings(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[CodexIconImporter] Missing texture importer at '{path}'.");
            return false;
        }

        bool needsReimport = false;
        if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; needsReimport = true; }
        if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; needsReimport = true; }
        if (importer.mipmapEnabled) { importer.mipmapEnabled = false; needsReimport = true; }
        if (importer.alphaIsTransparency) { importer.alphaIsTransparency = false; needsReimport = true; }
        if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; needsReimport = true; }
        if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; needsReimport = true; }
        if (importer.isReadable) { importer.isReadable = false; needsReimport = true; }

        if (needsReimport)
            importer.SaveAndReimport();

        return needsReimport;
    }
}

