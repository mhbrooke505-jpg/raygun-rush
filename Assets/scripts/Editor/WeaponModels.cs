using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Makes the weapons' models, all in the same frame: metres, +Z forward, +Y up, the origin where the right palm holds it.
/// The kunai, Ray Burster, pitchfork and gas grenade are the supplied sculpts (Models/Weapons), painted here. The rocket
/// launcher and the shotgun are built from clean shapes after their pictures (Models/Reference), and the wrench, the fan
/// and the cigarette in its holder from scratch.
/// </summary>
public static class WeaponModels
{
    const string Src = "Assets/Models/Weapons";
    public const string Out = "Assets/Models/Weapons/Built";
    const int N = 1024;

    public static string PrefabPath(string name) => $"{Out}/{name}.prefab";

    [MenuItem("Tools/Raygun Rush/Rebuild Weapon Models")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(Out);
        AssetDatabase.Refresh();
        Launcher(); Shotgun(); RayBurster(); Wrench(); Kunai(); Pitchfork(); Grenade(); Cigarette(); Fan();
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ the sculpts

    /// <summary>A sculpt brought into the common frame. forward, up and grip are as listed with the models
    /// (in the .obj files' own axes; Unity's importer mirrors X).</summary>
    class Sculpt
    {
        public Vector3[] raw, v, n; public List<int[]> subs = new List<int[]>();
        public float scale;

        public Sculpt(string file, Vector3 forward, Vector3 up, Vector3 grip, float scale)
        {
            this.scale = scale;
            var m = AssetDatabase.LoadAssetAtPath<GameObject>($"{Src}/{file}.obj").GetComponentInChildren<MeshFilter>().sharedMesh;
            Vector3 M(Vector3 a) => new Vector3(-a.x, a.y, a.z);
            Vector3 f = M(forward).normalized, u = M(up).normalized, r = Vector3.Cross(u, f), g = M(grip);
            Vector3 Into(Vector3 a) => new Vector3(Vector3.Dot(a, r), Vector3.Dot(a, u), Vector3.Dot(a, f));
            raw = m.vertices; n = m.normals.Select(Into).ToArray();
            v = raw.Select(a => Into(a - g) * scale).ToArray();
            for (int i = 0; i < m.subMeshCount; i++) subs.Add(m.GetTriangles(i));
        }

        /// <summary>Splits submesh 0: triangles the test picks (by the middle of the raw sculpt) go to a new one; null = dropped.</summary>
        public void Split(Func<Vector3, bool> pick, bool drop = false)
        {
            var t = subs[0]; var a = new List<int>(); var b = new List<int>();
            for (int i = 0; i < t.Length; i += 3) (pick((raw[t[i]] + raw[t[i + 1]] + raw[t[i + 2]]) / 3f) ? b : a).AddRange(new[] { t[i], t[i + 1], t[i + 2] });
            subs[0] = a.ToArray();
            if (!drop) subs.Add(b.ToArray());
        }

        public Mesh ToMesh(string name, Vector2[] uv = null)
        {
            var m = new Mesh { name = name };
            var used = subs.SelectMany(s => s).Distinct().OrderBy(i => i).ToList();
            var at = new Dictionary<int, int>(); for (int i = 0; i < used.Count; i++) at[used[i]] = i;
            m.SetVertices(used.Select(i => v[i]).ToList()); m.SetNormals(used.Select(i => n[i]).ToList());
            if (uv != null) m.SetUVs(0, used.Select(i => uv[i]).ToList());
            m.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i].Select(k => at[k]).ToArray(), i);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>A straight-on view of a sculpt that its texture is painted in: both sides wear the same picture.</summary>
    class View
    {
        public Func<Vector3, Vector2> flat; Vector2 low; float size; public Vector2 lo, hi;
        public View(Sculpt s, Func<Vector3, Vector2> flat)
        {
            this.flat = flat;
            var q = s.raw.Select(flat).ToArray();
            lo = new Vector2(q.Min(a => a.x), q.Min(a => a.y)); hi = new Vector2(q.Max(a => a.x), q.Max(a => a.y));
            size = Mathf.Max(hi.x - lo.x, hi.y - lo.y) * 1.04f; low = (lo + hi) / 2f - Vector2.one * size / 2f;
        }
        public Vector2 Texel(Vector2 q) => (q - low) / size * N;
        public Vector2[] Uv(Sculpt s) => s.raw.Select(a => Texel(flat(a)) / N).ToArray();
        public Vector2 At(float x, float y, int res) => low + new Vector2(x, y) / res * size;
    }

    static Mesh Keep(Mesh m)
    {
        string path = $"{Out}/{m.name}.asset"; string name = m.name;
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old == null) { AssetDatabase.CreateAsset(m, path); return m; }
        EditorUtility.CopySerialized(m, old); old.name = name; old.UploadMeshData(false); EditorUtility.SetDirty(old);
        return old;
    }

    static Texture2D Texture(string name, int res, Func<int, int, Color> pixel)
    {
        var px = new Color[res * res];
        System.Threading.Tasks.Parallel.For(0, res, y => { for (int x = 0; x < res; x++) px[y * res + x] = pixel(x, y); });
        var t = new Texture2D(res, res, TextureFormat.RGB24, false); t.SetPixels(px);
        string path = $"{Out}/{name}.png";
        File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp.wrapMode != TextureWrapMode.Clamp || imp.anisoLevel != 4) { imp.wrapMode = TextureWrapMode.Clamp; imp.anisoLevel = 4; imp.maxTextureSize = 2048; imp.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Mat(string name, Color c, float metal, float smooth, Texture2D tex = null, Color glow = default, bool glass = false)
    {
        string path = $"{Out}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetTexture("_BaseMap", tex); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
        if (glow.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", glow);
            if (tex != null) m.SetTexture("_EmissionMap", tex);
        }
        if (glass)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_BlendModePreserveSpecular", 1f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Part(string name, Transform parent, Mesh mesh, params Material[] mats)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        return go;
    }
    static void Save(GameObject root, string name) { PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(name)); Object.DestroyImmediate(root); }
    static void Point(Transform parent, string name, Vector3 at) { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = at; }

