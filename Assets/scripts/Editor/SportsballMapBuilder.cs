#if UNITY_EDITOR
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Raygun Rush > Build Sportsball Map: (re)builds Assets/Scenes/Sportsball.unity, the King of the Hill
/// arena (KothMapBuilder) without its control point, with two goals per team and the Sportsball mode,
/// and adds it to the build list. Raygun Rush > Play Sportsball Map plays it (hosting).
///
/// Goals (Red defends the -Z half, Blue the +Z half; Blue's are Red's turned 180° about the centre):
///   low goal, 1 point: a 4 x 2.5 m framed net on the ground off to the side, in front of the spawn
///   (Red's at x -16, z -48, mouth toward the middle);
///   high hoop, 3 points: a 3 m ring on a backboard above the end wall, 13 m up, over the spawn roof.
/// The arena is Longer and Wider than King of the Hill's, with its own cover and tall landmarks (SportsballLandmarks).
/// </summary>
public static class SportsballMapBuilder
{
    public const string ScenePath = "Assets/Scenes/Sportsball.unity";
    const string PlayKey = "RaygunRush.PlaySportsball";

    // Red's coordinates (KothMapBuilder.P mirrors them for Blue)
    internal const float Longer = 12f, Wider = 4f;        // than King of the Hill: each half, each side
    internal const float EndWall = 52f + Longer, SideWall = 28f + Wider;     // inner faces
    static readonly Vector3 LowGoal = new Vector3(-16f, 0f, -36f - Longer);
    static readonly Vector3 Hoop = new Vector3(0f, 13f, 0.8f - EndWall);
    const float HoopTube = 1.65f;          // ring radius to the middle of its tube

    static Material ballMat, lineMat, netMat;

