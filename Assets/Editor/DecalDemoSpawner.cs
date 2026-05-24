using UnityEngine;
using UnityEditor;

/// <summary>
/// Spawns all 20 evidence pieces in the scene as permanent objects.
/// User manually positions them against walls/floors, then saves the scene.
/// Menu: Tools/Evidence/Spawn All Evidence (Edit Mode)
/// </summary>
public static class DecalDemoSpawner
{
    private static readonly (string name, string matName, int floor, bool isFloor)[] AllEvidence = {
        // Floor 1
        ("F1_GetOut",          "Decal_get_out",           1, false),
        ("F1_Handprint",       "Decal_handprint_single",  1, false),
        ("F1_ScratchMarks",    "Decal_scratch_marks",     1, false),
        ("F1_BloodSplatter",   "Decal_blood_splatter",    1, true),
        ("F1_DriedStain",      "Decal_dried_stain",       1, true),
        // Floor 2
        ("F2_HelpMe",          "Decal_help_me",           2, false),
        ("F2_ChildHandprint",  "Decal_handprint_child",   2, false),
        ("F2_GhostFootprints", "Decal_footprints_ghost",  2, true),
        ("F2_TallyMarks",      "Decal_tally_marks",       2, false),
        ("F2_FootprintTrail",  "Decal_footprints_trail",  2, true),
        // Floor 3
        ("F3_DontLookBack",    "Decal_dont_look_back",    3, false),
        ("F3_DragTrail",       "Decal_drag_trail",        3, true),
        ("F3_Pentagram",       "Decal_pentagram",         3, true),
        ("F3_BloodDrips",      "Decal_blood_drips",       3, false),
        ("F3_EyeSymbol",       "Decal_eye_symbol",        3, false),
        // Floor 4
        ("F4_ItSeesYou",       "Decal_it_sees_you",       4, false),
        ("F4_HandprintsMulti", "Decal_handprints_multi",  4, false),
        ("F4_BloodPool",       "Decal_blood_pool",        4, true),
        ("F4_CrossSymbol",     "Decal_cross_symbol",      4, false),
        ("F4_DragHandprint",   "Decal_drag_trail",        4, true),
    };

    // Approximate floor Y positions
    private static float FloorY(int floor) => floor switch
    {
        1 => -8.8f,
        2 => -5.9f,
        3 => -3.0f,
        4 => 0.1f,
        _ => 0f
    };

    [MenuItem("Tools/Evidence/Spawn All 20 Evidence Pieces")]
    public static void SpawnAllEvidence()
    {
        // Create parent container
        var parent = GameObject.Find("EVIDENCE_ROOT");
        if (parent == null)
        {
            parent = new GameObject("EVIDENCE_ROOT");
            Undo.RegisterCreatedObjectUndo(parent, "Spawn Evidence");
        }

        int spawned = 0;
        foreach (var (name, matName, floor, isFloor) in AllEvidence)
        {
            string fullName = $"Evidence_{name}";

            // Skip if already exists
            if (parent.transform.Find(fullName) != null) continue;

            // Load material
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Resources/DecalMaterials/{matName}.mat");
            if (mat == null)
            {
                Debug.LogWarning($"[Evidence] Material not found: {matName}.mat — run Tools > Setup > Create Decal Materials first!");
                continue;
            }

            // Create evidence object
            var go = new GameObject(fullName);
            go.transform.SetParent(parent.transform, false);
            Undo.RegisterCreatedObjectUndo(go, "Spawn Evidence Piece");

            // Position at approximate floor location — USER WILL MOVE THIS
            float y = FloorY(floor);
            float spread = spawned % 5; // spread them out so they're not stacked
            go.transform.position = new Vector3(-20f + spread * 3f, y + 1.3f, -3f);

            if (isFloor)
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            // Create quad child
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Quad";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(go.transform, false);
            quad.transform.localPosition = Vector3.zero;
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = isFloor ? new Vector3(0.9f, 0.9f, 1f) : new Vector3(0.8f, 0.65f, 1f);

            var r = quad.GetComponent<Renderer>();
            r.material = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            // Add collider for photo raycast
            // Floor evidence needs a THICK collider so downward-angled raycasts can hit it
            var box = quad.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.center = Vector3.zero;
            box.size = isFloor ? new Vector3(1f, 1f, 0.5f) : new Vector3(1f, 1f, 0.1f);

            // Add photo target
            var photoTarget = quad.AddComponent<CodexPhotoTarget>();
            photoTarget.Configure(floor, fullName);

            EditorUtility.SetDirty(go);
            spawned++;
        }

        Debug.Log($"[Evidence] Spawned {spawned} evidence pieces under EVIDENCE_ROOT. Now move each one to a wall/floor and SAVE THE SCENE!");
        Selection.activeGameObject = parent;
    }

    [MenuItem("Tools/Evidence/Remove All Evidence")]
    public static void RemoveAllEvidence()
    {
        var root = GameObject.Find("EVIDENCE_ROOT");
        if (root != null)
        {
            Undo.DestroyObjectImmediate(root);
            Debug.Log("[Evidence] All evidence removed.");
        }
    }

    [MenuItem("Tools/Demo/Spawn Decal Demo (GET OUT on wall)")]
    public static void SpawnDemo()
    {
        var old = GameObject.Find("DecalDemo");
        if (old != null) Undo.DestroyObjectImmediate(old);

        var root = new GameObject("DecalDemo");
        Undo.RegisterCreatedObjectUndo(root, "Spawn Decal Demo");

        var sceneView = SceneView.lastActiveSceneView;
        Vector3 pos = sceneView != null
            ? sceneView.camera.transform.position + sceneView.camera.transform.forward * 4f
            : Vector3.zero;
        root.transform.position = pos;

        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "DemoWall";
        wall.transform.SetParent(root.transform, false);
        wall.transform.localScale = new Vector3(4f, 3f, 0.15f);
        var wallMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        wallMat.SetColor("_BaseColor", new Color(0.3f, 0.3f, 0.3f));
        wall.GetComponent<Renderer>().material = wallMat;

        var decalMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/DecalMaterials/Decal_get_out.mat");
        if (decalMat == null) { Debug.LogError("[DecalDemo] Run Tools > Setup > Create Decal Materials first!"); return; }

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "BloodDecal";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(root.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0.2f, -0.076f);
        quad.transform.localScale = new Vector3(1.2f, 1f, 1f);
        quad.GetComponent<Renderer>().material = decalMat;

        Selection.activeGameObject = root;
        if (sceneView != null) sceneView.FrameSelected();
    }

    [MenuItem("Tools/Demo/Remove Decal Demo")]
    public static void RemoveDemo()
    {
        var demo = GameObject.Find("DecalDemo");
        if (demo != null) Undo.DestroyObjectImmediate(demo);
    }
}
