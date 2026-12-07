using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays the SoundBank's sounds from a pool of voices: flat (2D) for your own actions and the menus,
/// placed in the world for everything happening around you. A placed sound is followed every frame
/// (Placement): it fades with distance on a natural curve, loses its highs with distance (air), and is
/// muffled by walls, less so when it can get round an edge. With 3D audio on (GameSettings.SpatialAudio)
/// it reaches each ear through a model of the head (Binaural, run by each voice's SpatialVoice), so you
/// hear it left or right, in front or behind, above or below, and it stays put as you turn; with 3D audio
/// off (or an output that isn't stereo) Unity's plain stereo panning places it instead.
/// The space around you adds its echo (RoomAcoustics, put on the listener); interface sounds and cues
/// inside your own head stay dry. Each play picks a different take and nudges the pitch so repeats
/// don't sound canned. Volumes follow GameSettings: Master on the audio listener, Effects and Interface
/// per sound. Created on first use; survives scene loads.
/// </summary>
public class Sfx : MonoBehaviour
{
    const int PoolSize = 32;
    public const float OpenAir = 22000f;

    class Voice
    {
        public AudioSource src;
        public AudioLowPassFilter lp;
        public SpatialVoice head;
        public readonly Placement place = new Placement();
        public bool placed;
        public Vector3 position;
        public int handle;
        public float volume;                 // before distance, walls and fading
        public float fadeStart = -1f, fadeTime;
    }

    static Sfx instance;
    static int handles;
    static bool stereoOut = true;           // the output is plain stereo (the head model needs two ears)
    static bool headWorks = true;           // false if a voice was handed other than two channels
    static readonly Dictionary<SfxId, AnimationCurve> curves = new Dictionary<SfxId, AnimationCurve>();
    static readonly RaycastHit[] hits = new RaycastHit[8];

    Voice[] pool;
    int next;
    float lastHover;
    readonly Dictionary<SfxId, int> lastTake = new Dictionary<SfxId, int>();
    AudioListener listener;
    float nextListenerSearch;

    static Sfx Instance
    {
        get
        {
            if (instance == null && Application.isPlaying)
            {
                GameObject go = new GameObject("[Sfx]");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Sfx>();
            }
            return instance;
        }
    }

    /// <summary>True while placed sounds go through the head model: 3D audio is on and the output is stereo.</summary>
    public static bool HeadModel { get { return GameSettings.SpatialAudio && stereoOut && headWorks; } }

    /// <summary>Creates the player and loads or builds every take of every clip up front, so the first shot doesn't hitch.</summary>
    public static void Warm()
    {
        if (Instance == null) return;
        foreach (SfxId id in SoundBank.All)
        {
            int n = SoundBank.Takes(id);
            for (int v = 0; v < n; v++) SoundBank.Get(id, v);
        }
    }

    void Awake()
    {
        pool = new Voice[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            GameObject go = new GameObject("Voice " + i);
            go.transform.SetParent(transform, false);
            Voice v = new Voice();
            v.src = go.AddComponent<AudioSource>();
            v.src.playOnAwake = false;
            v.src.loop = false;
            v.src.dopplerLevel = 0f;
            v.lp = go.AddComponent<AudioLowPassFilter>();
            v.lp.cutoffFrequency = OpenAir;
            v.lp.lowpassResonanceQ = 1f;
            v.lp.enabled = false;
            v.head = go.AddComponent<SpatialVoice>();   // after the low-pass: filters run in component order
            v.head.enabled = false;
            pool[i] = v;
        }
        stereoOut = AudioSettings.GetConfiguration().speakerMode == AudioSpeakerMode.Stereo;
        ApplyMaster();
        GameSettings.Changed += ApplyMaster;
        AudioSettings.OnAudioConfigurationChanged += OnAudioReset;
    }

    void OnDestroy()
    {
        GameSettings.Changed -= ApplyMaster;
        AudioSettings.OnAudioConfigurationChanged -= OnAudioReset;
        if (instance == this) instance = null;
    }

