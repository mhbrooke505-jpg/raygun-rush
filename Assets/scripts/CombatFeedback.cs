using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Everything that makes a fight feel like one, for the player on this machine:
///  - sounds for every weapon, explosion, hit, kill and injury (SoundBank / Sfx)
///  - a hit marker around the crosshair (red with an atom burst on a kill)
///  - damage numbers over the target's head, adding up quick hits, with a starburst on the killing blow
///  - screen shake from blasts, heavy recoil, landing hard and getting hurt (CameraShake)
///  - the field-of-view setting on the player's camera
/// Created automatically when the game starts and kept across scenes.
///
/// Hits are counted on the machine that decided them (the shooter's: see NetAuthority), so markers and
/// numbers show for your own hits only, once each. Your own injuries are read from your health, which
/// covers hits decided on any machine.
/// </summary>
public class CombatFeedback : MonoBehaviour
{
    public static CombatFeedback Instance { get; private set; }

    const int PoolSize = 24;
    const float MergeWindow = 0.35f;
    const float NumberLife = 0.95f;
    const float KillNumberLife = 1.4f;

    class Number
    {
        public RectTransform rt;
        public TextMeshProUGUI text;
        public Starburst burst;
        public Health victim;
        public Vector3 world;
        /// <summary>Where the last hit landed, in the victim's local space (a rocket's splash is usually at the feet).</summary>
        public Vector3 hitLocal;
        public Vector2 jitter;
        public float amount, start, lastAdd;
        public bool kill, active;
        public Vector2 previewPos;
        public bool preview;
    }

    Canvas canvas;
    RectTransform canvasRect;
    HitMarker marker;
    readonly List<Number> numbers = new List<Number>();
    Material numberMaterial;

    GameObject localPlayer;
    Health localHealth;
    Camera localCam;
    CameraShake shake;
    InputManagement offlineInput;
    float nextSearch;
    float lastHp;
    Health trackedHealth;
    float lastTick;
    float hurtPending, lastHurt = -10f;

    int reloadHandle;
    Weapon reloadWeapon;
    float reloadEnds;

