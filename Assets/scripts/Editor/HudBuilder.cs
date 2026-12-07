#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Raygun Rush -> Build HUD. Builds Assets/prefabs/UI/RaygunHUD.prefab (procedural LCD / dial graphics,
/// 1920x1080 reference, scales with screen) and installs it in every player prefab, switching off the
/// old debug canvas. Safe to re-run: the prefab is rebuilt in place, existing instances update.
/// </summary>
public static class HudBuilder
{
    public const string HudDir = "Assets/prefabs/UI";
    public const string HudPath = HudDir + "/RaygunHUD.prefab";
    const string PrefabDir = "Assets/prefabs";

    static readonly Color LcdGreen = new Color(0.45f, 1f, 0.62f, 1f);
    static readonly Color Gold = new Color(0.95f, 0.78f, 0.38f, 1f);

    [MenuItem("Raygun Rush/Build HUD")]
    static void BuildMenu() { BuildAndInstall(); }

    public static bool BuildAndInstall()
    {
        bool ok = BuildPrefab();
        if (ok) ok &= InstallInPlayerPrefabs();
        return ok;
    }

    // ================================================================== prefab
    static bool BuildPrefab()
    {
        if (!AssetDatabase.IsValidFolder(HudDir)) AssetDatabase.CreateFolder(PrefabDir, "UI");
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null)
        {
            Debug.LogError("[Raygun Rush] No TextMeshPro default font asset; import TMP Essential Resources first.");
            return false;
        }

        GameObject root = new GameObject("RaygunHUD", typeof(RectTransform));
        try
        {
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            UnityEngine.UI.CanvasScaler scaler = root.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            RaygunHUD hud = root.AddComponent<RaygunHUD>();

            // ---------------- crosshair (centre)
            Crosshair cross = Node<Crosshair>("Crosshair", root.transform, Center, Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 48f));
            cross.color = new Color(1f, 1f, 1f, 0.9f);
            hud.crosshair = cross;

            // ---------------- health (bottom left): one heart-monitor screen; the number rests on the flat line
            const float monitorW = 430f, monitorH = 132f, traceInset = 12f;
            RectTransform health = Group("Health", root.transform, Vector2.zero, Vector2.zero, new Vector2(36f, 30f), new Vector2(monitorW, monitorH));