    static void ApplyMaster() { AudioListener.volume = GameSettings.MasterVolume; }

    /// <summary>A new output device (or format): check it is still stereo, and rebuild the head models for its sample rate.</summary>
    static void OnAudioReset(bool deviceWasChanged)
    {
        stereoOut = AudioSettings.GetConfiguration().speakerMode == AudioSpeakerMode.Stereo;
        foreach (SpatialVoice h in FindObjectsByType<SpatialVoice>(FindObjectsInactive.Include, FindObjectsSortMode.None)) h.Rebuild();
    }

    void Update()
    {
        ListenerTransform();   // keeps the room's echo on whichever listener is live
        float now = Time.unscaledTime;
        foreach (Voice v in pool)
        {
            if (!v.src.isPlaying)
            {
                if (v.head.enabled) v.head.enabled = false;
                v.placed = false;
                v.fadeStart = -1f;
                continue;
            }
            float fade = 1f;
            if (v.fadeStart >= 0f)
            {
                fade = 1f - (now - v.fadeStart) / Mathf.Max(0.01f, v.fadeTime);
                if (fade <= 0f)
                {
                    v.src.Stop();
                    v.head.enabled = false;
                    v.placed = false;
                    v.fadeStart = -1f;
                    continue;
                }
            }
            float gain = 1f;
            if (v.placed)
            {
                v.place.Update(v.position, v.src, v.lp, v.head);
                gain = v.place.Gain;
                CheckHead(v.head);
            }
            v.src.volume = Mathf.Clamp01(v.volume * gain * fade);
        }
    }

    // ---------------------------------------------------------------- playing
    /// <summary>Your own action: heard in both ears at full presence. Returns a handle for FadeOut (0 if nothing played).</summary>
    public static int Local(SfxId id, float volume = 1f, float pitch = 1f)
    {
        Sfx s = Instance;
        return s != null ? s.Play(id, volume * GameSettings.EffectsVolume, pitch, false, Vector3.zero, true) : 0;
    }

    /// <summary>Something happening in the world: placed, fading and dulling with distance.</summary>
    public static int At(SfxId id, Vector3 position, float volume = 1f, float pitch = 1f)
    {
        Sfx s = Instance;
        return s != null ? s.Play(id, volume * GameSettings.EffectsVolume, pitch, true, position, true) : 0;
    }

    /// <summary>A placed sound at this offset from the listener, in the listener's own space (x right, y up, z ahead): previews.</summary>
    public static int Near(SfxId id, Vector3 offset, float volume = 1f)
    {
        Sfx s = Instance;
        if (s == null) return 0;
        Transform l = s.ListenerTransform();
        return l != null ? At(id, l.position + l.rotation * offset, volume) : Local(id, volume);
    }

    /// <summary>Menu sounds.</summary>
    public static void Ui(SfxId id, float volume = 1f)
    {
        Sfx s = Instance;
        if (s == null) return;
        if (id == SfxId.UiHover)
        {
            // Sweeping the mouse over a row of buttons should patter, not roar
            if (Time.unscaledTime - s.lastHover < 0.05f) return;
            s.lastHover = Time.unscaledTime;
        }
        s.Play(id, volume * GameSettings.InterfaceVolume, 1f, false, Vector3.zero, false);
    }

    /// <summary>Fades out a sound that is still playing (e.g. a reload that was interrupted).</summary>
    public static void FadeOut(int handle, float seconds = 0.1f)
    {
        Sfx s = instance;
        if (s == null || handle == 0) return;
        foreach (Voice v in s.pool)
        {
            if (v.handle != handle || !v.src.isPlaying || v.fadeStart >= 0f) continue;
            v.fadeStart = Time.unscaledTime;
            v.fadeTime = seconds;
        }
    }

