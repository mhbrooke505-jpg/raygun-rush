using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Procedural seven-segment LCD readout. Unlit "ghost" segments stay faintly visible like a real LCD,
/// lit segments get a soft glow. Supports 0-9, '-', ' ', '.', and the letters A b C d E F H L n o P r S t U y _.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class SevenSegmentDisplay : MaskableGraphic
{
    [SerializeField] private string text = "000";
    [Tooltip("Number of digit cells (text is padded to this many).")]
    public int cells = 3;
    public TextAnchor alignment = TextAnchor.MiddleRight;

    [Header("Look")]
    public Color litColor = new Color(0.45f, 1f, 0.62f, 1f);
    public Color ghostColor = new Color(0.45f, 1f, 0.62f, 0.045f);
    [Range(0f, 1f)] public float glow = 0.22f;
    [Tooltip("Digit width as a fraction of height.")]
    public float aspect = 0.52f;
    [Tooltip("Segment thickness as a fraction of digit width.")]
    public float thickness = 0.2f;
    [Tooltip("Space between digits as a fraction of height.")]
    public float spacing = 0.16f;
    [Tooltip("Italic lean (x shift per unit of height).")]
    public float slant = 0.1f;

    // a b c d e f g = bits 0..6
    const int A = 1, B = 2, C = 4, D = 8, E = 16, F = 32, G = 64;
    static readonly Dictionary<char, int> Map = new Dictionary<char, int>
    {
        {'0', A|B|C|D|E|F}, {'1', B|C}, {'2', A|B|D|E|G}, {'3', A|B|C|D|G}, {'4', B|C|F|G},
        {'5', A|C|D|F|G}, {'6', A|C|D|E|F|G}, {'7', A|B|C}, {'8', A|B|C|D|E|F|G}, {'9', A|B|C|D|F|G},
        {'-', G}, {' ', 0}, {'_', D},
        {'A', A|B|C|E|F|G}, {'b', C|D|E|F|G}, {'C', A|D|E|F}, {'d', B|C|D|E|G}, {'E', A|D|E|F|G},
        {'F', A|E|F|G}, {'H', B|C|E|F|G}, {'L', D|E|F}, {'n', C|E|G}, {'o', C|D|E|G}, {'O', A|B|C|D|E|F},
        {'P', A|B|E|F|G}, {'r', E|G}, {'S', A|C|D|F|G}, {'t', D|E|F|G}, {'U', B|C|D|E|F}, {'y', B|C|D|F|G},
    };

    struct Cell { public int mask; public bool dot; }
    readonly List<Cell> parsed = new List<Cell>();
    readonly List<Vector2> poly = new List<Vector2>(6);

    public string Text { get { return text; } }

    /// <summary>Only rebuilds the mesh when the text actually changes.</summary>
    public void SetText(string value)
    {
        if (value == null) value = "";
        if (value == text) return;
        text = value;
        SetVerticesDirty();
    }

    public void SetColors(Color lit)
    {
        if (lit == litColor) return;
        litColor = lit;
        ghostColor = new Color(lit.r, lit.g, lit.b, ghostColor.a);
        SetVerticesDirty();
    }

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    void Parse()
    {
        parsed.Clear();
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == '.' && parsed.Count > 0)
            {
                Cell last = parsed[parsed.Count - 1];
                last.dot = true;
                parsed[parsed.Count - 1] = last;
                continue;
            }
            int m;
            if (!Map.TryGetValue(ch, out m) && !Map.TryGetValue(char.ToUpperInvariant(ch), out m)
                && !Map.TryGetValue(char.ToLowerInvariant(ch), out m)) m = 0;
            parsed.Add(new Cell { mask = m });
        }
        // Pad to the cell count (blank cells still show ghost segments)
        while (parsed.Count < cells)
        {
            if (alignment == TextAnchor.MiddleLeft || alignment == TextAnchor.UpperLeft || alignment == TextAnchor.LowerLeft)
                parsed.Add(new Cell());
            else
                parsed.Insert(0, new Cell());
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Parse();
        Rect r = rectTransform.rect;
        int n = parsed.Count;
        if (n == 0 || r.height <= 1f) return;

        float h = r.height;
        float w = h * aspect;
        float gap = h * spacing;
        float total = n * w + (n - 1) * gap + h * Mathf.Abs(slant);
        if (total > r.width && total > 0f)
        {
            float s = r.width / total;          // shrink to fit
            h *= s; w *= s; gap *= s; total = r.width;
        }

        float x0;
        if (alignment == TextAnchor.MiddleLeft || alignment == TextAnchor.UpperLeft || alignment == TextAnchor.LowerLeft) x0 = r.xMin;
        else if (alignment == TextAnchor.MiddleCenter || alignment == TextAnchor.UpperCenter || alignment == TextAnchor.LowerCenter) x0 = r.center.x - total * 0.5f;
        else x0 = r.xMax - total;
        float y0 = r.center.y - h * 0.5f;

        float a = color.a;
        Color lit = litColor; lit.a *= a;
        Color ghost = ghostColor; ghost.a *= a;
        Color glowCol = litColor; glowCol.a *= glow * a;

        // Pass 1 ghosts, pass 2 glow, pass 3 lit
        for (int pass = 0; pass < 3; pass++)
        {
            if (pass == 1 && glow <= 0f) continue;
            for (int i = 0; i < n; i++)
            {
                float cx = x0 + i * (w + gap);
                int mask = parsed[i].mask;
                for (int s = 0; s < 7; s++)
                {
                    bool on = (mask & (1 << s)) != 0;
                    if (pass == 0 && on) continue;      // ghost only where unlit
                    if (pass > 0 && !on) continue;
                    float grow = pass == 1 ? 2.2f : 1f;
                    Segment(vh, s, cx, y0, w, h, grow, pass == 0 ? ghost : pass == 1 ? glowCol : lit);
                }
                // Decimal point
                if (parsed[i].dot && pass > 0)
                {
                    float t = w * thickness;
                    float dg = pass == 1 ? t * 0.6f : 0f;
                    Vector2 c = new Vector2(cx + w + gap * 0.5f, y0 + t * 0.5f);
                    Rect dot = new Rect(c.x - t * 0.5f - dg, c.y - t * 0.5f - dg, t + dg * 2f, t + dg * 2f);
                    Shear(vh, dot, y0, pass == 1 ? glowCol : lit);
                }
            }
        }
    }

    void Segment(VertexHelper vh, int s, float cx, float y0, float w, float h, float grow, Color col)
    {
        float t = w * thickness;
        float g = t * 0.12f;                    // gap between neighbouring segments
        float ht = t * 0.5f * grow;
        poly.Clear();

        bool horizontal = s == 0 || s == 3 || s == 6;
        if (horizontal)
        {
            float y = s == 0 ? y0 + h - t * 0.5f : s == 3 ? y0 + t * 0.5f : y0 + h * 0.5f;
            float xl = cx + t * 0.5f + g, xr = cx + w - t * 0.5f - g;
            poly.Add(new Vector2(xl - (ht - t * 0.5f), y));
            poly.Add(new Vector2(xl + ht, y + ht));
            poly.Add(new Vector2(xr - ht, y + ht));
            poly.Add(new Vector2(xr + (ht - t * 0.5f), y));
            poly.Add(new Vector2(xr - ht, y - ht));
            poly.Add(new Vector2(xl + ht, y - ht));
        }
        else
        {
            bool right = s == 1 || s == 2;
            bool top = s == 1 || s == 5;
            float x = right ? cx + w - t * 0.5f : cx + t * 0.5f;
            float yb = top ? y0 + h * 0.5f + g : y0 + t * 0.5f + g;
            float yt = top ? y0 + h - t * 0.5f - g : y0 + h * 0.5f - g;
            poly.Add(new Vector2(x, yb - (ht - t * 0.5f)));
            poly.Add(new Vector2(x + ht, yb + ht));
            poly.Add(new Vector2(x + ht, yt - ht));
            poly.Add(new Vector2(x, yt + (ht - t * 0.5f)));
            poly.Add(new Vector2(x - ht, yt - ht));
            poly.Add(new Vector2(x - ht, yb + ht));
        }

        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 p = poly[i];
            p.x += (p.y - y0) * slant;
            poly[i] = p;
        }
        UIShapes.ConvexPolygon(vh, poly, col);
    }

    void Shear(VertexHelper vh, Rect r, float y0, Color col)
    {
        poly.Clear();
        poly.Add(new Vector2(r.xMin + (r.yMin - y0) * slant, r.yMin));
        poly.Add(new Vector2(r.xMin + (r.yMax - y0) * slant, r.yMax));
        poly.Add(new Vector2(r.xMax + (r.yMax - y0) * slant, r.yMax));
        poly.Add(new Vector2(r.xMax + (r.yMin - y0) * slant, r.yMin));
        UIShapes.ConvexPolygon(vh, poly, col);
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        SetVerticesDirty();
    }
#endif
}
