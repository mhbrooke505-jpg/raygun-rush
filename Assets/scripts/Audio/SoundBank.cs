using System.Collections.Generic;
using UnityEngine;

public enum SfxId
{
    // Weapons
    Shotgun, ShotgunDouble, RayShot, RocketLaunch, RocketMotor,
    GrenadePin, GrenadeBounce, KunaiThrow, KunaiThunk, KunaiFlesh, CigFlick, Smoke,
    Swing, PitchforkSwing, FanSnap, Punch, Stab, Slap,
    // Handling
    Reload, ShotgunReload, RocketReload, RayReload, GrenadeReload, Equip, DryFire, Cloth,
    // Blasts and impacts
    Explosion, GasBlast, CigPop, GasHiss, BulletImpact, RayImpact,
    // Feedback
    HitTick, KillConfirm, Hurt, Thud, EarRing, Heartbeat,
    // Movement
    Footstep, Jump, Land, Charge,
    // Menus
    UiHover, UiClick,
}

/// <summary>How a sound is mixed: takes to pick from, loudness, how far it carries, whether it loops.</summary>
public struct SfxInfo
{
    public int variants;
    public float gain, minDistance, maxDistance;
    public bool loop;
}

/// <summary>
/// The game's sounds. Real recordings come first: every clip in Resources/Sfx/&lt;SfxId&gt;/ is a take of that
/// sound (12-gauge shotguns, military explosions and a rocket launch, a high-voltage arc, a Zippo, boots on
/// concrete and so on; see Audio/SOUND_CREDITS.md). A sound with no recordings is synthesized once at
/// startup instead, aiming for the real thing: gunshots built from a muzzle crack, a gas "body", a low thump
/// and the echo off the surroundings; explosions with a shock front, sub boom, rolling rumble and falling
/// debris; metal and wood modelled as ringing modes. Most sounds have a few takes so repeats don't sound
/// mechanical. Synthesized takes come from a fixed seed, so they are the same every run.
/// </summary>
public static class SoundBank
{
    public const int Rate = 44100;
    /// <summary>Recordings live in Resources/&lt;RecordedFolder&gt;/&lt;SfxId&gt;/.</summary>
    public const string RecordedFolder = "Sfx";
    static readonly Dictionary<int, AudioClip> clips = new Dictionary<int, AudioClip>();
    static readonly Dictionary<SfxId, AudioClip[]> recorded = new Dictionary<SfxId, AudioClip[]>();
    static readonly SfxId[] all = (SfxId[])System.Enum.GetValues(typeof(SfxId));

    public static SfxId[] All { get { return all; } }

    // ================================================================== mixing
    static SfxInfo I(int variants, float gain, float min = 2f, float max = 30f, bool loop = false)
    {
        return new SfxInfo { variants = variants, gain = gain, minDistance = min, maxDistance = max, loop = loop };
    }

    public static SfxInfo Info(SfxId id)
    {
        switch (id)
        {
            case SfxId.Shotgun: return I(3, 1f, 8f, 230f);
            case SfxId.ShotgunDouble: return I(2, 1f, 9f, 260f);
            case SfxId.RayShot: return I(3, 0.95f, 5f, 150f);   // the recorded arc is all sharp crackle
            case SfxId.RocketLaunch: return I(2, 1f, 8f, 220f);
            case SfxId.RocketMotor: return I(1, 0.5f, 4f, 110f, true);
            case SfxId.GrenadePin: return I(1, 0.6f, 2f, 30f);
            case SfxId.GrenadeBounce: return I(3, 0.55f, 3f, 50f);
            case SfxId.KunaiThrow: return I(2, 0.4f, 2f, 30f);
            case SfxId.KunaiThunk: return I(2, 0.65f, 3f, 45f);
            case SfxId.KunaiFlesh: return I(2, 0.6f, 3f, 40f);
            case SfxId.CigFlick: return I(1, 0.4f, 2f, 25f);
            case SfxId.Smoke: return I(1, 0.85f, 2f, 22f);   // the recorded Zippo is mostly sharp clicks
            case SfxId.Swing: return I(3, 0.45f, 2f, 28f);
            case SfxId.PitchforkSwing: return I(2, 0.55f, 2f, 32f);
            case SfxId.FanSnap: return I(2, 0.6f, 2f, 32f);
            case SfxId.Punch: return I(3, 0.8f, 3f, 40f);
            case SfxId.Stab: return I(2, 0.75f, 3f, 40f);
            case SfxId.Slap: return I(2, 0.7f, 3f, 40f);
            case SfxId.Reload: return I(1, 0.5f, 2f, 25f);
            case SfxId.ShotgunReload: return I(1, 0.8f, 2f, 25f);   // recorded clicks: peaky, so they need more gain
            case SfxId.RocketReload: return I(1, 0.6f, 2f, 25f);
            case SfxId.RayReload: return I(1, 0.55f, 2f, 25f);
            case SfxId.GrenadeReload: return I(1, 0.55f, 2f, 25f);
            case SfxId.Equip: return I(2, 0.45f, 2f, 25f);
            case SfxId.DryFire: return I(1, 0.5f, 2f, 20f);
            case SfxId.Cloth: return I(2, 0.35f, 2f, 20f);
            case SfxId.Explosion: return I(2, 1f, 10f, 300f);
            case SfxId.GasBlast: return I(2, 0.9f, 8f, 200f);
            case SfxId.CigPop: return I(2, 0.75f, 5f, 120f);
            case SfxId.GasHiss: return I(1, 0.45f, 3f, 45f, true);
            case SfxId.BulletImpact: return I(4, 0.45f, 2f, 55f);
            case SfxId.RayImpact: return I(2, 0.4f, 2f, 50f);
            case SfxId.HitTick: return I(1, 0.6f);
            case SfxId.KillConfirm: return I(1, 0.8f);
            case SfxId.Hurt: return I(3, 0.8f);
            case SfxId.Thud: return I(2, 0.8f, 3f, 45f);
            case SfxId.EarRing: return I(1, 0.2f);
            case SfxId.Heartbeat: return I(1, 0.7f);
            case SfxId.Footstep: return I(4, 0.32f, 2f, 34f);
            case SfxId.Jump: return I(2, 0.3f, 2f, 30f);
            case SfxId.Land: return I(2, 0.5f, 2f, 38f);
            case SfxId.Charge: return I(1, 0.85f, 4f, 70f);
        }
        return I(1, 1f);
    }

    // ================================================================== clips
    /// <summary>The recorded takes of a sound, in name order (empty when it has none, so it is synthesized).</summary>
    public static AudioClip[] Recorded(SfxId id)
    {
        AudioClip[] r;
        if (recorded.TryGetValue(id, out r) && System.Array.TrueForAll(r, c => c != null)) return r;
        r = Resources.LoadAll<AudioClip>(RecordedFolder + "/" + id);
        System.Array.Sort(r, (a, b) => string.CompareOrdinal(a.name, b.name));
        recorded[id] = r;
        return r;
    }

    public static bool IsRecorded(SfxId id) { return Recorded(id).Length > 0; }

    /// <summary>How many takes there are to pick from: the recordings, or else the synthesized variants.</summary>
    public static int Takes(SfxId id)
    {
        int n = Recorded(id).Length;
        return n > 0 ? n : Mathf.Max(1, Info(id).variants);
    }

    public static AudioClip Get(SfxId id) { return Get(id, 0); }

    public static AudioClip Get(SfxId id, int variant)
    {
        AudioClip[] rec = Recorded(id);
        if (rec.Length > 0)
        {
            AudioClip rc = rec[Mathf.Clamp(variant, 0, rec.Length - 1)];
            if (rc.loadState == AudioDataLoadState.Unloaded) rc.LoadAudioData();
            return rc;
        }

        SfxInfo info = Info(id);
        variant = Mathf.Clamp(variant, 0, Mathf.Max(1, info.variants) - 1);
        int key = (int)id * 16 + variant;
        AudioClip c;
        if (clips.TryGetValue(key, out c) && c != null) return c;
        float[] d = Synthesize(id, variant);
        Normalize(d, 0.9f);
        c = AudioClip.Create("sfx_" + id + "_" + variant, d.Length, 1, Rate, false);
        c.SetData(d, 0);
        c.hideFlags = HideFlags.DontSave;
        clips[key] = c;
        return c;
    }

