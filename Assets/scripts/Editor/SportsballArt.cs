#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The look of the Sportsball map (used by SportsballMapBuilder): the menu poster's palette (Retro) on the
/// shared arena, textured surfaces, court markings, wall signs and portholes. The domed Martian city around it,
/// the sky and the light are SportsballCity's.
/// It has its own materials ("Sportsball ..."), so the King of the Hill map is not affected.
/// Everything here is decoration without collision, except the sloped spawn roofs (a ball landing there
/// rolls back into play) and the invisible barriers above the walls (players can't fly out).
/// </summary>
public static class SportsballArt
{
    const string Dir = MapPrefabBuilder.Dir + "/Materials/";
    const int IgnoreRaycast = 2;   // the ball, and sound, ignore this layer; players collide with it

    internal static Material navy, glow, netSide, netRoof, line, neonRed, neonBlue;
    static Material pilaster, redLine, blueLine, deck;
    static Mesh porthole;

    // ================================================================== materials, light and sky
    /// <summary>Before the geometry: swaps the arena's materials and lighting for Sportsball's.</summary>
    internal static void Look()
    {
        KothMapBuilder.floorMat = KothMapBuilder.Mat("Sportsball Floor", new Color(0.25f, 0.37f, 0.43f));
        KothMapBuilder.wallMat = KothMapBuilder.Mat("Sportsball Wall", new Color(0.80f, 0.74f, 0.63f));
        KothMapBuilder.coverMat = KothMapBuilder.Mat("Sportsball Cover", new Color(0.50f, 0.58f, 0.63f));
        KothMapBuilder.hillMat = KothMapBuilder.Mat("Sportsball Hill", new Color(0.66f, 0.61f, 0.52f));
        KothMapBuilder.redMat = KothMapBuilder.Mat("Sportsball Red", new Color(0.64f, 0.13f, 0.11f));
        KothMapBuilder.blueMat = KothMapBuilder.Mat("Sportsball Blue", new Color(0.12f, 0.33f, 0.74f));
        KothMapBuilder.trimMat = KothMapBuilder.Mat("Sportsball Trim", new Color(0.97f, 0.70f, 0.14f));

        navy = KothMapBuilder.Mat("Sportsball Navy", Retro.Navy);
        line = KothMapBuilder.Mat("Sportsball Court Line", Retro.Cream);
        redLine = KothMapBuilder.Mat("Sportsball Court Red", new Color(0.80f, 0.27f, 0.20f));
        blueLine = KothMapBuilder.Mat("Sportsball Court Blue", new Color(0.25f, 0.50f, 0.90f));
        pilaster = KothMapBuilder.Mat("Sportsball Pilaster", new Color(0.46f, 0.50f, 0.50f));
        glow = Emissive("Sportsball Glow", Retro.Mustard, Retro.Glow * 1.3f);

        neonRed = Emissive("Sportsball Neon Red", new Color(1f, 0.25f, 0.15f), new Color(1f, 0.16f, 0.08f) * 3f);
        neonBlue = Emissive("Sportsball Neon Blue", new Color(0.2f, 0.5f, 1f), new Color(0.10f, 0.38f, 1f) * 3f);
        porthole = null;

        Texture2D net = NetTexture();
        netSide = NetMat("Sportsball Net Side", net, new Vector2(7f, 11f));
        netRoof = NetMat("Sportsball Net Roof", net, new Vector2(18f, 9f));

        deck = KothMapBuilder.Mat("Sportsball Deck", Color.white);
        SportsballCity.Look(KothMapBuilder.sun);
        SportsballCity.ArenaSurfaces(KothMapBuilder.floorMat, KothMapBuilder.wallMat, deck, KothMapBuilder.coverMat, KothMapBuilder.hillMat,
            KothMapBuilder.redMat, KothMapBuilder.blueMat);
    }

