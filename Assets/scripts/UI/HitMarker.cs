using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hit confirm around the crosshair: four slanted ticks that pop and fade. A killing blow turns them
/// signal red and throws out a spinning atom (three electron orbits) that grows and fades.
/// Call Hit(kill, strength); it animates itself on unscaled time.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class HitMarker : MaskableGraphic
{
    public float inner = 13f;
    public float length = 12f;
    public float thickness = 3f;
    public float outline = 1.5f;
    public Color hitColor = new Color(0.95f, 0.90f, 0.80f, 1f);
    public Color killColor = new Color(0.86f, 0.17f, 0.12f, 1f);
    public Color atomColor = new Color(0.97f, 0.78f, 0.14f, 1f);
    public Color outlineColor = new Color(0.04f, 0.04f, 0.07f, 0.85f);

    const float HitLife = 0.32f;
    const float KillLife = 0.6f;

    float start = -10f;
    bool kill;
    float strength = 1f;
    /// <summary>Editor previews: show a frozen moment of the animation instead of the live clock.</summary>
    [System.NonSerialized] public float previewAge = -1f;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    /// <summary>strength 0-1 scales the marker (a gas tick is small, a rocket full).</summary>
    public void Hit(bool isKill, float hitStrength)
    {
        // A kill keeps its red marker even if a later pellet of the same shot lands
        if (kill && Age < KillLife * 0.5f && !isKill) return;
        kill = isKill;
        strength = Mathf.Clamp(hitStrength, 0.35f, 1f);
        start = Time.unscaledTime;
        SetVerticesDirty();
    }

    float Age { get { return previewAge >= 0f ? previewAge : Time.unscaledTime - start; } }

    void Update()
    {
        if (Age < (kill ? KillLife : HitLife) + 0.05f) SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float age = Age;
        float life = kill ? KillLife : HitLife;
        if (age < 0f || age > life) return;

        Vector2 c = rectTransform.rect.center;
        float pop = 1f + 0.35f * Mathf.Exp(-age * 30f);
        float fade = Mathf.Clamp01((life - age) / (life * 0.6f));
        float k = (kill ? 1.25f : 1f) * Mathf.Lerp(0.75f, 1f, strength);
        float r0 = inner * k * pop, r1 = r0 + length * k;

        if (kill)
        {
            // The atom: three tilted orbits racing outward, with a nucleus flash
            float grow = Mathf.Lerp(26f, 64f, 1f - Mathf.Exp(-age * 7f));
            float spin = age * 140f;
            Color a = atomColor;
            a.a *= fade * color.a * 0.9f;
            for (int i = 0; i < 3; i++)
                Orbit(vh, c, grow, grow * 0.36f, spin + i * 60f, 2f, a);
            Color n = a;
            n.a *= Mathf.Clamp01(1f - age * 5f);
            UIShapes.Disc(vh, c, 5f * pop, n, n, 16);
        }

        Color main = kill ? killColor : hitColor;
        main.a *= fade * color.a;
        Color o = outlineColor;
        o.a *= fade * color.a;
        for (int i = 0; i < 4; i++)
        {
            float ang = (45f + 90f * i) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            Stroke(vh, c + d * (r0 - outline), c + d * (r1 + outline), thickness + outline * 2f, o);
            Stroke(vh, c + d * r0, c + d * r1, thickness, main);
        }
    }

    static void Stroke(VertexHelper vh, Vector2 a, Vector2 b, float width, Color col)
    {
        Vector2 dir = (b - a).normalized;
        Vector2 n = new Vector2(-dir.y, dir.x) * (width * 0.5f);
        UIShapes.Quad(vh, a - n, a + n, b + n, b - n, col);
    }

    /// <summary>A thin ring around an ellipse (rx, ry) rotated by deg.</summary>
    static void Orbit(VertexHelper vh, Vector2 c, float rx, float ry, float deg, float width, Color col)
    {
        const int segs = 40;
        float rot = deg * Mathf.Deg2Rad;
        float cr = Mathf.Cos(rot), sr = Mathf.Sin(rot);
        Vector2 prevIn = Vector2.zero, prevOut = Vector2.zero;
        for (int i = 0; i <= segs; i++)
        {
            float t = i * Mathf.PI * 2f / segs;
            Vector2 pIn = new Vector2((rx - width) * Mathf.Cos(t), (ry - width) * Mathf.Sin(t));
            Vector2 pOut = new Vector2((rx + width) * Mathf.Cos(t), (ry + width) * Mathf.Sin(t));
            pIn = c + new Vector2(pIn.x * cr - pIn.y * sr, pIn.x * sr + pIn.y * cr);
            pOut = c + new Vector2(pOut.x * cr - pOut.y * sr, pOut.x * sr + pOut.y * cr);
            if (i > 0) UIShapes.Quad(vh, prevIn, prevOut, pOut, pIn, col);
            prevIn = pIn;
            prevOut = pOut;
        }
    }
}
