#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Raw recordings import as uncompressed 44.1 kHz so the lab reads exact samples.</summary>
public class SfxLabImport : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.Contains("/_RawSfx/")) return;
        AudioImporter imp = (AudioImporter)assetImporter;
        imp.forceToMono = false;
        imp.loadInBackground = false;
        AudioImporterSampleSettings s = imp.defaultSampleSettings;
        s.loadType = AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = AudioCompressionFormat.PCM;
        s.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
        s.sampleRateOverride = 44100;
        imp.defaultSampleSettings = s;
    }
}

/// <summary>Scratch tool (lives only in the test copy): measures raw recordings and draws spectrograms.</summary>
public static partial class SfxLab
{
    public const string RawRoot = "Assets/_RawSfx";
    public const int R = 44100;

    public class Src
    {
        public string name;
        public int channels;
        public float corr;
        public string mixNote;
        public float[] mono;
        public float[][] chan;
    }

    static string Arg(string key)
    {
        string[] a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
        return null;
    }

    static readonly Dictionary<string, Src> cache = new Dictionary<string, Src>();

    public static Src Load(string rel)
    {
        Src s;
        if (cache.TryGetValue(rel, out s)) return s;
        string path = RawRoot + "/" + rel;
        AudioImporter imp = AssetImporter.GetAtPath(path) as AudioImporter;
        if (imp == null) throw new Exception("not an audio asset: " + path);
        AudioImporterSampleSettings st = imp.defaultSampleSettings;
        if (st.compressionFormat != AudioCompressionFormat.PCM || st.sampleRateSetting != AudioSampleRateSetting.OverrideSampleRate || st.sampleRateOverride != R || st.loadType != AudioClipLoadType.DecompressOnLoad)
        {
            st.loadType = AudioClipLoadType.DecompressOnLoad;
            st.compressionFormat = AudioCompressionFormat.PCM;
            st.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            st.sampleRateOverride = R;
            imp.defaultSampleSettings = st;
            imp.forceToMono = false;
            imp.SaveAndReimport();
        }
        AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (c == null) throw new Exception("missing " + path);
        if (c.frequency != R) throw new Exception(path + " is " + c.frequency + " Hz");
        if (c.loadState != AudioDataLoadState.Loaded) c.LoadAudioData();
        int ch = c.channels;
        float[] all = new float[c.samples * ch];
        if (!c.GetData(all, 0)) throw new Exception("GetData failed " + path);
        s = new Src { name = rel, channels = ch, mono = new float[c.samples], chan = new float[ch][] };
        for (int k = 0; k < ch; k++)
        {
            s.chan[k] = new float[c.samples];
            for (int i = 0; i < c.samples; i++) s.chan[k][i] = all[i * ch + k];
        }
        if (ch == 1) Array.Copy(all, s.mono, c.samples);
        else
        {
            double el = 0, er = 0, elr = 0, em = 0;
            for (int i = 0; i < c.samples; i++)
            {
                float l = all[i * ch], r = all[i * ch + 1];
                el += l * l; er += r * r; elr += l * r;
                float m = 0.5f * (l + r);
                em += m * m;
            }
            s.corr = (float)(elr / Math.Sqrt(Math.Max(1e-12, el * er)));
            double mean = 0.5 * (el + er);
            if (em < 0.25 * mean)
            {
                bool left = el >= er;
                for (int i = 0; i < c.samples; i++) s.mono[i] = all[i * ch + (left ? 0 : 1)];
                s.mixNote = left ? "left channel" : "right channel";
            }
            else
            {
                for (int i = 0; i < c.samples; i++)
                {
                    float sum = 0f;
                    for (int k = 0; k < ch; k++) sum += all[i * ch + k];
                    s.mono[i] = sum / ch;
                }
                s.mixNote = "mid";
            }
        }
        cache[rel] = s;
        return s;
    }

    public static float Db(float x) { return 20f * Mathf.Log10(Mathf.Max(1e-7f, x)); }

    public static float[] Envelope(float[] d, int hop)
    {
        int n = Mathf.Max(1, d.Length / hop);
        float[] e = new float[n];
        for (int f = 0; f < n; f++)
        {
            double s = 0;
            int a = f * hop, b = Mathf.Min(d.Length, a + hop);
            for (int i = a; i < b; i++) s += d[i] * d[i];
            e[f] = (float)Math.Sqrt(s / Mathf.Max(1, b - a));
        }
        return e;
    }

