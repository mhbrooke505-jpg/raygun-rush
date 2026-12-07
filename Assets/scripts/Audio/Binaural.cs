using UnityEngine;

/// <summary>
/// A model of the listener's head (after Brown and Duda's structural model of how the head and ears
/// filter sound) that turns one mono sound into what each ear hears from a given direction:
///  - the far ear hears it later, by up to 0.66 ms for a sound straight to one side;
///  - the head shadows the far ear's treble, and the near ear's treble is lifted;
///  - the outer ears dull a sound from behind, and brighten one from above.
/// Together these let you hear on headphones whether a sound is left or right, in front or behind,
/// above or below. A sound straight ahead passes through unchanged (two samples late).
/// The game thread aims it (Aim, then Restart for a new sound); the audio thread runs Process on each
/// block and glides to the new direction across the block, so turning never clicks.
/// </summary>
public sealed class Binaural
{
    public const float HeadRadius = 0.0875f;   // metres
    public const float SpeedOfSound = 343f;
    /// <summary>The far ear's lag for a sound straight to one side, in seconds (about 0.66 ms).</summary>
    public static readonly float MaxLag = HeadRadius / SpeedOfSound * (1f + Mathf.PI / 2f);

    const float ShadowMin = 0.1f;      // the far ear's treble at its most shadowed (-20 dB)
    const float ShadowAngle = 150f;    // where that is, in degrees from the ear's own axis
    const float NearEarMax = 2f;       // the near ear's treble lift, at most (+6 dB)
    const float LevelSpread = 0.12f;   // a little level difference at all frequencies too (about 2 dB side to side)
    const int RingSize = 256;          // delay line: covers the lag at up to 192 kHz
    const int RingMask = RingSize - 1;
    /// <summary>Samples every sound is held back, so the interpolator reads only what has been written.</summary>
    public const float BaseDelay = 2f;

    static readonly float frontShadow = Shadow(90f);

    readonly float rate;
    readonly float shC0, shC1, shA1;           // head shadow: first-order treble shelf
    readonly float bpB0, bpB2, bpA1, bpA2;     // band-pass at 4 kHz (front and back)
    readonly float hpB0, hpA1;                 // first-order high-pass at 5 kHz (behind, above, below)

    // Targets, written by the game thread
    float tLagL, tLagR, tShadowL, tShadowR, tGainL, tGainR, tBand, tTreble;
    volatile bool restart;

    // Glided values, delay line and filter state: audio thread only
    float lagL, lagR, shadowL, shadowR, gainL, gainR, band, treble;
    readonly float[] ring = new float[RingSize];
    int write;
    float bx1, bx2, by1, by2, hx1, hy1, lx1, ly1, rx1, ry1;

    /// <summary>Channels in the last block processed (0 before the first). The model needs two.</summary>
    public int SeenChannels { get; private set; }

    public Binaural(int sampleRate)
    {
        rate = Mathf.Max(8000, sampleRate);

        // Head shadow H(s) = (a s + b) / (s + b), b = 2c / r (bilinear transform, K = 2 fs). The treble gain is a,
        // the bass gain 1. Written as c0 (x + x1) + c1 a (x - x1) - a1 y1 so a can glide sample by sample.
        float b = 2f * SpeedOfSound / HeadRadius, k = 2f * rate;
        shC0 = b / (k + b);
        shC1 = k / (k + b);
        shA1 = (b - k) / (k + b);

        // Band-pass (0 dB at its centre), 4 kHz, Q 1: the outer ear's front/back band
        float w0 = 2f * Mathf.PI * Mathf.Min(4000f, rate * 0.4f) / rate;
        float al = Mathf.Sin(w0) / 2f;
        float a0 = 1f + al;
        bpB0 = al / a0;
        bpB2 = -al / a0;
        bpA1 = -2f * Mathf.Cos(w0) / a0;
        bpA2 = (1f - al) / a0;

        // First-order high-pass at 5 kHz: x + g * hp(x) is a treble shelf of gain 1 + g
        float t = Mathf.Tan(Mathf.PI * Mathf.Min(5000f, rate * 0.4f) / rate);
        hpB0 = 1f / (1f + t);
        hpA1 = (t - 1f) / (1f + t);

        Aim(Vector3.forward, 10f);
        Restart();
    }

    /// <summary>Brown and Duda's head shadow: treble gain at an ear for a sound this many degrees from the ear's axis.</summary>
    static float Shadow(float degrees)
    {
        return (1f + ShadowMin / 2f) + (1f - ShadowMin / 2f) * Mathf.Cos(degrees / ShadowAngle * Mathf.PI);
    }

    /// <summary>How late a sound this far (radians) from an ear's axis reaches that ear, in seconds (Woodworth's sphere).</summary>
    static float Lag(float theta)
    {
        float t = HeadRadius / SpeedOfSound;
        return theta < Mathf.PI / 2f ? t * (1f - Mathf.Cos(theta)) : t * (1f + theta - Mathf.PI / 2f);
    }

    static float Db(float db) { return Mathf.Pow(10f, db / 20f); }

