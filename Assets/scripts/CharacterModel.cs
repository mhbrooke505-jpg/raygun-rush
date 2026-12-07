using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The character everyone else sees: wears the team's colours, runs, jumps, holds the equipped weapon, aims where
/// the player looks and plays the attack clips. Your own is hidden from you and only throws a shadow
/// (you see the weapons under the camera instead). Looks only: hits are decided by the capsule. Built by CharacterBuilder.
/// </summary>
public class CharacterModel : MonoBehaviour
{
    [System.Serializable]
    public class Slot
    {
        public GameObject model;
        [Tooltip("Value of the animator's Weapon parameter while this is equipped.")]
        public int hold;
        [Tooltip("Trigger played when it shoots, swings or throws.")]
        public string attack;
        [Tooltip("Leaves the hand when used, and is back when the next one is ready.")]
        public bool thrown;
        [Tooltip("When it leaves the hand (s after the throw starts).")]
        public float release = 0.1f;
        public Transform muzzle;

        [Header("Hands: 0 open, 1 closed round a grip, 2 round something wide")]
        public int right;
        public int left;
        [Tooltip("Carried on the right shoulder instead of in the hand: this point of the model lies on it.")]
        public bool onShoulder;
        public Vector3 restsAt;
        [Tooltip("Where the wrists are while it is held, turned like the hand bones. Empty: where the clip has them.")]
        public Transform rightWrist, leftWrist;
    }

    public Animator animator;
    public SkinnedMeshRenderer skin;
    [Tooltip("Skins: no team, Red, Blue.")]
    public Material[] teamSkins = new Material[3];
    [Tooltip("Other renderers in the team's skin (the Master's hand in first person).")]
    public Renderer[] alsoSkinned;
    [Tooltip("Primary, secondary, melee.")]
    public Slot[] slots = new Slot[3];

    [Header("Running")]
    [Tooltip("Speed at which the run clip's feet do not slide (m/s).")]
    public float runSpeed = 3.16f;
    [Tooltip("The clip is never played faster than this: the game's speeds would turn the legs into a blur.")]
    public float maxRunRate = 2f;

    static readonly int Speed = Animator.StringToHash("Speed"), Rate = Animator.StringToHash("RunAnimSpeed"), Grounded = Animator.StringToHash("Grounded"),
        Jump = Animator.StringToHash("Jump"), Hold = Animator.StringToHash("Weapon");
    static readonly RaycastHit[] hits = new RaycastHit[6];

    Transform player, view;
    playerMotor motor;
    HeroLoadout loadout;
    CharacterController cc;
    Camera cam;
    Transform[] spine, rightArm, leftArm;
    Transform collar;
    int[] shapes;
    readonly float[] closed = new float[4];
    Vector3 lastPos, velocity;
    float legYaw, airTime, pitch, sinceAttack = 99f;
    bool started, air, hiddenFromMe;
    int shownTeam = -1;

    /// <summary>How far the hips are turned towards the way the player moves (degrees).</summary>
    public float LegYaw { get { return legYaw; } }

    void Awake() { Bind(); }

