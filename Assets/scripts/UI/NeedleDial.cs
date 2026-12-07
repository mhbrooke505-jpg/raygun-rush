using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Atomic-age needle gauge used as the speedometer: a bare arc gauge with a gold pinstripe frame
/// (optionally the glossy red raygun housing, showHousing), a lit colour band (green = safe, yellow = impact damage starts, red = fatal) with black graduations,
/// a black needle and a chrome hub. The needle is spring-damped and shakes past the fatal mark.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class NeedleDial : MaskableGraphic
{
    [Header("Value (0..1 of the dial's range, driven by the HUD)")]
    [Range(0f, 1.1f)] public float value01;
    [Tooltip("Where impact damage starts (band turns yellow).")]
    [Range(0f, 1f)] public float safeFraction = 0.48f;
    [Tooltip("Fatal speed mark (band turns red).")]
    [Range(0f, 1f)] public float fatalFraction = 0.8f;

    [Header("Sweep (degrees, counter-clockwise from +X)")]
    public float startAngle = 200f;
    public float endAngle = -20f;

    [Header("Needle feel")]
    public float stiffness = 140f;
    public float damping = 16f;
    public float fatalShake = 0.012f;

    [Header("Style")]
    [Tooltip("Draw the round red raygun housing behind the gauge. Off = a bare, stylized arc gauge.")]
    public bool showHousing = false;

    [Header("Colours")]
    public Color housingCenter = new Color(0.80f, 0.11f, 0.11f, 1f);
    public Color housingEdge = new Color(0.46f, 0.035f, 0.045f, 1f);
    public Color rimColor = new Color(0.33f, 0.025f, 0.035f, 1f);
    public Color safeColor = new Color(0.30f, 0.92f, 0.38f, 1f);
    public Color warnColor = new Color(1.00f, 0.86f, 0.22f, 1f);
    public Color hotColor = new Color(1.00f, 0.52f, 0.12f, 1f);
    public Color fatalColor = new Color(0.98f, 0.14f, 0.10f, 1f);
    public Color pinstripe = new Color(0.95f, 0.76f, 0.32f, 1f);
    public Color needleColor = new Color(1f, 0.95f, 0.86f, 1f);

    float shown;
    float velocity;
    bool initialized;

    public float DisplayedValue { get { return shown; } }

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    /// <summary>Snaps the needle to the current value (no swing).</summary>
    public void Snap()
    {
        shown = value01;
        velocity = 0f;
        initialized = true;
        SetVerticesDirty();
    }

    void Update()
    {
        if (!Application.isPlaying) return;
        if (!initialized) Snap();

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        float target = value01;
        if (target >= fatalFraction) target += (Mathf.PerlinNoise(Time.time * 22f, 0.5f) - 0.5f) * 2f * fatalShake;

        velocity += ((target - shown) * stiffness - velocity * damping) * dt;
        float before = shown;
        shown = Mathf.Clamp(shown + velocity * dt, -0.02f, 1.04f);
        if (Mathf.Abs(shown - before) > 0.0001f || shown >= fatalFraction) SetVerticesDirty();
    }

    float AngleAt(float t) { return Mathf.LerpUnclamped(startAngle, endAngle, t); }

    Color BandColor(float t)
    {
        if (t < safeFraction) return Color.Lerp(safeColor, Color.Lerp(safeColor, warnColor, 0.35f), t / Mathf.Max(safeFraction, 0.001f));
        if (t < fatalFraction)
        {
            float u = (t - safeFraction) / Mathf.Max(fatalFraction - safeFraction, 0.001f);
            return u < 0.5f ? Color.Lerp(warnColor, hotColor, u * 2f) : Color.Lerp(hotColor, fatalColor, (u - 0.5f) * 2f);
        }
        float v = (t - fatalFraction) / Mathf.Max(1f - fatalFraction, 0.001f);
        return Color.Lerp(fatalColor, Brighten(fatalColor, 0.65f), v);
    }

    /// <summary>Scales RGB only (Color * float would also scale alpha).</summary>
    static Color Brighten(Color c, float k)
    {
        return new Color(c.r * k, c.g * k, c.b * k, c.a);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        float R = Mathf.Min(r.width, r.height) * 0.5f - 2f;
        if (R < 10f) return;
        Vector2 c = r.center;
        float a = color.a;
        if (!Application.isPlaying && !initialized) shown = value01;

        bool alarm = shown >= fatalFraction;
        float pulse = alarm && Application.isPlaying ? 0.5f + 0.5f * Mathf.Sin(Time.time * 14f) : 0f;

        float pad = 4f;
        if (showHousing)
        {
            // ---- housing
            UIShapes.Disc(vh, c + new Vector2(3f, -5f), R, new Color(0, 0, 0, 0.4f * a), new Color(0, 0, 0, 0f));
            UIShapes.Disc(vh, c, R, Fade(Color.Lerp(housingCenter, fatalColor, 0.35f * pulse), a), Fade(housingEdge, a), 72);
            UIShapes.Ring(vh, c, R * 0.92f, R, Fade(rimColor, a), 72);
            UIShapes.Ring(vh, c, R * 0.915f, R * 0.93f, Fade(new Color(1f, 0.45f, 0.45f, 0.35f), a), 72);
            // Segmented lower rim (notches)
            for (float ang = 205f; ang <= 335f; ang += 13f)
                UIShapes.Line(vh, UIShapes.Polar(c, R * 0.925f, ang), UIShapes.Polar(c, R * 0.995f, ang), R * 0.022f,
                    Fade(new Color(0.12f, 0.0f, 0.01f, 0.85f), a));
            // Gloss highlight across the upper left
            UIShapes.Arc(vh, c, R * 0.62f, R * 0.9f, 105f, 165f, 24,
                t => new Color(1f, 1f, 1f, 0.13f * a * Mathf.Sin(t * Mathf.PI)));
        }
        else
        {
            // ---- bare gauge: soft shadow under the arc and a gold outer pinstripe with end caps
            UIShapes.Arc(vh, c + new Vector2(2f, -3f), R * 0.38f, R * 0.97f, startAngle + pad, endAngle - pad, 64,
                t => new Color(0f, 0f, 0f, 0.28f * a));
            UIShapes.Arc(vh, c, R * 0.92f, R * 0.96f, startAngle, endAngle, 96,
                t => Fade(Brighten(pinstripe, alarm ? 1f + 0.3f * pulse : 1f), a));
            UIShapes.Line(vh, UIShapes.Polar(c, R * 0.40f, startAngle), UIShapes.Polar(c, R * 0.96f, startAngle), R * 0.03f, Fade(pinstripe, a));
            UIShapes.Line(vh, UIShapes.Polar(c, R * 0.40f, endAngle), UIShapes.Polar(c, R * 0.96f, endAngle), R * 0.03f, Fade(pinstripe, a));
        }

        // ---- face: dark backing, gold pinstripe, lit colour band
        UIShapes.Arc(vh, c, R * 0.40f, R * 0.875f, startAngle + pad, endAngle - pad, 64,
            t => Fade(new Color(0.05f, 0.03f, 0.03f, showHousing ? 0.95f : 0.82f), a));
        UIShapes.Arc(vh, c, R * 0.475f, R * 0.495f, startAngle + pad, endAngle - pad, 64, t => Fade(pinstripe, a));
        UIShapes.Arc(vh, c, R * 0.51f, R * 0.85f, startAngle, endAngle, 96,
            t => Fade(Brighten(BandColor(t), alarm && t >= fatalFraction ? 1f + 0.25f * pulse : 1f), a), 0.72f);

        // ---- graduations
        Color tick = Fade(new Color(0.07f, 0.04f, 0.035f, 0.92f), a);
        for (int i = 0; i <= 40; i++)
        {
            float t = i / 40f;
            bool major = i % 4 == 0;
            float r0 = major ? R * 0.60f : R * 0.73f;
            UIShapes.Line(vh, UIShapes.Polar(c, r0, AngleAt(t)), UIShapes.Polar(c, R * 0.85f, AngleAt(t)),
                major ? R * 0.02f : R * 0.009f, tick);
        }
        // Fatal mark
        UIShapes.Line(vh, UIShapes.Polar(c, R * 0.46f, AngleAt(fatalFraction)), UIShapes.Polar(c, R * 0.885f, AngleAt(fatalFraction)),
            R * 0.016f, Fade(new Color(1f, 0.96f, 0.9f, 1f), a));

        // ---- needle (shadow, body, highlight)
        float na = AngleAt(Mathf.Clamp(shown, -0.02f, 1.04f));
        DrawNeedle(vh, c + new Vector2(2.5f, -3.5f), R, na, Fade(new Color(0, 0, 0, 0.35f), a));
        DrawNeedle(vh, c, R, na, Fade(needleColor, a));
        UIShapes.Line(vh, UIShapes.Polar(c, R * 0.05f, na), UIShapes.Polar(c, R * 0.78f, na), R * 0.006f,
            Fade(new Color(1f, 1f, 1f, 0.18f), a));

        // ---- chrome hub
        UIShapes.Disc(vh, c + new Vector2(1.5f, -2.5f), R * 0.17f, new Color(0, 0, 0, 0.35f * a), new Color(0, 0, 0, 0f));
        UIShapes.Ring(vh, c, R * 0.15f, R * 0.165f, Fade(new Color(0.25f, 0.25f, 0.27f, 1f), a), 40);
        UIShapes.Disc(vh, c, R * 0.15f, Fade(new Color(0.96f, 0.96f, 0.97f, 1f), a), Fade(new Color(0.52f, 0.53f, 0.56f, 1f), a), 40);
        UIShapes.Arc(vh, c, R * 0.06f, R * 0.13f, 110f, 160f, 10, t => new Color(1f, 1f, 1f, 0.55f * a * Mathf.Sin(t * Mathf.PI)));
        UIShapes.Disc(vh, c, R * 0.045f, Fade(new Color(0.35f, 0.35f, 0.38f, 1f), a), Fade(new Color(0.2f, 0.2f, 0.22f, 1f), a), 20);
    }

    void DrawNeedle(VertexHelper vh, Vector2 c, float R, float angle, Color col)
    {
        Vector2 dir = UIShapes.Polar(Vector2.zero, 1f, angle);
        Vector2 n = new Vector2(-dir.y, dir.x);
        Vector2 tail = c - dir * (R * 0.16f);
        Vector2 tip = c + dir * (R * 0.84f);
        float baseHalf = R * 0.034f;
        float tipHalf = R * 0.006f;
        UIShapes.Quad(vh, tail - n * baseHalf * 1.2f, tail + n * baseHalf * 1.2f, tip + n * tipHalf, tip - n * tipHalf, col);
    }

    static Color Fade(Color c, float a)
    {
        c.a *= a;
        return c;
    }
}