    /// <summary>
    /// Points the model at a sound: its direction in the listener's own space (x right, y up, z forward)
    /// and its distance in metres. Game thread; takes effect over the next block.
    /// </summary>
    public void Aim(Vector3 local, float distance)
    {
        float m = local.magnitude;
        Vector3 d = m > 1e-4f ? local / m : Vector3.forward;
        // Right on top of you a sound has no clear direction: the cues fade out over the last metre
        float w = Mathf.Clamp01((distance - 0.25f) / 0.75f);

        // Only the far ear is held back (by the difference), so the near ear, and a sound straight ahead, pass untouched
        float thetaR = Mathf.Acos(Mathf.Clamp(d.x, -1f, 1f));
        float thetaL = Mathf.PI - thetaR;
        float rightLag = Lag(thetaR), leftLag = Lag(thetaL), first = Mathf.Min(rightLag, leftLag);
        tLagR = BaseDelay + (rightLag - first) * rate * w;
        tLagL = BaseDelay + (leftLag - first) * rate * w;
        tShadowR = Mathf.Lerp(1f, Mathf.Min(NearEarMax, Shadow(thetaR * Mathf.Rad2Deg) / frontShadow), w);
        tShadowL = Mathf.Lerp(1f, Mathf.Min(NearEarMax, Shadow(thetaL * Mathf.Rad2Deg) / frontShadow), w);
        tGainR = 1f + LevelSpread * d.x * w;
        tGainL = 1f - LevelSpread * d.x * w;

        // Outer ears: from behind less 4 kHz presence and treble; from above more treble, from below less
        float back = Mathf.Max(0f, -d.z) * w, up = Mathf.Max(0f, d.y) * w, down = Mathf.Max(0f, -d.y) * w;
        tBand = Db(-5f * back) - 1f;
        tTreble = Db(-6f * back + 4f * up - 5f * down) - 1f;
    }

    /// <summary>A new sound starts: jump straight to the aimed direction and forget the last sound. Game thread.</summary>
    public void Restart() { restart = true; }

    /// <summary>Audio thread: replaces the (upmixed mono) block with the two ears' signals.</summary>
    public void Process(float[] data, int channels)
    {
        SeenChannels = channels;
        if (channels < 2 || data == null) return;
        int frames = data.Length / channels;
        if (frames <= 0) return;

        if (restart)
        {
            restart = false;
            lagL = tLagL; lagR = tLagR;
            shadowL = tShadowL; shadowR = tShadowR;
            gainL = tGainL; gainR = tGainR;
            band = tBand; treble = tTreble;
            System.Array.Clear(ring, 0, RingSize);
            bx1 = bx2 = by1 = by2 = hx1 = hy1 = lx1 = ly1 = rx1 = ry1 = 0f;
        }

        float inv = 1f / frames;
        float dLagL = (tLagL - lagL) * inv, dLagR = (tLagR - lagR) * inv;
        float dShL = (tShadowL - shadowL) * inv, dShR = (tShadowR - shadowR) * inv;
        float dGainL = (tGainL - gainL) * inv, dGainR = (tGainR - gainR) * inv;
        float dBand = (tBand - band) * inv, dTreble = (tTreble - treble) * inv;

        for (int f = 0, i = 0; f < frames; f++, i += channels)
        {
            lagL += dLagL; lagR += dLagR;
            shadowL += dShL; shadowR += dShR;
            gainL += dGainL; gainR += dGainR;
            band += dBand; treble += dTreble;

            float x = 0.5f * (data[i] + data[i + 1]);

            // Outer ears, the same for both: the 4 kHz band, then the treble shelf
            float bp = bpB0 * x + bpB2 * bx2 - bpA1 * by1 - bpA2 * by2;
            bx2 = bx1; bx1 = x; by2 = by1; by1 = bp;
            float y = x + band * bp;
            float hp = hpB0 * (y - hx1) - hpA1 * hy1;
            hx1 = y; hy1 = hp;
            ring[write] = y + treble * hp;

            // Each ear hears it at its own moment, then through the head's shadow
            float l = Read(lagL), r = Read(lagR);
            write = (write + 1) & RingMask;
            float outL = shC0 * (l + lx1) + shC1 * shadowL * (l - lx1) - shA1 * ly1;
            lx1 = l; ly1 = outL;
            float outR = shC0 * (r + rx1) + shC1 * shadowR * (r - rx1) - shA1 * ry1;
            rx1 = r; ry1 = outR;

            data[i] = outL * gainL;
            data[i + 1] = outR * gainR;
            for (int c = 2; c < channels; c++) data[i + c] = 0f;
        }

        // Settle: no denormals as a sound dies away, and never a stuck NaN
        if (float.IsNaN(ly1) || float.IsNaN(ry1) || float.IsNaN(by1) || float.IsNaN(hy1)
            || float.IsInfinity(ly1) || float.IsInfinity(ry1) || float.IsInfinity(by1) || float.IsInfinity(hy1))
        {
            System.Array.Clear(ring, 0, RingSize);
            bx1 = bx2 = by1 = by2 = hx1 = hy1 = lx1 = ly1 = rx1 = ry1 = 0f;
        }
        if (Mathf.Abs(by1) < 1e-20f) by1 = 0f;
        if (Mathf.Abs(by2) < 1e-20f) by2 = 0f;
        if (Mathf.Abs(hy1) < 1e-20f) hy1 = 0f;
        if (Mathf.Abs(ly1) < 1e-20f) ly1 = 0f;
        if (Mathf.Abs(ry1) < 1e-20f) ry1 = 0f;
    }

    /// <summary>The delay line, this many samples back (fractional: 4-point Hermite interpolation).</summary>
    float Read(float delay)
    {
        float pos = write - delay + RingSize;
        int i = (int)pos;
        float f = pos - i;
        float xm1 = ring[(i - 1) & RingMask], x0 = ring[i & RingMask], x1 = ring[(i + 1) & RingMask], x2 = ring[(i + 2) & RingMask];
        float c1 = 0.5f * (x1 - xm1);
        float c2 = xm1 - 2.5f * x0 + 2f * x1 - 0.5f * x2;
        float c3 = 0.5f * (x2 - xm1) + 1.5f * (x0 - x1);
        return ((c3 * f + c2) * f + c1) * f + x0;
    }
}
