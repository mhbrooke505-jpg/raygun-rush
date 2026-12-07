#if UNITY_EDITOR
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Raygun Rush > Build Map Prefabs: (re)builds the Control Point, Health Kit and Jump Pad prefabs in
/// Assets/prefabs/Map with placeholder art. Drag them into a scene to use them. Rebuilding keeps the
/// prefab files (and their GUIDs), so placed copies update; values changed on placed copies are kept.
/// </summary>
public static class MapPrefabBuilder
{
    public const string Dir = "Assets/prefabs/Map";
    const string MatDir = Dir + "/Materials";

    public const string ControlPointPath = Dir + "/Control Point.prefab";
    public const string HealthKitPath = Dir + "/Health Kit.prefab";
    public const string JumpPadPath = Dir + "/Jump Pad.prefab";

    [MenuItem("Raygun Rush/Build Map Prefabs")]
    public static void BuildAll()
    {
        if (!AssetDatabase.IsValidFolder("Assets/prefabs")) AssetDatabase.CreateFolder("Assets", "prefabs");
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/prefabs", "Map");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Dir, "Materials");

        Save(BuildControlPoint(), ControlPointPath);
        Save(BuildHealthKit(), HealthKitPath);
        Save(BuildJumpPad(), JumpPadPath);
        AssetDatabase.SaveAssets();
        Debug.Log("[Raygun Rush] Map prefabs built in " + Dir + ": Control Point, Health Kit, Jump Pad.");
    }

