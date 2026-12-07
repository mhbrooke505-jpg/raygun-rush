using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The body of a menu button, drawn like a stamped tin sign from the poster: clipped (chamfered) corners,
/// a darker pressed-metal lip along the bottom, a soft drop shadow, a bright edge and a thin inner rule.
/// When lit (hovered) two small diamonds appear at its ends, like the lamps on an atomic-age marquee.
/// Graphic.color is the face colour, so RetroButtonFx drives it like an Image.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class SignShape : MaskableGraphic
{
    [Tooltip("Corner cut, in reference pixels (clamped to the button's size).")]
    public float chamfer = 10f;
    [Tooltip("Height of the darker lip under the face.")]
    public float depth = 4f;
    public Color edgeColor = new Color(0.95f, 0.90f, 0.80f, 0.55f);
    [Tooltip("Hovered: show the marquee diamonds.")]
    public bool lit;
    public bool pressed;

    static readonly List<Vector2> outer = new List<Vector2>(8), inner = new List<Vector2>(8);

    public void SetState(Color face, Color edge, bool isLit, bool isPressed)
    {
        bool dirty = edge != edgeColor || isLit != lit || isPressed != pressed;
        edgeColor = edge;
        lit = isLit;
        pressed = isPressed;
        if (color != face) color = face;          // marks the vertices dirty itself
        else if (dirty) SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width < 4f || r.height < 4f) return;

        Color face = color;
        float a = face.a;
        float d = Mathf.Min(depth, r.height * 0.15f);
        float c = Mathf.Min(chamfer, Mathf.Min(r.width, r.height) * 0.28f);

        // Shadow, then the lip (the sign's folded edge), then the face sitting on it
        Chamfered(outer, new Rect(r.xMin + 3f, r.yMin - 5f, r.width, r.height), c);
        UIShapes.ConvexPolygon(vh, outer, Retro.A(Color.black, a * 0.35f));
        Color lip = new Color(face.r * 0.45f, face.g * 0.45f, face.b * 0.45f, a);
        Chamfered(outer, r, c);
        UIShapes.ConvexPolygon(vh, outer, lip);

        float drop = pressed ? d * 0.6f : 0f;
        Rect body = new Rect(r.xMin, r.yMin + d - drop, r.width, r.height - d);
        Color top = Color.Lerp(face, Color.white, 0.10f);
        top.a = a;
        Chamfered(outer, body, c);
        Gradient(vh, outer, body, face, top);

        // Edge and inner rule
        Color edge = edgeColor;
        edge.a *= a;
        Ring(vh, body, c, 2f, edge);
        if (body.height >= 44f && body.width >= 120f)
        {
            Rect ir = new Rect(body.xMin + 5f, body.yMin + 5f, body.width - 10f, body.height - 10f);
            Color rule = edge;
            rule.a *= 0.45f;
            Ring(vh, ir, Mathf.Max(0f, c - 3f), 1f, rule);
        }

        // Marquee lamps
        if (lit && body.width >= 150f && body.height >= 36f)
        {
            float s = Mathf.Clamp(body.height * 0.09f, 3.5f, 6f);
            float inset = Mathf.Max(c, 10f) + s + 6f;
            Diamond(vh, new Vector2(body.xMin + inset, body.center.y), s, edge);
            Diamond(vh, new Vector2(body.xMax - inset, body.center.y), s, edge);
        }
    }

    /// <summary>The eight corners of r with its corners cut by c, counter-clockwise from the top right.</summary>
    public static void Chamfered(List<Vector2> pts, Rect r, float c)
    {
        pts.Clear();
        pts.Add(new Vector2(r.xMax - c, r.yMax));
        pts.Add(new Vector2(r.xMin + c, r.yMax));
        pts.Add(new Vector2(r.xMin, r.yMax - c));
        pts.Add(new Vector2(r.xMin, r.yMin + c));
        pts.Add(new Vector2(r.xMin + c, r.yMin));
        pts.Add(new Vector2(r.xMax - c, r.yMin));
        pts.Add(new Vector2(r.xMax, r.yMin + c));
        pts.Add(new Vector2(r.xMax, r.yMax - c));
    }

    static void Gradient(VertexHelper vh, List<Vector2> pts, Rect r, Color bottom, Color top)
    {
        int start = vh.currentVertCount;
        vh.AddVert(r.center, Color.Lerp(bottom, top, 0.5f), Vector4.zero);
        for (int i = 0; i < pts.Count; i++)
            vh.AddVert(pts[i], Color.Lerp(bottom, top, Mathf.InverseLerp(r.yMin, r.yMax, pts[i].y)), Vector4.zero);
        for (int i = 0; i < pts.Count; i++)
            vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % pts.Count);
    }

    /// <summary>A band of thickness t just inside the chamfered outline of r.</summary>
    public static void Ring(VertexHelper vh, Rect r, float c, float t, Color col)
    {
        if (r.width <= t * 2f || r.height <= t * 2f) return;
        Chamfered(outer, r, c);
        Chamfered(inner, new Rect(r.xMin + t, r.yMin + t, r.width - t * 2f, r.height - t * 2f), Mathf.Max(0f, c - t * 0.4142f));
        int start = vh.currentVertCount;
        for (int i = 0; i < 8; i++)
        {
            vh.AddVert(outer[i], col, Vector4.zero);
            vh.AddVert(inner[i], col, Vector4.zero);
        }
        for (int i = 0; i < 8; i++)
        {
            int p = start + i * 2, q = start + ((i + 1) % 8) * 2;
            vh.AddTriangle(p, p + 1, q + 1);
            vh.AddTriangle(q + 1, q, p);
        }
    }

    public static void Diamond(VertexHelper vh, Vector2 c, float s, Color col)
    {
        UIShapes.Quad(vh, c + new Vector2(0f, s), c + new Vector2(s, 0f), c + new Vector2(0f, -s), c + new Vector2(-s, 0f), col);
    }
}
