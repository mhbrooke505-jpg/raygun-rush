using UnityEngine;

/// <summary>
/// The echo of the space around the listener. Sfx puts one on the active AudioListener, with an
/// AudioReverbFilter beside it, so it rings every sound you hear except the dry ones (menu clicks, hit
/// ticks, your own heartbeat: see Sfx.Dry). Four times a second it feels out the surroundings with rays:
/// how much is walled in, to the sides and overhead (the ground alone is open air), and how far off the
/// walls are. An open field stays dry (the recorded gunshots carry their own outdoor tail); under cover,
/// in a corridor or a room, the echo comes in with a length to suit the size, and moving between spaces glides.
/// </summary>
public class RoomAcoustics : MonoBehaviour
{
    const float Reach = 60f;
    const float Interval = 0.25f;
    const float Glide = 0.35f;   // seconds to settle into a new space

    /// <summary>What the rays found: the share of directions with a wall, their average distance, the nearest.</summary>
    public struct Space
    {
        public float enclosure, meanPath, nearest;
    }

    /// <summary>Reverb settings, in the AudioReverbFilter's units (millibels and seconds).</summary>
    public struct Echo
    {
        public float room, roomHF, decay, reflections, reflectionsDelay, reverbDelay;
    }

    static readonly RaycastHit[] hits = new RaycastHit[8];
    static Vector3[] directions;

    AudioReverbFilter filter;
    AudioListener listener;
    Echo now, target;
    bool measured;
    float nextMeasure, nextApply;

    /// <summary>
    /// The rays: evenly spread over the upper half of the sphere, horizon included. None point down: from
    /// head height a ray only a little below the horizon finds open ground a few metres off, and the ground
    /// is not a wall (an open field must stay dry).
    /// </summary>
    public static Vector3[] Directions
    {
        get
        {
            if (directions != null) return directions;
            const int n = 40;
            System.Collections.Generic.List<Vector3> list = new System.Collections.Generic.List<Vector3>();
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int i = 0; i < n; i++)
            {
                float y = 1f - (i + 0.5f) * 2f / n;
                float r = Mathf.Sqrt(1f - y * y);
                Vector3 d = new Vector3(Mathf.Cos(golden * i) * r, y, Mathf.Sin(golden * i) * r);
                if (d.y > -0.05f) list.Add(d);
            }
            directions = list.ToArray();
            return directions;
        }
    }

    /// <summary>Feels out the space around a point.</summary>
    public static Space Measure(Vector3 from)
    {
        Vector3[] dirs = Directions;
        int walls = 0;
        float sum = 0f, nearest = Reach;
        foreach (Vector3 d in dirs)
        {
            float dist = Nearest(from, d);
            if (dist >= Reach) continue;
            walls++;
            sum += dist;
            nearest = Mathf.Min(nearest, dist);
        }
        return new Space
        {
            enclosure = walls / (float)dirs.Length,
            meanPath = walls > 0 ? sum / walls : Reach,
            nearest = nearest,
        };
    }

    /// <summary>Distance to the nearest piece of level along a ray (Reach if none). Players and loose props don't count.</summary>
    static float Nearest(Vector3 from, Vector3 dir)
    {
        float best = Reach;
        int n = Physics.RaycastNonAlloc(from, dir, hits, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.attachedRigidbody != null || c is CharacterController) continue;
            if (c.GetComponentInParent<Health>() != null) continue;
            best = Mathf.Min(best, hits[i].distance);
        }
        return best;
    }

    /// <summary>
    /// The echo for a space. Its length follows Sabine's rule (decay = 0.04 x mean path / absorption), where
    /// every open direction counts as fully absorbing; its loudness follows how walled in the space is.
    /// </summary>
    public static Echo For(Space s)
    {
        float e = Mathf.Clamp01(s.enclosure);
        float wet = 0.55f * e;
        float absorption = Mathf.Lerp(1f, 0.25f, e);
        float path = Mathf.Clamp(s.meanPath, 0.5f, Reach);
        return new Echo
        {
            room = wet > 0.0005f ? Mathf.Clamp(2000f * Mathf.Log10(wet), -10000f, 0f) : -10000f,
            roomHF = Mathf.Clamp(-150f - 25f * path, -1500f, -100f),
            decay = Mathf.Clamp(0.04f * path / absorption, 0.15f, 3f),
            reflections = Mathf.Lerp(-400f, -1800f, Mathf.Clamp01(s.nearest / 10f)),
            reflectionsDelay = Mathf.Clamp(2f * s.nearest / Binaural.SpeedOfSound, 0.001f, 0.3f),
            reverbDelay = Mathf.Clamp(1.5f * path / Binaural.SpeedOfSound, 0.003f, 0.1f),
        };
    }

    /// <summary>The echo now in effect (for checks).</summary>
    public Echo Current { get { return now; } }

    void Awake()
    {
        filter = GetComponent<AudioReverbFilter>();
        if (filter == null) filter = gameObject.AddComponent<AudioReverbFilter>();
        filter.reverbPreset = AudioReverbPreset.User;
        filter.dryLevel = 0f;
        filter.roomLF = 0f;
        filter.decayHFRatio = 0.7f;
        filter.reverbLevel = 0f;
        filter.hfReference = 5000f;
        filter.lfReference = 250f;
        filter.diffusion = 100f;
        filter.density = 100f;
        now = target = For(new Space { enclosure = 0f, meanPath = Reach, nearest = Reach });
        Apply();
    }

    void Update()
    {
        if (listener == null) listener = GetComponent<AudioListener>();
        if (listener != null && !listener.isActiveAndEnabled) return;   // another listener is the ears now
        float t = Time.unscaledTime;
        if (t >= nextMeasure)
        {
            nextMeasure = t + Interval;
            target = For(Measure(transform.position));
            if (!measured) { now = target; measured = true; Apply(); }
        }
        float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / Glide);
        now.room = Mathf.Lerp(now.room, target.room, k);
        now.roomHF = Mathf.Lerp(now.roomHF, target.roomHF, k);
        now.decay = Mathf.Lerp(now.decay, target.decay, k);
        now.reflections = Mathf.Lerp(now.reflections, target.reflections, k);
        now.reflectionsDelay = Mathf.Lerp(now.reflectionsDelay, target.reflectionsDelay, k);
        now.reverbDelay = Mathf.Lerp(now.reverbDelay, target.reverbDelay, k);
        if (t >= nextApply)
        {
            nextApply = t + 0.1f;
            Apply();
        }
    }

    void Apply()
    {
        if (filter == null) return;
        filter.room = now.room;
        filter.roomHF = now.roomHF;
        filter.decayTime = now.decay;
        filter.reflectionsLevel = now.reflections;
        filter.reflectionsDelay = now.reflectionsDelay;
        filter.reverbDelay = now.reverbDelay;
    }
}
