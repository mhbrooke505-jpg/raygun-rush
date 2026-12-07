#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Scratch tool (test copy only): cuts, cleans and assembles the recorded sounds into game clips,
/// levels each take to the loudness of the synthesized sound it replaces, and writes 16-bit mono WAVs.
/// Batch: -executeMethod SfxLab.BuildBatch -sfxOut dir
/// </summary>
public static partial class SfxLab
{
    const string FS = "fs/", KI = "kimpact/", KR = "krpg/", GUN = "guns/";
    const string Sparks = FS + "396470_5415774-hq.ogg", Spark = FS + "189630_2816253-hq.ogg";
    const string Swoosh = FS + "181906_850742-hq.ogg", Loading = FS + "52202_626508-hq.ogg";
    const string Firecracker = FS + "609588_1038806-hq.ogg", GasRelease = FS + "477846_10201334-hq.ogg";
    const string GasLeak = FS + "615668_1819746-hq.ogg", Zippo = FS + "47988_333536-hq.ogg";

    static readonly Dictionary<SfxId, List<float[]>> takes = new Dictionary<SfxId, List<float[]>>();
    static readonly StringBuilder log = new StringBuilder();
    static float loadingTone;

    static int Sec(float s) { return Mathf.RoundToInt(s * R); }

    // ------------------------------------------------------------------ reading
    static float[] Cut(string rel, float t0, float t1, int channel = -1)
    {
        Src s = Load(rel);
        float[] src = channel >= 0 && channel < s.channels ? s.chan[channel] : s.mono;
        int i0 = Mathf.Clamp(Sec(t0), 0, src.Length), i1 = Mathf.Clamp(Sec(t1), i0, src.Length);
        float[] d = new float[i1 - i0];
        Array.Copy(src, i0, d, 0, d.Length);
        return d;
    }

    static float[] W(string rel) { return (float[])Load(rel).mono.Clone(); }

    /// <summary>For spaced stereo pairs: the channel that is loudest over this span (the closer microphone).</summary>
    static int BestChannel(string rel, float t0, float t1)
    {
        Src s = Load(rel);
        if (s.channels < 2) return -1;
        int best = 0;
        float bp = -1f;
        for (int k = 0; k < s.channels; k++)
        {
            float p = Peak(Cut(rel, t0, t1, k));
            if (p > bp) { bp = p; best = k; }
        }
        return best;
    }

    /// <summary>The moment a hit starts near t: the first sample reaching a quarter of the loudest one close by.</summary>
    static float Onset(string rel, float t, int channel = -1)
    {
        float a = Mathf.Max(0f, t - 0.05f);
        float[] d = Cut(rel, a, t + 0.08f, channel);
        float p = Peak(d);
        for (int i = 0; i < d.Length; i++) if (Mathf.Abs(d[i]) >= 0.25f * p) return a + i / (float)R;
        return t;
    }

    /// <summary>The synthesized sound's low end only (4th-order cut at 150 Hz), peak 1.</summary>
    static float[] Sub(SfxId id, int take)
    {
        float[] d = SoundBank.Synthesize(id, take);
        LP(LP(d, 150f), 150f);
        if (d.Length > Sec(0.6f)) Array.Resize(ref d, Sec(0.6f));   // the punch only; the recording carries its own tail
        return Norm(FadeOut(d, 0.12f));
    }

    static float[] Shot(string rel, float t, float len)
    {
        int ch = BestChannel(rel, t - 0.03f, t + 0.3f);
        float on = Onset(rel, t, ch);
        float[] d = Cut(rel, on - 0.003f, on + len, ch);
        return FadeOut(HP(HP(d, 55f), 55f), 0.55f);   // steep cut under the boom: the range had wind rumbling below it
    }

    // ------------------------------------------------------------------ shaping
    public static float Peak(float[] d) { float m = 0f; foreach (float x in d) m = Mathf.Max(m, Mathf.Abs(x)); return m; }

    static float[] Norm(float[] d, float to = 1f)
    {
        float p = Peak(d);
        if (p > 1e-7f) for (int i = 0; i < d.Length; i++) d[i] *= to / p;
        return d;
    }