    /// <summary>The raw samples of one synthesized take of a sound (the fallback; also used by the self-test).</summary>
    public static float[] Synthesize(SfxId id, int variant = 0)
    {
        System.Random r = new System.Random(1951 + (int)id * 7919 + variant * 104729);
        float[] d = Build(id, variant, r);
        if (!Info(id).loop) RemoveDc(d);
        return d;
    }

    static float[] Build(SfxId id, int v, System.Random r)
    {
        switch (id)
        {
            case SfxId.Shotgun: return Shotgun(r, v, false);
            case SfxId.ShotgunDouble: return Shotgun(r, v, true);
            case SfxId.RayShot: return RayShot(r, v);
            case SfxId.RocketLaunch: return RocketLaunch(r, v);
            case SfxId.RocketMotor: return RocketMotor(r);
            case SfxId.GrenadePin: return GrenadePin(r);
            case SfxId.GrenadeBounce: return GrenadeBounce(r, v);
            case SfxId.KunaiThrow: return KunaiThrow(r, v);
            case SfxId.KunaiThunk: return KunaiThunk(r, v);
            case SfxId.KunaiFlesh: return KunaiFlesh(r, v);
            case SfxId.CigFlick: return CigFlick(r);
            case SfxId.Smoke: return Smoke(r);
            case SfxId.Swing: return Swing(r, v);
            case SfxId.PitchforkSwing: return PitchforkSwing(r, v);
            case SfxId.FanSnap: return FanSnap(r, v);
            case SfxId.Punch: return Punch(r, v);
            case SfxId.Stab: return Stab(r, v);
            case SfxId.Slap: return Slap(r, v);
            case SfxId.Reload: return Reload(r);
            case SfxId.ShotgunReload: return ShotgunReload(r);
            case SfxId.RocketReload: return RocketReload(r);
            case SfxId.RayReload: return RayReload(r);
            case SfxId.GrenadeReload: return GrenadeReload(r);
            case SfxId.Equip: return Equip(r, v);
            case SfxId.DryFire: return DryFire(r);
            case SfxId.Cloth: return Cloth(r, v);
            case SfxId.Explosion: return Explosion(r, v);
            case SfxId.GasBlast: return GasBlast(r, v);
            case SfxId.CigPop: return CigPop(r, v);
            case SfxId.GasHiss: return GasHiss(r);
            case SfxId.BulletImpact: return BulletImpact(r, v);
            case SfxId.RayImpact: return RayImpact(r, v);
            case SfxId.HitTick: return HitTick(r);
            case SfxId.KillConfirm: return KillConfirm(r);
            case SfxId.Hurt: return Hurt(r, v);
            case SfxId.Thud: return Thud(r, v);
            case SfxId.EarRing: return EarRing(r);
            case SfxId.Heartbeat: return Heartbeat(r);
            case SfxId.Footstep: return Footstep(r, v);
            case SfxId.Jump: return Jump(r, v);
            case SfxId.Land: return Land(r, v);
            case SfxId.Charge: return Charge(r);
            case SfxId.UiHover: return Hover(r);
            case SfxId.UiClick: return Click(r);
        }
        return new float[Rate / 10];
    }

    // ================================================================== weapons
    /// <summary>12-gauge double barrel: muzzle crack, the gas body, a chest thump, slapback and a rolling tail.</summary>
    static float[] Shotgun(System.Random r, int v, bool both)
    {
        Synth s = new Synth(1.6f, r);
        int shots = both ? 2 : 1;
        for (int k = 0; k < shots; k++)
        {
            float t0 = k * 0.011f, g = k == 0 ? 1f : 0.85f;
            s.Crack(t0, 1f * g, 1100f, 0.005f);
            s.Body(t0, 0.9f * g, 2600f, 0.03f);
            s.Body(t0 + 0.001f, 1.1f * g, 520f, 0.09f + 0.012f * v, 0.002f);
            s.Thump(t0, 1f * g, 95f, 48f, 0.025f, both ? 0.13f : 0.1f);
        }
        s.Drive(2.4f);
        s.Echo(0.105f + 0.02f * v, 0.26f, 1500f);
        s.Echo(0.24f + 0.03f * v, 0.13f, 900f);
        s.Room(1.3f, 0.55f, 0.65f, 0.22f);
        s.Fade(0.35f);
        return s.d;
    }

    /// <summary>Ray pistol: a high-voltage arc - a hard snap, crackling chatter and a burst of transformer hum.</summary>
    static float[] RayShot(System.Random r, int v)
    {
        Synth s = new Synth(0.55f, r);
        s.Crack(0f, 0.9f, 2800f, 0.0022f);
        s.Arc(0.001f, 0.9f, 0.07f + 0.01f * v, 4200f + 500f * v);
        s.Buzz(0f, 0.35f, 120f, 0.055f);
        s.Thump(0f, 0.45f, 170f, 95f, 0.01f, 0.025f);
        s.Drive(1.8f);
        s.Echo(0.085f + 0.01f * v, 0.18f, 2600f);
        s.Room(0.9f, 0.4f, 0.45f, 0.14f);
        s.Fade(0.15f);
        return s.d;
    }

    /// <summary>Shoulder-fired rocket: the back-blast, then the motor catching and burning away.</summary>
    static float[] RocketLaunch(System.Random r, int v)
    {
        Synth s = new Synth(1.8f, r);
        s.Crack(0f, 0.75f, 700f, 0.007f);
        s.Body(0f, 1.2f, 900f, 0.07f);
        s.Body(0.002f, 1f, 260f, 0.22f, 0.004f);
        s.Thump(0f, 1.1f, 80f, 38f, 0.04f, 0.18f);
        s.Drive(2.2f);
        s.Motor(0.015f, 0.55f, 1.5f, 0.04f, 0.5f);
        s.Echo(0.13f + 0.02f * v, 0.24f, 1100f);
        s.Room(1.4f, 0.6f, 0.6f, 0.24f);
        s.Fade(0.4f);
        return s.d;
    }

    /// <summary>The rocket in flight (loops, rides on the projectile).</summary>
    static float[] RocketMotor(System.Random r)
    {
        Synth s = new Synth(1.75f, r);
        s.Motor(0f, 1f, 1.75f, 0f, 0f);
        return Loop(s.d, 0.25f);
    }

    /// <summary>Cooking a grenade: the pin scraping out, the spoon flying off, the primer popping and the fuse sputtering.</summary>
    static float[] GrenadePin(System.Random r)
    {
        Synth s = new Synth(1f, r);
        s.Grit(0f, 0.04f, 500f, 0.35f, 4200f, 1.5f);
        s.Ring(0.005f, 0.35f, 3150f, 0.05f, 1f, 5230f, 0.035f, 0.6f, 7900f, 0.02f, 0.35f);
        s.Hiss(0.01f, 0.18f, 2500f, 9000f, 0.005f, 0.02f, 0.01f);
        s.Click(0.16f, 0.6f, 1500f);
        s.Ring(0.16f, 0.6f, 1850f, 0.07f, 1f, 2970f, 0.05f, 0.6f, 4400f, 0.035f, 0.4f, 6100f, 0.02f, 0.25f);
        s.Crack(0.19f, 0.35f, 1800f, 0.0018f);
        s.Body(0.19f, 0.25f, 1500f, 0.012f);
        s.Hiss(0.2f, 0.12f, 2200f, 7000f, 0.01f, 0.45f, 0.12f);
        s.Grit(0.2f, 0.6f, 70f, 0.25f, 3500f, 1f, 0.5f);
        s.Room(0.6f, 0.3f, 0.5f, 0.08f);
        s.Fade(0.15f);
        return s.d;
    }

    /// <summary>A metal canister bouncing on the ground.</summary>
    static float[] GrenadeBounce(System.Random r, int v)
    {
        Synth s = new Synth(0.5f, r);
        float k = 1f + (v - 1) * 0.07f;
        s.Click(0f, 0.8f, 900f, 0.001f);
        s.Thump(0f, 0.6f, 240f * k, 150f * k, 0.008f, 0.025f);
        s.Ring(0.0005f, 0.55f, 640f * k, 0.08f, 1f, 1480f * k, 0.06f, 0.6f, 2710f * k, 0.045f, 0.4f, 3950f * k, 0.03f, 0.28f);
        s.Grit(0f, 0.05f, 600f, 0.25f, 3200f, 1f, 0.03f);
        s.Room(0.7f, 0.3f, 0.5f, 0.08f);
        s.Fade(0.1f);
        return s.d;
    }

