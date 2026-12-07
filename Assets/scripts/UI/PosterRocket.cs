using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A red-and-cream streamliner with a vapour trail, drifting across the sky.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class PosterRocket : MaskableGraphic
{
    [Tooltip("Seconds for one pass across the parent.")]
    public float period = 26f;
    public float phase = 0.15f;
    [Tooltip("Path: start and end, as fractions of the parent's size.")]
    public Vector2 from = new Vector2(-0.12f, 0.30f);
    public Vector2 to = new Vector2(1.15f, 0.62f);
    public bool animate = true;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    void Update()
    {
        if (!Application.isPlaying || !animate) return;
        Place(Mathf.Repeat(Time.unscaledTime / period + phase, 1f));
    }

    /// <summary>Puts the ship at fraction t of its path.</summary>
    public void Place(float t)
    {
        RectTransform parent = rectTransform.parent as RectTransform;
        if (parent == null) return;
        Vector2 size = parent.rect.size;
        Vector2 p = Vector2.Lerp(from, to, t);
        p.y += Mathf.Sin(t * Mathf.PI) * 0.06f;
        Vector2 next = Vector2.Lerp(from, to, t + 0.01f);
        next.y += Mathf.Sin((t + 0.01f) * Mathf.PI) * 0.06f;
        Vector2 d = Vector2.Scale(next - p, size);
        rectTransform.anchorMin = rectTransform.anchorMax = Vector2.zero;
        rectTransform.anchoredPosition = Vector2.Scale(p, size);
        rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        float L = r.width * 0.32f, h = r.height * 0.5f;
        if (L < 4f) return;
        float a = color.a;
        Vector2 c = r.center + new Vector2(r.width * 0.30f, 0f);   // ship sits at the right; trail fills the left
        Vector2 nose = c + new Vector2(L * 0.5f, 0f), tail = c - new Vector2(L * 0.5f, 0f);

        // Vapour trail
        UIShapes.Quad(vh, new Vector2(r.xMin, c.y - 1f), new Vector2(r.xMin, c.y + 1f), tail + new Vector2(0f, h * 0.18f), tail - new Vector2(0f, h * 0.18f),
            Retro.A(Retro.Cream, 0f), Retro.A(Retro.Cream, 0f), Retro.A(Retro.Cream, a * 0.55f), Retro.A(Retro.Cream, a * 0.55f));
        UIShapes.Quad(vh, new Vector2(r.xMin + r.width * 0.2f, c.y - h * 0.32f), new Vector2(r.xMin + r.width * 0.2f, c.y - h * 0.30f),
            tail + new Vector2(0f, -h * 0.26f), tail + new Vector2(0f, -h * 0.34f),
            Retro.A(Retro.Cream, 0f), Retro.A(Retro.Cream, 0f), Retro.A(Retro.Cream, a * 0.35f), Retro.A(Retro.Cream, a * 0.35f));

        // Fins
        UIShapes.Quad(vh, tail + new Vector2(L * 0.05f, 0f), tail + new Vector2(-L * 0.08f, h * 0.95f), tail + new Vector2(L * 0.08f, h * 0.95f),
            tail + new Vector2(L * 0.38f, 0f), Retro.A(Retro.Red, a));
        UIShapes.Quad(vh, tail + new Vector2(L * 0.05f, 0f), tail + new Vector2(L * 0.38f, 0f), tail + new Vector2(L * 0.08f, -h * 0.8f),
            tail + new Vector2(-L * 0.08f, -h * 0.8f), Retro.A(Retro.RedDark, a));
        // Body: cream hull with red stripe, pointed nose
        List<Vector2> body = new List<Vector2>
        {
            nose, c + new Vector2(L * 0.22f, h * 0.30f), tail + new Vector2(L * 0.02f, h * 0.26f),
            tail + new Vector2(L * 0.02f, -h * 0.24f), c + new Vector2(L * 0.22f, -h * 0.28f)
        };
        UIShapes.ConvexPolygon(vh, body, Retro.A(Retro.Cream, a));
        UIShapes.Quad(vh, tail + new Vector2(L * 0.02f, -h * 0.04f), tail + new Vector2(L * 0.02f, h * 0.06f), nose + new Vector2(-L * 0.12f, h * 0.02f),
            nose + new Vector2(-L * 0.10f, -h * 0.02f), Retro.A(Retro.Red, a));
        // Canopy
        UIShapes.Disc(vh, c + new Vector2(L * 0.16f, h * 0.12f), h * 0.13f, Retro.A(new Color(0.55f, 0.75f, 0.85f), a), Retro.A(Retro.NavyLight, a), 12);
        // Exhaust
        UIShapes.Triangle(vh, tail + new Vector2(0f, h * 0.14f), tail - new Vector2(L * 0.22f, 0f), tail - new Vector2(0f, h * 0.14f), Retro.A(Retro.Glow, a * 0.9f));
    }
}

