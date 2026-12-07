#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Raygun Rush > Build KOTH Test Map: (re)builds Assets/Scenes/KOTH_Test.unity, a small King of the Hill
/// arena made of cubes, with the map prefabs placed in it, and adds it to the build list.
/// Raygun Rush > Play KOTH Test Map: plays that scene (hosting) without closing the scene you have open.
///
/// Layout (Red at -Z, Blue at +Z, point-symmetric so both sides are the same):
///   spawn room on a 2 m platform with two ramps and a jump pad toward the middle ->
///   open ground with cover -> the hill in the middle (1.2 m plinth, ramps on all four sides, control point).
///   Raised catwalks along both side walls (jump pads at each end, a balcony pad that throws you onto the hill).
///   Health kits on the flanks, on the catwalks and under them.
/// The builder never touches other scenes: it works in a separate scene and closes it again.
/// SportsballMapBuilder builds the same arena without the control point (BuildScene).
/// </summary>
public static class KothMapBuilder
{
    public const string ScenePath = "Assets/Scenes/KOTH_Test.unity";
    const string MatDir = MapPrefabBuilder.Dir + "/Materials";
    const string PlayKey = "RaygunRush.PlayKoth";

    internal static Material floorMat, wallMat, coverMat, hillMat, redMat, blueMat, trimMat;
    static GameObject padPrefab, kitPrefab, pointPrefab;
    internal static Transform geoRoot, propsRoot, spawnRoot;
    static ControlPoint placedPoint;
    internal static Light sun;
    static bool placePoint = true;

    /// <summary>A bigger arena: metres added to each half's length and to each side's width (0 for King of the Hill).</summary>
    internal static float L, W;
    /// <summary>Another map's own cover between the spawns and the hill (team, side), instead of King of the Hill's.</summary>
    internal static System.Action<string, float> cover;

