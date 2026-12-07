using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small vector-drawing kit for procedural uGUI graphics (LCD segments, dial, trace, crosshair).
/// All positions are in the Graphic's local rect space.
/// </summary>
public static class UIShapes
{
    public static Color32 WithAlpha(Color c, float a)
    {
        c.a *= a;
        return c;
    }

    public static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        Color32 ca, Color32 cb, Color32 cc, Color32 cd)
    {
        int i = vh.currentVertCount;
        vh.AddVert(a, ca, Vector4.zero);
        vh.AddVert(b, cb, Vector4.zero);
        vh.AddVert(c, cc, Vector4.zero);
        vh.AddVert(d, cd, Vector4.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i + 2, i + 3, i);
    }

    public static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col)
    {
        Quad(vh, a, b, c, d, col, col, col, col);
    }

    public static void Rect(VertexHelper vh, Rect r, Color32 col)
    {
        Quad(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax),
            new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin), col);
    }

    public static void RectVertical(VertexHelper vh, Rect r, Color32 bottom, Color32 top)
    {
        Quad(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax),
            new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin), bottom, top, top, bottom);
    }

    /// <summary>Straight line segment with square ends, colors interpolated along it.</summary>
    public static void Line(VertexHelper vh, Vector2 p0, Vector2 p1, float width, Color32 c0, Color32 c1)
    {
        Vector2 d = p1 - p0;
        if (d.sqrMagnitude < 1e-8f) return;
        Vector2 n = new Vector2(-d.y, d.x).normalized * (width * 0.5f);
        Quad(vh, p0 - n, p0 + n, p1 + n, p1 - n, c0, c0, c1, c1);
    }

    public static void Line(VertexHelper vh, Vector2 p0, Vector2 p1, float width, Color32 col)
    {
        Line(vh, p0, p1, width, col, col);
    }

    /// <summary>Convex polygon as a triangle fan around its average point.</summary>
    public static void ConvexPolygon(VertexHelper vh, IList<Vector2> pts, Color32 col)
    {
        int n = pts.Count;
        if (n < 3) return;
        Vector2 c = Vector2.zero;
        for (int i = 0; i < n; i++) c += pts[i];
        c /= n;

        int start = vh.currentVertCount;
        vh.AddVert(c, col, Vector4.zero);
        for (int i = 0; i < n; i++) vh.AddVert(pts[i], col, Vector4.zero);
        for (int i = 0; i < n; i++) vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % n);
    }

    /// <summary>
    /// Polyline with mitered joints (no cracks on sharp spikes). Per-point colors allow fades.
    /// </summary>
    public static void Polyline(VertexHelper vh, IList<Vector2> pts, IList<Color32> cols, float width)
    {
        int n = pts.Count;
        if (n < 2) return;
        float hw = width * 0.5f;
        int start = vh.currentVertCount;

        for (int i = 0; i < n; i++)
        {
            Vector2 dPrev = i > 0 ? (pts[i] - pts[i - 1]) : (pts[1] - pts[0]);
            Vector2 dNext = i < n - 1 ? (pts[i + 1] - pts[i]) : (pts[i] - pts[i - 1]);
            dPrev = dPrev.sqrMagnitude > 1e-8f ? dPrev.normalized : Vector2.right;
            dNext = dNext.sqrMagnitude > 1e-8f ? dNext.normalized : dPrev;

            Vector2 tangent = dPrev + dNext;
            tangent = tangent.sqrMagnitude > 1e-6f ? tangent.normalized : dNext;
            Vector2 miter = new Vector2(-tangent.y, tangent.x);
            Vector2 segNormal = new Vector2(-dNext.y, dNext.x);
            float dot = Vector2.Dot(miter, segNormal);
            float len = Mathf.Min(hw / Mathf.Max(Mathf.Abs(dot), 0.25f), hw * 3f);

            Color32 c = cols[i];
            vh.AddVert(pts[i] - miter * len, c, Vector4.zero);
            vh.AddVert(pts[i] + miter * len, c, Vector4.zero);
        }

        for (int i = 0; i < n - 1; i++)
        {
            int a = start + i * 2;
            vh.AddTriangle(a, a + 1, a + 3);
            vh.AddTriangle(a + 3, a + 2, a);
        }
    }

    /// <summary>Filled disc with a radial gradient.</summary>
    public static void Disc(VertexHelper vh, Vector2 c, float r, Color32 inner, Color32 outer, int segments = 64)
    {
        int start = vh.currentVertCount;
        vh.AddVert(c, inner, Vector4.zero);
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            vh.AddVert(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, outer, Vector4.zero);
        }
        for (int i = 0; i < segments; i++) vh.AddTriangle(start, start + 1 + i, start + 2 + i);
    }

    /// <summary>
    /// Annular sector between radii r0 and r1, from angle a0 to a1 (degrees, counter-clockwise from +X).
    /// colorAt(t) gives the color at fraction t along the sweep; innerShade darkens the inner edge.
    /// </summary>
    public static void Arc(VertexHelper vh, Vector2 c, float r0, float r1, float a0, float a1, int segments,
        System.Func<float, Color> colorAt, float innerShade = 1f)
    {
        int start = vh.currentVertCount;
        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            float a = Mathf.Lerp(a0, a1, t) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Color outer = colorAt(t);
            Color inner = outer * innerShade;
            inner.a = outer.a;
            vh.AddVert(c + dir * r0, inner, Vector4.zero);
            vh.AddVert(c + dir * r1, outer, Vector4.zero);
        }
        for (int i = 0; i < segments; i++)
        {
            int a = start + i * 2;
            vh.AddTriangle(a, a + 1, a + 3);
            vh.AddTriangle(a + 3, a + 2, a);
        }
    }

    public static void Ring(VertexHelper vh, Vector2 c, float r0, float r1, Color col, int segments = 64)
    {
        Arc(vh, c, r0, r1, 0f, 360f, segments, t => col);
    }

    /// <summary>Rounded rectangle with a vertical gradient (convex, drawn as a fan).</summary>
    public static void RoundedRect(VertexHelper vh, Rect r, float radius, Color bottom, Color top, int cornerSegments = 6)
    {
        radius = Mathf.Clamp(radius, 0f, Mathf.Min(r.width, r.height) * 0.5f);
        List<Vector2> pts = new List<Vector2>(cornerSegments * 4 + 4);
        AddCorner(pts, new Vector2(r.xMax - radius, r.yMax - radius), radius, 0f, cornerSegments);
        AddCorner(pts, new Vector2(r.xMin + radius, r.yMax - radius), radius, 90f, cornerSegments);
        AddCorner(pts, new Vector2(r.xMin + radius, r.yMin + radius), radius, 180f, cornerSegments);
        AddCorner(pts, new Vector2(r.xMax - radius, r.yMin + radius), radius, 270f, cornerSegments);

        Vector2 center = r.center;
        int start = vh.currentVertCount;
        vh.AddVert(center, Color.Lerp(bottom, top, 0.5f), Vector4.zero);
        for (int i = 0; i < pts.Count; i++)
        {
            float t = r.height > 0f ? (pts[i].y - r.yMin) / r.height : 0.5f;
            vh.AddVert(pts[i], Color.Lerp(bottom, top, t), Vector4.zero);
        }
        for (int i = 0; i < pts.Count; i++)
            vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % pts.Count);
    }

    /// <summary>Outline of a rounded rectangle: a band of the given thickness inside r.</summary>
    public static void RoundedRectRing(VertexHelper vh, Rect r, float radius, float thickness, Color32 col, int cornerSegments = 8)
    {
        radius = Mathf.Clamp(radius, 0f, Mathf.Min(r.width, r.height) * 0.5f);
        float innerR = Mathf.Max(0f, radius - thickness);
        Rect ir = new Rect(r.xMin + thickness, r.yMin + thickness, r.width - thickness * 2f, r.height - thickness * 2f);
        if (ir.width <= 0f || ir.height <= 0f) return;
        List<Vector2> outer = new List<Vector2>(cornerSegments * 4 + 4);
        List<Vector2> inner = new List<Vector2>(cornerSegments * 4 + 4);
        AddCorner(outer, new Vector2(r.xMax - radius, r.yMax - radius), radius, 0f, cornerSegments);
        AddCorner(outer, new Vector2(r.xMin + radius, r.yMax - radius), radius, 90f, cornerSegments);
        AddCorner(outer, new Vector2(r.xMin + radius, r.yMin + radius), radius, 180f, cornerSegments);
        AddCorner(outer, new Vector2(r.xMax - radius, r.yMin + radius), radius, 270f, cornerSegments);
        AddCorner(inner, new Vector2(ir.xMax - innerR, ir.yMax - innerR), innerR, 0f, cornerSegments);
        AddCorner(inner, new Vector2(ir.xMin + innerR, ir.yMax - innerR), innerR, 90f, cornerSegments);
        AddCorner(inner, new Vector2(ir.xMin + innerR, ir.yMin + innerR), innerR, 180f, cornerSegments);
        AddCorner(inner, new Vector2(ir.xMax - innerR, ir.yMin + innerR), innerR, 270f, cornerSegments);
        int n = outer.Count;
        int start = vh.currentVertCount;
        for (int i = 0; i < n; i++)
        {
            vh.AddVert(outer[i], col, Vector4.zero);
            vh.AddVert(inner[i], col, Vector4.zero);
        }
        for (int i = 0; i < n; i++)
        {
            int a = start + i * 2, b = start + ((i + 1) % n) * 2;
            vh.AddTriangle(a, a + 1, b + 1);
            vh.AddTriangle(b + 1, b, a);
        }
    }

    /// <summary>Fills the four corners of r outside a rounded rectangle (paints rounded corners over a square picture).</summary>
    public static void RoundedCornerMask(VertexHelper vh, Rect r, float radius, Color32 col, int cornerSegments = 12)
    {
        radius = Mathf.Clamp(radius, 0f, Mathf.Min(r.width, r.height) * 0.5f);
        if (radius <= 0f) return;
        Vector2[] corners = { new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin) };
        Vector2[] centers =
        {
            new Vector2(r.xMax - radius, r.yMax - radius), new Vector2(r.xMin + radius, r.yMax - radius),
            new Vector2(r.xMin + radius, r.yMin + radius), new Vector2(r.xMax - radius, r.yMin + radius)
        };
        for (int k = 0; k < 4; k++)
        {
            int start = vh.currentVertCount;
            vh.AddVert(corners[k], col, Vector4.zero);
            for (int i = 0; i <= cornerSegments; i++)
                vh.AddVert(Polar(centers[k], radius, k * 90f + 90f * i / cornerSegments), col, Vector4.zero);
            for (int i = 0; i < cornerSegments; i++) vh.AddTriangle(start, start + 1 + i, start + 2 + i);
        }
    }

    public static void Triangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color32 col)
    {
        int i = vh.currentVertCount;
        vh.AddVert(a, col, Vector4.zero);
        vh.AddVert(b, col, Vector4.zero);
        vh.AddVert(c, col, Vector4.zero);
        vh.AddTriangle(i, i + 1, i + 2);
    }

    /// <summary>Ring sector of an ellipse (radii rx, ry; band thickness tx across x, ty across y).</summary>
    public static void EllipseArc(VertexHelper vh, Vector2 c, float rx, float ry, float tx, float ty, float a0, float a1, int segments,
        System.Func<Vector2, Color32> colorAt)
    {
        int start = vh.currentVertCount;
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Lerp(a0, a1, (float)i / segments) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 o = c + new Vector2(d.x * rx, d.y * ry);
            Vector2 n = c + new Vector2(d.x * Mathf.Max(0f, rx - tx), d.y * Mathf.Max(0f, ry - ty));
            vh.AddVert(o, colorAt(o), Vector4.zero);
            vh.AddVert(n, colorAt(n), Vector4.zero);
        }
        for (int i = 0; i < segments; i++)
        {
            int a = start + i * 2;
            vh.AddTriangle(a, a + 1, a + 3);
            vh.AddTriangle(a + 3, a + 2, a);
        }
    }

    /// <summary>Filled ellipse sector (a fan), e.g. a dome when a0=0, a1=180.</summary>
    public static void EllipseFan(VertexHelper vh, Vector2 c, float rx, float ry, float a0, float a1, int segments,
        System.Func<Vector2, Color32> colorAt)
    {
        int start = vh.currentVertCount;
        vh.AddVert(c, colorAt(c), Vector4.zero);
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Lerp(a0, a1, (float)i / segments) * Mathf.Deg2Rad;
            Vector2 p = c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
            vh.AddVert(p, colorAt(p), Vector4.zero);
        }
        for (int i = 0; i < segments; i++) vh.AddTriangle(start, start + 1 + i, start + 2 + i);
    }

    private static void AddCorner(List<Vector2> pts, Vector2 c, float r, float startDeg, int segments)
    {
        for (int i = 0; i <= segments; i++)
        {
            float a = (startDeg + 90f * i / segments) * Mathf.Deg2Rad;
            pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
        }
    }

    public static Vector2 Polar(Vector2 c, float radius, float degrees)
    {
        float a = degrees * Mathf.Deg2Rad;
        return c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
    }
}
