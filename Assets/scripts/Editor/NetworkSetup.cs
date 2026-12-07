#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Multiplayer wiring, run as part of Raygun Rush > Set Up Prototype Classes:
/// class roster, networked class prefabs, main menu scene, build scene list, and the game scene
/// (spawn points instead of a placed player, networked dummies, bootstrap).
/// </summary>
public static class NetworkSetup
{
    public const string PrefabDir = "Assets/prefabs";
    public const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    public const string GameScenePath = "Assets/Scenes/SampleScene.unity";
    public const string RosterPath = "Assets/Resources/ClassRoster.asset";

    /// <summary>The four prototype classes, in menu order. No others are playable.</summary>
    static readonly string[] Classes = { "Ranger", "Farmer", "Flapper", "Master" };

    struct ClassInfo { public string role; public string blurb; public string kit; public Color accent; }

    // Class card text. Numbers are the prefabs' own (weapon components, ClassStats, FarmerShield, playerMotor):
    // change one there and change it here. Kit format: ClassRoster.Entry.kit.
    static ClassInfo Info(string cls)
    {
        switch (cls)
        {
            case "Ranger":
                return new ClassInfo
                {
                    role = "Rocket-jumping artillery",
                    blurb = "A frontier gunslinger with a rocket on the shoulder. Shell the arena from afar, " +
                            "then ride your own blast up to the high ground.",
                    kit = "PRIMARY|Rocket Launcher|90-damage blast · 4 per clip\n" +
                          "SECONDARY|Ray Burster|3-ray hitscan burst · 22 per ray\n" +
                          "MELEE|Melee|Heavy swing · hits harder at speed\n" +
                          "*|Rocket jump: fire at your feet to fly\n" +
                          "*|Your own blasts hurt you half as much",
                    accent = new Color(1f, 0.47f, 0.25f)
                };
            case "Farmer":
                return new ClassInfo
                {
                    role = "Charging heavy hitter",
                    blurb = "No guns, no problem. Kick the boots into gear, lower the pitchfork " +
                            "and arrive faster than anyone can aim.",
                    kit = "MELEE|Pitchfork|Long reach · deadly at full charge\n" +
                          "ABILITY|Boots|3 s charge at lethal speed · 15 s recharge\n" +
                          "*|Shield: +30 max health, counted above\n" +
                          "*|Head-on wall crashes hurt: glance off them",
                    accent = new Color(0.58f, 0.88f, 0.32f)
                };
            case "Flapper":
                return new ClassInfo
                {
                    role = "Gas, smoke and speed",
                    blurb = "Jazz-age trouble with a cigarette holder. Fill the corridors with poison gas, " +
                            "then light up and leave everyone behind.",
                    kit = "PRIMARY|Gas Grenade|Hold to cook · 100 blast, then a gas column\n" +
                          "SECONDARY|Cigarette|Throw: 45 damage + a speed cloud for your team\n" +
                          "MELEE|Fan|Big knockback · hits harder at speed\n" +
                          "*|Alt-fire smokes it: +15% speed for 10 s\n" +
                          "*|Over-cooked grenades go off in your hand",
                    accent = new Color(0.98f, 0.52f, 0.86f)
                };
            default:
                return new ClassInfo
                {
                    role = "Hit-and-run duelist",
                    blurb = "Light on the feet and hard to pin down. Hop to build speed, blast in point-blank " +
                            "and steal back the health you lose.",
                    kit = "PRIMARY|Double Barrel|11 pellets × 10 · the kick launches you\n" +
                          "SECONDARY|Kunai|30 damage + a lifesteal zone · 2 charges\n" +
                          "MELEE|Palm Strike|Quick strike · hits harder at speed\n" +
                          "*|+8% speed every bunny hop, up to 3×\n" +
                          "*|Takes 30% less damage from impacts",
                    accent = new Color(0.42f, 0.78f, 1f)
                };
        }
    }

