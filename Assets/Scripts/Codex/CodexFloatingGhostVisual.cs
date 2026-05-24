using UnityEngine;

[DisallowMultipleComponent]
public class CodexFloatingGhostVisual : MonoBehaviour
{
    private Transform visualRoot;

    public Transform VisualRoot => visualRoot;

    public void Build()
    {
        // Remove any existing HorrorVisual / old visual children
        var toDestroy = new System.Collections.Generic.List<GameObject>();
        foreach (Transform c in transform)
        {
            if (c.name == "PointOfView") continue;
            if (c.name == "HorrorVisual" || c.GetComponentInChildren<Renderer>() != null)
                toDestroy.Add(c.gameObject);
        }
        foreach (var go in toDestroy)
            Destroy(go);

        // Load the floating_ghost.glb model
        var prefab = Resources.Load<GameObject>("Models/floating_ghost");
        if (prefab != null)
        {
            var visual = Instantiate(prefab, transform);
            visual.name = "GhostVisual";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;

            // GLB models from Sketchfab can be huge or tiny — auto-scale
            var bounds = CalculateBounds(visual);
            float height = bounds.size.y;
            if (height > 0.01f)
            {
                float targetHeight = 1.8f;
                float scale = targetHeight / height;
                visual.transform.localScale = Vector3.one * scale;
            }

            // Remove any colliders that came with the model
            foreach (var col in visual.GetComponentsInChildren<Collider>())
                Destroy(col);

            // Make all renderers semi-transparent and ghostly
            ApplyGhostMaterial(visual);

            visualRoot = visual.transform;
            Debug.Log($"[FloatingGhost] Loaded floating_ghost.glb model (height={height:F2})");
        }
        else
        {
            // Fallback: build from primitives
            BuildPrimitiveGhost();
            Debug.LogWarning("[FloatingGhost] floating_ghost.glb not found, using primitive fallback");
        }

        // Ghost collider for kill detection
        var cap = gameObject.GetComponent<CapsuleCollider>();
        if (cap == null) cap = gameObject.AddComponent<CapsuleCollider>();
        cap.radius = 0.35f;
        cap.height = 2.0f;
        cap.center = new Vector3(0f, 1f, 0f);

        // Wire glide to the new visual
        var glide = GetComponent<CodexHorrorGhostGlide>();
        if (glide != null)
        {
            var field = typeof(CodexHorrorGhostGlide).GetField("visualRoot",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null) field.SetValue(glide, visualRoot);
        }
    }

    private static void ApplyGhostMaterial(GameObject root)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) return;

        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            var mats = r.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                var mat = new Material(shader);

                // Keep original texture if it has one
                var origTex = mats[i] != null ? mats[i].mainTexture : null;
                if (origTex != null)
                    mat.SetTexture("_BaseMap", origTex);

                // Ghostly tint — pale translucent
                mat.SetColor("_BaseColor", new Color(0.7f, 0.8f, 1f, 0.45f));

                // Emission glow
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.3f, 0.4f, 0.6f) * 0.8f);

                // Transparent
                mat.SetFloat("_Surface", 1f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = 3000;

                mats[i] = mat;
            }
            r.materials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    private static Bounds CalculateBounds(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one);

        var b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }

    private void BuildPrimitiveGhost()
    {
        visualRoot = new GameObject("GhostVisual").transform;
        visualRoot.SetParent(transform, false);
        visualRoot.localPosition = new Vector3(0f, 0.9f, 0f);

        var mat = CreateFallbackMaterial();

        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(visualRoot, false);
        body.transform.localScale = new Vector3(0.45f, 0.85f, 0.35f);
        body.GetComponent<Renderer>().material = mat;

        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head";
        Destroy(head.GetComponent<Collider>());
        head.transform.SetParent(visualRoot, false);
        head.transform.localPosition = new Vector3(0f, 0.75f, 0f);
        head.transform.localScale = new Vector3(0.32f, 0.36f, 0.3f);
        head.GetComponent<Renderer>().material = mat;

        var tail = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        tail.name = "Tail";
        Destroy(tail.GetComponent<Collider>());
        tail.transform.SetParent(visualRoot, false);
        tail.transform.localPosition = new Vector3(0f, -0.8f, 0f);
        tail.transform.localScale = new Vector3(0.2f, 0.5f, 0.15f);
        tail.GetComponent<Renderer>().material = mat;

        foreach (var r in visualRoot.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    private static Material CreateFallbackMaterial()
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        var mat = new Material(shader);
        mat.SetColor("_BaseColor", new Color(0.75f, 0.85f, 1f, 0.3f));
        mat.SetFloat("_Surface", 1f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.renderQueue = 3000;
        return mat;
    }
}