    // ------------------------------------------------------------------ built from scratch

    static readonly Quaternion Ahead = Quaternion.Euler(90f, 0f, 0f);       // MeshKit turns shapes round Y: this lays them along Z

    /// <summary>The rocket launcher of the picture (Reference/rocket launcher.png), in clean round shapes and big enough to rest on a
    /// shoulder: it lies on the red canister, the right hand has the rear grip (the origin) and the left hand the leather band.</summary>
    public const float LauncherAxis = 0.15f;                  // the middle of the tube above the palm
    public static readonly Vector3 LauncherRest = new Vector3(0f, LauncherAxis - 0.088f, -0.20f);       // what lies on the shoulder
    public const float LauncherBand = 0.28f;                  // the middle of the leather band
    public const float LauncherRadius = 0.085f;
    static void Launcher()
    {
        const float R = LauncherRadius;
        var k = new MeshKit(); Vector3 mid = Vector3.up * LauncherAxis;
        const int chrome = 0, dark = 1, red = 2, wood = 3, dial = 4, ink = 5;
        void Turn(int slot, params float[] p) => k.Slot(slot).At(mid, Ahead).Lathe(Vector3.zero, MeshKit.Pts(p), 40);
        void Studs(int slot, float r, float z, int n, float size) { k.Slot(slot).At(mid, Ahead); for (int i = 0; i < n; i++) { float a = (i + 0.5f) * Mathf.PI * 2f / n; k.Ball(new Vector3(Mathf.Cos(a) * r, z, Mathf.Sin(a) * r), size, 1f, 10); } }

        // the tube, its collars and the band for the left hand
        Turn(chrome, R - 0.004f, 0.030f, R, 0.034f, R, 0.600f, R - 0.004f, 0.606f);
        foreach (float z in new[] { -0.012f, 0.598f }) { Turn(chrome, R - 0.01f, z, R + 0.008f, z + 0.002f, R + 0.011f, z + 0.006f, R + 0.011f, z + 0.036f, R + 0.008f, z + 0.040f, R - 0.01f, z + 0.042f); Studs(dark, R + 0.011f, z + 0.021f, 12, 0.0045f); }
        Turn(wood, R, 0.212f, R + 0.005f, 0.218f, R + 0.005f, 0.342f, R, 0.348f);
        foreach (float z in new[] { 0.204f, 0.346f }) Turn(chrome, R, z, R + 0.008f, z + 0.003f, R + 0.008f, z + 0.007f, R, z + 0.010f);

        // the dials, with a pipe from each
        foreach (float z in new[] { 0.075f, 0.153f, 0.403f, 0.479f, 0.555f })
            foreach (float s in new[] { -1f, 1f })
            {
                k.At(new Vector3(0f, LauncherAxis + 0.014f, z), Quaternion.LookRotation(Vector3.up, Vector3.right * s));
                k.Slot(chrome).Lathe(Vector3.zero, MeshKit.Pts(0.034f, 0.060f, 0.034f, 0.092f, 0.032f, 0.096f, 0.028f, 0.097f, 0.0265f, 0.093f), 28);
                k.Slot(dial).Lathe(Vector3.zero, MeshKit.Pts(0.0265f, 0.0925f, 0f, 0.0925f), 28);
                k.Slot(ink);
                for (int i = -3; i <= 3; i++) { var d = Quaternion.Euler(0f, i * 38f, 0f) * Vector3.forward; k.Ball(new Vector3(d.x * 0.0205f, 0.0925f, d.z * 0.0205f), 0.0014f, 0.4f, 6); }
                var tip = Quaternion.Euler(0f, 48f * s, 0f) * Vector3.forward;
                k.Tube(new[] { Vector3.up * 0.0935f - tip * 0.007f, Vector3.up * 0.0935f + tip * 0.019f }, 0.0011f, 6);
                k.Ball(Vector3.up * 0.0935f, 0.0028f, 0.6f, 8);
                k.Slot(chrome).At(new Vector3(0f, LauncherAxis, z), Quaternion.identity);
                k.Tube(MeshKit.Bent(0.020f, new Vector3(s * 0.086f, -0.014f, 0f), new Vector3(s * 0.088f, -0.058f, 0f), new Vector3(s * 0.050f, -0.066f, 0.026f)), 0.0095f, 14);
                k.Lathe(new Vector3(s * 0.086f, 0f, 0f), MeshKit.Pts(0.0095f, -0.036f, 0.013f, -0.034f, 0.013f, -0.025f, 0.0095f, -0.023f), 16);
            }

        // the carrying handle
        k.Slot(chrome).At(mid, Quaternion.identity);
        k.Tube(MeshKit.Bent(0.035f, new Vector3(0f, R - 0.01f, 0.115f), new Vector3(0f, R + 0.066f, 0.115f), new Vector3(0f, R + 0.066f, 0.475f), new Vector3(0f, R - 0.01f, 0.475f)), 0.0115f, 18);
        foreach (float z in new[] { 0.115f, 0.475f }) k.Lathe(new Vector3(0f, R, z), MeshKit.Pts(0.026f, -0.012f, 0.026f, 0.005f, 0.023f, 0.008f, 0.017f, 0.009f, 0.017f, 0.021f, 0.0115f, 0.023f), 22);

        // the canister on the shoulder, in its cage
        Turn(red, 0.066f, -0.372f, 0.071f, -0.366f, 0.071f, -0.010f);
        Turn(chrome, 0.030f, -0.406f, 0.050f, -0.404f, 0.066f, -0.398f, 0.076f, -0.386f, 0.079f, -0.372f, 0.079f, -0.350f, 0.076f, -0.344f, 0.070f, -0.342f);
        Turn(chrome, 0.058f, -0.452f, 0.050f, -0.436f, 0.040f, -0.420f, 0.036f, -0.398f);        // the exhaust
        Turn(dark, 0f, -0.442f, 0.053f, -0.448f, 0.058f, -0.452f);
        k.Slot(chrome).At(mid, Ahead);
        for (int i = 0; i < 8; i++)
        {
            float a = (i + 0.5f) * Mathf.PI / 4f; Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.081f;
            k.Tube(new[] { d + Vector3.up * -0.364f, d + Vector3.up * -0.008f }, 0.0052f, 10);
            k.Ball(d + Vector3.up * -0.366f, 0.0078f, 1f, 10);
        }
        foreach (float z in new[] { -0.115f, -0.255f }) k.Tube(Enumerable.Range(0, 40).Select(i => new Vector3(Mathf.Cos(i * Mathf.PI / 20f) * 0.083f, z, Mathf.Sin(i * Mathf.PI / 20f) * 0.083f)).ToArray(), 0.0068f, 10, true);

        // the horn, in eight petals, and the rocket in it
        Turn(dark, R - 0.014f, 0.636f, R - 0.014f, 0.690f);
        Studs(chrome, R - 0.014f, 0.665f, 10, 0.0055f);
        float[] hr = { 0.074f, 0.080f, 0.112f, 0.172f }, hz = { 0.676f, 0.694f, 0.780f, 0.895f };
        k.Slot(chrome).At(mid, Ahead);
        for (int i = 0; i < 8; i++)
        {
            float a0 = (i + 0.5f) * Mathf.PI / 4f, a1 = (i + 1.5f) * Mathf.PI / 4f;
            Vector3 P(float a, int j, float thick) => new Vector3(Mathf.Cos(a) * (hr[j] - thick), hz[j], Mathf.Sin(a) * (hr[j] - thick));
            Vector3 outwards = new Vector3(Mathf.Cos((a0 + a1) / 2f), 0f, Mathf.Sin((a0 + a1) / 2f));
            for (int j = 0; j < 3; j++)
            {
                Vector3 n = Vector3.Cross(P(a1, j, 0f) - P(a0, j, 0f), P(a0, j + 1, 0f) - P(a0, j, 0f)).normalized; if (Vector3.Dot(n, outwards) < 0f) n = -n;
                k.Face(P(a0, j, 0f), P(a1, j, 0f), P(a1, j + 1, 0f), P(a0, j + 1, 0f), n);
                k.Face(P(a0, j, 0.005f), P(a1, j, 0.005f), P(a1, j + 1, 0.005f), P(a0, j + 1, 0.005f), -n);
                k.Tube(new[] { P(a0, j, 0f), P(a0, j + 1, 0f) }, 0.003f, 8);                  // a seam between two petals
            }
            k.Tube(new[] { P(a0, 3, 0.0025f), P(a1, 3, 0.0025f) }, 0.0055f, 10);                // the rolled rim
            k.Ball(P(a0, 3, 0.0025f), i % 2 == 0 ? 0.0125f : 0.0055f, 1f, 14);
        }
        Turn(dark, 0.074f, 0.700f, 0f, 0.700f);
        Turn(red, 0.044f, 0.690f, 0.049f, 0.760f, 0.050f, 0.820f, 0.047f, 0.865f, 0.040f, 0.905f, 0.029f, 0.940f, 0.015f, 0.963f, 0.006f, 0.971f, 0f, 0.973f);
        Turn(chrome, 0.049f, 0.806f, 0.053f, 0.809f, 0.053f, 0.821f, 0.049f, 0.824f);

        // the rail with both grips, the trigger and its guard
        k.Slot(chrome).At(mid, Quaternion.identity).Box(new Vector3(0f, -R - 0.004f, 0.225f), new Vector3(0.034f, 0.026f, 0.45f), 0.006f);
        void Grip(float z, float lean)
        {
            k.At(new Vector3(0f, 0.050f, z), Quaternion.LookRotation(new Vector3(0f, -1f, lean), Vector3.forward));
            k.Slot(wood).Oval(Enumerable.Range(0, 8).Select(i => new Vector3(0f, 0f, i * 0.0175f)).ToArray(),
                new[] { new Vector2(0.0155f, 0.0205f), new Vector2(0.0165f, 0.0205f), new Vector2(0.0180f, 0.0225f), new Vector2(0.0180f, 0.0225f), new Vector2(0.0175f, 0.0220f), new Vector2(0.0180f, 0.0235f), new Vector2(0.0190f, 0.0255f), new Vector2(0.0195f, 0.0265f) }, 24);
            k.Slot(chrome).Oval(new[] { new Vector3(0f, 0f, 0.117f), new Vector3(0f, 0f, 0.119f), new Vector3(0f, 0f, 0.131f), new Vector3(0f, 0f, 0.134f) },
                new[] { new Vector2(0.019f, 0.026f), new Vector2(0.0225f, 0.0295f), new Vector2(0.0225f, 0.0295f), new Vector2(0.020f, 0.027f) }, 24);
        }
        Grip(0.016f, -0.36f); Grip(0.425f, 0.22f);
        k.Slot(dark).At(Vector3.zero, Quaternion.identity).Tube(MeshKit.Bent(0.014f, new Vector3(0f, 0.052f, 0.060f), new Vector3(0f, 0.028f, 0.052f), new Vector3(0f, 0.010f, 0.062f)), 0.0035f, 10);
        k.Slot(chrome).Tube(MeshKit.Bent(0.022f, new Vector3(0f, 0.054f, 0.092f), new Vector3(0f, 0.004f, 0.088f), new Vector3(0f, 0.004f, 0.024f)), 0.0034f, 10);

        var go = Part("Rocket Launcher", null, Keep(k.Done("Rocket Launcher")), Chrome(), Mat("Dark Steel", Rgb(52, 54, 62), 0.4f, 0.55f),
            Mat("Rocket Red", Rgb(186, 34, 26), 0.1f, 0.85f, null, new Color(0.35f, 0.03f, 0.015f) * 0.35f), Mat("Grip Wood", Rgb(112, 42, 34), 0f, 0.45f),
            Mat("Dial", Rgb(226, 212, 168), 0f, 0.5f), Mat("Ink", Rgb(28, 26, 28), 0f, 0.4f));
        Point(go.transform, "Muzzle", new Vector3(0f, LauncherAxis, 0.90f));
        Save(go, "Rocket Launcher");
    }
    static Material Chrome() => Mat("Chrome", Rgb(204, 208, 214), 0.65f, 0.82f);
    static void Kunai()
    {
        var s = new Sculpt("kunai", new Vector3(-1, -1, 0), Vector3.forward, new Vector3(0.55f, 0.55f, 0), 0.30f / 2.6f);
        var view = new View(s, a => new Vector2(-a.x, a.y));
        var tex = Painted("Kunai", view, 1024, u =>
        {
            float z = ((-u.x - u.y) / Mathf.Sqrt(2f) + 0.7778f) * s.scale;                      // along the blade, in metres
            if (z > 0.071f) return Rgb(44, 42, 54);
            if (z < -0.016f) return Rgb(30, 29, 38);
            return Mathf.Repeat(z * 160f + u.x * 0.8f, 1f) < 0.12f ? Rgb(150, 140, 154) : Rgb(206, 197, 210);      // wrapped handle
        });
        Save(Part("Kunai", null, Keep(s.ToMesh("Kunai", view.Uv(s))), Mat("Kunai", Color.white, 0.15f, 0.6f, tex)), "Kunai");
    }

