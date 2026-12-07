using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Scrolling heart-rate monitor trace for the health LCD.
/// The live waveform occupies the left part of the rect and flows left -> right, tapering into a flat
/// line that runs along the right side (under the health number).
/// Lower health = faster, increasingly irregular rhythm: rate jitter, skipped and ectopic beats,
/// baseline wander and noise, breaking into fibrillation near death. Dead = flat line.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class CardiographTrace : MaskableGraphic
{
    [Header("State (driven by the HUD)")]
    [Range(0f, 1f)] public float health01 = 1f;
    public bool alive = true;

    [Header("Layout")]
    [Tooltip("Fraction of the width used by the live waveform; the rest is the flat line.")]
    [Range(0.2f, 1f)] public float waveformFraction = 0.6f;
    [Tooltip("Where the flat baseline sits, as a fraction of the height from the bottom.")]
    [Range(0f, 1f)] public float baseline = 0.3f;
    [Tooltip("Height of a normal R spike as a fraction of the rect height.")]
    public float amplitude = 0.6f;
    [Tooltip("px per second. Slow enough that several beats are on screen, so rhythm changes are visible.")]
    public float scrollSpeed = 72f;
    public float sampleSpacing = 1.5f;  // px between samples

    [Header("Look")]
    public float lineWidth = 2.4f;
    public float glowWidth = 8f;
    [Range(0f, 1f)] public float glowAlpha = 0.22f;
    public bool drawGrid = true;
    public float gridSpacing = 14f;
    [Range(0f, 1f)] public float gridAlpha = 0.07f;

    // ---------------------------------------------------------------- simulation
    struct Beat { public float start; public float amp; public float width; public bool ectopic; }

    readonly List<Beat> beats = new List<Beat>();

    /// <summary>Raised as each heartbeat is drawn (true for an irregular, ectopic one). The low-health heartbeat sound follows it.</summary>
    public event System.Action<bool> BeatDrawn;
    readonly List<float> samples = new List<float>();   // index 0 = newest (left edge)
    readonly List<Vector2> pts = new List<Vector2>();
    readonly List<Color32> cols = new List<Color32>();

    float simTime;
    float nextBeat;
    float scrollAccum;
    float lastRR = 0.85f;
    System.Random rng = new System.Random(12345);

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Prime();
    }

    /// <summary>Fills the whole visible trace with history for the current health (no empty screen at start).</summary>
    public void Prime()
    {
        FillHistory();
        SetVerticesDirty();
    }

    void FillHistory()
    {
        samples.Clear();
        beats.Clear();
        simTime = 0f;
        nextBeat = 0.1f;
        int need = SampleCapacity();
        for (int i = 0; i < need; i++) samples.Insert(0, NextSample());
    }

    int SampleCapacity()
    {
        float w = rectTransform != null ? rectTransform.rect.width * waveformFraction : 200f;
        return Mathf.Max(8, Mathf.CeilToInt(w / Mathf.Max(0.5f, sampleSpacing)) + 2);
    }

    void Update()
    {
        if (!Application.isPlaying) return;   // Graphics run in edit mode too; only animate in Play mode
        scrollAccum += scrollSpeed * Time.deltaTime;
        int cap = SampleCapacity();
        bool changed = false;
        while (scrollAccum >= sampleSpacing)
        {
            scrollAccum -= sampleSpacing;
            samples.Insert(0, NextSample());
            changed = true;
        }
        while (samples.Count > cap) { samples.RemoveAt(samples.Count - 1); changed = true; }
        while (samples.Count < cap) { samples.Add(0f); changed = true; }
        if (changed) SetVerticesDirty();
    }

    /// <summary>Advances the simulated heart by one sample and returns its value (~-0.4 .. 1.2).</summary>
    float NextSample()
    {
        float dt = sampleSpacing / Mathf.Max(1f, scrollSpeed);
        simTime += dt;

        if (!alive || health01 <= 0f)
        {
            beats.Clear();
            nextBeat = simTime + 0.5f;
            return Noise(0.004f);
        }

        // Stress: 0 healthy .. 1 nearly dead. s15 ramps the irregularity in from the first hits,
        // s2 keeps the most violent effects for low health.
        float s = 1f - Mathf.Clamp01(health01);
        float s15 = s * Mathf.Sqrt(s);
        float s2 = s * s;

        if (simTime >= nextBeat) ScheduleBeat(s, s15, s2);

        float v = 0f;
        for (int i = beats.Count - 1; i >= 0; i--)
        {
            float tau = simTime - beats[i].start;
            if (tau > 1.0f) { beats.RemoveAt(i); continue; }
            v += BeatShape(tau, beats[i]);
        }

        // Baseline wander and noise grow as health drops
        v += Mathf.Sin(simTime * 2.1f) * 0.16f * s15 + Mathf.Sin(simTime * 0.7f + 1.3f) * 0.09f * s15;
        v += Noise(0.012f + 0.11f * s2);

        // Fibrillation creeps in below ~35% health and takes over near death
        float fib = Mathf.Clamp01((0.35f - health01) / 0.35f);
        if (fib > 0f)
        {
            fib *= fib;
            v += (Mathf.Sin(simTime * 31f) * 0.5f + Mathf.Sin(simTime * 23f + 0.7f) * 0.35f
                  + Mathf.Sin(simTime * 41f + 2.1f) * 0.25f) * 0.42f * fib * (0.5f + 0.5f * Mathf.PerlinNoise(simTime * 1.7f, 0.3f));
        }
        return v;
    }

    void ScheduleBeat(float s, float s15, float s2)
    {
        float bpm = Mathf.Lerp(66f, 168f, Mathf.Pow(s, 1.1f));
        float rr = 60f / bpm;

        // Ectopic (premature, wide, inverted) beats and dropped beats get likelier with damage
        bool ectopic = Rand() < Mathf.Clamp01(s - 0.25f) * 0.6f;
        bool skipped = !ectopic && Rand() < Mathf.Clamp01(s - 0.4f) * 0.45f;

        if (!skipped)
        {
            Beat b = new Beat();
            b.start = simTime;
            b.amp = 1f + RandSigned() * (0.04f + 0.55f * s15);
            b.width = 1f + RandSigned() * 0.35f * s15;
            b.ectopic = ectopic;
            beats.Add(b);
            if (BeatDrawn != null) BeatDrawn(ectopic);
        }

        float jitter = 1f + RandSigned() * (0.02f + 0.5f * s15);
        if (ectopic) jitter *= 1.55f;                  // compensatory pause after an ectopic beat
        if (Rand() < 0.4f * s2) jitter *= 0.5f;        // sudden short run
        lastRR = Mathf.Clamp(rr * jitter, 0.2f, 2.2f);
        nextBeat = simTime + lastRR;
    }

    static float Gauss(float t, float center, float width)
    {
        float d = (t - center) / width;
        return Mathf.Exp(-0.5f * d * d);
    }

    static float BeatShape(float t, Beat b)
    {
        float w = b.width;
        if (b.ectopic)
        {
            // Wide, bizarre complex with no P wave
            return b.amp * (-0.55f * Gauss(t, 0.05f * w, 0.030f * w)
                            + 0.95f * Gauss(t, 0.11f * w, 0.040f * w)
                            - 0.35f * Gauss(t, 0.33f * w, 0.070f * w));
        }
        return b.amp * (0.12f * Gauss(t, 0.06f, 0.022f)       // P
                        - 0.14f * Gauss(t, 0.155f, 0.009f)     // Q
                        + 1.00f * Gauss(t, 0.175f * w, 0.0095f * w) // R
                        - 0.26f * Gauss(t, 0.198f * w, 0.010f * w)  // S
                        + 0.28f * Gauss(t, 0.40f, 0.045f));    // T
    }

    float Rand() { return (float)rng.NextDouble(); }
    float RandSigned() { return (float)(rng.NextDouble() * 2.0 - 1.0); }
    float Noise(float amount) { return RandSigned() * amount; }

    // ---------------------------------------------------------------- drawing
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width < 4f || r.height < 4f) return;
        if (samples.Count < 2) FillHistory();

        float a = color.a;
        float baseY = r.yMin + r.height * baseline;
        float amp = r.height * amplitude;
        float waveW = r.width * waveformFraction;

        if (drawGrid && gridSpacing > 4f)
        {
            Color32 g = new Color(color.r, color.g, color.b, gridAlpha * a);
            for (float x = r.xMin + gridSpacing; x < r.xMax; x += gridSpacing)
                UIShapes.Rect(vh, new Rect(x, r.yMin, 1f, r.height), g);
            for (float y = r.yMin + gridSpacing; y < r.yMax; y += gridSpacing)
                UIShapes.Rect(vh, new Rect(r.xMin, y, r.width, 1f), g);
        }

        pts.Clear();
        int n = Mathf.Min(samples.Count, Mathf.CeilToInt(waveW / sampleSpacing) + 1);
        for (int i = 0; i < n; i++)
        {
            float x = r.xMin + i * sampleSpacing;
            if (x > r.xMin + waveW) break;
            float u = (x - r.xMin) / waveW;                         // 0 at left edge, 1 where the flat line starts
            float envelope = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, u));
            float y = baseY + Mathf.Clamp(samples[i] * envelope, -0.7f, 1.25f) * amp;
            y = Mathf.Clamp(y, r.yMin + 1f, r.yMax - 1f);
            pts.Add(new Vector2(x, y));
        }
        // Flat line continues to the right edge, under the health number
        pts.Add(new Vector2(r.xMin + waveW, baseY));
        pts.Add(new Vector2(r.xMax, baseY));

        // Left edge fades in (signal emerges from the bezel)
        cols.Clear();
        for (int i = 0; i < pts.Count; i++)
        {
            float fade = Mathf.Clamp01((pts[i].x - r.xMin) / 18f);
            cols.Add(new Color(color.r, color.g, color.b, a * fade * glowAlpha));
        }
        UIShapes.Polyline(vh, pts, cols, glowWidth);

        for (int i = 0; i < cols.Count; i++)
        {
            float fade = Mathf.Clamp01((pts[i].x - r.xMin) / 18f);
            cols[i] = new Color(Mathf.Lerp(color.r, 1f, 0.35f), Mathf.Lerp(color.g, 1f, 0.35f),
                Mathf.Lerp(color.b, 1f, 0.35f), a * fade);
        }
        UIShapes.Polyline(vh, pts, cols, lineWidth);
    }

    protected override void OnRectTransformDimensionsChange()
    {
        base.OnRectTransformDimensionsChange();
        if (isActiveAndEnabled) SetVerticesDirty();
    }

    // ---------------------------------------------------------------- measurement (self test)
    /// <summary>
    /// Runs the beat scheduler offline and returns the coefficient of variation of beat-to-beat
    /// intervals (0 = perfectly regular). Used to verify the rhythm gets more erratic as health drops.
    /// </summary>
    public static float MeasureIrregularity(float health, float seconds, int seed)
    {
        GameObject go = new GameObject("ECG probe", typeof(RectTransform));
        try
        {
            CardiographTrace t = go.AddComponent<CardiographTrace>();
            t.rng = new System.Random(seed);
            t.health01 = health;
            t.alive = true;
            t.simTime = 0f;
            t.nextBeat = 0f;
            t.beats.Clear();

            List<float> starts = new List<float>();
            float dt = t.sampleSpacing / t.scrollSpeed;
            int steps = Mathf.CeilToInt(seconds / dt);
            int lastCount = 0;
            for (int i = 0; i < steps; i++)
            {
                float before = t.nextBeat;
                t.NextSample();
                if (t.nextBeat != before) starts.Add(before);   // a beat slot was scheduled
                lastCount = starts.Count;
            }
            if (lastCount < 3) return 0f;

            float mean = 0f;
            for (int i = 1; i < starts.Count; i++) mean += starts[i] - starts[i - 1];
            mean /= starts.Count - 1;
            float variance = 0f;
            for (int i = 1; i < starts.Count; i++)
            {
                float d = (starts[i] - starts[i - 1]) - mean;
                variance += d * d;
            }
            variance /= starts.Count - 1;
            return Mathf.Sqrt(variance) / Mathf.Max(mean, 1e-4f);
        }
        finally
        {
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }
    }
}
