#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// What surrounds the Sportsball arena: a raygun-gothic city under a glass dome on Mars.
///  - the sky: butterscotch dust, a small pale sun with the blue glow dust gives it, Phobos and Deimos
///  - the dome: steel ribs and glass over everything, rust-red mesas outside it
///  - the city, after the pulp covers (Frank R. Paul's ribbed gold towers with glowing globes, tubes between
///    them) and the Space Age (saucers on stalks, crossed parabolas, rockets, starbursts)
/// Also the arena's surface textures. All of it is drawn in code, has no collision, and is the same seen from
/// either team's side (everything is placed twice, turned 180°).
/// </summary>
public static class SportsballCity
{
    const string Dir = MapPrefabBuilder.Dir + "/Materials/";
    internal const float DomeRadius = 250f, DomeHeight = 175f;

    internal static readonly Color Haze = new Color(0.91f, 0.64f, 0.45f);
    /// <summary>Toward the sun; the key light comes from here. Straight across the field, so neither team faces it.</summary>
    internal static readonly Vector3 Sun = new Vector3(Mathf.Cos(46f * Mathf.Deg2Rad), Mathf.Sin(46f * Mathf.Deg2Rad), 0f);

    internal static Material gold, chrome, ivory, crimson, teal, steel, globe, glass, lampGlow, tealGlow;
    internal static Material winIvory;
    static Material winGold, winTeal, winCrimson, domeGlass, sand, strata, plaza, road;