    /// <summary>Throwing a knife: fingers letting go, a sleeve, the blade cutting the air for an instant.</summary>
    static float[] KunaiThrow(System.Random r, int v)
    {
        Synth s = new Synth(0.25f, r);
        s.Click(0f, 0.35f, 2000f);
        s.Grit(0f, 0.04f, 300f, 0.12f, 1800f, 0.8f);
        s.Hiss(0.012f, 0.3f, 2500f, 8000f, 0.012f + 0.003f * v, 0f, 0.03f);
        s.Fade(0.06f);
        return s.d;
    }

    /// <summary>A blade sinking into wood or ground, quivering.</summary>
    static float[] KunaiThunk(System.Random r, int v)
    {
        Synth s = new Synth(0.6f, r);
        s.Crack(0f, 0.6f, 1600f, 0.0015f);
        s.Body(0f, 0.6f, 1600f, 0.018f);
        s.Ring(0f, 0.7f, 230f, 0.045f, 1f, 520f, 0.03f, 0.6f, 960f, 0.02f, 0.4f);
        s.Quiver(0.003f, 0.22f, 1750f + 120f * v, 0.22f, 27f);
        s.Room(0.8f, 0.35f, 0.5f, 0.1f);
        s.Fade(0.12f);
        return s.d;
    }

    /// <summary>A blade hitting a body.</summary>
    static float[] KunaiFlesh(System.Random r, int v)
    {
        Synth s = new Synth(0.35f, r);
        s.Click(0f, 0.4f, 700f, 0.0012f);
        s.Body(0f, 1f, 900f + 100f * v, 0.03f);
        s.Thump(0f, 0.6f, 130f, 80f, 0.01f, 0.04f);
        s.Hiss(0.004f, 0.22f, 900f, 2600f, 0.004f, 0f, 0.045f);
        s.Drive(1.6f);
        s.Fade(0.08f);
        return s.d;
    }

    /// <summary>Flicking a lit cigarette away: a fingernail tick and a few embers.</summary>
    static float[] CigFlick(System.Random r)
    {
        Synth s = new Synth(0.35f, r);
        s.Click(0f, 0.6f, 1500f, 0.0009f);
        s.Thump(0f, 0.15f, 300f, 220f, 0.005f, 0.01f);
        s.Grit(0.02f, 0.25f, 110f, 0.2f, 4800f, 1f, 0.12f);
        s.Fade(0.08f);
        return s.d;
    }

    /// <summary>Lighting up: the lighter's lid, the flint wheel, the wick catching, a crackling drag, the lid shut.</summary>
    static float[] Smoke(System.Random r)
    {
        Synth s = new Synth(1.95f, r);
        s.Click(0f, 0.5f, 1800f);
        s.Ring(0.001f, 0.6f, 2250f, 0.14f, 1f, 4780f, 0.08f, 0.5f, 6930f, 0.05f, 0.3f);
        s.Grit(0.3f, 0.06f, 2600f, 0.55f, 3600f, 1.2f);
        s.Hiss(0.3f, 0.18f, 2000f, 8000f, 0.004f, 0.03f, 0.03f);
        s.Body(0.335f, 0.4f, 600f, 0.09f, 0.012f);
        s.Hiss(0.335f, 0.12f, 300f, 1400f, 0.015f, 0.05f, 0.12f);
        s.Grit(0.6f, 0.8f, 160f, 0.3f, 4500f, 1f);
        s.Hiss(0.6f, 0.06f, 1200f, 5000f, 0.2f, 0.4f, 0.15f);
        s.Click(1.62f, 0.7f, 1200f);
        s.Thump(1.62f, 0.25f, 380f, 280f, 0.005f, 0.015f);
        s.Ring(1.6205f, 0.45f, 1620f, 0.05f, 1f, 3320f, 0.035f, 0.5f);
        s.Room(0.6f, 0.3f, 0.5f, 0.07f);
        s.Fade(0.1f);
        return s.d;
    }

    /// <summary>A bare-handed strike: a short, low rush of arm and sleeve.</summary>
    static float[] Swing(System.Random r, int v)
    {
        Synth s = new Synth(0.32f, r);
        s.Hiss(0f, 0.55f, 140f, 900f, 0.08f + 0.01f * v, 0f, 0.05f);
        s.Grit(0.02f, 0.12f, 380f, 0.12f, 1600f, 0.8f);
        s.Fade(0.06f);
        return s.d;
    }

    /// <summary>A pitchfork thrust: a heavier rush and the tines rattling on the ferrule.</summary>
    static float[] PitchforkSwing(System.Random r, int v)
    {
        Synth s = new Synth(0.45f, r);
        s.Hiss(0f, 0.6f, 110f, 650f, 0.12f, 0f, 0.07f);
        s.Grit(0.02f, 0.15f, 300f, 0.12f, 1500f, 0.8f);
        s.Ring(0.035f + 0.01f * v, 0.18f, 2150f, 0.05f, 1f, 3480f, 0.04f, 0.5f);
        s.Ring(0.075f + 0.01f * v, 0.12f, 2230f, 0.04f, 1f, 3610f, 0.03f, 0.5f);
        s.Fade(0.08f);
        return s.d;
    }

    /// <summary>A folding fan snapped open: the ribs clicking past each other, then the paper pulled taut.</summary>
    static float[] FanSnap(System.Random r, int v)
    {
        Synth s = new Synth(0.35f, r);
        float t = 0f;
        int ribs = 9 + v;
        for (int k = 0; k < ribs; k++)
        {
            s.Click(t, 0.35f + 0.03f * k, 1800f, 0.0006f);
            s.Ring(t, 0.12f, 2600f * s.R(0.9f, 1.1f), 0.01f, 1f, 4100f * s.R(0.9f, 1.1f), 0.007f, 0.5f);
            t += Mathf.Lerp(0.009f, 0.004f, k / (float)(ribs - 1));
        }
        s.Hiss(t, 0.7f, 700f, 4500f, 0.002f, 0f, 0.016f);
        s.Thump(t, 0.3f, 190f, 120f, 0.006f, 0.02f);
        s.Room(0.6f, 0.3f, 0.5f, 0.07f);
        s.Fade(0.08f);
        return s.d;
    }

    /// <summary>A punch landing on a body.</summary>
    static float[] Punch(System.Random r, int v)
    {
        Synth s = new Synth(0.4f, r);
        s.Click(0f, 0.45f, 900f, 0.0013f);
        s.Body(0f, 1f, 650f + 80f * v, 0.035f);
        s.Thump(0f, 1f, 115f, 65f, 0.012f, 0.055f);
        s.Hiss(0.002f, 0.12f, 1000f, 4000f, 0.003f, 0f, 0.05f);
        s.Drive(2f);
        s.Room(0.6f, 0.3f, 0.5f, 0.06f);
        s.Fade(0.08f);
        return s.d;
    }

    /// <summary>Pitchfork tines going in.</summary>
    static float[] Stab(System.Random r, int v)
    {
        Synth s = new Synth(0.4f, r);
        s.Click(0f, 0.6f, 1200f, 0.0012f);
        s.Body(0f, 0.8f, 1100f, 0.025f);
        s.Thump(0f, 0.6f, 140f, 80f, 0.01f, 0.04f);
        s.Ring(0.002f, 0.2f, 2380f + 150f * v, 0.06f, 1f, 3790f, 0.045f, 0.6f);
        s.Hiss(0.005f, 0.3f, 700f, 2200f, 0.004f, 0.01f, 0.05f);
        s.Drive(1.7f);
        s.Fade(0.08f);
        return s.d;
    }

    /// <summary>A fan cracked across someone: a sharp slap with a paper rattle.</summary>
    static float[] Slap(System.Random r, int v)
    {
        Synth s = new Synth(0.35f, r);
        s.Click(0f, 0.8f, 1500f, 0.0015f);
        s.Body(0f, 0.8f, 3000f - 300f * v, 0.012f);
        s.Thump(0f, 0.4f, 160f, 100f, 0.008f, 0.03f);
        s.Grit(0.002f, 0.04f, 700f, 0.2f, 3500f, 1f);
        s.Drive(1.6f);
        s.Fade(0.06f);
        return s.d;
    }

