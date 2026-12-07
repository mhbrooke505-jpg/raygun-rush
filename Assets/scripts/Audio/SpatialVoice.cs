using UnityEngine;

/// <summary>
/// Runs a Binaural head model on the sound of the AudioSource beside it. Sfx gives one to every voice and
/// loop, enables it while 3D audio places that sound, and aims it every frame. Must sit after the
/// AudioLowPassFilter (filters run in component order; the head model then works on the muffled sound).
/// </summary>
public class SpatialVoice : MonoBehaviour
{
    Binaural head;

    /// <summary>The head model (game thread only).</summary>
    public Binaural Head
    {
        get
        {
            if (head == null) head = new Binaural(AudioSettings.outputSampleRate);
            return head;
        }
    }

    /// <summary>After the output device changes (its sample rate may have too). Game thread.</summary>
    public void Rebuild() { head = new Binaural(AudioSettings.outputSampleRate); }

    void Awake() { if (head == null) head = new Binaural(AudioSettings.outputSampleRate); }

    void OnAudioFilterRead(float[] data, int channels)
    {
        Binaural h = head;
        if (h != null) h.Process(data, channels);
    }
}
