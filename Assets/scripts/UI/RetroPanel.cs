using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Rounded panel in the poster style: deep navy body, red frame, thin cream inner rule,
/// and optional header rule. Used for every menu panel.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class RetroPanel : MaskableGraphic
{
    public float radius = 22f;
    public float frame = 4f;
    public Color fill = new Color(0.07f, 0.09f, 0.16f, 1f);
    public Color frameColor = new Color(0.72f, 0.17f, 0.12f, 1f);
    public Color ruleColor = new Color(0.95f, 0.90f, 0.80f, 0.55f);
    [Tooltip("Distance of a cream rule below the top edge (0 = none).")]
    public float headerRule = 0f;
    [Tooltip("Brass rivets in the four corners.")]
    public bool rivets = true;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width < radius || r.height < radius) return;
        float a = color.a;
        UIShapes.RoundedRect(vh, new Rect(r.xMin + 4f, r.yMin - 6f, r.width, r.height), radius, Retro.A(Color.black, a * 0.45f), Retro.A(Color.black, a * 0.3f), 8);
        Color top = Color.Lerp(fill, Retro.NavyLight, 0.35f);
        top.a = fill.a;
        UIShapes.RoundedRect(vh, r, radius, Retro.A(fill, a), Retro.A(top, a), 8);
        UIShapes.RoundedRectRing(vh, r, radius, frame, Retro.A(frameColor, a));
        Rect inner = new Rect(r.xMin + frame + 5f, r.yMin + frame + 5f, r.width - (frame + 5f) * 2f, r.height - (frame + 5f) * 2f);
        UIShapes.RoundedRectRing(vh, inner, Mathf.Max(3f, radius - frame - 5f), 1.4f, Retro.A(ruleColor, a));

        // Brass rivets holding the sign together, just inside the rule's corners
        if (rivets && r.width >= 160f && r.height >= 120f)
        {
            float off = Mathf.Max(10f, radius - frame - 5f) * 0.55f + 7f;
            Vector2[] at =
            {
                new Vector2(inner.xMin + off, inner.yMax - off), new Vector2(inner.xMax - off, inner.yMax - off),
                new Vector2(inner.xMin + off, inner.yMin + off), new Vector2(inner.xMax - off, inner.yMin + off)
            };
            foreach (Vector2 p in at)
            {
                UIShapes.Disc(vh, p + new Vector2(0.6f, -0.8f), 4.2f, Retro.A(Color.black, a * 0.5f), Retro.A(Color.black, a * 0.5f), 12);
                UIShapes.Disc(vh, p, 3.6f, Retro.A(Retro.Glow, a), Retro.A(Retro.Brass, a), 12);
            }
        }

        if (headerRule > 0f)
        {
            // A rule with a lamp in the middle: mustard diamond, cream dots either side, the line broken around them
            float y = r.yMax - headerRule;
            float x0 = r.xMin + 40f, x1 = r.xMax - 40f, cx = r.center.x, gap = 34f;
            Color rule = Retro.A(ruleColor, a);
            UIShapes.Rect(vh, new Rect(x0, y, cx - gap - x0, 1.6f), rule);
            UIShapes.Rect(vh, new Rect(cx + gap, y, x1 - cx - gap, 1.6f), rule);
            UIShapes.Rect(vh, new Rect(x0, y - 4f, (cx - gap - x0) * 0.35f, 1f), Retro.A(ruleColor, a * 0.5f));
            UIShapes.Rect(vh, new Rect(x1 - (x1 - cx - gap) * 0.35f, y - 4f, (x1 - cx - gap) * 0.35f, 1f), Retro.A(ruleColor, a * 0.5f));
            Vector2 c = new Vector2(cx, y + 0.8f);
            List<Vector2> dia = new List<Vector2> { c + new Vector2(0f, 9f), c + new Vector2(9f, 0f), c + new Vector2(0f, -9f), c + new Vector2(-9f, 0f) };
            UIShapes.ConvexPolygon(vh, dia, Retro.A(Retro.Mustard, a));
            UIShapes.Disc(vh, c + new Vector2(-21f, 0f), 2.6f, Retro.A(Retro.Cream, a), Retro.A(Retro.Cream, a), 10);
            UIShapes.Disc(vh, c + new Vector2(21f, 0f), 2.6f, Retro.A(Retro.Cream, a), Retro.A(Retro.Cream, a), 10);
        }
    }
}

