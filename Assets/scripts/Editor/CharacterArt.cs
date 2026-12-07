using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// What CharacterSkins paints on the bodies: flat poster colours, garment by garment, each by where it lies on the
/// body (so that a belt, a hem or a boot is the same from every side), and simple faces.
/// cloth says how much a colour belongs to the team: 1 = all of it, 0 = skin, hair, brass and pearls.
/// </summary>
internal static class CharacterArt
{
    /// <summary>A place on a body standing with its arms out, in metres. h: to the viewer's right as seen from the front, a: the same without
    /// its sign, y: up from the floor, z: forward. f: how much the surface there faces forward.</summary>
    internal struct Spot
    {
        public float h, a, y, z, f;
        public Spot(Vector3 p, Vector3 n) { h = -p.x; a = Mathf.Abs(h); y = p.y; z = p.z; f = n.z; }
    }

    static CharacterSkins.Paint P(Color c, float cloth) => new CharacterSkins.Paint { c = c, cloth = cloth };
    static Color C(int r, int g, int b) => CharacterSkins.Rgb(r, g, b);
    static readonly Color Pearl = C(250, 236, 220), PearlShade = C(216, 190, 172), Brass = C(214, 166, 92), Gold = C(246, 216, 150);

    public static CharacterSkins.Paint At(string n, Spot s)
    {
        switch (n) { case "farmer": return Farmer(s); case "master": return Master(s); case "flapper": return Flapper(s); default: return Ranger(s); }
    }

    // ------------------------------------------------------------------ tools

