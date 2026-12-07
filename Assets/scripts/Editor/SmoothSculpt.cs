using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Takes the chisel marks off a sculpt: evens out its flat cuts without shrinking it, then splits every triangle in
/// four along smooth curves (Loop's scheme), so that it is round where the sculpt had corners.
/// </summary>
internal class SmoothSculpt
{
    public Vector3[] v, n;
    public int[] tris;
    public BoneWeight[] bones;

    /// <summary>much: how many times each place is evened out, from 0 (stays as sculpted). over: how long the way from one bone to the next is there (m), 0 for as it came.</summary>
    public SmoothSculpt(Vector3[] w, int[] t, BoneWeight[] b, System.Func<Vector3, float> much, int splits = 1, float weld = 20000f, System.Func<Vector3, float> over = null)
    {
        // one vertex per place: the sculpts have one per facet
        var at = new Dictionary<Vector3Int, int>(); var pos = new List<Vector3>(); var bw = new List<BoneWeight>();
        var to = new int[w.Length];
        for (int i = 0; i < w.Length; i++)
        {
            var k = Vector3Int.RoundToInt(w[i] * weld);
            if (!at.TryGetValue(k, out to[i])) { to[i] = at[k] = pos.Count; pos.Add(w[i]); bw.Add(b != null ? b[i] : default); }
        }
        var tri = new List<int>();
        for (int i = 0; i < t.Length; i += 3)
        {
            int x = to[t[i]], y = to[t[i + 1]], z = to[t[i + 2]];
            if (x != y && y != z && z != x) { tri.Add(x); tri.Add(y); tri.Add(z); }
        }
        v = pos.ToArray(); bones = bw.ToArray(); tris = tri.ToArray();
        Even(v.Select(much).ToArray());
        if (over != null) Share(v.Select(over).ToArray());
        for (int i = 0; i < splits; i++) Split();
        Normals();
    }

    static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

    /// <summary>For every edge: the corners across from it, and how many triangles share it.</summary>
    Dictionary<long, (int a, int b, int c, int d, int n)> Edges()
    {
        var e = new Dictionary<long, (int, int, int, int, int)>();
        for (int i = 0; i < tris.Length; i += 3)
            for (int k = 0; k < 3; k++)
            {
                int a = tris[i + k], b = tris[i + (k + 1) % 3], c = tris[i + (k + 2) % 3];
                long key = Key(a, b);
                if (e.TryGetValue(key, out var x)) e[key] = (x.Item1, x.Item2, x.Item3, c, x.Item5 + 1); else e[key] = (a, b, c, -1, 1);
            }
        return e;
    }

