#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using UnityEngine;

/// <summary>
/// Checks 3D audio in the running game, for development builds only. Start the game with
///   -rr-test audio
/// It puts its own ears (a listener with an AudioTap) high above the menu scene, plays the game's own
/// sounds around them through Sfx, and measures what reaches each ear: which ear is louder and earlier,
/// front against back, distance, walls, Unity's own panning with 3D audio off, and a room's echo.
/// The output is silenced while it runs, and settings change for this run only. Logs "[AudioTest]
/// PASS/FAIL ..." lines and exits with code 0 (all passed) or 1.
/// </summary>
public class AudioSmokeTest : MonoBehaviour
{
    static readonly Vector3 Origin = new Vector3(0f, 3000f, 0f);

    int checks, failures;
    bool finished;
    Transform ears;
    AudioTap tap;
    RoomAcoustics room;
    float[] capL, capR;

    public static void Begin()
    {
        GameObject go = new GameObject("[AudioSmokeTest]");
        DontDestroyOnLoad(go);
        AudioSmokeTest t = go.AddComponent<AudioSmokeTest>();
        t.StartCoroutine(t.Run());
        t.StartCoroutine(t.Watchdog());
    }

    IEnumerator Run()
    {
        Log("audio test started");
        GameSettings.Persist = false;
        GameSettings.MasterVolume = 1f;
        GameSettings.EffectsVolume = 1f;
        GameSettings.InterfaceVolume = 1f;
        GameSettings.SpatialAudio = true;
        yield return new WaitForSecondsRealtime(1f);   // the menu scene is up

        foreach (AudioListener a in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) a.enabled = false;
        GameObject go = new GameObject("[Test Ears]");
        DontDestroyOnLoad(go);
        ears = go.transform;
        ears.position = Origin;
        go.AddComponent<AudioListener>();
        room = go.AddComponent<RoomAcoustics>();   // before the tap, so the tap hears the echo
        tap = go.AddComponent<AudioTap>();
        // Open ground under the ears, as in the arena (it must not count as walls)
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "[Test Ground]";
        ground.transform.position = Origin + new Vector3(0f, -2.2f, 0f);
        ground.transform.localScale = new Vector3(400f, 1f, 400f);
        Physics.SyncTransforms();
        Sfx.Warm();
        yield return new WaitForSecondsRealtime(1f);   // Sfx finds the new listener

        int rate = AudioSettings.outputSampleRate;
        Check("audio is running and reaches the listener", rate > 0 && tap.Blocks > 0, rate + " Hz, " + tap.Blocks + " blocks, " + tap.Channels + " channels");
        if (rate <= 0 || tap.Blocks == 0) { Finish(); yield break; }
        float lag = Binaural.MaxLag * rate;

        // --- 3D audio on: a steady hiss in each direction
        GameObject host = Source(new Vector3(5f, 0f, 0f));
        yield return Settle(0.4f);
        yield return Capture(0.6f);
        float rIld = Ild(), rLag = Lag();
        SpatialVoice sv = host.GetComponentInChildren<SpatialVoice>();
        Check("the head model is on for a placed sound and gets two channels", sv != null && sv.enabled && sv.Head.SeenChannels == 2,
            sv != null ? sv.Head.SeenChannels + " channels" : "none");
        // The far ear lags 0.66 ms in the treble and more in the bass (the head's shadow adds to it, as a real head's
        // does: about 0.8 ms), so a hiss's lag lies between the two
        Check("3D audio: a hiss on the right is louder and earlier in the right ear", rIld > 4f && LagFits(rLag, lag),
            Fmt(rIld) + " dB, left ear " + rLag + " samples late (head " + lag.ToString("0.0") + " in the treble)");

        // Turn round: the same hiss is now on the left
        ears.rotation = Quaternion.Euler(0f, 180f, 0f);
        yield return Settle(0.3f);
        yield return Capture(0.5f);
        float tIld = Ild(), tLag = Lag();
        Check("3D audio: turn round and it is on the left, live", tIld < -4f && LagFits(-tLag, lag), Fmt(tIld) + " dB, " + tLag + " samples");
        ears.rotation = Quaternion.identity;
        Destroy(host);

        float frontLevel, frontTreble, nearLevel;
        host = Source(new Vector3(0f, 0f, 5f));
        yield return Settle(0.4f);
        yield return Capture(0.6f);
        frontLevel = Level();
        frontTreble = Treble();
        nearLevel = frontLevel;
        float fIld = Ild();
        int fLag = Lag();
        Destroy(host);

        host = Source(new Vector3(0f, 0f, -5f));
        yield return Settle(0.4f);
        yield return Capture(0.6f);
        float backTreble = Treble(), bIld = Ild();
        Destroy(host);
        Check("3D audio: ahead and behind reach both ears alike; behind sounds duller",
            Mathf.Abs(fIld) < 0.5f && Mathf.Abs(fLag) <= 1 && Mathf.Abs(bIld) < 0.5f && frontTreble - backTreble > 3f,
            "behind " + Fmt(backTreble - frontTreble) + " dB above 4 kHz");

        host = Source(new Vector3(0f, 0f, 15f));
        yield return Settle(0.4f);
        yield return Capture(0.6f);
        float farLevel = Level();
        Destroy(host);
        float headDrop = nearLevel - farLevel;

        // A wall between: quieter and duller
        host = Source(new Vector3(0f, 0f, 8f));
        yield return Settle(0.4f);
        yield return Capture(0.5f);
        float openLevel = Level(), openTreble = Treble();
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = ears.position + new Vector3(0f, 0f, 3f);
        wall.transform.localScale = new Vector3(12f, 12f, 0.5f);
        Physics.SyncTransforms();
        yield return Settle(0.6f);
        yield return Capture(0.5f);
        float walledLevel = Level(), walledTreble = Treble();
        Destroy(wall);
        Destroy(host);
        Check("a wall between muffles the sound", openLevel - walledLevel > 3f && openTreble - walledTreble > 10f,
            Fmt(walledLevel - openLevel) + " dB, " + Fmt(walledTreble - openTreble) + " dB above 4 kHz");

        // A one-shot from the pool, to the right. A blast is mostly bass, which the head barely shadows: it is
        // placed by the far ear's lag, with a few dB of level
        Sfx.At(SfxId.Explosion, ears.position + new Vector3(10f, 0f, 0f));
        yield return Capture(0.6f);
        float shotIld = Ild();
        int shotLag = Lag();
        Check("3D audio: a blast on the right is heard on the right", shotIld > 1.5f && LagFits(shotLag, lag),
            Fmt(shotIld) + " dB, left ear " + shotLag + " samples late");
        yield return Settle(2.5f);

        // --- 3D audio off: Unity's own panning, at the same loudness and over the same distances
        GameSettings.SpatialAudio = false;
        host = Source(new Vector3(5f, 0f, 0f));
        yield return Settle(0.4f);
        yield return Capture(0.6f);
        float nIld = Ild();
        Destroy(host);
        host = Source(new Vector3(0f, 0f, 5f));
        yield return Settle(0.4f);
        yield return Capture(0.6f);
        float nFront = Level();
        Destroy(host);
        host = Source(new Vector3(0f, 0f, 15f));
        yield return Settle(0.4f);
        yield return Capture(0.6f);
        float nFar = Level();
        Destroy(host);
        Check("3D audio off: Unity pans a sound on the right to the right", nIld > 6f, Fmt(nIld) + " dB");
        Check("3D audio on and off are equally loud ahead", Mathf.Abs(frontLevel - nFront) < 1.5f,
            "on " + Fmt(frontLevel) + " dB, off " + Fmt(nFront) + " dB");
        Check("3D audio fades with distance just as Unity does", Mathf.Abs(headDrop - (nFront - nFar)) < 1f && headDrop > 3f,
            "5 m to 15 m: on " + Fmt(-headDrop) + " dB, off " + Fmt(nFar - nFront) + " dB");
        GameSettings.SpatialAudio = true;

        // --- The room's echo: a closed room around the ears rings, the open air doesn't, and menu clicks stay dry
        yield return Capture(0.2f);
        float openTail = 0f;
        Sfx.At(SfxId.Footstep, ears.position + new Vector3(0f, 0f, 3f));
        yield return Capture(1f);
        openTail = Tail();
        RoomAcoustics.Echo openEcho = room.Current;

        GameObject box = new GameObject("[Test Room]");
        Wall(box, new Vector3(0f, -2.5f, 0f), new Vector3(9f, 1f, 9f));
        Wall(box, new Vector3(0f, 2.5f, 0f), new Vector3(9f, 1f, 9f));
        Wall(box, new Vector3(4.5f, 0f, 0f), new Vector3(1f, 6f, 9f));
        Wall(box, new Vector3(-4.5f, 0f, 0f), new Vector3(1f, 6f, 9f));
        Wall(box, new Vector3(0f, 0f, 4.5f), new Vector3(9f, 6f, 1f));
        Wall(box, new Vector3(0f, 0f, -4.5f), new Vector3(9f, 6f, 1f));
        Physics.SyncTransforms();
        yield return Settle(2f);
        RoomAcoustics.Echo roomEcho = room.Current;
        Sfx.At(SfxId.Footstep, ears.position + new Vector3(0f, 0f, 3f));
        AudioSource step = PlayingTake(SfxId.Footstep);
        bool stepWet = step != null && !step.bypassListenerEffects;
        yield return Capture(1f);
        float roomTail = Tail();
        yield return Settle(1f);
        // Dry sounds skip every filter on the listener (this test's tap too), so check the switch itself;
        // the click is nearly silent, as it reaches the speakers
        GameSettings.InterfaceVolume = 0.01f;
        Sfx.Ui(SfxId.UiClick);
        AudioSource click = PlayingTake(SfxId.UiClick);
        bool clickDry = click != null && click.bypassListenerEffects;
        GameSettings.InterfaceVolume = 1f;
        Destroy(box);
        Check("room echo: the rays find the room", openEcho.room <= -9000f && roomEcho.room > -1500f && roomEcho.decay > 0.3f && roomEcho.decay < 1.2f,
            "open " + openEcho.room.ToString("0") + " mB; room " + roomEcho.room.ToString("0") + " mB, " + roomEcho.decay.ToString("0.00") + " s");
        Check("room echo: a footstep rings on in the room, not in the open", roomTail - openTail > 10f,
            "tail after 0.45 s: open " + Fmt(openTail) + " dB, room " + Fmt(roomTail) + " dB");
        Check("room echo: footsteps take the echo, menu clicks stay dry", stepWet && clickDry, "step " + (stepWet ? "wet" : "?") + ", click " + (clickDry ? "dry" : "?"));

        Finish();
    }

