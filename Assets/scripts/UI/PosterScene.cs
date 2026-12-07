using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full-screen poster backdrop: navy night sky with stars and orbit trails, a big moon, a distant
/// atomic-age skyline and glass dome, and a cream-and-red saucer tower with spiral ramps,
/// framed by a weathered red tin-sign border. Static mesh (built once).
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class PosterScene : MaskableGraphic
{
    public float border = 24f;
    public float cornerRadius = 44f;
    [Tooltip("Colour behind the sign's rounded corners.")]
    public Color outside = new Color(0.04f, 0.035f, 0.04f, 1f);
    [Tooltip("Horizontal position of the tower (0 = left edge, 1 = right edge).")]
    [Range(0f, 1f)] public float towerX = 0.80f;
    public int seed = 1957;

    Rect r;
    float a;
    System.Random rng;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    public Rect Inner
    {
        get
        {
            Rect o = rectTransform.rect;
            return new Rect(o.xMin + border, o.yMin + border, o.width - border * 2f, o.height - border * 2f);
        }
    }

    Vector2 P(float u, float v) { return new Vector2(r.xMin + u * r.width, r.yMin + v * r.height); }
    float W(float u) { return u * r.width; }
    float H(float v) { return v * r.height; }
    float Rand() { return (float)rng.NextDouble(); }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect outer = rectTransform.rect;
        if (outer.width < 100f || outer.height < 100f) return;
        r = Inner;
        a = color.a;
        rng = new System.Random(seed);

        Sky(vh);
        Stars(vh);
        Orbits(vh);
        Moon(vh, P(0.50f, 0.47f), H(0.21f));
        Skyline(vh);
        Dome(vh);
        Tower(vh);
        Foreground(vh);
        Grain(vh);
        Sign(vh, outer);
    }

    // ---------------------------------------------------------------- sky
    void Sky(VertexHelper vh)
    {
        Color top = Retro.NavyDeep, mid = Retro.Navy, low = new Color(0.24f, 0.28f, 0.38f), horizon = new Color(0.55f, 0.45f, 0.40f);
        float y1 = r.yMin + r.height * 0.55f, y2 = r.yMin + r.height * 0.22f;
        UIShapes.RectVertical(vh, new Rect(r.xMin, y1, r.width, r.yMax - y1), Retro.A(mid, a), Retro.A(top, a));
        UIShapes.RectVertical(vh, new Rect(r.xMin, y2, r.width, y1 - y2), Retro.A(low, a), Retro.A(mid, a));
        UIShapes.RectVertical(vh, new Rect(r.xMin, r.yMin, r.width, y2 - r.yMin), Retro.A(horizon, a), Retro.A(low, a));
    }

    void Stars(VertexHelper vh)
    {
        for (int i = 0; i < 170; i++)
        {
            Vector2 p = P(Rand(), 0.35f + Rand() * 0.65f);
            float s = 1f + Rand() * 2.2f;
            UIShapes.Rect(vh, new Rect(p.x, p.y, s, s), Retro.A(Retro.Cream, a * (0.25f + Rand() * 0.6f)));
        }
        // A few four-point sparkles
        Vector2[] spark = { P(0.38f, 0.86f), P(0.47f, 0.62f), P(0.17f, 0.93f), P(0.64f, 0.95f) };
        foreach (Vector2 p in spark)
        {
            float s = H(0.022f);
            UIShapes.Line(vh, p + Vector2.left * s, p + Vector2.right * s, 1.6f, Retro.A(Retro.Cream, a * 0.9f));
            UIShapes.Line(vh, p + Vector2.down * s, p + Vector2.up * s, 1.6f, Retro.A(Retro.Cream, a * 0.9f));
            UIShapes.Disc(vh, p, 2.6f, Retro.A(Color.white, a), Retro.A(Retro.Cream, a * 0.3f), 10);
        }
    }

    void Orbits(VertexHelper vh)
    {
        // Long sweeping trails across the sky (thin, faint)
        UIShapes.EllipseArc(vh, P(0.95f, -0.55f), W(0.95f), H(1.45f), 2.2f, 2.2f, 95f, 162f, 90, p => Retro.A(Retro.Cream, a * 0.32f));
        UIShapes.EllipseArc(vh, P(1.05f, -0.30f), W(0.85f), H(1.05f), 1.6f, 1.6f, 100f, 168f, 90, p => Retro.A(Retro.Cream, a * 0.22f));
        UIShapes.EllipseArc(vh, P(0.20f, -0.90f), W(0.95f), H(1.75f), 2.6f, 2.6f, 32f, 78f, 90, p => Retro.A(Retro.Cream, a * 0.28f));
    }

    void Moon(VertexHelper vh, Vector2 c, float rad)
    {
        UIShapes.Disc(vh, c, rad * 1.18f, Retro.A(new Color(0.55f, 0.62f, 0.78f), a * 0.20f), Retro.A(Retro.Navy, 0f), 64);
        UIShapes.Disc(vh, c, rad, Retro.A(new Color(0.66f, 0.70f, 0.77f), a), Retro.A(new Color(0.34f, 0.39f, 0.50f), a), 96);
        // Craters
        for (int i = 0; i < 22; i++)
        {
            float ang = Rand() * Mathf.PI * 2f, d = Mathf.Sqrt(Rand()) * rad * 0.82f;
            Vector2 p = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * d;
            float cr = rad * (0.03f + Rand() * 0.09f);
            UIShapes.Disc(vh, p, cr, Retro.A(new Color(0.30f, 0.34f, 0.44f), a * 0.35f), Retro.A(new Color(0.45f, 0.50f, 0.60f), a * 0.15f), 18);
        }
        // Shadow side (lower right) as stacked translucent crescents
        for (int i = 1; i <= 6; i++)
        {
            float k = i / 6f;
            UIShapes.EllipseArc(vh, c, rad, rad, rad * 0.14f * k, rad * 0.14f * k, -110f, 40f, 48,
                p => Retro.A(Retro.NavyDeep, a * 0.10f));
        }
    }

    // ---------------------------------------------------------------- city
    void Skyline(VertexHelper vh)
    {
        float baseV = 0.08f;
        // Far layer: pale, slender spires and blocks
        Color far = new Color(0.60f, 0.53f, 0.50f), near = new Color(0.47f, 0.38f, 0.37f);
        for (int layer = 0; layer < 2; layer++)
        {
            Color col = layer == 0 ? far : near;
            int count = layer == 0 ? 26 : 18;
            for (int i = 0; i < count; i++)
            {
                float u = Rand() * 0.98f;
                if (Mathf.Abs(u - towerX) < 0.06f) continue;
                float h = (layer == 0 ? 0.10f + Rand() * 0.28f : 0.06f + Rand() * 0.16f);
                if (u > 0.40f && u < 0.62f) h *= 0.55f;           // keep the moon's lower edge clear
                float w = W(0.006f + Rand() * 0.016f);
                Vector2 b = P(u, baseV);
                float topY = b.y + H(h);
                Color32 c = Retro.A(col, a);
                Color32 lit = Retro.A(Color.Lerp(col, Retro.Cream, 0.25f), a);
                if (Rand() < 0.55f)
                {
                    // Needle spire with a collar
                    UIShapes.Quad(vh, b + Vector2.left * w, new Vector2(b.x - w * 0.45f, topY - H(0.05f)),
                        new Vector2(b.x + w * 0.45f, topY - H(0.05f)), b + Vector2.right * w, c, lit, lit, c);
                    UIShapes.Triangle(vh, new Vector2(b.x - w * 0.45f, topY - H(0.05f)), new Vector2(b.x, topY + H(0.04f)),
                        new Vector2(b.x + w * 0.45f, topY - H(0.05f)), lit);
                    UIShapes.Rect(vh, new Rect(b.x - w * 0.9f, topY - H(0.10f), w * 1.8f, H(0.008f)), lit);
                }
                else
                {
                    // Stepped block
                    UIShapes.RectVertical(vh, new Rect(b.x - w * 1.6f, b.y, w * 3.2f, H(h * 0.6f)), c, lit);
                    UIShapes.RectVertical(vh, new Rect(b.x - w, b.y, w * 2f, H(h)), c, lit);
                }
            }
        }
    }

    void Dome(VertexHelper vh)
    {
        Vector2 c = P(0.45f, 0.05f);
        float rx = W(0.17f), ry = H(0.13f);
        UIShapes.EllipseFan(vh, c, rx, ry, 0f, 180f, 64,
            p => Retro.A(Color.Lerp(new Color(0.66f, 0.58f, 0.52f), new Color(0.84f, 0.76f, 0.66f), (p.y - c.y) / ry), a));
        Color32 rib = Retro.A(new Color(0.46f, 0.38f, 0.36f), a * 0.8f);
        for (int i = 1; i < 8; i++)
        {
            float k = i / 8f;
            float x = Mathf.Cos(Mathf.PI * k);
            UIShapes.EllipseArc(vh, c, Mathf.Abs(x) * rx + 1.2f, ry, 1.2f, 1.2f, x >= 0 ? 0f : 90f, x >= 0 ? 90f : 180f, 24, p => rib);
        }
        for (int i = 1; i < 4; i++)
        {
            float k = i / 4f;
            float y = c.y + ry * k;
            float half = rx * Mathf.Sqrt(1f - k * k);
            UIShapes.Rect(vh, new Rect(c.x - half, y, half * 2f, 1.2f), rib);
        }
        UIShapes.EllipseArc(vh, c, rx, ry, 3f, 3f, 0f, 180f, 64, p => Retro.A(Retro.Cream, a * 0.7f));
    }

    // ---------------------------------------------------------------- tower
    void Tower(VertexHelper vh)
    {
        float cx = r.xMin + towerX * r.width;
        float baseY = r.yMin + H(0.0f);
        float shaftTop = r.yMin + H(0.58f);
        float baseHalf = W(0.055f), topHalf = W(0.022f);
        Color cream = Retro.Cream, shade = new Color(0.76f, 0.68f, 0.60f), red = Retro.Red, redShade = Retro.RedDark;

        // Back halves of the spiral ramps (behind the shaft)
        float[] ramps = { 0.10f, 0.22f, 0.34f, 0.46f };
        foreach (float v in ramps)
            Ramp(vh, cx, r.yMin + H(v), v, false);

        // Shaft: lit left half, shaded right half, red stripe down the middle
        Vector2 bl = new Vector2(cx - baseHalf, baseY), br = new Vector2(cx + baseHalf, baseY);
        Vector2 tl = new Vector2(cx - topHalf, shaftTop), tr = new Vector2(cx + topHalf, shaftTop);
        UIShapes.Quad(vh, bl, tl, new Vector2(cx, shaftTop), new Vector2(cx, baseY), Retro.A(cream, a));
        UIShapes.Quad(vh, new Vector2(cx, baseY), new Vector2(cx, shaftTop), tr, br, Retro.A(shade, a));
        float sb = baseHalf * 0.22f, st = topHalf * 0.30f;
        UIShapes.Quad(vh, new Vector2(cx - sb, baseY), new Vector2(cx - st, shaftTop), new Vector2(cx + st, shaftTop), new Vector2(cx + sb, baseY),
            Retro.A(red, a), Retro.A(red, a), Retro.A(redShade, a), Retro.A(redShade, a));
        // Outrigger legs
        UIShapes.Quad(vh, new Vector2(cx - baseHalf * 2.1f, baseY), new Vector2(cx - topHalf * 1.2f, r.yMin + H(0.42f)),
            new Vector2(cx - topHalf * 0.6f, r.yMin + H(0.42f)), new Vector2(cx - baseHalf * 1.55f, baseY), Retro.A(shade, a));
        UIShapes.Quad(vh, new Vector2(cx + baseHalf * 1.55f, baseY), new Vector2(cx + topHalf * 0.6f, r.yMin + H(0.42f)),
            new Vector2(cx + topHalf * 1.2f, r.yMin + H(0.42f)), new Vector2(cx + baseHalf * 2.1f, baseY), Retro.A(redShade, a));

        // Front halves of the ramps
        foreach (float v in ramps)
            Ramp(vh, cx, r.yMin + H(v), v, true);

        // Saucer deck
        float deckY = r.yMin + H(0.66f);
        float deckR = W(0.105f);
        // Underside (cream dish with red band)
        UIShapes.EllipseFan(vh, new Vector2(cx, deckY), deckR, H(0.085f), 180f, 360f, 64,
            p => Retro.A(Color.Lerp(shade, cream, Mathf.InverseLerp(cx + deckR, cx - deckR, p.x)), a));
        UIShapes.EllipseArc(vh, new Vector2(cx, deckY), deckR * 0.92f, H(0.075f), W(0.012f), H(0.02f), 200f, 340f, 48, p => Retro.A(red, a));
        // Window band
        float bandH = H(0.045f);
        UIShapes.RectVertical(vh, new Rect(cx - deckR, deckY, deckR * 2f, bandH), Retro.A(new Color(0.95f, 0.66f, 0.32f), a), Retro.A(Retro.Glow, a));
        for (int i = 1; i < 14; i++)
        {
            float x = cx - deckR + deckR * 2f * i / 14f;
            UIShapes.Rect(vh, new Rect(x - 1.2f, deckY, 2.4f, bandH), Retro.A(new Color(0.35f, 0.22f, 0.16f), a * 0.8f));
        }
        // Little silhouettes at the glass (people on the observation deck)
        for (int i = 0; i < 16; i++)
        {
            float x = cx - deckR * 0.92f + deckR * 1.84f * Rand();
            float h = bandH * (0.35f + Rand() * 0.2f);
            UIShapes.Rect(vh, new Rect(x, deckY + 2f, 2.6f, h), Retro.A(new Color(0.30f, 0.18f, 0.12f), a * 0.7f));
            UIShapes.Disc(vh, new Vector2(x + 1.3f, deckY + 2f + h + 1.6f), 1.9f, Retro.A(new Color(0.30f, 0.18f, 0.12f), a * 0.7f), Retro.A(new Color(0.30f, 0.18f, 0.12f), a * 0.7f), 8);
        }
        // Roof: red cap with cream rim
        float roofY = deckY + bandH;
        UIShapes.Rect(vh, new Rect(cx - deckR * 1.04f, roofY - 2f, deckR * 2.08f, H(0.012f)), Retro.A(cream, a));
        UIShapes.EllipseFan(vh, new Vector2(cx, roofY + H(0.010f)), deckR * 1.02f, H(0.07f), 0f, 180f, 64,
            p => Retro.A(Color.Lerp(redShade, red, Mathf.InverseLerp(cx + deckR, cx - deckR * 0.3f, p.x)), a));
        UIShapes.EllipseArc(vh, new Vector2(cx, roofY + H(0.010f)), deckR * 0.62f, H(0.045f), W(0.014f), H(0.006f), 0f, 180f, 48,
            p => Retro.A(cream, a));
        // Atom emblem on the dish
        Atom(vh, new Vector2(cx - deckR * 0.45f, deckY - H(0.03f)), H(0.022f));

        // Spire with rings
        float spireBase = roofY + H(0.06f), spireTop = r.yMax - H(0.01f);
        UIShapes.Quad(vh, new Vector2(cx - W(0.010f), spireBase), new Vector2(cx - 1.2f, spireTop), new Vector2(cx, spireTop),
            new Vector2(cx, spireBase), Retro.A(cream, a));
        UIShapes.Quad(vh, new Vector2(cx, spireBase), new Vector2(cx, spireTop), new Vector2(cx + 1.2f, spireTop),
            new Vector2(cx + W(0.010f), spireBase), Retro.A(shade, a));
        for (int i = 0; i < 4; i++)
        {
            float k = i / 4f;
            float y = Mathf.Lerp(spireBase + H(0.02f), spireTop - H(0.06f), k);
            float rx = Mathf.Lerp(W(0.045f), W(0.014f), k), ry = Mathf.Lerp(H(0.012f), H(0.005f), k);
            UIShapes.EllipseArc(vh, new Vector2(cx, y), rx, ry, 4f, 3f, 0f, 180f, 32, p => Retro.A(redShade, a));
            UIShapes.EllipseArc(vh, new Vector2(cx, y), rx, ry, 4f, 3f, 180f, 360f, 32, p => Retro.A(cream, a));
            UIShapes.Rect(vh, new Rect(cx - rx * 0.12f, y - 2f, rx * 0.24f, 4f), Retro.A(red, a));
        }
        // Beacon
        Vector2 tip = new Vector2(cx, spireTop);
        UIShapes.Disc(vh, tip, H(0.02f), Retro.A(new Color(1f, 0.4f, 0.3f), a * 0.35f), Retro.A(Retro.Red, 0f), 20);
        UIShapes.Disc(vh, tip, 3f, Retro.A(Color.white, a), Retro.A(new Color(1f, 0.5f, 0.4f), a), 10);
    }

    /// <summary>One turn of the spiral ramp around the shaft: back half (dark) or front half (cream with red edge).</summary>
    void Ramp(VertexHelper vh, float cx, float y, float v, bool front)
    {
        float rx = W(0.085f + 0.02f * (1f - v)), ry = H(0.028f);
        float t = 9f;
        if (!front)
        {
            UIShapes.EllipseArc(vh, new Vector2(cx, y), rx, ry, t, t * 0.6f, 0f, 180f, 40, p => Retro.A(new Color(0.55f, 0.42f, 0.38f), a));
            return;
        }
        UIShapes.EllipseArc(vh, new Vector2(cx, y - 3f), rx, ry, t * 0.5f, t * 0.5f, 180f, 360f, 40, p => Retro.A(Retro.Red, a));
        UIShapes.EllipseArc(vh, new Vector2(cx, y), rx, ry, t, t * 0.6f, 180f, 360f, 40,
            p => Retro.A(Color.Lerp(Retro.Cream, new Color(0.76f, 0.68f, 0.60f), Mathf.InverseLerp(cx - rx, cx + rx, p.x)), a));
        // Supports down to the ground-level ring
        UIShapes.Line(vh, new Vector2(cx - rx * 0.92f, y - ry * 0.3f), new Vector2(cx - rx * 0.92f, y - H(0.12f)), 2.4f, Retro.A(Retro.CreamDim, a * 0.8f));
        UIShapes.Line(vh, new Vector2(cx + rx * 0.92f, y - ry * 0.3f), new Vector2(cx + rx * 0.92f, y - H(0.12f)), 2.4f, Retro.A(new Color(0.6f, 0.5f, 0.46f), a * 0.8f));
    }

    void Atom(VertexHelper vh, Vector2 c, float rad)
    {
        Color32 col = Retro.A(Retro.Red, a);
        UIShapes.EllipseArc(vh, c, rad, rad * 0.38f, 1.8f, 1.8f, 0f, 360f, 32, p => col);
        // Rotated orbits: draw as polylines
        for (int k = 0; k < 2; k++)
        {
            float rot = (k == 0 ? 60f : -60f) * Mathf.Deg2Rad;
            List<Vector2> pts = new List<Vector2>();
            List<Color32> cols = new List<Color32>();
            for (int i = 0; i <= 32; i++)
            {
                float t = i / 32f * Mathf.PI * 2f;
                Vector2 e = new Vector2(Mathf.Cos(t) * rad, Mathf.Sin(t) * rad * 0.38f);
                pts.Add(c + new Vector2(e.x * Mathf.Cos(rot) - e.y * Mathf.Sin(rot), e.x * Mathf.Sin(rot) + e.y * Mathf.Cos(rot)));
                cols.Add(col);
            }
            UIShapes.Polyline(vh, pts, cols, 1.8f);
        }
        UIShapes.Disc(vh, c, rad * 0.16f, col, col, 10);
    }

    // ---------------------------------------------------------------- foreground
    void Foreground(VertexHelper vh)
    {
        // Sweeping monorail rail across the lower left
        Vector2 c = P(-0.05f, -0.75f);
        UIShapes.EllipseArc(vh, c, W(0.42f), H(0.92f), 14f, 10f, 18f, 88f, 64, p => Retro.A(Retro.RedDark, a));
        UIShapes.EllipseArc(vh, c + new Vector2(0f, 4f), W(0.42f), H(0.92f), 4f, 4f, 18f, 88f, 64, p => Retro.A(Retro.Cream, a * 0.85f));
        // Dark tree line along the bottom
        Color32 dark = Retro.A(new Color(0.14f, 0.12f, 0.09f), a), dark2 = Retro.A(new Color(0.20f, 0.17f, 0.12f), a);
        for (int i = 0; i < 70; i++)
        {
            float u = i / 69f;
            float rad = H(0.018f + Rand() * 0.03f);
            UIShapes.Disc(vh, P(u, 0.005f + Rand() * 0.02f), rad, dark2, dark, 14);
        }
        UIShapes.Rect(vh, new Rect(r.xMin, r.yMin, r.width, H(0.015f)), dark);
    }

    void Grain(VertexHelper vh)
    {
        // Printed-poster speckle
        for (int i = 0; i < 900; i++)
        {
            Vector2 p = P(Rand(), Rand());
            float s = 1f + Rand() * 1.6f;
            bool light = Rand() < 0.5f;
            UIShapes.Rect(vh, new Rect(p.x, p.y, s, s), light ? Retro.A(Retro.Cream, a * 0.05f) : Retro.A(Color.black, a * 0.07f));
        }
        // Darkened top edge
        UIShapes.RectVertical(vh, new Rect(r.xMin, r.yMax - H(0.12f), r.width, H(0.12f)), Retro.A(Color.black, 0f), Retro.A(Color.black, a * 0.25f));
    }

    // ---------------------------------------------------------------- tin sign border
    void Sign(VertexHelper vh, Rect outer)
    {
        UIShapes.RoundedCornerMask(vh, outer, cornerRadius, Retro.A(outside, a));
        UIShapes.RoundedRectRing(vh, outer, cornerRadius, border + 2f, Retro.A(Retro.Red, a));
        // Weathering: chipped lighter flecks and dark rust spots on the border
        for (int i = 0; i < 520; i++)
        {
            float t = Rand();
            Vector2 p;
            float d = Rand() * border;
            int side = (int)(Rand() * 4f);
            if (side == 0) p = new Vector2(Mathf.Lerp(outer.xMin + cornerRadius, outer.xMax - cornerRadius, t), outer.yMax - d);
            else if (side == 1) p = new Vector2(Mathf.Lerp(outer.xMin + cornerRadius, outer.xMax - cornerRadius, t), outer.yMin + d);
            else if (side == 2) p = new Vector2(outer.xMin + d, Mathf.Lerp(outer.yMin + cornerRadius, outer.yMax - cornerRadius, t));
            else p = new Vector2(outer.xMax - d, Mathf.Lerp(outer.yMin + cornerRadius, outer.yMax - cornerRadius, t));
            float s = 1.5f + Rand() * 3.5f;
            Color c = Rand() < 0.55f ? new Color(0.93f, 0.68f, 0.52f, 0.45f) : new Color(0.30f, 0.06f, 0.04f, 0.55f);
            UIShapes.Rect(vh, new Rect(p.x - s * 0.5f, p.y - s * 0.5f, s, s * (0.6f + Rand())), Retro.A(c, a));
        }
        Rect inner = new Rect(outer.xMin + border, outer.yMin + border, outer.width - border * 2f, outer.height - border * 2f);
        UIShapes.RoundedRectRing(vh, new Rect(inner.xMin - 3f, inner.yMin - 3f, inner.width + 6f, inner.height + 6f),
            Mathf.Max(4f, cornerRadius - border), 3f, Retro.A(new Color(0.96f, 0.82f, 0.62f), a * 0.85f));
    }
}