    void Even(float[] much)
    {
        float most = much.Length > 0 ? much.Max() : 0f;
        if (most <= 0f) return;
        var near = v.Select(_ => new List<int>()).ToArray();
        foreach (var e in Edges().Values) { near[e.a].Add(e.b); near[e.b].Add(e.a); }
        for (int pass = 0; pass < Mathf.CeilToInt(most) * 2; pass++)
        {
            float k = pass % 2 == 0 ? 0.55f : -0.575f;              // in, then out again: the facets go and the volume stays (Taubin)
            var o = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                o[i] = v[i];
                float s = Mathf.Clamp01(much[i] - pass / 2);
                if (s <= 0f || near[i].Count == 0) continue;
                Vector3 sum = Vector3.zero; foreach (int j in near[i]) sum += v[j];
                o[i] += (sum / near[i].Count - v[i]) * (k * s);
            }
            v = o;
        }
    }

    /// <summary>Neighbours that follow different bones are torn apart when those move: lets the one pass into the other over a longer way, wherever it is shorter than this.</summary>
    void Share(float[] over)
    {
        int count = 0; foreach (var b in bones) count = Mathf.Max(count, Mathf.Max(Mathf.Max(b.boneIndex0, b.boneIndex1), Mathf.Max(b.boneIndex2, b.boneIndex3)) + 1);
        var w = new float[v.Length][];
        for (int i = 0; i < v.Length; i++)
        {
            var b = bones[i]; w[i] = new float[count];
            w[i][b.boneIndex0] += b.weight0; w[i][b.boneIndex1] += b.weight1; w[i][b.boneIndex2] += b.weight2; w[i][b.boneIndex3] += b.weight3;
        }
        var near = v.Select(_ => new List<int>()).ToArray(); var edges = Edges().Values.Select(e => (e.a, e.b, l: (v[e.a] - v[e.b]).magnitude)).ToArray();
        foreach (var e in edges) { near[e.a].Add(e.b); near[e.b].Add(e.a); }
        for (int pass = 0; pass < 400; pass++)
        {
            var steep = new bool[v.Length]; int left = 0;
            foreach (var (a, b, l) in edges)
            {
                float way = Mathf.Min(over[a], over[b]); if (way <= 0f) continue;
                float d = 0f; for (int k = 0; k < count; k++) d += Mathf.Abs(w[a][k] - w[b][k]);
                if (d * 0.5f * way > Mathf.Max(l, 0.002f) * 1.05f) { steep[a] = steep[b] = true; left++; }
            }
            if (left == 0) break;
            var o = new float[v.Length][];
            System.Threading.Tasks.Parallel.For(0, v.Length, i =>
            {
                if (!steep[i]) { o[i] = w[i]; return; }
                var x = new float[count]; float all = 0f;
                foreach (int j in near[i]) { float s = 1f / Mathf.Max(0.004f, (v[i] - v[j]).magnitude); all += s; for (int k = 0; k < count; k++) x[k] += w[j][k] * s; }
                for (int k = 0; k < count; k++) x[k] = Mathf.Lerp(w[i][k], x[k] / all, 0.6f);
                o[i] = x;
            });
            w = o;
        }
        for (int i = 0; i < v.Length; i++) bones[i] = Four(w[i].Select((x, k) => (k, x)));
    }

    void Split()
    {
        var edges = Edges();
        var p = new List<Vector3>(v.Length * 4); var bw = new List<BoneWeight>(v.Length * 4);
        var sum = new Vector3[v.Length]; var count = new int[v.Length]; var rim = new bool[v.Length];
        foreach (var e in edges.Values) { sum[e.a] += v[e.b]; sum[e.b] += v[e.a]; count[e.a]++; count[e.b]++; if (e.n != 2) rim[e.a] = rim[e.b] = true; }
        for (int i = 0; i < v.Length; i++)
        {
            float c = count[i], b = c > 3 ? 3f / (8f * c) : 3f / 16f;
            p.Add(rim[i] || c == 0 ? v[i] : v[i] * (1f - c * b) + sum[i] * b); bw.Add(bones[i]);
        }
        var mid = new Dictionary<long, int>();
        foreach (var e in edges)
        {
            var x = e.Value; mid[e.Key] = p.Count;
            p.Add(x.n == 2 && x.d >= 0 ? (v[x.a] + v[x.b]) * 0.375f + (v[x.c] + v[x.d]) * 0.125f : (v[x.a] + v[x.b]) * 0.5f);
            bw.Add(Mix(bones[x.a], bones[x.b]));
        }
        var o = new List<int>(tris.Length * 4);
        for (int i = 0; i < tris.Length; i += 3)
        {
            int a = tris[i], b = tris[i + 1], c = tris[i + 2], ab = mid[Key(a, b)], bc = mid[Key(b, c)], ca = mid[Key(c, a)];
            o.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
        }
        v = p.ToArray(); bones = bw.ToArray(); tris = o.ToArray();
    }

    static BoneWeight Mix(BoneWeight a, BoneWeight b)
    {
        var s = new Dictionary<int, float>();
        void Add(int i, float w) { if (w <= 0f) return; s.TryGetValue(i, out float x); s[i] = x + w; }
        foreach (var q in new[] { a, b }) { Add(q.boneIndex0, q.weight0); Add(q.boneIndex1, q.weight1); Add(q.boneIndex2, q.weight2); Add(q.boneIndex3, q.weight3); }
        return Four(s.Select(x => (x.Key, x.Value)));
    }

    static BoneWeight Four(IEnumerable<(int Key, float Value)> s)
    {
        var top = s.Where(x => x.Value > 0f).OrderByDescending(x => x.Value).Take(4).ToArray(); float all = top.Sum(x => x.Value);
        var r = new BoneWeight();
        for (int i = 0; i < top.Length; i++)
        {
            float w = top[i].Value / all;
            if (i == 0) { r.boneIndex0 = top[i].Key; r.weight0 = w; } else if (i == 1) { r.boneIndex1 = top[i].Key; r.weight1 = w; }
            else if (i == 2) { r.boneIndex2 = top[i].Key; r.weight2 = w; } else { r.boneIndex3 = top[i].Key; r.weight3 = w; }
        }
        return r;
    }

    void Normals()
    {
        n = new Vector3[v.Length];
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]], x = Vector3.Cross(b - a, c - a);
            n[tris[i]] += x; n[tris[i + 1]] += x; n[tris[i + 2]] += x;
        }
        for (int i = 0; i < n.Length; i++) n[i] = n[i].sqrMagnitude > 1e-20f ? n[i].normalized : Vector3.up;
    }
}