    [MenuItem("Raygun Rush/Test Map Prefabs (Play mode)")]
    static void TestInPlayMode()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[MapTest] Enter Play mode (host) first."); return; }
        GameObject cp = AssetDatabase.LoadAssetAtPath<GameObject>(ControlPointPath);
        GameObject kit = AssetDatabase.LoadAssetAtPath<GameObject>(HealthKitPath);
        GameObject pad = AssetDatabase.LoadAssetAtPath<GameObject>(JumpPadPath);
        if (cp == null || kit == null || pad == null) { Debug.LogError("[MapTest] Run Raygun Rush > Build Map Prefabs first."); return; }
        MapSmokeTest.Run(cp, kit, pad);
    }

    // ================================================================== control point
    static GameObject BuildControlPoint()
    {
        GameObject root = new GameObject("Control Point");
        ControlPoint cp = root.AddComponent<ControlPoint>();
        root.AddComponent<NetworkObject>();
        float r = cp.radius;

        Material plate = Mat("Control Point Plate", new Color(0.75f, 0.72f, 0.65f), false);
        Material fill = Mat("Control Point Fill", Color.white, true);
        Material metal = Mat("Map Metal", new Color(0.32f, 0.33f, 0.36f), false);

        GameObject basePlate = Part(root, "Base", PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), new Vector3(r * 2f, 0.04f, r * 2f), plate, false);
        GameObject rim = Part(root, "Rim", PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(r * 2f + 0.3f, 0.02f, r * 2f + 0.3f), metal, false);
        GameObject progress = Part(root, "Progress Fill", PrimitiveType.Cylinder, new Vector3(0f, 0.09f, 0f), new Vector3(r * 2f, 0.01f, r * 2f), fill, false);
        progress.SetActive(false);
        Part(root, "Pole", PrimitiveType.Cylinder, new Vector3(0f, 2f, 0f), new Vector3(0.12f, 2f, 0.12f), metal, true);
        GameObject flag = Part(root, "Flag", PrimitiveType.Cube, new Vector3(0.66f, 3.55f, 0f), new Vector3(1.2f, 0.7f, 0.05f), plate, false);

        GameObject labelGo = new GameObject("Clock Label");
        labelGo.transform.SetParent(root.transform, false);
        labelGo.transform.localPosition = new Vector3(0f, 4.6f, 0f);
        TextMeshPro label = labelGo.AddComponent<TextMeshPro>();
        label.text = "RED 5:00   BLUE 5:00";
        label.fontSize = 4f;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.rectTransform.sizeDelta = new Vector2(10f, 1.5f);
        label.outlineWidth = 0.2f;
        label.outlineColor = new Color32(0, 0, 0, 220);
        label.fontStyle = FontStyles.Bold;

        cp.ownerTinted = new[] { basePlate.GetComponent<Renderer>(), flag.GetComponent<Renderer>() };
        cp.progressFill = progress.transform;
        cp.progressFillRenderer = progress.GetComponent<Renderer>();
        cp.label = label;
        rim.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return root;
    }

    // ================================================================== health kit
    static GameObject BuildHealthKit()
    {
        GameObject root = new GameObject("Health Kit");
        HealthKit kit = root.AddComponent<HealthKit>();
        root.AddComponent<NetworkObject>();

        Material white = Mat("Health Kit White", new Color(0.95f, 0.93f, 0.88f), false);
        Material red = Mat("Health Kit Red", new Color(0.86f, 0.12f, 0.10f), true);
        Material metal = Mat("Map Metal", new Color(0.32f, 0.33f, 0.36f), false);

        Part(root, "Pedestal", PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0f), new Vector3(0.9f, 0.05f, 0.9f), metal, false);

        GameObject model = new GameObject("Model");
        model.transform.SetParent(root.transform, false);
        model.transform.localPosition = new Vector3(0f, 0.75f, 0f);
        Part(model, "Box", PrimitiveType.Cube, Vector3.zero, new Vector3(0.6f, 0.42f, 0.42f), white, false);
        // A red cross on every side
        Part(model, "Cross Bar", PrimitiveType.Cube, Vector3.zero, new Vector3(0.36f, 0.11f, 0.44f), red, false);
        Part(model, "Cross Post", PrimitiveType.Cube, Vector3.zero, new Vector3(0.11f, 0.32f, 0.44f), red, false);
        Part(model, "Cross Side Bar", PrimitiveType.Cube, Vector3.zero, new Vector3(0.62f, 0.11f, 0.2f), red, false);
        Part(model, "Cross Side Post", PrimitiveType.Cube, Vector3.zero, new Vector3(0.62f, 0.32f, 0.07f), red, false);
        Part(model, "Cross Top Bar", PrimitiveType.Cube, Vector3.zero, new Vector3(0.36f, 0.44f, 0.11f), red, false);
        Part(model, "Cross Top Post", PrimitiveType.Cube, Vector3.zero, new Vector3(0.11f, 0.44f, 0.3f), red, false);

        kit.model = model.transform;
        return root;
    }

    // ================================================================== jump pad
    static GameObject BuildJumpPad()
    {
        GameObject root = new GameObject("Jump Pad");
        JumpPad pad = root.AddComponent<JumpPad>();

        Material metal = Mat("Map Metal", new Color(0.32f, 0.33f, 0.36f), false);
        Material glow = Mat("Jump Pad Glow", new Color(0.25f, 0.95f, 1f), true);
        Material mustard = Mat("Jump Pad Mark", new Color(0.97f, 0.78f, 0.14f), true);

        // Solid base you can walk onto (a convex mesh: a flattened cylinder's capsule would be a ball)
        GameObject b = Part(root, "Base", PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(2.2f, 0.08f, 2.2f), metal, false);
        MeshCollider mc = b.AddComponent<MeshCollider>();
        mc.sharedMesh = b.GetComponent<MeshFilter>().sharedMesh;
        mc.convex = true;

        GameObject g = Part(root, "Glow", PrimitiveType.Cylinder, new Vector3(0f, 0.17f, 0f), new Vector3(1.6f, 0.01f, 1.6f), glow, false);
        g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        GameObject m = Part(root, "Forward Mark", PrimitiveType.Cube, new Vector3(0f, 0.18f, 0.92f), new Vector3(0.35f, 0.01f, 0.12f), mustard, false);
        m.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        pad.glow = g.transform;
        return root;
    }

    // ================================================================== helpers
    static GameObject Part(GameObject parent, string name, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    /// <summary>A material asset in the project's pipeline (URP Lit, or Unlit for glowing parts).</summary>
    static Material Mat(string name, Color color, bool unlit)
    {
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find(unlit ? "Unlit/Color" : "Standard");
        if (m == null)
        {
            m = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(m, path);
        }
        else if (m.shader != shader) m.shader = shader;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Save(GameObject root, string path)
    {
        try
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            // Give a networked prefab its network identity (normally done by the inspector)
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            NetworkObject no = asset != null ? asset.GetComponent<NetworkObject>() : null;
            if (no != null)
            {
                System.Reflection.MethodInfo v = typeof(NetworkObject).GetMethod("OnValidate",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (v != null) v.Invoke(no, null);
                EditorUtility.SetDirty(asset);
            }
        }
        finally { Object.DestroyImmediate(root); }
    }
}
#endif