    [MenuItem("Raygun Rush/Build KOTH Test Map")]
    static void BuildMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[KOTH] Stop Play mode first."); return; }
        if (Build()) Debug.Log("[KOTH] Built " + ScenePath + " (in the build list). Raygun Rush > Play KOTH Test Map to try it, " +
                               "or pick the map in the main menu's host screen.");
    }

    [MenuItem("Raygun Rush/Play KOTH Test Map")]
    static void PlayMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[KOTH] Already playing."); return; }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null && !Build()) return;
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        SessionState.SetBool(PlayKey, true);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Raygun Rush/Test KOTH Mode (Play mode)")]
    static void TestMenu()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[KothTest] Play the KOTH map first (Raygun Rush > Play KOTH Test Map)."); return; }
        KothSmokeTest.Run();
    }

    [InitializeOnLoadMethod]
    static void HookPlayMode()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            // Play KOTH Test Map only borrows the start scene for one session
            if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(PlayKey, false))
            {
                EditorSceneManager.playModeStartScene = null;
                SessionState.SetBool(PlayKey, false);
            }
        };
    }

    // ================================================================== build
    public static bool Build()
    {
        return BuildScene(ScenePath, "[KOTH]", true, null, Mode);
    }

    /// <summary>
    /// The arena saved at path. withPoint: the control point on the hill (King of the Hill). extras adds
    /// more level pieces (under geoRoot / propsRoot); mode adds the game mode's objects.
    /// look runs before the geometry: it can swap the materials and lighting for the map's own.
    /// longer / wider: metres added to each half and each side; ownCover replaces the crates and walls in the open.
    /// Other maps (Sportsball) use this so they share the same arena.
    /// </summary>
    internal static bool BuildScene(string path, string tag, bool withPoint, System.Action extras, System.Action mode,
        System.Action look = null, float longer = 0f, float wider = 0f, System.Action<string, float> ownCover = null)
    {
        L = longer;
        W = wider;
        cover = ownCover;
        pointPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapPrefabBuilder.ControlPointPath);
        kitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapPrefabBuilder.HealthKitPath);
        padPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapPrefabBuilder.JumpPadPath);
        if ((withPoint && pointPrefab == null) || kitPrefab == null || padPrefab == null)
        {
            Debug.LogError(tag + " Map prefabs missing: run Raygun Rush > Build Map Prefabs first.");
            return false;
        }
        placePoint = withPoint;
        placedPoint = null;
        if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
        if (!AssetDatabase.IsValidFolder(MatDir)) MapPrefabBuilder.BuildAll();

        Scene previous = SceneManager.GetActiveScene();
        // A copy of the map that is open now would be overwritten: close it (it is generated, nothing to keep)
        Scene oldCopy = default(Scene);
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).path == path) oldCopy = SceneManager.GetSceneAt(i);

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        if (oldCopy.IsValid() && oldCopy.isLoaded)
        {
            if (previous == oldCopy) previous = scene;
            EditorSceneManager.CloseScene(oldCopy, true);
        }
        SceneManager.SetActiveScene(scene);

        try
        {
            Materials();
            Lighting();
            if (look != null) look();
            Geometry();
            Props();
            if (extras != null) extras();
            if (mode != null) mode();

            if (!EditorSceneManager.SaveScene(scene, path)) { Debug.LogError(tag + " Could not save " + path); return false; }
            AddToBuildList(path);
            // In-scene network objects get their ids from the saved scene
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (NetworkObject no in root.GetComponentsInChildren<NetworkObject>(true))
                    RefreshNetworkId(no);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) { Debug.LogError(tag + " Could not save " + path); return false; }
        }
        finally
        {
            if (previous.IsValid() && previous.isLoaded && previous != scene)
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }
        AssetDatabase.SaveAssets();
        return true;
    }

    static void AddToBuildList(string path)
    {
        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        int at = list.FindIndex(s => s.path == path);
        if (at >= 0) list[at] = new EditorBuildSettingsScene(path, true);
        else list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    static void RefreshNetworkId(NetworkObject no)
    {
        MethodInfo m = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (m != null) m.Invoke(no, null);
        EditorUtility.SetDirty(no);
    }

    // ================================================================== look
    static void Materials()
    {
        floorMat = Mat("KOTH Floor", new Color(0.46f, 0.47f, 0.50f));
        wallMat = Mat("KOTH Wall", new Color(0.24f, 0.26f, 0.31f));
        coverMat = Mat("KOTH Cover", new Color(0.78f, 0.70f, 0.55f));
        hillMat = Mat("KOTH Hill", new Color(0.62f, 0.60f, 0.54f));
        redMat = Mat("KOTH Red", new Color(0.62f, 0.20f, 0.16f));
        blueMat = Mat("KOTH Blue", new Color(0.20f, 0.33f, 0.62f));
        trimMat = Mat("KOTH Trim", new Color(0.97f, 0.78f, 0.14f));
    }

    internal static Material Mat(string name, Color color)
    {
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (m == null)
        {
            m = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(m, path);
        }
        else if (m.shader != shader) m.shader = shader;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Lighting()
    {
        GameObject sunObject = new GameObject("Sun");
        Light l = sunObject.AddComponent<Light>();
        sun = l;
        l.type = LightType.Directional;
        l.intensity = 1.25f;
        l.color = new Color(1f, 0.96f, 0.88f);
        l.shadows = LightShadows.Soft;
        sunObject.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

        // Flat ambient: looks right without baking the lighting
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.46f, 0.48f, 0.54f);
        RenderSettings.fog = false;
    }

    // ================================================================== geometry
    static void Geometry()
    {
        geoRoot = new GameObject("Level Geometry").transform;

        // Ground and the outer walls (10 m: you can't rocket-jump out)
        Block("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(58f + 2f * W, 1f, 106f + 2f * L), floorMat);
        Block("Wall West", new Vector3(-28.5f - W, 5f, 0f), new Vector3(1f, 10f, 106f + 2f * L), wallMat);
        Block("Wall East", new Vector3(28.5f + W, 5f, 0f), new Vector3(1f, 10f, 106f + 2f * L), wallMat);
        Block("Wall South (Red)", new Vector3(0f, 5f, -52.5f - L), new Vector3(58f + 2f * W, 10f, 1f), redMat);
        Block("Wall North (Blue)", new Vector3(0f, 5f, 52.5f + L), new Vector3(58f + 2f * W, 10f, 1f), blueMat);

        // The hill: a low plinth with a ramp on every side
        Block("Hill", new Vector3(0f, 0.6f, 0f), new Vector3(14f, 1.2f, 14f), hillMat);
        Block("Hill Trim", new Vector3(0f, 1.21f, 0f), new Vector3(14.2f, 0.02f, 14.2f), trimMat, false);
        Ramp("Hill Ramp N", new Vector3(0f, 0f, 11.5f), new Vector3(0f, 1.2f, 7f), 6f, hillMat);
        Ramp("Hill Ramp S", new Vector3(0f, 0f, -11.5f), new Vector3(0f, 1.2f, -7f), 6f, hillMat);
        Ramp("Hill Ramp E", new Vector3(11.5f, 0f, 0f), new Vector3(7f, 1.2f, 0f), 6f, hillMat);
        Ramp("Hill Ramp W", new Vector3(-11.5f, 0f, 0f), new Vector3(-7f, 1.2f, 0f), 6f, hillMat);

        // Everything else twice: Red's half, and Blue's turned 180° about the centre
        Side("Red", 1f, redMat);
        Side("Blue", -1f, blueMat);
    }

    /// <summary>One team's half. s = 1 for Red (-Z), -1 for Blue (+Z): positions are mirrored through the centre.</summary>
    static void Side(string team, float s, Material teamMat)
    {
        Transform parent = new GameObject(team + " Half").transform;
        parent.SetParent(geoRoot, false);
        Transform prev = geoRoot;
        geoRoot = parent;

        // Spawn room: 2 m platform, side walls, a roof over the back half. All of it runs 0.25 m into the end
        // wall (inner face at z = -52), so there is no gap behind the spawn to fall into
        Block(team + " Spawn Platform", P(0f, 1f, -45.625f - L, s), new Vector3(24f, 2f, 13.25f), teamMat);
        Block(team + " Spawn Floor", P(0f, 2.005f, -46.25f - L, s), new Vector3(23f, 0.01f, 11.5f), floorMat, false);
        Block(team + " Spawn Wall L", P(-12.5f, 3f, -45.625f - L, s), new Vector3(1f, 6f, 13.25f), wallMat);
        Block(team + " Spawn Wall R", P(12.5f, 3f, -45.625f - L, s), new Vector3(1f, 6f, 13.25f), wallMat);
        Block(team + " Spawn Roof", P(0f, 6.25f, -48.625f - L, s), new Vector3(26f, 0.5f, 7.25f), wallMat);
        Block(team + " Spawn Fascia", P(0f, 6.25f, -44.85f - L, s), new Vector3(26f, 0.5f, 0.3f), teamMat);
        Ramp(team + " Spawn Ramp L", P(-7f, 0f, -33f - L, s), P(-7f, 2f, -39f - L, s), 5f, teamMat);
        Ramp(team + " Spawn Ramp R", P(7f, 0f, -33f - L, s), P(7f, 2f, -39f - L, s), 5f, teamMat);

        if (cover != null) cover(team, s);
        else OpenGround(team, s);
        Block(team + " Hill Crate L", P(-5.5f, 1.8f, -5.5f, s), new Vector3(1.2f, 1.2f, 1.2f), coverMat);
        Block(team + " Hill Crate R", P(5.5f, 1.8f, -5.5f, s), new Vector3(1.2f, 1.2f, 1.2f), coverMat);

        // Catwalk along the east wall (Blue's copy is along the west wall), 4 m up, with a balcony toward the hill
        float walk = 60f + 2f * L;
        Block(team + " Catwalk", P(22f + W, 3.75f, 0f, s), new Vector3(5f, 0.5f, walk), wallMat);
        Block(team + " Catwalk Edge", P(19.6f + W, 4.01f, 0f, s), new Vector3(0.2f, 0.02f, walk), trimMat, false);
        foreach (float z in L > 0f ? new[] { -36f, -24f, -12f, 12f, 24f, 36f } : new[] { -24f, -12f, 12f, 24f })
            Block(team + " Catwalk Post " + z, P(22f + W, 1.75f, z, s), new Vector3(1f, 3.5f, 1f), wallMat);
        foreach (float z in L > 0f ? new[] { -30f, -12f, 12f, 30f } : new[] { -12f, 12f })
            Block(team + " Catwalk Cover " + (z < 0f ? "A" : "B") + (Mathf.Abs(z) > 20f ? "2" : ""), P(20f + W, 4.6f, z, s), new Vector3(0.6f, 1.2f, 4f), coverMat);
        Block(team + " Balcony", P(16.5f + W * 0.75f, 3.75f, 0f, s), new Vector3(6f + W * 0.5f, 0.5f, 6f), wallMat);

        geoRoot = prev;
    }

    /// <summary>Open ground between spawn and hill: cover.</summary>
    static void OpenGround(string team, float s)
    {
        Block(team + " Cover Wall", P(0f, 1.5f, -25f, s), new Vector3(8f, 3f, 1f), coverMat);
        Block(team + " Crate A", P(-8f, 1f, -28f, s), new Vector3(2f, 2f, 2f), coverMat);
        Block(team + " Crate B", P(9f, 1f, -19f, s), new Vector3(2f, 2f, 2f), coverMat);
        Block(team + " Crate C", P(-4f, 0.75f, -15f, s), new Vector3(1.5f, 1.5f, 1.5f), coverMat);
        Block(team + " Crate D", P(-3f, 0.5f, -16.2f, s), new Vector3(1f, 1f, 1f), coverMat);
        Shape(team + " Pillar", PrimitiveType.Cylinder, P(6f, 1.5f, -31f, s), new Vector3(1.6f, 1.5f, 1.6f), wallMat);
        Block(team + " Flank Wall", P(-13f, 0.6f, -10f, s), new Vector3(1f, 1.2f, 6f), coverMat);
    }

    /// <summary>Red's coordinates, or the same spot on Blue's half (turned 180° about the centre).</summary>
    internal static Vector3 P(float x, float y, float z, float s) { return new Vector3(x * s, y, z * s); }

    internal static GameObject Block(string name, Vector3 center, Vector3 size, Material mat, bool collide = true)
    {
        return Shape(name, PrimitiveType.Cube, center, size, mat, collide);
    }

    internal static GameObject Shape(string name, PrimitiveType type, Vector3 center, Vector3 scale, Material mat, bool collide = true)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(geoRoot, false);
        go.transform.position = center;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collide) Object.DestroyImmediate(go.GetComponent<Collider>());
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    /// <summary>A walkable slab from bottom (on the ground) to top (a ledge's edge); its top surface runs through both points.</summary>
    internal static GameObject Ramp(string name, Vector3 bottom, Vector3 top, float width, Material mat)
    {
        const float thickness = 0.4f;
        Vector3 flat = top - bottom;
        flat.y = 0f;
        Vector3 dirFlat = flat.normalized;
        // Run a little into the ground and into the ledge so there is no seam to trip on
        Vector3 a = bottom - dirFlat * 0.4f + Vector3.down * 0.1f;
        Vector3 b = top + dirFlat * 0.3f;
        Vector3 d = b - a;
        Quaternion rot = Quaternion.LookRotation(d.normalized, Vector3.up);
        Vector3 center = (a + b) * 0.5f - rot * Vector3.up * (thickness * 0.5f);
        GameObject go = Block(name, center, new Vector3(width, thickness, d.magnitude), mat);
        go.transform.rotation = rot;
        return go;
    }

    // ================================================================== props
    static void Props()
    {
        propsRoot = new GameObject("Map Props").transform;
        spawnRoot = new GameObject("Spawn Points").transform;

        // The point, on top of the hill (King of the Hill only)
        if (placePoint)
        {
            GameObject cp = Place(pointPrefab, "Control Point", new Vector3(0f, 1.2f, 0f), 0f);
            cp.transform.SetParent(propsRoot, true);
            placedPoint = cp.GetComponent<ControlPoint>();
        }

        for (int side = 0; side < 2; side++)
        {
            float s = side == 0 ? 1f : -1f;
            int team = side == 0 ? TeamMember.Red : TeamMember.Blue;
            string tn = TeamMember.NameOf(team);
            float yaw = side == 0 ? 0f : 180f;     // facing the middle

            // Six spawn points on the spawn platform (pivot 1.1 m above the floor)
            Vector2[] spots = { new Vector2(-8f, -46f), new Vector2(-4f, -48f), new Vector2(0f, -46f), new Vector2(4f, -48f),
                                new Vector2(8f, -46f), new Vector2(0f, -49.5f) };
            for (int i = 0; i < spots.Length; i++)
            {
                GameObject sp = new GameObject(tn + " Spawn " + (i + 1));
                sp.transform.SetParent(spawnRoot, false);
                sp.transform.SetPositionAndRotation(P(spots[i].x, 3.1f, spots[i].y - L, s), Quaternion.Euler(0f, yaw, 0f));
                sp.AddComponent<SpawnPoint>().team = team;
            }

            // Jump pads (each has its own velocities)
            // (Sportsball: the spawn pad flies lower, under the gate; the others are set so the fastest runner clears or
            // lands short of the ledge ahead)
            float lane = L > 0f ? -38.5f - L : -36f;
            Pad(tn + (L > 0f ? " Spawn Pad (to the gate)" : " Spawn Pad (to the hill)"), P(0f, 2f, -40.3f - L, s), yaw, L > 0f ? 9f : 12f, L > 0f ? 6f : 9f);
            Pad(tn + " Lane Pad East (to catwalk)", P(22f + W, 0f, lane, s), yaw, L > 0f ? 12f : 10f, 5f);
            Pad(tn + " Lane Pad West (to catwalk)", P(-22f - W, 0f, lane, s), yaw, L > 0f ? 12f : 10f, 5f);
            Pad(tn + " Balcony Pad (onto the hill)", P(16f + W * 0.25f, 4f, 0f, s), yaw - 90f, 6f, L > 0f ? 6.6f : 9f);

            // Health kits: flank, catwalk, under the catwalk
            Kit(tn + " Flank Health", P(-12f - W, 0f, -18f - L * 0.5f, s));
            Kit(tn + " Catwalk Health", P(22f + W, 4f, -18f - L * 0.5f, s));
            Kit(tn + " Underpass Health", P(24f + W, 0f, -3f, s));
        }
    }

    static GameObject Place(GameObject prefab, string name, Vector3 pos, float yaw)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
        go.name = name;
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        return go;
    }

    static void Pad(string name, Vector3 pos, float yaw, float vertical, float horizontal)
    {
        GameObject go = Place(padPrefab, name, pos, yaw);
        go.transform.SetParent(propsRoot, true);
        JumpPad pad = go.GetComponent<JumpPad>();
        pad.verticalVelocity = vertical;
        pad.horizontalVelocity = horizontal;
        PrefabUtility.RecordPrefabInstancePropertyModifications(pad);
    }

    static void Kit(string name, Vector3 pos)
    {
        GameObject go = Place(kitPrefab, name, pos, 0f);
        go.transform.SetParent(propsRoot, true);
    }

    // ================================================================== mode
    static void Mode()
    {
        GameObject m = new GameObject("King of the Hill");
        m.AddComponent<NetworkObject>();
        KingOfTheHill koth = m.AddComponent<KingOfTheHill>();
        koth.point = placedPoint;     // this scene's point (other open scenes may have their own)
        new GameObject("Game Bootstrap").AddComponent<GameBootstrap>();
    }
}
#endif
