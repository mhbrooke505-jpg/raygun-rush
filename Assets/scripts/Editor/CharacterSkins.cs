using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Dresses the four character sculpts, which come chiselled, without textures or UVs: rounds them off (SmoothSculpt),
/// unwraps them, and paints every texel by where on the body it lies (CharacterArt), so that nothing is stretched round
/// the sides or shows up on the wrong one.
///
/// Every character gets a red, a blue and a no-team version. Skin, hair and faces stay natural.
/// </summary>
public static class CharacterSkins
{
    public const string ModelDir = "Assets/Models/Characters";
    public const string OutDir = "Assets/Models/Characters/Skins";
    public static readonly string[] Names = { "farmer", "ranger", "master", "flapper" };
    public static readonly string[] Teams = { "none", "red", "blue" };   // index = TeamMember team id

    /// <summary>Size of the maps that WeaponModels lines its pictures up with.</summary>
    const int Size = 2048;                               // of a character's texture
    /// <summary>The head starts here: it gets more texels, and its front gets the face.</summary>
    static float HeadFrom(string n) => n == "flapper" ? 1.40f : n == "farmer" ? 1.545f : n == "master" ? 1.55f : 1.585f;
    public static string MeshPath(string n) => $"{OutDir}/{n}_skinned.asset";
    public static string MaterialPath(string n, int team) => $"{OutDir}/{n}_{Teams[team]}.mat";

