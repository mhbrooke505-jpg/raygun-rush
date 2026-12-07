#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Raygun Rush > Build Weapon Effects: draws the effect textures, makes the gas grenade's and the cigarette's pop and
/// smoke and the rocket's explosion (Assets/Resources/Fx), the thrown cigarette and gas grenade, and the rocket projectile's model and
/// motor (only the projectile: the weapons in the players' hands come from CharacterBuilder, nor is the rocket's collider).
/// </summary>
public static class FxBuilder
{
    const string Dir = "Assets/Resources/Fx";
    const string RocketPath = "Assets/prefabs/Rocket Projectile.prefab";
    public const string GrenadePath = "Assets/prefabs/Gas Grenade Projectile.prefab";
    public const string CigarettePath = "Assets/prefabs/Cigarette Projectile.prefab";
    public const string HeldGrenadePath = "Assets/prefabs/Held Gas Grenade.prefab";
    public const string SmokedPath = "Assets/prefabs/Smoked Cigarette.prefab";
    public const string HeldRayBursterPath = "Assets/prefabs/Held Ray Burster.prefab";
    public const string KunaiPath = "Assets/prefabs/Kunai Projectile.prefab";

    static Material puff, puffWhite, puffDark, glow, ring, shard;

    [MenuItem("Raygun Rush/Build Weapon Effects")]
    static void BuildMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Fx] Stop Play mode first."); return; }
        if (Build()) Debug.Log("[Fx] Built the weapon effects in " + Dir + ", the rocket's model, the cigarette and the gas grenade.");
    }

    /// <summary>Batch: -executeMethod FxBuilder.BuildBatch (exits 1 on any error).</summary>
    public static void BuildBatch()
    {
        bool ok = false;
        try { ok = Build(); if (ok) Debug.Log("[Fx] Built"); }
        catch (System.Exception e) { Debug.LogException(e); }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static bool Build()
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Resources", "Fx");
        Texture2D puffTex = PuffTexture(), glowTex = GlowTexture(), ringTex = RingTexture();
        puff = ParticleMat("Smoke Puff", puffTex, Color.white, false, 0.3f);
        puffWhite = ParticleMat("Cigarette Puff", puffTex, Color.white * 1.35f, false, 0.3f);
        puffDark = ParticleMat("Fire Puff", puffTex, Color.white * 1.8f, false, 0.25f);
        glow = ParticleMat("Glow", glowTex, Color.white * 2.5f, true, 0.2f);
        ring = ParticleMat("Shock Ring", ringTex, Color.white * 1.8f, true, 0.2f);
        shard = ParticleMat("Shard", null, Color.white, false, 0f);
        BuildGasPop();
        BuildSmoke("Gas Smoke", puff, new Color(0.70f, 0.40f, 1f, 0.66f), C(0.96f, 0.92f, 1f, 0.85f), C(0.88f, 0.80f, 0.96f, 0f), 900);
        BuildCigarettePop();
        BuildSmoke("Cigarette Smoke", puffWhite, new Color(1f, 0.97f, 0.92f, 0.3f), C(0.96f, 0.96f, 0.97f, 0.85f), C(0.85f, 0.86f, 0.9f, 0f), 250);
        BuildCigarette();
        BuildSmoked(puffTex);
        BuildKunai();
        BuildGrenade();
        BuildHeldGrenade();
        BuildHeldRayBurster(glowTex);
        GameObject explosion = BuildExplosion();
        bool ok = BuildRocket(explosion);
        AssetDatabase.SaveAssets();
        return ok;
    }

    // ================================================================== textures
    static Texture2D Save(string name, int size, System.Func<int, int, Color> pixel)
    {
        string path = Dir + "/" + name + ".png";
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) px[y * size + x] = pixel(x, y);
        t.SetPixels(px);
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.alphaIsTransparency = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.mipmapEnabled = true;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>Sixteen different puffs (4 x 4), each a heap of soft balls lit from above: grey, the particles colour them.</summary>
    static Texture2D PuffTexture()
    {
        const int cell = 256, lumps = 34;
        System.Random rnd = new System.Random(5);
        System.Func<float, float, float> range = (a, b) => a + (b - a) * (float)rnd.NextDouble();
        Vector4[,] ball = new Vector4[16, lumps];       // x, y, z, radius; the puff's own radius is 1
        for (int c = 0; c < 16; c++)
            for (int i = 0; i < lumps; i++)
            {
                float a = range(0f, 6.283f), d = Mathf.Sqrt(range(0f, 1f)) * 0.62f, r = Mathf.Lerp(0.36f, 0.2f, d / 0.62f) * range(0.8f, 1.15f);
                ball[c, i] = new Vector4(Mathf.Cos(a) * d, Mathf.Sin(a) * d, range(-0.1f, 0.35f) * (1f - d), r);
            }
        Vector3 light = new Vector3(-0.35f, 0.8f, 0.5f).normalized;

        return Save("Smoke Puffs", cell * 4, (x, y) =>
        {
            int c = y / cell * 4 + x / cell;
            float px = ((x % cell + 0.5f) / cell - 0.5f) * 2f / 0.96f, py = ((y % cell + 0.5f) / cell - 0.5f) * 2f / 0.96f;
            // Ragged edges
            float nx = Mathf.PerlinNoise(px * 4f + c * 7.3f, py * 4f + 11f) - 0.5f, ny = Mathf.PerlinNoise(px * 4f + 31f, py * 4f + c * 5.1f) - 0.5f;
            float qx = px + nx * 0.14f, qy = py + ny * 0.14f;
            float cover = 0f, weight = 0f, shade = 0f;
            for (int i = 0; i < lumps; i++)
            {
                Vector4 b = ball[c, i];
                float dx = qx - b.x, dy = qy - b.y, d2 = (dx * dx + dy * dy) / (b.w * b.w);
                if (d2 >= 1f) continue;
                float h = Mathf.Sqrt(1f - d2), z = b.z + h * b.w;
                float lit = (dx / b.w * light.x + dy / b.w * light.y + h * light.z) * 0.5f + 0.5f;
                float w = Mathf.Exp(z * 16f);           // the ball nearest the eye wins, softly
                weight += w;
                shade += w * lit * Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(z / 0.6f));
                cover = 1f - (1f - cover) * (1f - Mathf.SmoothStep(0f, 1f, h * 1.15f));
            }
            if (weight <= 0f) return new Color(0.8f, 0.8f, 0.8f, 0f);
            float fine = Mathf.PerlinNoise(px * 11f + c * 3.7f, py * 11f) - 0.5f;
            float g = Mathf.Clamp01(Mathf.Lerp(0.40f, 1.06f, shade / weight) + fine * 0.10f);
            float edge = Mathf.SmoothStep(1f, 0f, (Mathf.Sqrt(px * px + py * py) - 0.6f) / 0.4f);
            return new Color(g, g, g, Mathf.Clamp01(cover * edge * (1f + fine * 0.35f)));
        });
    }

    static Texture2D GlowTexture()
    {
        return Save("Glow", 128, (x, y) =>
        {
            float dx = (x + 0.5f) / 64f - 1f, dy = (y + 0.5f) / 64f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
            float g = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
            return new Color(1f, 1f, 1f, g);
        });
    }

    static Texture2D RingTexture()
    {
        return Save("Shock Ring", 256, (x, y) =>
        {
            float dx = (x + 0.5f) / 128f - 1f, dy = (y + 0.5f) / 128f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = d < 0.9f ? Mathf.Pow(Mathf.Clamp01((d - 0.5f) / 0.4f), 3f) : 1f - Mathf.Clamp01((d - 0.9f) / 0.07f);
            return new Color(1f, 1f, 1f, a);
        });
    }

    // ================================================================== materials
    static Material ParticleMat(string name, Texture2D tex, Color color, bool additive, float soft)
    {
        string path = Dir + "/" + name + ".mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = shader;
        color.a = 1f;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent + (additive ? 10 : 0);
        if (soft > 0f)
        {
            // No hard line where a puff meets the floor, and none in your face when you stand in it
            m.SetFloat("_SoftParticlesEnabled", 1f);
            m.SetFloat("_SoftParticlesNearFadeDistance", 0f);
            m.SetFloat("_SoftParticlesFarFadeDistance", soft);
            m.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / soft, 0f, 0f));
            m.EnableKeyword("_SOFTPARTICLES_ON");
            m.SetFloat("_CameraFadingEnabled", 1f);
            m.SetFloat("_CameraNearFadeDistance", 0.3f);
            m.SetFloat("_CameraFarFadeDistance", 1.3f);
            m.SetVector("_CameraFadeParams", new Vector4(0.3f, 1f, 0f, 0f));
            m.EnableKeyword("_FADING_ON");
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Solid(string name, Color color, float metallic, float smooth, Color emission)
    {
        string path = Dir + "/" + name + ".mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        if (emission.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", emission);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // ================================================================== particle systems
    static ParticleSystem.MinMaxCurve R(float a, float b) { return new ParticleSystem.MinMaxCurve(a, b); }

    /// <summary>A one-shot burst; everything scales with the object.</summary>
    static ParticleSystem Burst(string name, Transform parent, Material mat, int count, float delay,
        ParticleSystem.MinMaxCurve life, ParticleSystem.MinMaxCurve speed, ParticleSystem.MinMaxCurve size)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.startDelay = delay;
        main.startLifetime = life;
        main.startSpeed = speed;
        main.startSize = size;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 200;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.05f;
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.maxParticleSize = 5f;
        return ps;
    }

    static void Colors(ParticleSystem ps, params object[] keys)
    {
        // time, colour, time, colour... (alpha from the colour)
        int n = keys.Length / 2;
        GradientColorKey[] c = new GradientColorKey[n];
        GradientAlphaKey[] a = new GradientAlphaKey[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)keys[i * 2];
            Color k = (Color)keys[i * 2 + 1];
            c[i] = new GradientColorKey(k, t);
            a[i] = new GradientAlphaKey(k.a, t);
        }
        Gradient g = new Gradient();
        g.SetKeys(c, a);
        ParticleSystem.ColorOverLifetimeModule m = ps.colorOverLifetime;
        m.enabled = true;
        m.color = g;
    }

    /// <summary>Size over life: quickly from one fraction to the other.</summary>
    static void Grow(ParticleSystem ps, float from, float to)
    {
        ParticleSystem.SizeOverLifetimeModule m = ps.sizeOverLifetime;
        m.enabled = true;
        AnimationCurve c = new AnimationCurve(new Keyframe(0f, from, 0f, (to - from) * 3f), new Keyframe(1f, to, 0f, 0f));
        m.size = new ParticleSystem.MinMaxCurve(1f, c);
    }

    static void Slow(ParticleSystem ps, float drag)
    {
        ParticleSystem.LimitVelocityOverLifetimeModule m = ps.limitVelocityOverLifetime;
        m.enabled = true;
        m.limit = 1000f;
        m.drag = drag;
        m.multiplyDragByParticleSize = false;
        m.multiplyDragByParticleVelocity = false;
    }

    static void Puffs(ParticleSystem ps)
    {
        ParticleSystem.TextureSheetAnimationModule m = ps.textureSheetAnimation;
        m.enabled = true;
        m.numTilesX = 4;
        m.numTilesY = 4;
        m.frameOverTime = 0f;
        m.startFrame = R(0f, 0.999f);
        ParticleSystem.MainModule main = ps.main;
        main.startRotation = R(0f, Mathf.PI * 2f);
        ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = R(-0.8f, 0.8f);
    }

    static void Streaks(ParticleSystem ps, float length)
    {
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = length;
        r.velocityScale = 0.04f;
    }

    static void Flash(Transform parent, Color color, float intensity, float range, float life)
    {
        GameObject go = new GameObject("Flash Light");
        go.transform.SetParent(parent, false);
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        go.AddComponent<FxFlash>().life = life;
    }

    static GameObject SavePrefab(GameObject root, string name)
    {
        GameObject p = PrefabUtility.SaveAsPrefabAsset(root, Dir + "/" + name + ".prefab");
        Object.DestroyImmediate(root);
        return p;
    }

    static Color C(float r, float g, float b, float a) { return new Color(r, g, b, a); }

    // ================================================================== the effects (a blast of radius 1)
    static void BuildGasPop()
    {
        ParticleSystem root = Burst("Gas Pop", null, glow, 1, 0f, 0.13f, 0f, 1.5f);
        ParticleSystem.MainModule main = root.main;
        main.stopAction = ParticleSystemStopAction.Destroy;
        Colors(root, 0f, C(0.95f, 0.85f, 1f, 1f), 1f, C(0.60f, 0.25f, 1f, 0f));
        Grow(root, 0.4f, 1f);

        ParticleSystem wave = Burst("Ring", root.transform, ring, 1, 0f, 0.24f, 0f, 2f);
        Colors(wave, 0f, C(0.80f, 0.60f, 1f, 0.8f), 1f, C(0.60f, 0.35f, 0.95f, 0f));
        Grow(wave, 0.1f, 1f);

        // Its glass and its red trim flying off
        ParticleSystem bits = Burst("Shell", root.transform, shard, 12, 0f, R(0.25f, 0.5f), R(2.5f, 5.5f), R(0.02f, 0.045f));
        ParticleSystem.MainModule bm = bits.main;
        bm.startColor = new ParticleSystem.MinMaxGradient(C(0.50f, 0.10f, 0.12f, 1f), C(0.85f, 0.76f, 0.98f, 1f));
        bm.gravityModifier = 0.8f;
        Streaks(bits, 2.2f);

        ParticleSystem burst = Burst("Puff", root.transform, puff, 14, 0.02f, R(0.28f, 0.5f), R(1.6f, 3.4f), R(0.4f, 0.75f));
        Puffs(burst);
        Colors(burst, 0f, C(0.82f, 0.62f, 1f, 0.95f), 0.4f, C(0.70f, 0.44f, 0.98f, 0.7f), 1f, C(0.58f, 0.36f, 0.85f, 0f));
        Grow(burst, 0.35f, 1f);
        Slow(burst, 6f);

        Flash(root.transform, new Color(0.75f, 0.45f, 1f), 3f, 5f, 0.18f);
        SavePrefab(root.gameObject, "Gas Pop");
    }

    static void BuildCigarettePop()
    {
        ParticleSystem root = Burst("Cigarette Pop", null, glow, 1, 0f, 0.12f, 0f, 1.1f);
        ParticleSystem.MainModule main = root.main;
        main.stopAction = ParticleSystemStopAction.Destroy;
        Colors(root, 0f, C(1f, 0.9f, 0.7f, 1f), 1f, C(1f, 0.5f, 0.2f, 0f));
        Grow(root, 0.4f, 1f);

        // The ember scattering
        ParticleSystem sparks = Burst("Embers", root.transform, glow, 26, 0f, R(0.25f, 0.7f), R(1.5f, 5f), R(0.025f, 0.055f));
        Colors(sparks, 0f, C(1f, 0.9f, 0.55f, 1f), 0.6f, C(1f, 0.5f, 0.12f, 1f), 1f, C(0.8f, 0.15f, 0.05f, 0f));
        ParticleSystem.MainModule sm = sparks.main;
        sm.gravityModifier = 0.6f;
        Streaks(sparks, 2f);
        Slow(sparks, 2.5f);

        ParticleSystem burst = Burst("Puff", root.transform, puffWhite, 12, 0.02f, R(0.3f, 0.55f), R(1.5f, 3.2f), R(0.4f, 0.7f));
        Puffs(burst);
        Colors(burst, 0f, C(1f, 0.97f, 0.92f, 0.9f), 0.4f, C(0.95f, 0.94f, 0.92f, 0.6f), 1f, C(0.88f, 0.88f, 0.9f, 0f));
        Grow(burst, 0.35f, 1f);
        Slow(burst, 6f);

        Flash(root.transform, new Color(1f, 0.75f, 0.45f), 2.5f, 4f, 0.16f);
        SavePrefab(root.gameObject, "Cigarette Pop");
    }

    /// <summary>Smoke a moving thing leaves behind: it stays where it was made, and keeps its size whatever the parent's scale.</summary>
    static ParticleSystem Trail(string name, Transform parent, float perMetre, ParticleSystem.MinMaxCurve life,
        ParticleSystem.MinMaxCurve speed, ParticleSystem.MinMaxCurve size)
    {
        ParticleSystem ps = Burst(name, parent, puff, 0, 0f, life, speed, size);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.emitterVelocityMode = ParticleSystemEmitterVelocityMode.Transform;
        main.maxParticles = 600;
        ParticleSystem.EmissionModule em = ps.emission;
        em.SetBursts(new ParticleSystem.Burst[0]);
        em.rateOverDistance = perMetre;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.radius = 0.01f;
        Puffs(ps);
        return ps;
    }

    // ================================================================== the cigarette
    /// <summary>One of the supplied weapons (see WeaponModels): +Z forward, held at its origin.</summary>
    public static Transform Supplied(string weapon, Transform parent)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponModels.PrefabPath(weapon));
        if (asset == null) throw new FileNotFoundException(WeaponModels.PrefabPath(weapon) + " not found: run Tools > Raygun Rush > Rebuild Weapon Models.");
        return ((GameObject)PrefabUtility.InstantiatePrefab(asset, parent)).transform;
    }

    /// <summary>How big a model is before it is placed.</summary>
    static Bounds Extent(Transform model)
    {
        Bounds b = new Bounds();
        bool first = true;
        foreach (MeshFilter f in model.GetComponentsInChildren<MeshFilter>())
        {
            Matrix4x4 m = model.worldToLocalMatrix * f.transform.localToWorldMatrix;
            foreach (Vector3 v in f.sharedMesh.vertices)
            {
                if (first) { b = new Bounds(m.MultiplyPoint3x4(v), Vector3.zero); first = false; }
                else b.Encapsulate(m.MultiplyPoint3x4(v));
            }
        }
        return b;
    }

    /// <summary>The one being smoked: the cigarette in pieces, so that its paper can burn down (see SmokedCigarette).</summary>
    static void BuildSmoked(Texture2D puffTex)
    {
        const float paper = WeaponModels.CigaretteLength;

        GameObject root = new GameObject("Smoked Cigarette");
        SmokedCigarette s = root.AddComponent<SmokedCigarette>();
        Transform body = Supplied("Cigarette In Pieces", root.transform);
        PrefabUtility.UnpackPrefabInstance(body.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        body.name = "Visual";
        body.localRotation = Quaternion.Euler(-34f, 24f, 0f);       // out of the mouth: forward and up
        body.localScale = Vector3.one * 1.15f;
        Transform stick = body.Find("Paper");
        s.paper = new GameObject("Burning").transform;
        s.paper.SetParent(body, false);
        stick.SetParent(s.paper, false);
        s.tip = body.Find("Tip");
        s.tip.localPosition = Vector3.forward * paper;
        InView(root);
        s.body = body;
        s.paperLength = paper;

        s.wisp = Wisp(root.transform, ParticleMat("Smoked Wisp", puffTex, Color.white * 1.2f, false, 0f));
        PrefabUtility.SaveAsPrefabAsset(root, SmokedPath);
        Object.DestroyImmediate(root);
    }

    /// <summary>The same thread of smoke on the burning end of the cigarette in the hand. view: the camera it is in front of.</summary>
    public static ParticleSystem Smoulder(Transform ember, Transform view)
    {
        ParticleSystem wisp = Wisp(ember, AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Smoked Wisp.mat"));
        ParticleSystem.MainModule main = wisp.main;
        main.playOnAwake = true;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.simulationSpace = ParticleSystemSimulationSpace.Custom;        // it goes along when you run or turn
        main.customSimulationSpace = view;
        ParticleSystem.VelocityOverLifetimeModule rise = wisp.velocityOverLifetime;
        rise.space = ParticleSystemSimulationSpace.World;
        return wisp;
    }

    /// <summary>A thread of smoke going straight up the view. No fading near the camera: that is where it is.</summary>
    static ParticleSystem Wisp(Transform parent, Material mat)
    {
        ParticleSystem wisp = Burst("Wisp", parent, mat,
            0, 0f, R(0.9f, 1.3f), 0f, R(0.013f, 0.019f));
        ParticleSystem.MainModule main = wisp.main;
        main.loop = true;
        main.playOnAwake = false;
        main.maxParticles = 120;
        ParticleSystem.EmissionModule em = wisp.emission;
        em.SetBursts(new ParticleSystem.Burst[0]);
        em.rateOverTime = 60f;
        ParticleSystem.ShapeModule shape = wisp.shape;
        shape.radius = 0.0015f;
        ParticleSystem.VelocityOverLifetimeModule rise = wisp.velocityOverLifetime;
        rise.enabled = true;
        rise.space = ParticleSystemSimulationSpace.Local;
        rise.x = R(0.002f, 0.006f);
        rise.y = R(0.055f, 0.065f);
        rise.z = R(0f, 0f);
        ParticleSystem.NoiseModule curl = wisp.noise;
        curl.enabled = true;
        curl.strength = 0.012f;
        curl.frequency = 12f;
        curl.scrollSpeed = 0.4f;
        Puffs(wisp);
        Grow(wisp, 0.25f, 1f);
        Colors(wisp, 0f, C(0.97f, 0.97f, 1f, 0f), 0.12f, C(0.97f, 0.97f, 1f, 0.2f), 0.5f, C(0.93f, 0.94f, 0.97f, 0.1f), 1f, C(0.9f, 0.9f, 0.95f, 0f));
        return wisp;
    }

    /// <summary>Things in front of your own eyes throw no shadows.</summary>
    static void InView(GameObject root)
    {
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    static void BuildCigarette()
    {
        GameObject root = new GameObject("Cigarette Projectile");
        CapsuleCollider cap = root.AddComponent<CapsuleCollider>();     // the size of the stick it replaces
        cap.direction = 2;
        cap.radius = 0.03f;
        cap.height = 0.5f;
        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // As long as its collider, and thicker than it is in the hand, or nobody would see it coming
        Transform model = Supplied("Cigarette", root.transform);
        Bounds size = Extent(model);
        float scale = cap.height / size.size.z;
        model.localScale = new Vector3(scale * 1.4f, scale * 1.4f, scale);
        model.localPosition = Vector3.back * (size.center.z * scale);

        ParticleSystem wisp = Trail("Wisp", root.transform, 9f, R(0.45f, 0.8f), R(0f, 0.15f), R(0.16f, 0.28f));
        wisp.transform.localPosition = new Vector3(0f, 0f, 0.22f);
        Colors(wisp, 0f, C(1f, 0.98f, 0.95f, 0.35f), 0.5f, C(0.95f, 0.95f, 0.96f, 0.2f), 1f, C(0.9f, 0.9f, 0.93f, 0f));
        Grow(wisp, 0.35f, 1f);
        root.AddComponent<CigaretteProjectile>().wisp = wisp;
        PrefabUtility.SaveAsPrefabAsset(root, CigarettePath);
        Object.DestroyImmediate(root);
    }

    // ================================================================== the kunai
    static void BuildKunai()
    {
        GameObject root = new GameObject("Kunai Projectile");
        BoxCollider box = root.AddComponent<BoxCollider>();     // the size of the stick it replaces
        box.size = new Vector3(0.06f, 0.06f, 0.45f);
        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        Transform model = Supplied("Kunai", root.transform);
        Bounds size = Extent(model);
        float scale = box.size.z / size.size.z;
        model.localScale = Vector3.one * scale;
        model.localPosition = Vector3.back * (size.center.z * scale);
        root.AddComponent<KunaiProjectile>();
        PrefabUtility.SaveAsPrefabAsset(root, KunaiPath);
        Object.DestroyImmediate(root);
    }

    // ================================================================== the gas grenade
    /// <summary>The radius of the supplied model's glass ball, not counting its fins and cap (m).</summary>
    const float GrenadeBall = 0.050f;

    static void BuildGrenade()
    {
        GameObject root = new GameObject("Gas Grenade Projectile");
        root.AddComponent<SphereCollider>().radius = 0.15f;     // the ball it replaces: it bounces and rolls the same
        root.AddComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;
        Transform model = Supplied("Gas Grenade", root.transform);
        model.localScale = Vector3.one * (0.118f / GrenadeBall);
        root.AddComponent<GasGrenadeProjectile>().model = model;
        PrefabUtility.SaveAsPrefabAsset(root, GrenadePath);
        Object.DestroyImmediate(root);
    }

    /// <summary>The one in your hand (see HeldGrenade).</summary>
    static void BuildHeldGrenade()
    {
        GameObject root = new GameObject("Held Gas Grenade");
        HeldGrenade h = root.AddComponent<HeldGrenade>();
        h.model = Supplied("Gas Grenade", root.transform);
        h.model.localPosition = h.rest;
        h.model.localRotation = Quaternion.Euler(h.restAngles);
        h.model.localScale = Vector3.one * (0.075f / GrenadeBall);
        h.gas = h.model.Find("Gas");
        InView(root);
        PrefabUtility.SaveAsPrefabAsset(root, HeldGrenadePath);
        Object.DestroyImmediate(root);
    }

    // ================================================================== the Ray Burster
    static void BuildHeldRayBurster(Texture2D glowTex)
    {
        GameObject root = new GameObject("Held Ray Burster");
        HeldRayBurster h = root.AddComponent<HeldRayBurster>();
        h.model = new GameObject("Model").transform;
        h.model.SetParent(root.transform, false);
        h.model.localPosition = h.rest;
        h.model.localRotation = Quaternion.Euler(h.restAngles);
        Transform gun = Supplied("Ray Burster", h.model);
        h.glassRenderer = gun.GetComponent<MeshRenderer>();
        h.glassSlot = 1;                                        // the drum
        InView(root);
        h.muzzle = gun.Find("Muzzle");
        // Not faded near the camera: that is where it is
        ParticleSystem flash = Burst("Flash", h.muzzle, ParticleMat("Ray Flash", glowTex, new Color(0.08f, 1f, 0.3f) * 1.8f, true, 0f), 0, 0f, 0.06f, 0f, R(0.13f, 0.18f));
        ParticleSystem.MainModule main = flash.main;
        main.playOnAwake = false;
        main.startRotation = R(0f, Mathf.PI * 2f);
        ParticleSystem.ShapeModule shape = flash.shape;
        shape.enabled = false;
        Colors(flash, 0f, C(1f, 1f, 1f, 1f), 1f, C(1f, 1f, 1f, 0f));
        h.flash = flash;
        PrefabUtility.SaveAsPrefabAsset(root, HeldRayBursterPath);
        Object.DestroyImmediate(root);
    }

    static Mesh SaveMesh(Mesh fresh, string name)
    {
        string path = Dir + "/" + name + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) { AssetDatabase.CreateAsset(fresh, path); return fresh; }
        EditorUtility.CopySerialized(fresh, mesh);
        Object.DestroyImmediate(fresh);
        return mesh;
    }

    static GameObject Part(string name, Transform parent, Mesh mesh, params Material[] mats)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        return go;
    }

    static void BuildSmoke(string name, Material mat, Color tint, Color thick, Color gone, int most)
    {
        // GasSmoke.cs places every puff; this is only how they look and move
        ParticleSystem ps = Burst(name, null, mat, 0, 0f, 1.5f, 0f, 1f);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.maxParticles = most;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ParticleSystem.EmissionModule em = ps.emission;
        em.SetBursts(new ParticleSystem.Burst[0]);
        Puffs(ps);
        ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
        rot.enabled = false;        // (each puff gets its own spin)
        Colors(ps, 0f, C(1f, 1f, 1f, 0f), 0.12f, C(1f, 1f, 1f, 1f), 0.6f, thick, 1f, gone);
        Grow(ps, 0.55f, 1f);
        // Turning around the cloud's middle keeps them inside it
        ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = vel.y = vel.z = R(0f, 0f);             // (Unity wants all the axes in the same mode)
        vel.orbitalX = vel.orbitalZ = R(0f, 0f);
        vel.orbitalY = R(0.35f, 0.9f);
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.sortMode = ParticleSystemSortMode.Distance;
        GasSmoke s = ps.gameObject.AddComponent<GasSmoke>();
        s.puffs = ps;
        s.tint = tint;
        SavePrefab(ps.gameObject, name);
    }

    static GameObject BuildExplosion()
    {
        ParticleSystem root = Burst("Rocket Explosion", null, glow, 1, 0f, 0.14f, 0f, 3.4f);
        ParticleSystem.MainModule main = root.main;
        main.stopAction = ParticleSystemStopAction.Destroy;
        Colors(root, 0f, C(1f, 0.97f, 0.8f, 1f), 1f, C(1f, 0.55f, 0.15f, 0f));
        Grow(root, 0.5f, 1f);

        ParticleSystem wave = Burst("Shock Ring", root.transform, ring, 1, 0f, 0.26f, 0f, 2.9f);
        Colors(wave, 0f, C(1f, 0.85f, 0.5f, 0.9f), 1f, C(1f, 0.45f, 0.15f, 0f));
        Grow(wave, 0.12f, 1f);

        ParticleSystem smoke = Burst("Smoke", root.transform, puff, 18, 0.06f, R(1f, 1.9f), R(1f, 3f), R(1f, 1.7f));
        Puffs(smoke);
        Colors(smoke, 0f, C(0.50f, 0.28f, 0.17f, 0f), 0.12f, C(0.42f, 0.30f, 0.25f, 0.75f), 0.5f, C(0.36f, 0.31f, 0.30f, 0.45f), 1f, C(0.36f, 0.33f, 0.33f, 0f));
        Grow(smoke, 0.5f, 1.15f);
        Slow(smoke, 2.2f);
        ParticleSystem.MainModule sm = smoke.main;
        sm.gravityModifier = -0.08f;

        ParticleSystem fire = Burst("Fireball", root.transform, puffDark, 24, 0f, R(0.3f, 0.6f), R(1.5f, 5.2f), R(0.8f, 1.35f));
        Puffs(fire);
        Colors(fire, 0f, C(1f, 0.97f, 0.72f, 1f), 0.22f, C(1f, 0.82f, 0.28f, 1f), 0.5f, C(1f, 0.48f, 0.10f, 1f), 0.78f, C(0.62f, 0.17f, 0.06f, 0.8f), 1f, C(0.2f, 0.08f, 0.06f, 0f));
        Grow(fire, 0.45f, 1f);
        Slow(fire, 4.5f);
        fire.GetComponent<ParticleSystemRenderer>().sortingFudge = -5f;

        ParticleSystem core = Burst("Core", root.transform, glow, 5, 0f, R(0.12f, 0.24f), R(0.2f, 0.9f), R(0.9f, 1.5f));
        Colors(core, 0f, C(1f, 0.85f, 0.45f, 0.8f), 1f, C(1f, 0.35f, 0.08f, 0f));

        ParticleSystem sparks = Burst("Sparks", root.transform, glow, 30, 0f, R(0.22f, 0.6f), R(4f, 10f), R(0.05f, 0.11f));
        Colors(sparks, 0f, C(1f, 0.95f, 0.65f, 1f), 0.6f, C(1f, 0.6f, 0.15f, 1f), 1f, C(0.9f, 0.2f, 0.05f, 0f));
        ParticleSystem.MainModule spm = sparks.main;
        spm.gravityModifier = 0.9f;
        Streaks(sparks, 3f);
        Slow(sparks, 2f);

        Flash(root.transform, new Color(1f, 0.66f, 0.28f), 9f, 9f, 0.3f);
        return SavePrefab(root.gameObject, "Rocket Explosion");
    }

    // ================================================================== the rocket
    /// <summary>
    /// A comic-book rocket along +Y (the way it flies), in the prefab's own units: it is the capsule's size
    /// (2 long, 0.5 radius), so what you see is what hits.
    /// </summary>
    static Mesh RocketMesh()
    {
        MeshKit k = new MeshKit();
        // Red hull, fattest above the middle
        k.Slot(0).Lathe(Vector3.zero, MeshKit.Pts(0.20f, -0.78f, 0.27f, -0.60f, 0.345f, -0.30f, 0.385f, 0f, 0.385f, 0.24f), 24);
        // Cream band and nose, with a brass tip
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(0.40f, 0.24f, 0.40f, 0.34f), 24);
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(0.385f, 0.24f, 0.40f, 0.24f), 24);
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(0.40f, 0.34f, 0.375f, 0.35f, 0.335f, 0.54f, 0.26f, 0.72f, 0.155f, 0.87f, 0.05f, 0.965f), 24);
        k.Slot(2).Lathe(Vector3.zero, MeshKit.Pts(0.05f, 0.95f, 0.045f, 1.02f, 0f, 1.08f), 12);
        // Brass nozzle
        k.Slot(2).Lathe(Vector3.zero, MeshKit.Pts(0.17f, -0.94f, 0.23f, -0.94f, 0.20f, -0.78f), 20);
        // Portholes
        for (int i = 0; i < 3; i++)
        {
            float a = (i * 120f + 60f) * Mathf.Deg2Rad;
            k.Slot(2).Ball(new Vector3(Mathf.Cos(a) * 0.35f, 0.06f, Mathf.Sin(a) * 0.35f), 0.075f, 1f, 12);
        }
        // Three swept fins, their tips behind the nozzle
        for (int i = 0; i < 3; i++)
            k.Slot(3).Fin(Vector3.zero, MeshKit.Pts(0.40f, -1.04f, 0.22f, -0.72f, 0.28f, -0.42f, 0.32f, -0.14f),
                MeshKit.Pts(0.56f, -1.04f, 0.58f, -0.80f, 0.46f, -0.50f, 0.335f, -0.12f), 0.055f, i * 120f);
        // Inside the nozzle: black until the motor lights
        k.Slot(3).Lathe(Vector3.zero, MeshKit.Pts(0f, -0.90f, 0.18f, -0.90f), 20);
        return k.Done("Rocket");
    }

    /// <summary>The motor burning: from the nozzle at the origin down -Y, a hot core inside an orange flame.</summary>
    static Mesh FlameMesh()
    {
        MeshKit k = new MeshKit();
        k.Slot(0).Lathe(Vector3.zero, MeshKit.Pts(0f, -1.45f, 0.07f, -1.0f, 0.15f, -0.5f, 0.185f, -0.2f, 0.16f, 0f), 14);
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(0f, -0.1f, 0.21f, -0.02f, 0.17f, 0.03f), 14);
        return k.Done("Rocket Flame");
    }

    static void BuildMotor(RocketProjectile rp)
    {
        Transform old = rp.transform.Find("Motor");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject motor = new GameObject("Motor");
        motor.transform.SetParent(rp.transform, false);
        motor.transform.localPosition = new Vector3(0f, -0.92f, 0f);

        GameObject flame = Part("Flame", motor.transform, SaveMesh(FlameMesh(), "Rocket Flame Mesh"),
            Solid("Rocket Flame", new Color(0.5f, 0.15f, 0.03f), 0f, 0f, new Color(1f, 0.26f, 0.03f) * 1.5f),
            Solid("Rocket Flame Core", new Color(1f, 0.8f, 0.4f), 0f, 0f, new Color(1f, 0.6f, 0.2f) * 2f));
        flame.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        // The moment it lights
        ParticleSystem kick = Burst("Ignition", motor.transform, glow, 1, 0f, 0.14f, 0f, 1.1f);
        ParticleSystem.MainModule km = kick.main;
        km.scalingMode = ParticleSystemScalingMode.Local;
        Colors(kick, 0f, C(1f, 0.62f, 0.25f, 0.6f), 1f, C(1f, 0.3f, 0.06f, 0f));
        ParticleSystem sparks = Burst("Ignition Sparks", motor.transform, glow, 14, 0f, R(0.15f, 0.35f), R(2f, 6f), R(0.03f, 0.06f));
        ParticleSystem.MainModule sm = sparks.main;
        sm.scalingMode = ParticleSystemScalingMode.Local;
        sm.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.ShapeModule cone = sparks.shape;
        cone.shapeType = ParticleSystemShapeType.Cone;
        cone.angle = 28f;
        cone.radius = 0.02f;
        sparks.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);     // (a cone points along +Z: this is -Y, backward)
        Colors(sparks, 0f, C(1f, 0.95f, 0.65f, 1f), 1f, C(1f, 0.35f, 0.08f, 0f));
        Streaks(sparks, 2f);

        ParticleSystem exhaust = Trail("Exhaust", motor.transform, 5f, R(0.5f, 0.95f), R(0f, 0.35f), R(0.28f, 0.5f));
        exhaust.transform.localPosition = new Vector3(0f, -1.2f, 0f);
        Colors(exhaust, 0f, C(1f, 0.72f, 0.4f, 0.6f), 0.12f, C(0.85f, 0.78f, 0.72f, 0.45f), 0.5f, C(0.78f, 0.75f, 0.74f, 0.25f), 1f, C(0.75f, 0.73f, 0.73f, 0f));
        Grow(exhaust, 0.35f, 1f);

        GameObject glowLight = new GameObject("Light");
        glowLight.transform.SetParent(motor.transform, false);
        glowLight.transform.localPosition = new Vector3(0f, -0.8f, 0f);
        Light l = glowLight.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.6f, 0.25f);
        l.intensity = 2.5f;
        l.range = 5f;
        l.shadows = LightShadows.None;

        motor.SetActive(false);
        rp.motor = motor;
        rp.flame = flame.transform;
        rp.exhaust = exhaust;
    }

    static bool BuildRocket(GameObject explosion)
    {
        Mesh mesh = SaveMesh(RocketMesh(), "Rocket");
        Material[] mats =
        {
            Solid("Rocket Red", new Color(0.80f, 0.13f, 0.09f), 0.1f, 0.6f, Color.black),
            Solid("Rocket Cream", Retro.Cream, 0f, 0.5f, Color.black),
            Solid("Rocket Brass", new Color(0.92f, 0.66f, 0.26f), 0.6f, 0.6f, Color.black),
            Solid("Rocket Navy", Retro.Navy, 0.1f, 0.5f, Color.black),
        };

        GameObject root = PrefabUtility.LoadPrefabContents(RocketPath);
        try
        {
            RocketProjectile rp = root.GetComponent<RocketProjectile>();
            MeshFilter mf = root.GetComponent<MeshFilter>();
            if (rp == null || mf == null) { Debug.LogError("[Fx] " + RocketPath + " has no RocketProjectile or no mesh."); return false; }
            mf.sharedMesh = mesh;
            root.GetComponent<MeshRenderer>().sharedMaterials = mats;
            rp.explosionEffect = explosion;
            BuildMotor(rp);
            root.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;     // smooth at any frame rate
            PrefabUtility.SaveAsPrefabAsset(root, RocketPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return true;
    }

    // ================================================================== previews
    /// <summary>Batch (with graphics): -executeMethod FxBuilder.PreviewBatch -previewOut dir. The effects at several moments.</summary>
    public static void PreviewBatch()
    {
        string dir = null;
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-previewOut") dir = args[i + 1];
        bool ok = false;
        try
        {
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene(SportsballMapBuilder.ScenePath, OpenSceneMode.Single);
            Random.InitState(3);

            GameObject rocket = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RocketPath));
            rocket.transform.SetPositionAndRotation(new Vector3(-6f, 1.6f, -20f), Quaternion.Euler(0f, 60f, 0f) * Quaternion.Euler(90f, 0f, 0f));
            for (int i = 0; i < 2; i++)
                SportsballMapBuilder.Shot(dir, "fx_rocket", new Vector3(-5.4f, 1.85f, -20.75f), rocket.transform.position, 45f);
            rocket.GetComponent<RocketProjectile>().motor.SetActive(true);
            foreach (ParticleSystem ps in rocket.GetComponentsInChildren<ParticleSystem>()) ps.Simulate(0.05f, false, true);
            SportsballMapBuilder.Shot(dir, "fx_rocket_lit", new Vector3(-5.4f, 1.85f, -20.75f), rocket.transform.position, 45f);
            Object.DestroyImmediate(rocket);

            GameObject cig = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CigarettePath));
            cig.transform.SetPositionAndRotation(new Vector3(-6f, 1.6f, -20f), Quaternion.Euler(-8f, 60f, 0f));
            SportsballMapBuilder.Shot(dir, "fx_cig", new Vector3(-5.5f, 1.75f, -20.45f), cig.transform.position, 45f);
            Object.DestroyImmediate(cig);

            GameObject gren = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(GrenadePath));
            gren.transform.SetPositionAndRotation(new Vector3(-6f, 1.6f, -20f), Quaternion.Euler(-25f, 20f, 18f));
            SportsballMapBuilder.Shot(dir, "fx_grenade", new Vector3(-5.6f, 1.75f, -20.35f), gren.transform.position, 45f);
            gren.transform.SetPositionAndRotation(new Vector3(-6f, 0.15f, -20f), Quaternion.Euler(0f, 40f, 80f));
            SportsballMapBuilder.Shot(dir, "fx_grenade_floor", new Vector3(-4.8f, 1.5f, -22.2f), gren.transform.position, 45f);
            Object.DestroyImmediate(gren);

            Vector3 at = new Vector3(-8f, 0.15f, -20f);
            foreach (float t in new[] { 0.05f, 0.15f, 0.4f, 1f, 4f, 7.9f })
            {
                GameObject pop = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/Cigarette Pop.prefab"), at, Quaternion.identity);
                pop.transform.localScale = Vector3.one * GameConstants.Ft(6f);
                Simulate(pop, t);
                GasSmoke s = GasSmoke.SpawnBall(at, GameConstants.Ft(7f), 8f);
                Run(s, t);
                SportsballMapBuilder.Shot(dir, "fx_cigsmoke_" + t.ToString("0.00"), at + new Vector3(1.5f, 1.6f, 7f), at + Vector3.up * 1f, 60f);
                if (t == 4f) SportsballMapBuilder.Shot(dir, "fx_cigsmoke_inside", at + new Vector3(0.4f, 1.6f, -0.4f), at + new Vector3(-2f, 2f, 10f), 70f);
                Object.DestroyImmediate(s.gameObject);
                Object.DestroyImmediate(pop);
            }

            foreach (float t in new[] { 0.03f, 0.1f, 0.22f, 0.45f, 0.9f })
            {
                GameObject e = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/Rocket Explosion.prefab"), at, Quaternion.identity);
                e.transform.localScale = Vector3.one * GameConstants.Ft(4f);
                Simulate(e, t);
                SportsballMapBuilder.Shot(dir, "fx_boom_" + t.ToString("0.00"), at + new Vector3(1f, 1.6f, 5f), at + Vector3.up * 0.8f, 50f);
                Object.DestroyImmediate(e);
            }

            foreach (float t in new[] { 0.05f, 0.15f, 0.4f, 0.8f, 3f, 5.9f })
            {
                GameObject pop = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/Gas Pop.prefab"), at, Quaternion.identity);
                pop.transform.localScale = Vector3.one * GameConstants.Ft(8f);
                Simulate(pop, t);
                GasSmoke s = GasSmoke.Spawn(at - Vector3.up * GasCloud.ColumnBaseDrop, GameConstants.Ft(5f), 30f, 6f);
                Run(s, t);
                SportsballMapBuilder.Shot(dir, "fx_gas_" + t.ToString("0.00"), at + new Vector3(1.5f, 1.6f, 9f), at + Vector3.up * 3.4f, 70f);
                if (t == 3f)
                {
                    SportsballMapBuilder.Shot(dir, "fx_gas_inside", at + new Vector3(0.4f, 1.6f, -0.4f), at + new Vector3(-2f, 2f, 10f), 70f);
                    SportsballMapBuilder.Shot(dir, "fx_gas_far", at + new Vector3(14f, 3f, 30f), at + Vector3.up * 12f, 70f);
                }
                Object.DestroyImmediate(s.gameObject);
                Object.DestroyImmediate(pop);
            }
            ok = true;
        }
        catch (System.Exception e) { Debug.LogException(e); }
        NetworkSetup.LeaveGameSceneOpen();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static void Simulate(GameObject go, float t)
    {
        go.GetComponent<ParticleSystem>().Simulate(t, true, true);
        foreach (FxFlash f in go.GetComponentsInChildren<FxFlash>())
        {
            float k = 1f - Mathf.Clamp01(t / f.life);
            f.GetComponent<Light>().intensity *= k * k;
        }
    }

    /// <summary>Runs the smoke for t seconds, as the game would.</summary>
    static void Run(GasSmoke s, float t)
    {
        const float dt = 1f / 60f;
        s.puffs.Simulate(0f, true, true);
        for (float at = 0f; at < t; at += dt)
        {
            s.Advance(dt);
            s.puffs.Simulate(dt, true, false);
        }
    }

    // ================================================================== self test
    /// <summary>The hitboxes are invisible, the smoke stays inside its own, the rocket has its model, blast and old collider.</summary>
    public static bool SelfTest()
    {
        bool ok = true;
        GameObject rocket = AssetDatabase.LoadAssetAtPath<GameObject>(RocketPath);
        RocketProjectile rp = rocket != null ? rocket.GetComponent<RocketProjectile>() : null;
        CapsuleCollider cap = rocket != null ? rocket.GetComponent<CapsuleCollider>() : null;
        Mesh mesh = rp != null ? rocket.GetComponent<MeshFilter>().sharedMesh : null;
        ok &= Check("the rocket has its model and explosion", mesh != null && mesh.name == "Rocket" && rp.explosionEffect != null, "");
        ok &= Check("the rocket's collider is unchanged (2 x 0.5 at 0.22)", cap != null && Mathf.Approximately(cap.height, 2f) &&
            Mathf.Approximately(cap.radius, 0.5f) && Mathf.Approximately(rocket.transform.localScale.x, 0.22f), "");
        ok &= Check("the explosion removes itself", rp != null && rp.explosionEffect != null &&
            rp.explosionEffect.GetComponent<ParticleSystem>().main.stopAction == ParticleSystemStopAction.Destroy, "");

        ok &= RocketFlight(rocket);

        GameObject cig = AssetDatabase.LoadAssetAtPath<GameObject>(CigarettePath);
        CapsuleCollider stick = cig != null ? cig.GetComponent<CapsuleCollider>() : null;
        ok &= Check("the cigarette has a model as big as its collider (0.5 x 0.03, along its flight)", stick != null && stick.direction == 2 &&
            Mathf.Approximately(stick.height, 0.5f) && Mathf.Approximately(stick.radius, 0.03f) &&
            Mathf.Abs(Extent(cig.transform).size.z - stick.height) < 0.01f, "");
        GameObject flapper = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/prefabs/Flapper.prefab");
        CigaretteWeapon cw = flapper != null ? flapper.GetComponentInChildren<CigaretteWeapon>(true) : null;
        ok &= Check("the Flapper throws it", cw != null && cig != null && cw.cigarettePrefab == cig, "");

        GameObject gren = AssetDatabase.LoadAssetAtPath<GameObject>(GrenadePath);
        SphereCollider ball = gren != null ? gren.GetComponent<SphereCollider>() : null;
        float widest = ball != null ? Extent(gren.GetComponent<GasGrenadeProjectile>().model.Find("Gas")).size.x * 0.5f * gren.GetComponent<GasGrenadeProjectile>().model.localScale.x : 0f;
        ok &= Check("the gas grenade is glass with gas inside, as big as its collider (a 0.15 m ball, as before)", ball != null && Mathf.Approximately(ball.radius, 0.15f) &&
            gren.transform.localScale == Vector3.one && widest > 0.08f && widest < 0.12f && SeeThrough(gren), "gas " + widest.ToString("F3") + " m");
        GasGrenadeLauncher gl = flapper != null ? flapper.GetComponentInChildren<GasGrenadeLauncher>(true) : null;
        ok &= Check("the Flapper throws that too", gl != null && gren != null && gl.grenadePrefab == gren, "");

        HeroLoadout flapperKit = flapper != null ? flapper.GetComponentInChildren<HeroLoadout>(true) : null;
        HeldGrenade inHand = flapper != null ? flapper.GetComponentInChildren<HeldGrenade>(true) : null;
        ok &= Check("the Flapper holds a gas grenade while it is equipped", inHand != null && inHand.model != null && flapperKit.primaryWeaponModel == inHand.gameObject &&
            inHand.GetComponentInParent<Camera>(true) != null && inHand.GetComponentsInChildren<Collider>(true).Length == 0, "");
        SmokedCigarette mouth = cw != null ? cw.smoked : null;
        ok &= Check("the Flapper has a cigarette to smoke", mouth != null && mouth.body != null && mouth.paper != null && mouth.tip != null && mouth.wisp != null &&
            mouth.GetComponentInParent<Camera>(true) != null && mouth.GetComponentsInChildren<Collider>(true).Length == 0, "");

        GameObject rangerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/prefabs/Ranger.prefab");
        HeldRayBurster pistol = rangerPrefab != null ? rangerPrefab.GetComponentInChildren<HeldRayBurster>(true) : null;
        RayBurster burster = rangerPrefab != null ? rangerPrefab.GetComponentInChildren<RayBurster>(true) : null;
        ok &= Check("the Ranger holds a Ray Burster while it is equipped, and its rays leave the muzzle", pistol != null && burster != null && pistol.muzzle != null &&
            rangerPrefab.GetComponentInChildren<HeroLoadout>(true).secondaryWeaponModel == pistol.gameObject && burster.firePoint == pistol.muzzle &&
            pistol.GetComponentInParent<Camera>(true) != null && pistol.GetComponentsInChildren<Collider>(true).Length == 0, "");

        KunaiZone zone = KunaiZone.Spawn(Vector3.zero, null, 0.46f, 10f, null, 0.2f);
        ok &= Check("the kunai's zone is invisible", zone.GetComponentsInChildren<Renderer>().Length == 0, "");
        Object.DestroyImmediate(zone.gameObject);

        Vector3 far = new Vector3(500f, 500f, 500f);
        GasCloud cloud = GasCloud.Spawn(far, 1.5f, 6f, null, 15f, 0f, 0f, 0f, "gas", true, 8f);
        ok &= Check("the gas grenade's hitbox is invisible", cloud.GetComponentsInChildren<Renderer>().Length == 0, "");
        Object.DestroyImmediate(cloud.gameObject);
        cloud = GasCloud.Spawn(far, GameConstants.Ft(7f), 8f, null, 0f, 0.15f, 10f, 0.05f, "cigarette");
        ok &= Check("the cigarette's hitbox is invisible", cloud.GetComponentsInChildren<Renderer>().Length == 0, "");
        Object.DestroyImmediate(cloud.gameObject);
        foreach (GasSmoke s in Object.FindObjectsByType<GasSmoke>(FindObjectsSortMode.None)) Object.DestroyImmediate(s.gameObject);
        ok &= BallSmoke(far);

        // Tall, under a ceiling, and cramped
        foreach (float height in new[] { 30f, 6f, 1.5f })
        {
            float radius = GameConstants.Ft(5f), worst = 0f, highest = 0f, dt = 1f / 50f;
            GasSmoke s = GasSmoke.Spawn(far, radius, height, 6f);
            if (s == null) { ok &= Check("the gas smoke's prefab exists (Raygun Rush > Build Weapon Effects)", false, ""); break; }
            s.puffs.Simulate(0f, true, true);
            ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[900];
            int most = 0, left = 0;
            for (float t = 0f; t < 6.4f; t += dt)
            {
                s.Advance(dt);
                s.puffs.Simulate(dt, true, false);
                left = s.puffs.GetParticles(buffer);
                most = Mathf.Max(most, left);
                for (int i = 0; i < left; i++)
                {
                    float reach = buffer[i].GetCurrentSize(s.puffs) * GasSmoke.Filled;
                    Vector3 p = buffer[i].position;
                    worst = Mathf.Max(worst, new Vector2(p.x, p.z).magnitude + reach);
                    highest = Mathf.Max(highest, p.y + reach);
                }
            }
            ok &= Check("gas smoke fills a " + height + " m column and stays inside it", most > 5 && most < 900 && left == 0 &&
                worst <= radius * 1.03f && highest <= height * 1.03f && highest > height * 0.85f,
                most + " puffs, reach " + worst.ToString("F2") + " of " + radius.ToString("F2") + " m, top " + highest.ToString("F1") + ", left " + left);
            Object.DestroyImmediate(s.gameObject);
        }
        return ok;
    }

    static bool SeeThrough(GameObject model)
    {
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            foreach (Material m in r.sharedMaterials)
                if (m != null && m.renderQueue >= (int)RenderQueue.Transparent && m.GetColor("_BaseColor").a < 0.6f) return true;
        return false;
    }

    /// <summary>The cigarette's smoke: lying on a floor, it fills its ball above it and never leaves it.</summary>
    static bool BallSmoke(Vector3 at)
    {
        float radius = GameConstants.Ft(7f), worst = 0f, full = 0f, lowest = 0f, dt = 1f / 50f;
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = at - Vector3.up * 0.6f;      // its top 0.1 m under the cloud's middle
        floor.transform.localScale = new Vector3(10f, 1f, 10f);
        Physics.SyncTransforms();
        GasSmoke s = GasSmoke.SpawnBall(at, radius, 8f);
        int most = 0, left = 0;
        if (s != null)
        {
            s.puffs.Simulate(0f, true, true);
            ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[300];
            for (float t = 0f; t < 8.4f; t += dt)
            {
                s.Advance(dt);
                s.puffs.Simulate(dt, true, false);
                left = s.puffs.GetParticles(buffer);
                most = Mathf.Max(most, left);
                for (int i = 0; i < left; i++)
                {
                    float reach = buffer[i].position.magnitude + buffer[i].GetCurrentSize(s.puffs) * GasSmoke.Filled;
                    worst = Mathf.Max(worst, reach);
                    lowest = Mathf.Min(lowest, buffer[i].position.y);
                    if (t < 0.7f) full = Mathf.Max(full, reach);
                }
            }
            Object.DestroyImmediate(s.gameObject);
        }
        Object.DestroyImmediate(floor);
        return Check("cigarette smoke swells to its hitbox, stays inside it and above the floor", most > 20 && most < 250 && left == 0 &&
            worst <= radius * 1.03f && full > radius * 0.75f && lowest > -0.15f, most + " puffs, reach " + worst.ToString("F2") + " of " +
            radius.ToString("F2") + " m (" + full.ToString("F2") + " within 0.7 s), lowest " + lowest.ToString("F2") + ", left " + left);
    }

    /// <summary>Out of the tube, hop, ignition, faster and faster, on the line it was aimed along, and through nobody.</summary>
    static bool RocketFlight(GameObject prefab)
    {
        bool ok = true;
        Vector3 from = new Vector3(500f, 500f, 500f), dir = new Vector3(0.3f, 0.2f, 1f).normalized;
        GameObject go = Object.Instantiate(prefab, from, Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f));
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            RocketProjectile r = go.GetComponent<RocketProjectile>();
            Rigidbody rb = go.GetComponent<Rigidbody>();
            ok &= Check("the rocket leaves the tube with its motor off", r.motor != null && !r.motor.activeSelf && r.flame != null && r.exhaust != null, "");
            r.Launch(dir, 10f);
            float hop = 0f, off = 0f, lit = -1f, last = 0f, dt = 0.02f, t20 = -1f;
            bool slower = false;
            for (int i = 0; i < 100; i++)
            {
                r.Step(dt);
                Vector3 v = rb.linearVelocity;
                if (r.Ignited)
                {
                    if (lit < 0f) lit = i * dt;
                    else if (v.magnitude <= last) slower = true;
                    last = v.magnitude;
                }
                go.transform.position += v * dt;
                Vector3 d = go.transform.position - from;
                float side = (d - dir * Vector3.Dot(d, dir)).magnitude;
                if (r.Ignited) off = Mathf.Max(off, side); else hop = Mathf.Max(hop, side);
                if (t20 < 0f && Vector3.Dot(d, dir) >= 20f) t20 = (i + 1) * dt;
            }
            ok &= Check("it hops, then lights after " + r.ignitionDelay + " s", hop > 0.05f && hop < 0.2f && Mathf.Abs(lit - r.ignitionDelay) < 0.021f &&
                r.motor.activeSelf, "hop " + (hop * 100f).ToString("F0") + " cm, lit at " + lit.ToString("F2") + " s");
            ok &= Check("it keeps speeding up", !slower && last > 70f, last.ToString("F0") + " m/s after 2 s, 20 m in " + t20.ToString("F2") + " s");
            ok &= Check("it flies where it was aimed", off < 0.01f, (off * 100f).ToString("F1") + " cm off");

            // Less than one physics step away, thinner than the step is long
            wall.transform.position = go.transform.position + dir * 1.2f;
            wall.transform.rotation = Quaternion.LookRotation(dir);
            wall.transform.localScale = new Vector3(2f, 2f, 0.1f);
            Physics.SyncTransforms();
            RaycastHit hit;
            ok &= Check("at full speed it doesn't pass through a thin wall", r.HitsWithin(dt, out hit) && hit.collider.gameObject == wall,
                (last * dt).ToString("F1") + " m per step");
            r.SetShooter(wall);
            ok &= Check("...but ignores whoever fired it", !r.HitsWithin(dt, out hit), "");
        }
        finally
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(wall);
        }
        return ok;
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
