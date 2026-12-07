#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// Two-process multiplayer smoke test, for development builds only. Start one copy with
///   -rr-host -rr-class Farmer -rr-test host
/// and another with
///   -rr-join 127.0.0.1 -rr-name Tester -rr-class Flapper -rr-test client
/// Each logs "[NetTest] PASS/FAIL ..." lines and exits with code 0 (all passed) or 1.
/// Does nothing unless -rr-test is given. "-rr-test audio" runs AudioSmokeTest instead,
/// "-rr-test ball-host" / "ball-client" (with -rr-map Sportsball on the host) SportsballSmokeTest.
/// </summary>
public class NetSmokeTest : MonoBehaviour
{
    int failures;
    int checks;
    const float Overall = 150f;

    public static void StartIfRequested()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] != "-rr-test") continue;
            if (args[i + 1] == "audio") { AudioSmokeTest.Begin(); return; }
            if (args[i + 1] == "ball-host" || args[i + 1] == "ball-client") { SportsballSmokeTest.Begin(args[i + 1] == "ball-host"); return; }
            GameObject go = new GameObject("[NetSmokeTest]");
            DontDestroyOnLoad(go);
            NetSmokeTest t = go.AddComponent<NetSmokeTest>();
            t.StartCoroutine(args[i + 1] == "host" ? t.Host() : t.Client());
            t.StartCoroutine(t.Watchdog());
            return;
        }
    }

    // ---------------------------------------------------------------- host side
    IEnumerator Host()
    {
        Log("host test started");
        NetPlayer client = null;
        yield return Wait(() => (client = Other()) != null && NetPlayer.Local != null, 90f, "a client joined and both players spawned on the host");
        if (client == null) { Finish(); yield break; }
        ulong clientId = client.OwnerClientId;

        Check("client's chosen class (Flapper) reached the host", client.ClassName == "Flapper", client.ClassName);
        Check("client's name reached the host", client.DisplayName == "Tester", client.DisplayName);
        Check("host is the class it asked for (Farmer)", NetPlayer.Local.ClassName == "Farmer", NetPlayer.Local.ClassName);

        // Things the client does quickly are watched for continuously from here on
        Health dummy = FindHealth("Test Dummy (12 ft)");
        Check("dummy exists on the host", dummy != null, "");
        bool dummyDied = false, dummyBack = false, rangerSeen = false;
        int rangerKills = -1;
        StartCoroutine(Watch(() =>
        {
            if (dummy != null && dummy.IsDead) dummyDied = true;
            if (dummy != null && dummyDied && !dummy.IsDead) dummyBack = true;
            NetPlayer c = ById(clientId);
            if (c != null && c.ClassName == "Ranger") { rangerSeen = true; rangerKills = c.kills.Value; }
        }));

        Vector3 p0 = client.transform.position;
        yield return Wait(() => client != null && Vector3.Distance(client.transform.position, p0) > 1f, 20f,
            "client's movement shows up on the host");

        Health me = NetPlayer.Local.Health;
        float max = me.maxHealth;
        yield return Wait(() => me.currentHealth < max - 1f, 20f, "client's hit on the host was applied by the host");
        Check("host lost exactly 25 health", Mathf.Abs(max - me.currentHealth - 25f) < 0.5f,
            me.currentHealth.ToString("F1") + "/" + max.ToString("F0"));

        // Let the client see the host's weapon use replayed
        HeroLoadout lo = NetPlayer.Local.Loadout;
        for (int i = 0; i < 3; i++)
        {
            lo.FireCurrentWeapon();
            lo.ReleaseFireCurrentWeapon();
            yield return new WaitForSeconds(0.9f);
        }

        yield return Wait(() => dummyDied, 25f, "client's kill on the dummy was applied by the host");
        yield return Wait(() => dummyBack, 8f, "dummy respawned on the host");
        yield return Wait(() => rangerSeen, 25f, "client switched to Ranger (host replaced its character)");
        Check("client kept its kill after switching class", rangerKills == 1, rangerKills.ToString());

        yield return Wait(() => Other() == null, 40f, "client left and its player was removed");
        yield return Charge(NetPlayer.Local);
        Finish();
    }

    /// <summary>The Farmer's charge, with real key presses: locked at first, then it steers, and its speed carries into bunny hops.</summary>
    IEnumerator Charge(NetPlayer me)
    {
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);      // plenty of room, far above the map
        floor.GetComponent<Renderer>().enabled = false;
        floor.transform.position = new Vector3(0f, 300f, 0f);
        floor.transform.localScale = new Vector3(600f, 1f, 600f);
        CharacterController cc = me.GetComponent<CharacterController>();
        cc.enabled = false;
        me.transform.SetPositionAndRotation(new Vector3(0f, 302f, 0f), Quaternion.identity);
        Physics.SyncTransforms();
        cc.enabled = true;
        playerMotor motor = me.Motor;
        motor.ResetVelocity();
        FarmerBoots boots = me.GetComponent<FarmerBoots>();
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        Keyboard keys = InputSystem.AddDevice<Keyboard>();
        yield return new WaitForSeconds(1f);

        Press(keys, Key.LeftShift);
        yield return new WaitForSeconds(0.1f);
        float top = Flat(motor).magnitude, t0 = Time.time - 0.1f;
        Check("the charge starts", boots.IsCharging && boots.IsLocked && top > 24f, top.ToString("F1") + " m/s");
        me.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        Press(keys, Key.Space);
        yield return new WaitForSeconds(0.3f);
        Check("at first it can't be steered or jumped out of", boots.IsLocked && motor.InForcedMotion && Vector3.Angle(Flat(motor), Vector3.forward) < 2f, Say(motor));
        Press(keys);
        while (Time.time - t0 < 1.5f) yield return null;
        Check("then it follows the view at full speed", boots.IsCharging && !boots.IsLocked && Vector3.Angle(Flat(motor), Vector3.right) < 3f && Flat(motor).magnitude > top - 0.5f, Say(motor));

        me.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        Press(keys, Key.Space);
        yield return new WaitForSeconds(0.15f);
        Check("jumping hops out of it, the way you look, with its speed", !boots.IsCharging && !motor.IsGrounded && Vector3.Angle(Flat(motor), Vector3.back) < 3f && Flat(motor).magnitude > top - 0.5f, Say(motor));
        yield return new WaitForSeconds(2.5f);
        me.transform.rotation = Quaternion.Euler(0f, 270f, 0f);
        yield return new WaitForSeconds(1.5f);
        Check("bunny hops keep that speed and turn", Vector3.Angle(Flat(motor), Vector3.left) < 3f && Flat(motor).magnitude > top - 0.5f, Say(motor));
        Press(keys);
        yield return new WaitForSeconds(1.5f);
        Check("not hopping any more stops you", Flat(motor).magnitude < 1f, Say(motor));

        // Run its full time, and jump a moment late
        while (Time.time - t0 < boots.cooldown + 0.2f) yield return null;
        cc.enabled = false;
        me.transform.position = new Vector3(0f, 302f, 0f);
        Physics.SyncTransforms();
        cc.enabled = true;
        yield return new WaitForSeconds(0.8f);
        Press(keys, Key.LeftShift);
        yield return new WaitForSeconds(0.1f);
        Press(keys);
        Check("it can be used again after its cooldown", boots.IsCharging, "");
        yield return Wait(() => !boots.IsCharging, 4f, "it runs out by itself");
        yield return new WaitForSeconds(0.08f);
        Press(keys, Key.Space);
        yield return new WaitForSeconds(0.3f);
        Check("jumping just after it ran out still keeps its speed", Flat(motor).magnitude > top - 0.5f, Say(motor));
        Press(keys);
        InputSystem.RemoveDevice(keys);
    }

    static void Press(Keyboard keys, params Key[] down) { InputSystem.QueueStateEvent(keys, new KeyboardState(down)); }
    static Vector3 Flat(playerMotor m) { return new Vector3(m.playerVelocity.x, 0f, m.playerVelocity.z); }
    static string Say(playerMotor m) { return Flat(m).ToString("F1") + " m/s" + (m.InForcedMotion ? ", charging" : ""); }

    IEnumerator Watch(System.Action observe)
    {
        while (!finished)
        {
            observe();
            yield return null;
        }
    }

    // ---------------------------------------------------------------- client side
    IEnumerator Client()
    {
        Log("client test started");
        NetPlayer host = null;
        yield return Wait(() => NetPlayer.Local != null && (host = Other()) != null, 90f, "client joined and sees the host's player");
        if (host == null || NetPlayer.Local == null) { Finish(); yield break; }
        NetPlayer me = NetPlayer.Local;

        Check("client is the class it asked for (Flapper)", me.ClassName == "Flapper", me.ClassName);
        Check("host's class reached the client (Farmer)", host.ClassName == "Farmer", host.ClassName);
        Check("only the local player has a working camera", host.GetComponentInChildren<Camera>(true) != null &&
              !host.GetComponentInChildren<Camera>(true).enabled, "");

        // Move (the host watches for it)
        CharacterController cc = me.GetComponent<CharacterController>();
        float end = Time.time + 1.5f;
        while (Time.time < end)
        {
            cc.Move(me.transform.forward * 4f * Time.deltaTime);
            yield return null;
        }
        yield return new WaitForSeconds(0.5f);

        // Someone else's player is moved only by its owner
        Vector3 v0 = host.Motor.playerVelocity;
        host.Motor.ApplyKnockback(Vector3.up * 30f);
        Check("knockback on another machine's player is left to that machine", host.Motor.playerVelocity == v0, "");

        // A hit "dealt" by someone else's player (e.g. their replayed rocket) is ignored here
        float untouched = me.Health.currentHealth;
        me.Health.TakeDamage(new DamageInfo(40f, host.gameObject, DamageType.Explosion, me.transform.position, "NetTest replica"));
        yield return new WaitForSeconds(0.5f);
        Check("a replayed hit from another player's copy does nothing here", Mathf.Abs(me.Health.currentHealth - untouched) < 0.01f,
            me.Health.currentHealth.ToString("F1"));

        // Hit the host: decided here, applied by the host, and the new value comes back
        float before = host.Health.currentHealth;
        host.Health.TakeDamage(new DamageInfo(25f, me.gameObject, DamageType.Bullet, host.transform.position, "NetTest"));
        yield return Wait(() => Mathf.Abs(host.Health.currentHealth - (before - 25f)) < 0.5f, 8f,
            "host's health came back from the host 25 lower");

        yield return Wait(() => NetPlayer.RemoteActionsReplayed > 0, 12f, "host's weapon use was replayed on the client");

        // World damage on yourself (fall / wall): decided by the owner, applied by the host
        float mine = me.Health.currentHealth;
        float expected = 10f * me.Health.impactDamageMultiplier;
        me.Health.TakeDamage(new DamageInfo(10f, null, DamageType.Impact, me.transform.position, "NetTest fall"));
        yield return Wait(() => Mathf.Abs(me.Health.currentHealth - (mine - expected)) < 0.5f, 8f,
            "own fall damage applied by the host and came back");

        // Kill a dummy: kill feed, score, respawn
        Health dummy = FindHealth("Test Dummy (12 ft)");
        Check("dummy exists on the client", dummy != null, "");
        if (dummy != null)
        {
            bool notice = false;
            string dummyName = dummy.name;
            System.Action<string, string, string, bool> onNotice = (v, k, s, l) => { if (v == dummyName && k == me.DisplayName) notice = true; };
            NetHealth.DeathNotice += onNotice;
            dummy.TakeDamage(new DamageInfo(1000f, me.gameObject, DamageType.Bullet, dummy.transform.position, "NetTest"));
            yield return Wait(() => dummy.IsDead, 8f, "dummy died on the client");
            Check("dead dummy is hidden and has no collision", !AnyEnabled<Renderer>(dummy) && !AnyEnabled<Collider>(dummy), "");
            yield return Wait(() => notice, 5f, "kill feed reached the client with the right names");
            yield return Wait(() => me.kills.Value == 1, 5f, "client was credited with the kill");
            NetHealth.DeathNotice -= onNotice;
            yield return Wait(() => !dummy.IsDead, 8f, "dummy respawned on the client");
            Check("respawned dummy is visible and solid again", AnyEnabled<Renderer>(dummy) && AnyEnabled<Collider>(dummy), "");
        }

        // Change class
        ClassRoster roster = ClassRoster.Load();
        int ranger = roster != null ? roster.IndexOf("Ranger") : -1;
        me.RequestClass(ranger);
        yield return Wait(() => NetPlayer.Local != null && NetPlayer.Local != me && NetPlayer.Local.ClassName == "Ranger", 8f,
            "class change gave the client a Ranger");
        if (NetPlayer.Local != null)
            Check("the new Ranger has full health", Mathf.Abs(NetPlayer.Local.Health.currentHealth - NetPlayer.Local.Health.maxHealth) < 0.5f,
                NetPlayer.Local.Health.currentHealth.ToString("F0"));

        yield return new WaitForSeconds(1f);
        Finish();
    }

    // ---------------------------------------------------------------- helpers
    static NetPlayer Other()
    {
        foreach (NetPlayer p in NetPlayer.All)
            if (p != null && !p.IsOwner) return p;
        return null;
    }

    static NetPlayer ById(ulong id)
    {
        foreach (NetPlayer p in NetPlayer.All)
            if (p != null && p.OwnerClientId == id) return p;
        return null;
    }

    static Health FindHealth(string n)
    {
        foreach (Health h in Object.FindObjectsByType<Health>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (h.name == n) return h;
        return null;
    }

    static bool AnyEnabled<T>(Component root) where T : Component
    {
        foreach (T c in root.GetComponentsInChildren<T>(true))
        {
            Renderer r = c as Renderer;
            Collider col = c as Collider;
            if ((r != null && r.enabled) || (col != null && col.enabled)) return true;
        }
        return false;
    }

    IEnumerator Wait(System.Func<bool> condition, float timeout, string what)
    {
        float end = Time.realtimeSinceStartup + timeout;
        while (Time.realtimeSinceStartup < end)
        {
            bool ok = false;
            try { ok = condition(); }
            catch (System.Exception e) { Log("exception while waiting for '" + what + "': " + e.Message); }
            if (ok) { Check(what, true, ""); yield break; }
            yield return null;
        }
        Check(what, false, "timed out after " + timeout + " s");
    }

    void Check(string what, bool pass, string detail)
    {
        checks++;
        if (!pass) failures++;
        Log((pass ? "PASS " : "FAIL ") + what + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
    }

    static void Log(string msg) { Debug.Log("[NetTest] " + msg); }

    bool finished;

    void Finish()
    {
        if (finished) return;
        finished = true;
        Log("RESULT " + (failures == 0 ? "PASS" : "FAIL") + " - " + (checks - failures) + "/" + checks + " checks passed");
        StartCoroutine(Exit(failures == 0 ? 0 : 1));
    }

    IEnumerator Exit(int code)
    {
        if (GameSession.Instance != null) GameSession.Instance.Leave();
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit(code);
    }

    IEnumerator Watchdog()
    {
        yield return new WaitForSecondsRealtime(Overall);
        if (finished) yield break;
        Check("whole test finished in time", false, Overall + " s");
        Finish();
    }
}
#endif