    // ------------------------------------------------------------------ painted

    /// <summary>A colour per place in the side view, its edges smoothed.</summary>
    static Texture2D Painted(string name, View view, int res, Func<Vector2, Color> paint) => Texture(name, res, (x, y) =>
    {
        Color c = Color.clear;
        for (int k = 0; k < 9; k++) c += paint(view.At(x + (k % 3 + 0.5f) / 3f, y + (k / 3 + 0.5f) / 3f, res)) / 9f;
        c.a = 1f; return c;
    });
    static bool Inside(Vector2 q, params float[] v) { var p = new Vector2[v.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new Vector2(v[i * 2], v[i * 2 + 1]); return CharacterSkins.Inside(p, q); }
    static Color Rgb(int r, int g, int b) => CharacterSkins.Rgb(r, g, b);

    /// <summary>The shotgun of the picture (Reference/shotgun.png), measured there in pixels: a rounded brown body with steel parts on it.</summary>
    static void Shotgun()
    {
        const float S = 0.0015f;
        Vector2 At(float x, float y) => new Vector2((350f - x) * S, (114f - y) * S);                         // (forward, up)
        Vector2[] Line(params float[] p)                                                                     // its corners cut off twice: a smooth outline
        {
            var c = Enumerable.Range(0, p.Length / 2).Select(i => At(p[i * 2], p[i * 2 + 1])).ToArray();
            for (int n = 0; n < 2; n++) c = c.SelectMany((a, i) => new[] { Vector2.Lerp(a, c[(i + 1) % c.Length], 0.22f), Vector2.Lerp(a, c[(i + 1) % c.Length], 0.78f) }).ToArray();
            return c;
        }
        var k = new MeshKit();
        const int body = 0, dark = 1, light = 2, steel = 3, hole = 4;
        void Slab(int slot, Vector2[] line, Func<float, float> half, float round, float cell = 0.0050f)
        {
            float z0 = line.Min(a => a.x), z1 = line.Max(a => a.x), y0 = line.Min(a => a.y), y1 = line.Max(a => a.y);
            k.Slot(slot).At(Matrix4x4.identity).Net(p => MeshKit.Thick(MeshKit.Flat(line, new Vector2(p.z, p.y)), p.x, half(p.z), round), new Bounds(new Vector3(0f, (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(0.12f, y1 - y0 + 0.03f, z1 - z0 + 0.03f)), cell);
        }
        float Stock(float z) => Mathf.Lerp(0.027f, 0.032f, Mathf.SmoothStep(0f, 1f, (z + 0.10f) / 0.20f));
        Slab(body, Line(122, 44, 150, 35, 205, 30, 300, 24, 342, 20, 358, 24, 372, 40, 418, 42, 460, 50, 520, 66, 560, 66, 612, 50, 616, 80, 630, 148, 590, 140, 540, 127, 490, 119, 440, 104, 400, 86, 380, 82, 320, 80, 240, 80, 228, 88, 128, 88), Stock, 0.013f);
        Slab(dark, Line(606, 50, 622, 44, 627, 80, 645, 158, 628, 154, 613, 100), z => 0.0290f, 0.008f, 0.0045f);                                        // butt plate
        Slab(dark, Line(126, 80, 160, 82, 232, 82, 250, 108, 240, 121, 200, 124, 158, 119, 136, 106), z => 0.034f, 0.014f);                              // fore grip
        Slab(body, Line(322, 76, 380, 76, 371, 104, 377, 140, 372, 155, 360, 158, 350, 152, 344, 132, 331, 106), z => 0.019f, 0.0135f, 0.0040f);         // pistol grip
        // a rocket's trail in relief on the stock, and a wedge over the fore grip
        Vector2 s0 = At(392, 86), s1 = At(505, 80);
        k.Slot(light).Net(p =>
        {
            Vector2 q = new Vector2(p.z, p.y), e = s1 - s0; float f = Mathf.Clamp01(Vector2.Dot(q - s0, e) / e.sqrMagnitude);
            return MeshKit.Thick((q - s0 - e * f).magnitude - Mathf.Lerp(0.003f, 0.019f, Mathf.Sqrt(f)), p.x, Stock(p.z) + 0.004f, 0.004f);
        }, new Bounds(new Vector3(0f, (s0.y + s1.y) / 2f, (s0.x + s1.x) / 2f), new Vector3(0.1f, 0.07f, Mathf.Abs(s1.x - s0.x) + 0.07f)), 0.0045f);
        Slab(light, Line(206, 42, 268, 52, 206, 64), z => Stock(z) + 0.003f, 0.003f, 0.0040f);

        // three holes and five slots, on both sides
        foreach (float side in new[] { -1f, 1f })
        {
            foreach (float x in new[] { 238f, 254f, 270f })
            {
                Vector2 c = At(x, 70);
                k.At(new Vector3(0f, c.y, c.x), Quaternion.LookRotation(Vector3.up, Vector3.right * side));
                k.Slot(steel).Lathe(Vector3.zero, MeshKit.Pts(0.0098f, 0.028f, 0.0098f, 0.0335f, 0.0085f, 0.0345f, 0.0072f, 0.0335f), 20);
                k.Slot(hole).Lathe(Vector3.zero, MeshKit.Pts(0.0074f, 0.0332f, 0f, 0.0332f), 20);
            }
            k.Slot(hole).At(Matrix4x4.identity);
            for (int i = 0; i < 5; i++) { Vector2 a = At(146 + i * 10, 40), b = At(153 + i * 10, 54); k.Tube(new[] { new Vector3(side * 0.0300f, a.y, a.x), new Vector3(side * 0.0300f, b.y, b.x) }, 0.0030f, 8); k.Ball(new Vector3(side * 0.0300f, a.y, a.x), 0.0030f, 1f, 8); k.Ball(new Vector3(side * 0.0300f, b.y, b.x), 0.0030f, 1f, 8); }
        }

        // steel: barrel, cooling rings, the pointed muzzle, the comb on top, the sight and the trigger
        Vector2 bore = At(0, 45);
        void Turn(params float[] p) => k.Slot(steel).At(new Vector3(0f, bore.y, 0f), Ahead).Lathe(Vector3.zero, MeshKit.Pts(p), 32);
        float Z(float x) => (350f - x) * S;
        Turn(0.013f, Z(130), 0.013f, Z(30));
        Turn(0.013f, Z(127), 0.026f, Z(126), 0.029f, Z(123), 0.029f, Z(121), 0.020f, Z(118), 0.013f, Z(117));
        for (int i = 0; i < 5; i++) { float z = Z(112 - i * 10.5f), r = 0.0285f - i * 0.0012f; Turn(0.013f, z - 0.0045f, r - 0.002f, z - 0.0035f, r, z - 0.0015f, r, z + 0.0015f, r - 0.002f, z + 0.0035f, 0.013f, z + 0.0045f); }
        Turn(0.013f, Z(48), 0.022f, Z(46), 0.0345f, Z(42), 0.0365f, Z(38), 0.0345f, Z(34), 0.029f, Z(26), 0.021f, Z(16), 0.012f, Z(7), 0.005f, Z(2), 0f, Z(1));
        for (int i = 0; i < 11; i++)
        {
            float x = 214 + i * 8.6f, tall = 0.018f + 0.012f * Mathf.Sin((i + 1.5f) / 13f * Mathf.PI); Vector2 c = At(x, 30 - i * 0.6f);
            k.Slot(steel).At(new Vector3(0f, c.y, c.x), Quaternion.Euler(-8f, 0f, 0f)).Box(new Vector3(0f, tall / 2f - 0.004f, 0f), new Vector3(0.030f, tall + 0.008f, 0.0046f), 0.0016f);
        }
        Vector2 sight = At(386, 30);
        k.Slot(steel).At(Matrix4x4.identity).Net(p => MeshKit.Thick(new Vector2((p.z - sight.x) / 1.7f, p.y - sight.y).magnitude - 0.018f, p.x, 0.013f, 0.007f), new Bounds(new Vector3(0f, sight.y, sight.x), new Vector3(0.05f, 0.06f, 0.09f)), 0.003f);
        Vector2 tr = At(316, 80);
        k.Slot(steel).At(new Vector3(0f, tr.y, tr.x), Quaternion.identity);
        k.Tube(MeshKit.Bent(0.010f, new Vector3(0f, 0.006f, -0.006f), new Vector3(0f, -0.016f, -0.012f), new Vector3(0f, -0.032f, -0.002f)), 0.0034f, 10);
        k.Tube(MeshKit.Bent(0.020f, new Vector3(0f, 0.006f, 0.032f), new Vector3(0f, -0.040f, 0.026f), new Vector3(0f, -0.040f, -0.028f)), 0.0034f, 10);

        var go = Part("Shotgun", null, Keep(k.Done("Shotgun")), Mat("Shotgun", Rgb(122, 64, 46), 0.05f, 0.55f), Mat("Shotgun Dark", Rgb(76, 38, 30), 0.05f, 0.45f),
            Mat("Shotgun Light", Rgb(158, 92, 64), 0.05f, 0.6f), Chrome(), Mat("Ink", Rgb(28, 26, 28), 0f, 0.4f));
        Point(go.transform, "Muzzle", new Vector3(0f, bore.y, Z(0)));
        Save(go, "Shotgun");
    }

    /// <summary>The Ranger's melee: a chrome wrench for rockets, held like a hammer.</summary>
    static void Wrench()
    {
        var k = new MeshKit(); const int chrome = 0, red = 1, dark = 2;
        void Turn(int slot, params float[] p) => k.Slot(slot).At(Vector3.zero, Ahead).Lathe(Vector3.zero, MeshKit.Pts(p), 32);
        Turn(chrome, 0f, -0.112f, 0.010f, -0.110f, 0.017f, -0.103f, 0.0205f, -0.092f, 0.018f, -0.081f, 0.012f, -0.074f);
        var grip = new List<float> { 0.012f, -0.078f, 0.016f, -0.075f };
        for (int i = 0; i < 7; i++) { float z = -0.068f + i * 0.021f; grip.AddRange(new[] { 0.0180f, z, 0.0184f, z + 0.005f, 0.0180f, z + 0.012f, 0.0160f, z + 0.0165f }); }
        grip.AddRange(new[] { 0.0170f, 0.082f, 0.0135f, 0.086f });
        Turn(red, grip.ToArray());
        Turn(chrome, 0.0135f, 0.080f, 0.0205f, 0.084f, 0.0205f, 0.092f, 0.0145f, 0.096f, 0.0130f, 0.110f, 0.0120f, 0.190f, 0.0150f, 0.250f, 0.020f, 0.285f);
        foreach (float z in new[] { 0.118f, 0.128f, 0.138f }) Turn(dark, 0.0120f, z - 0.003f, 0.0165f, z - 0.002f, 0.0165f, z + 0.002f, 0.0120f, z + 0.003f);
        // the jaws: a round head with a slot cut into it, a little askew
        Vector2 c = new Vector2(0.335f, 0f); Vector2 way = new Vector2(Mathf.Cos(0.26f), Mathf.Sin(0.26f)), side = new Vector2(-way.y, way.x);
        k.Slot(chrome).At(Matrix4x4.identity).Net(p =>
        {
            Vector2 q = new Vector2(p.z, p.y) - c; float ahead = Vector2.Dot(q, way), off = Vector2.Dot(q, side);
            float head = new Vector2(q.magnitude, 0f).x - 0.066f, neck = Mathf.Max(Mathf.Abs(p.y) - 0.020f - (p.z - 0.26f) * 0.25f, Mathf.Max(0.255f - p.z, p.z - 0.32f));
            float h = Mathf.Max(0.02f - Mathf.Abs(head - neck), 0f) / 0.02f, shape = Mathf.Min(head, neck) - h * h * 0.005f;
            float slot = ahead > 0f ? Mathf.Abs(off) - 0.0235f : new Vector2(ahead, off).magnitude - 0.0235f;
            float flat = Mathf.Max(Mathf.Max(shape, -slot), ahead - 0.052f);
            return MeshKit.Thick(flat, p.x, 0.0165f, 0.0055f);
        }, new Bounds(new Vector3(0f, 0f, 0.33f), new Vector3(0.05f, 0.17f, 0.18f)), 0.0028f);
        foreach (float s in new[] { -1f, 1f })
        {
            k.At(new Vector3(0f, 0f, 0.288f), Quaternion.LookRotation(Vector3.forward, Vector3.right * s));
            k.Slot(red).Lathe(Vector3.zero, MeshKit.Pts(0.0125f, 0.012f, 0.0125f, 0.0175f, 0.010f, 0.0205f, 0.005f, 0.022f, 0f, 0.0225f), 24);
        }
        Save(Part("Wrench", null, Keep(k.Done("Wrench")), Chrome(), Mat("Rocket Red", Rgb(186, 34, 26), 0.1f, 0.85f, null, new Color(0.35f, 0.03f, 0.015f) * 0.35f), Mat("Dark Steel", Rgb(52, 54, 62), 0.4f, 0.55f)), "Wrench");
    }

    /// <summary>The Flapper's melee: a folding fan, open, black with gold scales. It spreads up and down (Y) around +Z, and faces sideways (X).</summary>
    static void Fan()
    {
        const int folds = 22; const float wide = 156f, inner = 0.105f, outer = 0.300f, pivot = -0.048f, deep = 0.0055f;
        var k = new MeshKit(); const int leaf = 0, stick = 1, gold = 2, silk = 3;
        Vector3 P(float f, float r, float x) { float a = Mathf.Lerp(-wide, wide, f) * 0.5f * Mathf.Deg2Rad; return new Vector3(x, Mathf.Sin(a) * r, pivot + Mathf.Cos(a) * r); }
        for (int i = 0; i < folds; i++)
        {
            float f0 = i / (float)folds, f1 = (i + 1f) / folds, x0 = i % 2 == 0 ? -deep : deep, x1 = -x0;
            for (int j = 0; j < 4; j++)
            {
                float r0 = Mathf.Lerp(inner, outer, j / 4f), r1 = Mathf.Lerp(inner, outer, (j + 1) / 4f), v0 = j / 4f, v1 = (j + 1) / 4f, s0 = Mathf.Lerp(0.5f, 1f, v0), s1 = Mathf.Lerp(0.5f, 1f, v1);
                Vector3 a = P(f0, r0, x0 * s0), b = P(f1, r0, x1 * s0), c = P(f1, r1, x1 * s1), d = P(f0, r1, x0 * s1), n = Vector3.Cross(b - a, d - a).normalized;
                foreach (float s in new[] { 1f, -1f })
                    k.Slot(leaf).Quad(a, b, c, d, n * s, n * s, n * s, n * s, new Vector2(f0, v0), new Vector2(f1, v0), new Vector2(f1, v1), new Vector2(f0, v1));
            }
        }
        for (int i = 0; i <= folds; i += 2)
        {
            bool guard = i == 0 || i == folds; float a = Mathf.Lerp(-wide, wide, i / (float)folds) * 0.5f;
            k.Slot(stick).At(new Vector3((i - folds / 2) * 0.00035f, 0f, pivot), Quaternion.Euler(-a, 0f, 0f));
            float l = guard ? outer + 0.004f : inner + 0.035f;
            k.Box(new Vector3(0f, 0f, l / 2f - 0.010f), new Vector3(guard ? 0.0060f : 0.0016f, guard ? 0.0125f : 0.0085f, l + 0.020f), guard ? 0.0016f : 0f);
            if (guard) k.Slot(gold).Box(new Vector3(0f, 0f, l - 0.006f), new Vector3(0.0072f, 0.0140f, 0.016f), 0.002f);
        }
        k.Slot(gold).At(new Vector3(0f, 0f, pivot), Quaternion.Euler(0f, 0f, 90f)).Lathe(Vector3.zero, MeshKit.Pts(0f, -0.0085f, 0.0045f, -0.0075f, 0.0060f, -0.005f, 0.0060f, 0.005f, 0.0045f, 0.0075f, 0f, 0.0085f), 18);
        // a tassel on its pin
        k.Slot(silk).At(new Vector3(0f, 0f, pivot), Quaternion.identity);
        k.Tube(MeshKit.Bent(0.012f, new Vector3(0f, 0f, 0f), new Vector3(0f, -0.010f, -0.028f), new Vector3(0f, -0.050f, -0.034f)), 0.0018f, 8);
        k.Lathe(new Vector3(0f, -0.050f, -0.034f), MeshKit.Pts(0.0105f, -0.062f, 0.0085f, -0.030f, 0.0050f, -0.012f), 14);
        k.Slot(gold).Ball(new Vector3(0f, -0.054f, -0.034f), 0.0070f, 1f, 14);
        k.Slot(silk).Lathe(new Vector3(0f, -0.050f, -0.034f), MeshKit.Pts(0f, -0.062f, 0.0105f, -0.062f), 14);

        var tex = Texture("Fan", 1024, (x, y) =>
        {
            Color c = Color.clear;
            for (int q = 0; q < 9; q++)
            {
                float u = (x + (q % 3 + 0.5f) / 3f) / 1024f, v = (y + (q / 3 + 0.5f) / 3f) / 1024f;
                c += Scales(u * 11f, v * 4.3f, v) / 9f;
            }
            c.a = 1f; return c;
        });
        Save(Part("Fan", null, Keep(k.Done("Fan")), Mat("Fan", Color.white, 0.1f, 0.35f, tex), Mat("Cigarette Holder", Rgb(24, 20, 24), 0.1f, 0.8f), Mat("Cigarette Gold", Rgb(224, 170, 84), 0.6f, 0.65f), Mat("Fan Silk", Rgb(168, 34, 40), 0f, 0.3f)), "Fan");
    }

    /// <summary>Rows of overlapping arches, gold on black.</summary>
    static Color Scales(float x, float y, float v)
    {
        Color black = Rgb(26, 22, 30), gold = Rgb(226, 178, 92);
        if (v > 0.955f || v < 0.045f) return gold;
        for (int row = Mathf.FloorToInt(y) - 1; row <= Mathf.FloorToInt(y); row++)           // the lower row lies on top
        {
            float off = (row & 1) * 0.5f, cx = Mathf.Round(x - off) + off, d = new Vector2((x - cx) * 2f, (y - row) * 1f).magnitude;
            if (d > 1.1f || y < row) continue;
            return d > 0.97f || (d > 0.70f && d < 0.76f) || (d > 0.46f && d < 0.52f) || d < 0.20f ? gold : black;
        }
        return black;
    }
    static void RayBurster()
    {
        var s = new Sculpt("ray burster", Vector3.forward, Vector3.up, new Vector3(0, -110, -230), 0.00036f);
        s.Split(c => c.z > -285f && c.z < -230f && c.y < -215f, drop: true);      // a loose rod floating beside the gun
        s.Split(c => c.y < 37f && c.z > -190f && c.z < -56f);                      // the drum, which glows
        var view = new View(s, a => new Vector2(a.z, a.y));
        Color steel = Rgb(112, 124, 138), gun = Rgb(58, 68, 84), brass = Rgb(204, 154, 80), wood = Rgb(112, 46, 34), woodDark = Rgb(78, 30, 24), black = Rgb(30, 30, 34);
        var tex = Painted("Ray Burster", view, 1024, u =>
        {
            var q = new Vector2(700f + u.x * 1.25f, 500f - u.y * 1.25f);
            if (q.x > 1138f) return q.y < 134f ? Rgb(150, 34, 28) : brass;                                // front sight, muzzle
            if (q.x > 884f) return steel;                                                                // barrel
            if (q.x > 734f) return q.x < 782f ? brass : Rgb(168, 120, 62);                                // collar and cone
            if (q.y < 104f) return brass;                                                                // knobs on top
            if (Inside(q, 96, 206, 96, 148, 118, 128, 216, 190, 300, 200, 270, 240, 96, 240)) return Rgb(150, 34, 28);      // side fin
            if (q.y < 192f) return gun;
            if (Inside(q, 336, 290, 364, 290, 338, 396, 246, 650, 60, 612, 178, 360, 160, 316, 90, 290))
                return Inside(q, 190, 372, 336, 372, 236, 594, 112, 570) ? wood : woodDark;
            if (q.y > 390f && q.x > 446f && q.x < 672f && q.y < 452f) return brass;                        // foot of the magazine well
            if (q.x < 446f && q.y > 420f) return woodDark;
            if (q.y > 452f) return brass;                                                                // the drum's front
            if (q.x > 362f && q.x < 456f && q.y > 296f && q.y < 386f) return black;                        // trigger
            return steel;
        });
        var green = Mat("Ray Drum", Rgb(14, 58, 38), 0.2f, 0.8f, null, new Color(0.03f, 0.55f, 0.20f) * 0.35f);
        var go = Part("Ray Burster", null, Keep(s.ToMesh("Ray Burster", view.Uv(s))), Mat("Ray Burster", Color.white, 0.3f, 0.55f, tex), green);
        float tip = s.v.Max(a => a.z);
        Point(go.transform, "Muzzle", new Vector3(0f, s.v.Where(a => a.z > tip - 0.01f).Average(a => a.y), tip));
        Save(go, "Ray Burster");
    }

    static void Pitchfork()
    {
        var s = new Sculpt("pitchfork", Vector3.up, Vector3.forward, new Vector3(0, 0.42f, 0), 0.9f);
        Save(Part("Pitchfork", null, Keep(s.ToMesh("Pitchfork")), Mat("Pitchfork Wood", Rgb(176, 124, 70), 0f, 0.3f), Mat("Pitchfork Metal", Rgb(70, 74, 82), 0.5f, 0.6f)), "Pitchfork");
    }

    /// <summary>The smoke bomb: its white shells are glass, with purple gas turning inside.</summary>
    static void Grenade()
    {
        const float scale = 0.13f / 2.64f;
        var s = new Sculpt("grenade", new Vector3(0, 0, -1), Vector3.up, Vector3.zero, scale);
        var go = new GameObject("Gas Grenade");
        var glass = Mat("Grenade Glass", new Color(0.80f, 0.66f, 1f, 0.30f), 0f, 0.92f, null, default, true);
        var trim = Mat("Grenade Trim", new Color(0.275f, 0.054f, 0.053f) * 1.5f, 0.1f, 0.6f);
        var mats = AssetDatabase.LoadAssetAtPath<GameObject>($"{Src}/grenade.obj").GetComponentInChildren<MeshRenderer>().sharedMaterials;
        Part("Shell", go.transform, Keep(s.ToMesh("Gas Grenade Shell")), mats.Select(m => m.name.Contains("006") ? trim : glass).ToArray());
        var gas = Texture("Grenade Gas", 512, (x, y) =>
        {
            float a = x / 512f * Mathf.PI * 2f, v = y / 512f;
            Vector2 at = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Sin(v * Mathf.PI) * 1.3f;
            float P(float k, float o) => Mathf.PerlinNoise(at.x * k + 20f + o + v * k * 1.7f, at.y * k + 40f - o);
            float n = P(2.2f + 0f, P(1.4f, 5f) * 2.4f) * 0.65f + P(5f, P(2f, 9f) * 2f) * 0.35f;
            return Color.Lerp(Rgb(44, 8, 92), Rgb(176, 92, 240), Mathf.SmoothStep(0f, 1f, (n - 0.25f) / 0.5f));
        });
        Part("Gas", go.transform, Keep(Sphere("Gas Grenade Core", 0.84f * scale)), Mat("Grenade Gas", Color.white, 0f, 0.2f, gas, Color.white * 0.3f));
        Save(go, "Gas Grenade");
    }

    static Mesh Sphere(string name, float r)
    {
        const int U = 32, V = 16;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int j = 0; j <= V; j++) for (int i = 0; i <= U; i++)
        {
            float a = i * Mathf.PI * 2f / U, b = j * Mathf.PI / V;
            v.Add(new Vector3(Mathf.Cos(a) * Mathf.Sin(b), -Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b))); uv.Add(new Vector2((float)i / U, (float)j / V));
            if (i < U && j < V) { int k = j * (U + 1) + i; t.AddRange(new[] { k, k + U + 1, k + 1, k + 1, k + U + 1, k + U + 2 }); }
        }
        var m = new Mesh { name = name }; m.SetVertices(v.Select(p => p * r).ToList()); m.SetNormals(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
        return m;
    }

    // ------------------------------------------------------------------ the cigarette

    /// <summary>A 1920s one: a long cigarette in a long black holder with gold fittings, 30 cm in all. Along +Z, held at the holder.</summary>
    public const float CigaretteLength = 0.118f;              // of the paper
    const float HolderEnd = 0.094f;                           // where the paper starts

    static Mesh Turned(string name, int slots, params (int slot, float[] p)[] parts)
    {
        var k = new MeshKit(); k.Slot(slots - 1);
        foreach (var (slot, p) in parts) k.Slot(slot).At(Vector3.zero, Ahead).Lathe(Vector3.zero, MeshKit.Pts(p), 20);
        return Keep(k.Done(name));
    }
    static Mesh Holder(string name, float from) => Turned(name, 2,
        (1, new[] { 0f, from - 0.180f, 0.0032f, from - 0.180f, 0.0042f, from - 0.177f, 0.0036f, from - 0.166f, 0.0034f, from - 0.160f }),
        (0, new[] { 0.0030f, from - 0.162f, 0.0034f, from - 0.120f, 0.0042f, from - 0.060f, 0.0052f, from - 0.018f }),
        (1, new[] { 0.0036f, from - 0.146f, 0.0046f, from - 0.145f, 0.0046f, from - 0.141f, 0.0036f, from - 0.140f }),
        (1, new[] { 0.0052f, from - 0.020f, 0.0066f, from - 0.018f, 0.0072f, from + 0.004f, 0.0066f, from + 0.0055f, 0.0050f, from + 0.0055f }));
    static Mesh Paper(string name, float from) => Turned(name, 2,
        (0, new[] { 0.0056f, from, 0.0056f, from + CigaretteLength }), (1, new[] { 0.0057f, from + 0.014f, 0.00585f, from + 0.0145f, 0.00585f, from + 0.0180f, 0.0057f, from + 0.0185f }));
    static Mesh Ember(string name, float from) => Turned(name, 2,
        (1, new[] { 0.0056f, from - 0.0005f, 0.0059f, from + 0.0005f, 0.0058f, from + 0.0035f, 0.0050f, from + 0.0050f }),
        (0, new[] { 0.0052f, from + 0.0040f, 0.0048f, from + 0.0085f, 0.0034f, from + 0.0120f, 0f, from + 0.0135f }));

    static void Cigarette()
    {
        Material lacquer = Mat("Cigarette Holder", Rgb(24, 20, 24), 0.1f, 0.8f), gold = Mat("Cigarette Gold", Rgb(224, 170, 84), 0.6f, 0.65f), paper = Mat("Cigarette Paper", Rgb(244, 238, 226), 0f, 0.2f),
            ember = Mat("Cigarette Ember", new Color(0.55f, 0.07f, 0.02f), 0f, 0.1f, null, new Color(1f, 0.16f, 0.015f) * 1.6f), ash = Mat("Cigarette Ash", Rgb(92, 88, 88), 0f, 0.05f);
        var go = new GameObject("Cigarette");
        Part("Holder", go.transform, Holder("Cigarette Holder", HolderEnd), lacquer, gold);
        Part("Cigarette", go.transform, Paper("Cigarette Paper", HolderEnd), paper, gold);
        Part("Lit", go.transform, Ember("Cigarette Lit", HolderEnd + CigaretteLength), ember, ash);
        Point(go.transform, "Ember", Vector3.forward * (HolderEnd + CigaretteLength + 0.010f));
        Save(go, "Cigarette");
        // the one being smoked, in three pieces that can burn down
        go = new GameObject("Cigarette In Pieces");
        Part("Holder", go.transform, Holder("Smoked Holder", 0f), lacquer, gold);
        Part("Paper", go.transform, Paper("Smoked Paper", 0f), paper, gold);
        Part("Tip", go.transform, Ember("Smoked Tip", 0f), ember, ash).transform.localPosition = Vector3.forward * CigaretteLength;
        Save(go, "Cigarette In Pieces");
    }
}