    /// <summary>Batch: rewrites only the class roster (names, text, colours), then exits.</summary>
    public static void RosterBatch()
    {
        bool ok = false;
        try
        {
            ok = EnsureRoster();
            AssetDatabase.SaveAssets();
        }
        catch (System.Exception e) { Debug.LogException(e); }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static bool Run()
    {
        bool ok = true;
        ok &= SetupPlayerPrefabs();
        ok &= EnsureRoster();
        ok &= EnsureMenuScene();
        ok &= EnsureBuildScenes();
        ok &= SetupGameScene();
        PlayerSettings.runInBackground = true;   // a host must keep running while its window is in the background
        AssetDatabase.SaveAssets();
        return ok;
    }

    // ================================================================== prefabs
    static bool SetupPlayerPrefabs()
    {
        bool ok = true;
        foreach (string cls in Classes)
        {
            string path = PrefabDir + "/" + cls + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogError("[Raygun Rush] Missing " + path);
                ok = false;
                continue;
            }
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (root.GetComponent<playerMotor>() == null)
                {
                    Debug.LogError("[Raygun Rush] " + path + ": the playerMotor must be on the prefab root to network it.");
                    ok = false;
                    continue;
                }
                GetOrAdd<NetworkObject>(root);
                OwnerNetworkTransform nt = GetOrAdd<OwnerNetworkTransform>(root);
                nt.SyncPositionX = nt.SyncPositionY = nt.SyncPositionZ = true;
                nt.SyncRotAngleX = false;
                nt.SyncRotAngleY = true;
                nt.SyncRotAngleZ = false;
                nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
                nt.InLocalSpace = false;
                nt.Interpolate = true;
                GetOrAdd<NetHealth>(root);
                GetOrAdd<NetPlayer>(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            // Give the prefab its network identity (normally done by the inspector)
            NetworkObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<NetworkObject>();
            RefreshNetworkId(asset);
            EditorUtility.SetDirty(asset);
        }
        AssetDatabase.SaveAssets();
        return ok;
    }

    static void RefreshNetworkId(NetworkObject no)
    {
        MethodInfo m = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (m != null) m.Invoke(no, null);
    }

    public static uint NetworkId(NetworkObject no)
    {
        SerializedObject so = new SerializedObject(no);
        SerializedProperty p = so.FindProperty("GlobalObjectIdHash");
        return p != null ? (uint)p.longValue : 0u;
    }

    // ================================================================== roster
    static bool EnsureRoster()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        ClassRoster roster = AssetDatabase.LoadAssetAtPath<ClassRoster>(RosterPath);
        if (roster == null)
        {
            roster = ScriptableObject.CreateInstance<ClassRoster>();
            AssetDatabase.CreateAsset(roster, RosterPath);
        }

        bool ok = true;
        List<ClassRoster.Entry> list = new List<ClassRoster.Entry>();
        foreach (string cls in Classes)
        {
            ClassInfo info = Info(cls);
            ClassRoster.Entry e = new ClassRoster.Entry
            {
                displayName = cls,
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + cls + ".prefab"),
                stats = AssetDatabase.LoadAssetAtPath<ClassStats>("Assets/ClassStats/" + cls + ".asset"),
                role = info.role,
                blurb = info.blurb,
                kit = info.kit,
                accent = info.accent,
            };
            if (e.prefab == null || e.stats == null)
            {
                Debug.LogError("[Raygun Rush] Class roster: missing prefab or stats for " + cls);
                ok = false;
            }
            list.Add(e);
        }
        roster.classes = list.ToArray();
        EditorUtility.SetDirty(roster);
        return ok;
    }

    // ================================================================== scenes
    static bool EnsureMenuScene()
    {
        bool created = false;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath) == null)
        {
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            created = true;

            GameObject camGo = new GameObject("Menu Camera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = UiFactory.Ink;
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();

            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            new GameObject("Main Menu").AddComponent<MainMenu>();

            if (!EditorSceneManager.SaveScene(s, MenuScenePath))
            {
                Debug.LogError("[Raygun Rush] Could not save " + MenuScenePath);
                return false;
            }
        }
        if (created) Debug.Log("[Raygun Rush] Created " + MenuScenePath);
        return true;
    }

    static bool EnsureBuildScenes()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(MenuScenePath, true),
            new EditorBuildSettingsScene(GameScenePath, true),
        };
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (s.path != MenuScenePath && s.path != GameScenePath) scenes.Add(s);
        EditorBuildSettings.scenes = scenes.ToArray();
        return true;
    }

    static bool SetupGameScene()
    {
        var scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        // 1. Players are spawned by the network now: turn the placed player into the first spawn point
        GameObject spawnRoot = GameObject.Find("Spawn Points");
        List<GameObject> placed = new List<GameObject>();
        foreach (playerMotor pm in Object.FindObjectsByType<playerMotor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            GameObject top = PrefabUtility.GetOutermostPrefabInstanceRoot(pm.gameObject);
            if (top == null) top = pm.transform.root.gameObject;
            if (!placed.Contains(top)) placed.Add(top);
        }

        if (spawnRoot == null)
        {
            Vector3 basePos = new Vector3(1.8845f, -0.03f, -8.2893f);
            Quaternion baseRot = Quaternion.identity;
            if (placed.Count > 0)
            {
                basePos = placed[0].transform.position;
                baseRot = Quaternion.Euler(0f, placed[0].transform.eulerAngles.y, 0f);
            }
            CreateSpawnPoints(basePos, baseRot);
        }

        foreach (GameObject p in placed)
        {
            Debug.Log("[Raygun Rush] Removed the placed player '" + p.name + "' from the game scene (players spawn at the spawn points).");
            Object.DestroyImmediate(p);
        }

        // 2. Everything with health is shared: dummies are owned by the host
        foreach (Health h in Object.FindObjectsByType<Health>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (h.GetComponent<playerMotor>() != null) continue;
            GetOrAdd<NetworkObject>(h.gameObject);
            GetOrAdd<NetHealth>(h.gameObject);
        }

        // 3. Bootstrap (overlay, fallback camera, quick host when Play is pressed in this scene)
        if (Object.FindFirstObjectByType<GameBootstrap>(FindObjectsInactive.Include) == null)
            new GameObject("Game Bootstrap").AddComponent<GameBootstrap>();

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) { Debug.LogError("[Raygun Rush] Could not save " + GameScenePath); return false; }

        // 4. Network identities for the in-scene objects (needs the saved scene in the build list)
        foreach (NetworkObject no in Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            RefreshNetworkId(no);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) { Debug.LogError("[Raygun Rush] Could not save " + GameScenePath); return false; }
        return true;
    }

    /// <summary>Four spawn points around where the player used to stand, all facing the dummies, at least 10 m apart.</summary>
    static void CreateSpawnPoints(Vector3 basePos, Quaternion baseRot)
    {
        GameObject root = new GameObject("Spawn Points");
        Vector3 fwd = baseRot * Vector3.forward;
        Vector3 right = baseRot * Vector3.right;

        // Height of the pivot above the ground under the original player, reused for every point
        float pivotHeight = 1.3f;
        Physics.SyncTransforms();
        float groundY;
        if (GroundBelow(basePos + Vector3.up * 0.5f, out groundY))
            pivotHeight = Mathf.Clamp(basePos.y - groundY, 1.05f, 3f);

        Vector3[] offsets = { Vector3.zero, right * 12f, -right * 12f, -fwd * 12f };
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 p = basePos + offsets[i];
            if (GroundBelow(p + Vector3.up * 20f, out groundY))
                p.y = groundY + pivotHeight;
            GameObject sp = new GameObject("Spawn " + (i + 1));
            sp.transform.SetParent(root.transform, false);
            sp.transform.SetPositionAndRotation(p, baseRot);
            sp.AddComponent<SpawnPoint>();
        }
    }

    /// <summary>Nearest surface straight down that is level geometry (not a player or anything with health).</summary>
    static bool GroundBelow(Vector3 from, out float y)
    {
        y = 0f;
        float best = float.MaxValue;
        foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.GetComponentInParent<Health>() != null || h.collider.GetComponentInParent<playerMotor>() != null) continue;
            if (h.distance < best) { best = h.distance; y = h.point.y; }
        }
        return best < float.MaxValue;
    }

    // ================================================================== self test
    public static bool SelfTest(System.Func<string, bool, string, bool> check)
    {
        bool ok = true;

        ClassRoster roster = AssetDatabase.LoadAssetAtPath<ClassRoster>(RosterPath);
        ok &= check("class roster exists in Resources", roster != null && Resources.Load<ClassRoster>(ClassRoster.ResourcePath) == roster, RosterPath);
        if (roster == null) return false;
        ok &= check("roster has exactly the 4 prototype classes", roster.Count == 4 &&
            roster.IndexOf("Ranger") >= 0 && roster.IndexOf("Farmer") >= 0 && roster.IndexOf("Flapper") >= 0 && roster.IndexOf("Master") >= 0,
            roster.Count + " classes");

        HashSet<uint> ids = new HashSet<uint>();
        foreach (ClassRoster.Entry e in roster.classes)
        {
            GameObject p = e.prefab;
            bool parts = p != null && e.stats != null && p.GetComponent<NetworkObject>() != null && p.GetComponent<NetPlayer>() != null &&
                         p.GetComponent<NetHealth>() != null && p.GetComponent<playerMotor>() != null && p.GetComponentInChildren<RaygunHUD>(true) != null;
            ok &= check(e.displayName + " prefab is networked (NetworkObject, NetPlayer, NetHealth, HUD)", parts, "");
            if (p == null) continue;
            OwnerNetworkTransform nt = p.GetComponent<OwnerNetworkTransform>();
            ok &= check(e.displayName + " movement is sent by its owner (position + yaw only)",
                nt != null && !nt.IsServerAuthoritative() && nt.SyncRotAngleY && !nt.SyncRotAngleX && !nt.SyncScaleX, "");
            uint id = p.GetComponent<NetworkObject>() != null ? NetworkId(p.GetComponent<NetworkObject>()) : 0u;
            ok &= check(e.displayName + " has a unique network id", id != 0 && ids.Add(id), id.ToString());
        }

        EditorBuildSettingsScene[] bs = EditorBuildSettings.scenes;
        ok &= check("build starts at the main menu, then the game scene",
            bs.Length >= 2 && bs[0].path == MenuScenePath && bs[1].path == GameScenePath && bs[0].enabled && bs[1].enabled, "");
        ok &= check("game keeps running in the background (hosts can alt-tab)", PlayerSettings.runInBackground, "");

        var menu = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
        ok &= check("main menu scene has the menu", Object.FindFirstObjectByType<MainMenu>() != null, menu.path);

        var game = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        ok &= check("game scene has no placed player", Object.FindFirstObjectByType<playerMotor>(FindObjectsInactive.Include) == null, "");
        int spawns = Object.FindObjectsByType<SpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        ok &= check("game scene has spawn points", spawns >= 2, spawns.ToString());
        ok &= check("game scene has the bootstrap", Object.FindFirstObjectByType<GameBootstrap>(FindObjectsInactive.Include) != null, "");
        foreach (Health h in Object.FindObjectsByType<Health>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            NetworkObject no = h.GetComponent<NetworkObject>();
            uint id = no != null ? NetworkId(no) : 0u;
            ok &= check("'" + h.name + "' is networked with a unique id", no != null && h.GetComponent<NetHealth>() != null && id != 0 && ids.Add(id), id.ToString());
        }

        // Offline (no network running) every rule allows everything, so single-object tests behave as before
        ok &= check("offline: damage and knockback are applied locally", !NetAuthority.IsNetworked &&
            NetAuthority.ShouldApplyDamage(null, null) && NetAuthority.IsLocallyControlled(null), "");
        return ok;
    }

    // ================================================================== build (for testing)
    [MenuItem("Raygun Rush/Build Windows (development)")]
    static void BuildMenu()
    {
        string dir = EditorUtility.SaveFolderPanel("Build folder", "", "Build");
        if (!string.IsNullOrEmpty(dir)) Build(dir + "/RaygunRush.exe");
    }

    /// <summary>Batch: -executeMethod NetworkSetup.BuildBatch -buildOut path\RaygunRush.exe</summary>
    public static void BuildBatch()
    {
        string outPath = null;
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-buildOut") outPath = args[i + 1];
        bool ok = !string.IsNullOrEmpty(outPath) && Build(outPath);
        LeaveGameSceneOpen();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    /// <summary>
    /// Batch runs end here so the Editor reopens on the game scene next launch, never on an empty
    /// untitled scene (which looks as if the level had been deleted). Never discards a saved scene's changes.
    /// </summary>
    public static void LeaveGameSceneOpen()
    {
        UnityEngine.SceneManagement.Scene s = EditorSceneManager.GetActiveScene();
        if (!string.IsNullOrEmpty(s.path)) return;   // already on a real scene
        if (System.IO.File.Exists(GameScenePath)) EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
    }

    static bool Build(string outPath)
    {
        List<string> scenes = new List<string>();
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
        BuildPlayerOptions o = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = outPath,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.Development,
        };
        var report = UnityEditor.BuildPipeline.BuildPlayer(o);
        bool ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        Debug.Log("[Raygun Rush] Build " + report.summary.result + " -> " + outPath + " (" + report.summary.totalErrors + " errors)");
        return ok;
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        if (c == null) c = go.AddComponent<T>();
        return c;
    }
}
#endif