    /// <summary>
    /// A looping sound riding on an object (a rocket's motor, a gas column), removed with it.
    /// lifetime &gt; 0 fades it out over the end of that time, and lets it weaken as it goes (a canister emptying).
    /// </summary>
    public static void Attach(GameObject host, SfxId id, float volume = 1f, float lifetime = 0f)
    {
        Sfx s = Instance;
        if (s == null || host == null) return;
        SfxInfo info = SoundBank.Info(id);
        AudioClip clip = SoundBank.Get(id, 0);
        if (clip == null) return;

        GameObject go = new GameObject("Sfx " + id);
        go.transform.SetParent(host.transform, false);
        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;
        src.clip = clip;
        src.spatialBlend = 1f;
        src.dopplerLevel = Doppler(id);
        Spatialize(src, id, info);
        AudioLowPassFilter lp = go.AddComponent<AudioLowPassFilter>();
        lp.lowpassResonanceQ = 1f;
        SpatialVoice head = go.AddComponent<SpatialVoice>();
        head.enabled = false;
        SfxLoop loop = go.AddComponent<SfxLoop>();
        loop.Begin(id, src, lp, head, volume, lifetime);
        src.time = Random.Range(0f, clip.length * 0.9f);   // two loops started together mustn't phase
        src.Play();
    }

    /// <summary>How much a sound's pitch shifts as it rushes towards or away from you (the rocket's motor).</summary>
    public static float Doppler(SfxId id) { return id == SfxId.RocketMotor ? 0.7f : 0f; }

    /// <summary>Sounds that skip the room's echo: the interface, and cues heard inside your own head.</summary>
    public static bool Dry(SfxId id)
    {
        switch (id)
        {
            case SfxId.UiHover:
            case SfxId.UiClick:
            case SfxId.HitTick:
            case SfxId.KillConfirm:
            case SfxId.EarRing:
            case SfxId.Heartbeat:
            case SfxId.Hurt:
                return true;
        }
        return false;
    }

    int Play(SfxId id, float volume, float pitch, bool spatial, Vector3 position, bool vary)
    {
        SfxInfo info = SoundBank.Info(id);
        volume *= info.gain;
        if (volume <= 0.001f) return 0;
        if (spatial)
        {
            Transform l = ListenerTransform();
            if (l != null && (position - l.position).sqrMagnitude > info.maxDistance * info.maxDistance) return 0;   // out of earshot
        }
        AudioClip clip = SoundBank.Get(id, PickTake(id, SoundBank.Takes(id)));
        if (clip == null) return 0;

        // A free voice, or else the one that started longest ago
        Voice v = null;
        for (int i = 0; i < pool.Length && v == null; i++)
        {
            Voice c = pool[(next + i) % pool.Length];
            if (!c.src.isPlaying) v = c;
        }
        if (v == null) v = pool[next];
        next = (next + 1) % pool.Length;

        AudioSource src = v.src;
        src.Stop();
        src.clip = clip;
        src.pitch = Mathf.Clamp(pitch * (vary ? Random.Range(0.975f, 1.025f) : 1f), 0.3f, 3f);
        src.bypassListenerEffects = Dry(id);
        src.transform.position = spatial ? position : transform.position;
        v.volume = volume;
        v.position = position;
        v.placed = spatial;
        v.fadeStart = -1f;
        float gain = 1f;
        if (spatial)
        {
            v.place.Begin(id);
            v.place.Update(position, src, v.lp, v.head);
            gain = v.place.Gain;
        }
        else
        {
            src.spatialBlend = 0f;
            v.head.enabled = false;
            v.lp.cutoffFrequency = OpenAir;
            v.lp.enabled = false;
        }
        src.volume = Mathf.Clamp01(volume * gain);
        v.handle = ++handles;
        src.Play();
        return v.handle;
    }

    int PickTake(SfxId id, int takes)
    {
        if (takes <= 1) return 0;
        int last;
        if (!lastTake.TryGetValue(id, out last)) last = -1;
        int t = Random.Range(0, takes - (last >= 0 ? 1 : 0));
        if (last >= 0 && t >= last) t++;   // never the same take twice running
        lastTake[id] = t;
        return t;
    }