    // ================================================================== handling
    /// <summary>Any magazine weapon: release, the old one out, the new one seated, a final click.</summary>
    static float[] Reload(System.Random r)
    {
        Synth s = new Synth(1.25f, r);
        s.Hiss(0f, 0.2f, 300f, 2200f, 0.08f, 0.05f, 0.06f);
        s.Latch(0.15f, 0.6f, 1.2f);
        s.Hiss(0.55f, 0.15f, 1500f, 5000f, 0.03f, 0.05f, 0.03f);
        s.Latch(0.82f, 0.9f, 0.9f);
        s.Latch(1.02f, 0.45f, 1.5f);
        s.Room(0.7f, 0.3f, 0.5f, 0.08f);
        s.Fade(0.08f);
        return s.d;
    }

    /// <summary>Break-action: lever, barrels dropping open, empties pulled and hitting the floor, two shells in, snapped shut.</summary>
    static float[] ShotgunReload(System.Random r)
    {
        Synth s = new Synth(1.95f, r);
        s.Latch(0.03f, 0.5f, 1.6f);
        s.Click(0.09f, 0.9f, 900f);
        s.Thump(0.09f, 0.45f, 290f, 210f, 0.008f, 0.03f);
        s.Ring(0.09f, 0.7f, 1240f, 0.07f, 1f, 2290f, 0.05f, 0.6f, 3570f, 0.04f, 0.4f);
        s.Hiss(0.28f, 0.22f, 1500f, 5500f, 0.006f, 0.015f, 0.015f);
        s.Click(0.3f, 0.3f, 1500f);
        s.Hiss(0.34f, 0.2f, 1500f, 5500f, 0.006f, 0.012f, 0.015f);
        s.Click(0.36f, 0.25f, 1500f);
        s.Shell(0.62f, 0.25f);
        s.Shell(0.71f, 0.2f);
        s.Hiss(0.98f, 0.16f, 1000f, 4000f, 0.03f, 0.02f, 0.02f);
        s.Latch(1.04f, 0.35f, 1.1f);
        s.Hiss(1.28f, 0.16f, 1000f, 4000f, 0.03f, 0.02f, 0.02f);
        s.Latch(1.34f, 0.35f, 1.15f);
        s.Click(1.72f, 1f, 900f);
        s.Thump(1.72f, 0.6f, 260f, 180f, 0.008f, 0.04f);
        s.Ring(1.72f, 0.9f, 1150f, 0.08f, 1f, 2150f, 0.06f, 0.7f, 3400f, 0.05f, 0.5f, 5600f, 0.03f, 0.3f);
        s.Room(0.7f, 0.3f, 0.5f, 0.09f);
        s.Fade(0.12f);
        return s.d;
    }

    /// <summary>A rocket knocked against the tube, slid home, seated and latched.</summary>
    static float[] RocketReload(System.Random r)
    {
        Synth s = new Synth(1.95f, r);
        s.Hiss(0.02f, 0.22f, 250f, 2000f, 0.1f, 0.05f, 0.08f);
        s.Thump(0.42f, 0.4f, 190f, 140f, 0.01f, 0.05f);
        s.Ring(0.42f, 0.5f, 420f, 0.12f, 1f, 990f, 0.09f, 0.6f, 1730f, 0.07f, 0.4f);
        s.Scrape(0.55f, 0.65f, 0.3f, 1900f);
        s.Click(1.25f, 0.9f, 800f);
        s.Thump(1.25f, 0.8f, 125f, 80f, 0.01f, 0.06f);
        s.Ring(1.25f, 0.75f, 380f, 0.15f, 1f, 910f, 0.1f, 0.6f, 1650f, 0.08f, 0.4f);
        s.Latch(1.58f, 0.55f, 1.4f);
        s.Room(0.8f, 0.35f, 0.5f, 0.1f);
        s.Fade(0.12f);
        return s.d;
    }

    /// <summary>Power cell swap: catch, spent cell springing out, the new one seated, capacitors charging, relay closing.</summary>
    static float[] RayReload(System.Random r)
    {
        Synth s = new Synth(1.85f, r);
        s.Latch(0.04f, 0.4f, 1.9f);
        s.Thump(0.11f, 0.4f, 240f, 170f, 0.008f, 0.03f);
        s.Hiss(0.11f, 0.25f, 1200f, 5000f, 0.004f, 0.01f, 0.02f);
        s.Ring(0.11f, 0.3f, 1320f, 0.05f, 1f, 2710f, 0.04f, 0.5f);
        s.Hiss(0.7f, 0.15f, 1000f, 4000f, 0.04f, 0.03f, 0.02f);
        s.Latch(0.82f, 0.75f, 1.05f);
        s.Whine(0.92f, 0.1f, 0.55f, 1500f, 5200f);
        s.Latch(1.5f, 0.4f, 2f);
        s.Room(0.7f, 0.3f, 0.5f, 0.07f);
        s.Fade(0.1f);
        return s.d;
    }

    /// <summary>Restocking grenades: a pouch popper, leather, canisters clinking into their loops, the flap shut.</summary>
    static float[] GrenadeReload(System.Random r)
    {
        Synth s = new Synth(1.9f, r);
        s.Click(0.06f, 0.5f, 900f);
        s.Thump(0.06f, 0.25f, 220f, 160f, 0.006f, 0.02f);
        s.Hiss(0.15f, 0.22f, 300f, 2500f, 0.08f, 0.1f, 0.08f);
        s.Grit(0.15f, 0.3f, 250f, 0.12f, 2000f, 0.8f);
        for (int k = 0; k < 3; k++)
        {
            float t = 0.6f + 0.33f * k;
            s.Thump(t, 0.3f, 260f, 190f, 0.008f, 0.025f);
            s.Ring(t, 0.45f, 1380f * s.R(0.95f, 1.05f), 0.06f, 1f, 2620f * s.R(0.95f, 1.05f), 0.05f, 0.6f, 4100f * s.R(0.95f, 1.05f), 0.03f, 0.4f);
        }
        s.Click(1.72f, 0.5f, 900f);
        s.Thump(1.72f, 0.25f, 230f, 170f, 0.006f, 0.02f);
        s.Room(0.7f, 0.3f, 0.5f, 0.08f);
        s.Fade(0.1f);
        return s.d;
    }

    /// <summary>Bringing a weapon up: cloth, then the metal settling into the hands.</summary>
    static float[] Equip(System.Random r, int v)
    {
        Synth s = new Synth(0.55f, r);
        s.Hiss(0f, 0.25f, 300f, 2400f, 0.07f, 0.02f, 0.05f);
        s.Latch(0.17f + 0.02f * v, 0.7f, 0.9f + 0.15f * v);
        s.Room(0.6f, 0.3f, 0.5f, 0.07f);
        s.Fade(0.08f);
        return s.d;
    }

    /// <summary>Pulling the trigger on an empty chamber.</summary>
    static float[] DryFire(System.Random r)
    {
        Synth s = new Synth(0.22f, r);
        s.Click(0f, 0.8f, 2000f, 0.0006f);
        s.Ring(0f, 0.35f, 2900f, 0.02f, 1f, 4700f, 0.015f, 0.5f);
        s.Thump(0f, 0.15f, 400f, 300f, 0.004f, 0.01f);
        s.Fade(0.04f);
        return s.d;
    }

    /// <summary>Clothes rustling: a throw, a melee weapon drawn.</summary>
    static float[] Cloth(System.Random r, int v)
    {
        Synth s = new Synth(0.4f, r);
        s.Hiss(0f, 0.45f, 350f, 2600f, 0.07f + 0.02f * v, 0.03f, 0.06f);
        s.Grit(0.01f, 0.15f, 350f, 0.18f, 1700f, 0.8f);
        s.Fade(0.08f);
        return s.d;
    }

    // ================================================================== blasts and impacts
    /// <summary>High explosive: shock front, blast body, sub boom, rolling rumble, echoes and falling debris.</summary>
    static float[] Explosion(System.Random r, int v)
    {
        Synth s = new Synth(1.95f, r);
        s.Crack(0f, 1f, 400f, 0.012f);
        s.Body(0f, 1f, 2200f, 0.05f);
        s.Body(0.002f, 1.6f, 340f, 0.3f + 0.05f * v, 0.004f);
        s.Thump(0f, 1.3f, 72f, 30f, 0.06f, 0.4f);
        s.Rumble(0.03f, 1f, 120f, 0.85f);
        s.Drive(2.6f);
        s.Debris(0.22f, 1.4f, 0.32f);
        s.Echo(0.16f + 0.04f * v, 0.3f, 800f);
        s.Echo(0.38f + 0.05f * v, 0.17f, 550f);
        s.Room(1.6f, 0.7f, 0.7f, 0.28f);
        s.Fade(0.45f);
        return s.d;
    }