    /// <summary>A line through points (x0, y0, x1, y1...) in order of x, level beyond its ends.</summary>
    static float Along(float x, params float[] v)
    {
        if (x <= v[0]) return v[1];
        for (int i = 2; i < v.Length; i += 2) if (x <= v[i]) return Mathf.Lerp(v[i - 1], v[i + 1], (x - v[i - 2]) / (v[i] - v[i - 2]));
        return v[v.Length - 1];
    }
    static bool Within(float x, float y, params float[] v)
    {
        bool r = false;
        for (int i = 0, j = v.Length - 2; i < v.Length; j = i, i += 2)
            if (v[i + 1] > y != v[j + 1] > y && x < (v[j] - v[i]) * (y - v[i + 1]) / (v[j + 1] - v[i + 1]) + v[i]) r = !r;
        return r;
    }
    static bool Oval(float x, float y, float cx, float cy, float rx, float ry) { x = (x - cx) / rx; y = (y - cy) / ry; return x * x + y * y < 1f; }
    /// <summary>How far a point is from a line through points.</summary>
    static float Off(float x, float y, params float[] v)
    {
        float best = 99f; var q = new Vector2(x, y);
        for (int i = 2; i < v.Length; i += 2)
        {
            Vector2 a = new Vector2(v[i - 2], v[i - 1]), d = new Vector2(v[i], v[i + 1]) - a;
            best = Mathf.Min(best, (q - a - d * Mathf.Clamp01(Vector2.Dot(q - a, d) / d.sqrMagnitude)).magnitude);
        }
        return best;
    }
    static bool Star(float x, float y, float r, int points, float inner, float turn = 0f)
    {
        float d = new Vector2(x, y).magnitude; if (d > r) return false;
        float part = Mathf.PI * 2f / points, at = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x, y) - turn + part / 2f, part) - part / 2f);
        // inside the edge from the tip (angle 0, r) to the notch (half a part, r * inner)
        Vector2 q = new Vector2(Mathf.Sin(at), Mathf.Cos(at)) * d, tip = new Vector2(0f, r), notch = new Vector2(Mathf.Sin(part / 2f), Mathf.Cos(part / 2f)) * (r * inner), e = notch - tip;
        return e.x * (q.y - tip.y) - e.y * (q.x - tip.x) < 0f;
    }
    /// <summary>A string of beads: along runs along it and off across it, both in metres. 0 nothing, 1 a bead, 2 its shaded rim.</summary>
    static int Bead(float along, float off, float apart, float r)
    {
        float d = new Vector2(Mathf.Repeat(along, apart) - apart / 2f, off).magnitude;
        return d > r ? 0 : d > r * 0.78f ? 2 : 1;
    }
    /// <summary>The same along a drawn line.</summary>
    static int Strand(float x, float y, float apart, float r, params float[] v)
    {
        float best = 99f, at = 0f, run = 0f; var q = new Vector2(x, y);
        for (int i = 2; i < v.Length; i += 2)
        {
            Vector2 a = new Vector2(v[i - 2], v[i - 1]), d = new Vector2(v[i], v[i + 1]) - a; float len = d.magnitude, t = Mathf.Clamp(Vector2.Dot(q - a, d) / len, 0f, len), off = (q - a - d * (t / len)).magnitude;
            if (off < best) { best = off; at = run + t; }
            run += len;
        }
        return best > r ? 0 : Bead(at, best, apart, r);
    }
    static CharacterSkins.Paint Beads(int b) => P(b == 1 ? Pearl : PearlShade, 0f);
    /// <summary>Degrees round an upright axis at (h, z): 0 in front, 90 outwards from the body.</summary>
    static float Round(Spot s, float h, float z) => Mathf.Atan2(s.a - h, s.z - z) * Mathf.Rad2Deg;

    // ------------------------------------------------------------------ the farmer

    static readonly Color FarmerSkin = C(222, 158, 124), FarmerHair = C(226, 164, 92);
    static readonly Color FlapperSkin = C(214, 150, 120), FlapperHair = C(58, 36, 40);
    static readonly Color MasterSkin = C(216, 156, 122), MasterHair = C(40, 34, 40);
    static readonly Color RangerSkin = C(220, 156, 122), RangerHair = C(74, 46, 36);

    static CharacterSkins.Paint Farmer(Spot s)
    {
        Color shirt = C(190, 58, 58), light = C(216, 92, 84), vest = C(98, 30, 36), dark = C(74, 26, 32), skirt = C(112, 36, 42), glove = C(92, 46, 40),
            fringe = C(226, 156, 120), cut = C(184, 114, 92), belt = C(128, 74, 52), boot = C(140, 40, 44), hat = C(134, 38, 42), scarf = C(204, 36, 40);
        // hat: everything above the underside of its brim
        if (s.y > Along(s.z, -0.21f, 1.585f, -0.11f, 1.606f, -0.05f, 1.642f, 0f, 1.664f, 0.05f, 1.682f, 0.10f, 1.699f, 0.14f, 1.702f) && s.a < 0.25f)
        {
            float foot = 1.684f + 0.395f * s.z + 2.2f * s.h * s.h;       // where the crown meets the brim
            return Oval(s.h, s.z, 0f, -0.01f, 0.116f, 0.122f) && s.y > foot + 0.004f && s.y < foot + 0.032f ? P(fringe, 0.6f) : P(hat, 1f);
        }
        if (s.y > 1.533f && s.a < 0.2f)
        {
            if (s.y < 1.549f && Oval(s.h, s.z, 0f, 0.002f, 0.072f, 0.074f)) return P(scarf, 1f);
            bool neck = s.y < 1.585f && Oval(s.h, s.z, 0f, 0.005f, 0.056f, 0.062f);
            if (neck) return P(FarmerSkin, 0f);
            bool face = s.z > 0.045f && s.a < Along(s.y, 1.528f, 0.022f, 1.545f, 0.045f, 1.565f, 0.058f, 1.60f, 0.070f, 1.66f, 0.080f, 1.72f, 0.078f);
            return P(face ? FarmerSkin : FarmerHair, 0f);
        }
        // arms
        if (s.a > 0.40f)
        {
            if (s.a < 0.662f && s.y < Along(s.a, 0.41f, 1.350f, 0.45f, 1.334f, 0.65f, 1.388f)) return P(fringe, 0.6f);
            if (s.a > 0.595f) return P(glove, 0.45f);
            return P(shirt, 1f);
        }
        // from the neck to the waist
        if (s.y > 1.205f + (s.z > 0f ? 0.03f : 0.025f))
        {
            if (s.y > 1.508f && Oval(s.h, s.z, 0f, 0.0f, 0.058f, 0.066f)) return P(scarf, 1f);
            if (s.a > Along(s.y, 1.30f, 0.30f, 1.335f, 0.170f, 1.42f, 0.150f, 1.50f, 0.128f)) return P(shirt, 1f);        // sleeves start at the armhole
            if (s.z < 0.0f || s.f < -0.1f) return s.y > 1.508f && s.a < 0.1f ? P(light, 1f) : P(vest, 1f);
            if (s.a < Along(s.y, 1.40f, 0.004f, 1.44f, 0.014f, 1.50f, 0.018f) && s.y > 1.40f) return P(scarf, 1f);
            if (Within(s.a, s.y, 0.018f, 1.545f, 0.075f, 1.545f, 0.082f, 1.50f, 0.052f, 1.437f, 0.022f, 1.49f)) return P(light, 1f);       // collar
            if (s.a > Along(s.y, 1.235f, 0.040f, 1.30f, 0.062f, 1.38f, 0.078f, 1.45f, 0.072f, 1.50f, 0.060f)) return P(vest, 1f);
            foreach (float b in new[] { 1.375f, 1.335f, 1.295f }) if (Oval(s.h, s.y, 0f, b, 0.005f, 0.005f)) return P(fringe, 0.6f);
            return P(shirt, 1f);
        }
        if (s.y > Along(s.z, -0.05f, 1.188f, 0.10f, 1.196f))
        {
            foreach (float b in new[] { 1.222f, 1.208f }) if (s.f > 0.3f && Oval(s.a, s.y, 0.014f, b, 0.0046f, 0.0046f)) return P(Brass, 0f);
            return P(dark, 1f);
        }
        // belt, with its buckle in front
        if (s.z > 0.06f && s.f > 0f && Oval(s.h, s.y, 0.003f, 1.143f, 0.054f, 0.052f))
            return Oval(s.h, s.y, 0.003f, 1.143f, 0.046f, 0.044f) ? P(Star(s.h - 0.003f, s.y - 1.143f, 0.040f, 4, 0.34f) ? Gold : Brass, 0f) : P(C(150, 104, 58), 0f);
        if (s.y > (s.z > 0.04f ? Along(s.h, -0.17f, 1.085f, -0.11f, 1.090f, -0.09f, 1.112f, 0f, 1.085f, 0.06f, 1.104f, 0.13f, 1.117f) : 1.117f)) return P(belt, 0.3f);
        // skirt and its tassels, standing off the thighs
        if (s.y > 0.838f)
        {
            float thigh = Along(s.y, 0.84f, 0.112f, 0.95f, 0.098f);
            if (s.y < 0.955f && Oval(s.a, s.z, thigh, 0.050f, 0.096f, 0.090f)) return P(FarmerSkin, 0f);
            float top = s.z > 0.06f ? Along(s.h, -0.21f, 0.962f, -0.12f, 1.010f, -0.085f, 1.045f, 0f, 0.998f, 0.075f, 0.965f, 0.085f, 0.985f, 0.20f, 0.958f) : 0.958f;
            if (s.y > top) return P(skirt, 1f);
            float round = Mathf.Atan2(s.h, s.z - 0.03f) * 0.17f;
            return Mathf.Repeat(round, 0.014f) < 0.0026f && s.y < top - 0.012f ? P(cut, 0.6f) : P(fringe, 0.6f);
        }
        // boots, cut lower at the inside of the knee
        float axis = Along(s.y, 0.2f, 0.235f, 0.45f, 0.180f, 0.65f, 0.152f), mid = Along(s.y, 0.2f, 0.050f, 0.45f, 0.025f, 0.65f, 0.045f), turn = Round(s, axis, mid);
        float edge = 0.612f - 0.045f * Mathf.Cos((turn + 35f) * Mathf.Deg2Rad);
        if (s.y > edge) return P(FarmerSkin, 0f);
        if (s.y > edge - 0.016f) return P(fringe, 0.6f);
        if (s.y < 0.013f || (s.z < 0.012f && s.y < 0.092f)) return P(dark, 1f);
        if (s.y > 0.2f)
        {
            float r = Along(s.y, 0.2f, 0.034f, 0.45f, 0.066f), x = Mathf.DeltaAngle(30f, turn) * Mathf.Deg2Rad * r, t = (s.y - 0.26f) / 0.25f;      // a leaf up the shin
            if (t > 0f && t < 1f) { float w = 0.026f * Mathf.Sin(Mathf.Pow(t, 0.8f) * Mathf.PI); if (Mathf.Abs(x) < w) return P(Mathf.Abs(x) < w * 0.45f && t > 0.12f && t < 0.86f ? boot : light, 1f); }
            return P(boot, 1f);
        }
        if (s.y < 0.188f && s.y > 0.168f) return P(dark, 1f);              // ankle strap
        return P(boot, 1f);
    }

    // ------------------------------------------------------------------ the master

    static CharacterSkins.Paint Master(Spot s)
    {
        Color cloth = C(58, 50, 58), trousers = C(50, 43, 51), wing = C(176, 56, 62), cream = C(240, 226, 208), fold = C(206, 184, 170), shoe = C(36, 32, 38);
        if (s.y > 1.485f && s.a < 0.105f)
        {
            float rim = 1.555f - 0.36f * s.z;                              // top of the collar, higher at the back
            bool inside = Oval(s.h, s.z, 0f, -0.016f, 0.056f, 0.047f);
            if (s.y > rim + 0.004f || (inside && s.y > 1.535f))
            {
                bool ear = s.a > 0.068f && s.y < 1.704f && s.y > 1.62f && s.z > -0.062f && s.z < 0.02f;
                bool hair = !ear && (s.y > Along(s.z, -0.015f, 1.700f, 0.03f, 1.712f, 0.07f, 1.712f) || (s.z < -0.046f && s.y > 1.622f));
                return P(hair ? MasterHair : MasterSkin, 0f);
            }
            if (s.y > 1.505f)
            {
                if (s.y > rim - 0.010f || (s.z > 0.01f && s.a < 0.016f)) return P(cream, 0.35f);
                return P(cloth, 0.8f);
            }
        }
        // the sheet over the shoulders: everything above its edge, front and back, but not the arm under it
        float brink = Along(s.a, 0f, s.z > 0f ? 1.150f : 1.216f, 0.065f, s.z > 0f ? 1.215f : 1.262f, 0.155f, 1.338f, 0.325f, 1.526f);
        bool sheet = s.a < 0.34f && s.y > brink - 0.006f && (s.y > 1.483f || (s.a > 0.165f ? !Oval(s.z, s.y, -0.012f, 1.414f, 0.046f, 0.049f) : (s.y > 1.34f ? s.z > 0.02f && s.f > 0.2f : s.z > 0.060f) || s.z < -0.03f && (s.f < -0.2f || s.z < -0.064f)));
        if (sheet)
        {
            float off = (s.y - brink) * 0.69f;                             // the edge runs at about 46 degrees
            if (off < 0.013f) return P(cream, 0.35f);
            if (s.a > Along(s.y, 1.205f, 0.018f, 1.49f, 0.150f)) return P(wing, 1f);
            if (s.z > 0f && s.f > 0f)
            {
                if (s.a < 0.0065f) return P(cream, 0.35f);
                foreach (float b in new[] { 1.425f, 1.350f, 1.275f }) if ((s.a < 0.038f && Mathf.Abs(s.y - b) < 0.0052f) || Oval(s.a, s.y, 0.038f, b, 0.0085f, 0.0095f)) return P(cream, 0.35f);
            }
            return P(cloth, 0.8f);
        }
        if (s.a > 0.36f)                                                    // sleeves with two bands, hands
        {
            float end = Along(s.y, 1.375f, 0.648f, 1.435f, 0.668f, 1.47f, 0.665f) - s.a;
            if (end < 0f) return P(MasterSkin, 0f);
            return end < 0.016f || (end > 0.029f && end < 0.045f) ? P(cream, 0.35f) : P(cloth, 0.8f);
        }
        if (s.y > 1.207f) return P(cloth, 0.8f);
        // sash, its knot and its two tails
        if (s.y > 1.108f)
        {
            if (s.z > 0.06f && Oval(s.h, s.y, 0.086f, 1.152f, 0.038f, 0.040f)) return P(Oval(s.h, s.y, 0.084f, 1.155f, 0.030f, 0.032f) ? cream : fold, 0.35f);
            float tilt = s.y + 0.7f * s.h * s.z;
            return P(Mathf.Abs(tilt - 1.143f) < 0.0022f || Mathf.Abs(tilt - 1.173f) < 0.0022f ? fold : cream, 0.35f);
        }
        bool tail = (s.z > -0.004f && Within(s.h, s.y, 0.050f, 1.12f, 0.125f, 1.14f, 0.215f, 1.0f, 0.160f, 0.945f, 0.122f, 0.888f, 0.008f, 0.918f, 0.050f, 1.06f))
            || (s.z > 0.026f && Within(s.h, s.y, 0.070f, 0.92f, 0.155f, 0.955f, 0.190f, 0.800f, 0.068f, 0.690f));
        if (tail) return P(Off(s.h, s.y, 0.085f, 1.10f, 0.098f, 1.02f, 0.118f, 0.91f) < 0.0028f || Off(s.h, s.y, 0.108f, 0.89f, 0.112f, 0.79f) < 0.0028f ? fold : cream, 0.35f);
        // the skirt of the tunic, with a band along its hem
        float hem = s.z > 0.03f ? (s.h < 0f ? Along(s.h, -0.160f, 0.990f, -0.060f, 0.884f, -0.002f, 1.085f) : Along(s.h, 0.002f, 1.085f, 0.05f, 0.99f))
            : s.z > -0.02f ? 0.988f : 0.966f + 0.022f * Mathf.Clamp01(s.a / 0.10f);
        if (s.y > hem)
        {
            float off = s.z > 0.03f && s.h < 0.01f ? Off(s.h, s.y, -0.165f, 0.992f, -0.060f, 0.884f, 0f, 1.085f) : s.y - hem;
            return off < 0.012f ? P(cream, 0.35f) : P(cloth, 0.8f);
        }
        if (s.y > Along(s.z, -0.07f, 0.372f, 0f, 0.356f)) return P(trousers, 0.8f);
        // wrapped shins and slippers
        if (s.y < Along(s.a, 0.13f, 0.066f, 0.165f, 0.074f, 0.20f, 0.085f)) return P(shoe, 0.6f);
        float turn = Round(s, Along(s.y, 0.1f, 0.142f, 0.35f, 0.122f), -0.034f) / 360f, up = (s.y - 0.10f) / 0.088f;
        if (s.y > 0.102f && s.y < 0.345f && (Mathf.Abs(Mathf.Repeat(up + turn, 1f) - 0.5f) < 0.050f || Mathf.Abs(Mathf.Repeat(up - turn, 1f) - 0.5f) < 0.050f)) return P(shoe, 0.6f);
        return P(cream, 0.35f);
    }

    // ------------------------------------------------------------------ the flapper

    static readonly float[] Long = { -0.054f, 1.405f, -0.055f, 1.30f, -0.052f, 1.17f, -0.053f, 1.10f, -0.034f, 1.060f, 0.002f, 1.046f, 0.037f, 1.060f, 0.057f, 1.10f, 0.056f, 1.17f, 0.059f, 1.30f, 0.058f, 1.405f };

    static CharacterSkins.Paint Flapper(Spot s)
    {
        Color dress = C(196, 62, 78), deep = C(156, 42, 60), pale = C(244, 208, 198), feather = C(240, 138, 140), quill = C(206, 92, 104), shoe = C(176, 44, 62);
        if (s.y > 1.452f && s.a < 0.25f)
        {
            bool plume = s.y > 1.6575f || (s.h > 0.052f && s.y > 1.631f) || (s.h > 0.004f && s.h < 0.062f && s.z > 0.046f && s.y > 1.604f) || (s.h > 0.02f && s.y > 1.632f + (0.045f - s.z) * 0.55f && s.z > -0.005f);
            if (s.z > 0.05f && Oval(s.h, s.y, 0.028f, 1.602f, 0.021f, 0.021f)) return Oval(s.h, s.y, 0.028f, 1.602f, 0.009f, 0.009f) ? P(Pearl, 0f) : P(feather, 1f);
            if (plume) return P(Off(s.h, s.y, 0.032f, 1.62f, 0.028f, 1.69f, 0.065f, 1.75f, 0.15f, 1.785f) < 0.0026f || Off(s.h, s.y, 0.04f, 1.64f, 0.08f, 1.675f, 0.14f, 1.68f) < 0.0022f ? quill : feather, 1f);
            bool neck = s.y < 1.505f && Oval(s.h, s.z, 0f, -0.010f, 0.052f, 0.060f);
            bool face = s.z > 0.030f && Within(s.h, s.y, -0.110f, 1.538f, -0.056f, 1.542f, -0.030f, 1.556f, -0.011f, 1.570f, 0.010f, 1.552f, 0.022f, 1.526f, 0.018f, 1.496f, 0.016f, 1.468f, -0.010f, 1.440f, -0.058f, 1.440f, -0.085f, 1.47f, -0.110f, 1.505f);
            bool cheek = s.h < 0f && s.z > -0.028f && s.y < 1.546f && s.a < 0.102f;
            if (neck || face || cheek) return P(FlapperSkin, 0f);
            if (s.y > 1.585f)                                                // a string of pearls round the hair
            {
                int b = Bead(Mathf.Atan2(s.h, s.z) * 0.098f, s.y - 1.604f - 0.08f * s.z, 0.0122f, 0.0060f);
                if (b > 0) return Beads(b);
            }
            return P(FlapperHair, 0f);
        }
        // arms: sleeves hanging from them, bare hands with pearls at the wrist
        if ((s.a > (s.y < 1.30f ? 0.133f : 0.1165f) && s.y > 1.262f && (s.z < 0.07f || s.a > 0.16f)) || (s.a > 0.24f && s.y > 0.45f))
        {
            if (s.y > 1.352f || (s.a > 0.612f && s.y > 1.29f))
            {
                if (s.a > 0.621f && s.a < 0.659f && (s.y < 1.418f)) return Beads(Bead(Mathf.Atan2(s.z, s.y - 1.362f) * 0.045f, Mathf.Repeat(s.a - 0.621f, 0.0127f) - 0.00635f, 0.0127f, 0.0074f) == 1 ? 1 : 2);
                if (s.a > Along(s.y, 1.355f, 0.530f, 1.40f, 0.556f)) return P(FlapperSkin, 0f);
            }
            return P(pale, 0.7f);
        }
        if (s.y > 1.15f)
        {
            bool ahead = s.z > 0.02f && s.f > 0.25f;
            if (s.y > 1.405f && s.a < 0.06f)                                 // close round the neck
            {
                int b = Bead(Mathf.Atan2(s.h, s.z + 0.004f) * 0.050f, s.y - (1.432f - 0.10f * s.z), 0.0125f, 0.0062f);
                if (b > 0) return Beads(b);
            }
            if (ahead)
            {
                int b = Strand(s.h, s.y, 0.0125f, 0.0062f, Long);
                if (b == 0) b = Strand(s.h, s.y, 0.0118f, 0.0058f, -0.040f, 1.405f, -0.040f, 1.28f, -0.036f, 1.20f, -0.020f, 1.165f, 0.002f, 1.155f, 0.024f, 1.165f, 0.040f, 1.20f, 0.044f, 1.28f, 0.044f, 1.405f);
                if (b == 0) b = Strand(s.h, s.y, 0.0118f, 0.0058f, -0.040f, 1.410f, -0.030f, 1.385f, 0.001f, 1.370f, 0.032f, 1.385f, 0.042f, 1.410f);
                if (b > 0) return Beads(b);
            }
            // bare shoulders; a low neck in front and behind, held by two straps
            bool side = s.a > Along(s.y, 1.28f, 0.140f, 1.315f, 0.104f, 1.35f, 0.086f, 1.42f, 0.084f);
            float low = s.z > 0f ? Along(s.a, 0f, 1.315f, 0.03f, 1.335f, 0.056f, 1.40f, 0.062f, 1.46f) : Along(s.a, 0f, 1.265f, 0.03f, 1.315f, 0.056f, 1.40f, 0.062f, 1.46f);
            if (side || s.y > low) return P(FlapperSkin, 0f);
            return P(s.y < 1.166f ? deep : dress, 1f);
        }
        if (s.z > 0.06f && s.f > 0.25f && s.y > 1.03f)                      // the long strands go on below the waist
        {
            int b = Strand(s.h, s.y, 0.0125f, 0.0062f, Long);
            if (b > 0) return Beads(b);
        }
        // legs under the hem, which hangs lower on one side
        float leg = Along(s.y, 0.2f, 0.205f, 0.4f, 0.160f, 0.6f, 0.130f), wide = Along(s.y, 0.2f, 0.040f, 0.4f, 0.062f, 0.6f, 0.076f), deepness = Along(s.y, 0.2f, 0.045f, 0.4f, 0.056f, 0.5f, 0.071f);
        if (s.y > 0.245f)
        {
            bool bare = s.y < (s.h < 0f ? Along(s.h, -0.2f, 0.583f, -0.14f, 0.60f) : s.z < 0.01f && s.a < 0.168f ? 0.59f : 0.462f) && Oval(s.a, s.z, leg, 0.001f, wide, deepness);
            return bare ? P(FlapperSkin, 0f) : P(dress, 1f);
        }
        if (s.y > 0.163f && s.y < 0.184f) return P(shoe, 1f);               // ankle strap
        if (s.y >= 0.184f) return P(FlapperSkin, 0f);
        return Within(s.a, s.y, 0.150f, 0.17f, 0.262f, 0.17f, 0.300f, 0.064f, 0.286f, 0.040f, 0.262f, 0.044f, 0.222f, 0.092f, 0.200f, 0.150f) ? P(FlapperSkin, 0f) : P(shoe, 1f);
    }

    // ------------------------------------------------------------------ the ranger

    static CharacterSkins.Paint Ranger(Spot s)
    {
        Color jacket = C(180, 52, 54), cream = C(242, 222, 200), shirt = C(232, 206, 190), tie = C(120, 26, 34), leather = C(96, 58, 42), tan = C(146, 92, 62), trousers = C(182, 148, 118), patch = C(156, 120, 94), sole = C(50, 34, 32);
        if (s.y > 1.572f && s.a < 0.13f)
        {
            if (s.y > 1.619f || Oval(s.h, s.z, 0f, -0.012f, 0.072f, 0.076f) || (s.z > 0.055f && s.y > 1.590f) || (s.z > 0.01f && s.y > 1.596f && s.a < 0.070f))
            {
                bool ear = s.a > 0.064f && s.y < 1.717f && s.z > -0.052f && s.z < 0.004f;
                bool hair = !ear && s.y > 1.650f && !(s.z > 0.030f && s.y < Along(s.h, -0.066f, 1.708f, -0.058f, 1.740f, -0.040f, 1.749f, 0.020f, 1.755f, 0.050f, 1.750f, 0.060f, 1.735f, 0.070f, 1.70f)) && !(s.z > Along(s.y, 1.56f, -0.05f, 1.64f, -0.046f, 1.66f, -0.009f, 1.70f, -0.007f, 1.726f, 0.016f, 1.745f, 0.042f, 1.756f, 0.068f) && s.y < 1.757f);
                return P(hair ? RangerHair : RangerSkin, 0f);
            }
            if (s.z < 0.03f || s.a > 0.062f) return P(cream, 1f);            // the jacket's collar goes round the neck
            return P(shirt, 1f);
        }
        if (s.a > 0.757f) return P(leather, 0.35f);
        if (s.a > 0.680f) return P(tan, 0.35f);
        if (s.y < 0.040f) return P(sole, 0.35f);
        if (s.y < 0.154f) return P(leather, 0.35f);
        if (s.y < 0.242f) return P(tan, 0.35f);
        bool pouch = s.z > 0.012f && s.a > 0.100f && s.a < 0.25f;
        if (s.y < (pouch ? 1.086f : 1.104f))
        {
            bool knee = s.z > 0.055f && s.f > 0.1f && Within(s.a, s.y, 0.265f, 0.665f, 0.192f, 0.575f, 0.100f, 0.640f, 0.112f, 0.53f, 0.186f, 0.385f, 0.232f, 0.50f);
            return P(knee ? patch : trousers, 0.6f);
        }
        if (s.y < 1.205f && s.a < 0.25f)
        {
            if (s.z > 0.06f && s.a < 0.056f) return P(Star(s.h, s.y - 1.148f, 0.037f, 5, 0.42f) ? Gold : Brass, 0f);
            return P(pouch ? tan : leather, 0.35f);
        }
        if (s.z < 0.005f || s.f < -0.15f) return P(jacket, 1f);
        if (Oval(s.h, s.y, 0.138f, 1.446f, 0.036f, 0.038f)) return P(Star(s.h - 0.138f, s.y - 1.446f, 0.026f, 5, 0.42f) ? Gold : Brass, 0f);
        if (Within(s.a, s.y, 0f, 1.57f, 0.020f, 1.57f, 0.014f, 1.528f, 0.022f, 1.51f, 0.032f, 1.435f, 0.016f, 1.405f, 0f, 1.405f)) return P(s.y > 1.526f ? C(142, 36, 44) : tie, 1f);
        // the shirt between the lapels
        float open = Along(s.y, 1.20f, 0.066f, 1.31f, 0.050f, 1.40f, 0.052f, 1.49f, 0.068f, 1.55f, 0.078f, 1.60f, 0.066f);
        if (s.a < open) return P(shirt, 1f);
        if (Within(s.a, s.y, 0.05f, 1.62f, 0.10f, 1.605f, 0.145f, 1.585f, 0.152f, 1.540f, 0.250f, 1.548f, 0.205f, 1.465f, 0.105f, 1.335f, 0.060f, 1.285f, 0.04f, 1.31f)) return P(cream, 1f);
        return P(jacket, 1f);
    }
    // ------------------------------------------------------------------ the faces

    /// <summary>A simple face. Places are in the sculpt's 0.2 mm steps: (500, 500) is the middle of the body at height y0, y downwards.</summary>
    internal class Face
    {
        public float y0;
        public Vector2 left, right;                               // eyes (as the viewer sees them)
        public Vector2 wide = new Vector2(88, 88);                 // half their width
        public float open = 0.5f, slant = 6f, lash = 0.13f, wing;       // height and lid line against the half width; degrees the outer corner is up
        public Color iris, brow, lip, skin;
        public float[] browLeft, browRight; public float browWide = 26f;
        public Vector2 nose; public float noseWide = 60f;
        public Vector2 mouth; public float mouthLeft = 90f, mouthRight = 90f, smile = 12f, lips;
        public float blush;

        Vector2 Px(Vector2 q) => new Vector2(q.x / 0.0002f + 500f, (y0 - q.y) / 0.0002f + 500f);

        /// <summary>q: the place on the head seen from the front, in metres. False where there is only skin.</summary>
        public bool At(Vector2 metres, out Color c)
        {
            var q = Px(metres);
            c = skin;
            if (Eye(q, left, wide.x, -1f, ref c) || Eye(q, right, wide.y, 1f, ref c)) return true;
            if (Curve(browLeft, q) || Curve(browRight, q)) { c = brow; return true; }
            if (Mouth(q, ref c)) return true;
            // under the nose: one soft stroke
            {
                float u = (q.x - nose.x) / noseWide, v = q.y - nose.y;
                if (Mathf.Abs(u) < 1f && v > -18f * u * u && v < 15f * (1f - u * u) - 18f * u * u * 0.6f) { c = Color.Lerp(skin, C(120, 52, 44), 0.42f); return true; }
            }
            if (blush > 0f)
                foreach (float s in new[] { -1f, 1f })
                {
                    var e = s < 0f ? left : right;
                    float d = new Vector2((q.x - e.x - s * 22f) / 95f, (q.y - e.y - 150f) / 62f).magnitude;
                    if (d < 1f) { c = Color.Lerp(skin, C(226, 96, 84), blush * Mathf.SmoothStep(1f, 0f, d)); return true; }
                }
            return false;
        }

        bool Curve(float[] v, Vector2 q)
        {
            if (v == null) return false;
            Vector2 a = new Vector2(v[0], v[1]), b = new Vector2(v[2], v[3]), e = new Vector2(v[4], v[5]);
            float best = 9999f, at = 0f;
            for (int i = 0; i <= 24; i++)
            {
                float t = i / 24f; var p = Vector2.Lerp(Vector2.Lerp(a, b, t), Vector2.Lerp(b, e, t), t);
                float d = (p - q).magnitude; if (d < best) { best = d; at = t; }
            }
            return best < browWide * 0.5f * Mathf.Lerp(1f, 0.25f, at * at);       // full at the nose, thin at the end
        }

        bool Eye(Vector2 q, Vector2 at, float w, float side, ref Color c)
        {
            float a = slant * Mathf.Deg2Rad; var d = (q - at) / w; d.x *= side; d.y = -d.y;            // x outwards, y up
            d = new Vector2(d.x * Mathf.Cos(a) + d.y * Mathf.Sin(a), d.y * Mathf.Cos(a) - d.x * Mathf.Sin(a));
            float k = Mathf.Max(0f, 1f - d.x * d.x), top = open * Mathf.Pow(k, 0.62f), low = -open * 0.62f * Mathf.Pow(k, 0.8f);
            if (Mathf.Abs(d.x) < 1f && d.y < top && d.y > low)
            {
                var i = d - new Vector2(0f, open * 0.14f); float r = open * 0.86f;
                if ((i - new Vector2(side * -0.13f, 0.17f)).magnitude < r * 0.24f) c = C(255, 252, 246);
                else if (i.magnitude < r * 0.5f) c = C(26, 16, 18);
                else if (i.magnitude < r) c = iris;
                else c = d.y > top - 0.10f ? C(206, 190, 182) : C(246, 240, 232);
                return true;
            }
            // the upper lid, heavier towards the outside, with a flick for those who wear one
            float x = Mathf.Clamp(d.x, -1f, 1f), thick = lash * Mathf.Lerp(0.55f, 1.35f, (d.x + 1f) / 2f);
            bool lid = Mathf.Abs(d.x) < 1.04f && d.y >= open * Mathf.Pow(Mathf.Max(0f, 1f - x * x), 0.62f) - 0.03f && d.y < open * Mathf.Pow(Mathf.Max(0f, 1f - x * x * 0.94f), 0.62f) + thick;
            if (wing > 0f && d.x > 0.72f && d.x < 1f + wing) { float t = (d.x - 0.72f) / (0.28f + wing), mid = Mathf.Lerp(0.12f, 0.10f + wing * 0.9f, t); lid |= Mathf.Abs(d.y - mid) < 0.16f * (1f - t); }
            if (lid) { c = C(38, 22, 24); return true; }
            if (Mathf.Abs(d.x) < 0.9f && d.y <= low && d.y > low - 0.045f) { c = Color.Lerp(skin, C(70, 30, 30), 0.55f); return true; }
            return false;
        }

        bool Mouth(Vector2 q, ref Color c)
        {
            float s = (q.x - mouth.x) / (q.x < mouth.x ? mouthLeft : mouthRight);
            if (Mathf.Abs(s) > 1.05f) return false;
            float line = mouth.y - smile * s * s, v = q.y - line, e = Mathf.Max(0f, 1f - s * s);          // v: down from where the lips meet
            float half = Mathf.Lerp(3.2f, 4.6f, e);
            if (Mathf.Abs(v) < half) { c = Color.Lerp(lip, C(46, 16, 20), 0.72f); return true; }
            if (lips <= 0f)                                                                               // no lips drawn: only a hint of shade below
            {
                if (Mathf.Abs(s) < 0.5f && v > 26f && v < 26f + 9f * (1f - 4f * s * s)) { c = Color.Lerp(skin, C(120, 52, 44), 0.25f); return true; }
                return false;
            }
            float up = lips * Mathf.Pow(e, 0.85f) * (1f - 0.26f * Mathf.Exp(-s * s * 60f)), down = lips * 1.25f * Mathf.Pow(e, 0.6f);
            if (v < 0f && v > -up) { c = lip; return true; }
            if (v > 0f && v < down) { c = Color.Lerp(lip, C(255, 190, 176), new Vector2((s + 0.1f) / 0.36f, (v - down * 0.45f) / (down * 0.24f)).sqrMagnitude < 1f ? 0.34f : 0.10f); return true; }
            return false;
        }
    }

    static Vector2 V(float x, float y) => new Vector2(x, y);
    public static readonly Dictionary<string, Face> Faces = new Dictionary<string, Face>
    {
        ["farmer"] = new Face
        {
            y0 = 1.60f, left = V(302, 258), right = V(698, 256), wide = V(96, 96), open = 0.50f, slant = 8f, wing = 0.34f, iris = C(74, 120, 116), brow = C(128, 74, 42), skin = FarmerSkin,
            browLeft = new float[] { 424, 160, 300, 96, 190, 152 }, browRight = new float[] { 576, 160, 700, 96, 810, 152 }, browWide = 25f,
            nose = V(496, 440), noseWide = 56f, mouth = V(500, 560), mouthLeft = 118f, mouthRight = 118f, smile = 22f, lips = 25f, lip = C(198, 44, 46), blush = 0.34f
        },
        ["flapper"] = new Face
        {
            y0 = 1.50f, left = V(166, 388), right = V(448, 380), wide = V(62, 80), open = 0.46f, slant = 7f, wing = 0.36f, lash = 0.17f, iris = C(96, 66, 44), brow = C(48, 28, 32), skin = FlapperSkin,
            browLeft = new float[] { 216, 318, 150, 278, 92, 318 }, browRight = new float[] { 340, 316, 440, 258, 542, 304 }, browWide = 17f,
            nose = V(272, 512), noseWide = 40f, mouth = V(308, 590), mouthLeft = 54f, mouthRight = 70f, smile = 5f, lips = 22f, lip = C(138, 24, 44), blush = 0.36f
        },
        ["master"] = new Face
        {
            y0 = 1.62f, left = V(328, 360), right = V(688, 358), wide = V(84, 84), open = 0.36f, slant = 8f, iris = C(84, 54, 36), brow = MasterHair, skin = MasterSkin,
            browLeft = new float[] { 430, 306, 330, 232, 226, 252 }, browRight = new float[] { 584, 306, 684, 232, 788, 252 }, browWide = 36f,
            nose = V(504, 540), noseWide = 52f, mouth = V(505, 640), mouthLeft = 84f, mouthRight = 84f, smile = -7f, lip = C(150, 82, 66)
        },
        ["ranger"] = new Face
        {
            y0 = 1.68f, left = V(342, 430), right = V(650, 430), wide = V(76, 76), open = 0.46f, slant = 2f, iris = C(70, 112, 150), brow = C(62, 38, 30), skin = C(220, 156, 122),
            browLeft = new float[] { 440, 362, 340, 306, 242, 356 }, browRight = new float[] { 552, 362, 652, 306, 750, 356 }, browWide = 34f,
            nose = V(498, 552), noseWide = 58f, mouth = V(500, 676), mouthLeft = 104f, mouthRight = 118f, smile = 20f, lip = C(150, 78, 62)
        }
    };
}