    // ================================================================== noise
    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
        }
    }

    /// <summary>Smooth noise that repeats every period cells (x and y in cells).</summary>
    static float Noise(float x, float y, int period, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        System.Func<int, int, float> h = (i, j) => Hash((i % period + period) % period, (j % period + period) % period, seed);
        return Mathf.Lerp(Mathf.Lerp(h(x0, y0), h(x0 + 1, y0), fx), Mathf.Lerp(h(x0, y0 + 1), h(x0 + 1, y0 + 1), fx), fy);
    }

    /// <summary>Layered noise over a 0..1 tile.</summary>
    static float Fbm(float u, float v, int cells, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, total = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * Noise(u * cells, v * cells, cells, seed + i);
            total += amp;
            amp *= 0.5f;
            cells *= 2;
        }
        return sum / total;
    }

    static float Noise3(Vector3 p, int seed)
    {
        int z = Mathf.FloorToInt(p.z);
        float f = p.z - z;
        f = f * f * (3f - 2f * f);
        return Mathf.Lerp(Noise(p.x, p.y, 4096, seed + z * 57), Noise(p.x, p.y, 4096, seed + (z + 1) * 57), f);
    }

    static float Fbm3(Vector3 p, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, total = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * Noise3(p, seed + i * 991);
            total += amp;
            amp *= 0.5f;
            p *= 2.03f;
        }
        return sum / total;
    }

    static float Step(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // ================================================================== textures
    static Texture2D Save(string name, int w, int h, Color[] px, bool normal, bool linear, TextureWrapMode wrapV, bool mips = true)
    {
        string path = Dir + name + ".png";
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels(px);
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = !normal && !linear;
        imp.mipmapEnabled = mips;
        imp.wrapModeU = TextureWrapMode.Repeat;
        imp.wrapModeV = wrapV;
        imp.anisoLevel = 8;
        imp.maxTextureSize = 4096;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    struct Texel
    {
        public Color color;
        public float height;
        public Texel(Color c, float h) { color = c; height = h; }
    }

    /// <summary>A repeating surface: its colours, and the bumps of its height (in texels) as a normal map.</summary>
    static void Surface(Material m, string name, int size, float bump, Vector2 tiling, Vector2 offset, System.Func<float, float, Texel> at)
    {
        Color[] color = new Color[size * size], normal = new Color[size * size];
        float[] h = new float[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Texel t = at((x + 0.5f) / size, (y + 0.5f) / size);
                color[y * size + x] = new Color(t.color.r, t.color.g, t.color.b, 1f);
                h[y * size + x] = t.height;
            }
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = h[y * size + (x + 1) % size] - h[y * size + (x + size - 1) % size];
                float dy = h[(y + 1) % size * size + x] - h[(y + size - 1) % size * size + x];
                Vector3 n = new Vector3(-dx * bump, -dy * bump, 1f).normalized;
                normal[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        Texture2D c = Save(name, size, size, color, false, false, TextureWrapMode.Repeat);
        Texture2D b = Save(name + " Normal", size, size, normal, true, true, TextureWrapMode.Repeat);
        m.SetTexture("_BaseMap", c);
        m.SetTextureScale("_BaseMap", tiling);
        m.SetTextureOffset("_BaseMap", offset);
        m.SetTexture("_BumpMap", b);
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(m);
    }

    /// <summary>0 on a line of this half width at 0 and 1 (wrapping), 1 away from it.</summary>
    static float Groove(float t, float half, float soft)
    {
        float d = Mathf.Min(Mathf.Repeat(t, 1f), 1f - Mathf.Repeat(t, 1f));
        return Step(half, half + soft, d);
    }

    static Color Grey(float g) { return new Color(g, g, g); }

    /// <summary>A round-headed rivet at (cx, cy): its height, 0 outside.</summary>
    static float Rivet(float u, float v, float cx, float cy, float r)
    {
        float d2 = ((u - cx) * (u - cx) + (v - cy) * (v - cy)) / (r * r);
        return d2 >= 1f ? 0f : Mathf.Sqrt(1f - d2);
    }

    internal static Material Metal(string name, Color color, float metallic, float smooth)
    {
        Material m = KothMapBuilder.Mat(name, color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Surfaces of the arena itself. The meshes' UVs are metres (SportsballArt.Reskin).</summary>
    internal static void ArenaSurfaces(Material floor, Material wall, Material deck, Material cover, Material hill, Material red, Material blue)
    {
        // Polished terrazzo in 4 m slabs with brass strips between them
        floor.SetColor("_BaseColor", Color.white);
        floor.SetFloat("_Smoothness", 0.62f);
        Color sea = new Color(0.23f, 0.40f, 0.44f), seaDark = new Color(0.19f, 0.34f, 0.39f);
        Surface(floor, "Sportsball Terrazzo", 1024, 2f, Vector2.one / 8f, Vector2.zero, (u, v) =>
        {
            int slab = (u < 0.5f ? 0 : 1) + (v < 0.5f ? 0 : 1);
            Color c = Color.Lerp(slab % 2 == 0 ? sea : seaDark, Color.black, 0.10f * Fbm(u, v, 6, 4, 3));
            // Chips of stone
            for (int layer = 0; layer < 2; layer++)
            {
                int cells = layer == 0 ? 90 : 150;
                int cx = Mathf.FloorToInt(u * cells), cy = Mathf.FloorToInt(v * cells);
                float pick = Hash(cx, cy, 20 + layer), ox = 0.3f + 0.4f * Hash(cx, cy, 30 + layer), oy = 0.3f + 0.4f * Hash(cx, cy, 40 + layer);
                float d = Mathf.Abs(u * cells - cx - ox) + Mathf.Abs(v * cells - cy - oy) * (0.7f + Hash(cx, cy, 50));
                if (pick > 0.45f || d > 0.12f + 0.22f * Hash(cx, cy, 60 + layer)) continue;
                Color chip = pick < 0.12f ? new Color(0.78f, 0.72f, 0.60f) : pick < 0.2f ? new Color(0.62f, 0.33f, 0.24f) : pick < 0.33f ? new Color(0.35f, 0.54f, 0.56f) : new Color(0.13f, 0.24f, 0.30f);
                c = Color.Lerp(c, chip, 0.55f);
            }
            float strip = Mathf.Min(Groove(u * 2f, 0.005f, 0.002f), Groove(v * 2f, 0.005f, 0.002f));
            c = Color.Lerp(new Color(0.66f, 0.50f, 0.25f), c, strip);
            return new Texel(c, strip * 0.4f);
        });

        // Enamelled steel panels, 4 m wide and the height of the wall, with speed lines and red dust blown up from below
        wall.SetColor("_BaseColor", Color.white);
        wall.SetFloat("_Smoothness", 0.45f);
        Surface(wall, "Sportsball Enamel", 1024, 5f, new Vector2(1f / 8f, 1f / 10f), new Vector2(0f, 0.5f), (u, v) =>
        {
            float seam = Mathf.Min(Groove(u * 2f, 0.004f, 0.004f), Mathf.Min(Groove(v * 2f + 0.22f, 0.0035f, 0.003f), 1f));
            float lines = 0f;
            for (int i = 0; i < 3; i++) lines = Mathf.Max(lines, 1f - Step(0.006f, 0.0085f, Mathf.Abs(v - 0.265f - i * 0.032f)));
            float rivets = 0f;
            float pu = Mathf.Repeat(u * 2f, 1f) / 2f;
            for (int i = 0; i < 20; i++)
            {
                rivets = Mathf.Max(rivets, Rivet(pu, v * 1.25f, 0.014f, (i + 0.5f) / 20f * 1.25f, 0.0042f));
                rivets = Mathf.Max(rivets, Rivet(pu, v * 1.25f, 0.486f, (i + 0.5f) / 20f * 1.25f, 0.0042f));
            }
            float grime = Fbm(u, v, 8, 5, 9);
            Color c = Color.Lerp(new Color(0.83f, 0.82f, 0.76f), new Color(0.76f, 0.75f, 0.69f), grime);
            c = Color.Lerp(c, new Color(0.30f, 0.50f, 0.52f), lines * 0.85f);
            // Streaks running down from the seam, dust thickest at the bottom
            float streak = Fbm(u, v * 0.08f, 40, 3, 14);
            c = Color.Lerp(c, new Color(0.58f, 0.40f, 0.28f), Mathf.Clamp01(streak - 0.6f) * 0.8f * Step(1f, 0.3f, v));
            c = Color.Lerp(c, new Color(0.66f, 0.38f, 0.24f), Step(0.24f, 0.02f, v + (grime - 0.5f) * 0.3f) * 0.5f);
            c *= Mathf.Lerp(0.55f, 1f, seam);
            return new Texel(c, seam * 0.5f + lines * 0.5f + rivets * 0.5f);
        });

        // Catwalks and spawn walls: smaller cast panels
        deck.SetColor("_BaseColor", Color.white);
        deck.SetFloat("_Smoothness", 0.5f);
        deck.SetFloat("_Metallic", 0.2f);
        Surface(deck, "Sportsball Deck", 512, 4f, Vector2.one / 2.5f, new Vector2(0.5f, 0.5f), (u, v) =>
        {
            float seam = Mathf.Min(Groove(u, 0.006f, 0.006f), Groove(v, 0.006f, 0.006f));
            float n = Fbm(u, v, 6, 5, 21);
            Color c = Color.Lerp(new Color(0.70f, 0.71f, 0.68f), new Color(0.61f, 0.61f, 0.58f), n) * Mathf.Lerp(0.6f, 1f, seam);
            float rivet = 0f;
            foreach (float x in new[] { 0.05f, 0.95f }) foreach (float y in new[] { 0.05f, 0.95f }) rivet = Mathf.Max(rivet, Rivet(u, v, x, y, 0.014f));
            return new Texel(c, seam * 0.6f + rivet * 0.6f);
        });

        // Cover: riveted steel plate, worn at the edges
        cover.SetColor("_BaseColor", Color.white);
        cover.SetFloat("_Smoothness", 0.5f);
        cover.SetFloat("_Metallic", 0.25f);
        Surface(cover, "Sportsball Plate", 512, 5f, Vector2.one / 2f, new Vector2(0.5f, 0.5f), (u, v) =>
        {
            float seam = Mathf.Min(Groove(u, 0.008f, 0.006f), Groove(v, 0.008f, 0.006f));
            float inset = Mathf.Min(Step(0.14f, 0.155f, Mathf.Min(u, 1f - u)), Step(0.14f, 0.155f, Mathf.Min(v, 1f - v)));
            float n = Fbm(u, v, 8, 5, 33), rivet = 0f;
            for (int i = 0; i < 5; i++)
            {
                float t = 0.1f + i * 0.2f;
                rivet = Mathf.Max(rivet, Mathf.Max(Mathf.Max(Rivet(u, v, t, 0.07f, 0.014f), Rivet(u, v, t, 0.93f, 0.014f)),
                    Mathf.Max(Rivet(u, v, 0.07f, t, 0.014f), Rivet(u, v, 0.93f, t, 0.014f))));
            }
            Color c = Color.Lerp(new Color(0.46f, 0.58f, 0.60f), new Color(0.37f, 0.48f, 0.51f), n);
            c = Color.Lerp(c, new Color(0.62f, 0.44f, 0.32f), Mathf.Clamp01(n - 0.6f) * 1.6f);
            c *= Mathf.Lerp(0.55f, 1f, seam) * Mathf.Lerp(1f, 0.9f, inset);
            return new Texel(c, seam * 0.6f - inset * 0.5f + rivet * 0.6f);
        });

        // The hill: Martian sandstone blocks
        hill.SetColor("_BaseColor", Color.white);
        hill.SetFloat("_Smoothness", 0.2f);
        Surface(hill, "Sportsball Stone", 512, 5f, Vector2.one / 3f, Vector2.zero, (u, v) =>
        {
            float row = Mathf.Floor(v * 4f), shift = (int)row % 2 == 0 ? 0f : 0.25f;
            float seam = Mathf.Min(Groove(u * 2f + shift * 2f, 0.010f, 0.012f), Groove(v * 4f, 0.018f, 0.02f));
            float n = Fbm(u, v, 8, 5, 44), tone = Hash(Mathf.FloorToInt(Mathf.Repeat(u * 2f + shift * 2f, 2f)), (int)row, 45);
            Color c = Color.Lerp(new Color(0.72f, 0.50f, 0.36f), new Color(0.60f, 0.38f, 0.27f), n * 0.7f + tone * 0.4f) * Mathf.Lerp(0.55f, 1f, seam);
            return new Texel(c, seam * 0.7f + n * 0.35f);
        });

        // Team colours: the same plate, in gloss paint
        foreach (Material team in new[] { red, blue })
        {
            team.SetFloat("_Smoothness", 0.55f);
            Surface(team, "Sportsball Paint", 512, 4f, Vector2.one / 4f, new Vector2(0.5f, 0.5f), (u, v) =>
            {
                float seam = Mathf.Min(Groove(u, 0.003f, 0.004f), Groove(v, 0.003f, 0.004f));
                float n = Fbm(u, v, 8, 5, 52);
                return new Texel(Grey(Mathf.Lerp(0.86f, 1f, n) * Mathf.Lerp(0.6f, 1f, seam)), seam * 0.6f);
            });
        }
    }

    /// <summary>Rows of round-topped windows, some lit. The wall is white (the material colours it).</summary>
    static void WindowTextures(out Texture2D walls, out Texture2D lights)
    {
        const int size = 512, n = 8;
        Color[] c = new Color[size * size], e = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * n, v = (y + 0.5f) / size * n;
                int ix = (int)u, iy = (int)v;
                float fx = u - ix - 0.5f, fy = v - iy;
                // A tall window with a half-round head; every floor has a ledge
                float head = fy > 0.62f ? Mathf.Sqrt(fx * fx + (fy - 0.62f) * (fy - 0.62f)) : Mathf.Abs(fx);
                bool window = fy > 0.18f && head < 0.2f, frame = !window && fy > 0.13f && head < 0.265f;
                bool ledge = fy < 0.07f;
                float tone = window ? 0.16f : frame ? 0.62f : ledge ? 0.74f : Mathf.Lerp(0.92f, 1f, Fbm(u / n, v / n, 16, 3, 5));
                c[y * size + x] = window ? new Color(0.14f, 0.19f, 0.22f) : Grey(tone);
                float lit = Hash(ix, iy, 77);
                Color glow = lit > 0.8f ? new Color(0.45f, 0.95f, 0.90f) : new Color(1f, 0.78f, 0.42f);
                e[y * size + x] = window && lit > 0.42f ? glow * (0.6f + 0.4f * Hash(ix, iy, 78)) : Color.black;
            }
        walls = Save("Sportsball Windows", size, size, c, false, false, TextureWrapMode.Repeat);
        lights = Save("Sportsball Window Lights", size, size, e, false, false, TextureWrapMode.Repeat);
    }

    static Material Windowed(string name, Color color, float metallic, Texture2D walls, Texture2D lights)
    {
        Material m = Metal(name, color, metallic, 0.45f);
        m.SetTexture("_BaseMap", walls);
        m.SetTexture("_EmissionMap", lights);
        m.SetColor("_EmissionColor", Color.white * 1.5f);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Transparent(Material m, Color color)
    {
        FxUtil.MakeTransparent(m, color);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        EditorUtility.SetDirty(m);
    }

    // ================================================================== sky
    static Color SkyAt(Vector3 d)
    {
        Color low = Haze, mid = new Color(0.80f, 0.49f, 0.33f), high = new Color(0.47f, 0.27f, 0.25f);
        float e = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) / (Mathf.PI * 0.5f);
        if (e <= 0f) return low;
        Color c = e < 0.3f ? Color.Lerp(low, mid, Step(0f, 0.3f, e)) : Color.Lerp(mid, high, Step(0.3f, 1f, e));

        // High dust and thin ice cloud, drawn out along the horizon
        Vector3 p = new Vector3(d.x / (d.y + 0.25f), d.z / (d.y + 0.25f), 0.7f);
        float cloud = Fbm3(new Vector3(p.x * 1.2f + 60f, p.y * 3.4f + 60f, 3.1f) + Vector3.one * Fbm3(p * 2f + Vector3.one * 50f, 3, 8) * 1.6f, 6, 4);
        c = Color.Lerp(c, new Color(0.98f, 0.80f, 0.63f), Step(0.5f, 0.78f, cloud) * 0.55f * Step(0.02f, 0.2f, e));
        c = Color.Lerp(c, new Color(0.50f, 0.26f, 0.20f), Step(0.5f, 0.25f, cloud) * 0.30f * Step(0.02f, 0.25f, e));

        // The sun: smaller than ours, in the blue glow Martian dust gives it
        float away = Vector3.Angle(d, Sun);
        c = Color.Lerp(c, new Color(0.74f, 0.82f, 0.92f), 0.75f * Mathf.Exp(-away * away / 120f) + 0.15f * Mathf.Exp(-away / 26f));
        c = Color.Lerp(c, Color.white, Step(2.1f, 1.1f, away));

        c = Moon(c, d, new Vector3(-0.42f, 0.52f, 0.62f).normalized, 5.2f, 1.22f, 12);     // Phobos, lumpy (and larger than life, as on the covers)
        c = Moon(c, d, new Vector3(-0.62f, 0.66f, -0.50f).normalized, 2.3f, 1.06f, 90);    // Deimos
        return c;
    }

    static Color Moon(Color sky, Vector3 d, Vector3 at, float degrees, float lumpy, int seed)
    {
        if (Vector3.Angle(d, at) > degrees * 1.5f) return sky;
        Vector3 right = Vector3.Cross(Vector3.up, at).normalized, up = Vector3.Cross(at, right);
        float k = 1f / Mathf.Tan(degrees * Mathf.Deg2Rad);
        Vector2 q = new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, up)) * k / Vector3.Dot(d, at);
        q = new Vector2(q.x * 0.94f + q.y * 0.34f, q.y * 0.94f - q.x * 0.34f);
        q.y *= lumpy;
        float rim = 1f + (Fbm3(new Vector3(q.x * 1.3f + 9f, q.y * 1.3f + 9f, seed), 2, seed) - 0.5f) * 0.35f * (lumpy - 1f) * 5f;
        float r = q.magnitude / rim;
        if (r >= 1f) return sky;
        Vector3 n = new Vector3(q.x / rim, q.y / rim, Mathf.Sqrt(Mathf.Max(0f, 1f - r * r)));
        float tone = 0.75f + 0.35f * Fbm3(n * 3f + Vector3.one * 20f, 4, seed);
        for (int i = 0; i < 16; i++)
        {
            Vector3 c = new Vector3(Hash(i, 1, seed) * 2f - 1f, Hash(i, 2, seed) * 2f - 1f, 0.35f + Hash(i, 3, seed)).normalized;
            float size = 0.09f + 0.24f * Hash(i, 4, seed) * Hash(i, 5, seed) + (i == 0 ? 0.16f : 0f), t = (n - c).magnitude / size;
            if (t >= 1.15f) continue;
            // A dent: shaded on the side toward the light, bright on the far rim
            float slope = Vector3.Dot((n - c) / size, new Vector3(0.7f, 0.55f, 0.1f));
            tone *= t < 1f ? 1f - 0.34f * slope * t - 0.08f : 1.08f;
        }
        float light = Mathf.Clamp01(Vector3.Dot(n, new Vector3(0.66f, 0.5f, 0.56f).normalized) * 1.25f + 0.06f);
        Color rock = new Color(0.86f, 0.70f, 0.60f) * tone * light;
        Color moon = new Color(Mathf.Max(rock.r, 0f), Mathf.Max(rock.g, 0f), Mathf.Max(rock.b, 0f));
        // Seen through the day's haze: its dark side is the sky's colour
        return Color.Lerp(sky, moon + sky * 0.42f, Step(1f, 0.965f, r));
    }

    static Material SkyMat()
    {
        const int w = 4096, h = 2048;
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float lat = ((y + 0.5f) / h - 0.5f) * Mathf.PI;
            for (int x = 0; x < w; x++)
            {
                // As Skybox/Panoramic reads it
                float lon = (0.5f - (x + 0.5f) / w) * Mathf.PI * 2f;
                Color c = SkyAt(new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon)));
                px[y * w + x] = new Color(c.r, c.g, c.b, 1f);
            }
        }
        Texture2D tex = Save("Sportsball Sky", w, h, px, false, false, TextureWrapMode.Clamp, false);
        string path = Dir + "Sportsball Sky.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Skybox/Panoramic")) { name = "Sportsball Sky" };
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetTexture("_MainTex", tex);
        m.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        m.SetFloat("_Exposure", 1f);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>What shiny things reflect: the sky over a dark skyline and floor (there is no baked lighting).</summary>
    static Cubemap Reflection()
    {
        const int size = 64;
        string path = Dir + "Sportsball Reflection.asset";
        Cubemap cube = new Cubemap(size, TextureFormat.RGBAHalf, true) { name = "Sportsball Reflection" };
        for (int f = 0; f < 6; f++)
        {
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = (x + 0.5f) / size * 2f - 1f, b = (y + 0.5f) / size * 2f - 1f;
                    Vector3 d = f == 0 ? new Vector3(1f, -b, -a) : f == 1 ? new Vector3(-1f, -b, a) : f == 2 ? new Vector3(a, 1f, b)
                        : f == 3 ? new Vector3(a, -1f, -b) : f == 4 ? new Vector3(a, -b, 1f) : new Vector3(-a, -b, -1f);
                    d.Normalize();
                    Color c = SkyAt(d).linear;
                    c = Color.Lerp(new Color(0.16f, 0.10f, 0.08f), c, Step(-0.02f, 0.22f, d.y));
                    if (Vector3.Angle(d, Sun) < 4f) c *= 6f;
                    px[y * size + x] = new Color(c.r, c.g, c.b, 1f);
                }
            cube.SetPixels(px, (CubemapFace)f);
        }
        cube.Apply(true);
        cube.SmoothEdges(2);
        Cubemap old = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        if (old == null) { AssetDatabase.CreateAsset(cube, path); return cube; }
        EditorUtility.CopySerialized(cube, old);
        Object.DestroyImmediate(cube);
        return old;
    }

    static void PostProcessing()
    {
        string path = Dir + "Sportsball Grade.asset";
        VolumeProfile p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p == null)
        {
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
        }
        Effect<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
        Bloom bloom = Effect<Bloom>(p);
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.45f);
        bloom.scatter.Override(0.6f);
        ColorAdjustments color = Effect<ColorAdjustments>(p);
        color.postExposure.Override(0.1f);
        color.contrast.Override(10f);
        color.saturation.Override(-6f);
        EditorUtility.SetDirty(p);
        Volume v = new GameObject("Colour Grade").AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 1f;
        v.sharedProfile = p;
    }

    static T Effect<T>(VolumeProfile p) where T : VolumeComponent
    {
        T c;
        if (p.TryGet(out c) && c != null) return c;
        c = p.Add<T>(false);
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, p);
        return c;
    }

    // ================================================================== light and materials
    internal static void Look(Light key)
    {
        gold = Metal("Sportsball Gold", new Color(0.93f, 0.66f, 0.24f), 0.55f, 0.58f);
        chrome = Metal("Sportsball Chrome", new Color(0.80f, 0.82f, 0.84f), 0.9f, 0.8f);
        ivory = Metal("Sportsball Ivory", new Color(0.92f, 0.84f, 0.70f), 0f, 0.45f);
        crimson = Metal("Sportsball Crimson", new Color(0.62f, 0.14f, 0.12f), 0.1f, 0.5f);
        teal = Metal("Sportsball Teal", new Color(0.16f, 0.52f, 0.54f), 0.15f, 0.5f);
        steel = Metal("Sportsball Steel", new Color(0.38f, 0.42f, 0.45f), 0.5f, 0.5f);
        globe = SportsballArt.Emissive("Sportsball Globe", new Color(0.85f, 0.36f, 0.08f), new Color(1f, 0.36f, 0.06f) * 1.15f);
        lampGlow = SportsballArt.Emissive("Sportsball Lamp", new Color(0.9f, 0.76f, 0.50f), new Color(1f, 0.72f, 0.38f) * 0.95f);
        tealGlow = SportsballArt.Emissive("Sportsball Porthole", new Color(0.20f, 0.65f, 0.62f), new Color(0.10f, 0.60f, 0.56f) * 0.8f);
        glass = Metal("Sportsball Glass", new Color(0.70f, 0.92f, 0.92f, 0.28f), 0f, 0.92f);
        Transparent(glass, new Color(0.70f, 0.92f, 0.92f, 0.28f));

        Texture2D walls, lights;
        WindowTextures(out walls, out lights);
        winIvory = Windowed("Sportsball Windows Ivory", new Color(0.93f, 0.85f, 0.72f), 0f, walls, lights);
        winGold = Windowed("Sportsball Windows Gold", new Color(0.94f, 0.70f, 0.30f), 0.35f, walls, lights);
        winTeal = Windowed("Sportsball Windows Teal", new Color(0.30f, 0.62f, 0.62f), 0f, walls, lights);
        winCrimson = Windowed("Sportsball Windows Crimson", new Color(0.66f, 0.24f, 0.19f), 0f, walls, lights);

        sand = KothMapBuilder.Mat("Sportsball Sand", Color.white);
        sand.SetFloat("_Smoothness", 0.05f);
        Surface(sand, "Sportsball Sand", 512, 3f, Vector2.one / 60f, Vector2.zero, (u, v) =>
        {
            float n = Fbm(u, v, 5, 6, 61), ripple = Mathf.Sin((v * 24f + Fbm(u, v, 4, 3, 62) * 5f) * Mathf.PI * 2f) * 0.5f + 0.5f;
            Color c = Color.Lerp(new Color(0.74f, 0.37f, 0.21f), new Color(0.54f, 0.24f, 0.14f), n);
            return new Texel(c * Mathf.Lerp(0.94f, 1.04f, ripple), n + ripple * 0.12f);
        });
        strata = KothMapBuilder.Mat("Sportsball Strata", Color.white);
        strata.SetFloat("_Smoothness", 0.05f);
        Surface(strata, "Sportsball Strata", 512, 4f, new Vector2(1f / 90f, 1f / 70f), Vector2.zero, (u, v) =>
        {
            float warp = Fbm(u, v, 6, 4, 70) * 0.05f;
            float band = Noise(0f, (v + warp) * 26f, 26, 71), crack = Fbm(u, v * 0.2f, 18, 4, 72);
            Color c = Color.Lerp(new Color(0.46f, 0.19f, 0.12f), new Color(0.80f, 0.47f, 0.29f), band);
            return new Texel(c * Mathf.Lerp(0.72f, 1.06f, crack), band + crack);
        });
        plaza = Metal("Sportsball Plaza", new Color(0.36f, 0.13f, 0.12f), 0f, 0.15f);
        road = Metal("Sportsball Road", new Color(0.78f, 0.66f, 0.50f), 0f, 0.3f);
        domeGlass = DomeGlass();

        key.color = new Color(1f, 0.90f, 0.76f);
        key.intensity = 1.75f;
        key.shadowStrength = 0.85f;
        key.transform.rotation = Quaternion.LookRotation(-Sun);
        Light fill = new GameObject("Fill Light").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = new Color(1f, 0.74f, 0.58f);
        fill.intensity = 0.5f;
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(35f, 90f, 0f);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.60f, 0.53f, 0.52f);
        RenderSettings.ambientEquatorColor = new Color(0.64f, 0.54f, 0.49f);
        RenderSettings.ambientGroundColor = new Color(0.36f, 0.29f, 0.26f);
        RenderSettings.skybox = SkyMat();
        RenderSettings.sun = key;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = Reflection();
        RenderSettings.reflectionIntensity = 0.8f;
        // Starts beyond the field: dust between the towers, thick over the desert
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Haze;
        RenderSettings.fogStartDistance = 110f;
        RenderSettings.fogEndDistance = 900f;
        PostProcessing();
    }

    /// <summary>Barely there: a cool tint, thicker toward the ground, with slanting streaks of reflected light.</summary>
    static Material DomeGlass()
    {
        const int w = 1024, h = 512;
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;     // once around, ground to top
                float a = Mathf.Lerp(0.16f, 0.035f, Step(0f, 0.6f, v));
                float s = Mathf.Repeat(u * 6f + v * 0.55f, 1f);
                float streak = Step(0.10f, 0.12f, s) * Step(0.24f, 0.22f, s) + 0.6f * Step(0.27f, 0.28f, s) * Step(0.32f, 0.31f, s);
                a += streak * 0.09f * Step(0.02f, 0.25f, v) * Step(0.95f, 0.55f, v);
                px[y * w + x] = new Color(0.80f, 0.95f, 0.97f, a);
            }
        Texture2D tex = Save("Sportsball Dome", w, h, px, false, false, TextureWrapMode.Clamp);
        Material m = SportsballMapBuilder.UnlitMat("Sportsball Dome", Color.white);
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Cull", 0f);
        Transparent(m, Color.white);
        return m;
    }

    // ================================================================== placing things
    static Transform root;

    static GameObject Put(string name, Mesh mesh, Vector3 pos, float yaw, float scale, params Material[] mats)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        go.transform.localScale = Vector3.one * scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats;
        r.shadowCastingMode = ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    static Vector3 At(float degrees, float radius, float y = 0f)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
    }

    internal static void Build()
    {
        root = new GameObject("City").transform;
        root.SetParent(KothMapBuilder.geoRoot, false);
        Ground();
        Dome();
        Towers();
        Lamps();
        Crowns();
        Traffic();
    }

    // ================================================================== ground, desert and dome
    static void Ground()
    {
        MeshKit k = new MeshKit();
        k.Slot(0).Lathe(Vector3.zero, MeshKit.Pts(DomeRadius + 2f, -1.1f, 0f, -1.1f), 96);
        // Ring roads and avenues
        foreach (float r in new[] { 78f, 145f, 232f })
            k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(r + 5f, -0.95f, r - 5f, -0.95f), 96);
        for (int i = 0; i < 12; i++)
        {
            Vector3 a = At(i * 30f + 15f, 83f, -0.94f), b = At(i * 30f + 15f, 227f, -0.94f), side = Vector3.Cross(Vector3.up, b - a).normalized * 4f;
            k.Slot(1).Face(a - side, b - side, b + side, a + side, Vector3.up);
        }
        Put("City Ground", k.Done("City Ground"), Vector3.zero, 0f, 1f, plaza, road);

        // The desert: sand rising to terraced mesas
        MeshKit d = new MeshKit();
        const int around = 200, rings = 46;
        System.Func<int, int, Vector3> p = (i, j) =>
        {
            float t = j / (float)rings, r = Mathf.Lerp(DomeRadius - 4f, 960f, t * t * 0.55f + t * 0.45f);
            Vector3 at = At(i * 360f / around, r);
            float n = Fbm3(new Vector3(at.x * 0.006f + 40f, at.z * 0.006f + 40f, 2.5f), 5, 5);
            float dunes = Fbm3(new Vector3(at.x * 0.02f + 70f, at.z * 0.02f + 70f, 7.5f), 3, 6) * 6f;
            float far = Step(300f, 560f, r);
            float high = Step(0.50f, 0.54f, n) * 48f + Step(0.56f, 0.60f, n) * 42f + Step(0.62f, 0.66f, n) * 36f;
            at.y = -1.6f + Step(DomeRadius, 320f, r) * dunes + far * high + Step(600f, 950f, r) * 26f;
            return at;
        };
        Vector3[,] grid = new Vector3[around + 1, rings + 1], normals = new Vector3[around + 1, rings + 1];
        for (int i = 0; i <= around; i++) for (int j = 0; j <= rings; j++) grid[i, j] = p(i % around, j);
        for (int i = 0; i <= around; i++)
            for (int j = 0; j <= rings; j++)
            {
                Vector3 a = grid[(i + 1) % around, j] - grid[(i + around - 1) % around, j];
                Vector3 b = grid[i, Mathf.Min(rings, j + 1)] - grid[i, Mathf.Max(0, j - 1)];
                Vector3 n = Vector3.Cross(a, b).normalized;
                normals[i, j] = n.y < 0f ? -n : n;
            }
        for (int i = 0; i < around; i++)
            for (int j = 0; j < rings; j++)
            {
                Vector3 a = grid[i, j], b = grid[i + 1, j], c = grid[i + 1, j + 1], e = grid[i, j + 1];
                float steep = Vector3.Cross(c - a, e - b).normalized.y;
                bool cliff = Mathf.Abs(steep) < 0.80f;
                System.Func<Vector3, int, Vector2> uv = (q, ii) => cliff ? new Vector2(ii * 360f / around * 8f, q.y) : new Vector2(q.x, q.z);
                d.Slot(cliff ? 1 : 0).Quad(a, b, c, e, normals[i, j], normals[i + 1, j], normals[i + 1, j + 1], normals[i, j + 1],
                    uv(a, i), uv(b, i + 1), uv(c, i + 1), uv(e, i));
            }
        Put("Desert", d.Done("Desert", true), Vector3.zero, 0f, 1f, sand, strata);
    }

    static Vector3 OnDome(float degrees, float up)
    {
        float a = up * Mathf.Deg2Rad;
        return At(degrees, DomeRadius * Mathf.Cos(a), DomeHeight * Mathf.Sin(a));
    }

    static void Dome()
    {
        MeshKit k = new MeshKit();
        const int ribs = 24, steps = 22;
        const float top = 86f;
        // Big ribs up to the crown, hoops around, and a lighter diagonal lattice between
        for (int i = 0; i < ribs; i++)
        {
            Vector3[] path = new Vector3[steps + 1];
            for (int j = 0; j <= steps; j++) path[j] = OnDome(i * 360f / ribs, top * j / steps);
            k.Slot(0).Tube(path, i % 2 == 0 ? 1.25f : 0.8f, 8);
        }
        float[] hoops = { 10f, 21f, 32f, 43f, 54f, 65f, 76f };
        foreach (float up in hoops)
        {
            Vector3[] path = new Vector3[96];
            for (int j = 0; j < path.Length; j++) path[j] = OnDome(j * 360f / path.Length, up);
            k.Slot(0).Tube(path, 0.65f, 6, true);
        }
        for (int h = 0; h < 4; h++)
            for (int i = 0; i < ribs; i++)
            {
                float a0 = i * 360f / ribs, a1 = (i + 1) * 360f / ribs;
                bool lean = (i + h) % 2 == 0;
                Vector3[] path = new Vector3[5];
                for (int j = 0; j < 5; j++) path[j] = OnDome(Mathf.Lerp(lean ? a0 : a1, lean ? a1 : a0, j / 4f), Mathf.Lerp(hoops[h], hoops[h + 1], j / 4f));
                k.Slot(0).Tube(path, 0.4f, 5);
            }
        // The crown: a ring with a great lamp under it
        Vector3 crown = OnDome(0f, top);
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(0f, crown.y - 5f, crown.x * 0.8f, crown.y - 3.5f, crown.x + 3f, crown.y - 2f, crown.x + 3f, crown.y + 2.5f, 0f, crown.y + 8f), 48);
        k.Slot(2).Ball(new Vector3(0f, crown.y - 7f, 0f), 6.5f, 0.6f, 24);
        // The foot: a streamlined drum with a lit band and buttresses
        k.Slot(3).Lathe(Vector3.zero, MeshKit.Pts(DomeRadius - 6f, 9f, DomeRadius - 8f, 7.5f, DomeRadius - 9f, 5f, DomeRadius - 9f, -2f), 120);
        k.Slot(3).Lathe(Vector3.zero, MeshKit.Pts(DomeRadius + 3f, 9f, DomeRadius - 6f, 9f), 120);
        k.Slot(2).Lathe(Vector3.zero, MeshKit.Pts(DomeRadius - 9.1f, 6f, DomeRadius - 9.1f, 5.2f), 120);
        Put("Dome Frame", FaceIn(k.Done("Dome Frame")), Vector3.zero, 0f, 1f, steel, gold, lampGlow, ivory);

        const int around = 96, rows = 30;
        MeshKit g = new MeshKit();
        for (int i = 0; i < around; i++)
            for (int j = 0; j < rows; j++)
            {
                float a0 = i * 360f / around, a1 = (i + 1) * 360f / around, u0 = j * 90f / rows, u1 = (j + 1) * 90f / rows;
                Vector3 a = OnDome(a0, u0), b = OnDome(a1, u0), c = OnDome(a1, u1), e = OnDome(a0, u1);
                g.Quad(a, b, c, e, -a.normalized, -b.normalized, -c.normalized, -e.normalized,
                    new Vector2(i / (float)around, j / (float)rows), new Vector2((i + 1) / (float)around, j / (float)rows),
                    new Vector2((i + 1) / (float)around, (j + 1) / (float)rows), new Vector2(i / (float)around, (j + 1) / (float)rows));
            }
        Put("Dome Glass", g.Done("Dome Glass"), Vector3.zero, 0f, 1f, domeGlass);
    }

    /// <summary>The drum (slot 3) and its lit band are seen from inside the ring: turn the faces that look outward.</summary>
    static Mesh FaceIn(Mesh m)
    {
        Vector3[] v = m.vertices, n = m.normals, was = m.normals;
        for (int s = 2; s <= 3; s++)
        {
            int[] t = m.GetTriangles(s);
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 c = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f, flat = new Vector3(c.x, 0f, c.z);
                if (flat.magnitude < 100f || Vector3.Dot(was[t[i]], flat.normalized) < 0.2f) continue;
                for (int q = 0; q < 3; q++) n[t[i + q]] = -was[t[i + q]];
                int swap = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = swap;
            }
            m.SetTriangles(t, s);
        }
        m.normals = n;
        return m;
    }

    // ================================================================== the buildings
    // Every one uses the same slots: 0 wall with windows, 1 plain wall, 2 trim, 3 accent, 4 light, 5 glass
    const float Floors = 1f / 16f;          // the window texture is 8 floors: 16 m

    static float Turns(float radius) { return Mathf.Max(1f, Mathf.Round(radius * 2f * Mathf.PI / 13f)); }

    static void Ring(MeshKit k, int slot, float y, float radius, float height, float out_)
    {
        k.Slot(slot).Lathe(Vector3.zero, MeshKit.Pts(radius, y, radius + out_, y + height * 0.25f, radius + out_, y + height * 0.75f, radius, y + height), 32);
    }

    static void Antenna(MeshKit k, float y, float height, float thick)
    {
        k.Slot(2).Lathe(Vector3.zero, MeshKit.Pts(thick, y, thick * 0.5f, y + height * 0.5f, thick * 0.2f, y + height), 8);
        for (int i = 0; i < 3; i++) k.Slot(2).Ball(new Vector3(0f, y + height * (0.25f + i * 0.2f), 0f), thick * (2.6f - i * 0.6f), 0.35f, 14);
        k.Slot(4).Ball(new Vector3(0f, y + height, 0f), thick * 1.1f, 1f, 12);
    }

    /// <summary>Ribbed setbacks with a glowing globe on top: Frank R. Paul's city towers.</summary>
    static Mesh GlobeTower()
    {
        MeshKit k = new MeshKit();
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(19f, -2f, 19f, 5f, 17.5f, 7f, 14.5f, 8f), 40);
        k.Slot(0).Lathe(Vector3.zero, MeshKit.Pts(13.5f, 7f, 13.5f, 20f), 40, Turns(13.5f), Floors);
        Ring(k, 2, 19.5f, 13.4f, 2f, 1.3f);
        float[] r = { 12f, 9.8f, 7.6f }, from = { 21f, 48f, 69f }, to = { 48f, 69f, 85f };
        for (int i = 0; i < 3; i++)
        {
            k.Slot(0).Lathe(Vector3.zero, MeshKit.Pts(r[i] * 0.88f, from[i], r[i] * 0.88f, to[i]), 36, Turns(r[i]), Floors);
            // Ribs running past the setback to a point
            int ribs = 12 - i * 2;
            for (int j = 0; j < ribs; j++)
                k.Slot(1).Fin(Vector3.zero, MeshKit.Pts(r[i] * 0.8f, from[i], r[i] * 0.8f, to[i], r[i] * 0.72f, to[i] + 4.5f),
                    MeshKit.Pts(r[i] * 1.06f, from[i], r[i] * 1.03f, to[i], r[i] * 0.82f, to[i] + 4.5f), 1.3f, j * 360f / ribs);
            Ring(k, 2, to[i] - 1f, r[i] * 0.9f, 1.6f, r[i] * 0.2f);
            k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(r[i] * 0.95f, to[i] + 0.5f, r[i] * 0.6f, to[i] + 2.2f), 36);
        }
        k.Slot(2).Lathe(Vector3.zero, MeshKit.Pts(5f, 85f, 3.2f, 89f, 4.6f, 91.5f), 24);
        k.Slot(4).Ball(new Vector3(0f, 97f, 0f), 6.4f, 1f, 28);
        k.Slot(2).Lathe(Vector3.zero, MeshKit.Pts(6.45f, 96.3f, 7.2f, 96.6f, 7.2f, 97.4f, 6.45f, 97.7f), 32);
        return k.Done("Globe Tower");
    }

    /// <summary>A saucer on a flared stalk.</summary>
    static Mesh SaucerTower()
    {
        MeshKit k = new MeshKit();
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(12f, -2f, 9f, 3f, 6f, 10f, 4f, 22f, 3.2f, 36f, 3.6f, 48f, 5.5f, 56f), 28);
        for (int i = 0; i < 3; i++)
            k.Slot(2).Fin(Vector3.zero, MeshKit.Pts(8f, -2f, 5f, 10f, 3.6f, 24f, 3f, 40f), MeshKit.Pts(19f, -2f, 10.5f, 12f, 5.8f, 26f, 3.2f, 41f), 1.5f, i * 120f + 30f);
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(5f, 55f, 13f, 58.5f, 19f, 61f), 48);
        k.Slot(2).Lathe(Vector3.zero, MeshKit.Pts(19f, 61f, 20.5f, 61.8f, 20.5f, 62.4f, 18.5f, 63f), 48);
        k.Slot(4).Lathe(Vector3.zero, MeshKit.Pts(18.4f, 63f, 17.2f, 65.6f), 48);
        k.Slot(3).Lathe(Vector3.zero, MeshKit.Pts(18.2f, 65.6f, 17.6f, 66.3f, 12f, 68.6f, 8f, 69.6f), 48);
        k.Slot(5).Lathe(Vector3.zero, MeshKit.Pts(7.6f, 69.4f, 7.2f, 72f, 5.4f, 74.6f, 2.8f, 76.2f, 0f, 76.8f), 28);
        k.Slot(4).Ball(new Vector3(0f, 70.5f, 0f), 2.6f, 1f, 14);
        Antenna(k, 76.5f, 16f, 0.8f);
        return k.Done("Saucer Tower");
    }

    /// <summary>A skyscraper that looks ready to leave.</summary>
    static Mesh RocketTower()
    {
        MeshKit k = new MeshKit();
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(13f, -2f, 13f, 2f, 11f, 3.5f, 6f, 4f), 32);
        k.Slot(0).Lathe(Vector3.zero, MeshKit.Pts(6f, 4f, 7.6f, 14f, 9.1f, 28f, 9.5f, 40f, 9.2f, 50f), 36, 5f, Floors);
        Ring(k, 2, 50f, 9.1f, 2.4f, 0.8f);
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(9.1f, 52.4f, 8.5f, 60f), 36);
        k.Slot(4).Lathe(Vector3.zero, MeshKit.Pts(8.5f, 60f, 8.15f, 62.5f), 36);
        k.Slot(3).Lathe(Vector3.zero, MeshKit.Pts(8.3f, 62.5f, 7.2f, 69f, 5.3f, 76f, 3f, 82f, 1f, 86f), 36);
        for (int i = 0; i < 4; i++)
        {
            k.Slot(3).Fin(Vector3.zero, MeshKit.Pts(13f, -2f, 8f, 6f, 7f, 14f, 8f, 24f, 8.8f, 34f), MeshKit.Pts(19f, -2f, 19.5f, 8f, 16.5f, 19f, 12f, 29f, 9.3f, 36f), 1.4f, i * 90f + 20f);
            float a = (i * 90f + 65f) * Mathf.Deg2Rad;
            k.Slot(2).Ball(new Vector3(Mathf.Cos(a) * 7.9f, 56.4f, Mathf.Sin(a) * 7.9f), 1.7f, 1f, 16);
        }
        Antenna(k, 85f, 13f, 0.6f);
        return k.Done("Rocket Tower");
    }

    /// <summary>Gardens in glass globes on slender stems.</summary>
    static Mesh GardenSpires()
    {
        MeshKit k = new MeshKit();
        Vector3[] foot = { new Vector3(0f, 0f, 0f), new Vector3(13f, 0f, 5f), new Vector3(-7f, 0f, 12f) };
        float[] top = { 66f, 47f, 34f }, size = { 10f, 7.5f, 6f };
        for (int i = 0; i < 3; i++)
        {
            float h = top[i], s = size[i];
            k.Slot(1).Lathe(foot[i], MeshKit.Pts(s * 0.75f, -2f, s * 0.42f, h * 0.12f, s * 0.26f, h * 0.45f, s * 0.22f, h * 0.8f, s * 0.5f, h - s * 0.85f), 20);
            for (int j = 1; j < 4; j++)
                k.Slot(2).Ball(foot[i] + Vector3.up * (h * (0.2f + j * 0.17f)), s * 0.42f, 0.3f, 20);
            k.Slot(2).Lathe(foot[i], MeshKit.Pts(s * 0.5f, h - s * 0.86f, s * 0.93f, h - s * 0.42f, s * 1.02f, h - s * 0.22f, s * 0.95f, h - s * 0.12f), 32);
            k.Slot(3).Ball(foot[i] + Vector3.up * (h - s * 0.2f), s * 0.88f, 0.3f, 22);
            k.Slot(0).Lathe(foot[i], MeshKit.Pts(s * 0.24f, h - s * 0.1f, s * 0.18f, h + s * 0.42f, 0f, h + s * 0.66f), 14, 2f, Floors);
            k.Slot(5).Ball(foot[i] + Vector3.up * h, s, 1f, 30);
            k.Slot(2).Lathe(foot[i], MeshKit.Pts(s * 0.12f, h + s * 0.97f, 0.1f, h + s * 1.7f), 8);
        }
        return k.Done("Garden Spires");
    }

    /// <summary>Crossed parabolas over a hanging saucer, after the airport at Los Angeles.</summary>
    static Mesh ArchPavilion()
    {
        MeshKit k = new MeshKit();
        for (int i = 0; i < 4; i++)
        {
            float a = i * 45f + 10f;
            Vector3[] path = new Vector3[25];
            for (int j = 0; j < 25; j++)
            {
                float t = j / 12f - 1f;
                path[j] = At(a, t * 29f, 41f * (1f - t * t) - 2f + Mathf.Abs(t) * 1f);
            }
            k.Slot(i % 2 == 0 ? 1 : 2).Tube(path, 1.5f, 10);
        }
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(6f, -2f, 4.4f, 6f, 4.4f, 17f, 9f, 20f, 17f, 22f), 40);
        k.Slot(4).Lathe(Vector3.zero, MeshKit.Pts(16.6f, 22f, 17.6f, 25f), 48);
        k.Slot(3).Lathe(Vector3.zero, MeshKit.Pts(17f, 25f, 19f, 25.4f, 18f, 26.4f, 10f, 28.5f, 0f, 29.6f), 48);
        Antenna(k, 38f, 15f, 0.8f);
        return k.Done("Arch Pavilion");
    }

    /// <summary>A stepped Deco block with piers and a sunburst for a crown.</summary>
    static Mesh DecoTower()
    {
        MeshKit k = new MeshKit();
        float[] w = { 27f, 21f, 15.5f, 10f }, y0 = { -2f, 20f, 43f, 58f }, y1 = { 20f, 43f, 58f, 70f };
        for (int i = 0; i < 4; i++)
        {
            float h = w[i] * 0.5f;
            for (int s = 0; s < 4; s++)
            {
                Quaternion q = Quaternion.Euler(0f, s * 90f, 0f);
                Vector3 a = q * new Vector3(-h, y0[i], h), b = q * new Vector3(h, y0[i], h), c = q * new Vector3(h, y1[i], h), d = q * new Vector3(-h, y1[i], h);
                Vector3 n = q * Vector3.forward;
                float u = Mathf.Max(1f, Mathf.Round(w[i] / 13f * 8f)) / 8f;
                k.Slot(0).Quad(a, b, c, d, n, n, n, n, new Vector2(0f, y0[i] * Floors), new Vector2(u, y0[i] * Floors), new Vector2(u, y1[i] * Floors), new Vector2(0f, y1[i] * Floors));
                int piers = 5 - i;
                for (int p = 0; p < piers; p++)
                {
                    float x = piers == 1 ? 0f : Mathf.Lerp(-h + 1f, h - 1f, p / (piers - 1f));
                    Vector3 size = s % 2 == 0 ? new Vector3(1.1f, y1[i] - y0[i] + 3f, 1.4f) : new Vector3(1.4f, y1[i] - y0[i] + 3f, 1.1f);
                    k.Slot(1).Box(q * new Vector3(x, (y0[i] + y1[i]) * 0.5f + 1.5f, h + 0.3f), size, 0.2f);
                }
            }
            k.Slot(2).Box(new Vector3(0f, y1[i], 0f), new Vector3(w[i] + 0.8f, 1.2f, w[i] + 0.8f), 0.2f);
        }
        for (int i = 0; i < 9; i++)
        {
            // Rays in a fan, facing both ways
            float a = Mathf.Lerp(8f, 172f, i / 8f) * Mathf.Deg2Rad, len = i % 2 == 0 ? 11f : 7.5f;
            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f), foot = new Vector3(0f, 71f, 0f) + dir * 2.5f, tip = foot + dir * len;
            Vector3 side = new Vector3(-dir.y, dir.x, 0f), z = Vector3.forward * 0.6f;
            k.Slot(2).Face(foot - side * 0.35f + z, foot + side * 0.35f + z, tip + side * 0.9f + z, tip - side * 0.9f + z, Vector3.forward);
            k.Slot(2).Face(foot - side * 0.35f - z, foot + side * 0.35f - z, tip + side * 0.9f - z, tip - side * 0.9f - z, Vector3.back);
            k.Slot(2).Face(tip - side * 0.9f - z, tip - side * 0.9f + z, tip + side * 0.9f + z, tip + side * 0.9f - z, dir);
        }
        k.Slot(4).Ball(new Vector3(0f, 71.5f, 0f), 3f, 1f, 18);
        return k.Done("Deco Tower");
    }

    /// <summary>Swelling domes on slim towers: the palaces of the pulp Martians.</summary>
    static Mesh Minarets()
    {
        MeshKit k = new MeshKit();
        Vector3[] foot = { Vector3.zero, new Vector3(13f, 0f, 3f), new Vector3(-12f, 0f, 5f), new Vector3(3f, 0f, -12f), new Vector3(-6f, 0f, 15f) };
        float[] top = { 52f, 36f, 30f, 24f, 40f }, size = { 6f, 4.4f, 4f, 3.8f, 3.6f };
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(21f, -2f, 21f, 7f, 19.5f, 9f, 0f, 10f), 40);
        for (int i = 0; i < foot.Length; i++)
        {
            float h = top[i], s = size[i];
            k.Slot(0).Lathe(foot[i], MeshKit.Pts(s * 1.05f, -2f, s * 0.8f, h * 0.4f, s * 0.72f, h), 24, 2f, Floors);
            k.Slot(2).Lathe(foot[i], MeshKit.Pts(s * 0.75f, h - 1.5f, s * 1.25f, h - 0.4f, s * 1.25f, h + 0.6f, s * 0.8f, h + 0.8f), 28);
            k.Slot(3).Lathe(foot[i], MeshKit.Pts(s * 0.8f, h + 0.8f, s * 1.15f, h + s * 0.45f, s * 1.28f, h + s * 0.95f, s * 1.1f, h + s * 1.45f, s * 0.66f, h + s * 1.95f,
                s * 0.3f, h + s * 2.4f, s * 0.12f, h + s * 2.95f, 0f, h + s * 3.7f), 28);
            k.Slot(4).Ball(foot[i] + Vector3.up * (h + s * 3.7f), s * 0.16f, 1f, 10);
        }
        return k.Done("Minarets");
    }

    /// <summary>Saucers stacked on a spindle.</summary>
    static Mesh DiscStack()
    {
        MeshKit k = new MeshKit();
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(10f, -2f, 5f, 4f, 4f, 10f, 4f, 52f, 2f, 58f), 24);
        for (int i = 0; i < 5; i++)
        {
            float y = 12f + i * 9.6f, r = 17f - i * 2.5f;
            k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(4f, y - 2.6f, r * 0.85f, y - 0.8f, r, y), 44);
            k.Slot(4).Lathe(Vector3.zero, MeshKit.Pts(r * 0.97f, y, r * 0.95f, y + 1.3f), 44);
            k.Slot(3).Lathe(Vector3.zero, MeshKit.Pts(r, y + 1.3f, r * 0.96f, y + 2f, r * 0.6f, y + 3.4f, 4f, y + 4f), 44);
        }
        Antenna(k, 57f, 18f, 0.8f);
        return k.Done("Disc Stack");
    }

    static Mesh LowDome()
    {
        MeshKit k = new MeshKit();
        k.Slot(0).Lathe(Vector3.zero, MeshKit.Pts(10f, -2f, 10f, 5.6f), 36, 3f, Floors);
        Ring(k, 2, 5.4f, 9.9f, 1.2f, 0.7f);
        Vector2[] p = new Vector2[10];
        for (int i = 0; i < 10; i++) p[i] = new Vector2(i == 9 ? 0f : 9.6f * Mathf.Cos(i * 10f * Mathf.Deg2Rad), 6.2f + 8f * Mathf.Sin(i * 10f * Mathf.Deg2Rad));
        k.Slot(3).Lathe(Vector3.zero, p, 36);
        k.Slot(4).Ball(new Vector3(0f, 14.6f, 0f), 1.1f, 1f, 12);
        return k.Done("Low Dome");
    }

    class Site
    {
        public int type;
        public float angle, radius, scale;
        public int palette;
        public Site(int t, float a, float r, float s, int p) { type = t; angle = a; radius = r; scale = s; palette = p; }
    }

    static void Towers()
    {
        Mesh[] mesh = { GlobeTower(), SaucerTower(), RocketTower(), GardenSpires(), ArchPavilion(), DecoTower(), Minarets(), DiscStack() };
        Mesh low = LowDome();
        Material[][] palette =
        {
            new[] { winGold, gold, gold, crimson, globe, glass },
            new[] { winIvory, ivory, gold, crimson, lampGlow, glass },
            new[] { winTeal, teal, gold, ivory, lampGlow, glass },
            new[] { winCrimson, crimson, gold, teal, globe, glass },
            new[] { winIvory, ivory, chrome, teal, lampGlow, glass },
        };

        // Half a circle of them (90° is straight behind Blue's goal), and the same again for the other side
        Site[] sites =
        {
            new Site(0, 90f, 168f, 1.12f, 0), new Site(1, 70f, 130f, 1f, 1), new Site(2, 109f, 134f, 0.95f, 1), new Site(3, 56f, 172f, 1.15f, 3),
            new Site(5, 124f, 172f, 1.1f, 0), new Site(6, 79f, 206f, 1.2f, 3), new Site(7, 100f, 204f, 1.25f, 2), new Site(4, 44f, 104f, 1f, 4),
            new Site(0, 29f, 150f, 0.85f, 0), new Site(6, 138f, 112f, 0.95f, 3), new Site(1, 151f, 142f, 1.1f, 4), new Site(2, 13f, 112f, 0.9f, 3),
            new Site(3, 166f, 108f, 0.85f, 1), new Site(7, 0f, 152f, 1.2f, 1), new Site(5, 19f, 204f, 1.1f, 1), new Site(0, 141f, 206f, 0.78f, 0),
            new Site(2, 64f, 216f, 0.8f, 4), new Site(3, 113f, 216f, 0.9f, 2), new Site(1, 4f, 208f, 0.85f, 2), new Site(6, 169f, 178f, 1.2f, 0),
            new Site(7, 156f, 214f, 1f, 3), new Site(5, 42f, 208f, 1.05f, 2), new Site(7, 90f, 108f, 0.62f, 4),
        };
        System.Random rnd = new System.Random(21);
        for (int side = 0; side < 2; side++)
        {
            float turn = side * 180f;
            foreach (Site s in sites)
                Put(mesh[s.type].name, mesh[s.type], At(s.angle + turn, s.radius), -(s.angle + turn) + s.type * 37f + 90f, s.scale, Fit(mesh[s.type], palette[s.palette]));

            // Tubes from tower to tower
            MeshKit k = new MeshKit();
            Link(k, sites[0], sites[1], 44f);
            Link(k, sites[0], sites[2], 52f);
            Link(k, sites[1], sites[7], 25f);
            Link(k, sites[2], sites[9], 33f);
            Link(k, sites[3], sites[8], 46f);
            Link(k, sites[4], sites[10], 40f);
            Link(k, sites[8], sites[11], 38f);
            Link(k, sites[10], sites[12], 30f);
            Put("Sky Tubes", k.Done("Sky Tubes"), Vector3.zero, -turn, 1f, glass, gold, ivory);
        }

        // Smaller domes between them
        List<Vector3> taken = new List<Vector3>();
        foreach (Site s in sites) { Vector3 p = At(s.angle, s.radius); taken.Add(new Vector3(p.x, 24f * s.scale, p.z)); taken.Add(new Vector3(-p.x, 24f * s.scale, -p.z)); }
        for (int i = 0, tries = 0; i < 26 && tries < 600; tries++)
        {
            float r = 92f + 130f * (float)rnd.NextDouble(), size = 0.7f + 0.8f * (float)rnd.NextDouble();
            Vector3 p = At(180f * (float)rnd.NextDouble(), r);
            bool clear = true;
            foreach (Vector3 t in taken) if (new Vector2(t.x - p.x, t.z - p.z).magnitude < t.y + size * 9f) clear = false;
            if (!clear) continue;
            taken.Add(new Vector3(p.x, size * 12f, p.z));
            taken.Add(new Vector3(-p.x, size * 12f, -p.z));
            Material[] m = Fit(low, palette[1 + i % 4]);
            Put("Low Dome", low, p, 0f, size, m);
            Put("Low Dome", low, -p, 180f, size, m);
            i++;
        }
    }

    /// <summary>As many materials as the mesh has slots.</summary>
    static Material[] Fit(Mesh m, Material[] all)
    {
        Material[] r = new Material[m.subMeshCount];
        System.Array.Copy(all, r, r.Length);
        return r;
    }

    static void Link(MeshKit k, Site from, Site to, float y)
    {
        Vector3 a = At(from.angle, from.radius, y), b = At(to.angle, to.radius, y);
        Vector3[] path = new Vector3[17];
        for (int i = 0; i < path.Length; i++)
        {
            float t = i / (path.Length - 1f);
            path[i] = Vector3.Lerp(a, b, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 5f);
        }
        k.Slot(0).Tube(path, 2.1f, 14);
        Vector3[] floor = new Vector3[path.Length];
        for (int i = 0; i < path.Length; i++) floor[i] = path[i] + Vector3.down * 1.5f;
        k.Slot(2).Tube(floor, 0.9f, 8);
        for (int i = 1; i < path.Length - 1; i++)
        {
            Vector3 dir = (path[i + 1] - path[i - 1]).normalized * 0.45f;
            k.Slot(1).Tube(new[] { path[i] - dir, path[i] + dir }, 2.4f, 16);
        }
    }

    // ================================================================== around the arena
    /// <summary>Sputnik lamps just outside the walls.</summary>
    static void Lamps()
    {
        MeshKit k = new MeshKit();
        k.Slot(0).Lathe(Vector3.zero, MeshKit.Pts(1.1f, -1f, 0.5f, 3f, 0.34f, 9f, 0.28f, 17f), 14);
        k.Slot(1).Ball(new Vector3(0f, 13f, 0f), 2.1f, 0.14f, 24);
        k.Slot(2).Ball(new Vector3(0f, 14.2f, 0f), 1.5f, 0.16f, 24);
        k.Slot(1).Ball(new Vector3(0f, 15.2f, 0f), 1f, 0.2f, 24);
        Vector3 c = new Vector3(0f, 18.4f, 0f);
        k.Slot(3).Ball(c, 1.15f, 1f, 22);
        const int spikes = 20;
        for (int i = 0; i < spikes; i++)
        {
            // Spread evenly over the ball
            float y = 1f - 2f * (i + 0.5f) / spikes, a = i * 137.508f * Mathf.Deg2Rad, r = Mathf.Sqrt(1f - y * y);
            Vector3 d = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            float len = i % 2 == 0 ? 2.7f : 2.1f;
            k.Slot(2).Tube(new[] { c + d, c + d * len }, 0.045f, 5);
            k.Slot(i % 2 == 0 ? 3 : 1).Ball(c + d * len, 0.17f, 1f, 8);
        }
        Mesh m = k.Done("Sputnik Lamp");
        float out_ = 33f + KothMapBuilder.W, far = 42f + KothMapBuilder.L;
        foreach (float x in new[] { -out_, out_ })
            foreach (float z in new[] { -far, -far / 3f, far / 3f, far })
                Put("Sputnik Lamp", m, new Vector3(x, 0f, z), 0f, 1f, ivory, crimson, gold, lampGlow);
    }

    /// <summary>A sunburst standing behind each hoop's backboard.</summary>
    static void Crowns()
    {
        MeshKit k = new MeshKit();
        Vector3 hub = new Vector3(0f, 10.5f, 0f);
        const int count = 15;
        for (int i = 0; i < count; i++)
        {
            float a = Mathf.Lerp(4f, 176f, i / (count - 1f)) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f), side = new Vector3(-dir.y, dir.x, 0f), z = Vector3.forward * 0.25f;
            float len = (i % 2 == 0 ? 15.5f : 12f) + Mathf.Abs(dir.x) * 4f;
            Vector3 foot = hub + dir * 3f, tip = hub + dir * len;
            float w0 = 0.2f, w1 = i % 2 == 0 ? 0.75f : 0.5f;
            k.Slot(i % 2);
            k.Face(foot - side * w0 + z, foot + side * w0 + z, tip + side * w1 + z, tip - side * w1 + z, Vector3.forward);
            k.Face(foot - side * w0 - z, foot + side * w0 - z, tip + side * w1 - z, tip - side * w1 - z, Vector3.back);
            k.Face(foot + side * w0 - z, foot + side * w0 + z, tip + side * w1 + z, tip + side * w1 - z, side);
            k.Face(foot - side * w0 - z, foot - side * w0 + z, tip - side * w1 + z, tip - side * w1 - z, -side);
            if (i % 2 == 0) k.Slot(2).Ball(tip + dir * 0.7f, 0.7f, 1f, 14);
        }
        Mesh m = k.Done("Sunburst");
        // The sun never shines on these faces: they carry a little light of their own
        Material rays = SportsballArt.Emissive("Sportsball Rays", new Color(0.95f, 0.68f, 0.22f), new Color(0.42f, 0.24f, 0.05f));
        Put("Red Sunburst", m, new Vector3(0f, 0f, -53.8f - KothMapBuilder.L), 0f, 1f, rays, ivory, lampGlow);
        Put("Blue Sunburst", m, new Vector3(0f, 0f, 53.8f + KothMapBuilder.L), 180f, 1f, rays, ivory, lampGlow);
    }

    /// <summary>Rocket cars circling over the rooftops.</summary>
    static void Traffic()
    {
        MeshKit k = new MeshKit();      // flies toward +Y in the mesh; turned to fly forward
        k.Slot(0).Lathe(Vector3.zero, MeshKit.Pts(0.5f, -3.4f, 0.95f, -2f, 1.2f, 0f, 1.05f, 1.6f, 0.6f, 3f, 0f, 4.2f), 18);
        k.Slot(1).Lathe(Vector3.zero, MeshKit.Pts(0.4f, -4f, 0.62f, -4f, 0.5f, -3.4f), 14);
        for (int i = 0; i < 3; i++)
            k.Slot(1).Fin(Vector3.zero, MeshKit.Pts(0.6f, -3.6f, 0.8f, -2f, 1.1f, -0.4f), MeshKit.Pts(2.2f, -4.4f, 2f, -2.9f, 1.15f, -0.3f), 0.14f, i * 120f + 90f);
        k.Slot(2).Ball(new Vector3(0f, 0.9f, 0f) + Vector3.forward * 0.75f, 0.75f, 1.5f, 14);
        k.Slot(3).Lathe(Vector3.zero, MeshKit.Pts(0f, -7.5f, 0.22f, -5.6f, 0.4f, -3.9f), 10);
        Mesh m = k.Done("Rocket Car");

        Transform lanes = new GameObject("Sky Traffic").transform;
        lanes.SetParent(root, false);
        for (int lane = 0; lane < 3; lane++)
        {
            Transform t = new GameObject("Lane " + (lane + 1)).transform;
            t.SetParent(lanes, false);
            SkyTraffic s = t.gameObject.AddComponent<SkyTraffic>();
            s.degreesPerSecond = new[] { 9f, -7f, 5.5f }[lane];
            float radius = new[] { 68f, 74f, 80f }[lane], y = new[] { 46f, 55f, 66f }[lane];
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + lane * 31f + (i % 2) * 14f;
                GameObject car = Put("Rocket Car", m, At(a, radius, y), 0f, 1.1f, i % 2 == 0 ? crimson : chrome, gold, glass, globe);
                GameObjectUtility.SetStaticEditorFlags(car, 0);
                car.transform.SetParent(t, true);
                // Degrees here run from X toward Z, a turn about +Y runs the other way
                Vector3 ahead = Vector3.Cross(Vector3.up, At(a, 1f)) * Mathf.Sign(s.degreesPerSecond);
                car.transform.rotation = Quaternion.LookRotation(Vector3.up, ahead) ;
            }
        }
    }
}
#endif