    /// <summary>Gas grenade: a dull burst charge, then the canister venting under pressure.</summary>
    static float[] GasBlast(System.Random r, int v)
    {
        Synth s = new Synth(1.3f, r);
        s.Crack(0f, 0.55f, 700f, 0.006f);
        s.Body(0f, 1f, 900f, 0.06f);
        s.Thump(0f, 1f, 95f, 52f, 0.03f, 0.14f);
        s.Drive(2f);
        s.Hiss(0.015f, 0.35f, 1500f, 9500f, 0.004f, 0.05f, 0.35f);
        s.Echo(0.13f + 0.03f * v, 0.24f, 1000f);
        s.Room(1.3f, 0.55f, 0.6f, 0.22f);
        s.Fade(0.3f);
        return s.d;
    }

    /// <summary>The thrown cigarette going off: a firecracker bang and scattering embers.</summary>
    static float[] CigPop(System.Random r, int v)
    {
        Synth s = new Synth(0.95f, r);
        s.Crack(0f, 1f, 1400f, 0.0035f);
        s.Body(0f, 0.8f, 3200f, 0.012f);
        s.Thump(0f, 0.4f, 170f, 95f, 0.01f, 0.035f);
        s.Drive(2.2f);
        s.Grit(0.01f, 0.45f, 280f, 0.18f, 5000f, 1f, 0.15f);
        s.Echo(0.09f + 0.02f * v, 0.28f, 2200f);
        s.Room(1f, 0.5f, 0.45f, 0.18f);
        s.Fade(0.2f);
        return s.d;
    }

    /// <summary>Gas pouring out of the canister (loops, rides on the gas column).</summary>
    static float[] GasHiss(System.Random r)
    {
        Synth s = new Synth(1.85f, r);
        s.Vent(0f, 1f, 1.85f);
        return Loop(s.d, 0.35f);
    }

    /// <summary>Shot hitting stone or ground: a crack, chips flying, grit pattering down.</summary>
    static float[] BulletImpact(System.Random r, int v)
    {
        Synth s = new Synth(0.42f, r);
        s.Crack(0f, 0.7f, 1500f + 200f * v, 0.0018f);
        s.Body(0f, 0.6f, 2500f, 0.014f);
        s.Thump(0f, 0.25f, 220f, 150f, 0.006f, 0.015f);
        s.Grit(0.001f, 0.05f, 900f, 0.32f, 4500f, 1f, 0.02f);
        s.Grit(0.03f, 0.25f, 90f, 0.12f, 2200f, 0.9f, 0.1f);
        s.Room(0.8f, 0.35f, 0.5f, 0.1f);
        s.Fade(0.08f);
        return s.d;
    }

    /// <summary>A ray striking a surface: a spark snap and a shower of sparks.</summary>
    static float[] RayImpact(System.Random r, int v)
    {
        Synth s = new Synth(0.4f, r);
        s.Crack(0f, 0.6f, 3000f, 0.0018f);
        s.Arc(0f, 0.6f, 0.04f, 5200f + 400f * v);
        s.Grit(0.005f, 0.12f, 600f, 0.25f, 5500f, 1.2f, 0.05f);
        s.Room(0.7f, 0.3f, 0.4f, 0.08f);
        s.Fade(0.08f);
        return s.d;
    }

    // ================================================================== feedback
    /// <summary>Hit confirm: a short, muted thwack.</summary>
    static float[] HitTick(System.Random r)
    {
        Synth s = new Synth(0.2f, r);
        s.Click(0f, 0.6f, 800f, 0.0012f);
        s.Body(0f, 0.9f, 1700f, 0.012f);
        s.Thump(0f, 0.7f, 200f, 125f, 0.006f, 0.024f);
        s.Drive(1.8f);
        s.Fade(0.05f);
        return s.d;
    }

    /// <summary>Kill confirm: a heavier thwack, then a body and its kit hitting the ground.</summary>
    static float[] KillConfirm(System.Random r)
    {
        Synth s = new Synth(0.75f, r);
        s.Click(0f, 0.7f, 800f, 0.0014f);
        s.Body(0f, 1f, 1500f, 0.016f);
        s.Thump(0f, 0.8f, 180f, 105f, 0.008f, 0.035f);
        s.Thump(0.12f, 1f, 88f, 52f, 0.02f, 0.11f);
        s.Body(0.12f, 0.8f, 480f, 0.05f);
        s.Grit(0.12f, 0.1f, 450f, 0.15f, 3000f, 1f);
        s.Ring(0.125f, 0.25f, 330f, 0.12f, 1f, 760f, 0.08f, 0.5f, 1420f, 0.05f, 0.3f);
        s.Drive(1.8f);
        s.Room(0.7f, 0.35f, 0.5f, 0.08f);
        s.Fade(0.12f);
        return s.d;
    }

    /// <summary>Getting hit: a muffled impact felt in the chest.</summary>
    static float[] Hurt(System.Random r, int v)
    {
        Synth s = new Synth(0.45f, r);
        s.Body(0f, 1.2f, 450f + 60f * v, 0.05f);
        s.Thump(0f, 1.1f, 100f + 8f * v, 58f, 0.015f, 0.08f);
        s.Click(0f, 0.25f, 500f, 0.002f);
        s.Hiss(0.003f, 0.12f, 800f, 3000f, 0.004f, 0f, 0.06f);
        s.Drive(2f);
        s.LowPassAll(2600f);
        s.Fade(0.08f);
        return s.d;
    }

    /// <summary>Slamming into the ground or a wall: a body thump and gear rattling.</summary>
    static float[] Thud(System.Random r, int v)
    {
        Synth s = new Synth(0.6f, r);
        s.Thump(0f, 1.2f, 72f + 6f * v, 44f, 0.03f, 0.14f);
        s.Body(0f, 1f, 600f, 0.07f);
        s.Click(0f, 0.5f, 700f, 0.0015f);
        s.Ring(0.008f, 0.2f, 900f, 0.06f, 1f, 1930f, 0.05f, 0.6f, 3100f, 0.04f, 0.4f);
        s.Grit(0.005f, 0.12f, 600f, 0.15f, 3500f, 1f, 0.05f);
        s.Drive(2.2f);
        s.Room(0.7f, 0.3f, 0.5f, 0.07f);
        s.Fade(0.1f);
        return s.d;
    }

    /// <summary>Ears ringing after a close blast.</summary>
    static float[] EarRing(System.Random r)
    {
        Synth s = new Synth(1.95f, r);
        s.Tone(0f, 0.5f, 3700f, 0.04f, 0.7f);
        s.Tone(0f, 0.3f, 3742f, 0.04f, 0.7f);
        s.Fade(0.3f);
        return s.d;
    }

    /// <summary>A heartbeat, "lub-dub", for low health.</summary>
    static float[] Heartbeat(System.Random r)
    {
        Synth s = new Synth(0.5f, r);
        s.Thump(0f, 1f, 78f, 52f, 0.03f, 0.05f, 0.006f);
        s.Thump(0.17f, 0.7f, 86f, 58f, 0.02f, 0.04f, 0.005f);
        s.Body(0f, 0.25f, 180f, 0.03f, 0.004f);
        s.LowPassAll(300f);
        s.Fade(0.06f);
        return s.d;
    }

    // ================================================================== movement
    /// <summary>A boot on hard ground: heel, toe and a little grit.</summary>
    static float[] Footstep(System.Random r, int v)
    {
        Synth s = new Synth(0.25f, r);
        float toe = 0.032f + 0.008f * v;
        s.Click(0f, 0.45f, 800f, 0.0009f);
        s.Body(0f, 0.6f, 1300f, 0.012f);
        s.Thump(0f, 0.4f, 145f, 100f, 0.008f, 0.02f);
        s.Click(toe, 0.3f, 1100f, 0.0008f);
        s.Body(toe, 0.4f, 1900f, 0.008f);
        s.Grit(toe, 0.03f, 1100f, 0.15f, 3600f, 1f);
        s.Room(0.6f, 0.3f, 0.5f, 0.05f);
        s.Fade(0.05f);
        return s.d;
    }

