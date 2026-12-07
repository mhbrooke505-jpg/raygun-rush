using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Procedural LCD housing: beveled metal bezel, dark backlit screen, faint scanlines and a glass sheen.
/// Content (digits, trace) goes in children placed inside ScreenRect.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class LcdPanel : MaskableGraphic
{
    [Tooltip("Draw the bezel and dark screen. Off: only the content shows, straight over the game.")]
    public bool showHousing = true;

    [Header("Bezel")]
    public float bezel = 9f;
    public float cornerRadius = 14f;
    public Color bezelTop = new Color(0.30f, 0.31f, 0.33f, 1f);
    public Color bezelBottom = new Color(0.10f, 0.10f, 0.11f, 1f);
    public Color bezelEdge = new Color(0.55f, 0.56f, 0.58f, 1f);

    [Header("Screen")]
    public Color screenTop = new Color(0.035f, 0.075f, 0.06f, 0.96f);
    public Color screenBottom = new Color(0.015f, 0.035f, 0.03f, 0.96f);
    public float scanlineSpacing = 3f;
    [Range(0f, 1f)] public float scanlineStrength = 0.25f;
    [Range(0f, 0.3f)] public float glassSheen = 0.07f;

    public Rect ScreenRect
    {
        get
        {
            Rect r = rectTransform.rect;
            return new Rect(r.xMin + bezel, r.yMin + bezel, r.width - bezel * 2f, r.height - bezel * 2f);
        }
    }

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (!showHousing || r.width <= bezel * 2f || r.height <= bezel * 2f) return;
        float a = color.a;

        // Drop shadow, thin light edge, bezel body
        Rect shadow = new Rect(r.xMin + 2f, r.yMin - 4f, r.width, r.height);
        UIShapes.RoundedRect(vh, shadow, cornerRadius, new Color(0, 0, 0, 0.45f * a), new Color(0, 0, 0, 0.25f * a));
        UIShapes.RoundedRect(vh, r, cornerRadius, Fade(bezelEdge * 0.6f, a), Fade(bezelEdge, a));
        Rect body = Inset(r, 1.5f);
        UIShapes.RoundedRect(vh, body, cornerRadius - 1.5f, Fade(bezelBottom, a), Fade(bezelTop, a));

        // Recessed screen: dark lip, then the screen itself
        Rect screen = ScreenRect;
        float sr = Mathf.Max(2f, cornerRadius - bezel * 0.6f);
        UIShapes.RoundedRect(vh, Inset(screen, -2f), sr + 2f, new Color(0, 0, 0, 0.9f * a), new Color(0, 0, 0, 0.9f * a));
        UIShapes.RoundedRect(vh, screen, sr, Fade(screenBottom, a), Fade(screenTop, a));

        // Scanlines
        if (scanlineSpacing >= 2f && scanlineStrength > 0f)
        {
            Color32 line = new Color(0f, 0f, 0f, scanlineStrength * a);
            for (float y = screen.yMin + sr * 0.5f; y < screen.yMax - sr * 0.5f; y += scanlineSpacing)
                UIShapes.Rect(vh, new Rect(screen.xMin + 2f, y, screen.width - 4f, 1f), line);
        }

        // Glass sheen across the top third
        if (glassSheen > 0f)
        {
            Rect sheen = new Rect(screen.xMin + 3f, screen.yMax - screen.height * 0.38f, screen.width - 6f, screen.height * 0.38f - 3f);
            UIShapes.RectVertical(vh, sheen, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, glassSheen * a));
        }
    }

    static Rect Inset(Rect r, float d)
    {
        return new Rect(r.xMin + d, r.yMin + d, r.width - d * 2f, r.height - d * 2f);
    }

    static Color Fade(Color c, float a)
    {
        c.a *= a;
        return c;
    }
}
