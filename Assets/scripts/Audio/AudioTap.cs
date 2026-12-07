#if DEVELOPMENT_BUILD || UNITY_EDITOR
using UnityEngine;

/// <summary>
/// Test only (AudioSmokeTest): records what reaches the audio listener it sits on, after every other
/// filter there (the room's echo included), and silences the output so a test run makes no sound.
/// </summary>
public class AudioTap : MonoBehaviour
{
    const int Capacity = 48000 * 8;

    readonly object gate = new object();
    readonly float[] left = new float[Capacity], right = new float[Capacity];
    int count;
    bool recording;
    volatile int blocks, channels;

    /// <summary>Audio blocks seen so far (0: no audio is running).</summary>
    public int Blocks { get { return blocks; } }
    public int Channels { get { return channels; } }

    public void Begin()
    {
        lock (gate)
        {
            count = 0;
            recording = true;
        }
    }

    public void End(out float[] l, out float[] r)
    {
        lock (gate)
        {
            recording = false;
            l = new float[count];
            r = new float[count];
            System.Array.Copy(left, l, count);
            System.Array.Copy(right, r, count);
        }
    }

    void OnAudioFilterRead(float[] data, int ch)
    {
        channels = ch;
        blocks++;
        if (ch <= 0) return;
        lock (gate)
        {
            if (recording)
            {
                for (int i = 0; i + ch - 1 < data.Length && count < Capacity; i += ch)
                {
                    left[count] = data[i];
                    right[count] = ch > 1 ? data[i + 1] : data[i];
                    count++;
                }
            }
        }
        System.Array.Clear(data, 0, data.Length);
    }
}
#endif