    internal static Material Emissive(string name, Color color, Color emission)
    {
        Material m = KothMapBuilder.Mat(name, color);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor("_EmissionColor", emission);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material NetMat(string name, Texture2D tex, Vector2 tiling)
    {
        Material m = KothMapBuilder.Mat(name, Retro.Cream);
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", tiling);
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.4f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.SetOverrideTag("RenderType", "TransparentCutout");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ================================================================== textures (drawn here, saved as PNGs)
    static Texture2D SaveTexture(string name, int w, int h, System.Func<int, int, Color> pixel, bool mips, bool alpha, TextureWrapMode wrapV)
    {
        string path = Dir + name + ".png";
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) px[y * w + x] = pixel(x, y);
        t.SetPixels(px);
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.sRGBTexture = true;
        imp.mipmapEnabled = mips;
        imp.alphaIsTransparency = alpha;
        imp.mipMapsPreserveCoverage = alpha;
        imp.alphaTestReferenceValue = 0.4f;
        imp.wrapModeU = TextureWrapMode.Repeat;
        imp.wrapModeV = wrapV;
        imp.anisoLevel = 4;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Texture2D NetTexture()
    {
        return SaveTexture("Sportsball Net", 64, 64, (x, y) =>
        {
            bool cord = x < 5 || x >= 59 || y < 5 || y >= 59;
            return new Color(1f, 1f, 1f, cord ? 1f : 0f);
        }, true, true, TextureWrapMode.Repeat);
    }

    /// <summary>Cream with an orange belt, navy edges and seams: you can see it spin, and it stands out against the orange sky.</summary>
    internal static Texture2D BallTexture()
    {
        Color orange = new Color(0.95f, 0.43f, 0.10f);
        return SaveTexture("Sportsball Ball", 512, 256, (x, y) =>
        {
            float v = Mathf.Abs((y + 0.5f) / 256f - 0.5f);
            if (v < 0.075f) return orange;
            if (v < 0.12f) return Retro.Navy;
            float seam = Mathf.Repeat((x + 0.5f) / 512f * 4f, 1f);
            return seam < 0.09f ? Retro.Navy : Retro.Cream;
        }, true, false, TextureWrapMode.Clamp);
    }

    // ================================================================== dressing
    internal static void Dress()
    {
        Transform level = KothMapBuilder.geoRoot;
        Transform art = new GameObject("Arena Dressing").transform;
        KothMapBuilder.geoRoot = art;
        try
        {
            CoverCaps(level);
            Reskin(level);
            Centre();
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? 1f : -1f;
                int team = side == 0 ? TeamMember.Red : TeamMember.Blue;
                Half(TeamMember.NameOf(team), s, side == 0 ? KothMapBuilder.redMat : KothMapBuilder.blueMat, side == 0 ? redLine : blueLine);
            }
            SportsballLandmarks.Build();
            Barriers();
            SportsballCity.Build();
        }
        finally { KothMapBuilder.geoRoot = level; }
    }

    /// <summary>A mustard lid on every crate and cover wall, so their tops read from a distance.</summary>
    static void CoverCaps(Transform level)
    {
        foreach (MeshRenderer r in level.GetComponentsInChildren<MeshRenderer>())
        {
            if (r.sharedMaterial != KothMapBuilder.coverMat) continue;
            Vector3 size = r.transform.localScale, c = r.transform.position;
            Flat(r.name + " Cap", new Vector3(c.x, c.y + size.y * 0.5f - 0.04f, c.z), new Vector3(size.x + 0.06f, 0.1f, size.z + 0.06f), KothMapBuilder.trimMat);
            float foot = Mathf.Min(0.2f, size.y * 0.2f);
            Flat(r.name + " Foot", new Vector3(c.x, c.y - size.y * 0.5f + foot * 0.5f, c.z), new Vector3(size.x + 0.04f, foot, size.z + 0.04f), navy);
        }
    }

    static void Centre()
    {
        // The hill's top: a navy plate with a mustard edge, a ring and a star where the ball drops
        Flat("Centre Plate", new Vector3(0f, 1.2225f, 0f), new Vector3(13.4f, 0.015f, 13.4f), navy);
        MeshObject("Centre Ring", Annulus(3.3f, 3.6f, 0f, 360f), new Vector3(0f, 1.24f, 0f), Quaternion.identity, line);
        MeshObject("Centre Star", Star(8, 2.7f, 0.8f), new Vector3(0f, 1.24f, 0f), Quaternion.identity, KothMapBuilder.trimMat);
        MeshObject("Centre Dot", Annulus(0f, 0.55f, 0f, 360f), new Vector3(0f, 1.25f, 0f), Quaternion.identity, line);
        // On the ground: halfway line and circle around the hill
        MeshObject("Centre Circle", Annulus(13f, 13.25f, 0f, 360f), new Vector3(0f, 0.012f, 0f), Quaternion.identity, line);
        Flat("Halfway Line W", new Vector3(-20.6f - W * 0.5f, 0.006f, 0f), new Vector3(14.7f + W, 0.012f, 0.25f), line);
        Flat("Halfway Line E", new Vector3(20.6f + W * 0.5f, 0.006f, 0f), new Vector3(14.7f + W, 0.012f, 0.25f), line);
    }

    /// <summary>One team's half, in Red's coordinates (P turns them 180° for Blue).</summary>
    static void Half(string team, float s, Material teamMat, Material lineMat)
    {
        Quaternion faceField = Quaternion.Euler(s > 0f ? 90f : -90f, 0f, 0f);    // a flat mesh turned to face the middle
        float yawField = s > 0f ? 180f : 0f;                                    // text facing the middle

        // Court: the goal's area in the team's colour, a line across in front of the spawn
        MeshObject(team + " Goal Area", Annulus(4.3f, 4.55f, 0f, 180f), P(-16f, 0.012f, -35.15f - L, s), Yaw(s), lineMat);
        // (not across the mouth: the goal has its own line there)
        Flat(team + " Goal Area Line L", P(-19.425f, 0.006f, -35.15f - L, s), new Vector3(2.25f, 0.012f, 0.25f), lineMat);
        Flat(team + " Goal Area Line R", P(-12.575f, 0.006f, -35.15f - L, s), new Vector3(2.25f, 0.012f, 0.25f), lineMat);
        Flat(team + " Team Line", P(0f, 0.006f, -30f - L, s), new Vector3(56f + 2f * W, 0.012f, 0.25f), lineMat);

        // Spawn: the roof slopes to the field, so the ball rolls back into play
        GameObject roof = MeshObject(team + " Roof Slope", Wedge(26f, 7.3f, 1.8f), P(0f, 6.5f, -44.7f - L, s), Yaw(s), teamMat);
        MeshCollider mc = roof.AddComponent<MeshCollider>();
        mc.convex = true;
        mc.sharedMesh = roof.GetComponent<MeshFilter>().sharedMesh;
        Flat(team + " Platform Edge", P(0f, 1.9f, -38.98f - L, s), new Vector3(24f, 0.16f, 0.06f), KothMapBuilder.trimMat);
        Flat(team + " Fascia Edge", P(0f, 6.08f, -44.68f - L, s), new Vector3(26f, 0.12f, 0.06f), KothMapBuilder.trimMat);
        Text(team + " Spawn Name", team.ToUpperInvariant() + " TEAM", 16f, P(0f, 4.6f, -51.9f - L, s), yawField, Retro.Cream);

        // End wall: skirting, a stripe, pilasters, the team's name and a star
        Flat(team + " End Skirting", P(0f, 0.4f, -51.98f - L, s), new Vector3(56f + 2f * W, 0.8f, 0.08f), navy);
        Flat(team + " End Stripe", P(0f, 9.3f, -51.98f - L, s), new Vector3(56f + 2f * W, 0.35f, 0.08f), KothMapBuilder.trimMat);
        Flat(team + " End Cap", P(0f, 10.08f, -52.5f - L, s), new Vector3(58.2f + 2f * W, 0.2f, 1.2f), navy);
        foreach (float x in new[] { -27.6f - W, -14f, 14f, 27.6f + W })
            Flat(team + " End Pilaster " + x, P(x, 5f, -51.96f - L, s), new Vector3(0.8f, 10f, 0.14f), pilaster);
        Text(team + " Wall Name", team.ToUpperInvariant(), 26f, P(22f + W * 0.5f, 5.6f, -51.9f - L, s), yawField, Retro.Cream);
        MeshObject(team + " Wall Star", Star(12, 2.3f, 0.95f), P(-20.7f - W * 0.5f, 6f, -51.92f - L, s), faceField, line);
        MeshObject(team + " Wall Star Dot", Annulus(0f, 0.6f, 0f, 360f), P(-20.7f - W * 0.5f, 6f, -51.9f - L, s), faceField, KothMapBuilder.trimMat);

        // Neon along the top of the end wall
        Tube(team + " End Neon", P(-28f - W, 9.75f, -51.9f - L, s), P(28f + W, 9.75f, -51.9f - L, s), 0.07f, s > 0f ? neonRed : neonBlue);

        // Backboard frame
        Flat(team + " Board Top", P(0f, 18.08f, -52.45f - L, s), new Vector3(9.3f, 0.2f, 1.15f), KothMapBuilder.trimMat);
        Flat(team + " Board Edge L", P(-4.5f, 14f, -52.45f - L, s), new Vector3(0.2f, 8f, 1.15f), KothMapBuilder.trimMat);
        Flat(team + " Board Edge R", P(4.5f, 14f, -52.45f - L, s), new Vector3(0.2f, 8f, 1.15f), KothMapBuilder.trimMat);

        // Both side walls along this half: the stripe shows whose half you are in
        foreach (float wall in new[] { -1f, 1f })
        {
            string n = team + (wall < 0f ? " Side A" : " Side B");
            Flat(n + " Skirting", P((27.98f + W) * wall, 0.4f, -26f - L * 0.5f, s), new Vector3(0.08f, 0.8f, 52f + L), navy);
            Flat(n + " Stripe", P((27.98f + W) * wall, 9.3f, -26f - L * 0.5f, s), new Vector3(0.08f, 0.6f, 52f + L), teamMat);
            Flat(n + " Cap", P((28.5f + W) * wall, 10.08f, -26.5f - L * 0.5f, s), new Vector3(1.2f, 0.2f, 53f + L), navy);
            Tube(n + " Neon", P((27.9f + W) * wall, 9.75f, 0f, s), P((27.9f + W) * wall, 9.75f, -52f - L, s), 0.07f, s > 0f ? neonRed : neonBlue);
            foreach (float z in L > 0f ? new[] { -53f, -40f, -27f, -14f } : new[] { -41f, -28f, -14f })
                Flat(n + " Pilaster " + z, P((27.96f + W) * wall, 5f, z, s), new Vector3(0.14f, 10f, 0.8f), pilaster);
            foreach (float z in L > 0f ? new[] { -18.3f, -22.7f, -31.3f, -35.7f, -44.3f, -48.7f, -56.3f, -60.7f } : new[] { -18.7f, -23.3f, -32.3f, -36.7f, -44.5f, -48.5f })
                Porthole(n + " Porthole " + z, P((27.97f + W) * wall, 7.1f, z, s), Quaternion.Euler(0f, wall * s > 0f ? -90f : 90f, 0f));
        }

        // The name of the game above the catwalk, in the middle of one long wall (Blue's copy is on the other)
        Flat(team + " Sign Edge", P(27.95f + W, 6.8f, 0f, s), new Vector3(0.10f, 3.3f, 20.3f), KothMapBuilder.trimMat);
        Flat(team + " Sign", P(27.92f + W, 6.8f, 0f, s), new Vector3(0.12f, 3f, 20f), navy);
        Text(team + " Sign Text", "SPORTSBALL", 22f, P(27.83f + W, 6.8f, 0f, s), s > 0f ? 90f : -90f, Retro.Mustard);
    }

    /// <summary>A round window: a brass ring with rivets around lit glass, facing its +Z.</summary>
    static void Porthole(string name, Vector3 pos, Quaternion facing)
    {
        if (porthole == null)
        {
            MeshKit k = new MeshKit();
            k.Slot(0).Lathe(Vector3.zero, MeshKit.Pts(0.95f, 0f, 0.95f, 0.07f, 0.88f, 0.12f, 0.74f, 0.12f, 0.68f, 0.04f), 36);
            for (int i = 0; i < 10; i++) k.Slot(0).Ball(Polar(0.82f, i * 36f) + Vector3.up * 0.12f, 0.045f, 1f, 8);
            k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(0.70f, 0.04f, 0.35f, 0.07f, 0f, 0.08f), 36);
            porthole = k.Done("Porthole");
        }
        GameObject go = MeshObject(name, porthole, pos, facing * Quaternion.Euler(90f, 0f, 0f), SportsballCity.gold);
        go.GetComponent<MeshRenderer>().sharedMaterials = new[] { SportsballCity.gold, SportsballCity.tealGlow };
    }

