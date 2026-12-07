#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Raygun Rush > Export Sounds: writes every take of every sound, as the game plays it (the recording, or
/// the synthesized take where there is none), to a folder as 16-bit WAV files, plus sounds.txt with level
/// measurements, to listen to them outside the game.
/// Batch: -executeMethod SoundExport.ExportBatch -soundOut dir
/// </summary>
public static class SoundExport
{
    [MenuItem("Raygun Rush/Export Sounds (WAV)")]
    static void ExportMenu()
    {
        string dir = EditorUtility.SaveFolderPanel("Export sounds to", "", "Raygun Rush Sounds");
        if (string.IsNullOrEmpty(dir)) return;
        ExportAll(dir);
        EditorUtility.RevealInFinder(dir);
    }

    public static void ExportBatch()
    {
        string dir = null;
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-soundOut") dir = args[i + 1];
        bool ok = false;
        try
        {
            if (string.IsNullOrEmpty(dir)) throw new System.ArgumentException("-soundOut <folder> is required");
            ExportAll(dir);
            ok = true;
        }
        catch (System.Exception e) { Debug.LogException(e); }
        NetworkSetup.LeaveGameSceneOpen();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static void ExportAll(string dir)
    {
        Directory.CreateDirectory(dir);
        StringBuilder report = new StringBuilder();
        report.AppendLine("sound                take  source    len_s  peak_dB  rms50ms_dB  rms_0.2s_dB  rms_0.5s_dB  rms_last10%_dB  brightness_Hz");
        foreach (SfxId id in SoundBank.All)
        {
            bool rec = SoundBank.IsRecorded(id);
            int takes = SoundBank.Takes(id);
            for (int v = 0; v < takes; v++)
            {
                float[] d = rec ? Samples(SoundBank.Get(id, v)) : SoundBank.Synthesize(id, v);
                if (!rec)
                {
                    float peak = SoundBank.Peak(d);
                    if (peak > 1e-6f) for (int i = 0; i < d.Length; i++) d[i] *= 0.9f / peak;   // as played
                }
                WriteWav(Path.Combine(dir, id + "_" + v + ".wav"), d);
                int n = d.Length;
                report.AppendLine(string.Format("{0,-20} {1,4}  {2,-8}  {3,5:0.00}  {4,7:0.0}  {5,10:0.0}  {6,11:0.0}  {7,11:0.0}  {8,14:0.0}  {9,13:0}",
                    id, v, rec ? "recorded" : "synth", n / (float)SoundBank.Rate, Db(PeakOf(d, 0, n)), Db(Rms(d, 0, Sec(0.05f))),
                    Db(Rms(d, Sec(0.2f), Sec(0.25f))), Db(Rms(d, Sec(0.5f), Sec(0.55f))), Db(Rms(d, n - n / 10, n)), Brightness(d)));
            }
        }
        File.WriteAllText(Path.Combine(dir, "sounds.txt"), report.ToString());
        Debug.Log("[Raygun Rush] Sounds exported to " + dir + "\n" + report);
    }

    /// <summary>A recorded clip's samples, mixed to mono.</summary>
    public static float[] Samples(AudioClip c)
    {
        if (c.loadState != AudioDataLoadState.Loaded) c.LoadAudioData();
        float[] all = new float[c.samples * c.channels];
        if (!c.GetData(all, 0)) throw new System.InvalidOperationException("could not read " + c.name);
        if (c.channels == 1) return all;
        float[] d = new float[c.samples];
        for (int i = 0; i < c.samples; i++)
        {
            float s = 0f;
            for (int k = 0; k < c.channels; k++) s += all[i * c.channels + k];
            d[i] = s / c.channels;
        }
        return d;
    }

    static int Sec(float s) { return Mathf.RoundToInt(s * SoundBank.Rate); }

    static float Db(float x) { return 20f * Mathf.Log10(Mathf.Max(1e-6f, x)); }

    static float PeakOf(float[] d, int a, int b)
    {
        float m = 0f;
        for (int i = Mathf.Max(0, a); i < Mathf.Min(d.Length, b); i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
        return m;
    }

    static float Rms(float[] d, int a, int b)
    {
        a = Mathf.Max(0, a);
        b = Mathf.Min(d.Length, b);
        if (b <= a) return 0f;
        double s = 0;
        for (int i = a; i < b; i++) s += d[i] * d[i];
        return (float)System.Math.Sqrt(s / (b - a));
    }

    /// <summary>
    /// A rough "centre of brightness": the zero-crossing rate of the loudest 100 ms, in Hz
    /// (about 100-300 for a boom, a few thousand for a hiss).
    /// </summary>
    static float Brightness(float[] d)
    {
        int w = Sec(0.1f), best = 0;
        double bestE = -1;
        for (int start = 0; start + w <= d.Length; start += w / 2)
        {
            double e = 0;
            for (int i = start; i < start + w; i++) e += d[i] * d[i];
            if (e > bestE) { bestE = e; best = start; }
        }
        int crossings = 0, end = Mathf.Min(d.Length, best + w);
        for (int i = best + 1; i < end; i++) if ((d[i] >= 0f) != (d[i - 1] >= 0f)) crossings++;
        return crossings * 0.5f / Mathf.Max(1e-3f, (end - best) / (float)SoundBank.Rate);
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
            w.Write(SoundBank.Rate);
            w.Write(SoundBank.Rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(bytes);
            foreach (float s in d) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
        }
    }
}
#endif
