#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds meshes in code for the editor builders (FxBuilder, SportsballCity): turned shapes, fins, tubes and
/// bevelled boxes, with one submesh per material slot. UVs are in metres unless said otherwise.
/// </summary>
public class MeshKit
{
    readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<List<int>> sub = new List<List<int>> { new List<int>() };
    int slot;

    /// <summary>Everything added from here on uses this material slot.</summary>
    public MeshKit Slot(int s)
    {
        while (sub.Count <= s) sub.Add(new List<int>());
        slot = s;
        return this;
    }

    Matrix4x4 place = Matrix4x4.identity;

    /// <summary>Everything added from here on is moved and turned like this (no stretching).</summary>
    public MeshKit At(Matrix4x4 m) { place = m; return this; }
    public MeshKit At(Vector3 position, Quaternion turn) { return At(Matrix4x4.TRS(position, turn, Vector3.one)); }

    /// <summary>A triangle seen from the side its normals point to, whatever order the corners come in.</summary>
    public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc)
    {
        if (!place.isIdentity)
        {
            a = place.MultiplyPoint3x4(a); b = place.MultiplyPoint3x4(b); c = place.MultiplyPoint3x4(c);
            na = place.MultiplyVector(na).normalized; nb = place.MultiplyVector(nb).normalized; nc = place.MultiplyVector(nc).normalized;
        }
        Vector3 face = Vector3.Cross(b - a, c - a);
        if (face.sqrMagnitude < 1e-12f) return;
        bool flip = Vector3.Dot(face, na + nb + nc) < 0f;
        int i = v.Count;
        v.Add(a); v.Add(b); v.Add(c);
        n.Add(na); n.Add(nb); n.Add(nc);
        uv.Add(ua); uv.Add(ub); uv.Add(uc);
        List<int> t = sub[slot];
        t.Add(i); t.Add(flip ? i + 2 : i + 1); t.Add(flip ? i + 1 : i + 2);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd,
        Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        Tri(a, b, c, na, nb, nc, ua, ub, uc);
        Tri(a, c, d, na, nc, nd, ua, uc, ud);
    }

    /// <summary>A flat four-cornered face; its UVs are metres along its own plane.</summary>
    public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
    {
        Quad(a, b, c, d, normal, normal, normal, normal, Planar(a, normal), Planar(b, normal), Planar(c, normal), Planar(d, normal));
    }

    static Vector2 Planar(Vector3 p, Vector3 normal)
    {
        float x = Mathf.Abs(normal.x), y = Mathf.Abs(normal.y), z = Mathf.Abs(normal.z);
        if (y >= x && y >= z) return new Vector2(p.x, p.z);
        return x >= z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
    }

    static Vector3 Spin(float radius, float y, float angle) { return new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius); }

    /// <summary>
    /// A shape turned around the Y axis through origin. profile: (radius, height) points, bottom to top on the outside.
    /// Bends sharper than 40° get a hard edge. flute above 0: that fraction of the radius is cut away between ribs.
    /// UVs: u runs uTurns times around, v is the height times vScale.
    /// </summary>
    public void Lathe(Vector3 origin, Vector2[] profile, int segments, float uTurns = 1f, float vScale = 1f, float flute = 0f,
        float fromDegrees = 0f, float toDegrees = 360f)
    {
        int count = profile.Length - 1;
        Vector2[] seg = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            Vector2 d = profile[i + 1] - profile[i];
            seg[i] = new Vector2(d.y, -d.x).normalized;      // (outward, up)
        }
        for (int i = 0; i < count; i++)
        {
            Vector2 n0 = seg[i], n1 = seg[i];
            if (i > 0 && Vector2.Dot(seg[i - 1], seg[i]) > 0.77f) n0 = (seg[i - 1] + seg[i]).normalized;
            if (i < count - 1 && Vector2.Dot(seg[i + 1], seg[i]) > 0.77f) n1 = (seg[i + 1] + seg[i]).normalized;
            for (int j = 0; j < segments; j++)
            {
                float f0 = j / (float)segments, f1 = (j + 1) / (float)segments;
                float a0 = Mathf.Lerp(fromDegrees, toDegrees, f0) * Mathf.Deg2Rad, a1 = Mathf.Lerp(fromDegrees, toDegrees, f1) * Mathf.Deg2Rad;
                float k0 = flute > 0f && j % 2 == 1 ? 1f - flute : 1f, k1 = flute > 0f && j % 2 == 0 ? 1f - flute : 1f;
                Vector3 a = Spin(profile[i].x * k0, profile[i].y, a0), b = Spin(profile[i].x * k1, profile[i].y, a1);
                Vector3 c = Spin(profile[i + 1].x * k1, profile[i + 1].y, a1), d = Spin(profile[i + 1].x * k0, profile[i + 1].y, a0);
                Vector3 na = Spin(n0.x, n0.y, a0), nb = Spin(n0.x, n0.y, a1), nc = Spin(n1.x, n1.y, a1), nd = Spin(n1.x, n1.y, a0);
                if (flute > 0f)
                {
                    // Facets: each side of a rib is flat
                    Vector3 face = Vector3.Cross(c - a, d - b).normalized;
                    Vector3 mid = Spin(n0.x, n0.y, (a0 + a1) * 0.5f);
                    if (Vector3.Dot(face, mid) < 0f) face = -face;
                    na = nb = nc = nd = face;
                }
                float v0 = profile[i].y * vScale, v1 = profile[i + 1].y * vScale;
                Quad(origin + a, origin + b, origin + c, origin + d, na, nb, nc, nd,
                    new Vector2(f0 * uTurns, v0), new Vector2(f1 * uTurns, v0), new Vector2(f1 * uTurns, v1), new Vector2(f0 * uTurns, v1));
            }
        }
    }

    /// <summary>A ball, or a flattened one (squash is its height over its width).</summary>
    public void Ball(Vector3 center, float radius, float squash = 1f, int segments = 20, float uTurns = 1f, float vScale = 1f)
    {
        int rows = Mathf.Max(6, segments / 2);
        Vector2[] p = new Vector2[rows + 1];
        for (int i = 0; i <= rows; i++)
        {
            float a = Mathf.Lerp(-90f, 90f, i / (float)rows) * Mathf.Deg2Rad;
            p[i] = new Vector2(i == 0 || i == rows ? 0f : Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * squash);
        }
        Lathe(center, p, segments, uTurns, vScale);
    }

    /// <summary>A flat blade standing out from the Y axis at an angle: inner and outer edges as (radius, height), same count.</summary>
    public void Fin(Vector3 origin, Vector2[] inner, Vector2[] outer, float thickness, float degrees)
    {
        Quaternion q = Quaternion.Euler(0f, -degrees, 0f);
        Vector3 side = q * Vector3.forward, half = side * (thickness * 0.5f);
        System.Func<Vector2, Vector3> at = p => origin + q * new Vector3(p.x, p.y, 0f);
        int last = inner.Length - 1;
        for (int i = 0; i < last; i++)
        {
            Vector3 a = at(inner[i]), b = at(outer[i]), c = at(outer[i + 1]), d = at(inner[i + 1]);
            Face(a + half, b + half, c + half, d + half, side);
            Face(a - half, b - half, c - half, d - half, -side);
            Vector3 along = (c - b).normalized, edge = Vector3.Cross(along, side).normalized;
            if (Vector3.Dot(edge, (b + c) - (a + d)) < 0f) edge = -edge;
            Face(b - half, b + half, c + half, c - half, edge);
        }
        Vector3 bottom = Vector3.Cross(at(outer[0]) - at(inner[0]), side).normalized;
        if (Vector3.Dot(bottom, at(outer[1]) - at(outer[0])) > 0f) bottom = -bottom;
        Face(at(inner[0]) - half, at(inner[0]) + half, at(outer[0]) + half, at(outer[0]) - half, bottom);
        Vector3 top = Vector3.Cross(at(outer[last]) - at(inner[last]), side).normalized;
        if (Vector3.Dot(top, at(outer[last]) - at(outer[last - 1])) < 0f) top = -top;
        Face(at(inner[last]) - half, at(inner[last]) + half, at(outer[last]) + half, at(outer[last]) - half, top);
    }

    /// <summary>A round tube along a path. closed joins the last point to the first.</summary>
    public void Tube(Vector3[] path, float radius, int section, bool closed = false)
    {
        int count = path.Length, spans = closed ? count : count - 1;
        Vector3[] right = new Vector3[count], up = new Vector3[count];
        float[] along = new float[count + 1];
        for (int i = 0; i < count; i++)
        {
            Vector3 prev = path[closed ? (i + count - 1) % count : Mathf.Max(0, i - 1)];
            Vector3 next = path[closed ? (i + 1) % count : Mathf.Min(count - 1, i + 1)];
            Vector3 t = (next - prev).normalized;
            Vector3 hint = Mathf.Abs(t.y) > 0.95f ? Vector3.right : Vector3.up;
            right[i] = i == 0 ? Vector3.Cross(hint, t).normalized : Vector3.ProjectOnPlane(right[i - 1], t).normalized;
            up[i] = Vector3.Cross(t, right[i]);
            along[i + 1] = along[i] + Vector3.Distance(path[i], path[(i + 1) % count]);
        }
        for (int i = 0; i < spans; i++)
        {
            int k = (i + 1) % count;
            for (int j = 0; j < section; j++)
            {
                float a0 = j * Mathf.PI * 2f / section, a1 = (j + 1) * Mathf.PI * 2f / section;
                Vector3 n0 = right[i] * Mathf.Cos(a0) + up[i] * Mathf.Sin(a0), n1 = right[i] * Mathf.Cos(a1) + up[i] * Mathf.Sin(a1);
                Vector3 n2 = right[k] * Mathf.Cos(a1) + up[k] * Mathf.Sin(a1), n3 = right[k] * Mathf.Cos(a0) + up[k] * Mathf.Sin(a0);
                float u0 = j / (float)section, u1 = (j + 1) / (float)section;
                Quad(path[i] + n0 * radius, path[i] + n1 * radius, path[k] + n2 * radius, path[k] + n3 * radius, n0, n1, n2, n3,
                    new Vector2(along[i], u0), new Vector2(along[i], u1), new Vector2(along[i + 1], u1), new Vector2(along[i + 1], u0));
            }
        }
    }

    /// <summary>A bar with an oval cross-section in the XY plane at each of the given centres (a grip), closed at its last end.</summary>
    public void Oval(Vector3[] at, Vector2[] half, int section)
    {
        for (int j = 0; j < section; j++)
        {
            float a0 = j * Mathf.PI * 2f / section, a1 = (j + 1) * Mathf.PI * 2f / section;
            Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
            System.Func<int, Vector2, Vector3> p = (i, d) => at[i] + new Vector3(d.x * half[i].x, d.y * half[i].y, 0f);
            System.Func<int, Vector2, Vector3> m = (i, d) => new Vector3(d.x / half[i].x, d.y / half[i].y, 0f).normalized;
            for (int i = 0; i < at.Length - 1; i++)
                Quad(p(i, d0), p(i, d1), p(i + 1, d1), p(i + 1, d0), m(i, d0), m(i, d1), m(i + 1, d1), m(i + 1, d0),
                    new Vector2(a0, i), new Vector2(a1, i), new Vector2(a1, i + 1), new Vector2(a0, i + 1));
            int e = at.Length - 1;
            Vector3 cap = (at[e] - at[e - 1]).normalized;
            Tri(at[e], p(e, d0), p(e, d1), cap, cap, cap, Vector2.zero, d0, d1);
        }
    }

    /// <summary>A box around the origin with its edges cut at 45° (bevel 0: a plain box).</summary>
    public void Box(Vector3 size, float bevel = 0f) { Box(Vector3.zero, size, bevel); }

    public void Box(Vector3 center, Vector3 size, float bevel = 0f)
    {
        Vector3 h = size * 0.5f, q = h - Vector3.one * bevel;
        for (int axis = 0; axis < 3; axis++)
            for (int s = -1; s <= 1; s += 2)
            {
                int u = (axis + 1) % 3, w = (axis + 2) % 3;
                Vector3 normal = Vector3.zero;
                normal[axis] = s;
                System.Func<int, int, Vector3> corner = (cu, cw) =>
                {
                    Vector3 p = Vector3.zero;
                    p[axis] = h[axis] * s; p[u] = q[u] * cu; p[w] = q[w] * cw;
                    return center + p;
                };
                Face(corner(-1, -1), corner(1, -1), corner(1, 1), corner(-1, 1), normal);
            }
        if (bevel <= 0f) return;
        for (int axis = 0; axis < 3; axis++)
        {
            int u = (axis + 1) % 3, w = (axis + 2) % 3;
            for (int su = -1; su <= 1; su += 2)
                for (int sw = -1; sw <= 1; sw += 2)
                {
                    Vector3 nu = Vector3.zero, nw = Vector3.zero, e = Vector3.zero;
                    nu[u] = su; nw[w] = sw; e[axis] = q[axis];
                    Vector3 a = Vector3.zero, b = Vector3.zero;
                    a[u] = h[u] * su; a[w] = q[w] * sw;
                    b[u] = q[u] * su; b[w] = h[w] * sw;
                    Face(center + a - e, center + a + e, center + b + e, center + b - e, (nu + nw).normalized);
                }
        }
        for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 s = new Vector3(x, y, z).normalized;
                    Vector3 a = center + new Vector3(h.x * x, q.y * y, q.z * z), b = center + new Vector3(q.x * x, h.y * y, q.z * z),
                        c = center + new Vector3(q.x * x, q.y * y, h.z * z);
                    Tri(a, b, c, s, s, s, Planar(a, s), Planar(b, s), Planar(c, s));
                }
    }

    /// <summary>Corners that are the same in every way become one vertex (about a fifth of the size).</summary>
    void Weld()
    {
        Dictionary<(Vector3Int, Vector3Int, Vector2Int), int> seen = new Dictionary<(Vector3Int, Vector3Int, Vector2Int), int>();
        List<Vector3> v2 = new List<Vector3>(), n2 = new List<Vector3>();
        List<Vector2> uv2 = new List<Vector2>();
        int[] map = new int[v.Count];
        for (int i = 0; i < v.Count; i++)
        {
            var key = (Vector3Int.RoundToInt(v[i] * 5000f), Vector3Int.RoundToInt(n[i] * 500f), Vector2Int.RoundToInt(uv[i] * 2000f));
            if (!seen.TryGetValue(key, out map[i]))
            {
                map[i] = v2.Count;
                seen[key] = v2.Count;
                v2.Add(v[i]); n2.Add(n[i]); uv2.Add(uv[i]);
            }
        }
        v.Clear(); v.AddRange(v2);
        n.Clear(); n.AddRange(n2);
        uv.Clear(); uv.AddRange(uv2);
        foreach (List<int> t in sub) for (int i = 0; i < t.Count; i++) t[i] = map[t[i]];
    }

    public Mesh Done(string name, bool tangents = false)
    {
        Weld();
        Mesh m = new Mesh { name = name };
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetUVs(0, uv);
        m.subMeshCount = sub.Count;
        for (int i = 0; i < sub.Count; i++) m.SetTriangles(sub[i], i);
        m.RecalculateBounds();
        if (tangents) m.RecalculateTangents();
        m.Optimize();
        return m;
    }

    /// <summary>The surface of a shape given by the distance to it (negative inside), as a net of little squares.</summary>
    public static void Net(System.Func<Vector3, float> At, Bounds b, float cell, List<Vector3> v, List<Vector3> n, List<int> t)
    {
        int X = Mathf.CeilToInt(b.size.x / cell) + 1, Y = Mathf.CeilToInt(b.size.y / cell) + 1, Z = Mathf.CeilToInt(b.size.z / cell) + 1;
        var f = new float[X * Y * Z];
        Vector3 P(int x, int y, int z) => b.min + new Vector3(x, y, z) * cell;
        int I(int x, int y, int z) => x + X * (y + Y * z);
        System.Threading.Tasks.Parallel.For(0, Z, z => { for (int y = 0; y < Y; y++) for (int x = 0; x < X; x++) f[I(x, y, z)] = At(P(x, y, z)); });
        var at = new int[f.Length];
        for (int z = 0; z < Z - 1; z++) for (int y = 0; y < Y - 1; y++) for (int x = 0; x < X - 1; x++)
        {
            at[I(x, y, z)] = -1; Vector3 sum = Vector3.zero; int count = 0;
            for (int e = 0; e < 12; e++)
            {
                int axis = e / 4, u = e & 1, w = (e >> 1) & 1;
                var c = new int[3]; c[(axis + 1) % 3] = u; c[(axis + 2) % 3] = w; var d = (int[])c.Clone(); d[axis] = 1;
                float fa = f[I(x + c[0], y + c[1], z + c[2])], fb = f[I(x + d[0], y + d[1], z + d[2])];
                if (fa < 0f == fb < 0f) continue;
                sum += Vector3.Lerp(P(x + c[0], y + c[1], z + c[2]), P(x + d[0], y + d[1], z + d[2]), fa / (fa - fb)); count++;
            }
            if (count == 0) continue;
            Vector3 p = sum / count; const float h = 0.0006f;
            Vector3 g = Vector3.up;
            for (int k = 0; k < 2; k++)
            {
                g = new Vector3(At(p + Vector3.right * h) - At(p - Vector3.right * h), At(p + Vector3.up * h) - At(p - Vector3.up * h), At(p + Vector3.forward * h) - At(p - Vector3.forward * h)).normalized;
                p -= g * At(p);
            }
            at[I(x, y, z)] = v.Count; v.Add(p); n.Add(g);
        }
        for (int z = 1; z < Z - 1; z++) for (int y = 1; y < Y - 1; y++) for (int x = 1; x < X - 1; x++)
            for (int axis = 0; axis < 3; axis++)
            {
                var o = new int[3]; o[axis] = 1;
                float fa = f[I(x, y, z)], fb = f[I(x + o[0], y + o[1], z + o[2])];
                if (fa < 0f == fb < 0f) continue;
                var u = new int[3]; u[(axis + 1) % 3] = 1; var w = new int[3]; w[(axis + 2) % 3] = 1;
                int q0 = at[I(x, y, z)], q1 = at[I(x - u[0], y - u[1], z - u[2])], q2 = at[I(x - u[0] - w[0], y - u[1] - w[1], z - u[2] - w[2])], q3 = at[I(x - w[0], y - w[1], z - w[2])];
                if (q0 < 0 || q1 < 0 || q2 < 0 || q3 < 0) continue;
                Add(q0, q1, q2); Add(q0, q2, q3);
            }
        void Add(int i, int j, int k)
        {
            bool flip = Vector3.Dot(Vector3.Cross(v[j] - v[i], v[k] - v[i]), n[i] + n[j] + n[k]) < 0f;
            t.Add(i); t.Add(flip ? k : j); t.Add(flip ? j : k);
        }
    }

    /// <summary>The same, added to this mesh.</summary>
    public void Net(System.Func<Vector3, float> distance, Bounds box, float cell)
    {
        List<Vector3> p = new List<Vector3>(), q = new List<Vector3>();
        List<int> t = new List<int>();
        Net(distance, box, cell, p, q, t);
        for (int i = 0; i < t.Count; i += 3)
            Tri(p[t[i]], p[t[i + 1]], p[t[i + 2]], q[t[i]], q[t[i + 1]], q[t[i + 2]], Vector2.zero, Vector2.zero, Vector2.zero);
    }

    /// <summary>The distance to the edge of a flat shape (negative inside).</summary>
    public static float Flat(Vector2[] v, Vector2 p)
    {
        float d = 1e9f; bool inside = false;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
        {
            Vector2 e = v[j] - v[i], w = p - v[i];
            d = Mathf.Min(d, (w - e * Mathf.Clamp01(Vector2.Dot(w, e) / e.sqrMagnitude)).magnitude);
            if (v[i].y > p.y != v[j].y > p.y && p.x < e.x * (p.y - v[i].y) / e.y + v[i].x) inside = !inside;
        }
        return inside ? -d : d;
    }

    /// <summary>A flat shape (its distance) given a thickness and round edges: half the thickness either side.</summary>
    public static float Thick(float flat, float across, float half, float round)
    {
        float a = flat + round, b = Mathf.Abs(across) - half + round;
        return Mathf.Min(Mathf.Max(a, b), 0f) + new Vector2(Mathf.Max(a, 0f), Mathf.Max(b, 0f)).magnitude - round;
    }

    /// <summary>A path through these corners, each rounded off with this radius.</summary>
    public static Vector3[] Bent(float radius, params Vector3[] c)
    {
        List<Vector3> p = new List<Vector3> { c[0] };
        for (int i = 1; i < c.Length - 1; i++)
        {
            Vector3 a = c[i] + (c[i - 1] - c[i]).normalized * radius, b = c[i] + (c[i + 1] - c[i]).normalized * radius;
            for (int k = 0; k <= 6; k++) { float t = k / 6f; p.Add(Vector3.Lerp(Vector3.Lerp(a, c[i], t), Vector3.Lerp(c[i], b, t), t)); }
        }
        p.Add(c[c.Length - 1]);
        return p.ToArray();
    }

    public static Vector2[] Pts(params float[] xy)
    {
        Vector2[] p = new Vector2[xy.Length / 2];
        for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
        return p;
    }
}
#endif
