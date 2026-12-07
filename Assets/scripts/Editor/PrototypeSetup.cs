#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Raygun Rush -> Set Up Prototype Classes.
/// Wires the four prototype classes (Farmer, Ranger, Master, Flapper) onto their prefabs with
/// every value set explicitly, adds test dummies to SampleScene and reports missing scripts.
/// Safe to run more than once: existing components are reused and re-tuned, never duplicated.
/// Note: re-running resets the tuned weapon numbers below to these defaults.
/// </summary>
public static class PrototypeSetup
{
    const string PrefabDir = "Assets/prefabs";
    const string StatsDir = "Assets/ClassStats";
    const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Raygun Rush/Set Up Prototype Classes")]
    public static void Run()
    {
        bool ok = true;
        ok &= SetupFarmer();
        ok &= SetupRanger();
        ok &= SetupFromFarmerTemplate("Master", ConfigureMaster);
        ok &= SetupFromFarmerTemplate("Flapper", ConfigureFlapper);
        ok &= SetupRocket();
        ok &= ApplyBaseSpeedToAllPlayerPrefabs();
        ok &= HudBuilder.BuildAndInstall();
        AssetDatabase.SaveAssets();
        ok &= SetupScene();
        ok &= NetworkSetup.Run();
        ok &= ReportMissingScripts();

        if (ok) Debug.Log("[Raygun Rush] Prototype setup finished with no problems.");
        else Debug.LogError("[Raygun Rush] Prototype setup finished WITH PROBLEMS - see errors above.");
    }