    /// <summary>Pushing off the ground.</summary>
    static float[] Jump(System.Random r, int v)
    {
        Synth s = new Synth(0.32f, r);
        s.Click(0f, 0.3f, 900f);
        s.Body(0f, 0.4f, 1500f, 0.02f);
        s.Grit(0f, 0.06f, 1400f, 0.28f, 2600f + 200f * v, 0.9f, 0.03f);
        s.Hiss(0.01f, 0.12f, 400f, 2200f, 0.04f, 0f, 0.05f);
        s.Ring(0.02f, 0.06f, 1320f, 0.05f, 1f, 2630f, 0.04f, 0.5f);
        s.Fade(0.06f);
        return s.d;
    }

    /// <summary>Landing: both feet, a little grit, kit settling.</summary>
    static float[] Land(System.Random r, int v)
    {
        Synth s = new Synth(0.42f, r);
        for (int k = 0; k < 2; k++)
        {
            float t = k * (0.012f + 0.006f * v), g = k == 0 ? 1f : 0.8f;
            s.Click(t, 0.5f * g, 700f, 0.0012f);
            s.Body(t, 0.8f * g, 900f, 0.025f);
            s.Thump(t, 0.7f * g, 115f, 70f, 0.012f, 0.05f);
        }
        s.Grit(0.005f, 0.06f, 900f, 0.2f, 3000f, 1f, 0.03f);
        s.Ring(0.02f, 0.1f, 1250f, 0.05f, 1f, 2480f, 0.04f, 0.5f);
        s.Drive(1.6f);
        s.Room(0.6f, 0.3f, 0.5f, 0.06f);
        s.Fade(0.08f);
        return s.d;
    }

    /// <summary>Farmer's charge: boots digging in, dirt kicked up, heavy strides.</summary>
    static float[] Charge(System.Random r)
    {
        Synth s = new Synth(0.95f, r);
        s.Thump(0f, 1.2f, 85f, 46f, 0.03f, 0.12f);
        s.Body(0f, 1f, 700f, 0.05f);
        s.Click(0f, 0.6f, 700f, 0.0015f);
        s.Grit(0.01f, 0.4f, 900f, 0.35f, 2300f, 0.9f, 0.15f);
        s.Hiss(0.01f, 0.25f, 600f, 3500f, 0.01f, 0.02f, 0.12f);
        float[] strides = { 0.22f, 0.4f, 0.55f };
        foreach (float t in strides)
        {
            s.Thump(t, 0.7f, 100f, 60f, 0.015f, 0.05f);
            s.Click(t, 0.4f, 800f, 0.0012f);
            s.Body(t, 0.6f, 800f, 0.02f);
            s.Grit(t, 0.03f, 1000f, 0.15f, 3000f, 1f);
        }
        s.Drive(1.8f);
        s.Room(0.8f, 0.35f, 0.5f, 0.08f);
        s.Fade(0.12f);
        return s.d;
    }

    // ================================================================== menus
    const float TwoPi = Mathf.PI * 2f;

    static float Noise(System.Random r) { return (float)(r.NextDouble() * 2.0 - 1.0); }
    static float Coef(float cutoff) { return 1f - Mathf.Exp(-TwoPi * Mathf.Max(10f, cutoff) / Rate); }

