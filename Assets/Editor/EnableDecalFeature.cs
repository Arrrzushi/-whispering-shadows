using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering.Universal;

/// <summary>
/// One-click: adds DecalRendererFeature to the URP Forward Renderer if not present.
/// Menu: Tools > Setup > Enable Decal Renderer Feature
/// </summary>
public static class EnableDecalFeature
{
    [MenuItem("Tools/Setup/Enable Decal Renderer Feature")]
    public static void AddDecalFeature()
    {
        // Find the URP renderer asset
        var guids = AssetDatabase.FindAssets("t:UniversalRendererData");
        if (guids.Length == 0)
        {
            // Try ScriptableRendererData
            guids = AssetDatabase.FindAssets("t:ScriptableRendererData");
        }

        if (guids.Length == 0)
        {
            Debug.LogWarning("[EnableDecalFeature] No URP Renderer Data asset found.");
            return;
        }

        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
            if (rendererData == null) continue;

            // Check if DecalRendererFeature already exists
            bool hasDecal = false;
            var features = rendererData.rendererFeatures;
            if (features != null)
            {
                foreach (var f in features)
                {
                    if (f != null && f.GetType().Name.Contains("Decal"))
                    {
                        hasDecal = true;
                        break;
                    }
                }
            }

            if (hasDecal)
            {
                Debug.Log($"[EnableDecalFeature] Decal feature already present in '{path}'.");
                continue;
            }

            // Add DecalRendererFeature
            var decalFeature = ScriptableObject.CreateInstance<DecalRendererFeature>();
            decalFeature.name = "Decal Renderer Feature";

            // Add to the renderer
            AssetDatabase.AddObjectToAsset(decalFeature, rendererData);

            var featureList = new System.Collections.Generic.List<ScriptableRendererFeature>();
            if (features != null) featureList.AddRange(features);
            featureList.Add(decalFeature);

            // Use reflection to set the features list (it's private)
            var field = typeof(ScriptableRendererData).GetField("m_RendererFeatures",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null)
                field.SetValue(rendererData, featureList);

            EditorUtility.SetDirty(rendererData);
            AssetDatabase.SaveAssets();

            Debug.Log($"[EnableDecalFeature] Added DecalRendererFeature to '{path}'.");
        }
    }
}
