using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Raygun Rush logotype from the teaser: an "R" built as a cream raygun (slotted grip, yellow
/// stud, ringed barrel, yellow muzzle ring and beam), followed by "AYGUN" in cream and "USH" in yellow.
/// Create with RaygunLogo.Build; the letters are child TextMeshPro labels.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class RaygunLogo : MaskableGraphic
{
    // Logo box in units of the R height: 3.6 wide, 1.25 high; R baseline at 0.10
    public const float UnitsWide = 3.85f, UnitsHigh = 1.25f, Baseline = 0.10f;

    public Color body = new Color(0.95f, 0.90f, 0.80f, 1f);
    public Color accent = new Color(0.97f, 0.78f, 0.14f, 1f);
    public Color slot = new Color(0.07f, 0.09f, 0.16f, 1f);
    public Color shadowColor = new Color(0.04f, 0.04f, 0.07f, 0.55f);

    Vector2 o;
    float s;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    public static RaygunLogo Build(Transform parent, Vector2 anchor, Vector2 position, float height)
    {
        float H = height / UnitsHigh;
        RectTransform rt = UiFactory.Rect(parent, "Raygun Rush Logo", anchor, position, new Vector2(UnitsWide * H, height));
        RaygunLogo logo = rt.gameObject.AddComponent<RaygunLogo>();
        // Word parts: drop shadow then face. Cap height of LiberationSans Bold ~0.72 em.
        // "AYGUN" tucks under the barrel to the right of the bowl; "USH" sits under it, past the leg
        Word(rt, "AYGUN", Retro.Cream, H, new Vector2(1.58f, Baseline + 0.31f), 0.48f);
        Word(rt, "USH", Retro.Mustard, H, new Vector2(1.52f, Baseline - 0.12f), 0.40f);
        return logo;
    }

    static void Word(RectTransform rt, string text, Color color, float H, Vector2 unitPos, float capUnits)
    {
        float size = capUnits * H / 0.72f;
        for (int pass = 0; pass < 2; pass++)
        {
            TextMeshProUGUI t = UiFactory.Text(rt, text + (pass == 0 ? " Shadow" : ""), text, size,
                pass == 0 ? new Color(0.04f, 0.04f, 0.07f, 0.55f) : color, TextAlignmentOptions.BottomLeft, true);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.characterSpacing = -4f;
            t.margin = Vector4.zero;
            RectTransform tr = t.rectTransform;
            tr.anchorMin = tr.anchorMax = Vector2.zero;
            tr.pivot = Vector2.zero;
            // TMP puts the baseline a descender above the box bottom; compensate (~0.21 em)
            Vector2 off = pass == 0 ? new Vector2(H * 0.035f, -H * 0.04f) : Vector2.zero;
            tr.anchoredPosition = new Vector2(unitPos.x * H, unitPos.y * H - size * 0.21f) + off;
            tr.sizeDelta = new Vector2(H * 3f, size * 1.2f);
        }
    }

    Vector2 P(float x, float y) { return o + new Vector2(x * s, y * s); }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        s = Mathf.Min(r.width / UnitsWide, r.height / UnitsHigh);
        if (s < 4f) return;
        o = new Vector2(r.xMin + 0.30f * s, r.yMin + Baseline * s);
        float a = color.a;

        // Shadow pass, then the face
        Vector2 keep = o;
        o += new Vector2(0.035f * s, -0.04f * s);
        Shape(vh, Retro.A(shadowColor, a), Retro.A(shadowColor, a), Retro.A(shadowColor, a), false);
        o = keep;
        Shape(vh, Retro.A(body, a), Retro.A(accent, a), Retro.A(slot, a), true);
    }

    void Shape(VertexHelper vh, Color32 c, Color32 acc, Color32 hole, bool face)
    {
        // Beam (behind everything): straight out of the muzzle along the barrel's axis, tapering to a point
        UIShapes.Quad(vh, P(2.38f, 0.855f), P(2.38f, 0.905f), P(3.40f, 0.882f), P(3.40f, 0.878f), acc, acc,
            face ? Retro.A(accent, 0f) : acc, face ? Retro.A(accent, 0f) : acc);
        // Barrel tube
        UIShapes.Quad(vh, P(0.95f, 0.83f), P(0.95f, 0.93f), P(2.36f, 0.91f), P(2.36f, 0.85f), c);
        // Cooling rings along the barrel
        float[] rings = { 1.10f, 1.28f, 1.46f, 1.64f };
        foreach (float x in rings)
        {
            if (face) UIShapes.EllipseFan(vh, P(x + 0.015f, 0.88f), 0.06f * s, 0.12f * s, 0f, 360f, 20, p => hole);
            UIShapes.EllipseFan(vh, P(x, 0.88f), 0.048f * s, 0.11f * s, 0f, 360f, 20, p => c);
        }
        // Muzzle ring
        UIShapes.EllipseArc(vh, P(2.36f, 0.88f), 0.06f * s, 0.11f * s, 0.035f * s, 0.035f * s, 0f, 360f, 28, p => acc);

        // Top of the R / gun body
        Poly(vh, c, P(0.04f, 0.80f), P(0.12f, 1.00f), P(0.98f, 1.00f), P(0.98f, 0.80f));
        // Bowl
        UIShapes.EllipseArc(vh, P(0.86f, 0.675f), 0.34f * s, 0.325f * s, 0.23f * s, 0.13f * s, -90f, 90f, 40, p => c);
        // Middle bar
        Poly(vh, c, P(0.34f, 0.35f), P(0.40f, 0.48f), P(0.88f, 0.48f), P(0.88f, 0.35f));
        // Leg, kicked out to the right
        Poly(vh, c, P(0.46f, 0.47f), P(0.82f, 0.47f), P(1.22f, 0.0f), P(0.86f, 0.0f));
        // Grip = the R's stem, raked back like a pistol grip, rounded at the bottom
        Poly(vh, c, P(0.10f, 0.92f), P(0.52f, 0.92f), P(0.12f, 0.06f), P(-0.26f, 0.06f));
        UIShapes.EllipseFan(vh, P(-0.07f, 0.06f), 0.19f * s, 0.085f * s, 180f, 360f, 24, p => c);
        if (!face) return;

        // Grip slots and the yellow stud
        for (int i = 0; i < 3; i++)
        {
            float y = 0.14f + i * 0.10f;
            float xc = Mathf.Lerp(-0.07f, 0.31f, (y - 0.06f) / 0.86f);
            Poly(vh, hole, P(xc - 0.11f, y), P(xc - 0.10f, y + 0.045f), P(xc + 0.07f, y + 0.045f), P(xc + 0.06f, y));
        }
        UIShapes.Disc(vh, P(Mathf.Lerp(-0.07f, 0.31f, (0.58f - 0.06f) / 0.86f) + 0.02f, 0.58f), 0.065f * s, acc, acc, 20);
    }

    readonly List<Vector2> pts = new List<Vector2>(6);

    void Poly(VertexHelper vh, Color32 col, params Vector2[] p)
    {
        pts.Clear();
        pts.AddRange(p);
        UIShapes.ConvexPolygon(vh, pts, col);
    }
}