    static void Tube(string name, Vector3 a, Vector3 b, float radius, Material mat)
    {
        MeshKit k = new MeshKit();
        k.Tube(new[] { a, b }, radius, 8);
        MeshObject(name, k.Done(name), Vector3.zero, Quaternion.identity, mat);
    }

    /// <summary>
    /// Gives the arena's blocks meshes measured in metres, so the textures keep their size on every block, and
    /// bevelled edges on the cover. The collision stays exactly the same box.
    /// </summary>
    static void Reskin(Transform level)
    {
        foreach (BoxCollider box in level.GetComponentsInChildren<BoxCollider>())
        {
            MeshFilter mf = box.GetComponent<MeshFilter>();
            MeshRenderer r = box.GetComponent<MeshRenderer>();
            if (mf == null || r == null || box.size != Vector3.one) continue;
            Vector3 size = box.transform.localScale;
            MeshKit k = new MeshKit();
            k.Box(size, r.sharedMaterial == KothMapBuilder.coverMat ? 0.06f : 0f);
            mf.sharedMesh = k.Done(box.name, true);
            box.transform.localScale = Vector3.one;
            box.size = size;
            if (r.sharedMaterial == KothMapBuilder.wallMat && !box.name.StartsWith("Wall ")) r.sharedMaterial = deck;
        }
        // The thin floor laid over each spawn platform continues the ground's pattern
        foreach (MeshRenderer r in level.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.name.EndsWith("Spawn Floor")) continue;
            Vector3 size = r.transform.localScale;
            MeshKit k = new MeshKit();
            k.Box(size);
            r.GetComponent<MeshFilter>().sharedMesh = k.Done(r.name, true);
            r.transform.localScale = Vector3.one;
        }
    }

    /// <summary>Invisible walls on top of the arena's, for players only: no flying out with a charge or a rocket jump.</summary>
    static void Barriers()
    {
        Transform root = new GameObject("Player Barriers").transform;
        root.SetParent(KothMapBuilder.geoRoot, false);
        const float bottom = 10f, height = 120f;
        Barrier(root, "Barrier West", new Vector3(-28.5f - W, bottom + height * 0.5f, 0f), new Vector3(1f, height, 106f + 2f * L));
        Barrier(root, "Barrier East", new Vector3(28.5f + W, bottom + height * 0.5f, 0f), new Vector3(1f, height, 106f + 2f * L));
        Barrier(root, "Barrier South", new Vector3(0f, bottom + height * 0.5f, -52.5f - L), new Vector3(58f + 2f * W, height, 1f));
        Barrier(root, "Barrier North", new Vector3(0f, bottom + height * 0.5f, 52.5f + L), new Vector3(58f + 2f * W, height, 1f));
    }

    static void Barrier(Transform root, string name, Vector3 center, Vector3 size)
    {
        GameObject go = new GameObject(name) { layer = IgnoreRaycast };
        go.transform.SetParent(root, false);
        go.transform.position = center;
        go.AddComponent<BoxCollider>().size = size;
    }

    // ================================================================== pieces
    static Vector3 P(float x, float y, float z, float s) { return KothMapBuilder.P(x, y, z, s); }
    static float L { get { return KothMapBuilder.L; } }
    static float W { get { return KothMapBuilder.W; } }
    static Quaternion Yaw(float s) { return Quaternion.Euler(0f, s > 0f ? 0f : 180f, 0f); }

    static GameObject Flat(string name, Vector3 center, Vector3 size, Material mat)
    {
        GameObject go = KothMapBuilder.Block(name, center, size, mat, false);
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static void Round(string name, PrimitiveType type, Vector3 center, Vector3 scale, Material mat)
    {
        KothMapBuilder.Shape(name, type, center, scale, mat, false).GetComponent<Renderer>().shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    internal static void Text(string name, string text, float size, Vector3 pos, float yaw, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(KothMapBuilder.geoRoot, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(20f, 4f);
        t.color = color;
        t.fontStyle = FontStyles.Bold;
        t.characterSpacing = 6f;
    }

    /// <summary>The burst behind a hoop.</summary>
    internal static void BackboardStar(string name, Vector3 pos, float s, Material mat)
    {
        MeshObject(name, Star(16, 2.7f, 1.95f), pos, Quaternion.Euler(s > 0f ? 90f : -90f, 0f, 0f), mat);
    }

    /// <summary>A smooth upright ring (its axis along Z).</summary>
    internal static void Ring(string name, Vector3 pos, float radius, float tube, Material mat)
    {
        MeshObject(name, Torus(radius, tube), pos, Quaternion.identity, mat);
    }

    internal static GameObject MeshObject(string name, Mesh mesh, Vector3 pos, Quaternion rot, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(KothMapBuilder.geoRoot, false);
        go.transform.SetPositionAndRotation(pos, rot);
        mesh.name = name;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    // ================================================================== meshes
    class Builder
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<int> t = new List<int>();

        /// <summary>A triangle seen from the side its normals point to, whatever order the corners come in.</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
        {
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), na + nb + nc) < 0f;
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            n.Add(na); n.Add(nb); n.Add(nc);
            t.Add(i); t.Add(flip ? i + 2 : i + 1); t.Add(flip ? i + 1 : i + 2);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal) { Tri(a, b, c, normal, normal, normal); }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            Tri(a, b, c, normal);
            Tri(a, c, d, normal);
        }

        public Mesh Done()
        {
            Mesh m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, v.ConvertAll(p => new Vector2(p.x, p.z)));
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    internal static Vector3 Polar(float radius, float degrees)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
    }

    /// <summary>A flat ring (or part of one, or a disc with inner 0) lying on the ground, facing up.</summary>
    internal static Mesh Annulus(float inner, float outer, float from, float to)
    {
        Builder b = new Builder();
        int n = Mathf.Max(8, Mathf.CeilToInt((to - from) / 360f * 72f));
        for (int i = 0; i < n; i++)
        {
            float a0 = Mathf.Lerp(from, to, i / (float)n), a1 = Mathf.Lerp(from, to, (i + 1) / (float)n);
            b.Tri(Polar(inner, a0), Polar(outer, a0), Polar(outer, a1), Vector3.up);
            if (inner > 0f) b.Tri(Polar(inner, a0), Polar(outer, a1), Polar(inner, a1), Vector3.up);
        }
        return b.Done();
    }

    internal static Mesh Star(int points, float outer, float inner)
    {
        Builder b = new Builder();
        float step = 360f / points;
        for (int i = 0; i < points; i++)
        {
            float a = 90f + i * step;
            b.Tri(Vector3.zero, Polar(inner, a - step * 0.5f), Polar(outer, a), Vector3.up);
            b.Tri(Vector3.zero, Polar(outer, a), Polar(inner, a + step * 0.5f), Vector3.up);
        }
        return b.Done();
    }

    static Mesh Torus(float radius, float tube)
    {
        const int around = 48, section = 10;
        Builder b = new Builder();
        System.Func<int, int, Vector3> normal = (i, j) =>
        {
            float a = i * Mathf.PI * 2f / around, c = j * Mathf.PI * 2f / section;
            return new Vector3(Mathf.Cos(a) * Mathf.Cos(c), Mathf.Sin(a) * Mathf.Cos(c), Mathf.Sin(c));
        };
        System.Func<int, int, Vector3> point = (i, j) =>
        {
            float a = i * Mathf.PI * 2f / around;
            return new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius + normal(i, j) * tube;
        };
        for (int i = 0; i < around; i++)
            for (int j = 0; j < section; j++)
            {
                b.Tri(point(i, j), point(i + 1, j), point(i + 1, j + 1), normal(i, j), normal(i + 1, j), normal(i + 1, j + 1));
                b.Tri(point(i, j), point(i + 1, j + 1), point(i, j + 1), normal(i, j), normal(i + 1, j + 1), normal(i, j + 1));
            }
        return b.Done();
    }

    /// <summary>A roof wedge: its front edge at the origin along X, rising by height over depth toward -Z.</summary>
    static Mesh Wedge(float width, float depth, float height)
    {
        float x = width * 0.5f;
        Vector3 fl = new Vector3(-x, 0f, 0f), fr = new Vector3(x, 0f, 0f);
        Vector3 bl = new Vector3(-x, 0f, -depth), br = new Vector3(x, 0f, -depth);
        Vector3 tl = new Vector3(-x, height, -depth), tr = new Vector3(x, height, -depth);
        Builder b = new Builder();
        b.Quad(fl, fr, tr, tl, new Vector3(0f, depth, height).normalized);
        b.Quad(fl, fr, br, bl, Vector3.down);
        b.Quad(bl, br, tr, tl, Vector3.back);
        b.Tri(fl, bl, tl, Vector3.left);
        b.Tri(fr, br, tr, Vector3.right);
        return b.Done();
    }
}
#endif