    CardiographTrace heart;
    float lastBeat = -10f;
    float nextPlayerScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("[Combat Feedback]");
        DontDestroyOnLoad(go);
        go.AddComponent<CombatFeedback>();
        Sfx.Warm();
    }

    void Awake()
    {
        Instance = this;
        Build();
    }

    void OnEnable()
    {
        Weapon.AnyShot += OnShot;
        Weapon.AnyCue += OnCue;
        HitScan.AnyVolley += OnVolley;
        DamageUtil.Exploded += OnExploded;
        Health.AnyDamaged += OnDamaged;
    }

    void OnDisable()
    {
        Weapon.AnyShot -= OnShot;
        Weapon.AnyCue -= OnCue;
        HitScan.AnyVolley -= OnVolley;
        DamageUtil.Exploded -= OnExploded;
        Health.AnyDamaged -= OnDamaged;
        WatchHeart(null);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (numberMaterial != null) Destroy(numberMaterial);
    }

    // ================================================================== layout
    void Build()
    {
        canvas = UiFactory.Canvas("Combat Feedback", 30, transform);
        canvasRect = (RectTransform)canvas.transform;

        RectTransform m = UiFactory.Rect(canvas.transform, "Hit Marker", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160f, 160f));
        m.pivot = new Vector2(0.5f, 0.5f);
        marker = m.gameObject.AddComponent<HitMarker>();

        for (int i = 0; i < PoolSize; i++)
        {
            Number n = new Number();
            n.rt = UiFactory.Rect(canvas.transform, "Damage Number " + i, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 90f));
            n.rt.pivot = new Vector2(0.5f, 0.5f);
            RectTransform b = UiFactory.Rect(n.rt, "Starburst", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130f, 130f));
            b.pivot = new Vector2(0.5f, 0.5f);
            n.burst = b.gameObject.AddComponent<Starburst>();
            n.burst.color = Retro.Red;
            n.burst.rimColor = Retro.Mustard;
            n.text = UiFactory.Text(n.rt, "Text", "", 34f, Retro.Mustard, TextAlignmentOptions.Center, true);
            UiFactory.Stretch(n.text.rectTransform);
            n.text.textWrappingMode = TextWrappingModes.NoWrap;
            n.text.overflowMode = TextOverflowModes.Overflow;
            n.text.characterSpacing = 2f;
            if (numberMaterial == null) numberMaterial = MakeNumberMaterial(n.text.fontSharedMaterial);
            if (numberMaterial != null) n.text.fontSharedMaterial = numberMaterial;
            n.rt.gameObject.SetActive(false);
            numbers.Add(n);
        }
    }

    /// <summary>Poster lettering: a dark red outline and a navy drop shadow offset down-right.</summary>
    static Material MakeNumberMaterial(Material source)
    {
        if (source == null) return null;
        Material m = new Material(source) { name = "Damage Number (runtime)", hideFlags = HideFlags.DontSave };
        m.SetFloat("_FaceDilate", 0.15f);
        m.SetFloat("_OutlineWidth", 0.24f);
        m.SetColor("_OutlineColor", new Color(0.40f, 0.06f, 0.05f, 1f));
        m.EnableKeyword("OUTLINE_ON");
        m.EnableKeyword("UNDERLAY_ON");
        m.SetColor("_UnderlayColor", new Color(0.04f, 0.05f, 0.10f, 0.85f));
        m.SetFloat("_UnderlayOffsetX", 0.7f);
        m.SetFloat("_UnderlayOffsetY", -0.7f);
        m.SetFloat("_UnderlayDilate", 0.25f);
        m.SetFloat("_UnderlaySoftness", 0.05f);
        return m;
    }

    // ================================================================== who is "me"
    GameObject FindLocalPlayer()
    {
        NetPlayer np = NetPlayer.Local;
        if (np != null) return np.gameObject;
        if (NetAuthority.IsNetworked) return null;
        // Offline test scene: the player that takes input
        if ((offlineInput == null || !offlineInput.isActiveAndEnabled) && Time.unscaledTime >= nextSearch)
        {
            nextSearch = Time.unscaledTime + 1f;
            offlineInput = FindFirstObjectByType<InputManagement>();
        }
        return offlineInput != null && offlineInput.isActiveAndEnabled ? offlineInput.gameObject : null;
    }

    bool IsMine(GameObject go)
    {
        return go != null && localPlayer != null && (go == localPlayer || go.transform.IsChildOf(localPlayer.transform));
    }

    /// <summary>True for the player this machine controls.</summary>
    public bool IsLocalPlayer(GameObject go) { return go != null && go == localPlayer; }

    // ================================================================== events
    void OnShot(Weapon w, bool alt)
    {
        if (w == null) return;
        SfxId id;
        float volume = 1f, kick = 0f;

        if (w is RocketLauncher) { id = SfxId.RocketLaunch; kick = 0.22f; }
        else if (w is DoubleBarrelShotgun) { id = alt ? SfxId.ShotgunDouble : SfxId.Shotgun; kick = alt ? 0.42f : 0.28f; }
        else if (w is HitScan)
        {
            // Each ray of a burst sounds on its own volley (OnVolley); the trigger pull only kicks
            if (!w.isReplica && IsMine(w.Owner) && shake != null) shake.Add(0.06f);
            return;
        }
        else if (w is GasGrenadeLauncher) { id = SfxId.Cloth; kick = 0.03f; }
        else if (w is KunaiThrower) id = SfxId.KunaiThrow;
        else if (w is CigaretteWeapon) id = alt ? SfxId.Smoke : SfxId.CigFlick;
        else if (w is BasicMelee)
        {
            BasicMelee m = (BasicMelee)w;
            if (m.swingSound != null) return;   // the weapon brought its own
            id = m.SwingSfx;
        }
        else return;

        bool mine = !w.isReplica && IsMine(w.Owner);
        Play(id, mine, w.transform.position, volume);
        if (mine && shake != null) shake.Add(kick);
    }

    /// <summary>A ray fired or a shotgun blast landed: the ray's own crack, and the sound of where the shot struck.</summary>
    void OnVolley(HitScan w, List<HitScan.ShotImpact> impacts)
    {
        if (w == null) return;
        bool mine = !w.isReplica && IsMine(w.Owner);
        bool ray = !(w is DoubleBarrelShotgun);
        if (ray) Play(SfxId.RayShot, mine, w.transform.position, 1f);

        // A handful of the pellets, not all eleven at once
        int played = 0, bodies = 0;
        int step = Mathf.Max(1, impacts.Count / 3);
        for (int i = 0; i < impacts.Count && played < 3; i += step)
        {
            HitScan.ShotImpact s = impacts[i];
            if (s.target != null)
            {
                // Someone else hearing a body take the hit (your own hits have the hit marker's thwack;
                // the one hit feels it in their own sounds)
                if (!mine && bodies == 0 && s.target != localHealth) { Sfx.At(SfxId.KunaiFlesh, s.point, 0.6f); bodies++; }
                continue;
            }
            Sfx.At(ray ? SfxId.RayImpact : SfxId.BulletImpact, s.point, played == 0 ? 1f : 0.6f);
            played++;
        }
    }

    void OnCue(Weapon w, WeaponCue cue)
    {
        if (w == null) return;
        bool mine = !w.isReplica && IsMine(w.Owner);
        switch (cue)
        {
            case WeaponCue.Cook:
                Play(SfxId.GrenadePin, mine, w.transform.position, 1f);
                break;
            case WeaponCue.Reload:
                // Only your own: other players' copies don't see every manual reload
                if (!mine) return;
                if (reloadHandle != 0) Sfx.FadeOut(reloadHandle, 0.05f);
                reloadHandle = Sfx.Local(ReloadSound(w));
                reloadWeapon = w;
                reloadEnds = Time.time + w.reloadTime;
                break;
            case WeaponCue.Equip:
                if (mine) Sfx.Local(w is BasicMelee ? SfxId.Cloth : SfxId.Equip, 0.9f);
                break;
            case WeaponCue.DryFire:
                if (mine) Sfx.Local(SfxId.DryFire);
                break;
        }
    }

    static SfxId ReloadSound(Weapon w)
    {
        if (w is DoubleBarrelShotgun) return SfxId.ShotgunReload;
        if (w is RocketLauncher) return SfxId.RocketReload;
        if (w is HitScan) return SfxId.RayReload;
        if (w is GasGrenadeLauncher) return SfxId.GrenadeReload;
        return SfxId.Reload;
    }

    /// <summary>Stops the reload sound if the reload was cut short (weapon switched away).</summary>
    void TrackReload()
    {
        if (reloadHandle == 0) return;
        if (Time.time >= reloadEnds) { reloadHandle = 0; return; }
        if (reloadWeapon == null || !reloadWeapon.IsReloading)
        {
            Sfx.FadeOut(reloadHandle, 0.08f);
            reloadHandle = 0;
        }
    }

    static void Play(SfxId id, bool mine, Vector3 at, float volume)
    {
        if (mine) Sfx.Local(id, volume * 0.8f);
        else Sfx.At(id, at, volume);
    }

    void OnExploded(Vector3 center, float radius, GameObject attacker, string source)
    {
        SfxId id = SfxId.Explosion;
        float strength = 0.8f;
        if (source == CigaretteProjectile.BlastName) { id = SfxId.CigPop; strength = 0.3f; }
        else if (source == GasGrenadeProjectile.BlastName || source == GasGrenadeProjectile.OvercookName) { id = SfxId.GasBlast; strength = 0.5f; }
        Sfx.At(id, center);

        if (localCam == null) return;
        float reach = Mathf.Max(6f, radius * 4f);
        float dist = Vector3.Distance(localCam.transform.position, center);
        float k = 1f - dist / reach;
        if (k > 0f && shake != null) shake.Add(k * k * strength);
        // A big blast right next to you leaves your ears ringing
        if (id == SfxId.Explosion && dist < Mathf.Max(3f, radius * 1.6f))
            Sfx.Local(SfxId.EarRing, 0.6f + 0.4f * Mathf.Clamp01(1f - dist / Mathf.Max(3f, radius * 1.6f)));
    }

    void OnDamaged(Health victim, DamageInfo info, float applied)
    {
        if (victim == null || localPlayer == null) return;

        if (victim == localHealth)
        {
            // Hitting a wall or the ground hard (the hurt sound itself comes from the health check)
            if (info.type == DamageType.Impact && applied > 0f)
            {
                Sfx.Local(SfxId.Thud, 0.6f + 0.4f * Mathf.Clamp01(applied / 60f));
                if (shake != null) shake.Add(0.25f + 0.45f * Mathf.Clamp01(applied / 60f));
            }
            return;
        }

        if (!IsMine(info.attacker) || applied <= 0f) return;
        bool kill = victim.LastHitWasFatal;
        bool gas = info.type == DamageType.Gas;
        bool melee = info.type == DamageType.Melee;

        if (GameSettings.HitMarkers) marker.Hit(kill, gas ? 0.35f : 0.45f + Mathf.Clamp01(applied / 60f));
        if (kill) Sfx.Local(SfxId.KillConfirm);
        else if (!melee && Time.unscaledTime - lastTick > 0.035f)   // a melee hit already lands with its own punch
        {
            lastTick = Time.unscaledTime;
            // Heavier hits land a little lower
            Sfx.Local(SfxId.HitTick, gas ? 0.35f : 0.8f, 1.08f - 0.2f * Mathf.Clamp01(applied / 100f));
        }
        if (melee && shake != null) shake.Add(0.14f);
        if (GameSettings.DamageNumbers) AddNumber(victim, applied, kill, info.point);
    }

    // ================================================================== damage numbers
    void AddNumber(Health victim, float amount, bool kill, Vector3 hitPoint)
    {
        float now = Time.unscaledTime;
        Number n = null;
        foreach (Number x in numbers)
            if (x.active && !x.preview && x.victim == victim && !x.kill && now - x.lastAdd < MergeWindow) { n = x; break; }

        if (n == null)
        {
            n = Free();
            n.victim = victim;
            n.amount = 0f;
            n.start = now;
            n.kill = false;
            n.jitter = new Vector2(Random.Range(-46f, 46f), Random.Range(-8f, 14f));
            n.active = true;
            n.preview = false;
            n.rt.gameObject.SetActive(true);
        }
        else
        {
            n.start = now - Mathf.Min(now - n.start, 0.12f);   // keep it up while the hits keep coming
        }
        n.amount += amount;
        n.lastAdd = now;
        n.kill |= kill;
        n.world = HeadPoint(victim);
        n.hitLocal = victim.transform.InverseTransformPoint(HitPoint(victim, hitPoint));
        Style(n);
    }

    /// <summary>
    /// The reported hit point if it is actually on (or right at) the victim, else the body's center.
    /// Some damage reports a point that isn't on the victim (gas reports the cloud's center).
    /// </summary>
    static Vector3 HitPoint(Health h, Vector3 reported)
    {
        Bounds b;
        if (!BodyBounds(h, out b)) return reported != Vector3.zero ? reported : h.transform.position;
        b.Expand(0.6f);
        return reported != Vector3.zero && b.Contains(reported) ? reported : b.center;
    }

    static bool BodyBounds(Health h, out Bounds b)
    {
        CharacterController cc = h.GetComponent<CharacterController>();
        if (cc != null && cc.enabled) { b = cc.bounds; return true; }
        Collider c = h.GetComponentInChildren<Collider>();
        if (c != null && c.enabled) { b = c.bounds; return true; }
        b = default(Bounds);
        return false;
    }

    Number Free()
    {
        Number oldest = numbers[0];
        foreach (Number x in numbers)
        {
            if (!x.active) return x;
            if (x.start < oldest.start) oldest = x;
        }
        return oldest;
    }

    void Style(Number n)
    {
        int shown = Mathf.Max(1, Mathf.RoundToInt(n.amount));
        n.text.text = shown.ToString();
        n.text.fontSize = 32f + 20f * Mathf.Clamp01(n.amount / 120f) + (n.kill ? 8f : 0f);
        n.text.color = n.kill ? Retro.Cream : Retro.Mustard;
        n.burst.gameObject.SetActive(n.kill);
    }

    static Vector3 HeadPoint(Health h)
    {
        CharacterController cc = h.GetComponent<CharacterController>();
        if (cc != null && cc.enabled) return new Vector3(cc.bounds.center.x, cc.bounds.max.y + 0.35f, cc.bounds.center.z);
        Collider c = h.GetComponentInChildren<Collider>();
        if (c != null && c.enabled) return new Vector3(c.bounds.center.x, c.bounds.max.y + 0.35f, c.bounds.center.z);
        return h.transform.position + Vector3.up * 2.2f;
    }

    void AnimateNumbers()
    {
        float now = Time.unscaledTime;
        foreach (Number n in numbers)
        {
            if (!n.active) continue;
            float age = now - n.start;
            float life = n.kill ? KillNumberLife : NumberLife;
            if (age > life)
            {
                n.active = false;
                n.rt.gameObject.SetActive(false);
                continue;
            }

            Vector2 basePos;
            if (n.preview) basePos = n.previewPos;
            else
            {
                if (n.victim != null && n.victim.gameObject.activeInHierarchy) n.world = HeadPoint(n.victim);
                if (localCam == null) { n.text.alpha = 0f; continue; }
                Vector3 sp = localCam.WorldToScreenPoint(n.world);
                if (!OnScreen(sp) && n.victim != null)
                {
                    // Looking down at a splash by the target's feet puts its head above the screen:
                    // show the number where the hit landed instead
                    Vector3 hit = localCam.WorldToScreenPoint(n.victim.transform.TransformPoint(n.hitLocal));
                    if (hit.z > 0.1f) sp = hit;
                }
                if (sp.z <= 0.1f) { n.text.alpha = 0f; n.burst.color = Retro.A(n.burst.color, 0f); continue; }
                sp = KeepOnScreen(sp);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out basePos);
            }
            Place(n, basePos, age, now - n.lastAdd, life);
        }
    }

    // Room the number needs around its anchor (it rises ~64 px and is jittered sideways), as screen fractions
    const float EdgeX = 0.07f, EdgeTop = 0.16f, EdgeBottom = 0.06f;

    static bool OnScreen(Vector3 sp)
    {
        return sp.z > 0.1f &&
               sp.x >= Screen.width * EdgeX && sp.x <= Screen.width * (1f - EdgeX) &&
               sp.y >= Screen.height * EdgeBottom && sp.y <= Screen.height * (1f - EdgeTop);
    }

    /// <summary>A hit on someone in front of you always shows, pinned to the screen edge if need be.</summary>
    static Vector3 KeepOnScreen(Vector3 sp)
    {
        sp.x = Mathf.Clamp(sp.x, Screen.width * EdgeX, Screen.width * (1f - EdgeX));
        sp.y = Mathf.Clamp(sp.y, Screen.height * EdgeBottom, Screen.height * (1f - EdgeTop));
        return sp;
    }

    static void Place(Number n, Vector2 basePos, float age, float sinceAdd, float life)
    {
        float rise = 64f * (1f - Mathf.Exp(-age * 3f));
        n.rt.anchoredPosition = basePos + n.jitter + new Vector2(0f, rise);
        float pop = 1f + 0.55f * Mathf.Exp(-sinceAdd * 16f);
        n.rt.localScale = Vector3.one * pop;
        n.rt.localRotation = Quaternion.Euler(0f, 0f, n.kill ? -6f : 0f);
        float alpha = Mathf.Clamp01((life - age) / 0.35f);
        n.text.alpha = alpha;
        if (n.kill)
        {
            n.burst.color = Retro.A(Retro.Red, alpha);
            n.burst.rectTransform.localRotation = Quaternion.Euler(0f, 0f, age * 40f);
            float s = Mathf.Lerp(0.6f, 1f, 1f - Mathf.Exp(-age * 14f));
            n.burst.rectTransform.localScale = Vector3.one * s;
        }
    }

    void ClearNumbers()
    {
        foreach (Number n in numbers)
        {
            if (!n.active) continue;
            n.active = false;
            n.rt.gameObject.SetActive(false);
        }
    }

    // ================================================================== per frame
    void Update()
    {
        GameObject me = FindLocalPlayer();
        if (me != localPlayer)
        {
            localPlayer = me;
            localHealth = me != null ? me.GetComponent<Health>() : null;
            playerLook look = me != null ? me.GetComponent<playerLook>() : null;
            localCam = look != null && look.cam != null ? look.cam : (me != null ? me.GetComponentInChildren<Camera>(true) : null);
            shake = null;
            if (localCam != null)
            {
                shake = localCam.GetComponent<CameraShake>();
                if (shake == null) shake = localCam.gameObject.AddComponent<CameraShake>();
            }
            RaygunHUD hud = me != null ? me.GetComponentInChildren<RaygunHUD>(true) : null;
            WatchHeart(hud != null ? hud.cardiograph : null);
            reloadHandle = 0;
            ClearNumbers();
        }
        bool show = localPlayer != null;
        if (canvas.enabled != show) canvas.enabled = show;

        GiveFootsteps();
        TrackOwnHealth();
        TrackReload();
        AnimateNumbers();
    }

    /// <summary>Every player (yours and the others' copies) gets footsteps.</summary>
    void GiveFootsteps()
    {
        if (Time.unscaledTime < nextPlayerScan) return;
        nextPlayerScan = Time.unscaledTime + 1f;
        foreach (playerMotor m in FindObjectsByType<playerMotor>(FindObjectsSortMode.None))
            if (m.GetComponent<Footsteps>() == null) m.gameObject.AddComponent<Footsteps>();
    }

    // ================================================================== heartbeat
    /// <summary>Low on health you hear your heart, in time with the HUD's cardiograph.</summary>
    void WatchHeart(CardiographTrace trace)
    {
        if (heart == trace) return;
        if (heart != null) heart.BeatDrawn -= OnBeat;
        heart = trace;
        if (heart != null) heart.BeatDrawn += OnBeat;
    }

    void OnBeat(bool irregular)
    {
        // The trace fills its history in one go when it appears: ignore that rush of beats
        if (Time.unscaledTime - lastBeat < 0.25f) return;
        lastBeat = Time.unscaledTime;
        if (localHealth == null || localHealth.currentHealth <= 0f) return;
        float f = localHealth.currentHealth / Mathf.Max(1f, localHealth.maxHealth);
        if (f >= 0.35f) return;
        float k = Mathf.Clamp01((0.35f - f) / 0.3f);
        Sfx.Local(SfxId.Heartbeat, 0.35f + 0.65f * k, irregular ? 0.94f : 1f);
    }

    void LateUpdate()
    {
        if (localCam != null && Mathf.Abs(localCam.fieldOfView - GameSettings.FieldOfView) > 0.01f)
            localCam.fieldOfView = GameSettings.FieldOfView;
    }

    /// <summary>Hurt sound and shake whenever your health drops, whoever decided the hit.</summary>
    void TrackOwnHealth()
    {
        if (localHealth != trackedHealth)
        {
            trackedHealth = localHealth;
            lastHp = localHealth != null ? localHealth.currentHealth : 0f;
            return;
        }
        if (localHealth == null) return;
        float hp = localHealth.currentHealth;
        float lost = lastHp - hp;
        lastHp = hp;
        if (lost > 0.01f) hurtPending += lost;
        else if (lost < -1f) hurtPending = 0f;   // healed or respawned
        // Damage over time (gas) arrives in small steps: gather it up, so a slow burn is an occasional
        // dull thump rather than a drum roll, while a real hit still lands at once
        if (hurtPending < 0.5f) return;
        float k = Mathf.Clamp01(hurtPending / Mathf.Max(1f, localHealth.maxHealth) * 2.5f);
        if (Time.unscaledTime - lastHurt < (k < 0.1f ? 0.6f : 0.25f)) return;
        hurtPending = 0f;
        lastHurt = Time.unscaledTime;
        Sfx.Local(SfxId.Hurt, 0.3f + 0.6f * k);
        if (shake != null) shake.Add(Mathf.Min(0.75f, 0.05f + 0.7f * k));
    }

    // ================================================================== editor preview
    /// <summary>MenuPreview: freezes a killing-blow marker and a few numbers on screen (edit mode, no camera needed).</summary>
    public void ShowPreview()
    {
        if (canvas == null) Build();
        marker.Hit(true, 1f);
        marker.previewAge = 0.12f;
        Preview(new Vector2(-330f, 170f), 22f, false, 0.25f);
        Preview(new Vector2(-250f, 120f), 66f, false, 0.08f);
        Preview(new Vector2(300f, 190f), 143f, true, 0.30f);
    }

    void Preview(Vector2 pos, float amount, bool kill, float age)
    {
        Number n = Free();
        n.active = true;
        n.preview = true;
        n.previewPos = pos;
        n.amount = amount;
        n.kill = kill;
        n.jitter = Vector2.zero;
        n.rt.gameObject.SetActive(true);
        Style(n);
        Place(n, pos, age, age, kill ? KillNumberLife : NumberLife);
    }
}