    /// <summary>Menu hover: a tiny dial tick.</summary>
    static float[] Hover(System.Random r)
    {
        float[] d = new float[Mathf.RoundToInt(0.045f * Rate)];
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            d[i] = Mathf.Sin(TwoPi * 2400f * t) * Mathf.Exp(-t * 110f) * 0.6f + (t < 0.001f ? Noise(r) * 0.5f : 0f);
        }
        return d;
    }

    /// <summary>Menu press: a chunky bakelite switch, "ka-chunk".</summary>
    static float[] Click(System.Random r)
    {
        float[] d = new float[Mathf.RoundToInt(0.14f * Rate)];
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float n = Noise(r);
            lp += Coef(2400f) * (n - lp);
            lp2 += Coef(900f) * (n - lp2);
            float a = t < 0.004f ? lp * 3f * (1f - t / 0.004f) : 0f;
            float t2 = t - 0.045f;
            float b = t2 >= 0f && t2 < 0.006f ? lp2 * 4f * (1f - t2 / 0.006f) : 0f;
            float thunk = t2 >= 0f ? Mathf.Sin(TwoPi * 170f * t2) * Mathf.Exp(-t2 * 45f) * 0.7f : 0f;
            d[i] = a + b + thunk;
        }
        return d;
    }

    // ================================================================== finishing
    /// <summary>Makes a seamless loop: the extra tail is cross-faded into the start.</summary>
    static float[] Loop(float[] a, float crossfade)
    {
        int x = Mathf.Clamp(Mathf.RoundToInt(crossfade * Rate), 1, a.Length / 2);
        int n = a.Length - x;
        float[] o = new float[n];
        System.Array.Copy(a, o, n);
        for (int i = 0; i < x; i++)
        {
            float w = (float)i / x;
            o[i] = a[i] * Mathf.Sin(w * Mathf.PI * 0.5f) + a[n + i] * Mathf.Cos(w * Mathf.PI * 0.5f);
        }
        return o;
    }

    /// <summary>Takes out DC and sub-sonic drift (left by pitch-dropping thumps and long tails).</summary>
    static void RemoveDc(float[] d)
    {
        Biquad hp = Biquad.HighPass(22f, 0.7f);
        for (int i = 0; i < d.Length; i++) d[i] = hp.Run(d[i]);
        int fade = Mathf.Min(d.Length, Rate / 200);
        for (int i = 0; i < fade; i++) d[d.Length - 1 - i] *= (float)i / fade;
    }

    static void Normalize(float[] d, float peak)
    {
        float m = Peak(d);
        if (m < 1e-6f) return;
        float k = peak / m;
        for (int i = 0; i < d.Length; i++) d[i] *= k;
    }

    /// <summary>Peak level of a sound (self-test).</summary>
    public static float Peak(float[] d)
    {
        float m = 0f;
        for (int i = 0; i < d.Length; i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
        return m;
    }

    // ================================================================== building blocks
    /// <summary>Second-order filter (RBJ cookbook), transposed direct form II.</summary>
    struct Biquad
    {
        float b0, b1, b2, a1, a2, z1, z2;

        static Biquad Make(float b0, float b1, float b2, float a0, float a1, float a2)
        {
            Biquad q = new Biquad();
            q.b0 = b0 / a0; q.b1 = b1 / a0; q.b2 = b2 / a0; q.a1 = a1 / a0; q.a2 = a2 / a0;
            return q;
        }

        static void W(float f, float q, out float c, out float al)
        {
            f = Mathf.Clamp(f, 10f, Rate * 0.45f);
            float w = TwoPi * f / Rate;
            c = Mathf.Cos(w);
            al = Mathf.Sin(w) / (2f * Mathf.Max(0.1f, q));
        }

        public static Biquad LowPass(float f, float q)
        {
            float c, al;
            W(f, q, out c, out al);
            return Make((1f - c) * 0.5f, 1f - c, (1f - c) * 0.5f, 1f + al, -2f * c, 1f - al);
        }

        public static Biquad HighPass(float f, float q)
        {
            float c, al;
            W(f, q, out c, out al);
            return Make((1f + c) * 0.5f, -(1f + c), (1f + c) * 0.5f, 1f + al, -2f * c, 1f - al);
        }

        /// <summary>Band-pass with 0 dB at the centre.</summary>
        public static Biquad BandPass(float f, float q)
        {
            float c, al;
            W(f, q, out c, out al);
            return Make(al, 0f, -al, 1f + al, -2f * c, 1f - al);
        }

        public float Run(float x)
        {
            float y = b0 * x + z1;
            z1 = b1 * x - a1 * y + z2;
            z2 = b2 * x - a2 * y;
            return y;
        }
    }

    /// <summary>A buffer being built up layer by layer. Times are in seconds from the start.</summary>
    class Synth
    {
        public readonly float[] d;
        readonly System.Random r;

        public Synth(float seconds, System.Random r)
        {
            d = new float[Mathf.Max(1, Mathf.RoundToInt(seconds * Rate))];
            this.r = r;
        }

        public float N() { return (float)(r.NextDouble() * 2.0 - 1.0); }
        public float R(float a, float b) { return a + (float)r.NextDouble() * (b - a); }
        static int S(float t) { return Mathf.Max(0, Mathf.RoundToInt(t * Rate)); }
        static float Att(float t, float a) { return a <= 0f ? 1f : Mathf.Clamp01(t / a); }

        /// <summary>Roughly evens out the level of noise filtered to a band this wide.</summary>
        static float Norm(float bandwidth) { return Mathf.Min(6f, Mathf.Sqrt(Rate / (2f * Mathf.Max(50f, bandwidth))) * 0.7f); }

        void Add(int i, float x) { if (i >= 0 && i < d.Length) d[i] += x; }

        /// <summary>Shock front: an N-shaped pressure wave and a burst of bright noise (muzzle blast, bang).</summary>
        public void Crack(float t0, float gain, float hp, float decay)
        {
            Biquad f = Biquad.HighPass(hp, 0.7f);
            int s0 = S(t0), n = S(decay * 8f) + 1, nw = Mathf.Max(2, S(0.0007f));
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float y = f.Run(N() * Mathf.Exp(-t / decay));
                float nwave = i < nw ? 1f - 2f * i / nw : 0f;
                Add(s0 + i, gain * (y * 1.4f + nwave * 0.9f));
            }
        }

        /// <summary>A very short tick of noise (latches, knuckles, heels).</summary>
        public void Click(float t0, float gain, float hp, float decay = 0.0008f)
        {
            Biquad f = Biquad.HighPass(hp, 0.7f);
            int s0 = S(t0), n = S(decay * 7f) + 1;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                Add(s0 + i, gain * 1.3f * f.Run(N() * Mathf.Exp(-t / decay)));
            }
        }

        /// <summary>Low-passed noise with a fast attack and an exponential decay (the "body" of a bang or hit).</summary>
        public void Body(float t0, float gain, float lp, float decay, float attack = 0.0005f)
        {
            Biquad a = Biquad.LowPass(lp, 0.6f), b = Biquad.LowPass(lp, 0.6f), h = Biquad.HighPass(30f, 0.7f);
            float k = Norm(lp * 0.8f);
            int s0 = S(t0), n = S(attack + decay * 7f) + 1;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float env = Att(t, attack) * Mathf.Exp(-Mathf.Max(0f, t - attack) / decay);
                Add(s0 + i, gain * k * h.Run(b.Run(a.Run(N() * env))));
            }
        }

        /// <summary>A sine "kick" whose pitch drops quickly from f0 to f1 (chest thump, boom, body hit).</summary>
        public void Thump(float t0, float gain, float f0, float f1, float pitchDecay, float decay, float attack = 0.001f)
        {
            int s0 = S(t0), n = S(attack + decay * 7f) + 1;
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float f = f1 + (f0 - f1) * Mathf.Exp(-t / pitchDecay);
                ph += TwoPi * f / Rate;
                Add(s0 + i, gain * Mathf.Sin(ph) * Att(t, attack) * Mathf.Exp(-t / decay));
            }
        }

        /// <summary>Struck metal or wood: decaying partials given as (frequency, decay seconds, level) triples.</summary>
        public void Ring(float t0, float gain, params float[] fda)
        {
            int s0 = S(t0);
            for (int p = 0; p + 2 < fda.Length; p += 3)
            {
                float f = fda[p] * R(0.99f, 1.01f), dec = fda[p + 1], amp = fda[p + 2], ph = R(0f, TwoPi);
                int n = S(dec * 7f) + 1;
                float w = TwoPi * f / Rate;
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / Rate;
                    Add(s0 + i, gain * amp * Mathf.Sin(w * i + ph) * Att(t, 0.0002f) * Mathf.Exp(-t / dec));
                }
            }
        }

        /// <summary>A blade quivering after it sticks: a ringing partial wobbling in level.</summary>
        public void Quiver(float t0, float gain, float f, float decay, float wobble)
        {
            int s0 = S(t0), n = S(decay * 6f) + 1;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float wob = 0.55f + 0.45f * Mathf.Sin(TwoPi * wobble * t);
                float x = Mathf.Sin(TwoPi * f * t) * wob * Mathf.Exp(-t / decay)
                        + 0.4f * Mathf.Sin(TwoPi * f * 2.76f * t) * Mathf.Exp(-t / (decay * 0.5f));
                Add(s0 + i, gain * x * Att(t, 0.0005f));
            }
        }

        /// <summary>Sparse little crackles (gravel, debris, embers, cloth): random ticks through a band-pass.</summary>
        public void Grit(float t0, float dur, float rate, float gain, float centre, float q, float decay = 0f)
        {
            Biquad f = Biquad.BandPass(centre, q);
            int s0 = S(t0), n = S(dur + 0.01f) + 1;
            float p = rate / Rate;
            int burst = 0;
            float amp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float env = decay > 0f ? Mathf.Exp(-t / decay) : 1f;
                if (t < dur && r.NextDouble() < p * env)
                {
                    burst = S(R(0.0002f, 0.0012f)) + 1;
                    amp = Mathf.Pow((float)r.NextDouble(), 2.2f) * (0.3f + 0.7f * env);
                }
                float x = burst > 0 ? N() * amp : 0f;
                if (burst > 0) burst--;
                Add(s0 + i, gain * 2.5f * f.Run(x));
            }
        }

        /// <summary>Band-limited noise: rises over attack, holds, then decays (air, gas, cloth).</summary>
        public void Hiss(float t0, float gain, float hp, float lp, float attack, float hold, float decay)
        {
            Biquad a = Biquad.HighPass(hp, 0.7f), b = Biquad.LowPass(lp, 0.7f);
            float k = Norm(lp - hp);
            int s0 = S(t0), n = S(attack + hold + decay * 6f) + 1;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float env;
                if (t < attack) { float u = t / attack; env = u * u * (3f - 2f * u); }
                else if (t < attack + hold) env = 1f;
                else env = Mathf.Exp(-(t - attack - hold) / decay);
                Add(s0 + i, gain * k * b.Run(a.Run(N())) * env);
            }
        }

        /// <summary>Electric arc: noise chattering at mains rate with random discharges.</summary>
        public void Arc(float t0, float gain, float decay, float centre)
        {
            Biquad bp = Biquad.BandPass(centre, 0.8f), hp = Biquad.HighPass(1500f, 0.7f);
            int s0 = S(t0), n = S(decay * 6f) + 1;
            float ph = 0f, rate = 120f * R(0.95f, 1.05f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                ph += rate / Rate;
                if (ph >= 1f) { ph -= 1f; rate = 120f * R(0.8f, 1.25f); }
                float pulse = Mathf.Exp(-ph * 18f);
                float spike = r.NextDouble() < 0.02 ? N() * 1.5f : 0f;
                float x = N() * (0.25f + pulse) + spike;
                float y = bp.Run(x) * 0.6f + hp.Run(x) * 0.4f;
                Add(s0 + i, gain * 1.6f * y * Mathf.Exp(-t / decay));
            }
        }

        /// <summary>Transformer hum burst: a squared-off tone and its octave, low-passed.</summary>
        public void Buzz(float t0, float gain, float f, float decay)
        {
            Biquad lp = Biquad.LowPass(1800f, 0.7f);
            int s0 = S(t0), n = S(decay * 6f) + 1;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float x = (float)System.Math.Tanh(3.0 * Mathf.Sin(TwoPi * f * t)) + 0.5f * (float)System.Math.Tanh(3.0 * Mathf.Sin(TwoPi * 2f * f * t + 0.5f));
                Add(s0 + i, gain * lp.Run(x) * Att(t, 0.002f) * Mathf.Exp(-t / decay));
            }
        }

        /// <summary>A steady sine (ear ringing).</summary>
        public void Tone(float t0, float gain, float f, float attack, float decay)
        {
            int s0 = S(t0), n = d.Length - s0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                Add(s0 + i, gain * Mathf.Sin(TwoPi * f * t) * Att(t, attack) * Mathf.Exp(-t / decay));
            }
        }

        /// <summary>A capacitor charging: a faint tone climbing towards f1, cut when it is full.</summary>
        public void Whine(float t0, float gain, float dur, float f0, float f1)
        {
            int s0 = S(t0), n = S(dur) + 1;
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float f = f1 - (f1 - f0) * Mathf.Exp(-t / (dur * 0.35f));
                ph += TwoPi * f / Rate;
                float env = Att(t, 0.03f) * Mathf.Clamp01((dur - t) / 0.02f);
                Add(s0 + i, gain * (Mathf.Sin(ph) + 0.3f * Mathf.Sin(2f * ph)) * env);
            }
        }

        /// <summary>Rocket motor: a crackling roar over a low rumble, with a slow flutter.</summary>
        public void Motor(float t0, float gain, float dur, float attack, float decay)
        {
            Biquad lp = Biquad.LowPass(3200f, 0.7f), hp = Biquad.HighPass(140f, 0.7f), low = Biquad.LowPass(220f, 0.7f);
            Biquad crk = Biquad.BandPass(2600f, 1.2f);
            float kRoar = Norm(3000f), kLow = Norm(200f);
            float flutter = 0f, fc = 1f - Mathf.Exp(-TwoPi * 14f / Rate);
            int s0 = S(t0), n = S(dur);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float x = N();
                flutter += fc * (N() - flutter);
                float roar = hp.Run(lp.Run(x)) * kRoar;
                float rumble = low.Run(x) * kLow;
                float c = crk.Run(r.NextDouble() < 0.03 ? N() * 3f : 0f);
                float env = Att(t, attack) * (decay > 0f ? Mathf.Exp(-t / decay) : 1f) * (1f + 3f * flutter);
                Add(s0 + i, gain * env * (roar * 0.8f + rumble * 0.5f + c * 1.2f));
            }
        }

        /// <summary>Gas venting: a bright hiss with a hollow undertone and a slow flutter.</summary>
        public void Vent(float t0, float gain, float dur)
        {
            Biquad hp = Biquad.HighPass(1300f, 0.7f), lp = Biquad.LowPass(8500f, 0.7f), hollow = Biquad.BandPass(550f, 1.5f);
            float k = Norm(7200f);
            float flutter = 0f, fc = 1f - Mathf.Exp(-TwoPi * 6f / Rate);
            int s0 = S(t0), n = S(dur);
            for (int i = 0; i < n; i++)
            {
                float x = N();
                flutter += fc * (N() - flutter);
                float y = lp.Run(hp.Run(x)) * k + hollow.Run(x) * 0.5f;
                Add(s0 + i, gain * y * (1f + 4f * flutter));
            }
        }

        /// <summary>Explosion rumble: deep noise rolling in level.</summary>
        public void Rumble(float t0, float gain, float lp, float decay)
        {
            Biquad a = Biquad.LowPass(lp, 0.7f), b = Biquad.LowPass(lp, 0.7f);
            float k = Norm(lp * 0.7f);
            float roll = 0f, fc = 1f - Mathf.Exp(-TwoPi * 5f / Rate);
            int s0 = S(t0), n = S(decay * 6f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                roll += fc * (N() - roll);
                float env = Att(t, 0.06f) * Mathf.Exp(-t / decay) * Mathf.Clamp(1f + 5f * roll, 0.2f, 2f);
                Add(s0 + i, gain * k * b.Run(a.Run(N())) * env);
            }
        }

        /// <summary>Dirt and stones raining down after a blast: a thinning patter and a few heavier clods.</summary>
        public void Debris(float t0, float dur, float gain)
        {
            Grit(t0, dur, 220f, gain, 2600f, 0.9f, dur * 0.3f);
            for (int k = 0; k < 6; k++)
            {
                float t = t0 + R(0.15f, dur * 0.8f), g = gain * R(0.2f, 0.5f);
                float f = R(180f, 260f);
                Thump(t, g, f, f * 0.7f, 0.008f, 0.02f);
                Click(t, g * 0.6f, 700f, 0.001f);
            }
        }

        /// <summary>Metal sliding on metal: band-passed friction noise with stick-slip roughness.</summary>
        public void Scrape(float t0, float dur, float gain, float centre)
        {
            Biquad b1 = Biquad.BandPass(centre, 3f), b2 = Biquad.BandPass(centre * 2.3f, 4f);
            int s0 = S(t0), n = S(dur);
            float rough = 0.5f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                if (r.NextDouble() < 0.004) rough = R(0.3f, 1f);
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * t / dur), 0.7f);
                float x = N() * (0.4f + rough);
                Add(s0 + i, gain * 3f * env * (b1.Run(x) + 0.5f * b2.Run(x)));
            }
        }

        /// <summary>A small mechanism clicking home: tick, knock and a ringing part. k scales the pitch.</summary>
        public void Latch(float t0, float gain, float k)
        {
            Click(t0, gain, 1200f, 0.0008f);
            Thump(t0, gain * 0.35f, 320f * k, 220f * k, 0.006f, 0.018f);
            Ring(t0, gain * 0.5f, 1700f * k, 0.035f, 1f, 2950f * k, 0.025f, 0.6f, 4400f * k, 0.018f, 0.35f);
        }

        /// <summary>A spent shell hitting the floor and bouncing once.</summary>
        public void Shell(float t0, float gain)
        {
            Click(t0, gain, 2000f, 0.0006f);
            Ring(t0, gain, 3300f, 0.035f, 1f, 5100f, 0.025f, 0.5f);
            Click(t0 + 0.07f, gain * 0.4f, 2000f, 0.0006f);
            Ring(t0 + 0.07f, gain * 0.4f, 3300f, 0.03f, 1f, 5100f, 0.02f, 0.5f);
        }

        // -------------------------------------------------------------- whole-buffer processing
        /// <summary>Levels the buffer to 1 then saturates it: louder, denser, rounded peaks.</summary>
        public void Drive(float drive)
        {
            float m = Peak(d);
            if (m < 1e-6f) return;
            float th = (float)System.Math.Tanh(drive);
            for (int i = 0; i < d.Length; i++) d[i] = (float)System.Math.Tanh(d[i] / m * drive) / th;
        }

        /// <summary>One reflection off something nearby, duller than the original.</summary>
        public void Echo(float delay, float gain, float lp)
        {
            int k = S(delay);
            if (k <= 0 || k >= d.Length) return;
            float[] src = (float[])d.Clone();
            Biquad f = Biquad.LowPass(lp, 0.6f);
            for (int i = k; i < d.Length; i++) d[i] += gain * f.Run(src[i - k]);
        }

        /// <summary>Reverb (Freeverb, mono). scale stretches the space, size sets the decay, damp darkens the tail.</summary>
        public void Room(float scale, float size, float damp, float wet)
        {
            int[] combLen = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
            int[] apLen = { 556, 441, 341, 225 };
            float fb = 0.7f + 0.28f * Mathf.Clamp01(size);
            float[][] comb = new float[combLen.Length][];
            float[] store = new float[combLen.Length];
            int[] ci = new int[combLen.Length];
            for (int c = 0; c < comb.Length; c++) comb[c] = new float[Mathf.Max(1, Mathf.RoundToInt(combLen[c] * scale))];
            float[][] ap = new float[apLen.Length][];
            int[] ai = new int[apLen.Length];
            for (int a = 0; a < ap.Length; a++) ap[a] = new float[Mathf.Max(1, Mathf.RoundToInt(apLen[a] * scale))];

            int pre = S(0.006f * scale);
            float[] src = (float[])d.Clone();
            for (int i = 0; i < d.Length; i++)
            {
                float x = (i >= pre ? src[i - pre] : 0f) * 0.015f;
                float acc = 0f;
                for (int c = 0; c < comb.Length; c++)
                {
                    float[] buf = comb[c];
                    float o = buf[ci[c]];
                    store[c] = o * (1f - damp) + store[c] * damp;
                    buf[ci[c]] = x + store[c] * fb;
                    if (++ci[c] >= buf.Length) ci[c] = 0;
                    acc += o;
                }
                for (int a = 0; a < ap.Length; a++)
                {
                    float[] buf = ap[a];
                    float bo = buf[ai[a]];
                    buf[ai[a]] = acc + bo * 0.5f;
                    acc = bo - acc;
                    if (++ai[a] >= buf.Length) ai[a] = 0;
                }
                d[i] = src[i] + acc * wet * 3f;
            }
        }

        public void LowPassAll(float hz)
        {
            Biquad a = Biquad.LowPass(hz, 0.7f);
            for (int i = 0; i < d.Length; i++) d[i] = a.Run(d[i]);
        }

        /// <summary>Fades the last part out so the clip ends in silence.</summary>
        public void Fade(float seconds)
        {
            int n = Mathf.Min(d.Length, S(seconds));
            for (int i = 0; i < n; i++)
            {
                float w = (float)i / n;
                d[d.Length - 1 - i] *= 0.5f - 0.5f * Mathf.Cos(w * Mathf.PI);
            }
        }
    }
}