    /// <summary>Batch-mode entry point: exits with code 1 if anything went wrong.</summary>
    public static void RunBatch()
    {
        bool failed = false;
        Application.LogCallback watch = (msg, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception) failed = true;
        };
        Application.logMessageReceived += watch;
        try
        {
            Run();
            SelfTest();
        }
        catch (System.Exception e) { Debug.LogException(e); failed = true; }
        Application.logMessageReceived -= watch;
        NetworkSetup.LeaveGameSceneOpen();
        EditorApplication.Exit(failed ? 1 : 0);
    }

    // ================================================================== classes
    static bool SetupFarmer()
    {
        return EditPrefab(PrefabDir + "/Farmer.prefab", "Farmer", (body, ctx) =>
        {
            // Replace the plain BasicMelee with the Pitchfork (keeps the same model)
            BasicMelee oldMelee = null;
            foreach (BasicMelee m in body.GetComponents<BasicMelee>())
                if (m.GetType() == typeof(BasicMelee)) oldMelee = m;

            Pitchfork fork = GetOrAdd<Pitchfork>(body);
            if (oldMelee != null)
            {
                if (fork.firePoint == null) fork.firePoint = oldMelee.firePoint;
                Object.DestroyImmediate(oldMelee, true);
            }
            ConfigureMelee(fork, ctx, "Pitchfork", 70f, 1.3f, 8f, 2.2f, new Vector3(1.2f, 1.2f, 3.6f));
            ctx.loadout.meleeWeapon = fork;

            FarmerBoots boots = GetOrAdd<FarmerBoots>(body);
            boots.activationKey = UnityEngine.InputSystem.Key.LeftShift;
            boots.duration = 3f;
            boots.cooldown = 15f;
            boots.lookSensitivityScale = 0.1f;
            boots.lockTime = 0.6f;
            boots.turnRate = 150f;
            boots.wallStopFraction = 0.6f;
            boots.wallImpactScale = 0.4f;   // 120 dmg head-on at charge speed (survivable)

            FarmerShield shield = GetOrAdd<FarmerShield>(body);
            shield.mode = ShieldMode.HealthBoost;
            shield.healthBonus = 30f;
            shield.blastBarrierResistance = 0.4f;

            RemoveAll<Dash>(body);
        });
    }

    static bool SetupRanger()
    {
        return EditPrefab(PrefabDir + "/Ranger.prefab", "Ranger", (body, ctx) =>
        {
            RocketLauncher rl = body.GetComponent<RocketLauncher>();
            if (rl == null)
            {
                Debug.LogError("[Raygun Rush] Ranger.prefab has no RocketLauncher.");
                ctx.failed = true;
                return;
            }
            SetWeaponBasics(rl, ctx, "Rocket Launcher", 90f, 1.2f, 4, 2.2f);
            rl.Player = body;
            rl.fireForce = 10f;
            if (rl.rocketPrefab == null)
            {
                rl.rocketPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Rocket Projectile.prefab");
                if (rl.rocketPrefab == null) { Debug.LogError("[Raygun Rush] Rocket Projectile.prefab not found."); ctx.failed = true; }
            }
            ctx.loadout.primaryWeapon = rl;

            RayBurster rb = GetOrAdd<RayBurster>(body);
            SetWeaponBasics(rb, ctx, "Ray Burster", 22f, 1.6f, 6, 2f);
            GameObject held = InView(ctx, FxBuilder.HeldRayBursterPath);
            ctx.loadout.secondaryWeaponModel = held;
            rb.firePoint = held != null ? held.GetComponent<HeldRayBurster>().muzzle : null;
            rb.maxRange = 120f;
            rb.pellets = 1;
            rb.spreadAngle = 0f;
            rb.hitLayers = ~0;
            rb.showTracer = true;
            rb.tracerColor = new Color(0.4f, 1f, 0.6f);
            rb.burstCount = 3;
            rb.burstInterval = 0.07f;
            ctx.loadout.secondaryWeapon = rb;

            BasicMelee melee = ctx.loadout.meleeWeapon as BasicMelee;
            if (melee == null) melee = body.GetComponent<BasicMelee>();
            if (melee != null)
            {
                ConfigureMelee(melee, ctx, "Melee", 75f, 0.5f, 10f, 1f, new Vector3(1.5f, 1.5f, 2f));
                ctx.loadout.meleeWeapon = melee;
            }

            RemoveAll<Dash>(body);
        });
    }

    static void ConfigureMaster(GameObject body, Ctx ctx)
    {
        DoubleBarrelShotgun sg = GetOrAdd<DoubleBarrelShotgun>(body);
        SetWeaponBasics(sg, ctx, "Double Barrel", 10f, 2f, 2, 2.2f);
        sg.pellets = 11;
        sg.spreadAngle = 4.5f;
        sg.maxRange = 60f;
        sg.hitLayers = ~0;
        sg.recoilSpeed = 14f;
        ctx.loadout.primaryWeapon = sg;

        KunaiThrower k = GetOrAdd<KunaiThrower>(body);
        SetWeaponBasics(k, ctx, "Kunai", 30f, 2.5f, 0, 0f);
        k.kunaiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FxBuilder.KunaiPath);
        if (k.kunaiPrefab == null) { Debug.LogError("[Raygun Rush] " + FxBuilder.KunaiPath + " not found: run Raygun Rush > Build Weapon Effects."); ctx.failed = true; }
        k.maxKunai = 2;
        k.cooldown = 15f;
        k.throwSpeed = 20f;
        k.throwUpBias = 0.25f;
        k.projectileGravity = 25f;
        k.zoneRadius = GameConstants.Ft(1.5f);
        k.zoneDuration = 10f;
        k.lifestealFraction = 0.2f;
        ctx.loadout.secondaryWeapon = k;

        BasicMelee palm = GetOrAddExact<BasicMelee>(body);
        ConfigureMelee(palm, ctx, "Palm Strike", 35f, 2f, 12f, 1f, new Vector3(1.2f, 1.2f, 1.6f));
        ctx.loadout.meleeWeapon = palm;
    }

    static void ConfigureFlapper(GameObject body, Ctx ctx)
    {
        GasGrenadeLauncher g = GetOrAdd<GasGrenadeLauncher>(body);
        SetWeaponBasics(g, ctx, "Gas Grenade", 100f, 1.5f, 4, 3.5f);
        g.grenadePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FxBuilder.GrenadePath);
        if (g.grenadePrefab == null) { Debug.LogError("[Raygun Rush] " + FxBuilder.GrenadePath + " not found: run Raygun Rush > Build Weapon Effects."); ctx.failed = true; }
        g.fuseTime = 3f;
        g.throwSpeed = 16f;
        g.throwUpBias = 0.2f;
        g.blastRadius = GameConstants.Ft(8f);
        g.edgeDamageFraction = 0.3f;
        g.selfDamageMultiplier = 0.5f;
        g.overcookSelfDamageMultiplier = 0.2f;
        g.knockback = 12f;
        g.cloudRadius = GameConstants.Ft(5f);
        g.cloudMaxHeight = GasCloud.DefaultMaxColumnHeight;
        g.cloudDuration = 6f;
        g.cloudDamagePerSecond = 15f;
        ctx.loadout.primaryWeapon = g;
        ctx.loadout.primaryWeaponModel = InView(ctx, FxBuilder.HeldGrenadePath);

        CigaretteWeapon c = GetOrAdd<CigaretteWeapon>(body);
        SetWeaponBasics(c, ctx, "Cigarette", 45f, 0f, 0, 0f);
        c.canAltFire = true;
        c.cigarettePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FxBuilder.CigarettePath);
        if (c.cigarettePrefab == null) { Debug.LogError("[Raygun Rush] " + FxBuilder.CigarettePath + " not found: run Raygun Rush > Build Weapon Effects."); ctx.failed = true; }
        c.cooldown = 20f;
        c.cooldownOnEnemyHit = 15f;
        c.throwSpeed = 38f;
        c.explosionRadius = GameConstants.Ft(6f);
        c.speedBonus = 0.15f;
        c.buffDuration = 10f;
        c.buffBhopGain = 0.05f;
        c.cloudRadius = GameConstants.Ft(7f);
        c.cloudDuration = 8f;
        GameObject smoked = InView(ctx, FxBuilder.SmokedPath);
        c.smoked = smoked != null ? smoked.GetComponent<SmokedCigarette>() : null;
        ctx.loadout.secondaryWeapon = c;

        BasicMelee fan = GetOrAddExact<BasicMelee>(body);
        ConfigureMelee(fan, ctx, "Fan", 30f, 2f, 14f, 1.2f, new Vector3(2f, 1.5f, 1.8f));
        ctx.loadout.meleeWeapon = fan;
    }

    /// <summary>The prefab at this path as a child of the player's camera (added once).</summary>
    static GameObject InView(Ctx ctx, string path)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null || ctx.cam == null)
        {
            Debug.LogError("[Raygun Rush] " + (asset == null ? path + " not found: run Raygun Rush > Build Weapon Effects." : "No camera for " + path));
            ctx.failed = true;
            return null;
        }
        Transform there = ctx.cam.transform.Find(asset.name);
        return there != null ? there.gameObject : (GameObject)PrefabUtility.InstantiatePrefab(asset, ctx.cam.transform);
    }

    /// <summary>Creates prefabs/{name}.prefab as a copy of Farmer.prefab (stripped of the Farmer kit) if it does not exist, then configures it.</summary>
    static bool SetupFromFarmerTemplate(string className, System.Action<GameObject, Ctx> configure)
    {
        string path = PrefabDir + "/" + className + ".prefab";
        bool created = false;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            if (!AssetDatabase.CopyAsset(PrefabDir + "/Farmer.prefab", path))
            {
                Debug.LogError("[Raygun Rush] Could not copy Farmer.prefab to " + path);
                return false;
            }
            created = true;
        }

        return EditPrefab(path, className, (body, ctx) =>
        {
            if (created)
            {
                // Strip every Farmer-specific piece; the class kit is added by configure()
                foreach (Weapon w in body.GetComponents<Weapon>()) Object.DestroyImmediate(w, true);
                RemoveAll<FarmerBoots>(body);
                RemoveAll<FarmerShield>(body);
                RemoveAll<Dash>(body);
                ctx.loadout.primaryWeapon = null;
                ctx.loadout.secondaryWeapon = null;
                ctx.loadout.meleeWeapon = null;
                body.name = className;
            }
            configure(body, ctx);
        });
    }

    // ================================================================== rocket
    static bool SetupRocket()
    {
        string path = PrefabDir + "/Rocket Projectile.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            RocketProjectile rp = root.GetComponent<RocketProjectile>();
            if (rp == null) { Debug.LogError("[Raygun Rush] Rocket Projectile has no RocketProjectile."); return false; }
            rp.explosionRadius = GameConstants.Ft(4f);
            rp.Damage = 90f;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            return true;
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ================================================================== speed
    /// <summary>Every player prefab walks at GameConstants.BaseMoveSpeed (fatal speed is derived from it).</summary>
    static bool ApplyBaseSpeedToAllPlayerPrefabs()
    {
        bool ok = true;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponentInChildren<playerMotor>(true) == null) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (CountMissing(root) > 0)
                {
                    Debug.LogError("[Raygun Rush] " + path + " has missing scripts; base speed not applied.");
                    ok = false;
                    continue;
                }
                foreach (playerMotor m in root.GetComponentsInChildren<playerMotor>(true))
                    m.speed = GameConstants.BaseMoveSpeed;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        return ok;
    }

    // ================================================================== self test
    [MenuItem("Raygun Rush/Run Self Test")]
    static void SelfTestMenu() { SelfTest(); }

    public static bool SelfTest()
    {
        bool ok = true;

        // 1. Speed / fatal speed proportion and the impact curve
        float fatalMedium = MomentumUtil.FatalSpeed(GameConstants.MassMedium);
        ok &= Check("fatal speed (medium) = 2.5 x base", Mathf.Approximately(fatalMedium, GameConstants.BaseMoveSpeed * 2.5f),
            fatalMedium.ToString("F1") + " m/s");
        float safe = MomentumUtil.ImpactDamage(GameConstants.MassMedium, fatalMedium * 0.59f);
        float mid = MomentumUtil.ImpactDamage(GameConstants.MassMedium, fatalMedium * 0.8f);
        float full = MomentumUtil.ImpactDamage(GameConstants.MassMedium, fatalMedium);
        ok &= Check("impact below 60% of fatal is harmless", safe == 0f, safe.ToString("F1"));
        ok &= Check("impact at 80% of fatal is moderate", mid > 50f && mid < 100f, mid.ToString("F1"));
        ok &= Check("impact at fatal speed is lethal", Mathf.Approximately(full, GameConstants.FatalDamage), full.ToString("F1"));

        // 2. Flapper cigarette (smoke) raises her speed, through the same path the input uses
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Flapper.prefab");
        if (prefab == null) return Check("Flapper.prefab exists", false, "");
        GameObject inst = Object.Instantiate(prefab);
        try
        {
            playerMotor m = inst.GetComponentInChildren<playerMotor>(true);
            HeroLoadout lo = m.GetComponent<HeroLoadout>();
            CigaretteWeapon cig = m.GetComponent<CigaretteWeapon>();
            ok &= Check("Flapper secondary is the Cigarette", lo.secondaryWeapon == cig, lo.secondaryWeapon != null ? lo.secondaryWeapon.weaponName : "none");
            ok &= Check("Cigarette can alt-fire (right click)", cig != null && cig.canAltFire, "");

            float before = m.EffectiveSpeed;
            lo.SwitchToSecondary();
            lo.altFireCurrentWeapon();
            float after = m.EffectiveSpeed;
            ok &= Check("smoking raises Flapper speed by 15%", Mathf.Abs(after - before * 1.15f) < 0.01f,
                before.ToString("F2") + " -> " + after.ToString("F2") + " m/s");
        }
        finally { Object.DestroyImmediate(inst); }

        // 3. Master hop gain is the lowered value
        ClassStats master = AssetDatabase.LoadAssetAtPath<ClassStats>(StatsDir + "/Master.asset");
        ok &= Check("Master gains 8% per hop", master != null && Mathf.Approximately(master.bhopGainPerHop, 0.08f),
            master != null ? master.bhopGainPerHop.ToString("F2") : "missing");

        // 4. An overcooked gas grenade (blast at the muzzle) knocks the Flapper back and up and hurts her
        inst = Object.Instantiate(prefab, new Vector3(500f, 500f, 500f), Quaternion.identity);
        try
        {
            Physics.SyncTransforms();
            playerMotor m = inst.GetComponentInChildren<playerMotor>(true);
            Health h = m.GetComponent<Health>();
            GasGrenadeLauncher g = m.GetComponent<GasGrenadeLauncher>();
            h.currentHealth = h.maxHealth;
            Transform aim = m.cameraTransform != null ? m.cameraTransform : m.transform;
            Vector3 muzzle = g.OvercookPosition();

            DamageUtil.Explode(muzzle, g.blastRadius, g.damage, m.gameObject, g.edgeDamageFraction,
                g.overcookSelfDamageMultiplier, g.knockback, source: "Self test overcook");

            Vector3 v = m.playerVelocity;
            Vector3 back = -aim.forward; back.y = 0f; back.Normalize();
            ok &= Check("overcook knocks the thrower mostly backward (not down)",
                Vector3.Dot(v, back) > g.knockback * 0.5f && Mathf.Abs(v.y) < Vector3.Dot(v, back), v.ToString("F1"));
            ok &= Check("overcook knockback is strong", v.magnitude > g.knockback * 0.5f, v.magnitude.ToString("F1") + " m/s");
            float self = h.maxHealth - h.currentHealth;
            ok &= Check("overcook hurts the thrower, but at most a fifth of the blast", self > 0f && self <= g.damage * 0.2f + 0.01f,
                self.ToString("F1") + " damage");
            ok &= Check("a thrown grenade is unchanged (100 damage, half to yourself)", g.damage == 100f && g.selfDamageMultiplier == 0.5f, "");
            ok &= Check("grenade blast radius is 8 ft", Mathf.Approximately(g.blastRadius, GameConstants.Ft(8f)), g.blastRadius.ToString("F2") + " m");
        }
        finally { Object.DestroyImmediate(inst); }

        // 5. Gas column: rises until terrain, capped in open sky, cylinder-shaped hit test
        Vector3 spot = new Vector3(700f, 700f, 700f);
        GameObject ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ceiling.transform.position = spot + Vector3.up * 6.5f;           // underside at +6 m
        ceiling.transform.localScale = new Vector3(10f, 1f, 10f);
        try
        {
            Physics.SyncTransforms();
            float r = GameConstants.Ft(5f);
            float underCeiling = GasCloud.MeasureColumnHeight(spot, GasCloud.DefaultMaxColumnHeight);
            ok &= Check("gas column stops at the ceiling", Mathf.Abs(underCeiling - (6f + GasCloud.ColumnBaseDrop)) < 0.05f,
                underCeiling.ToString("F2") + " m");
            float openSky = GasCloud.MeasureColumnHeight(spot + new Vector3(50f, 0f, 0f), GasCloud.DefaultMaxColumnHeight);
            ok &= Check("gas column is capped under open sky", Mathf.Abs(openSky - (GasCloud.DefaultMaxColumnHeight + GasCloud.ColumnBaseDrop)) < 0.05f,
                openSky.ToString("F2") + " m");

            Vector3 basePoint = spot - Vector3.up * GasCloud.ColumnBaseDrop;
            Vector3 playerSize = new Vector3(1f, 2f, 1f);
            ok &= Check("player 4 m up inside the column is gassed",
                GasCloud.BoundsInColumn(new Bounds(spot + Vector3.up * 4f, playerSize), basePoint, r, underCeiling), "");
            ok &= Check("player standing at the edge is gassed",
                GasCloud.BoundsInColumn(new Bounds(spot + new Vector3(r + 0.4f, 1f, 0f), playerSize), basePoint, r, underCeiling), "");
            ok &= Check("player outside the radius is not gassed",
                !GasCloud.BoundsInColumn(new Bounds(spot + new Vector3(r + 0.6f, 1f, 0f), playerSize), basePoint, r, underCeiling), "");
            ok &= Check("player diagonally outside the circle (box corner) is not gassed",
                !GasCloud.BoundsInColumn(new Bounds(spot + new Vector3(r + 0.3f, 1f, r + 0.3f), playerSize), basePoint, r, underCeiling), "");
            ok &= Check("player above the ceiling is not gassed",
                !GasCloud.BoundsInColumn(new Bounds(spot + Vector3.up * 8f, playerSize), basePoint, r, underCeiling), "");
        }
        finally { Object.DestroyImmediate(ceiling); }

        // 6. Pitchfork reach
        GameObject farmer = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Farmer.prefab");
        Pitchfork fork = farmer != null ? farmer.GetComponentInChildren<Pitchfork>(true) : null;
        float reach = fork != null ? fork.hurtboxDistance + fork.hurtboxSize.z * 0.5f : 0f;
        ok &= Check("Pitchfork reaches 4 m", Mathf.Approximately(reach, 4f), reach.ToString("F2") + " m");

        // 7. HUD installed on every player prefab (classes and the generic player), old debug canvas off
        int playerPrefabs = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.StartsWith(HudBuilder.HudDir)) continue;
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (p == null || p.GetComponentInChildren<playerMotor>(true) == null) continue;
            playerPrefabs++;
            ok &= Check(System.IO.Path.GetFileNameWithoutExtension(path) + " prefab has the HUD and no old canvas", HasHudOnly(p), "");
        }
        ok &= Check("all 5 player prefabs checked (player, Farmer, Ranger, Master, Flapper)", playerPrefabs == 5, playerPrefabs.ToString());

        // 7b. The scene's players show it too
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        int scenePlayers = 0;
        foreach (playerMotor pm in Object.FindObjectsByType<playerMotor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            scenePlayers++;
            ok &= Check("scene player '" + pm.name + "' has the HUD and no old canvas", HasHudOnly(pm.gameObject), "");
        }
        int sceneObjects = scene.GetRootGameObjects().Length;
        ok &= Check("scene still has its level (floor, walls, light, dummies...)", sceneObjects >= 9, sceneObjects + " root objects");

        // 7c. Multiplayer wiring (players are spawned by the network, so the scene has none placed)
        ok &= NetworkSetup.SelfTest(Check);

        // 8. Heart monitor gets more erratic as health drops
        float cvFull = CardiographTrace.MeasureIrregularity(1f, 90f, 7);
        float cvHigh = CardiographTrace.MeasureIrregularity(0.75f, 90f, 7);
        float cvHalf = CardiographTrace.MeasureIrregularity(0.5f, 90f, 7);
        float cvLow = CardiographTrace.MeasureIrregularity(0.12f, 90f, 7);
        ok &= Check("heart rhythm gets more irregular as health drops",
            cvFull < cvHigh && cvHigh < cvHalf && cvHalf < cvLow && cvHigh > cvFull * 2f && cvLow > cvFull * 6f,
            "variation 100%: " + cvFull.ToString("F3") + ", 75%: " + cvHigh.ToString("F3") + ", 50%: " + cvHalf.ToString("F3") +
            ", 12%: " + cvLow.ToString("F3"));

        // 8b. HUD layout: health number rests on the flat line, no label; dial is bare and sits above the ammo panel
        GameObject hudAsset8 = AssetDatabase.LoadAssetAtPath<GameObject>(HudBuilder.HudPath);
        RaygunHUD hud8 = hudAsset8 != null ? hudAsset8.GetComponent<RaygunHUD>() : null;
        if (hud8 != null)
        {
            ok &= Check("health has no label", hud8.healthLabel == null && hudAsset8.transform.Find("Health/HealthReadout") == null, "");
            RectTransform digits = hud8.healthDigits.rectTransform;
            RectTransform trace = hud8.cardiograph.rectTransform;
            bool sameScreen = digits.parent == trace.parent;
            float traceBottom = trace.offsetMin.y, traceH = ((RectTransform)trace.parent).sizeDelta.y - trace.offsetMin.y + trace.offsetMax.y;
            float lineY = traceBottom + traceH * hud8.cardiograph.baseline;
            float traceLeft = trace.offsetMin.x, traceW = ((RectTransform)trace.parent).sizeDelta.x - trace.offsetMin.x + trace.offsetMax.x;
            float flatX = traceLeft + traceW * hud8.cardiograph.waveformFraction;
            float gap = digits.anchoredPosition.y - lineY;
            ok &= Check("health number rests on the cardiograph's flat line", sameScreen && gap >= 0f && gap <= 8f && digits.anchoredPosition.x >= flatX,
                "gap " + gap.ToString("F1") + " px, digits x " + digits.anchoredPosition.x.ToString("F0") + " vs flat line from " + flatX.ToString("F0"));
            RectTransform dialGroup = (RectTransform)hud8.speedDial.transform.parent;
            RectTransform ammoGroup = (RectTransform)hudAsset8.transform.Find("Ammo");
            float ammoCenterX = ammoGroup.anchoredPosition.x - ammoGroup.sizeDelta.x * 0.5f;
            float ammoTop = ammoGroup.anchoredPosition.y + ammoGroup.sizeDelta.y;
            ok &= Check("speed dial is smaller, bare, and sits on top of the ammo panel",
                !hud8.speedDial.showHousing && dialGroup.sizeDelta.x < 300f && dialGroup.anchorMin == new Vector2(1f, 0f) &&
                Mathf.Abs(dialGroup.anchoredPosition.x - ammoCenterX) < 1f && dialGroup.anchoredPosition.y >= ammoTop &&
                dialGroup.anchoredPosition.y <= ammoTop + 12f,
                "dial " + dialGroup.sizeDelta.x + " px at " + dialGroup.anchoredPosition + ", ammo top " + ammoTop);
        }
        else ok &= Check("HUD prefab present for layout checks", false, HudBuilder.HudPath);

        // 9. HUD shows the right numbers for a live Ranger
        GameObject rangerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Ranger.prefab");
        GameObject ranger = Object.Instantiate(rangerPrefab, new Vector3(800f, 800f, 800f), Quaternion.identity);
        try
        {
            playerMotor rm = ranger.GetComponentInChildren<playerMotor>(true);
            HeroLoadout rl = rm.GetComponent<HeroLoadout>();
            Health rh = rm.GetComponent<Health>();
            RaygunHUD hud = ranger.GetComponentInChildren<RaygunHUD>(true);
            rh.currentHealth = rh.maxHealth;
            rl.SwitchToPrimary();
            hud.Bind();
            hud.Refresh(0f, 0f);
            ok &= Check("HUD health number", hud.healthDigits.Text == Mathf.CeilToInt(rh.maxHealth).ToString(), hud.healthDigits.Text);
            ok &= Check("HUD ammo count 4 / 4", hud.ammoDigits.Text == "4" && hud.ammoMaxDigits.Text == "4",
                hud.ammoDigits.Text + " / " + hud.ammoMaxDigits.Text);
            ok &= Check("HUD weapon name", hud.weaponNameText.text == "ROCKET LAUNCHER", hud.weaponNameText.text);
            rl.SwitchToMelee();
            hud.Refresh(0f, 0f);
            ok &= Check("HUD shows -- for melee", hud.ammoDigits.Text == "--", hud.ammoDigits.Text);

            // 10. Combat feedback hooks: shots, explosions, hits
            int shots = 0;
            System.Action<Weapon, bool> onShot = (w, alt) => { if (w == rl.meleeWeapon) shots++; };
            Weapon.AnyShot += onShot;
            try { rl.meleeWeapon.Fire(); }
            finally { Weapon.AnyShot -= onShot; }
            ok &= Check("a weapon swing raises the shot event (sounds, recoil)", shots == 1, shots.ToString());

            int blasts = 0;
            string blastName = null;
            System.Action<Vector3, float, GameObject, string> onBlast = (c, r, a, s) => { blasts++; blastName = s; };
            DamageUtil.Exploded += onBlast;
            try { DamageUtil.Explode(new Vector3(9000f, 9000f, 9000f), 1f, 10f, null, source: CigaretteProjectile.BlastName); }
            finally { DamageUtil.Exploded -= onBlast; }
            ok &= Check("explosions raise the blast event with their source (which boom, shake)",
                blasts == 1 && blastName == CigaretteProjectile.BlastName, blasts + " " + blastName);

            int equips = 0;
            System.Action<Weapon, WeaponCue> onCue = (w, c) => { if (c == WeaponCue.Equip && w == rl.secondaryWeapon) equips++; };
            Weapon.AnyCue += onCue;
            try { rl.SwitchToSecondary(); }
            finally { Weapon.AnyCue -= onCue; }
            ok &= Check("switching weapons raises the equip cue (handling sound)", equips == 1, equips.ToString());

            rh.currentHealth = rh.maxHealth;
            bool logWas = Health.logDamage;
            Health.logDamage = false;
            rh.TakeDamage(new DamageInfo(10f, null, DamageType.Bullet));
            Health.logDamage = logWas;
            ok &= Check("a non-lethal hit is not reported as a kill", !rh.LastHitWasFatal && rh.currentHealth < rh.maxHealth, "");
        }
        finally { Object.DestroyImmediate(ranger); }

        ok &= SelfTestFeedbackAndSettings();
        ok &= SelfTestSportsballFire();
        ok &= FxBuilder.SelfTest();
        ok &= CharacterBuilder.SelfTest(Check);
        ok &= SportsballMapBuilder.SelfTest();     // last: it opens the Sportsball map on its own

        if (ok) Debug.Log("[Raygun Rush] Self test passed.");
        else Debug.LogError("[Raygun Rush] Self test FAILED.");
        return ok;
    }

    /// <summary>Sounds, key bindings, settings values, the settings screen and the hit feedback widgets.</summary>
    static bool SelfTestFeedbackAndSettings()
    {
        bool ok = true;

        // Sounds: every take of every one synthesizes to something short, audible and clean
        string bad = "", seams = "", same = "";
        int takes = 0;
        foreach (SfxId id in SoundBank.All)
        {
            SfxInfo info = SoundBank.Info(id);
            float[] first = null;
            for (int v = 0; v < info.variants; v++)
            {
                float[] d = SoundBank.Synthesize(id, v);
                takes++;
                bool finite = true;
                foreach (float s in d) if (float.IsNaN(s) || float.IsInfinity(s)) { finite = false; break; }
                float len = d.Length / (float)SoundBank.Rate;
                if (!finite || len < 0.03f || len > 2f || SoundBank.Peak(d) < 0.01f) bad += id + "#" + v + " ";
                if (info.loop)
                {
                    // The jump from the last sample back to the first must look like any other step in the sound
                    double step = 0;
                    for (int i = 1; i < d.Length; i++) step += Mathf.Abs(d[i] - d[i - 1]);
                    step /= d.Length - 1;
                    if (Mathf.Abs(d[d.Length - 1] - d[0]) > 6.0 * step) seams += id + " ";
                }
                if (v == 0) first = d;
                else if (d.Length == first.Length && Mathf.Abs(d[d.Length / 3] - first[first.Length / 3]) < 1e-7f) same += id + " ";
            }
        }
        ok &= Check("all " + takes + " takes of " + SoundBank.All.Length + " sounds synthesize (short, audible, no NaN)", bad.Length == 0, bad.Trim());
        ok &= Check("looping sounds join up without a click", seams.Length == 0, seams.Trim());
        ok &= Check("each take of a sound is different", same.Length == 0, same.Trim());
        AudioClip clip = SoundBank.Get(SfxId.HitTick);
        ok &= Check("sounds become audio clips", clip != null && clip.samples > 0 && clip.frequency == SoundBank.Rate,
            clip != null ? clip.samples + " samples" : "null");

        // Recordings: guns, blasts, gas, handling and movement are real recordings, each take a clean clip
        SfxId[] mustRecord = { SfxId.Shotgun, SfxId.ShotgunDouble, SfxId.RayShot, SfxId.RocketLaunch, SfxId.RocketMotor,
            SfxId.Explosion, SfxId.GasBlast, SfxId.GasHiss, SfxId.CigPop, SfxId.ShotgunReload, SfxId.DryFire, SfxId.Equip,
            SfxId.Cloth, SfxId.Footstep, SfxId.Jump, SfxId.Land };
        string unrecorded = "", badRec = "", recSeams = "";
        int recTakes = 0, recSounds = 0;
        float loudest = 0f;
        foreach (SfxId id in mustRecord) if (!SoundBank.IsRecorded(id)) unrecorded += id + " ";
        foreach (SfxId id in SoundBank.All)
        {
            AudioClip[] rec = SoundBank.Recorded(id);
            if (rec.Length == 0) continue;
            recSounds++;
            for (int v = 0; v < rec.Length; v++)
            {
                AudioClip c = rec[v];
                recTakes++;
                string why = null;
                if (!c.name.StartsWith(id + "_")) why = "stray " + c.name;
                else if (c.channels != 1 || c.frequency != SoundBank.Rate) why = c.channels + "ch " + c.frequency + "Hz";
                else if (SoundBank.Get(id, v) != c) why = "not the take played";
                else
                {
                    float[] d = SoundExport.Samples(c);
                    bool finite = true;
                    foreach (float s in d) if (float.IsNaN(s) || float.IsInfinity(s)) { finite = false; break; }
                    float peak = SoundBank.Peak(d);
                    loudest = Mathf.Max(loudest, peak);
                    if (!finite) why = "NaN";
                    else if (c.length < 0.05f || c.length > 3.5f) why = c.length.ToString("0.00") + "s";
                    else if (peak < 0.2f || peak > 0.99f) why = "peak " + peak.ToString("0.000");   // clipping after compression
                    else if (SoundBank.Info(id).loop)
                    {
                        double step = 0;
                        for (int i = 1; i < d.Length; i++) step += Mathf.Abs(d[i] - d[i - 1]);
                        step /= d.Length - 1;
                        if (Mathf.Abs(d[d.Length - 1] - d[0]) > 6.0 * step) recSeams += id + " ";
                    }
                    else if (Mathf.Abs(d[0]) > 0.05f || Mathf.Abs(d[d.Length - 1]) > 0.05f) why = "clicks at its ends";
                }
                if (why != null) badRec += id + "#" + v + " (" + why + ") ";
            }
        }
        ok &= Check("guns, blasts, gas, handling and movement are real recordings", unrecorded.Length == 0, unrecorded.Trim());
        ok &= Check("all " + recTakes + " recorded takes of " + recSounds + " sounds load as clean mono 44.1 kHz clips", recTakes > 0 && badRec.Length == 0,
            badRec.Length > 0 ? badRec.Trim() : "loudest peak " + loudest.ToString("0.000"));
        ok &= Check("recorded loops join up without a click", recSeams.Length == 0, recSeams.Trim());
        ok &= Check("a sound with no recordings is synthesized", !SoundBank.IsRecorded(SfxId.HitTick)
            && SoundBank.Takes(SfxId.HitTick) == SoundBank.Info(SfxId.HitTick).variants && SoundBank.Get(SfxId.HitTick).name.StartsWith("sfx_"),
            SoundBank.Get(SfxId.HitTick).name);

        ok &= SelfTestSpatialAudio();

        // Melee weapons pick their own sounds
        GameObject mw = new GameObject("Melee Sound Test");
        try
        {
            Pitchfork fork = mw.AddComponent<Pitchfork>();
            BasicMelee fan = mw.AddComponent<BasicMelee>();
            fan.weaponName = "Fan";
            BasicMelee palm = mw.AddComponent<BasicMelee>();
            palm.weaponName = "Palm Strike";
            string got = fork.SwingSfx + "/" + fork.HitSfx + " " + fan.SwingSfx + "/" + fan.HitSfx + " " + palm.SwingSfx + "/" + palm.HitSfx;
            ok &= Check("pitchfork stabs, fan snaps and slaps, fists punch", got == "PitchforkSwing/Stab FanSnap/Slap Swing/Punch", got);
        }
        finally { Object.DestroyImmediate(mw); }

        // Keys: the extra actions exist, every entry has a keyboard/mouse binding, defaults are distinct
        Player_Input pi = new Player_Input();
        try
        {
            KeyBindings.Setup(pi.asset);
            pi.asset.RemoveAllBindingOverrides();   // judge the defaults, not this machine's saved keys
            ok &= Check("reload and ability actions are added", pi.asset.FindAction(KeyBindings.ReloadAction) != null &&
                pi.asset.FindAction(KeyBindings.AbilityAction) != null, "");
            HashSet<string> seen = new HashSet<string>();
            string missing = "", dup = "";
            foreach (KeyBindings.Entry e in KeyBindings.Entries)
            {
                UnityEngine.InputSystem.InputAction a = pi.asset.FindAction(e.action);
                int i = KeyBindings.BindingIndex(a, e.part);
                if (i < 0) { missing += e.label + " "; continue; }
                string p = a.bindings[i].effectivePath;
                if (!seen.Add(p)) dup += e.label + " ";
            }
            ok &= Check("all " + KeyBindings.Entries.Length + " rebindable controls found", missing.Length == 0, missing.Trim());
            ok &= Check("default keys are all different", dup.Length == 0, dup.Trim());

            string names = KeyBindings.KeyName("<Keyboard>/w") + "," + KeyBindings.KeyName("<Keyboard>/space") + "," +
                           KeyBindings.KeyName("<Mouse>/leftButton") + "," + KeyBindings.KeyName("<Keyboard>/leftShift") + "," +
                           KeyBindings.KeyName("<Keyboard>/1");
            ok &= Check("key caps read W, SPACE, L-CLICK, LEFT SHIFT, 1", names == "W,SPACE,L-CLICK,LEFT SHIFT,1", names);

            // A changed key survives the trip through the saved text into another player's copy
            UnityEngine.InputSystem.InputAction reload = pi.asset.FindAction(KeyBindings.ReloadAction);
            reload.ApplyBindingOverride(0, "<Keyboard>/f");
            string json = pi.asset.SaveBindingOverridesAsJson();
            Player_Input other = new Player_Input();
            try
            {
                KeyBindings.Setup(other.asset);
                other.asset.RemoveAllBindingOverrides();
                other.asset.LoadBindingOverridesFromJson(json);
                string got = other.asset.FindAction(KeyBindings.ReloadAction).bindings[0].effectivePath;
                ok &= Check("a rebound key carries over to the players' input", got == "<Keyboard>/f", got);
            }
            finally { Object.DestroyImmediate(other.asset); }
        }
        finally { Object.DestroyImmediate(pi.asset); }

        // Settings values
        float h = GameSettings.HorizontalFov(GameSettings.DefaultFov, 16f / 9f);
        ok &= Check("60° vertical is about 91° across a 16:9 screen", Mathf.Abs(h - 91.5f) < 0.5f, h.ToString("F1"));
        ok &= Check("default FOV inside the slider range", GameSettings.DefaultFov >= GameSettings.MinFov && GameSettings.DefaultFov <= GameSettings.MaxFov, "");

        // The Settings screen's copy of the keys must survive a scene load's clean-up of unused assets
        KeyBindings.KeyName(KeyBindings.Entries[0]);
        EditorUtility.UnloadUnusedAssetsImmediate();
        string fwd = KeyBindings.KeyName(KeyBindings.Entries[0]);
        ok &= Check("key names survive unloading unused assets (scene change)", fwd != "-" && fwd.Length > 0, fwd);

        // The Settings screen and the hit feedback build
        GameObject root = new GameObject("Settings Test", typeof(RectTransform));
        try
        {
            SettingsPanel sp = SettingsPanel.Build(root.transform, null);
            int caps = 0;
            foreach (UnityEngine.UI.Button b in sp.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                string cap = b.name.EndsWith(" Key") ? b.GetComponentInChildren<TMPro.TextMeshProUGUI>(true).text : "";
                if (cap.Length > 0 && cap != "-") caps++;
            }
            ok &= Check("settings screen has a labelled key cap for every control", caps == KeyBindings.Entries.Length, caps.ToString());
            string tabs = "";
            foreach (SettingsPanel.Tab t in new[] { SettingsPanel.Tab.Picture, SettingsPanel.Tab.Sound, SettingsPanel.Tab.Controls })
            {
                sp.ShowTab(t);
                tabs += sp.transform.Find(t + " Page").gameObject.activeSelf ? "" : t + " ";
            }
            ok &= Check("settings tabs switch pages", tabs.Length == 0, tabs.Trim());
            Transform picture = sp.transform.Find("Picture Page");
            string rows = "";
            foreach (string row in new[] { "VSync", "Hit Markers", "Damage Numbers", "Field Of View" })
                if (picture.Find(row) == null) rows += row + " ";
            ok &= Check("picture tab has VSync, hit markers, damage numbers and FOV", rows.Length == 0, "missing " + rows.Trim());
            Transform sound = sp.transform.Find("Sound Page");
            ok &= Check("sound tab has the 3D audio switch", sound != null && sound.Find("3D Audio") != null, "");

            CombatFeedback fb = new GameObject("Feedback Test").AddComponent<CombatFeedback>();
            fb.transform.SetParent(root.transform);
            fb.ShowPreview();
            int shown = 0, bursts = 0;
            foreach (Starburst s in fb.GetComponentsInChildren<Starburst>(false)) bursts++;
            foreach (TMPro.TextMeshProUGUI t in fb.GetComponentsInChildren<TMPro.TextMeshProUGUI>(false)) if (t.text.Length > 0) shown++;
            ok &= Check("damage numbers show, with a starburst on the kill", shown == 3 && bursts == 1, shown + " numbers, " + bursts + " bursts");
            ok &= Check("hit marker present", fb.GetComponentInChildren<HitMarker>(true) != null, "");

            CameraShake shake = new GameObject("Shake Test").AddComponent<CameraShake>();
            shake.transform.SetParent(root.transform);
            shake.Add(0.7f);
            shake.Add(0.7f);
            ok &= Check("screen shake trauma builds up and caps at 1", Mathf.Approximately(shake.Trauma, 1f), shake.Trauma.ToString("F2"));
        }
        finally { Object.DestroyImmediate(root); }
        return ok;
    }

    /// <summary>Sportsball's ball carrier: the fire buttons go to the mode (a throw) and never reach the weapon.</summary>
    static bool SelfTestSportsballFire()
    {
        bool ok = true;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Ranger.prefab");
        if (prefab == null) return Check("Ranger.prefab exists", false, "");
        GameObject inst = Object.Instantiate(prefab, new Vector3(-600f, 600f, -600f), Quaternion.identity);
        int shots = 0, cues = 0;
        string seen = "";
        System.Action<Weapon, bool> onShot = (w, alt) => shots++;
        System.Action<Weapon, WeaponCue> onCue = (w, c) => { if (c != WeaponCue.Equip) cues++; };
        System.Func<HeroLoadout, LoadoutAction, bool> carrying = (lo, a) => { seen += a + " "; return true; };
        System.Func<HeroLoadout, LoadoutAction, bool> before = HeroLoadout.FireOverride;
        Weapon.AnyShot += onShot;
        Weapon.AnyCue += onCue;
        try
        {
            HeroLoadout lo = inst.GetComponentInChildren<HeroLoadout>(true);
            lo.SwitchToPrimary();     // Start doesn't run in edit mode
            HeroLoadout.FireOverride = carrying;
            int actions = 0;
            lo.ActionPerformed += (a, s, c) => actions++;
            lo.FireCurrentWeapon();
            lo.ReleaseFireCurrentWeapon();
            lo.altFireCurrentWeapon();
            lo.ReleaseAltFireCurrentWeapon();
            ok &= Check("carrying the ball: fire and alt-fire never reach the weapon (no shot, no sound, nothing sent)",
                shots == 0 && cues == 0 && actions == 0, shots + " shots, " + cues + " cues, " + actions + " actions");
            ok &= Check("carrying the ball: the mode sees the fire press (to throw)", seen.StartsWith("Fire FireRelease"), seen.Trim());
        }
        finally
        {
            HeroLoadout.FireOverride = before;
            Weapon.AnyShot -= onShot;
            Weapon.AnyCue -= onCue;
            Object.DestroyImmediate(inst);
        }
        return ok;
    }

    /// <summary>3D audio: the head model, the room's echo, and walls (measured offline, on noise and tones).</summary>
    static bool SelfTestSpatialAudio()
    {
        bool ok = true;
        const int rate = 48000, n = 48000;
        System.Random rng = new System.Random(7);
        float[] noise = new float[n];
        for (int i = 0; i < n; i++) noise[i] = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f;
        float[] l = new float[n], r = new float[n];
        Binaural b = new Binaural(rate);
        float expect = Binaural.MaxLag * rate;

        HeadRender(b, Vector3.right, 5f, noise, l, r);
        float ild = Db(Rms(r) / Rms(l));
        int lag = EarLag(l, r, 64);
        ok &= Check("3D audio: a sound to the right is louder and earlier in the right ear", ild > 6f && Mathf.Abs(lag - expect) <= 1.5f,
            "right ear " + ild.ToString("+0.0;-0.0") + " dB, left ear " + lag + " samples late (head: " + expect.ToString("0.0") + ")");

        HeadRender(b, Vector3.left, 5f, noise, l, r);
        float ildL = Db(Rms(l) / Rms(r));
        int lagL = EarLag(l, r, 64);
        ok &= Check("3D audio: and to the left, the mirror image", Mathf.Abs(ildL - ild) < 0.05f && Mathf.Abs(lagL + lag) <= 1,
            ildL.ToString("0.0") + " dB, " + lagL + " samples");

        HeadRender(b, Vector3.forward, 5f, noise, l, r);
        float front5k = BandDb(l, 5000f, rate), front9k = BandDb(l, 9000f, rate), frontLow = BandDb(l, 500f, rate);
        float err = 0f;
        for (int i = 2; i < n; i++) err = Mathf.Max(err, Mathf.Abs(l[i] - noise[i - 2]), Mathf.Abs(r[i] - noise[i - 2]));
        ok &= Check("3D audio: a sound straight ahead passes through unchanged", err < 1e-4f, "largest change " + err.ToString("0.0e0"));

        HeadRender(b, Vector3.right, 0.2f, noise, l, r);
        float close = 0f;
        for (int i = 2; i < n; i++) close = Mathf.Max(close, Mathf.Abs(l[i] - noise[i - 2]), Mathf.Abs(r[i] - noise[i - 2]));
        ok &= Check("3D audio: right on top of you a sound has no direction", close < 1e-4f, close.ToString("0.0e0"));

        HeadRender(b, Vector3.back, 5f, noise, l, r);
        float back5k = BandDb(l, 5000f, rate), backLow = BandDb(l, 500f, rate), backIld = Db(Rms(r) / Rms(l));
        HeadRender(b, Vector3.up, 5f, noise, l, r);
        float up9k = BandDb(l, 9000f, rate);
        HeadRender(b, Vector3.down, 5f, noise, l, r);
        float down9k = BandDb(l, 9000f, rate);
        ok &= Check("3D audio: behind is duller than ahead, above brighter, below duller", front5k - back5k > 4f && up9k - front9k > 2f
            && front9k - down9k > 2.5f && Mathf.Abs(frontLow - backLow) < 0.5f && Mathf.Abs(backIld) < 0.05f && EarLag(l, r, 64) == 0,
            "vs ahead: behind " + (back5k - front5k).ToString("+0.0;-0.0") + " dB at 5 kHz (" + (backLow - frontLow).ToString("+0.0;-0.0") +
            " at 500 Hz), above " + (up9k - front9k).ToString("+0.0;-0.0") + " and below " + (down9k - front9k).ToString("+0.0;-0.0") + " dB at 9 kHz");

        // Turning: the sound swings from one ear to the other without a click
        float[] tone = new float[n];
        for (int i = 0; i < n; i++) tone[i] = 0.5f * Mathf.Sin(2f * Mathf.PI * 300f * i / rate);
        b.Aim(Vector3.left, 5f);
        b.Restart();
        HeadBlocks(b, tone, l, r, 0, 12288);
        b.Aim(Vector3.right, 5f);
        HeadBlocks(b, tone, l, r, 12288, n - 12288);
        float steady = Mathf.Max(MaxStep(l, 2048, 12288), MaxStep(r, 2048, 12288), MaxStep(l, 14336, n), MaxStep(r, 14336, n));
        float swing = Mathf.Max(MaxStep(l, 12288, 14336), MaxStep(r, 12288, 14336));
        bool finite = true;
        foreach (float s in l) if (float.IsNaN(s) || float.IsInfinity(s)) finite = false;
        ok &= Check("3D audio: turning glides from ear to ear without a click", finite && swing <= 1.25f * steady && Rms(r, 14336, n) > Rms(l, 14336, n),
            "largest step " + (swing / steady).ToString("0.00") + "x the steady tone's");

        // The room's echo
        RoomAcoustics.Echo open = RoomAcoustics.For(new RoomAcoustics.Space { enclosure = 0f, meanPath = 60f, nearest = 60f });
        RoomAcoustics.Echo room = RoomAcoustics.For(new RoomAcoustics.Space { enclosure = 1f, meanPath = 3f, nearest = 2f });
        RoomAcoustics.Echo hall = RoomAcoustics.For(new RoomAcoustics.Space { enclosure = 1f, meanPath = 15f, nearest = 8f });
        ok &= Check("room echo: open air is dry, a room rings, a hall rings longer", open.room <= -9999f && room.room > -1000f
            && room.decay > 0.3f && room.decay < 0.8f && hall.decay > 2f * room.decay && hall.decay <= 3f,
            "room " + room.decay.ToString("0.00") + " s, hall " + hall.decay.ToString("0.00") + " s");

        GameObject lab = new GameObject("Acoustics Test");
        try
        {
            Vector3 c = new Vector3(0f, 5000f, 0f);
            Block(lab, c + new Vector3(0f, -2.5f, 0f), new Vector3(9f, 1f, 9f));   // floor
            Block(lab, c + new Vector3(0f, 2.5f, 0f), new Vector3(9f, 1f, 9f));    // ceiling
            Block(lab, c + new Vector3(4.5f, 0f, 0f), new Vector3(1f, 6f, 9f));
            Block(lab, c + new Vector3(-4.5f, 0f, 0f), new Vector3(1f, 6f, 9f));
            Block(lab, c + new Vector3(0f, 0f, 4.5f), new Vector3(9f, 6f, 1f));
            Block(lab, c + new Vector3(0f, 0f, -4.5f), new Vector3(9f, 6f, 1f));
            Vector3 w = new Vector3(0f, 5400f, 0f);
            Block(lab, w, new Vector3(20f, 10f, 1f));                                // a long wall
            Block(lab, w + new Vector3(60f, 0f, 0f), new Vector3(0.4f, 10f, 0.4f));  // a thin post
            Vector3 field = new Vector3(0f, 5800f, 0f);
            Block(lab, field + new Vector3(0f, -2.2f, 0f), new Vector3(400f, 1f, 400f));   // open ground, 1.7 m below the ears
            Block(lab, field + new Vector3(0f, 0f, 6f), new Vector3(30f, 8f, 1f));         // and one long wall beside it
            Physics.SyncTransforms();

            RoomAcoustics.Space inside = RoomAcoustics.Measure(c);
            RoomAcoustics.Space outside = RoomAcoustics.Measure(c + Vector3.up * 200f);
            RoomAcoustics.Space ground = RoomAcoustics.Measure(field + new Vector3(0f, 0f, -150f));   // the wall is out of reach
            RoomAcoustics.Space byWall = RoomAcoustics.Measure(field);
            RoomAcoustics.Echo e = RoomAcoustics.For(inside), g = RoomAcoustics.For(ground), bw = RoomAcoustics.For(byWall);
            ok &= Check("room echo: the rays find a closed room, and nothing in the open", inside.enclosure > 0.99f && outside.enclosure < 0.01f
                && inside.meanPath > 2f && inside.meanPath < 6f && e.decay > 0.3f && e.decay < 1f,
                "room walled in " + (inside.enclosure * 100f).ToString("0") + "%, walls " + inside.meanPath.ToString("0.0") + " m away, echo " +
                e.decay.ToString("0.00") + " s; open " + (outside.enclosure * 100f).ToString("0") + "%");
            ok &= Check("room echo: open ground is dry; one wall beside you adds a faint echo", g.room <= -9999f && bw.room > -10000f && bw.room < e.room - 600f,
                "ground walled in " + (ground.enclosure * 100f).ToString("0") + "%; by the wall " + (byWall.enclosure * 100f).ToString("0") + "%, " +
                bw.room.ToString("0") + " mB (room " + e.room.ToString("0") + " mB)");

            float shut = Sfx.Blocked(w + new Vector3(0f, 0f, -6f), w + new Vector3(0f, 0f, 6f));
            float post = Sfx.Blocked(w + new Vector3(60f, 0f, -6f), w + new Vector3(60f, 0f, 6f));
            float clear = Sfx.Blocked(w + new Vector3(30f, 0f, -6f), w + new Vector3(30f, 0f, 6f));
            ok &= Check("walls muffle a sound fully, a thin post only partly", Mathf.Approximately(shut, 1f) && post > 0.3f && post < 0.9f && clear == 0f,
                "wall " + shut.ToString("0.0") + ", post " + post.ToString("0.0") + ", clear " + clear.ToString("0.0"));
        }
        finally { Object.DestroyImmediate(lab); Physics.SyncTransforms(); }

        ok &= Check("interface clicks and in-head cues skip the room's echo", Sfx.Dry(SfxId.UiClick) && Sfx.Dry(SfxId.HitTick)
            && Sfx.Dry(SfxId.Heartbeat) && !Sfx.Dry(SfxId.Shotgun) && !Sfx.Dry(SfxId.Footstep), "");
        return ok;
    }

    static void Block(GameObject parent, Vector3 at, Vector3 size)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.SetParent(parent.transform, false);
        go.transform.position = at;
        go.transform.localScale = size;
    }

    /// <summary>Runs a whole mono sound through the head model aimed one way (as a new sound).</summary>
    static void HeadRender(Binaural b, Vector3 dir, float dist, float[] mono, float[] l, float[] r)
    {
        b.Aim(dir, dist);
        b.Restart();
        HeadBlocks(b, mono, l, r, 0, mono.Length);
    }

    /// <summary>Runs part of a mono sound through the head model in 1024-sample blocks, as the audio thread does.</summary>
    static void HeadBlocks(Binaural b, float[] mono, float[] l, float[] r, int from, int count)
    {
        float[] block = new float[2048];
        for (int at = from; at < from + count; at += 1024)
        {
            int frames = Mathf.Min(1024, from + count - at);
            float[] data = frames == 1024 ? block : new float[frames * 2];
            for (int i = 0; i < frames; i++) data[2 * i] = data[2 * i + 1] = mono[at + i];
            b.Process(data, 2);
            for (int i = 0; i < frames; i++) { l[at + i] = data[2 * i]; r[at + i] = data[2 * i + 1]; }
        }
    }

    static float Rms(float[] d) { return Rms(d, 0, d.Length); }

    static float Rms(float[] d, int from, int to)
    {
        double s = 0;
        for (int i = from; i < to; i++) s += d[i] * d[i];
        return (float)System.Math.Sqrt(s / Mathf.Max(1, to - from));
    }

    static float Db(float ratio) { return 20f * Mathf.Log10(Mathf.Max(ratio, 1e-9f)); }

    /// <summary>Level in a band around f0 (a band-pass, Q 1.4), in dB.</summary>
    public static float BandDb(float[] d, float f0, int rate)
    {
        float w0 = 2f * Mathf.PI * f0 / rate, al = Mathf.Sin(w0) / (2f * 1.4f), a0 = 1f + al;
        float b0 = al / a0, b2 = -al / a0, a1 = -2f * Mathf.Cos(w0) / a0, a2 = (1f - al) / a0;
        float x1 = 0f, x2 = 0f, y1 = 0f, y2 = 0f;
        double s = 0;
        int counted = 0;
        for (int i = 0; i < d.Length; i++)
        {
            float y = b0 * d[i] + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = d[i]; y2 = y1; y1 = y;
            if (i < 1024) continue;
            s += y * y;
            counted++;
        }
        return 10f * Mathf.Log10((float)System.Math.Max(s / Mathf.Max(1, counted), 1e-20));
    }

    /// <summary>How many samples later the left ear hears the sound than the right (negative: earlier), by cross-correlation.</summary>
    static int EarLag(float[] l, float[] r, int max)
    {
        int best = 0;
        double top = double.MinValue;
        for (int k = -max; k <= max; k++)
        {
            double s = 0;
            for (int i = 1024; i < l.Length - max; i++) s += l[i] * r[i - k];
            if (s > top) { top = s; best = k; }
        }
        return best;
    }

    static float MaxStep(float[] d, int from, int to)
    {
        float m = 0f;
        for (int i = Mathf.Max(1, from); i < to; i++) m = Mathf.Max(m, Mathf.Abs(d[i] - d[i - 1]));
        return m;
    }

    static bool HasHudOnly(GameObject root)
    {
        RaygunHUD hud = root.GetComponentInChildren<RaygunHUD>(true);
        if (hud == null || !hud.gameObject.activeSelf) return false;
        foreach (Canvas cv in root.GetComponentsInChildren<Canvas>(true))
            if (cv.gameObject.activeSelf && !cv.transform.IsChildOf(hud.transform)) return false;
        return true;
    }

    static bool Check(string what, bool pass, string detail)
    {
        string msg = "[Raygun Rush] " + (pass ? "PASS " : "FAIL ") + what + (detail.Length > 0 ? " (" + detail + ")" : "");
        if (pass) Debug.Log(msg); else Debug.LogError(msg);
        return pass;
    }

    // ================================================================== scene
    static bool SetupScene()
    {
        bool ok = true;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // The obsolete Dash was added to the Farmer instance as a scene override
        foreach (Dash d in Object.FindObjectsByType<Dash>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(d);

        // Level geometry must not be shoved by rockets/grenades: any rigidbody that is not a
        // player, dummy or projectile becomes kinematic (still collides, never moves).
        foreach (Rigidbody rb in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (rb.GetComponentInParent<Health>() != null || rb.GetComponent<RocketProjectile>() != null) continue;
            if (!rb.isKinematic)
            {
                rb.isKinematic = true;
                Debug.Log("[Raygun Rush] Made '" + rb.name + "' kinematic so explosions can't move it.");
            }
        }

        // Every player in the scene gets the HUD (prefab instances already inherit it; anything else gets one added)
        GameObject hudAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HudBuilder.HudPath);
        foreach (playerMotor pm in Object.FindObjectsByType<playerMotor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            RaygunHUD hud = pm.GetComponentInChildren<RaygunHUD>(true);
            if (hud == null && hudAsset != null)
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(hudAsset, pm.transform);
                inst.name = "RaygunHUD";
                hud = inst.GetComponent<RaygunHUD>();
                Debug.Log("[Raygun Rush] Added HUD to scene player '" + pm.name + "'.");
            }
            if (hud == null) { Debug.LogError("[Raygun Rush] Scene player '" + pm.name + "' has no HUD."); ok = false; continue; }
            if (!hud.gameObject.activeSelf) hud.gameObject.SetActive(true);
            foreach (Canvas cv in pm.GetComponentsInChildren<Canvas>(true))
                if (!cv.transform.IsChildOf(hud.transform) && cv.gameObject.activeSelf) cv.gameObject.SetActive(false);
        }

        // Dummies sit in front of the first spawn point (or the placed player, before multiplayer setup removes it)
        playerMotor player = Object.FindFirstObjectByType<playerMotor>(FindObjectsInactive.Include);
        GameObject firstSpawn = GameObject.Find("Spawn Points/Spawn 1");
        Transform reference = player != null ? player.transform : firstSpawn != null ? firstSpawn.transform : null;
        Vector3 origin = reference != null ? reference.position : Vector3.zero;
        Vector3 fwd = reference != null ? reference.forward : Vector3.forward;
        fwd.y = 0f;
        fwd = fwd.sqrMagnitude < 0.01f ? Vector3.forward : fwd.normalized;
        Vector3 right = Vector3.Cross(Vector3.up, fwd);

        // Dummies at the falloff reference distances: 12 ft = base damage, 36 ft = -50%
        EnsureDummy("Test Dummy (12 ft)", origin + fwd * GameConstants.Ft(12f) + right * 1.5f);
        EnsureDummy("Test Dummy (36 ft)", origin + fwd * GameConstants.Ft(36f) - right * 1.5f);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Debug.LogError("[Raygun Rush] Could not save " + ScenePath);
            ok = false;
        }
        return ok;
    }

    static void EnsureDummy(string name, Vector3 feet)
    {
        GameObject go = GameObject.Find(name);
        if (go == null)
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
        }
        // Stand it on whatever is below (the floor is not at y = 0). Capsule is 2 m tall, pivot in the middle.
        Collider own = go.GetComponent<Collider>();
        if (own != null) own.enabled = false;
        Physics.SyncTransforms();
        RaycastHit hit;
        if (Physics.Raycast(feet + Vector3.up * 5f, Vector3.down, out hit, 100f, ~0, QueryTriggerInteraction.Ignore))
            feet = hit.point;
        if (own != null) own.enabled = true;
        go.transform.position = feet + Vector3.up * 1f;

        Health h = GetOrAdd<Health>(go);
        h.maxHealth = 300f;
        h.respawnDelay = 2f;

        TeamMember t = GetOrAdd<TeamMember>(go);
        t.teamId = 2;
    }

    // ================================================================== validation
    static bool ReportMissingScripts()
    {
        bool ok = true;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            int missing = CountMissing(root);
            if (missing > 0) { Debug.LogError("[Raygun Rush] " + path + " has " + missing + " missing script(s)."); ok = false; }
        }

        var scene = EditorSceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            int missing = CountMissing(root);
            if (missing > 0) { Debug.LogError("[Raygun Rush] Scene object '" + root.name + "' has " + missing + " missing script(s)."); ok = false; }
        }
        return ok;
    }

    static int CountMissing(GameObject root)
    {
        int n = 0;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            n += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
        return n;
    }

    // ================================================================== helpers
    class Ctx
    {
        public GameObject body;
        public HeroLoadout loadout;
        public Camera cam;
        public bool failed;
    }

    static bool EditPrefab(string path, string className, System.Action<GameObject, Ctx> edit)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Debug.LogError("[Raygun Rush] Prefab not found: " + path);
            return false;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            int missing = CountMissing(root);
            if (missing > 0)
            {
                Debug.LogError("[Raygun Rush] " + path + " has " + missing + " missing script(s); not editing it.");
                return false;
            }

            playerMotor motor = root.GetComponentInChildren<playerMotor>(true);
            HeroLoadout loadout = motor != null ? motor.GetComponent<HeroLoadout>() : null;
            if (motor == null || loadout == null)
            {
                Debug.LogError("[Raygun Rush] " + path + " needs playerMotor and HeroLoadout on the same object.");
                return false;
            }
            GameObject body = motor.gameObject;

            playerLook look = body.GetComponent<playerLook>();
            Ctx ctx = new Ctx { body = body, loadout = loadout, cam = look != null ? look.cam : null };
            if (ctx.cam == null) ctx.cam = body.GetComponentInChildren<Camera>(true);

            // Class stats
            ClassStats stats = AssetDatabase.LoadAssetAtPath<ClassStats>(StatsDir + "/" + className + ".asset");
            if (stats == null)
            {
                Debug.LogError("[Raygun Rush] Missing " + StatsDir + "/" + className + ".asset (run Raygun Rush > Create Class Stats Presets).");
                return false;
            }
            BasePlayer bp = GetOrAdd<BasePlayer>(body);
            bp.enabled = true;
            bp.stats = stats;
            bp.motor = motor;
            bp.look = look;
            bp.loadout = loadout;
            bp.health = body.GetComponent<Health>();

            // Mirror the stats into the components so the Inspector shows the real numbers
            motor.speedMultiplier = stats.speedMultiplier;
            motor.mass = stats.mass;
            motor.bhopGainPerHop = stats.bhopGainPerHop;
            if (bp.health != null)
            {
                bp.health.maxHealth = stats.maxHealth;
                bp.health.impactDamageMultiplier = stats.impactDamageMultiplier;
                bp.health.explosionDamageMultiplier = stats.explosionDamageMultiplier;
                bp.health.gasDamageMultiplier = stats.gasDamageMultiplier;
            }

            edit(body, ctx);
            if (ctx.failed) return false;
            CharacterBuilder.Install(className, body, loadout, ctx.cam);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("[Raygun Rush] Set up " + path);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void SetWeaponBasics(Weapon w, Ctx ctx, string name, float damage, float fireRate, int clip, float reload)
    {
        w.weaponName = name;
        w.damage = damage;
        w.fireRate = fireRate;
        w.clipSize = clip;
        w.reloadTime = reload;
        w.owner = ctx.body;
        if (ctx.cam != null) w.playerCamera = ctx.cam;
    }

    static void ConfigureMelee(BasicMelee m, Ctx ctx, string name, float damage, float fireRate,
        float knockback, float distance, Vector3 size)
    {
        SetWeaponBasics(m, ctx, name, damage, fireRate, 0, 0f);
        m.player = ctx.body;
        m.knockbackForce = knockback;
        m.windup = 0.1f;
        m.scaleDamageWithMomentum = true;
        m.hurtboxDistance = distance;
        m.hurtboxSize = size;
        m.hitLayers = ~0;
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        if (c == null) c = go.AddComponent<T>();
        return c;
    }

    /// <summary>Like GetOrAdd but ignores subclasses (so a Pitchfork is not mistaken for a plain BasicMelee).</summary>
    static T GetOrAddExact<T>(GameObject go) where T : Component
    {
        foreach (T c in go.GetComponents<T>())
            if (c.GetType() == typeof(T)) return c;
        return go.AddComponent<T>();
    }

    static void RemoveAll<T>(GameObject go) where T : Component
    {
        List<T> list = new List<T>(go.GetComponents<T>());
        for (int i = 0; i < list.Count; i++) Object.DestroyImmediate(list[i], true);
    }
}
#endif
