using UnityEngine;

/// <summary>
/// Player options kept between runs (PlayerPrefs). Read by gameplay code, written by the menus.
/// Changed is raised after any value changes (the sound player and the camera listen).
/// Screen resolution and window mode are not stored here: Unity's player keeps those itself.
/// </summary>
public static class GameSettings
{
    public const float MinSensitivity = 0.1f;
    public const float MaxSensitivity = 3f;
    public const float MinFov = 50f;
    public const float MaxFov = 80f;
    /// <summary>The camera's vertical field of view in the player prefabs.</summary>
    public const float DefaultFov = 60f;

    public static event System.Action Changed;

    static readonly FloatPref sensitivity = new FloatPref("rr.lookSensitivity", 1f, MinSensitivity, MaxSensitivity);
    static readonly FloatPref fov = new FloatPref("rr.fov", DefaultFov, MinFov, MaxFov);
    static readonly FloatPref master = new FloatPref("rr.volMaster", 0.8f, 0f, 1f);
    static readonly FloatPref effects = new FloatPref("rr.volEffects", 1f, 0f, 1f);
    static readonly FloatPref ui = new FloatPref("rr.volInterface", 0.8f, 0f, 1f);
    static readonly FloatPref shake = new FloatPref("rr.screenShake", 1f, 0f, 1f);
    static readonly FloatPref invertY = new FloatPref("rr.invertY", 0f, 0f, 1f);
    static readonly FloatPref numbers = new FloatPref("rr.damageNumbers", 1f, 0f, 1f);
    static readonly FloatPref markers = new FloatPref("rr.hitMarkers", 1f, 0f, 1f);
    static readonly FloatPref vsync = new FloatPref("rr.vsync", 1f, 0f, 1f);
    static readonly FloatPref spatial = new FloatPref("rr.spatialAudio", 1f, 0f, 1f);

    /// <summary>
    /// False while a test changes settings for its own run: values then change for this session only and
    /// nothing is written to PlayerPrefs, so the player's own choices survive.
    /// </summary>
    public static bool Persist = true;

    /// <summary>Mouse look multiplier on top of each class's own look speed (1 = default).</summary>
    public static float LookSensitivity { get { return sensitivity.Value; } set { Set(sensitivity, value); } }
    /// <summary>Pushing the mouse forward looks down.</summary>
    public static bool InvertY { get { return invertY.Value > 0.5f; } set { Set(invertY, value ? 1f : 0f); } }
    /// <summary>Vertical field of view of the player's camera, in degrees.</summary>
    public static float FieldOfView { get { return fov.Value; } set { Set(fov, value); } }
    /// <summary>0 = no screen shake, 1 = full.</summary>
    public static float ScreenShake { get { return shake.Value; } set { Set(shake, value); } }
    public static bool DamageNumbers { get { return numbers.Value > 0.5f; } set { Set(numbers, value ? 1f : 0f); } }
    /// <summary>The marks around the crosshair when your shots land.</summary>
    public static bool HitMarkers { get { return markers.Value > 0.5f; } set { Set(markers, value ? 1f : 0f); } }

    /// <summary>Wait for the monitor's refresh (no tearing). Applied at once.</summary>
    public static bool VSync
    {
        get { return vsync.Value > 0.5f; }
        set
        {
            Set(vsync, value ? 1f : 0f);
            ApplyVSync();
        }
    }

    /// <summary>Built game only: in the editor the Game view's own VSync toggle rules, and the project's quality settings stay untouched.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplyVSync()
    {
        if (Application.isEditor) return;
        QualitySettings.vSyncCount = VSync ? 1 : 0;
    }

    /// <summary>Overall volume (applied to the audio listener).</summary>
    public static float MasterVolume { get { return master.Value; } set { Set(master, value); } }
    /// <summary>Weapons, explosions, hits.</summary>
    public static float EffectsVolume { get { return effects.Value; } set { Set(effects, value); } }
    /// <summary>Menu clicks.</summary>
    public static float InterfaceVolume { get { return ui.Value; } set { Set(ui, value); } }
    /// <summary>
    /// 3D audio: sounds around you reach each ear through a model of the head, so you hear them in front,
    /// behind, above or below (made for headphones). Off: plain left-right stereo panning.
    /// </summary>
    public static bool SpatialAudio { get { return spatial.Value > 0.5f; } set { Set(spatial, value ? 1f : 0f); } }

    public static void Save() { if (Persist) PlayerPrefs.Save(); }

    static void Set(FloatPref p, float v)
    {
        if (!p.Set(v)) return;
        if (Changed != null) Changed();
    }

    /// <summary>Converts the horizontal angle a player expects into the camera's vertical one (and back).</summary>
    public static float HorizontalFov(float verticalFov, float aspect)
    {
        float v = verticalFov * Mathf.Deg2Rad;
        return 2f * Mathf.Atan(Mathf.Tan(v * 0.5f) * aspect) * Mathf.Rad2Deg;
    }

    class FloatPref
    {
        readonly string key;
        readonly float def, min, max;
        float? value;

        public FloatPref(string key, float def, float min, float max)
        {
            this.key = key;
            this.def = def;
            this.min = min;
            this.max = max;
        }

        public float Value
        {
            get
            {
                if (!value.HasValue)
                {
                    float v = PlayerPrefs.GetFloat(key, def);
                    value = float.IsNaN(v) ? def : Mathf.Clamp(v, min, max);
                }
                return value.Value;
            }
        }

        /// <summary>Returns true if the value changed.</summary>
        public bool Set(float v)
        {
            if (float.IsNaN(v)) return false;
            v = Mathf.Clamp(v, min, max);
            if (value.HasValue && Mathf.Approximately(value.Value, v)) return false;
            value = v;
            if (Persist) PlayerPrefs.SetFloat(key, v);
            return true;
        }
    }
}