    static float[] FadeIn(float[] d, float s)
    {
        int n = Mathf.Min(d.Length, Mathf.Max(1, Sec(s)));
        for (int i = 0; i < n; i++) d[i] *= 0.5f - 0.5f * Mathf.Cos(Mathf.PI * i / n);
        return d;
    }

    /// <summary>Raised-cosine fade from 'from' seconds (into the clip) to its end.</summary>
    static float[] FadeOut(float[] d, float from)
    {
        int a = Mathf.Clamp(Sec(from), 0, d.Length - 1), n = d.Length - a;
        for (int i = 0; i < n; i++) d[a + i] *= 0.5f + 0.5f * Mathf.Cos(Mathf.PI * (i + 1) / n);
        return d;
    }

    static float Len(float[] d) { return d.Length / (float)R; }

    /// <summary>A sound part ready to layer: clean edges, peak at 1.</summary>
    static float[] Part(float[] d) { return Norm(FadeOut(FadeIn(d, 0.003f), Mathf.Max(0f, Len(d) - 0.03f))); }

    /// <summary>Envelope: a linear rise over 'attack', then an exponential fall with time constant 'tau'.</summary>
    static float[] Decay(float[] d, float attack, float tau)
    {
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)R;
            d[i] *= t < attack ? t / attack : Mathf.Exp(-(t - attack) / tau);
        }
        return d;
    }

    /// <summary>Evens out the level over time (window in seconds), for loops cut from a sound that swells or fades.</summary>
    static float[] Flatten(float[] d, float window)
    {
        int w = Mathf.Max(2, Sec(window)), n = d.Length;
        double[] pre = new double[n + 1];
        for (int i = 0; i < n; i++) pre[i + 1] = pre[i] + d[i] * d[i];
        float overall = (float)Math.Sqrt(pre[n] / Math.Max(1, n));
        float[] o = new float[n];
        for (int i = 0; i < n; i++)
        {
            int a = Mathf.Max(0, i - w / 2), b = Mathf.Min(n, i + w / 2);
            float r = (float)Math.Sqrt((pre[b] - pre[a]) / Math.Max(1, b - a));
            o[i] = d[i] * overall / Mathf.Max(r, 1e-5f);
        }
        return o;
    }

    /// <summary>Makes a seamless loop: the last 'xf' seconds are crossfaded (equal power) into the start.</summary>
    static float[] Loop(float[] d, float xf)
    {
        int x = Sec(xf), n = d.Length - x;
        float[] o = new float[n];
        Array.Copy(d, o, n);
        for (int i = 0; i < x; i++)
        {
            float k = (i + 0.5f) / x;
            o[i] = d[i] * Mathf.Sin(k * Mathf.PI * 0.5f) + d[n + i] * Mathf.Cos(k * Mathf.PI * 0.5f);
        }
        return o;
    }

    /// <summary>Plays faster (f &gt; 1, higher and shorter) or slower (deeper, longer), Catmull-Rom interpolated.</summary>
    static float[] Speed(float[] d, float f)
    {
        if (Mathf.Abs(f - 1f) < 1e-4f) return (float[])d.Clone();
        float[] src = f > 1f ? LP(LP((float[])d.Clone(), 19000f / f), 19000f / f) : d;
        int n = Mathf.Max(1, Mathf.FloorToInt((d.Length - 1) / f));
        float[] o = new float[n];
        for (int i = 0; i < n; i++)
        {
            float x = i * f;
            int k = (int)x;
            float t = x - k;
            float y0 = S(src, k - 1), y1 = S(src, k), y2 = S(src, k + 1), y3 = S(src, k + 2);
            o[i] = 0.5f * (2f * y1 + (-y0 + y2) * t + (2f * y0 - 5f * y1 + 4f * y2 - y3) * t * t + (-y0 + 3f * y1 - 3f * y2 + y3) * t * t * t);
        }
        return o;
    }

    static float S(float[] d, int i) { return i < 0 || i >= d.Length ? 0f : d[i]; }

    struct Lay { public float at, gain; public float[] d; }

    static Lay At(float at, float gain, float[] d) { return new Lay { at = at, gain = gain, d = d }; }

    static float[] Mix(params Lay[] layers)
    {
        int n = 0;
        foreach (Lay l in layers) n = Mathf.Max(n, Sec(l.at) + l.d.Length);
        float[] o = new float[n];
        foreach (Lay l in layers)
        {
            int a = Sec(l.at);
            for (int i = 0; i < l.d.Length; i++) o[a + i] += l.d[i] * l.gain;
        }
        return o;
    }

    // ------------------------------------------------------------------ filters (RBJ biquads)
    static float[] Biquad(float[] d, double b0, double b1, double b2, double a0, double a1, double a2)
    {
        b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        for (int i = 0; i < d.Length; i++)
        {
            double x = d[i];
            double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            d[i] = (float)y;
        }
        return d;
    }

    static float[] HP(float[] d, float f, float q = 0.7071f)
    {
        double w = 2 * Math.PI * f / R, c = Math.Cos(w), al = Math.Sin(w) / (2 * q);
        return Biquad(d, (1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + al, -2 * c, 1 - al);
    }

    static float[] LP(float[] d, float f, float q = 0.7071f)
    {
        double w = 2 * Math.PI * Mathf.Min(f, R * 0.45f) / R, c = Math.Cos(w), al = Math.Sin(w) / (2 * q);
        return Biquad(d, (1 - c) / 2, 1 - c, (1 - c) / 2, 1 + al, -2 * c, 1 - al);
    }

    static float[] Notch(float[] d, float f, float q)
    {
        double w = 2 * Math.PI * f / R, c = Math.Cos(w), al = Math.Sin(w) / (2 * q);
        return Biquad(d, 1, -2 * c, 1, 1 + al, -2 * c, 1 - al);
    }

    /// <summary>The strongest steady tone between fmin and fmax (averaged spectrum), and how far it stands above its neighbours in dB.</summary>
    static float ToneFreq(float[] d, float fmin, float fmax, out float prominence)
    {
        const int N = 8192;
        float[] acc = new float[N / 2];
        float[] re = new float[N], im = new float[N];
        for (int start = 0; start + N <= d.Length; start += N / 2)
        {
            for (int i = 0; i < N; i++)
            {
                re[i] = d[start + i] * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * i / (N - 1)));
                im[i] = 0f;
            }
            Fft(re, im);
            for (int b = 0; b < N / 2; b++) acc[b] += Mathf.Sqrt(re[b] * re[b] + im[b] * im[b]);
        }
        int lo = Mathf.Max(2, Mathf.RoundToInt(fmin / R * N)), hi = Mathf.Min(N / 2 - 2, Mathf.RoundToInt(fmax / R * N));
        int pk = lo;
        for (int b = lo; b <= hi; b++) if (acc[b] > acc[pk]) pk = b;
        float side = 0f;
        int cnt = 0;
        for (int b = pk - 40; b <= pk + 40; b++)
            if (Mathf.Abs(b - pk) > 6 && b > 0 && b < N / 2) { side += acc[b]; cnt++; }
        prominence = Db(acc[pk] / Mathf.Max(1e-9f, side / Mathf.Max(1, cnt)));
        float l = acc[pk - 1], m = acc[pk], r = acc[pk + 1];
        float den = l - 2f * m + r;
        float off = Mathf.Abs(den) > 1e-9f ? Mathf.Clamp(0.5f * (l - r) / den, -0.5f, 0.5f) : 0f;
        return (pk + off) * R / N;
    }

    static float[] Loaded(float t0, float t1)
    {
        float[] d = HP(Cut(Loading, t0, t1), 80f);
        if (loadingTone > 0f) { Notch(d, loadingTone, 6f); Notch(d, loadingTone * 2f, 6f); }
        return Part(d);
    }

    // ------------------------------------------------------------------ the recipe
    static void Add(SfxId id, float[] d)
    {
        List<float[]> l;
        if (!takes.TryGetValue(id, out l)) takes[id] = l = new List<float[]>();
        l.Add(d);
    }

    static void Recipe()
    {
        // Shotguns: four real 12-gauge shotguns recorded close up, two shots each
        string[] guns = { GUN + "H_21P.wav", GUN + "H_21P.wav", GUN + "K_22P.wav", GUN + "K_22P.wav", GUN + "N_30P.wav", GUN + "N_30P.wav", GUN + "O_21P.wav", GUN + "O_21P.wav" };
        float[] at = { 0.46f, 3.07f, 0.84f, 7.44f, 1.70f, 4.96f, 0.43f, 3.46f };
        // Under each one, the low end (below 150 Hz) of the synthesized boom: the weight a shooter feels that a
        // microphone a few metres off doesn't catch
        for (int i = 0; i < guns.Length; i++)
            Add(SfxId.Shotgun, Mix(At(0f, 1f, Part(Shot(guns[i], at[i], 1.5f))), At(0f, 0.45f, Sub(SfxId.Shotgun, i % 3))));
        // Both barrels: two different shots a few milliseconds apart
        Add(SfxId.ShotgunDouble, Mix(At(0f, 1f, Shot(guns[0], at[0], 1.6f)), At(0.009f, 0.85f, Shot(guns[2], at[2], 1.6f)), At(0f, 0.5f, Sub(SfxId.ShotgunDouble, 0))));
        Add(SfxId.ShotgunDouble, Mix(At(0f, 1f, Shot(guns[5], at[5], 1.6f)), At(0.007f, 0.85f, Shot(guns[6], at[6], 1.6f)), At(0f, 0.5f, Sub(SfxId.ShotgunDouble, 1))));
        Add(SfxId.ShotgunDouble, Mix(At(0f, 1f, Shot(guns[7], at[7], 1.6f)), At(0.011f, 0.85f, Shot(guns[1], at[1], 1.6f)), At(0f, 0.5f, Sub(SfxId.ShotgunDouble, 0))));

        // Ray pistol: a high-voltage spark's crack, then the arc crackling out
        float[] spark = Cut(Spark, 0.015f, 0.171f);
        float[] rayAt = { 3.05f, 5.80f, 9.35f }, raySpeed = { 1f, 0.9f, 1.1f };
        for (int i = 0; i < 3; i++)
            Add(SfxId.RayShot, HP(Mix(At(0f, 1f, Part(Speed(spark, raySpeed[i]))), At(0.004f, 0.8f, Part(Decay(Cut(Sparks, rayAt[i], rayAt[i] + 0.45f), 0.003f, 0.09f)))), 120f));
        Add(SfxId.RayImpact, HP(Mix(At(0f, 1f, Part((float[])spark.Clone())), At(0.01f, 0.6f, Part(Decay(Cut(Sparks, 1.28f, 1.55f), 0.002f, 0.05f)))), 150f));
        Add(SfxId.RayImpact, HP(Mix(At(0f, 1f, Part(Speed(spark, 0.85f))), At(0.012f, 0.6f, Part(Decay(Cut(Sparks, 8.43f, 8.70f), 0.002f, 0.05f)))), 150f));

        // Rocket: a real military launch (ignition blast into the motor's roar), and a model-rocket motor for the flight
        string launch = FS + "182794_71257-hq.ogg";
        foreach (float t in new[] { 0.58f, 7.27f, 19.22f })
        {
            float on = Onset(launch, t);
            Add(SfxId.RocketLaunch, FadeOut(HP(Cut(launch, on - 0.005f, on + 1.5f), 30f), 0.55f));
        }
        Add(SfxId.RocketMotor, Loop(Flatten(HP(Cut(FS + "730041_2394357-hq.ogg", 4.55f, 5.95f), 60f), 0.12f), 0.25f));

        // Explosions: real blasts from US government footage (public domain)
        string boom = FS + "182429_71257-hq.ogg", ied = FS + "189778_71257-hq.ogg";
        Add(SfxId.Explosion, FadeOut(HP(Cut(boom, 0f, 2.3f), 25f), 1.0f));
        float b1 = Onset(ied, 4.12f), b2 = Onset(ied, 0.06f), b3 = Onset(ied, 2.02f);
        Add(SfxId.Explosion, FadeOut(HP(Cut(ied, b1 - 0.005f, b1 + 2.9f), 25f), 1.2f));
        Add(SfxId.Explosion, FadeOut(HP(Cut(ied, b2 - 0.005f, 1.97f), 25f), 1.1f));
        Add(SfxId.Explosion, FadeOut(HP(Cut(ied, b3 - 0.005f, 4.07f), 25f), 1.2f));

        // Gas grenade: a dull burst charge, then the canister venting
        float[] pop = Cut(Firecracker, 0f, 1.3f), vent = HP(Cut(GasRelease, 0.66f, 1.95f), 180f);
        Add(SfxId.GasBlast, Mix(At(0f, 1f, Part(FadeOut(Speed(pop, 0.72f), 0.6f))), At(0.02f, 0.5f, Part(FadeOut((float[])vent.Clone(), 0.9f)))));
        Add(SfxId.GasBlast, Mix(At(0f, 1f, Part(FadeOut(Speed(pop, 0.62f), 0.6f))), At(0.03f, 0.5f, Part(FadeOut(Speed(vent, 0.9f), 1.0f)))));
        Add(SfxId.GasHiss, Loop(Flatten(HP(Cut(GasLeak, 0.5f, 3.9f), 90f), 0.25f), 0.4f));
        // The cigarette going off: a real firecracker
        Add(SfxId.CigPop, FadeOut(Cut(Firecracker, 0f, 1.25f), 0.5f));
        Add(SfxId.CigPop, FadeOut(Speed(Cut(Firecracker, 0f, 1.35f), 0.88f), 0.55f));
        // Lighting up: a real Zippo
        foreach (float[] z in new[] { new[] { 0.06f, 0.75f }, new[] { 1.98f, 2.75f } })
        {
            float[] d = HP(Cut(Zippo, z[0], z[1]), 80f);
            Add(SfxId.Smoke, FadeOut(d, Len(d) - 0.2f));
        }

        // Break-action shotgun reload: open, shells in, snap shut (one real loading session)
        float prom;
        loadingTone = ToneFreq(Cut(Loading, 6.0f, 8.0f), 400f, 3000f, out prom);
        log.AppendFormat("loading tone {0:0.0} Hz, {1:0.0} dB over its neighbours{2}\n", loadingTone, prom, prom < 8f ? " (left alone)" : " (notched)");
        if (prom < 8f) loadingTone = 0f;
        float[] close = Loaded(5.35f, 5.75f);
        Add(SfxId.ShotgunReload, Mix(At(0.02f, 0.8f, Loaded(0.33f, 0.70f)), At(0.62f, 0.55f, Loaded(2.40f, 2.85f)), At(1.02f, 0.55f, Loaded(3.62f, 3.92f)), At(1.55f, 1f, close)));
        Add(SfxId.ShotgunReload, Mix(At(0.02f, 0.8f, Loaded(8.23f, 8.62f)), At(0.60f, 0.55f, Loaded(11.76f, 12.05f)), At(1.00f, 0.55f, Loaded(13.15f, 13.40f)), At(1.55f, 1f, Part(Speed(close, 1.04f)))));
        // Real dry fire (a 9 mm pistol)
        Add(SfxId.DryFire, FadeOut(HP(Cut(FS + "171211_1769769-hq.ogg", 1.27f, 1.62f), 100f), 0.25f));

        // Other handling, from recorded foley
        Add(SfxId.Reload, Mix(At(0f, 0.8f, Part(W(KR + "metalClick.ogg"))), At(0.28f, 0.6f, Part(W(KR + "beltHandle1.ogg"))),
            At(0.72f, 0.7f, Part(W(KI + "impactMetal_light_002.ogg"))), At(1.02f, 0.9f, Part(W(KR + "metalLatch.ogg")))));
        Add(SfxId.RocketReload, Mix(At(0f, 0.6f, Part(W(KI + "impactMetal_heavy_001.ogg"))), At(0.30f, 0.9f, Part(Speed(W(KR + "drawKnife3.ogg"), 0.75f))),
            At(1.05f, 0.85f, Part(W(KI + "impactMetal_medium_000.ogg"))), At(1.45f, 0.9f, Part(W(KR + "metalLatch.ogg")))));
        Add(SfxId.RayReload, Mix(At(0f, 0.7f, Part(W(KR + "metalClick.ogg"))), At(0.22f, 0.55f, Part(W(KI + "impactTin_medium_002.ogg"))),
            At(0.85f, 0.8f, Part(W(KI + "impactMetal_light_001.ogg"))), At(1.05f, 0.22f, Part(HP(Decay(Cut(Sparks, 4.45f, 4.85f), 0.2f, 0.08f), 600f))),
            At(1.45f, 0.85f, Part(W(KR + "metalLatch.ogg")))));
        Add(SfxId.GrenadeReload, Mix(At(0f, 0.8f, Part(W(KR + "handleSmallLeather.ogg"))), At(0.25f, 0.6f, Part(W(KR + "clothBelt.ogg"))),
            At(0.80f, 0.7f, Part(W(KI + "impactTin_medium_000.ogg"))), At(1.18f, 0.6f, Part(W(KI + "impactTin_medium_003.ogg"))),
            At(1.52f, 0.7f, Part(W(KI + "impactTin_medium_001.ogg"))), At(1.90f, 0.7f, Part(W(KR + "bookClose.ogg")))));
        Add(SfxId.Equip, Mix(At(0f, 0.6f, Part(W(KR + "cloth1.ogg"))), At(0.12f, 0.9f, Part(W(KR + "beltHandle1.ogg")))));
        Add(SfxId.Equip, Mix(At(0f, 0.6f, Part(W(KR + "cloth3.ogg"))), At(0.10f, 0.9f, Part(W(KR + "beltHandle2.ogg")))));
        for (int i = 1; i <= 4; i++) Add(SfxId.Cloth, Part(HP(W(KR + "cloth" + i + ".ogg"), 100f)));
        Add(SfxId.GrenadePin, Mix(At(0f, 0.9f, Part(W(KR + "metalClick.ogg"))), At(0.22f, 0.5f, Part(W(KI + "impactTin_medium_004.ogg"))),
            At(0.42f, 0.18f, Part(Decay(HP(Cut(GasLeak, 1.0f, 1.6f), 300f), 0.01f, 0.15f)))));
        Add(SfxId.GrenadePin, Mix(At(0f, 0.9f, Part(W(KR + "metalLatch.ogg"))), At(0.18f, 0.5f, Part(W(KI + "impactTin_medium_002.ogg"))),
            At(0.40f, 0.18f, Part(Decay(HP(Cut(GasLeak, 4.0f, 4.6f), 300f), 0.01f, 0.15f)))));
        for (int i = 0; i < 5; i++) Add(SfxId.GrenadeBounce, HP(W(KI + "impactTin_medium_00" + i + ".ogg"), 60f));

        // Blades and swings: a real thrown knife into wood, a real stick swung through the air
        foreach (float t in new[] { 12.09f, 13.54f, 15.07f })
            Add(SfxId.KunaiThrow, FadeOut(HP(Speed(Cut(Swoosh, t - 0.03f, t + 0.30f), 1.2f), 150f), 0.2f));
        Add(SfxId.KunaiThunk, FadeOut(HP(Cut(FS + "196563_1510982-hq.ogg", 0.20f, 0.709f), 70f), 0.35f));
        Add(SfxId.KunaiThunk, FadeOut(HP(Cut(FS + "196562_1510982-hq.ogg", 0.16f, 0.805f), 70f), 0.45f));
        foreach (float[] s in new[] { new[] { 0.21f, 0.46f }, new[] { 1.91f, 2.18f }, new[] { 3.58f, 3.86f }, new[] { 9.23f, 9.50f }, new[] { 10.73f, 10.95f } })
        {
            float[] d = HP(Cut(Swoosh, s[0] - 0.02f, s[1] + 0.12f), 120f);
            Add(SfxId.Swing, FadeOut(d, Len(d) - 0.1f));
        }
        foreach (float[] s in new[] { new[] { 5.04f, 5.20f }, new[] { 6.47f, 6.62f }, new[] { 7.93f, 8.08f } })
        {
            float[] d = HP(Speed(Cut(Swoosh, s[0] - 0.04f, s[1] + 0.15f), 0.9f), 70f);
            Add(SfxId.PitchforkSwing, FadeOut(d, Len(d) - 0.12f));
        }

        // Pellets on stone: a pick striking rock, smaller and sharper
        for (int i = 0; i < 5; i++) Add(SfxId.BulletImpact, FadeOut(HP(Speed(Cut(KI + "impactMining_00" + i + ".ogg", 0f, 0.5f), 1.12f), 250f), 0.22f));

        // Movement: real boots on concrete
        for (int i = 0; i < 5; i++) Add(SfxId.Footstep, HP(W(KI + "footstep_concrete_00" + i + ".ogg"), 50f));
        Add(SfxId.Jump, Mix(At(0f, 1f, Part(W(KI + "footstep_concrete_001.ogg"))), At(0.02f, 0.5f, Part(W(KR + "cloth4.ogg")))));
        Add(SfxId.Jump, Mix(At(0f, 1f, Part(W(KI + "footstep_concrete_003.ogg"))), At(0.02f, 0.5f, Part(W(KR + "cloth2.ogg")))));
        Add(SfxId.Land, Mix(At(0f, 1f, Part(W(KI + "footstep_concrete_000.ogg"))), At(0.03f, 0.8f, Part(W(KI + "footstep_concrete_002.ogg"))), At(0f, 0.55f, Part(W(KI + "impactSoft_medium_000.ogg")))));
        Add(SfxId.Land, Mix(At(0f, 1f, Part(W(KI + "footstep_concrete_004.ogg"))), At(0.025f, 0.8f, Part(W(KI + "footstep_concrete_001.ogg"))), At(0f, 0.55f, Part(W(KI + "impactSoft_medium_002.ogg")))));
        Add(SfxId.Land, Mix(At(0f, 1f, Part(W(KI + "footstep_concrete_003.ogg"))), At(0.035f, 0.8f, Part(W(KI + "footstep_concrete_000.ogg"))), At(0f, 0.55f, Part(W(KI + "impactSoft_medium_004.ogg")))));
        float[] charge = Mix(At(0f, 0.7f, Part(W(KI + "impactSoft_heavy_000.ogg"))), At(0f, 1f, Part(W(KI + "footstep_grass_000.ogg"))),
            At(0.20f, 0.9f, Part(W(KI + "footstep_snow_001.ogg"))), At(0.40f, 1f, Part(W(KI + "footstep_grass_002.ogg"))), At(0.58f, 0.85f, Part(W(KI + "footstep_snow_003.ogg"))));
        Add(SfxId.Charge, FadeOut(charge, 0.9f));
    }

    // ------------------------------------------------------------------ levelling and output
    static float MaxRms(float[] d, float win = 0.05f)
    {
        int w = Mathf.Min(d.Length, Sec(win)), hop = Sec(0.01f);
        double best = 0;
        for (int a = 0; a + w <= d.Length; a += hop)
        {
            double s = 0;
            for (int i = a; i < a + w; i++) s += d[i] * d[i];
            best = Math.Max(best, s / Math.Max(1, w));
        }
        return (float)Math.Sqrt(best);
    }

    static float Target(SfxId id)
    {
        SfxInfo info = SoundBank.Info(id);
        double sum = 0;
        for (int v = 0; v < info.variants; v++)
        {
            float[] d = SoundBank.Synthesize(id, v);
            Norm(d, 0.9f);
            sum += Db(MaxRms(d));
        }
        return (float)(sum / Mathf.Max(1, info.variants));
    }

    static bool Hot(SfxId id)
    {
        return id == SfxId.Shotgun || id == SfxId.ShotgunDouble || id == SfxId.Explosion || id == SfxId.RocketLaunch
            || id == SfxId.CigPop || id == SfxId.GasBlast;
    }

    /// <summary>
    /// Look-ahead peak limiter: the gain eases down just before a peak and recovers over 'release' seconds,
    /// so a gunshot's first crack is held under the ceiling while its body keeps its weight.
    /// </summary>
    static float[] Limit(float[] d, float ceiling, float lookahead = 0.0015f, float release = 0.05f)
    {
        int n = d.Length, L = Mathf.Max(1, Sec(lookahead));
        float[] need = new float[n], g = new float[n];
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Abs(d[i]);
            need[i] = a > ceiling ? ceiling / a : 1f;
        }
        for (int i = 0; i < n; i++)
        {
            float m = 1f;
            for (int k = Mathf.Max(0, i - L); k <= Mathf.Min(n - 1, i + L); k++) m = Mathf.Min(m, need[k]);
            g[i] = m;
        }
        for (int i = n - 2; i >= 0; i--) g[i] = Mathf.Min(g[i], g[i + 1] + (1f - g[i + 1]) / L);   // ease in
        float rc = 1f - Mathf.Exp(-1f / (release * R)), cur = 1f;
        for (int i = 0; i < n; i++)
        {
            cur = g[i] < cur ? g[i] : cur + (g[i] - cur) * rc;   // never above g[i], so never over the ceiling
            d[i] *= cur;
        }
        return d;
    }

    static float[] Finish(SfxId id, float[] d, float target, out string note)
    {
        bool loop = SoundBank.Info(id).loop;
        if (!loop)
        {
            HP(d, 20f);
            FadeIn(d, 0.0015f);
            // drop a silent tail
            float p = Peak(d), floor = p * 0.0005f;
            int end = d.Length;
            while (end > R / 20 && Mathf.Abs(d[end - 1]) < floor) end--;
            if (end < d.Length) Array.Resize(ref d, end);
            FadeOut(d, Mathf.Max(0f, Len(d) - 0.008f));
        }
        float m = Db(MaxRms(d)), pk = Peak(d);
        float want = Mathf.Pow(10f, (target - m) / 20f), clean = 0.89f / Mathf.Max(1e-6f, pk);
        note = "";
        if (want <= clean || loop)
        {
            float g = Mathf.Min(want, clean);
            for (int i = 0; i < d.Length; i++) d[i] *= g;
            if (g < want) note = "peak-bound";
        }
        else
        {
            // Into a fast limiter, re-measuring after each pass because limiting takes some loudness back:
            // up to +7 dB for blasts and shots, +6 dB for everything else (past that it only squashes them)
            bool hot = Hot(id);
            float cap = clean * (hot ? 2.24f : 2f), g = Mathf.Min(want, cap);
            float[] src = d;
            for (int pass = 0; pass < 5; pass++)
            {
                d = (float[])src.Clone();
                for (int i = 0; i < d.Length; i++) d[i] *= g;
                Limit(d, 0.89f, 0.001f, hot ? 0.008f : 0.012f);
                float shortBy = target - Db(MaxRms(d));
                if (shortBy < 0.3f || g >= cap) break;
                g = Mathf.Min(cap, g * Mathf.Pow(10f, shortBy / 20f));
            }
            note = string.Format("limited {0:0.0} dB", Db(g / clean));
        }
        return d;
    }

    public static void BuildBatch()
    {
        bool ok = false;
        try
        {
            string outDir = Arg("-sfxOut");
            if (string.IsNullOrEmpty(outDir)) throw new ArgumentException("-sfxOut <folder> is required");
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            string pics = Path.Combine(outDir, "_pics");
            Directory.CreateDirectory(pics);
            Recipe();
            log.AppendLine("sound           take  len_s  peak_dB  rms50_dB  target_dB  note");
            foreach (SfxId id in SoundBank.All)
            {
                List<float[]> l;
                if (!takes.TryGetValue(id, out l)) continue;
                float target = Target(id);
                string dir = Path.Combine(outDir, id.ToString());
                Directory.CreateDirectory(dir);
                for (int i = 0; i < l.Count; i++)
                {
                    string note;
                    float[] d = Finish(id, l[i], target, out note);
                    string name = id + "_" + i.ToString("00");
                    WriteWav(Path.Combine(dir, name + ".wav"), d);
                    Spectrogram(d, Path.Combine(pics, name + ".png"));
                    log.AppendFormat("{0,-15} {1,4}  {2,5:0.00}  {3,7:0.0}  {4,8:0.0}  {5,9:0.0}  {6}\n", id, i, Len(d), Db(Peak(d)), Db(MaxRms(d)), target, note);
                }
            }
            File.WriteAllText(Path.Combine(outDir, "_build.txt"), log.ToString());
            ok = true;
        }
        catch (Exception e) { Debug.LogException(e); }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static void WriteWav(string path, float[] d)
    {
        using (BinaryWriter w = new BinaryWriter(File.Create(path)))
        {
            int bytes = d.Length * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + bytes);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(R);
            w.Write(R * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(bytes);
            System.Random dither = new System.Random(7);
            foreach (float s in d)
            {
                float tpdf = (float)(dither.NextDouble() - dither.NextDouble()) / 32767f;
                w.Write((short)Mathf.Clamp(Mathf.RoundToInt((s + tpdf) * 32767f), -32768, 32767));
            }
        }
    }
}
#endif
