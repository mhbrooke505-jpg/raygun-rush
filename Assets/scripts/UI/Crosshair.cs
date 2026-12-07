using UnityEngine;
using UnityEngine.UI;

/// <summary>Placeholder crosshair: four ticks around a gap plus a centre dot, with a dark outline for contrast.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class Crosshair : MaskableGraphic
{
    public float gap = 6f;
    public float length = 9f;
    public float thickness = 2f;
    public float dotSize = 2.5f;
    public float outline = 1.25f;
    public Color outlineColor = new Color(0f, 0f, 0f, 0.6f);

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Vector2 c = rectTransform.rect.center;
        Color o = outlineColor; o.a *= color.a;
        Draw(vh, c, outline, o);
        Draw(vh, c, 0f, color);
    }

    void Draw(VertexHelper vh, Vector2 c, float grow, Color col)
    {
        float t = thickness * 0.5f + grow;
        float g0 = gap - grow, g1 = gap + length + grow;
        UIShapes.Rect(vh, new Rect(c.x - t, c.y + g0, t * 2f, g1 - g0), col);   // up
        UIShapes.Rect(vh, new Rect(c.x - t, c.y - g1, t * 2f, g1 - g0), col);   // down
        UIShapes.Rect(vh, new Rect(c.x + g0, c.y - t, g1 - g0, t * 2f), col);   // right
        UIShapes.Rect(vh, new Rect(c.x - g1, c.y - t, g1 - g0, t * 2f), col);   // left
        float d = dotSize * 0.5f + grow;
        UIShapes.Rect(vh, new Rect(c.x - d, c.y - d, d * 2f, d * 2f), col);
    }
}