            LcdPanel main = Node<LcdPanel>("HeartMonitor", health, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(monitorW, monitorH));
            main.showHousing = false;   // no black screen: the trace and digits sit straight over the game
            CardiographTrace ecg = Node<CardiographTrace>("Cardiograph", main.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(ecg.rectTransform, traceInset);
            ecg.color = LcdGreen;
            ecg.drawGrid = false;
            ecg.waveformFraction = 0.58f;
            ecg.baseline = 0.24f;

            // Digits sit on the flat part of the trace: their bottom a few px above the baseline,
            // right-aligned inside the flat section (drawn after the trace, so on top of it)
            float traceW = monitorW - traceInset * 2f, traceH = monitorH - traceInset * 2f;
            float flatX = traceInset + traceW * ecg.waveformFraction;
            float baseY = traceInset + traceH * ecg.baseline;
            float digitsBottom = baseY + 5f;
            float digitsH = monitorH - traceInset - 8f - digitsBottom;
            SevenSegmentDisplay hpDigits = Node<SevenSegmentDisplay>("HealthDigits", main.transform, Vector2.zero, Vector2.zero, Vector2.zero,
                new Vector2(flatX + 10f, digitsBottom), new Vector2(monitorW - traceInset - 8f - (flatX + 10f), digitsH));
            hpDigits.cells = 3;
            hpDigits.alignment = TextAnchor.LowerRight;
            hpDigits.SetText("200");

            hud.cardiograph = ecg;
            hud.healthDigits = hpDigits;
            hud.healthLabel = null;

            // ---------------- speed dial (bottom right, sitting on top of the ammo counter)
            const float ammoW = 360f, ammoH = 136f, ammoMarginX = 36f, ammoMarginY = 30f;
            const float dialSize = 210f;
            RectTransform speed = Group("Speed", root.transform, new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-ammoMarginX - ammoW * 0.5f, ammoMarginY + ammoH + 2f), new Vector2(dialSize, dialSize));
            NeedleDial dial = Node<NeedleDial>("SpeedDial", speed, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(dial.rectTransform, 0f);
            dial.showHousing = false;
            dial.needleColor = new Color(1f, 0.95f, 0.86f, 1f);
            LcdPanel readout = Node<LcdPanel>("SpeedReadout", speed, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(90f, 40f));
            readout.showHousing = false;
            readout.bezel = 5f;
            readout.cornerRadius = 7f;
            SevenSegmentDisplay spDigits = Node<SevenSegmentDisplay>("SpeedDigits", readout.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(spDigits.rectTransform, 8f, 7f);
            spDigits.cells = 3;
            spDigits.alignment = TextAnchor.MiddleCenter;
            spDigits.SetText("0.0");
            TextMeshProUGUI units = Label("Units", speed, font, "m/s", 13f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
                Vector2.zero, new Vector2(70f, 18f), Gold);
            Anchor(units.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f));
            TextMeshProUGUI buff = Label("SpeedBuff", speed, font, "", 16f, FontStyles.Bold, TextAlignmentOptions.Left,
                Vector2.zero, new Vector2(60f, 22f), LcdGreen);
            Anchor(buff.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(50f, 34f));

            hud.speedDial = dial;
            hud.speedDigits = spDigits;
            hud.speedBuffText = buff;

            // ---------------- ammo (bottom right)
            RectTransform ammo = Group("Ammo", root.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-ammoMarginX, ammoMarginY), new Vector2(ammoW, ammoH));
            LcdPanel ammoPanel = Node<LcdPanel>("AmmoPanel", ammo, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(ammoPanel.rectTransform, 0f);
            ammoPanel.showHousing = false;
            TextMeshProUGUI wName = Label("WeaponName", ammoPanel.transform, font, "WEAPON", 19f, FontStyles.Bold, TextAlignmentOptions.TopLeft,
                Vector2.zero, new Vector2(200f, 26f), LcdGreen);
            wName.characterSpacing = 4f;
            Anchor(wName.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -18f));
            TextMeshProUGUI status = Label("AmmoStatus", ammoPanel.transform, font, "", 17f, FontStyles.Bold, TextAlignmentOptions.TopRight,
                Vector2.zero, new Vector2(150f, 26f), LcdGreen);
            Anchor(status.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -18f));
            SevenSegmentDisplay ammoDigits = Node<SevenSegmentDisplay>("AmmoDigits", ammoPanel.transform, Vector2.zero, Vector2.zero, Vector2.zero,
                new Vector2(22f, 20f), new Vector2(190f, 72f));
            ammoDigits.cells = 2;   // clips are single digit today; a 2-digit count still fits
            ammoDigits.alignment = TextAnchor.MiddleRight;
            ammoDigits.SetText("4");
            TextMeshProUGUI slash = Label("Slash", ammoPanel.transform, font, "/", 44f, FontStyles.Italic, TextAlignmentOptions.Center,
                new Vector2(216f, 20f), new Vector2(28f, 48f), LcdGreen);
            SevenSegmentDisplay ammoMax = Node<SevenSegmentDisplay>("AmmoMax", ammoPanel.transform, Vector2.zero, Vector2.zero, Vector2.zero,
                new Vector2(246f, 22f), new Vector2(92f, 36f));
            ammoMax.cells = 1;      // no ghost padding after the clip size (it would read as extra digits)
            ammoMax.alignment = TextAnchor.MiddleLeft;
            ammoMax.SetText("4");

            hud.ammoDigits = ammoDigits;
            hud.ammoMaxDigits = ammoMax;
            hud.ammoSlash = slash;
            hud.weaponNameText = wName;
            hud.ammoStatusText = status;

            PrefabUtility.SaveAsPrefabAsset(root, HudPath);
            Debug.Log("[Raygun Rush] Built " + HudPath);
            return true;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ================================================================== install
    static bool InstallInPlayerPrefabs()
    {
        GameObject hudAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
        if (hudAsset == null) { Debug.LogError("[Raygun Rush] HUD prefab missing."); return false; }
        bool ok = true;

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.StartsWith(HudDir)) continue;
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponentInChildren<playerMotor>(true) == null) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                playerMotor motor = root.GetComponentInChildren<playerMotor>(true);
                GameObject body = motor.gameObject;

                RaygunHUD hud = body.GetComponentInChildren<RaygunHUD>(true);
                if (hud == null)
                {
                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(hudAsset, body.transform);
                    inst.name = "RaygunHUD";
                    hud = inst.GetComponent<RaygunHUD>();
                }
                if (hud == null) { Debug.LogError("[Raygun Rush] Could not add HUD to " + path); ok = false; continue; }
                hud.gameObject.SetActive(true);

                // Switch off the old debug canvas (speed text / health text); kept, not deleted
                foreach (Canvas c in body.GetComponentsInChildren<Canvas>(true))
                    if (!c.transform.IsChildOf(hud.transform)) c.gameObject.SetActive(false);

                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[Raygun Rush] HUD installed in " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        return ok;
    }

    // ================================================================== preview capture
    /// <summary>Batch entry: renders the HUD at two states to PNGs (path from -hudOut argument).</summary>
    public static void CapturePreviewBatch()
    {
        string dir = null;
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-hudOut") dir = args[i + 1];
        bool ok = false;
        try
        {
            if (string.IsNullOrEmpty(dir)) throw new System.Exception("missing -hudOut <dir>");
            Directory.CreateDirectory(dir);
            ok = CaptureAll(dir);
        }
        catch (System.Exception e) { Debug.LogException(e); }
        NetworkSetup.LeaveGameSceneOpen();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    const string MainScene = "Assets/Scenes/SampleScene.unity";

    /// <summary>
    /// Renders previews in a throwaway scene, then puts the Editor back on the scene(s) it had open
    /// (otherwise the project would reopen on an empty Untitled scene).
    /// </summary>
    public static bool CaptureAll(string dir)
    {
        var previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            return Capture(Path.Combine(dir, "hud_healthy.png"), "Ranger", 1.0f, 0.35f, false)
                 & Capture(Path.Combine(dir, "hud_critical.png"), "Flapper", 0.12f, 1.04f, true);
        }
        finally
        {
            bool restored = false;
            if (previous != null && previous.Length > 0)
            {
                foreach (var s in previous)
                    if (!string.IsNullOrEmpty(s.path) && File.Exists(s.path)) { restored = true; break; }
                if (restored) EditorSceneManager.RestoreSceneManagerSetup(previous);
            }
            if (!restored) EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            Debug.Log("[Raygun Rush] Editor scene restored to " + EditorSceneManager.GetActiveScene().path);
        }
    }

    static bool Capture(string file, string className, float health01, float speedOverFatal, bool useLastAmmo)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject camGo = new GameObject("PreviewCam");
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.42f, 0.50f, 0.58f, 1f);
        RenderTexture rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + className + ".prefab");
        GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        foreach (Camera pc in player.GetComponentsInChildren<Camera>(true)) pc.enabled = false;

        playerMotor motor = player.GetComponentInChildren<playerMotor>(true);
        Health health = motor.GetComponent<Health>();
        HeroLoadout loadout = motor.GetComponent<HeroLoadout>();
        RaygunHUD hud = player.GetComponentInChildren<RaygunHUD>(true);
        if (hud == null) { Debug.LogError("[Raygun Rush] Preview: no HUD on " + className); return false; }

        BasePlayer bp = motor.GetComponent<BasePlayer>();
        if (bp != null && bp.stats != null) { health.maxHealth = bp.stats.maxHealth; motor.mass = bp.stats.mass; }
        health.currentHealth = health.maxHealth * health01;
        motor.playerVelocity = new Vector3(motor.FatalSpeed * speedOverFatal, 0f, 0f);
        loadout.SwitchToPrimary();
        if (useLastAmmo)
        {
            Weapon w = loadout.GetCurrentWeapon();
            // Spend all but one round so the low-ammo colours show
            for (int i = 0; i < w.clipSize - 1; i++) { typeof(Weapon).GetMethod("RegisterShot",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(w, new object[] { 1 }); }
        }

        Canvas canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;

        hud.Bind();
        hud.Refresh(0f, 0.1f);
        hud.cardiograph.Prime();
        hud.speedDial.Snap();

        Canvas.ForceUpdateCanvases();
        foreach (TextMeshProUGUI t in hud.GetComponentsInChildren<TextMeshProUGUI>(true)) t.ForceMeshUpdate();
        Canvas.ForceUpdateCanvases();

        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Debug.Log("[Raygun Rush] HUD preview written: " + file);

        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(rt);
        return true;
    }

    // ================================================================== helpers
    static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

    static RectTransform Group(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static T Node<T>(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        where T : Component
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go.AddComponent<T>();
    }

    static void Stretch(RectTransform rt, float inset)
    {
        Stretch(rt, inset, inset);
    }

    static void Stretch(RectTransform rt, float insetX, float insetY)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(insetX, insetY);
        rt.offsetMax = new Vector2(-insetX, -insetY);
    }

    static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
    }

    static TextMeshProUGUI Label(string name, Transform parent, TMP_FontAsset font, string text, float size, FontStyles style,
        TextAlignmentOptions align, Vector2 pos, Vector2 rectSize, Color color)
    {
        TextMeshProUGUI t = Node<TextMeshProUGUI>(name, parent, Vector2.zero, Vector2.zero, Vector2.zero, pos, rectSize);
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }
}
#endif