    [MenuItem("Tools/Raygun Rush/Rebuild Character Skins")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(OutDir);
        AssetDatabase.Refresh();
        foreach (var n in Names) Build(n);
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ one character

    /// <summary>A texel before team colours: what was painted, and how much of it belongs to the team
    /// (0 = skin, hair, face; 1 = cloth).</summary>
    internal struct Paint { public Color c; public float cloth; }

    /// <summary>How much of the chiselling is evened out where: hands, feet and feathers are too thin to take much.</summary>
    static float Evened(string n, Vector3 p)
    {
        float s = n == "ranger" ? 14f : 10f;
        if (p.y > HeadFrom(n) && Mathf.Abs(p.x) < 0.2f) s = n == "flapper" && p.y > 1.67f ? 1.5f : n == "farmer" && p.y < 1.60f ? 9f : 5f;
        if (Mathf.Abs(p.x) > 0.70f && p.y > 1.1f) s = 2f;
        if (p.y < 0.14f) s = Mathf.Min(s, n == "ranger" ? 6f : 2f);
        return s;
    }

    /// <summary>Over how long a way the body follows one bone and then the next (m). The hands and the head stay firm.</summary>
    static float Passing(string n, Vector3 p)
    {
        float x = Mathf.Abs(p.x);
        if (p.y > HeadFrom(n) - 0.03f && x < 0.2f) return 0f;
        if (x > 0.62f && p.y > 1.25f) return 0.05f;
        if (p.y < 0.2f) return 0.06f;
        if (n == "flapper" && x < 0.35f && p.y < 0.95f) return 0.25f;            // the dress
        if (n == "flapper" && x > 0.25f && p.y < 1.25f) return Mathf.Lerp(0.80f, 0.30f, (p.y - 0.8f) / 0.4f);            // the sleeves
        return n == "ranger" ? 0.20f : 0.16f;
    }

    /// <summary>The fringe on the Farmer's sleeves is too short to swing by itself: it was torn off the arm. It goes with the forearm.</summary>
    static BoneWeight Sewn(BoneWeight w, Transform[] bones)
    {
        int On(int i) => bones[i].name.EndsWith("Fringe") ? Array.IndexOf(bones, bones[i].parent) : i;
        w.boneIndex0 = On(w.boneIndex0); w.boneIndex1 = On(w.boneIndex1); w.boneIndex2 = On(w.boneIndex2); w.boneIndex3 = On(w.boneIndex3);
        return w;
    }

    static void Build(string n)
    {
        var smr = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/{n}.fbx").GetComponentInChildren<SkinnedMeshRenderer>();
        var src = smr.sharedMesh;
        var toWorld = smr.transform.localToWorldMatrix;
        var body = new SmoothSculpt(src.vertices.Select(v => toWorld.MultiplyPoint3x4(v)).ToArray(), src.triangles, src.boneWeights.Select(w => Sewn(w, smr.bones)).ToArray(), p => Evened(n, p), over: p => Passing(n, p));
        SoftFace(n, body);
        Vector2[] uv = Unwrap(n, body);
        SaveMesh(n, src, body, uv, toWorld.inverse);
        Paint[] atlas = PaintBody(n, body, uv);
        for (int t = 0; t < Teams.Length; t++)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            tex.SetPixels(atlas.Select(p => TeamColour(p, t)).ToArray());
            string path = $"{OutDir}/{n}_{Teams[t]}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp.wrapMode != TextureWrapMode.Clamp || imp.anisoLevel != 4)
            {
                imp.wrapMode = TextureWrapMode.Clamp; imp.anisoLevel = 4; imp.maxTextureSize = 2048;
                imp.SaveAndReimport();
            }
            string matPath = MaterialPath(n, t);
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, matPath); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.12f);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
        }
    }

    /// <summary>Light falls on the face as if it were rounder than it is: the sculpted brows, lips and chin would shade a simple face like a beard.</summary>
    static void SoftFace(string n, SmoothSculpt body)
    {
        var f = Faces[n]; float from = HeadFrom(n) - 0.02f;
        for (int i = 0; i < body.v.Length; i++)
        {
            var p = body.v[i];
            if (p.y < from || body.n[i].z < -0.1f) continue;
            float d = f.Away(new Vector2(-p.x, p.y));                  // 0 in the face, 1 outside it
            if (d >= 1f) continue;
            var round = new Vector3((p.x + f.middle.x) / f.half.x * 0.75f, (p.y - f.middle.y) / f.half.y * 0.30f + 0.12f, 1f).normalized;
            body.n[i] = Vector3.Slerp(body.n[i], round, 0.82f * (1f - Mathf.SmoothStep(0f, 1f, d))).normalized;
        }
    }

    /// <summary>One UV per triangle corner. The head is blown up for it: faces are looked at from close by.</summary>
    static Vector2[] Unwrap(string n, SmoothSculpt body)
    {
        float from = HeadFrom(n); Vector3 neck = new Vector3(0f, from, 0f);
        var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(body.v.Select(p => neck + (p - neck) * (Mathf.Abs(p.x) < 0.3f ? Mathf.Lerp(1f, 2f, Mathf.SmoothStep(0f, 1f, (p.y - from) / 0.06f)) : 1f)).ToList());
        m.SetNormals(body.n.ToList());
        m.SetTriangles(body.tris, 0);
        UnwrapParam.SetDefaults(out UnwrapParam u);
        u.hardAngle = 120f; u.packMargin = 8f / Size;
        var uv = Unwrapping.GeneratePerTriangleUV(m, u);
        Object.DestroyImmediate(m);
        if (uv == null || uv.Length != body.tris.Length) throw new Exception("could not unwrap " + n);
        return uv;
    }

    static void SaveMesh(string n, Mesh src, SmoothSculpt body, Vector2[] uv, Matrix4x4 back)
    {
        var map = new Dictionary<(int, Vector2Int), int>();
        var from = new List<int>(); var at = new List<Vector2>();
        var tris = new int[body.tris.Length];
        for (int c = 0; c < tris.Length; c++)
        {
            var key = (body.tris[c], Vector2Int.RoundToInt(uv[c] * (Size * 16f)));
            if (!map.TryGetValue(key, out int j)) { j = map[key] = from.Count; from.Add(body.tris[c]); at.Add(uv[c]); }
            tris[c] = j;
        }
        var m = new Mesh { name = n + "_skinned", indexFormat = from.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        m.SetVertices(from.Select(i => back.MultiplyPoint3x4(body.v[i])).ToList());
        m.SetNormals(from.Select(i => back.MultiplyVector(body.n[i]).normalized).ToList());
        m.SetUVs(0, at);
        m.boneWeights = from.Select(i => body.bones[i]).ToArray();
        m.bindposes = src.bindposes;
        m.triangles = tris;
        m.RecalculateBounds();
        var smr = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/{n}.fbx").GetComponentInChildren<SkinnedMeshRenderer>();
        foreach (string side in new[] { "Right", "Left" })
        {
            int bone = Array.FindIndex(smr.bones, b => b.name == side + "Hand");
            Curl(m, bone, side + " Grip", 0.026f, back.inverse, 1f);
            Curl(m, bone, side + " Hold", 0.085f, back.inverse, 0.55f);
        }
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath(n));
        if (old == null) AssetDatabase.CreateAsset(m, MeshPath(n));
        else { EditorUtility.CopySerialized(m, old); old.name = n + "_skinned"; EditorUtility.SetDirty(old); }
    }

    /// <summary>The sculpts' hands are stretched out flat and have no finger bones: a blend shape that bends the fingers round something
    /// this far from their middle (m), and the thumb towards it.</summary>
    static void Curl(Mesh m, int bone, string name, float round, Matrix4x4 toWorld, float thumbTurn)
    {
        // in the hand bone's own axes: +Y along the fingers, +Z out of the back of the hand, the thumb to one side
        Matrix4x4 bind = m.bindposes[bone], undo = bind.inverse;
        float unit = bind.MultiplyVector(toWorld.inverse.MultiplyVector(Vector3.right)).magnitude;          // a metre in those axes
        var v = m.vertices; var nrm = m.normals; var w = m.boneWeights; var t = m.triangles;
        float Share(BoneWeight b) => (b.boneIndex0 == bone ? b.weight0 : 0f) + (b.boneIndex1 == bone ? b.weight1 : 0f) + (b.boneIndex2 == bone ? b.weight2 : 0f) + (b.boneIndex3 == bone ? b.weight3 : 0f);
        var q = v.Select(p => bind.MultiplyPoint3x4(p) / unit).ToArray();
        var mine = Enumerable.Range(0, v.Length).Where(i => Share(w[i]) > 0.5f && q[i].y > 0.02f).ToList();
        float length = mine.Max(i => q[i].y);

        // the thumb: above some height the hand is in two pieces, and it is the shorter one
        var weld = new Dictionary<Vector3Int, int>(); var id = new int[v.Length];
        foreach (int i in mine) { var key = Vector3Int.RoundToInt(q[i] * 20000f); if (!weld.TryGetValue(key, out int j)) weld[key] = j = i; id[i] = j; }
        var isMine = new bool[v.Length]; foreach (int i in mine) isMine[i] = true;
        var faces = Enumerable.Range(0, t.Length / 3).Where(f => isMine[t[f * 3]] && isMine[t[f * 3 + 1]] && isMine[t[f * 3 + 2]]).Select(f => new[] { id[t[f * 3]], id[t[f * 3 + 1]], id[t[f * 3 + 2]] }).ToList();
        var thumb = new HashSet<int>(); float crotch = 0f;
        for (float y = 0.30f; y < 0.85f && thumb.Count == 0; y += 0.015f)
        {
            var up = new Dictionary<int, int>();
            int Find(int i) { if (!up.ContainsKey(i)) up[i] = i; while (up[i] != i) i = up[i] = up[up[i]]; return i; }
            foreach (var f in faces) if (f.All(i => q[i].y > y * length)) { up[Find(f[0])] = Find(f[1]); up[Find(f[1])] = Find(f[2]); }
            var parts = up.Keys.ToList().GroupBy(Find).Where(g => g.Count() > 12).OrderBy(g => g.Max(i => q[i].y)).ToList();
            if (parts.Count < 2) continue;
            foreach (int i in parts[0]) thumb.Add(i);
            crotch = y * length;
        }
        float side = thumb.Count == 0 ? 1f : Mathf.Sign(thumb.Average(i => q[i].x) - mine.Where(i => q[i].y > crotch && !thumb.Contains(id[i])).Average(i => q[i].x));

        float knuckle = length * 0.47f;
        var ring = mine.Where(i => q[i].y > knuckle * 0.95f && q[i].y < knuckle * 1.25f && !thumb.Contains(id[i])).ToList();
        float middle = ring.Average(i => q[i].z);
        Vector3 root = thumb.Count == 0 ? Vector3.zero : new Vector3(thumb.Average(i => q[i].x), crotch, 0f);
        root.z = thumb.Count == 0 ? 0f : thumb.Where(i => q[i].y < crotch + 0.02f).Select(i => q[i].z).DefaultIfEmpty(middle).Average();
        var dv = new Vector3[v.Length]; var dn = new Vector3[v.Length];
        foreach (int i in mine)
        {
            Vector3 p = q[i], to = p; Quaternion turn = Quaternion.identity;
            if (thumb.Contains(id[i]))
            {
                float f = Mathf.SmoothStep(0f, 1f, (p.y - crotch) / (0.12f * length) + 0.15f);
                turn = Quaternion.Euler(-34f * f * thumbTurn, 0f, 0f) * Quaternion.Euler(0f, side * 62f * f * thumbTurn, 0f);
                to = root + turn * (p - root);
            }
            else if (p.y > knuckle)
            {
                float a = Mathf.Min((p.y - knuckle) / round, 3.6f), h = round + p.z - middle;
                turn = Quaternion.Euler(-a * Mathf.Rad2Deg, 0f, 0f);
                to = new Vector3(p.x, knuckle + Mathf.Sin(a) * h, middle - round + Mathf.Cos(a) * h);
            }
            float share = Share(w[i]);
            dv[i] = (undo.MultiplyPoint3x4(to * unit) - v[i]) * share;
            Vector3 was = bind.MultiplyVector(nrm[i]).normalized;
            dn[i] = (undo.MultiplyVector(turn * was).normalized - nrm[i]) * share;
        }
        m.AddBlendShapeFrame(name, 100f, dv, dn, null);
    }

    /// <summary>Every texel looks up where on the body it is, and what is worn there.</summary>
    static Paint[] PaintBody(string n, SmoothSculpt b, Vector2[] uv)
    {
        var atlas = new Paint[Size * Size]; var got = new bool[Size * Size];
        var face = CharacterArt.Faces[n]; float chin = HeadFrom(n) - 0.02f;
        System.Threading.Tasks.Parallel.For(0, b.tris.Length / 3, t =>
        {
            int i = b.tris[t * 3], j = b.tris[t * 3 + 1], k = b.tris[t * 3 + 2];
            Vector2 A = uv[t * 3] * Size, B = uv[t * 3 + 1] * Size, C = uv[t * 3 + 2] * Size;
            float d = (B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x);
            if (Mathf.Abs(d) < 1e-9f) return;
            int x0 = Mathf.Max(0, (int)Mathf.Min(A.x, Mathf.Min(B.x, C.x))), x1 = Mathf.Min(Size - 1, (int)Mathf.Max(A.x, Mathf.Max(B.x, C.x)) + 1);
            int y0 = Mathf.Max(0, (int)Mathf.Min(A.y, Mathf.Min(B.y, C.y))), y1 = Mathf.Min(Size - 1, (int)Mathf.Max(A.y, Mathf.Max(B.y, C.y)) + 1);
            Vector3 facing = Vector3.Cross(b.v[j] - b.v[i], b.v[k] - b.v[i]).normalized;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    (float, float) Share(float px, float py) => (((B.x - px) * (C.y - py) - (B.y - py) * (C.x - px)) / d, ((C.x - px) * (A.y - py) - (C.y - py) * (A.x - px)) / d);
                    var (u, v) = Share(x + 0.5f, y + 0.5f);
                    if (u < -0.001f || v < -0.001f || u + v > 1.001f) continue;
                    var p = new Paint();
                    for (int q = 0; q < 9; q++)                    // nine looks per texel keep painted edges smooth
                    {
                        (u, v) = Share(x + (q % 3 + 0.5f) / 3f, y + (q / 3 + 0.5f) / 3f); float w = 1f - u - v;
                        var s = new CharacterArt.Spot(b.v[i] * u + b.v[j] * v + b.v[k] * w, facing);
                        var c = CharacterArt.At(n, s);
                        if (c.c == face.skin && s.y > chin && s.z > 0.02f && facing.z > 0.12f && face.At(new Vector2(s.h, s.y), out var f)) c.c = f;
                        p.c += c.c / 9f; p.cloth += c.cloth / 9f;
                    }
                    atlas[y * Size + x] = p; got[y * Size + x] = true;
                }
        });
        // beyond the edges of the pieces: the nearest colour, for the mip maps
        var queue = new Queue<int>(Enumerable.Range(0, got.Length).Where(i => got[i]));
        while (queue.Count > 0)
        {
            int i = queue.Dequeue(), x = i % Size, y = i / Size;
            if (x > 0) Spread(i, i - 1); if (x < Size - 1) Spread(i, i + 1); if (y > 0) Spread(i, i - Size); if (y < Size - 1) Spread(i, i + Size);
        }
        void Spread(int a, int c) { if (got[c]) return; got[c] = true; atlas[c] = atlas[a]; queue.Enqueue(c); }
        return atlas;
    }
    // ------------------------------------------------------------------ team colours

    static Color TeamColour(Paint p, int team)
    {
        Color.RGBToHSV(p.c, out float h, out float s, out float v);
        float off = Mathf.DeltaAngle(0f, h * 360f);           // the pictures are painted around red, hue 0
        Color c;
        float dull = (1f - s) * (1f - s) * (1f - s);           // blacks and whites need a nudge to show a team at all
        if (team == 2) c = Color.HSVToRGB(Mathf.Repeat((215f + off * 0.35f) / 360f, 1f), Mathf.Clamp01(s * 0.78f + 0.26f * dull), Mathf.Clamp01(v * 1.02f + 0.03f));
        else if (team == 1) c = Color.HSVToRGB(Mathf.Repeat((off * 0.8f) / 360f, 1f), Mathf.Clamp01(s * 0.94f + 0.20f * dull), v);
        else c = Color.HSVToRGB(Mathf.Repeat((24f + off * 0.5f) / 360f, 1f), s * 0.55f, v);
        return Color.Lerp(p.c, c, p.cloth);
    }

    // ------------------------------------------------------------------ faces

    /// <summary>Where the face is on the head: its middle and half its size, in metres as seen from the front.
    /// Measured in 0.2 mm steps from (500, 500) = the middle of the body at height y0, y downwards.</summary>
    class FaceArea
    {
        public Vector2 middle, half;
        public FaceArea(float y0, float left, float top, float right, float bottom)
        {
            middle = new Vector2(((left + right) / 2f - 500f) * 0.0002f, y0 - ((top + bottom) / 2f - 500f) * 0.0002f);
            half = new Vector2(right - left, bottom - top) * 0.0001f;
        }
        /// <summary>0 in the face, 1 outside it.</summary>
        public float Away(Vector2 q)
        {
            var d = q - middle; d.x /= half.x; d.y /= half.y;
            return Mathf.Clamp01((d.magnitude - 0.95f) / 0.25f);
        }
    }
    static readonly Dictionary<string, FaceArea> Faces = new Dictionary<string, FaceArea>
    {
        ["farmer"] = new FaceArea(1.60f, 100, -40, 890, 830), ["master"] = new FaceArea(1.62f, 165, 60, 850, 840),
        ["flapper"] = new FaceArea(1.50f, 70, 190, 640, 740), ["ranger"] = new FaceArea(1.68f, 160, 130, 850, 870)
    };

    internal static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

    public static bool Inside(Vector2[] poly, Vector2 q)
    {
        bool r = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if (poly[i].y > q.y != poly[j].y > q.y && q.x < (poly[j].x - poly[i].x) * (q.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) r = !r;
        return r;
    }
}