    // ---------------------------------------------------------------- helpers
    /// <summary>Within the head's lag: from the treble's (0.66 ms) to the bass's (about 1.35 times that).</summary>
    static bool LagFits(float samples, float treble) { return samples >= treble - 2f && samples <= treble * 1.35f + 1f; }

    /// <summary>The pool voice now playing a take of this sound (null if none).</summary>
    static AudioSource PlayingTake(SfxId id)
    {
        GameObject pool = GameObject.Find("[Sfx]");
        if (pool == null) return null;
        int takes = SoundBank.Takes(id);
        foreach (AudioSource s in pool.GetComponentsInChildren<AudioSource>())
        {
            if (!s.isPlaying || s.clip == null) continue;
            for (int v = 0; v < takes; v++) if (s.clip == SoundBank.Get(id, v)) return s;
        }
        return null;
    }
    GameObject Source(Vector3 offset)
    {
        GameObject host = new GameObject("[Test Source]");
        host.transform.position = ears.position + ears.rotation * offset;
        Sfx.Attach(host, SfxId.GasHiss, 1f, 0f);
        return host;
    }

    void Wall(GameObject parent, Vector3 offset, Vector3 size)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.SetParent(parent.transform, false);
        go.transform.position = ears.position + offset;
        go.transform.localScale = size;
    }

    static IEnumerator Settle(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

    IEnumerator Capture(float seconds)
    {
        tap.Begin();
        yield return new WaitForSecondsRealtime(seconds);
        tap.End(out capL, out capR);
    }

    static float Rms(float[] d, int from, int to)
    {
        double s = 0;
        from = Mathf.Clamp(from, 0, d.Length);
        to = Mathf.Clamp(to, from, d.Length);
        for (int i = from; i < to; i++) s += d[i] * d[i];
        return (float)System.Math.Sqrt(s / Mathf.Max(1, to - from));
    }

    static float Db(float x) { return 20f * Mathf.Log10(Mathf.Max(x, 1e-7f)); }
    static string Fmt(float db) { return db.ToString("+0.0;-0.0"); }

    /// <summary>Right ear over left, dB.</summary>
    float Ild() { return Db(Rms(capR, 0, capR.Length)) - Db(Rms(capL, 0, capL.Length)); }

    /// <summary>Both ears' level, dB.</summary>
    float Level() { return 0.5f * (Db(Rms(capR, 0, capR.Length)) + Db(Rms(capL, 0, capL.Length))); }

    /// <summary>The left ear's level above 4 kHz (two cascaded high-passes, 24 dB per octave, so the bass can't leak in), dB.</summary>
    float Treble()
    {
        int rate = Mathf.Max(8000, AudioSettings.outputSampleRate);
        float w0 = 2f * Mathf.PI * 4000f / rate, al = Mathf.Sin(w0) / (2f * 0.7071f), a0 = 1f + al, cw = Mathf.Cos(w0);
        float b0 = (1f + cw) / 2f / a0, b1 = -(1f + cw) / a0, b2 = b0, a1 = -2f * cw / a0, a2 = (1f - al) / a0;
        float[] d = capL;
        for (int pass = 0; pass < 2; pass++)
        {
            float[] o = new float[d.Length];
            float x1 = 0f, x2 = 0f, y1 = 0f, y2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float y = b0 * d[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = d[i]; y2 = y1; y1 = y;
                o[i] = y;
            }
            d = o;
        }
        double s = 0;
        for (int i = 256; i < d.Length; i++) s += d[i] * d[i];
        return 10f * Mathf.Log10((float)System.Math.Max(s / Mathf.Max(1, d.Length - 256), 1e-20));
    }

    /// <summary>How many samples later the left ear hears it than the right (cross-correlation).</summary>
    int Lag()
    {
        const int max = 64;
        int best = 0;
        double top = double.MinValue;
        for (int k = -max; k <= max; k++)
        {
            double s = 0;
            for (int i = max; i < capL.Length - max; i++) s += capL[i] * capR[i - k];
            if (s > top) { top = s; best = k; }
        }
        return best;
    }

    /// <summary>Energy late in the capture (0.45 to 0.95 s), against the loudest 50 ms, dB.</summary>
    float Tail()
    {
        int rate = Mathf.Max(1, AudioSettings.outputSampleRate);
        int win = rate / 20;
        float peak = 0f;
        for (int at = 0; at + win <= capL.Length; at += win / 2) peak = Mathf.Max(peak, Rms(capL, at, at + win), Rms(capR, at, at + win));
        float late = Mathf.Max(Rms(capL, (int)(0.45f * rate), (int)(0.95f * rate)), Rms(capR, (int)(0.45f * rate), (int)(0.95f * rate)));
        return Db(late) - Db(peak);
    }

    void Check(string what, bool pass, string detail)
    {
        checks++;
        if (!pass) failures++;
        Log((pass ? "PASS " : "FAIL ") + what + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
    }

    static void Log(string msg) { Debug.Log("[AudioTest] " + msg); }

    void Finish()
    {
        if (finished) return;
        finished = true;
        Log("RESULT " + (failures == 0 ? "PASS" : "FAIL") + " - " + (checks - failures) + "/" + checks + " checks passed");
        StartCoroutine(Exit(failures == 0 ? 0 : 1));
    }

    IEnumerator Exit(int code)
    {
        yield return new WaitForSecondsRealtime(0.5f);
        Application.Quit(code);
    }

    IEnumerator Watchdog()
    {
        yield return new WaitForSecondsRealtime(90f);
        if (finished) yield break;
        Check("whole test finished in time", false, "90 s");
        Finish();
    }
}
#endif