    public void Bind()
    {
        motor = GetComponentInParent<playerMotor>();
        if (motor == null) return;
        player = motor.transform;
        loadout = motor.GetComponent<HeroLoadout>();
        cc = motor.GetComponent<CharacterController>();
        playerLook look = motor.GetComponent<playerLook>();
        cam = look != null && look.cam != null ? look.cam : motor.GetComponentInChildren<Camera>(true);
        view = cam != null ? cam.transform : player;
        List<Transform> bones = new List<Transform>();
        foreach (HumanBodyBones b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
        {
            Transform t = animator.GetBoneTransform(b);
            if (t != null) bones.Add(t);
        }
        spine = bones.ToArray();
        rightArm = Arm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
        leftArm = Arm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
        collar = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
        Mesh m = skin != null ? skin.sharedMesh : null;
        shapes = m == null ? new[] { -1, -1, -1, -1 } : new[] { m.GetBlendShapeIndex("Right Grip"), m.GetBlendShapeIndex("Right Hold"), m.GetBlendShapeIndex("Left Grip"), m.GetBlendShapeIndex("Left Hold") };
    }

    Transform[] Arm(HumanBodyBones a, HumanBodyBones b, HumanBodyBones c)
    {
        return new[] { animator.GetBoneTransform(a), animator.GetBoneTransform(b), animator.GetBoneTransform(c) };
    }

    void OnEnable()
    {
        Weapon.AnyShot += OnShot;
        HitScan.AnyVolley += OnVolley;
        started = false;
    }

    void OnDisable()
    {
        Weapon.AnyShot -= OnShot;
        HitScan.AnyVolley -= OnVolley;
    }

    /// <summary>Other players' copies: shots are drawn from the gun in the character's hands.</summary>
    public void ShowToOthers()
    {
        if (motor == null) Bind();
        for (int i = 0; i < slots.Length; i++)
        {
            HitScan gun = loadout != null ? loadout.GetWeapon(i) as HitScan : null;
            if (gun != null && slots[i].muzzle != null) gun.firePoint = slots[i].muzzle;
        }
    }

    void Update()
    {
        if (motor == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 pos = player.position;
        Vector3 v = (pos - lastPos) / dt;
        if (!started || v.sqrMagnitude > 10000f) { v = Vector3.zero; velocity = Vector3.zero; }     // just appeared, or teleported
        started = true;
        lastPos = pos;
        velocity = Vector3.Lerp(velocity, v, 1f - Mathf.Exp(-14f * dt));
        bool mine = cam != null && cam.enabled;
        Step(dt, player.InverseTransformDirection(velocity), mine ? motor.IsGrounded : OnGround());
        Dress(mine);
    }

    /// <summary>One frame of the animator's inputs. v: velocity as the player faces.</summary>
    public void Step(float dt, Vector3 v, bool ground)
    {
        sinceAttack += dt;
        airTime = ground ? 0f : airTime + dt;
        bool nowAir = airTime > 0.06f || (!ground && v.y > 2f);
        if (nowAir && !air && v.y > 2f) animator.SetTrigger(Jump);
        if (!nowAir && air) animator.ResetTrigger(Jump);
        air = nowAir;
        animator.SetBool(Grounded, !air);

        float speed = new Vector2(v.x, v.z).magnitude;
        bool moving = speed > 0.6f;
        // The only run clip goes forward: turn the hips the way they run, and run it in reverse to back off
        float turn = 0f, way = 1f;
        if (moving)
        {
            turn = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(turn) > 110f) { turn -= 180f * Mathf.Sign(turn); way = -1f; }
            turn = Mathf.Clamp(turn, -70f, 70f);
        }
        legYaw = Mathf.Lerp(legYaw, turn, 1f - Mathf.Exp(-10f * dt));
        animator.transform.localRotation = Quaternion.Euler(0f, legYaw, 0f);
        animator.SetFloat(Speed, Mathf.Clamp01(speed / (runSpeed * 0.8f)), 0.08f, dt);
        animator.SetFloat(Rate, moving ? way * Mathf.Clamp(speed / runSpeed, 0.7f, maxRunRate) : 1f);

        int index = loadout != null ? loadout.GetCurrentWeaponIndex() : 0;
        for (int i = 0; i < slots.Length; i++)
        {
            Slot s = slots[i];
            if (i == index) animator.SetInteger(Hold, s.hold);
            if (s.model == null) continue;
            // (the throwing clips carry the socket on along the throw: by then the real one is flying)
            bool show = i == index && (!s.thrown || ((sinceAttack < s.release || sinceAttack > 0.6f) && (sinceAttack < s.release || InHand(loadout != null ? loadout.GetWeapon(i) : null))));
            if (s.model.activeSelf != show) s.model.SetActive(show);
        }
        Close(dt, index);
    }

    const float Loose = 55f;            // an empty hand hangs half open (the Master fights with flat ones)

    /// <summary>The hands close round what they hold.</summary>
    void Close(float dt, int index)
    {
        if (shapes == null || index < 0 || index >= slots.Length) return;
        Slot s = slots[index];
        bool holds = s.model != null && s.model.activeSelf;
        for (int i = 0; i < 4; i++)
        {
            if (shapes[i] < 0) continue;
            int how = holds ? (i < 2 ? s.right : s.left) : 0;
            float want = how == i % 2 + 1 ? 100f : how == 0 && i % 2 == 1 && s.model != null ? Loose : 0f;
            if (closed[i] == want) continue;
            closed[i] = Mathf.MoveTowards(closed[i], want, dt * 900f);
            skin.SetBlendShapeWeight(shapes[i], closed[i]);
        }
    }

    /// <summary>Whether a thrown weapon is in the hand: one is left and ready.</summary>
    public static bool InHand(Weapon w)
    {
        if (w == null) return true;
        int left, most;
        string note;
        return w.GetAmmoDisplay(out left, out most, out note) && left > 0 && !w.IsReloading && w.NextShotIn < 0.25f;
    }

    void LateUpdate()
    {
        if (motor == null) return;
        float x = view.localEulerAngles.x;
        if (x > 180f) x -= 360f;
        pitch = Mathf.Lerp(pitch, Mathf.Clamp(x, -80f, 70f), 1f - Mathf.Exp(-20f * Time.deltaTime));
        Aim(pitch);
    }

    /// <summary>The back turns the chest from the hips to where the player looks, and bends up or down with the view.</summary>
    public void Aim(float degrees)
    {
        if (spine == null || spine.Length == 0) return;
        Vector3 up = player.up, right = player.right;
        Quaternion part = Quaternion.AngleAxis(degrees * 0.8f / spine.Length, right) * Quaternion.AngleAxis(-legYaw / spine.Length, up);
        for (int i = 0; i < spine.Length; i++) spine[i].rotation = part * spine[i].rotation;
        Carry(degrees);
    }

    /// <summary>Lays a weapon on the shoulder, pointing where the player looks, and puts the hands where they hold it.</summary>
    void Carry(float degrees)
    {
        int index = loadout != null ? loadout.GetCurrentWeaponIndex() : 0;
        if (index < 0 || index >= slots.Length || slots[index].model == null || !slots[index].model.activeSelf) return;
        Slot s = slots[index];
        if (s.onShoulder)
        {
            Transform w = s.model.transform;
            float kick = sinceAttack < 0.5f ? Mathf.Exp(-sinceAttack * 9f) * Mathf.Clamp01(sinceAttack * 30f) : 0f;
            Quaternion aim = player.rotation * Quaternion.Euler(degrees - 5f * kick, 0f, 0f);
            Vector3 top = Vector3.Lerp(collar.position, rightArm[0].position, 0.62f) + player.up * (0.085f * transform.lossyScale.y);
            w.rotation = aim;
            w.position = top - aim * Vector3.Scale(s.restsAt, w.lossyScale) - aim * Vector3.forward * (0.07f * kick);
        }
        if (s.rightWrist != null) Reach(rightArm, s.rightWrist, player.right * 0.55f - player.up - player.forward * 0.25f);
        if (s.leftWrist != null) Reach(leftArm, s.leftWrist, -player.right * 0.45f - player.up);
    }

    /// <summary>Bends an arm so that its hand is there. elbow: the way the elbow points.</summary>
    static void Reach(Transform[] arm, Transform to, Vector3 elbow)
    {
        Vector3 a = arm[0].position, b = arm[1].position, c = arm[2].position, goal = to.position;
        float upper = Vector3.Distance(a, b), fore = Vector3.Distance(b, c);
        Vector3 way = goal - a;
        float far = Mathf.Clamp(way.magnitude, Mathf.Abs(upper - fore) + 0.01f, (upper + fore) * 0.995f);
        way.Normalize();
        float along = (upper * upper - fore * fore + far * far) / (2f * far), off = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        Vector3 bend = a + way * along + Vector3.ProjectOnPlane(elbow, way).normalized * off;
        arm[0].rotation = Quaternion.FromToRotation(b - a, bend - a) * arm[0].rotation;
        arm[1].rotation = Quaternion.FromToRotation(arm[2].position - arm[1].position, a + way * far - arm[1].position) * arm[1].rotation;
        // The forearm turns with the hand, or the wrist would be wrung
        Vector3 axis = (arm[2].position - arm[1].position).normalized;
        float turn = Vector3.SignedAngle(Vector3.ProjectOnPlane(arm[1].forward, axis), Vector3.ProjectOnPlane(to.forward, axis), axis);
        arm[1].rotation = Quaternion.AngleAxis(turn * 0.65f, axis) * arm[1].rotation;
        arm[2].rotation = to.rotation;
    }

    void Dress(bool mine)
    {
        if (mine != hiddenFromMe)
        {
            hiddenFromMe = mine;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = mine ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }
        int team = TeamMember.TeamOf(player.gameObject);
        if (team != shownTeam) Wear(team);
    }

    public void Wear(int team)
    {
        shownTeam = team;
        Material m = teamSkins[team >= 0 && team < teamSkins.Length ? team : 0];
        skin.sharedMaterial = m;
        if (alsoSkinned != null) foreach (Renderer r in alsoSkinned) if (r != null) r.sharedMaterial = m;
    }

    void OnShot(Weapon w, bool alt)
    {
        if (w is RayBurster) return;        // (every ray of its burst kicks: see OnVolley)
        if (w is CigaretteWeapon && alt) return;    // smoked, not thrown
        Attack(w);
    }

    void OnVolley(HitScan w, List<HitScan.ShotImpact> impacts) { if (w is RayBurster) Attack(w); }

    void Attack(Weapon w)
    {
        if (loadout == null || w == null || w.gameObject != loadout.gameObject) return;
        for (int i = 0; i < slots.Length; i++)
            if (loadout.GetWeapon(i) == w) Attack(i);
    }

    /// <summary>Plays the attack of one of the three weapons.</summary>
    public void Attack(int slot)
    {
        if (string.IsNullOrEmpty(slots[slot].attack)) return;
        animator.SetTrigger(slots[slot].attack);
        sinceAttack = 0f;
    }

    bool OnGround()
    {
        Vector3 feet = player.position + Vector3.up * (cc != null ? cc.center.y - cc.height * 0.5f : -1f);
        int n = Physics.RaycastNonAlloc(feet + Vector3.up * 0.3f, Vector3.down, hits, 0.5f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (hits[i].collider != null && !hits[i].collider.transform.IsChildOf(player)) return true;
        return false;
    }
}
