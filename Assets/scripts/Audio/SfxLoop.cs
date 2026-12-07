using UnityEngine;

/// <summary>
/// A looping sound attached to an object by Sfx.Attach: keeps its volume in step with the Effects
/// setting, places it every frame like any placed sound (distance, air, walls, and the head model with
/// 3D audio on), fades it in, and (when it has a lifetime) weakens it as it goes and fades it out at the end.
/// A loop that rushes past (the rocket's motor) drops in pitch: Unity does that for its own panning, and
/// this does it while the head model places the sound.
/// </summary>
public class SfxLoop : MonoBehaviour
{
    const float FadeIn = 0.15f;
    const float FadeOutTime = 0.9f;

    readonly Sfx.Placement place = new Sfx.Placement();
    AudioSource src;
    AudioLowPassFilter lp;
    SpatialVoice head;
    float volume, gain, start, life, doppler;
    float lastDistance = -1f, away;   // how fast it is moving away from you, m/s (negative: closing in)
    bool shifted;

    public void Begin(SfxId id, AudioSource src, AudioLowPassFilter lp, SpatialVoice head, float volume, float lifetime)
    {
        this.src = src;
        this.lp = lp;
        this.head = head;
        this.volume = volume;
        gain = SoundBank.Info(id).gain;
        doppler = Sfx.Doppler(id);
        life = lifetime;
        start = Time.time;
        place.Begin(id);
        Refresh();
    }

    void Update() { Refresh(); }

    void Refresh()
    {
        if (src == null) return;
        place.Update(transform.position, src, lp, head);

        if (place.HeadModel && doppler > 0f)
        {
            float dt = Time.deltaTime;
            float d = place.Distance;
            if (lastDistance >= 0f && dt > 0f)
            {
                float speed = (d - lastDistance) / dt;
                if (Mathf.Abs(speed) < 150f) away = Mathf.Lerp(away, speed, 1f - Mathf.Exp(-dt * 12f));   // not a teleport
            }
            lastDistance = d;
            src.pitch = Mathf.Clamp(Binaural.SpeedOfSound / (Binaural.SpeedOfSound + doppler * away), 0.5f, 2f);
            shifted = true;
        }
        else if (shifted)
        {
            src.pitch = 1f;
            shifted = false;
            lastDistance = -1f;
            away = 0f;
        }

        float age = Time.time - start;
        float v = volume * gain * GameSettings.EffectsVolume * place.Gain * Mathf.Clamp01(age / FadeIn);
        if (life > 0f)
        {
            v *= Mathf.Clamp01((life - age) / FadeOutTime) * Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(age / life));
            if (age >= life) { Destroy(gameObject); return; }
        }
        src.volume = v;
    }
}