    public static float Zcr(float[] d, int a, int b)
    {
        a = Mathf.Max(1, a); b = Mathf.Min(d.Length, b);
        int z = 0;
        for (int i = a; i < b; i++) if ((d[i] >= 0f) != (d[i - 1] >= 0f)) z++;
        return z * 0.5f * R / Mathf.Max(1, b - a);
    }

    // ------------------------------------------------------------------ analyse
    public static void AnalyzeBatch()
    {
        bool ok = false;
        try
        {
            string outDir = Arg("-labOut");
            Directory.CreateDirectory(outDir);
            string[] pics = (Arg("-pics") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            StringBuilder sb = new StringBuilder();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { RawRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string rel = path.Substring(RawRoot.Length + 1);
                Src s = Load(rel);
                Describe(sb, s);
                foreach (string p in pics)
                    if (rel.Contains(p)) Spectrogram(s.mono, Path.Combine(outDir, rel.Replace('/', '_') + ".png"));
            }
            File.WriteAllText(Path.Combine(outDir, "analysis.txt"), sb.ToString());
            ok = true;
        }
        catch (Exception e) { Debug.LogException(e); }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static void Describe(StringBuilder sb, Src s)
    {
        float[] d = s.mono;
        float peak = 0f;
        foreach (float x in d) peak = Mathf.Max(peak, Mathf.Abs(x));
        const int hop = 441;
        float[] e = Envelope(d, hop);
        float ep = 0f;
        foreach (float x in e) ep = Mathf.Max(ep, x);
        float[] sorted = (float[])e.Clone();
        Array.Sort(sorted);
        float floor = sorted[sorted.Length / 10];
        sb.AppendFormat("=== {0}  ch{1} corr{2:0.00} {3}  {4:0.000}s  peak {5:0.0}dB  rmsMax10ms {6:0.0}dB  floor {7:0.0}dB\n",
            s.name, s.channels, s.corr, s.mixNote, d.Length / (float)R, Db(peak), Db(ep), Db(floor));
        float thr = Mathf.Max(floor * 4f, ep * 0.01f);   // 12 dB over the floor, or 40 dB under the loudest moment
        int start = -1, lastAbove = -1, maxF = -1, count = 0;
        float mx = 0f;
        for (int f = 0; f <= e.Length; f++)
        {
            bool above = f < e.Length && e[f] > thr;
            if (above)
            {
                if (start < 0) { start = f; mx = 0f; }
                lastAbove = f;
                if (e[f] > mx) { mx = e[f]; maxF = f; }
            }
            else if (start >= 0 && (f == e.Length || f - lastAbove >= 6))
            {
                if (count < 60)
                    sb.AppendFormat("   ev {0,7:0.000}-{1,7:0.000}s  max {2,6:0.0}dB @{3:0.000}  zcr {4,6:0}Hz\n",
                        start * hop / (float)R, (lastAbove + 1) * hop / (float)R, Db(mx), maxF * hop / (float)R,
                        Zcr(d, maxF * hop - 600, maxF * hop + 900));
                count++;
                start = -1;
            }
        }
        if (count > 60) sb.AppendFormat("   ... {0} events\n", count);
        if (d.Length > R * 1.2f)
        {
            float[] c = Envelope(d, R / 20);
            sb.Append("   50ms dB:");
            for (int i = 0; i < c.Length; i++) sb.Append(i % 20 == 0 ? "\n   " + (i / 20) + "s " : " ").Append(Mathf.RoundToInt(Db(c[i])));
            sb.Append('\n');
        }
    }

    // ------------------------------------------------------------------ pictures
    public static void Spectrogram(float[] d, string file)
    {
        const int N = 1024, H = 220, WH = 70;
        float secs = d.Length / (float)R;
        float pxPerSec = secs <= 8f ? 200f : 1600f / secs;
        int W = Mathf.Max(50, Mathf.CeilToInt(secs * pxPerSec));
        Texture2D t = new Texture2D(W, H + WH, TextureFormat.RGB24, false);
        Color32[] px = new Color32[W * (H + WH)];
        float[] re = new float[N], im = new float[N], win = new float[N];
        for (int i = 0; i < N; i++) win[i] = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * i / (N - 1));
        float[,] mag = new float[W, H];
        float top = -200f;
        for (int x = 0; x < W; x++)
        {
            int c = Mathf.RoundToInt(x / pxPerSec * R);
            for (int i = 0; i < N; i++)
            {
                int k = c - N / 2 + i;
                re[i] = k >= 0 && k < d.Length ? d[k] * win[i] : 0f;
                im[i] = 0f;
            }
            Fft(re, im);
            for (int y = 0; y < H; y++)
            {
                float f = 40f * Mathf.Pow(20000f / 40f, y / (float)(H - 1));
                int b = Mathf.Clamp(Mathf.RoundToInt(f / R * N), 1, N / 2 - 1);
                float m = Db(Mathf.Sqrt(re[b] * re[b] + im[b] * im[b]));
                mag[x, y] = m;
                top = Mathf.Max(top, m);
            }
        }
        for (int x = 0; x < W; x++)
        {
            for (int y = 0; y < H; y++)
            {
                float v = Mathf.Clamp01((mag[x, y] - (top - 80f)) / 80f);
                px[y * W + x] = Heat(v);
            }
            // waveform strip: peak per column
            int a = Mathf.RoundToInt(x / pxPerSec * R), b = Mathf.Min(d.Length, Mathf.RoundToInt((x + 1) / pxPerSec * R));
            float p = 0f;
            for (int i = a; i < b; i++) p = Mathf.Max(p, Mathf.Abs(d[i]));
            int hgt = Mathf.RoundToInt(Mathf.Clamp01((Db(p) + 60f) / 60f) * (WH - 4));
            for (int y = 0; y < WH; y++)
                px[(H + y) * W + x] = y < hgt ? new Color32(220, 220, 220, 255) : new Color32(25, 25, 30, 255);
        }
        // time ticks: every 0.1 s short, 0.5 s longer, 1 s full height
        for (float s = 0f; s <= secs; s += 0.1f)
        {
            int x = Mathf.RoundToInt(s * pxPerSec);
            if (x >= W) break;
            int tenth = Mathf.RoundToInt(s * 10f);
            int len = tenth % 10 == 0 ? H + WH : tenth % 5 == 0 ? 40 : 14;
            Color32 col = tenth % 10 == 0 ? new Color32(0, 255, 120, 255) : new Color32(255, 255, 255, 255);
            for (int y = 0; y < len; y++) px[(H + WH - 1 - y) * W + x] = col;
        }
        // frequency guides at 100 Hz, 1 kHz, 10 kHz
        foreach (float f in new[] { 100f, 1000f, 10000f })
        {
            int y = Mathf.RoundToInt(Mathf.Log(f / 40f) / Mathf.Log(20000f / 40f) * (H - 1));
            for (int x = 0; x < W; x += 4) px[y * W + x] = new Color32(0, 200, 255, 255);
        }
        t.SetPixels32(px);
        t.Apply(false);
        File.WriteAllBytes(file, t.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(t);
    }

    static Color32 Heat(float v)
    {
        float r = Mathf.Clamp01(v * 3f), g = Mathf.Clamp01(v * 3f - 1f), b = Mathf.Clamp01(v * 3f - 2f);
        return new Color32((byte)(r * 255), (byte)(g * 255), (byte)(Mathf.Max(b, 0.15f * (1f - v)) * 255), 255);
    }

    public static void Fft(float[] re, float[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                float tr = re[i]; re[i] = re[j]; re[j] = tr;
                float ti = im[i]; im[i] = im[j]; im[j] = ti;
            }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            float ang = -2f * Mathf.PI / len;
            float wr = Mathf.Cos(ang), wi = Mathf.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                float cr = 1f, ci = 0f;
                for (int k = 0; k < len / 2; k++)
                {
                    int a = i + k, b = i + k + len / 2;
                    float xr = re[b] * cr - im[b] * ci, xi = re[b] * ci + im[b] * cr;
                    re[b] = re[a] - xr; im[b] = im[a] - xi;
                    re[a] += xr; im[a] += xi;
                    float ncr = cr * wr - ci * wi;
                    ci = cr * wi + ci * wr;
                    cr = ncr;
                }
            }
        }
    }
}
#endif