    /// <summary>Falls back to Unity's panning for good if a voice is handed other than the two channels the head model needs.</summary>
    static void CheckHead(SpatialVoice h)
    {
        if (!headWorks || h == null || !h.enabled) return;
        int ch = h.Head.SeenChannels;
        if (ch == 0 || ch == 2) return;
        headWorks = false;
        Debug.LogWarning("[Sfx] Sounds reach the filters with " + ch + " channels; 3D audio needs 2, so Unity's stereo panning places them instead.");
    }

    // ---------------------------------------------------------------- placing
    /// <summary>
    /// One placed sound's relation to the listener, brought up to date every frame (Sfx's voices, SfxLoop's
    /// loops): how loud and how dull it is at its distance and behind what, and where it is for the head model.
    /// </summary>
    public sealed class Placement
    {
        const float WallCheck = 0.1f;   // seconds between wall tests
        const float WallGlide = 0.08f;

        SfxId id;
        SfxInfo info;
        AnimationCurve curve;
        float wall, wallTarget, nextWallCheck;
        bool begun;

        /// <summary>Volume factor: walls, and distance too while the head model places it (Unity applies distance otherwise).</summary>
        public float Gain { get; private set; }
        /// <summary>Low-pass cutoff in Hz: air and walls.</summary>
        public float Cutoff { get; private set; }
        /// <summary>Metres from the listener.</summary>
        public float Distance { get; private set; }
        /// <summary>The head model places this sound (else Unity's stereo panning).</summary>
        public bool HeadModel { get; private set; }

        /// <summary>A new sound: the next Update jumps straight to where it is.</summary>
        public void Begin(SfxId id)
        {
            this.id = id;
            info = SoundBank.Info(id);
            curve = Curve(id, info);
            begun = false;
            wall = wallTarget = 0f;
            Gain = 1f;
            Cutoff = OpenAir;
            Distance = 0f;
        }

