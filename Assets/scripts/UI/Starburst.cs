using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The atomic-age starburst: a ring of alternating long and short spikes, as on 1950s signs and
/// comic panels. Sits behind a killing blow's damage number. Fills its rect.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class Starburst : MaskableGraphic
{
    public int points = 12;
    [Range(0.1f, 1f)] public float innerRatio = 0.55f;
    [Range(0.1f, 1f)] public float shortRatio = 0.72f;
    public Color rimColor = new Color(0.97f, 0.78f, 0.14f, 1f);
    public float rim = 3f;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        float R = Mathf.Min(r.width, r.height) * 0.5f;
        if (R < 2f || points < 3) return;
        Vector2 c = r.center;
        Color rc = rimColor;
        rc.a *= color.a;
        Shape(vh, c, R, rc);
        Shape(vh, c, Mathf.Max(1f, R - rim * 1.8f), color);
    }

    void Shape(VertexHelper vh, Vector2 c, float R, Color col)
    {
        int n = points * 2;
        float inner = R * innerRatio;
        for (int i = 0; i < n; i++)
        {
            // Spike i: tip between two valleys
            float a0 = (i - 0.5f) / n * Mathf.PI * 2f;
            float a1 = i / (float)n * Mathf.PI * 2f;
            float a2 = (i + 0.5f) / n * Mathf.PI * 2f;
            float tip = (i % 2 == 0) ? R : R * shortRatio;
            Vector2 v0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * inner;
            Vector2 v1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * tip;
            Vector2 v2 = c + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * inner;
            UIShapes.Triangle(vh, c, v0, v1, col);
            UIShapes.Triangle(vh, c, v1, v2, col);
        }
    }
}
