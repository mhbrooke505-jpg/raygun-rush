#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Renders the main menu and the in-game overlay to PNGs without entering Play mode
/// (Raygun Rush > Capture Menu Previews, or batch: -executeMethod MenuPreview.CaptureBatch -previewOut dir).
/// The Editor is put back on the scene it had open.
/// </summary>
public static class MenuPreview
{
    [MenuItem("Raygun Rush/Capture Menu Previews")]
    static void CaptureMenu()
    {
        string dir = EditorUtility.SaveFolderPanel("Preview folder", "", "Previews");
        if (!string.IsNullOrEmpty(dir)) CaptureAll(dir);
    }

    public static void CaptureBatch()
    {
        string dir = null;
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-previewOut") dir = args[i + 1];
        bool ok = false;
        try
        {
            Directory.CreateDirectory(dir);
            ok = CaptureAll(dir);
        }
        catch (System.Exception e) { Debug.LogException(e); }
        NetworkSetup.LeaveGameSceneOpen();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool CaptureAll(string dir)
    {
        var previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            foreach (string s in new[] { "home", "host", "join", "host_online", "join_online", "settings", "settings_picture", "settings_sound" })
                CaptureMainMenu(Path.Combine(dir, "menu_" + s + ".png"), s);
            CaptureOverlay(Path.Combine(dir, "pause.png"), "pause");
            CaptureOverlay(Path.Combine(dir, "pause_settings.png"), "pause_settings");
            CaptureOverlay(Path.Combine(dir, "ingame.png"), "scores");
            CaptureOverlay(Path.Combine(dir, "dead.png"), "dead");
            CaptureOverlay(Path.Combine(dir, "combat.png"), "combat");
            return true;
        }
        finally
        {
            bool restored = false;
            foreach (var s in previous)
                if (!string.IsNullOrEmpty(s.path) && File.Exists(s.path)) { restored = true; break; }
            if (restored) EditorSceneManager.RestoreSceneManagerSetup(previous);
            else EditorSceneManager.OpenScene(NetworkSetup.GameScenePath, OpenSceneMode.Single);
        }
    }

    static void CaptureMainMenu(string file, string screen)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Camera cam = NewCamera(Color.black);
        GameObject go = new GameObject("Menu");
        MainMenu m = go.AddComponent<MainMenu>();
        Set(m, "roster", ClassRoster.Load());
        Call(m, "Build");
        m.GetType().GetMethod("PreviewScreen", Any).Invoke(m, new object[] { screen });
        Call(m, "Update");
        Render(cam, file);
    }

    static void CaptureOverlay(string file, string mode)
    {
        bool paused = mode == "pause" || mode == "pause_settings";
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Camera cam = NewCamera(new Color(0.42f, 0.50f, 0.58f, 1f));

        // The player's HUD underneath, like in a game
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkSetup.PrefabDir + "/Ranger.prefab");
        GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        foreach (Camera pc in player.GetComponentsInChildren<Camera>(true)) pc.enabled = false;
        RaygunHUD hud = player.GetComponentInChildren<RaygunHUD>(true);
        Health h = player.GetComponent<Health>();
        h.currentHealth = h.maxHealth * 0.6f;
        player.GetComponent<HeroLoadout>().SwitchToPrimary();
        hud.Bind();
        hud.Refresh(0f, 0.1f);
        hud.cardiograph.Prime();
        hud.speedDial.Snap();
        Canvas hc = hud.GetComponent<Canvas>();
        hc.renderMode = RenderMode.ScreenSpaceCamera;
        hc.worldCamera = cam;
        hc.planeDistance = 2f;

        GameObject go = new GameObject("Game UI");
        GameUI ui = go.AddComponent<GameUI>();
        Call(ui, "Build");
        ui.AddFeed(GameUI.FeedLine("Test Dummy (12 ft)", "Tester", "Rocket Launcher"));
        ui.AddFeed(GameUI.FeedLine("Hoster", "", "Fall"));
        ui.AddFeed(GameUI.FeedLine("Tester", "Hoster", "Pitchfork"));
        Call(ui, "RefreshFeed");
        Get<TextMeshProUGUI>(ui, "infoText").text = "HOSTING  ·  join at 192.168.1.20 port 7777  ·  2/8 players\n<size=85%>ESC menu  ·  TAB scores</size>";
        if (paused)
        {
            ui.SetMenu(true);
            if (mode == "pause_settings") ui.ShowSettings(true);
            NetPlayer.ControlsBlocked = false;
        }
        else if (mode == "combat")
        {
            // A killing blow on screen: marker, numbers and starburst
            GameObject fb = new GameObject("Combat Feedback");
            fb.AddComponent<CombatFeedback>().ShowPreview();
        }
        else if (mode == "dead")
        {
            Get<GameObject>(ui, "noticeBand").SetActive(true);
            Get<TextMeshProUGUI>(ui, "noticeText").text = "ELIMINATED BY HOSTER";
            Get<TextMeshProUGUI>(ui, "subNoticeText").text = "Pitchfork  ·  respawning in 3";
        }
        else
        {
            GameObject sb = Get<GameObject>(ui, "scoreboard");
            sb.SetActive(true);
            Get<TextMeshProUGUI>(ui, "scoreText").text = GameUI.ScoreHeader +
                "<color=" + GameUI.MeColor + ">Hoster <size=70%>(host)</size><pos=44%>Ranger<pos=72%>3<pos=86%>1</color>\n" +
                "Tester<pos=44%>Flapper<pos=72%>1<pos=86%>3\n" +
                "Ace<pos=44%>Master<pos=72%>0<pos=86%>2\n";
        }
        Canvas uc = go.GetComponentInChildren<Canvas>();
        uc.renderMode = RenderMode.ScreenSpaceCamera;
        uc.worldCamera = cam;
        uc.planeDistance = 1f;
        Render(cam, file);
    }

    static Camera NewCamera(Color bg)
    {
        Camera cam = new GameObject("PreviewCam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = bg;
        return cam;
    }

    static void Render(Camera cam, string file)
    {
        foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c.renderMode == RenderMode.ScreenSpaceOverlay) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1f; }
        }
        RenderTexture rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        Canvas.ForceUpdateCanvases();
        foreach (TextMeshProUGUI t in Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None)) t.ForceMeshUpdate();
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(rt);
        Debug.Log("[Raygun Rush] Preview written: " + file);
    }

    const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static void Call(object o, string method) { o.GetType().GetMethod(method, Any).Invoke(o, null); }
    static void Set(object o, string field, object v) { o.GetType().GetField(field, Any).SetValue(o, v); }
    static T Get<T>(object o, string field) { return (T)o.GetType().GetField(field, Any).GetValue(o); }
}
#endif