        /// <summary>Places the source at this world position for the current listener, and sets it up for the head model or Unity's panning.</summary>
        public void Update(Vector3 position, AudioSource src, AudioLowPassFilter lp, SpatialVoice head)
        {
            Sfx s = instance;
            Transform l = s != null ? s.ListenerTransform() : null;
            bool model = Sfx.HeadModel && head != null;
            bool restart = !begun;
            if (!begun || model != HeadModel)
            {
                HeadModel = model;
                if (model)
                {
                    src.spatialBlend = 0f;
                    head.enabled = true;
                    restart = true;
                }
                else
                {
                    src.spatialBlend = 1f;
                    Spatialize(src, id, info);
                    if (head != null) head.enabled = false;
                }
            }

            float now = Time.unscaledTime;
            Vector3 delta = l != null ? position - l.position : Vector3.zero;
            float dist = delta.magnitude;
            Distance = dist;
            float n = Mathf.Clamp01(dist / Mathf.Max(1f, info.maxDistance));
            // Air soaks up the highs: a far shot is a dull thud, a near one cracks
            float air = Mathf.Lerp(OpenAir, 1600f, Mathf.Pow(n, 0.55f));
            if (!begun || now >= nextWallCheck)
            {
                nextWallCheck = now + WallCheck + Random.Range(0f, 0.02f);   // spread the tests over frames
                wallTarget = l != null && dist > 1.5f ? Blocked(l.position, position) : 0f;
                if (!begun) wall = wallTarget;
            }
            wall = Mathf.Lerp(wall, wallTarget, 1f - Mathf.Exp(-Time.unscaledDeltaTime / WallGlide));
            float muffled = Mathf.Min(air * 0.35f, 2200f);
            Cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(air), Mathf.Log(muffled), wall));
            Gain = Mathf.Lerp(1f, 0.6f, wall) * (model ? curve.Evaluate(n) : 1f);
            if (lp != null)
            {
                lp.cutoffFrequency = Cutoff;
                lp.enabled = Cutoff < OpenAir - 100f;
            }
            if (model)
            {
                Binaural b = head.Head;
                if (l != null) b.Aim(l.InverseTransformDirection(delta), dist);
                else b.Aim(Vector3.forward, 10f);
                if (restart) b.Restart();
            }
            begun = true;
        }
    }

    // ---------------------------------------------------------------- distance and walls
    static void Spatialize(AudioSource src, SfxId id, SfxInfo info)
    {
        src.rolloffMode = AudioRolloffMode.Custom;
        src.minDistance = info.minDistance;
        src.maxDistance = info.maxDistance;
        src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Curve(id, info));
    }

    /// <summary>
    /// Loudness over distance (0..1 of maxDistance): full inside minDistance, then halving with each doubling
    /// of distance like sound in the open, easing to silence at maxDistance.
    /// </summary>
    static AnimationCurve Curve(SfxId id, SfxInfo info)
    {
        AnimationCurve c;
        if (curves.TryGetValue(id, out c)) return c;
        float r = Mathf.Clamp(info.minDistance / Mathf.Max(1f, info.maxDistance), 0.002f, 0.9f);
        List<Keyframe> keys = new List<Keyframe>();
        keys.Add(new Keyframe(0f, 1f, 0f, 0f));
        keys.Add(new Keyframe(r, Fall(r, r), -2f * r, Slope(r * 1.0001f, r)));
        for (float x = r * 1.8f; x < 0.97f; x *= 1.8f) keys.Add(new Keyframe(x, Fall(x, r), Slope(x, r), Slope(x, r)));
        keys.Add(new Keyframe(1f, 0f, Slope(1f, r), 0f));
        c = new AnimationCurve(keys.ToArray());
        curves[id] = c;
        return c;
    }

    /// <summary>The loudness a sound has at this distance (the same curve Unity's panning uses).</summary>
    public static float Rolloff(SfxId id, float distance)
    {
        SfxInfo info = SoundBank.Info(id);
        return Curve(id, info).Evaluate(Mathf.Clamp01(distance / Mathf.Max(1f, info.maxDistance)));
    }

    static float Fall(float x, float r) { return Mathf.Min(1f, r / Mathf.Max(x, 1e-4f)) * (1f - x * x); }

    static float Slope(float x, float r)
    {
        if (x <= r) return -2f * x;
        return -r * (1f - x * x) / (x * x) - 2f * r;
    }

    /// <summary>
    /// How walled off a sound is, 0..1: 0 with a clear line to it. With the line blocked, from 0.4 (it can
    /// still get round: past one side of the wall or over it is clear) up to 1 (shut in).
    /// </summary>
    public static float Blocked(Vector3 from, Vector3 to)
    {
        if (!Occluded(from, to)) return 0f;
        Vector3 side = Vector3.Cross(Vector3.up, to - from);
        side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.right;
        int shut = 0;
        if (Occluded(from, to + side * 0.8f)) shut++;
        if (Occluded(from, to - side * 0.8f)) shut++;
        if (Occluded(from, to + Vector3.up * 0.8f)) shut++;
        return 0.4f + 0.2f * shut;
    }

    /// <summary>True if level geometry (not players or loose props) stands between the two points.</summary>
    static bool Occluded(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        float len = dir.magnitude;
        if (len < 0.8f) return false;
        dir /= len;
        // Stop a little short: a sound on a wall's surface shouldn't count the wall itself
        int n = Physics.RaycastNonAlloc(from, dir, hits, len - 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.attachedRigidbody != null || c is CharacterController) continue;
            if (c.GetComponentInParent<Health>() != null) continue;
            return true;
        }
        return false;
    }

    Transform ListenerTransform()
    {
        if ((listener == null || !listener.isActiveAndEnabled) && Time.unscaledTime >= nextListenerSearch)
        {
            nextListenerSearch = Time.unscaledTime + 0.5f;
            listener = null;
            foreach (AudioListener a in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (a.isActiveAndEnabled) { listener = a; break; }
            if (listener != null && listener.GetComponent<RoomAcoustics>() == null) listener.gameObject.AddComponent<RoomAcoustics>();
        }
        return listener != null && listener.isActiveAndEnabled ? listener.transform : null;
    }
}
