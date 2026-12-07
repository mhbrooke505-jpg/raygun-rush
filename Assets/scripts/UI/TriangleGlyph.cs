using UnityEngine;
using UnityEngine.UI;

/// <summary>A solid arrowhead (left or right) for the settings' value selectors. Fills its rect.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class TriangleGlyph : MaskableGraphic
{
    public bool pointLeft;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        Vector2 tip = pointLeft ? new Vector2(r.xMin, r.center.y) : new Vector2(r.xMax, r.center.y);
        float back = pointLeft ? r.xMax : r.xMin;
        UIShapes.Triangle(vh, tip, new Vector2(back, r.yMax), new Vector2(back, r.yMin), color);
    }
}