    [MenuItem("Raygun Rush/Build Sportsball Map")]
    static void BuildMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Sportsball] Stop Play mode first."); return; }
        if (Build()) Debug.Log("[Sportsball] Built " + ScenePath + " (in the build list). Raygun Rush > Play Sportsball Map to try it, " +
                               "or pick the map in the main menu's host screen.");
    }

    [MenuItem("Raygun Rush/Play Sportsball Map")]
    static void PlayMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Sportsball] Already playing."); return; }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null && !Build()) return;
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        SessionState.SetBool(PlayKey, true);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Raygun Rush/Test Sportsball (Play mode)")]
    static void TestMenu()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[BallTest] Play the Sportsball map first (Raygun Rush > Play Sportsball Map)."); return; }
        SportsballSmokeTest.RunSolo();
    }

    [InitializeOnLoadMethod]
    static void HookPlayMode()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(PlayKey, false))
            {
                EditorSceneManager.playModeStartScene = null;
                SessionState.SetBool(PlayKey, false);
            }
        };
    }

    /// <summary>Batch: -executeMethod SportsballMapBuilder.BuildBatch (exits 1 on any error).</summary>
    public static void BuildBatch()
    {
        bool failed = false;
        Application.LogCallback watch = (msg, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception) failed = true;
        };
        Application.logMessageReceived += watch;
        try
        {
            // Batch mode starts in an unsaved empty scene, which the builder can't open a scene beside
            EditorSceneManager.OpenScene(NetworkSetup.GameScenePath, OpenSceneMode.Single);
            if (!Build()) failed = true;
            else Debug.Log("[Sportsball] Built " + ScenePath);
        }
        catch (System.Exception e) { Debug.LogException(e); failed = true; }
        Application.logMessageReceived -= watch;
        NetworkSetup.LeaveGameSceneOpen();
        EditorApplication.Exit(failed ? 1 : 0);
    }

    public static bool Build()
    {
        return KothMapBuilder.BuildScene(ScenePath, "[Sportsball]", false, Extras, Mode, SportsballArt.Look, Longer, Wider, SportsballLandmarks.Cover);
    }

    static void Extras()
    {
        Goals();
        SportsballArt.Dress();
    }

    // ================================================================== goals
    static void Goals()
    {
        ballMat = KothMapBuilder.Mat("Sportsball Ball", Color.white);
        ballMat.SetTexture("_BaseMap", SportsballArt.BallTexture());
        if (ballMat.HasProperty("_Smoothness")) ballMat.SetFloat("_Smoothness", 0.35f);
        ballMat.EnableKeyword("_EMISSION");
        if (ballMat.HasProperty("_EmissionColor")) ballMat.SetColor("_EmissionColor", new Color(0.20f, 0.18f, 0.14f));
        EditorUtility.SetDirty(ballMat);
        lineMat = UnlitMat("Sportsball Line", new Color(0.97f, 0.78f, 0.14f));
        netMat = KothMapBuilder.Mat("Sportsball Net", new Color(0.86f, 0.84f, 0.78f));

        Transform prevGeo = KothMapBuilder.geoRoot;
        Transform goals = new GameObject("Goals").transform;
        try
        {
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? 1f : -1f;
                int team = side == 0 ? TeamMember.Red : TeamMember.Blue;
                Material teamMat = side == 0 ? KothMapBuilder.redMat : KothMapBuilder.blueMat;
                Transform parent = new GameObject(TeamMember.NameOf(team) + " Goals").transform;
                parent.SetParent(goals, false);
                KothMapBuilder.geoRoot = parent;
                BuildLowGoal(team, s, teamMat, parent);
                BuildHoop(team, s, teamMat, parent);
            }
        }
        finally { KothMapBuilder.geoRoot = prevGeo; }
    }

    internal static Material UnlitMat(string name, Color color)
    {
        string path = MapPrefabBuilder.Dir + "/Materials/" + name + ".mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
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

    /// <summary>Red's local goal coordinates (mouth toward +Z) to world, mirrored for Blue.</summary>
    static Vector3 G(Vector3 origin, float lx, float ly, float lz, float s)
    {
        return KothMapBuilder.P(origin.x + lx, origin.y + ly, origin.z + lz, s);
    }

    static void BuildLowGoal(int team, float s, Material teamMat, Transform parent)
    {
        string n = TeamMember.NameOf(team) + " Low Goal";
        Material trim = KothMapBuilder.trimMat;
        // Frame: posts and crossbar on the goal line (local z 0.7..1.0), closed sides, back and roof
        KothMapBuilder.Block(n + " Post L", G(LowGoal, -2.15f, 1.3f, 0.85f, s), new Vector3(0.3f, 2.6f, 0.3f), trim);
        KothMapBuilder.Block(n + " Post R", G(LowGoal, 2.15f, 1.3f, 0.85f, s), new Vector3(0.3f, 2.6f, 0.3f), trim);
        KothMapBuilder.Block(n + " Crossbar", G(LowGoal, 0f, 2.65f, 0.85f, s), new Vector3(4.6f, 0.3f, 0.3f), trim);
        KothMapBuilder.Block(n + " Back", G(LowGoal, 0f, 1.4f, -1.15f, s), new Vector3(4.6f, 2.8f, 0.3f), teamMat);
        KothMapBuilder.Block(n + " Side L", G(LowGoal, -2.15f, 1.4f, -0.15f, s), new Vector3(0.3f, 2.8f, 1.7f), SportsballArt.netSide);
        KothMapBuilder.Block(n + " Side R", G(LowGoal, 2.15f, 1.4f, -0.15f, s), new Vector3(0.3f, 2.8f, 1.7f), SportsballArt.netSide);
        // The roof reaches out over the mouth: a throw from far away can't drop in from above
        KothMapBuilder.Block(n + " Roof", G(LowGoal, 0f, 2.875f, 0.55f, s), new Vector3(4.6f, 0.15f, 3.7f), SportsballArt.netRoof);
        KothMapBuilder.Block(n + " Roof Edge", G(LowGoal, 0f, 2.87f, 2.4f, s), new Vector3(4.7f, 0.2f, 0.12f), trim, false);
        KothMapBuilder.Block(n + " Roof Rail L", G(LowGoal, -2.28f, 2.87f, 1.7f, s), new Vector3(0.12f, 0.2f, 1.4f), trim, false);
        KothMapBuilder.Block(n + " Roof Rail R", G(LowGoal, 2.28f, 2.87f, 1.7f, s), new Vector3(0.12f, 0.2f, 1.4f), trim, false);
        KothMapBuilder.Block(n + " Line", G(LowGoal, 0f, 0.005f, 0.85f, s), new Vector3(4.0f, 0.01f, 0.3f), trim, false);

        GameObject g = new GameObject(n);
        g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(G(LowGoal, 0f, 0f, 0f, s), Quaternion.Euler(0f, s > 0f ? 0f : 180f, 0f));
        SportsballGoal goal = g.AddComponent<SportsballGoal>();
        goal.team = team;
        goal.points = 1;
        goal.shape = SportsballGoal.Shape.Box;
        goal.boxCenter = new Vector3(0f, 1.25f, -0.15f);
        goal.boxSize = new Vector3(4f, 2.5f, 1.7f);

        KothMapBuilder.Block(n + " Sign", G(LowGoal, 0f, 3.6f, 2.2f, s), new Vector3(3f, 1.2f, 0.12f), SportsballArt.navy, false);
        KothMapBuilder.Block(n + " Sign Edge", G(LowGoal, 0f, 3.6f, 2.18f, s), new Vector3(3.16f, 1.36f, 0.12f), trim, false);
        Label(n + " Label", "1 PT", 9f, G(LowGoal, 0f, 3.6f, 2.3f, s), s, team);
    }

    static void BuildHoop(int team, float s, Material teamMat, Transform parent)
    {
        string n = TeamMember.NameOf(team) + " High Hoop";
        Material trim = KothMapBuilder.trimMat;
        // Backboard: the end wall carried on up behind the ring
        KothMapBuilder.Block(n + " Backboard", KothMapBuilder.P(0f, 14f, -52.5f - Longer, s), new Vector3(9f, 8f, 1f), teamMat);
        SportsballArt.BackboardStar(n + " Star", KothMapBuilder.P(0f, Hoop.y, -51.97f - Longer, s), s, netMat);
        // The ring: short bars around a circle, 0.8 m in front of the board, on two struts
        const int segments = 16;
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector3 off = new Vector3(Mathf.Cos(a) * HoopTube * s, Mathf.Sin(a) * HoopTube, 0f);
            GameObject bar = KothMapBuilder.Block(n + " Ring " + i, KothMapBuilder.P(Hoop.x, Hoop.y, Hoop.z, s) + off,
                new Vector3(2f * Mathf.PI * HoopTube / segments + 0.06f, 0.18f, 0.18f), trim);
            bar.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(off.y, off.x) * Mathf.Rad2Deg + 90f);
            // Only the collision: one smooth ring is drawn instead
            Object.DestroyImmediate(bar.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(bar.GetComponent<MeshFilter>());
        }
        SportsballArt.Ring(n + " Ring", KothMapBuilder.P(Hoop.x, Hoop.y, Hoop.z, s), HoopTube, 0.11f, SportsballArt.glow);
        KothMapBuilder.Block(n + " Strut L", KothMapBuilder.P(-1.17f, Hoop.y + 1.17f, -51.6f - Longer, s), new Vector3(0.14f, 0.14f, 0.8f), trim);
        KothMapBuilder.Block(n + " Strut R", KothMapBuilder.P(1.17f, Hoop.y + 1.17f, -51.6f - Longer, s), new Vector3(0.14f, 0.14f, 0.8f), trim);

        GameObject g = new GameObject(n);
        g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(KothMapBuilder.P(Hoop.x, Hoop.y, Hoop.z, s), Quaternion.Euler(0f, s > 0f ? 0f : 180f, 0f));
        SportsballGoal goal = g.AddComponent<SportsballGoal>();
        goal.team = team;
        goal.points = 3;
        goal.shape = SportsballGoal.Shape.Ring;
        goal.ringRadius = 1.3f;
    }

    /// <summary>Big text on a goal, readable from the middle of the field.</summary>
    static void Label(string name, string text, float size, Vector3 pos, float s, int team)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(KothMapBuilder.geoRoot, false);
        // Text reads toward -Z of its object: turn it to face the middle
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, s > 0f ? 180f : 0f, 0f));
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(8f, 2.5f);
        t.color = new Color(0.97f, 0.78f, 0.14f);
        t.fontStyle = FontStyles.Bold;
        // (No outline: setting one in the editor copies the font's material into the scene)
    }

    // ================================================================== mode
    static void Mode()
    {
        GameObject m = new GameObject("Sportsball");
        m.AddComponent<NetworkObject>();
        Sportsball mode = m.AddComponent<Sportsball>();
        // Out as soon as it clears a wall's inner face (it used to be able to lie on top of the wall)
        mode.boundsMin = new Vector3(-SideWall - 0.1f, -5f, -EndWall - 0.1f);
        mode.boundsMax = new Vector3(SideWall + 0.1f, 80f, EndWall + 0.1f);

        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        Object.DestroyImmediate(ball.GetComponent<Collider>());
        ball.transform.SetParent(m.transform, false);
        ball.transform.position = mode.dropPoint;
        ball.transform.localScale = Vector3.one * Sportsball.Radius * 2f;
        ball.GetComponent<Renderer>().sharedMaterial = ballMat;
        mode.ball = ball.transform;
        mode.beamMaterial = lineMat;

        new GameObject("Game Bootstrap").AddComponent<GameBootstrap>();
    }

    // ================================================================== previews
    /// <summary>Batch (with graphics): -executeMethod SportsballMapBuilder.PreviewBatch -previewOut dir. Views of the goals as PNGs.</summary>
    public static void PreviewBatch()
    {
        string dir = null;
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-previewOut") dir = args[i + 1];
        bool ok = false;
        try
        {
            System.IO.Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Shot(dir, "ball_overview", new Vector3(29f, 34f, 22f), new Vector3(-2f, 2f, -26f), 62f);   // warms up: redone below
            Shot(dir, "ball_overview", new Vector3(29f, 34f, 22f), new Vector3(-2f, 2f, -26f), 62f);
            Shot(dir, "ball_red_end", new Vector3(0f, 3.8f, -4f), new Vector3(0f, 8f, -60f), 75f);
            Shot(dir, "ball_gate", new Vector3(-13f, 1.8f, 0f), new Vector3(1f, 10f, -20f), 78f);
            Shot(dir, "ball_gate_back", new Vector3(9f, 2.2f, -46f), new Vector3(0f, 9f, -20f), 70f);
            Shot(dir, "ball_hoop", new Vector3(3f, 9f, -48f), new Vector3(0f, 13f, -63f), 55f);
            Shot(dir, "ball_low_goal", new Vector3(-11f, 2.2f, -22f), new Vector3(-16f, 3f, -48f), 65f);
            Shot(dir, "ball_blue_end", new Vector3(0f, 3.8f, 22f), new Vector3(0f, 6f, 60f), 75f);
            Shot(dir, "ball_spawn_back", new Vector3(-9f, 4.6f, -55f), new Vector3(2f, 2f, -64f), 70f);
            Shot(dir, "ball_spawn_view", new Vector3(0f, 3.8f, -58f), new Vector3(0f, 6f, 0f), 60f);
            Shot(dir, "ball_press_box", new Vector3(4f, 3f, -15f), new Vector3(25f, 10f, 0f), 75f);
            Shot(dir, "ball_catwalk", new Vector3(26f, 5.8f, -40f), new Vector3(22f, 8f, 0f), 75f);
            Shot(dir, "ball_top", new Vector3(0f, 92f, -0.1f), Vector3.zero, 75f);
            // The city, from where players see it: the field, high above, the sky both ways
            Shot(dir, "city_field", new Vector3(-14f, 1.8f, -42f), new Vector3(8f, 14f, 52f), 75f);
            Shot(dir, "city_sun", new Vector3(-20f, 1.8f, 6f), new Vector3(60f, 48f, 0f), 80f);
            Shot(dir, "city_high", new Vector3(120f, 105f, -150f), new Vector3(0f, 10f, 20f), 65f);
            ok = true;
        }
        catch (System.Exception e) { Debug.LogException(e); }
        NetworkSetup.LeaveGameSceneOpen();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    internal static void Shot(string dir, string name, Vector3 from, Vector3 at, float fov)
    {
        Camera cam = new GameObject("Preview Camera").AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
        cam.fieldOfView = fov;
        cam.clearFlags = CameraClearFlags.Skybox;
        // As the players' cameras: with post-processing
        cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
        RenderTexture rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        foreach (TextMeshPro t in Object.FindObjectsByType<TextMeshPro>(FindObjectsSortMode.None)) t.ForceMeshUpdate();
        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(cam.gameObject);
    }

    // ================================================================== self test (edit mode)
    /// <summary>
    /// Checks the saved map (goals, spawns, no control point, the mode) and the ball's physics and
    /// goal detection in it. Opens the map, then the scene that was open before.
    /// </summary>
    public static bool SelfTest()
    {
        bool ok = true;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            return Check("the Sportsball map exists (Raygun Rush > Build Sportsball Map)", false, ScenePath);

        bool listed = false;
        foreach (EditorBuildSettingsScene b in EditorBuildSettings.scenes) if (b.path == ScenePath && b.enabled) listed = true;
        ok &= Check("the Sportsball map is in the build list", listed, "");
        ok &= Check("the Sportsball map is in the host's map list (3v3)",
            System.Array.IndexOf(GameSession.MapScenes, "Sportsball") >= 0 && GameSession.MapScenes.Length == GameSession.MapTitles.Length &&
            GameSession.SportsballPlayers == 6, "");

        // Opened on its own: another open map's colliders would get in the ball's way
        string previous = SceneManager.GetActiveScene().path;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return Check("Sportsball map checks (needs the open scenes saved or discarded)", false, "cancelled");
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        try
        {
            Sportsball mode = null;
            int points = 0, goals = 0, redSpawns = 0, blueSpawns = 0, kothObjects = 0, pads = 0, kits = 0;
            int lowRed = 0, lowBlue = 0, hoopRed = 0, hoopBlue = 0;
            SportsballGoal redLow = null, blueLow = null, blueHoop = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (mode == null) mode = root.GetComponentInChildren<Sportsball>(true);
                points += root.GetComponentsInChildren<ControlPoint>(true).Length;
                kothObjects += root.GetComponentsInChildren<KingOfTheHill>(true).Length;
                pads += root.GetComponentsInChildren<JumpPad>(true).Length;
                kits += root.GetComponentsInChildren<HealthKit>(true).Length;
                foreach (SpawnPoint sp in root.GetComponentsInChildren<SpawnPoint>(true))
                {
                    if (sp.team == TeamMember.Red) redSpawns++;
                    if (sp.team == TeamMember.Blue) blueSpawns++;
                }
                foreach (SportsballGoal g in root.GetComponentsInChildren<SportsballGoal>(true))
                {
                    goals++;
                    bool red = g.team == TeamMember.Red;
                    if (g.points == 1 && g.shape == SportsballGoal.Shape.Box) { if (red) { lowRed++; redLow = g; } else { lowBlue++; blueLow = g; } }
                    if (g.points == 3 && g.shape == SportsballGoal.Shape.Ring) { if (red) hoopRed++; else { hoopBlue++; blueHoop = g; } }
                }
            }
            ok &= Check("the map has no control point and no King of the Hill", points == 0 && kothObjects == 0, points + " / " + kothObjects);
            ok &= Check("the KOTH arena's pads, kits and team spawns are all there", pads == 8 && kits == 6 && redSpawns == 6 && blueSpawns == 6,
                pads + " pads, " + kits + " kits, " + redSpawns + "/" + blueSpawns + " spawns");
            ok &= Check("each team has a 1-point low goal and a 3-point high hoop", goals == 4 && lowRed == 1 && lowBlue == 1 && hoopRed == 1 && hoopBlue == 1,
                goals + " goals");
            ok &= Check("the Sportsball mode is in the scene, networked, with its ball", mode != null && mode.ball != null &&
                mode.GetComponent<NetworkObject>() != null && NetworkSetup.NetworkId(mode.GetComponent<NetworkObject>()) != 0 &&
                mode.ball.GetComponent<Collider>() == null && mode.scoreToWin == 10, "");
            if (mode == null || redLow == null || blueLow == null || blueHoop == null) return false;

            ok &= Check("the low goal is low and off to the side, the hoop high up",
                redLow.transform.position.y < 0.5f && Mathf.Abs(redLow.transform.position.x) > 10f &&
                blueHoop.transform.position.y > 12f && blueHoop.transform.position.y > redLow.transform.position.y + 10f,
                redLow.transform.position.ToString("F1") + " / " + blueHoop.transform.position.ToString("F1"));
            ok &= Check("each team's goals are on its own half", redLow.transform.position.z < -20f && blueLow.transform.position.z > 20f &&
                blueHoop.transform.position.z > 50f, "");

            Physics.SyncTransforms();
            ok &= SelfTestArena();
            ok &= SelfTestReach(scene, redLow);
            ok &= SelfTestBall(mode, redLow, blueLow, blueHoop);
        }
        finally
        {
            if (!string.IsNullOrEmpty(previous) && previous != scene.path && System.IO.File.Exists(previous))
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }
        return ok;
    }

    /// <summary>No gap behind the spawns, a roof the ball rolls off, and no way over the walls for players.</summary>
    static bool SelfTestArena()
    {
        bool ok = true, floor = true, roofClosed = true, rolls = true, barrier = true;
        string detail = "", rollDetail = "";
        for (int side = 0; side < 2; side++)
        {
            float s = side == 0 ? 1f : -1f;
            for (float x = -11.5f; x <= 11.5f; x += 0.5f)
                for (float z = 0.05f - EndWall; z <= -39.5f - Longer; z += 0.25f)
                {
                    RaycastHit hit;
                    if (!Physics.Raycast(KothMapBuilder.P(x, 5.5f, z, s), Vector3.down, out hit, 20f, ~0, QueryTriggerInteraction.Ignore) || hit.point.y < 1.95f)
                    { floor = false; detail = "hole at " + KothMapBuilder.P(x, 0f, z, s).ToString("F2"); }
                    if (z < -45.1f - Longer && (!Physics.Raycast(KothMapBuilder.P(x, 9.5f, z, s), Vector3.down, out hit, 20f, ~0, QueryTriggerInteraction.Ignore) || hit.point.y < 6.4f))
                        roofClosed = false;
                }

            foreach (float x in new[] { -9f, -2f, 3f, 10f })
            {
                Vector3 p = KothMapBuilder.P(x, 10.5f, -49f - Longer, s), v = Vector3.zero;
                for (int i = 0; i < 600; i++) { float impact; Sportsball.Step(ref p, ref v, 0.02f, 0f, out impact); }
                if (p.y > 3f) { rolls = false; rollDetail = "still at " + p.ToString("F1"); }
            }

            // Players stop at the barrier above each wall; the ball (default raycast layers) doesn't
            Vector3[] dirs = { new Vector3(s, 0f, 0f), new Vector3(0f, 0f, s) };
            foreach (Vector3 d in dirs)
            {
                Vector3 from = new Vector3(5f * s, 25f, 5f * s);
                if (!Physics.Raycast(from, d, 60f, ~0, QueryTriggerInteraction.Ignore)) barrier = false;
                if (Physics.Raycast(from, d, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) barrier = false;
            }
        }
        ok &= Check("no gap in the spawn floors, right up to the end walls", floor, detail);
        ok &= Check("no gap between the spawn roofs and the end walls", roofClosed, "");
        ok &= Check("a ball landing on a spawn roof rolls off it", rolls, rollDetail);
        ok &= Check("players can't leave over the walls, the ball still can", barrier, "");
        return ok;
    }

    /// <summary>The field is too long and too full of tall things to cross in one jump or score across (SportsballReach).</summary>
    static bool SelfTestReach(Scene scene, SportsballGoal redLow)
    {
        bool ok = true;
        SportsballGoal redHoop = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (SportsballGoal g in root.GetComponentsInChildren<SportsballGoal>(true))
                if (g.team == TeamMember.Red && g.points == 3) redHoop = g;
        SportsballReach.Result hoop = SportsballReach.Throws(redHoop, 1f, EndWall - 2f, SideWall, 7f);
        SportsballReach.Result low = SportsballReach.Throws(redLow, 1f, EndWall - 2f, SideWall, 7f);
        ok &= Check("hardly any throw from your own half goes into the hoop", hoop.tried > 1000 && hoop.Share < 0.08f, hoop.through + " of " + hoop.tried);
        ok &= Check("...or into the low goal", low.tried > 1000 && low.Share < 0.05f, low.through + " of " + low.tried);
        SportsballReach.Result near = SportsballReach.Throws(redHoop, 14f - EndWall, -EndWall * 0.5f, SideWall, 7f);
        SportsballReach.Result nearLow = SportsballReach.Throws(redLow, 14f - EndWall, -EndWall * 0.5f, SideWall, 7f);
        ok &= Check("past the gate both goals are open", near.Share > 0.3f && nearLow.Share > 0.08f,
            (near.Share * 100f).ToString("F0") + "% / " + (nearLow.Share * 100f).ToString("F0") + "%");
        SportsballReach.Result fly = SportsballReach.Flights(EndWall * 0.5f, EndWall - 2f, SideWall, 8f);
        ok &= Check("hardly any charge or long jump gets from one end to the other", fly.tried > 1000 && fly.Share < 0.025f, fly.through + " of " + fly.tried);

        bool safe = true;
        string detail = "";
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (JumpPad pad in root.GetComponentsInChildren<JumpPad>(true))
                foreach (float run in new[] { 0f, 9f, 13.5f })
                {
                    float hurt;
                    Vector3 from = pad.transform.position + Vector3.up * 1.25f;
                    Vector3 land = SportsballReach.PadLanding(from, pad.transform.forward * (pad.horizontalVelocity + run) + Vector3.up * pad.verticalVelocity, out hurt);
                    bool good = hurt < 1f && (!pad.name.Contains("catwalk") || run > 0f || land.y > 4.5f) && (!pad.name.Contains("hill") || run > 0f || land.y > 2f);
                    if (!good) { safe = false; detail += pad.name + " +" + run + " lands at " + land.ToString("F1") + ", " + hurt.ToString("F0") + " damage; "; }
                }
        ok &= Check("the jump pads throw you where they should, without hitting anything", safe, detail);
        return ok;
    }

    static bool SelfTestBall(Sportsball mode, SportsballGoal redLow, SportsballGoal blueLow, SportsballGoal blueHoop)
    {
        bool ok = true;
        float dt = 0.02f;

        // Dropped on the open ground: lands, bounces lower each time and comes to rest on the floor
        Vector3 p = new Vector3(-6f, 6f, -41f), v = Vector3.zero;
        int bounces = 0;
        float lastImpact = float.MaxValue;
        bool lower = true;
        for (int i = 0; i < 600; i++)
        {
            float impact;
            Sportsball.Step(ref p, ref v, dt, 0f, out impact);
            if (impact > 1.5f) { bounces++; if (impact > lastImpact + 0.01f) lower = false; lastImpact = impact; }
        }
        ok &= Check("a dropped ball bounces lower each time and comes to rest on the ground", bounces >= 2 && lower &&
            Mathf.Abs(p.y - Sportsball.Radius) < 0.05f && v == Vector3.zero, bounces + " bounces, rest at y " + p.y.ToString("F3"));

        // The kickoff drop: never faster than the drop speed, lands on the hill
        p = mode.dropPoint;
        v = Vector3.zero;
        float fastest = 0f, landAt = -1f;
        for (int i = 0; i < 1000 && landAt < 0f; i++)
        {
            float impact;
            if (Sportsball.Step(ref p, ref v, dt, mode.dropSpeed, out impact)) landAt = i * dt;
            fastest = Mathf.Max(fastest, -v.y);
        }
        ok &= Check("the kickoff ball falls slowly onto the hill (time to run under it)",
            fastest <= mode.dropSpeed + 0.01f && landAt > 3f && Mathf.Abs(p.y - (1.2f + Sportsball.Radius)) < 0.1f,
            "lands after " + landAt.ToString("F1") + " s at " + p.ToString("F2"));

        // Thrown hard at the east wall : bounces back, never passes through
        p = new Vector3(SideWall - 2f, 1.5f, 52f);
        v = new Vector3(40f, 0f, 0f);
        float furthest = p.x;
        bool reversed = false;
        for (int i = 0; i < 25; i++)
        {
            float im;
            Sportsball.Step(ref p, ref v, dt, 0f, out im);
            furthest = Mathf.Max(furthest, p.x);
            if (v.x < -5f) reversed = true;
        }
        ok &= Check("a fast ball bounces off a wall instead of going through", furthest < SideWall - Sportsball.Radius + 0.02f && reversed,
            "furthest x " + furthest.ToString("F2"));

        // Goals: thrown into Red's low goal from the field scores for Blue; one passing by does not
        ok &= Check("a ball rolled into Red's low goal is a goal (for Blue)",
            Rolls(redLow, redLow.transform.TransformPoint(new Vector3(0f, 0.3f, 6f)), redLow.transform.TransformDirection(Vector3.back) * 12f) &&
            redLow.ScoringTeam == TeamMember.Blue, "");
        ok &= Check("a ball passing beside the low goal is not",
            !Rolls(redLow, redLow.transform.TransformPoint(new Vector3(4f, 0.3f, 6f)), redLow.transform.TransformDirection(Vector3.back) * 12f), "");
        ok &= Check("a ball hitting the low goal's roof is not",
            !Rolls(redLow, redLow.transform.TransformPoint(new Vector3(0f, 6f, -0.2f)), new Vector3(0f, -6f, 0f)), "");
        ok &= Check("a ball let go inside the goal (carried in) does not score",
            !Rolls(redLow, redLow.transform.TransformPoint(new Vector3(0f, 1f, 0f)), Vector3.zero), "");

        // A 3-pointer thrown from the field at throw speed, over Blue's spawn roof into the hoop
        Vector3 to = blueHoop.transform.position;
        Vector3 from = new Vector3(0f, 2f, to.z - 31.2f);
        float t = 1.6f;
        Vector3 launch = new Vector3((to.x - from.x) / t, (to.y - from.y + 0.5f * 9.81f * t * t) / t, (to.z - from.z) / t);
        ok &= Check("a thrown ball can reach the high hoop from 31 m (a throw's speed)", launch.magnitude <= mode.throwSpeed,
            launch.magnitude.ToString("F1") + " m/s");
        ok &= Check("...and that throw goes in for 3", Rolls(blueHoop, from, launch) && blueHoop.points == 3, "");
        ok &= Check("a throw at the backboard beside the ring is not a goal",
            !Rolls(blueHoop, from, launch + new Vector3(2.2f / t, 0f, 0f)), "");
        return ok;
    }

    /// <summary>Runs the ball's physics from p with v for 4 s; true if it goes into this goal.</summary>
    static bool Rolls(SportsballGoal goal, Vector3 p, Vector3 v)
    {
        for (int i = 0; i < 200; i++)
        {
            Vector3 from = p;
            float impact;
            Sportsball.Step(ref p, ref v, 0.02f, 0f, out impact);
            if (goal.Crossed(from, p)) return true;
        }
        return false;
    }

    static bool Check(string what, bool pass, string detail)
    {
        string line = "[SelfTest] " + (pass ? "PASS " : "FAIL ") + what + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")");
        if (pass) Debug.Log(line);
        else Debug.LogError(line);
        return pass;
    }
}
#endif
