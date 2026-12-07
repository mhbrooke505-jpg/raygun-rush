using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Puts the supplied character on a class prefab, with its weapons in its hand (what others see, CharacterModel) and in
/// front of the camera (what you see, HeldWeapon). Called by Raygun Rush > Set Up Prototype Classes, so it can run again.
/// The gameplay colliders are not touched.
/// </summary>
public static class CharacterBuilder
{
    /// <summary>The sculpts are about 1.8 m tall and the hitbox is 2 m.</summary>
    public const float Scale = 1.1f;

    /// <summary>When the throwing clips let go (s): frames 11 and 9 of 30, played 1.6 times as fast.</summary>
    const float KunaiRelease = 0.23f, CigaretteRelease = 0.19f;
    const string Hammer = "hammer", Upright = "upright";    // mounts that did not come with the clips

    class Hand
    {
        public string weapon, mount, attack;
        public int hold;
        public bool thrown;
        public float release = 0.1f;
        public int right = 1, left;                     // how the hands close (see CharacterModel.Slot)
        public Hand(string weapon, string mount, int hold, string attack, bool thrown = false)
        { this.weapon = weapon; this.mount = mount; this.hold = hold; this.attack = attack; this.thrown = thrown; }
    }

    /// <summary>Primary, secondary, melee: what is in the character's hand and how it is used.</summary>
    static Hand[] Hands(string name)
    {
        switch (name)
        {
            case "ranger": return new[] { new Hand("Rocket Launcher", null, 2, "Fire") { left = 2 }, new Hand("Ray Burster", "pistol", 1, "Fire") { left = 2 }, new Hand("Wrench", Hammer, 0, "Melee") };
            case "farmer": return new[] { null, null, new Hand("Pitchfork", "pitchfork", 1, "SpearMelee") { left = 1 } };
            case "master": return new[] { new Hand("Shotgun", "shotgun", 1, "Fire") { left = 2 }, new Hand("Kunai", "kunai", 0, "KunaiThrow", true) { release = KunaiRelease }, new Hand(null, null, 0, "PalmStrike") };
            default: return new[] { new Hand("Gas Grenade", "bomb", 1, "BombThrow", true) { right = 2 }, new Hand("Cigarette", "cigarette", 2, "CigaretteThrow", true) { release = CigaretteRelease, right = 2 }, new Hand("Fan", Upright, 2, "CigaretteMelee") };
        }
    }

    public static void Install(string className, GameObject body, HeroLoadout loadout, Camera cam)
    {
        string name = className.ToLowerInvariant();
        // The stand-ins: the capsule, and the boxes in front of the camera (their colliders were stray hitboxes)
        foreach (Component c in new Component[] { body.GetComponent<MeshRenderer>(), body.GetComponent<MeshFilter>() }) if (c != null) Object.DestroyImmediate(c, true);
        foreach (string old in new[] { "Melee", "Rocket Launcher" }) Drop(cam.transform.Find(old));
        foreach (HeldWeapon h in cam.GetComponentsInChildren<HeldWeapon>(true)) Drop(h.transform);
        Drop(body.transform.Find("Character"));

        CharacterModel who = Character(name, body, loadout);
        InHand(name, loadout, cam, who);
    }

    static void Drop(Transform t) { if (t != null) Object.DestroyImmediate(t.gameObject, true); }

    // ------------------------------------------------------------------ what others see
    static CharacterModel Character(string name, GameObject body, HeroLoadout loadout)
    {
        string fbx = CharacterSkins.ModelDir + "/" + name + ".fbx";
        Transform root = new GameObject("Character").transform;
        root.SetParent(body.transform, false);
        CharacterController cc = body.GetComponent<CharacterController>();
        root.localPosition = Vector3.up * (cc.center.y - cc.height * 0.5f);
        root.localScale = Vector3.one * Scale;

        GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(Need<GameObject>(fbx), root);
        Animator anim = rig.GetComponent<Animator>();
        anim.runtimeAnimatorController = Need<AnimatorController>(CharacterSkins.ModelDir + "/" + name + "_Animator.controller");
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        rig.AddComponent<RaygunAnimEvents>();

        CharacterModel m = root.gameObject.AddComponent<CharacterModel>();
        m.animator = anim;
        m.skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
        m.skin.sharedMesh = Need<Mesh>(CharacterSkins.MeshPath(name));
        for (int i = 0; i < 3; i++) m.teamSkins[i] = Need<Material>(CharacterSkins.MaterialPath(name, i));
        m.skin.sharedMaterials = new[] { m.teamSkins[0] };
        m.runSpeed = JsonUtility.FromJson<Clips>(File.ReadAllText(CharacterSkins.ModelDir + "/" + name + "_clips.json")).run_speed_mps * Scale;

        Transform socket = rig.GetComponentsInChildren<Transform>(true).First(t => t.name == "RightHandWeapon");
        Hand[] hands = Hands(name);
        for (int i = 0; i < 3; i++)
        {
            CharacterModel.Slot s = m.slots[i] = new CharacterModel.Slot();
            if (hands[i] == null) continue;
            s.hold = hands[i].hold;
            s.attack = hands[i].attack;
            s.thrown = hands[i].thrown;
            s.release = hands[i].release;
            s.right = hands[i].right;
            s.left = hands[i].left;
            if (hands[i].weapon == null) continue;
            bool shoulder = hands[i].weapon == "Rocket Launcher";
            Transform w = FxBuilder.Supplied(hands[i].weapon, shoulder ? root : socket);
            if (shoulder)
            {
                // It lies on the shoulder and the hands go to it (see CharacterModel.Carry)
                w.localScale = Vector3.one / Scale;
                s.onShoulder = true;
                s.restsAt = WeaponModels.LauncherRest;
                s.rightWrist = HandModels.Wrist(LauncherGrip, w, Vector3.zero, GripAxis, Vector3.right);
                s.leftWrist = HandModels.Wrist(LauncherBarrel, w, new Vector3(0f, WeaponModels.LauncherAxis, WeaponModels.LauncherBand), Vector3.back, BarrelSide);
            }
            else Seat(w, name, hands[i]);
            s.model = w.gameObject;
            s.muzzle = w.Find("Muzzle");
            w.gameObject.SetActive(false);
        }
        return m;
    }

    /// <summary>Puts a weapon into the hand socket. The hand's own axes: +Y along the fingers, +X to the thumb, +Z out of its back.</summary>
    static void Seat(Transform w, string name, Hand h)
    {
        if (h.mount == Hammer) { w.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.down); w.localPosition = new Vector3(0.02f, -0.01f, -0.028f); }
        else if (h.mount == Upright) { w.localRotation = Quaternion.LookRotation(new Vector3(0.55f, 1f, 0f), Vector3.right); w.localPosition = new Vector3(0f, 0.03f, -0.02f); w.localScale = Vector3.one * 0.85f; }
        else w.localRotation = Mount(name, h.mount);
        if (h.weapon == "Ray Burster") w.localPosition -= w.localRotation * Vector3.Scale(BursterGrip, w.localScale);
    }

    [System.Serializable] class Clips { public float run_speed_mps = 3f; }

    /// <summary>How a weapon sits in the hand socket: from weapon_mounts beside the clips (its rows are in the FBX's axes; Unity mirrors X).</summary>
    static Quaternion Mount(string name, string weapon)
    {
        string json = File.ReadAllText(CharacterSkins.ModelDir + "/" + name + "_clips.json");
        int at = json.IndexOf("\"" + weapon + "\"", json.IndexOf("weapon_mounts"));
        List<float> n = new List<float>();
        foreach (System.Text.RegularExpressions.Match x in System.Text.RegularExpressions.Regex.Matches(json.Substring(at, Mathf.Min(1600, json.Length - at)), @"-?\d+(\.\d+)?([eE][-+]?\d+)?"))
            if (n.Count < 12) n.Add(float.Parse(x.Value, System.Globalization.CultureInfo.InvariantCulture));
        return Quaternion.LookRotation(new Vector3(-n[1], n[5], n[9]), new Vector3(-n[2], n[6], n[10]));
    }

    static T Need<T>(string path) where T : Object
    {
        T a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null) throw new FileNotFoundException(path + " is missing: run Tools > Raygun Rush > Rebuild Character Skins.");
        return a;
    }

    // ------------------------------------------------------------------ what you see

    static readonly Vector3 GripAxis = new Vector3(0f, 1f, 0.36f), BarrelSide = new Vector3(-1f, -0.15f, 0f);
    /// <summary>The middle of the Ray Burster's grip (its model starts at the drum).</summary>
    static readonly Vector3 BursterGrip = Quaternion.LookRotation(Vector3.Cross(Vector3.right, GripAxis), GripAxis) * new Vector3(0f, 0.036f, -0.070f);
    static readonly HandModels.Pose LauncherGrip = new HandModels.Pose { hold = HandModels.Hold.Trigger, radius = 0.020f, arm = new Vector3(0.30f, -0.75f, -1f) },
        LauncherBarrel = new HandModels.Pose { radius = WeaponModels.LauncherRadius + 0.005f, left = true, arm = new Vector3(0.45f, 0.35f, -1f) };
    /// <summary>The arm of a hand that swings or throws (m): its end must not come into view.</summary>
    const float Long = 0.8f;
    /// <summary>A hand under a pole or a barrel, its arm coming from behind and below.</summary>
    static HandModels.Pose Under(float radius, bool left) => new HandModels.Pose { radius = radius, left = left, arm = new Vector3(0.50f, -1f, -0.75f) };

    /// <summary>Leaning to the right, its face to you.</summary>
    static readonly Vector3 FanAngles = Quaternion.LookRotation(new Vector3(0.48f, 0.86f, 0.12f), Vector3.Cross(new Vector3(0.48f, 0.86f, 0.12f), new Vector3(0.12f, 0f, -1f))).eulerAngles;

    static void InHand(string name, HeroLoadout l, Camera cam, CharacterModel who)
    {
        cam.nearClipPlane = 0.05f;          // (the launcher starts beside your ear)
        List<Renderer> skinned = new List<Renderer>();
        Transform on;
        Renderer Grasp(HandModels.Pose s, Vector3 at, Vector3 axis, Vector3 palm) { Renderer r = HandModels.Add(name, s, on, at, axis, palm, who); skinned.AddRange(r.GetComponentsInChildren<Renderer>()); return r; }
        Renderer Take(HandModels.Pose s, Vector3 at, Vector3 axis, Vector3 angles, Vector3 elbow, Vector3? palm = null) { Renderer r = HandModels.Add(name, s, on, at, axis, Quaternion.Euler(angles), elbow, palm, who); skinned.AddRange(r.GetComponentsInChildren<Renderer>()); return r; }
        Vector3 turned;
        switch (name)
        {
            case "ranger":
                l.primaryWeaponModel = Held(cam, "Rocket Launcher", 0, HeldWeapon.Move.Gun, new Vector3(0.30f, -0.36f, 0.24f), new Vector3(-3f, -4f, 0f), 1f, 0.5f, out on);
                l.primaryWeapon.firePoint = Muzzle(l.primaryWeaponModel);
                Grasp(LauncherGrip, Vector3.zero, GripAxis, Vector3.right);
                Grasp(LauncherBarrel, new Vector3(0f, WeaponModels.LauncherAxis, WeaponModels.LauncherBand), Vector3.back, BarrelSide);

                on = l.secondaryWeaponModel.GetComponent<HeldRayBurster>().model;
                turned = l.secondaryWeaponModel.GetComponent<HeldRayBurster>().restAngles;
                Clear(on);
                Take(new HandModels.Pose { hold = HandModels.Hold.Trigger, radius = 0.021f, trigger = 0.049f }, BursterGrip, GripAxis, turned, new Vector3(0.20f, -0.48f, -0.85f), Vector3.right);

                l.meleeWeaponModel = Held(cam, "Wrench", 2, HeldWeapon.Move.Swing, new Vector3(0.25f, -0.22f, 0.52f), turned = new Vector3(-76f, -24f, 8f), 1f, 0.5f, out on);
                Take(new HandModels.Pose { radius = 0.018f, reach = Long }, Vector3.zero, Vector3.forward, turned, new Vector3(0.22f, -0.45f, -0.85f));
                break;
            case "farmer":
                l.meleeWeaponModel = Held(cam, "Pitchfork", 2, HeldWeapon.Move.Thrust, new Vector3(0.27f, -0.27f, 0.36f), turned = new Vector3(-5f, -8f, 12f), 1.1f, 0.5f, out on);
                Take(Under(0.0145f, false), Vector3.forward * 0.06f, Vector3.forward, turned, new Vector3(0.20f, -0.75f, -0.65f), new Vector3(0.5f, -1f, 0f));
                Grasp(Under(0.0145f, true), Vector3.forward * 0.42f, Vector3.forward, Vector3.down);
                break;
            case "master":
                l.primaryWeaponModel = Held(cam, "Shotgun", 0, HeldWeapon.Move.Gun, new Vector3(0.20f, -0.25f, 0.46f), new Vector3(-3f, -7f, 0f), 1f, 0.42f, out on);
                l.primaryWeapon.firePoint = Muzzle(l.primaryWeaponModel);
                l.primaryWeaponModel.GetComponent<HeldWeapon>().kick = 1.3f;
                Grasp(new HandModels.Pose { hold = HandModels.Hold.Trigger, radius = 0.019f, trigger = 0.047f }, Vector3.zero, new Vector3(0f, 1f, 0.25f), Vector3.right);
                Grasp(Under(0.036f, true), new Vector3(0f, 0.018f, 0.235f), Vector3.forward, new Vector3(-0.35f, -1f, 0f));

                l.secondaryWeaponModel = Held(cam, "Kunai", 1, HeldWeapon.Move.Throw, new Vector3(0.23f, -0.18f, 0.52f), turned = new Vector3(-72f, -30f, 12f), 1f, 0.4f, out on);
                l.secondaryWeaponModel.GetComponent<HeldWeapon>().release = ((KunaiThrower)l.secondaryWeapon).releaseDelay = KunaiRelease;
                Take(new HandModels.Pose { radius = 0.0115f, reach = Long }, Vector3.forward * 0.026f, Vector3.forward, turned, new Vector3(0.22f, -0.45f, -0.85f));
                l.meleeWeaponModel = Palm(cam, name, who, skinned);
                break;
            case "flapper":
                HeldGrenade g = l.primaryWeaponModel.GetComponent<HeldGrenade>();
                on = g.model;
                Clear(on);
                float ball = on.localScale.x;
                Take(new HandModels.Pose { hold = HandModels.Hold.Ball, radius = 0.050f * ball, reach = Long }, Vector3.zero, Quaternion.Inverse(Quaternion.Euler(g.restAngles)) * new Vector3(0.50f, 0.84f, -0.10f), g.restAngles, new Vector3(0.30f, -0.50f, -0.85f), new Vector3(0.85f, -0.5f, -0.05f)).transform.localScale = Vector3.one / ball;

                l.secondaryWeaponModel = Held(cam, "Cigarette", 1, HeldWeapon.Move.Throw, new Vector3(0.19f, -0.13f, 0.46f), turned = new Vector3(-57f, -79f, 0f), 1.15f, 0.4f, out on);
                HeldWeapon lit = l.secondaryWeaponModel.GetComponent<HeldWeapon>();
                lit.release = ((CigaretteWeapon)l.secondaryWeapon).releaseDelay = CigaretteRelease;
                lit.wisp = FxBuilder.Smoulder(on.GetComponentsInChildren<Transform>(true).First(t => t.name == "Ember"), cam.transform);
                Take(new HandModels.Pose { hold = HandModels.Hold.Pinch, radius = 0.0042f, reach = Long }, Vector3.zero, Vector3.forward, turned, new Vector3(0.22f, -0.55f, -0.80f));

                l.meleeWeaponModel = Held(cam, "Fan", 2, HeldWeapon.Move.Swing, new Vector3(0.24f, -0.20f, 0.56f), turned = FanAngles, 0.8f, 0.42f, out on);
                Take(new HandModels.Pose { hold = HandModels.Hold.Pinch, radius = 0.0050f, reach = Long }, Vector3.forward * -0.022f, Vector3.forward, turned, new Vector3(0.55f, -0.60f, -0.60f), Vector3.forward);      // the thumb in front, the fingers behind
                break;
        }
        foreach (GameObject g in new[] { l.secondaryWeaponModel, l.meleeWeaponModel })
        {
            HeldWeapon h = g != null ? g.GetComponent<HeldWeapon>() : null;
            if (h != null && h.move != HeldWeapon.Move.Gun && h.move != HeldWeapon.Move.Thrust) h.Settle(h.model.GetComponentsInChildren<Transform>(true).First(t => t.name == "Right Hand").Find("Arm"));
        }
        who.alsoSkinned = skinned.ToArray();
        // HeroLoadout shows the equipped one
        foreach (GameObject g in new[] { l.primaryWeaponModel, l.secondaryWeaponModel, l.meleeWeaponModel }) if (g != null) g.SetActive(false);
    }

    /// <summary>Takes the hands off again (these two models are not made new every time).</summary>
    static void Clear(Transform model) { foreach (string n in new[] { "Right Hand", "Left Hand" }) Drop(model.Find(n)); }

    static Transform Muzzle(GameObject held) { return held.GetComponentsInChildren<Transform>(true).First(t => t.name == "Muzzle"); }

    static GameObject Held(Camera cam, string weapon, int slot, HeldWeapon.Move move, Vector3 rest, Vector3 angles, float scale, float duration, out Transform on)
    {
        HeldWeapon h = new GameObject("Held " + weapon).AddComponent<HeldWeapon>();
        h.transform.SetParent(cam.transform, false);
        on = h.model = new GameObject(weapon).transform;
        h.model.SetParent(h.transform, false);
        Transform w = FxBuilder.Supplied(weapon, h.model);
        w.localScale = Vector3.one * scale;
        h.item = w.gameObject;
        return Finish(h, slot, move, rest, angles, duration);
    }

    static GameObject Finish(HeldWeapon h, int slot, HeldWeapon.Move move, Vector3 rest, Vector3 angles, float duration)
    {
        h.slot = slot;
        h.move = move;
        h.rest = rest;
        h.restAngles = angles;
        h.duration = duration;
        foreach (MeshRenderer r in h.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        h.Pose(1f, 99f, 0f, 1f);
        return h.gameObject;
    }

    /// <summary>The Master's bare hands: the right one strikes, the left one guards.</summary>
    static GameObject Palm(Camera cam, string name, CharacterModel who, List<Renderer> skinned)
    {
        HeldWeapon h = new GameObject("Held Palm").AddComponent<HeldWeapon>();
        h.transform.SetParent(cam.transform, false);
        h.model = new GameObject("Palm").transform;
        h.offHand = new GameObject("Guard").transform;
        h.model.SetParent(h.transform, false);
        h.offHand.SetParent(h.transform, false);
        h.offRest = new Vector3(-0.20f, -0.22f, 0.56f);
        h.offAngles = new Vector3(-12f, 52f, -8f);
        // the fingers up, the palm ahead
        skinned.AddRange(HandModels.Add(name, new HandModels.Pose { hold = HandModels.Hold.Open, arm = new Vector3(0.65f, -0.25f, -1f), reach = Long }, h.model, Vector3.zero, Vector3.left, Vector3.back, who).GetComponentsInChildren<Renderer>());
        skinned.AddRange(HandModels.Add(name, new HandModels.Pose { hold = HandModels.Hold.Open, left = true, arm = new Vector3(0.65f, -0.25f, -1f) }, h.offHand, Vector3.zero, Vector3.right, Vector3.back, who).GetComponentsInChildren<Renderer>());
        return Finish(h, 2, HeldWeapon.Move.Palm, new Vector3(0.21f, -0.18f, 0.50f), new Vector3(-12f, -48f, 8f), 0.45f);
    }
    // ------------------------------------------------------------------ self test
    public static bool SelfTest(System.Func<string, bool, string, bool> check)
    {
        bool ok = true;
        foreach (string cls in new[] { "Farmer", "Ranger", "Master", "Flapper" })
        {
            GameObject p = Need<GameObject>("Assets/prefabs/" + cls + ".prefab");
            CharacterModel m = p.GetComponentInChildren<CharacterModel>(true);
            HeroLoadout l = p.GetComponentInChildren<HeroLoadout>(true);
            bool worn = m != null && m.animator != null && m.animator.runtimeAnimatorController != null && m.animator.avatar != null && m.animator.avatar.isHuman && m.skin != null &&
                m.skin.sharedMesh != null && m.teamSkins.Length == 3 && m.teamSkins.All(s => s != null && s.mainTexture != null) && m.teamSkins.Distinct().Count() == 3;
            ok &= check(cls + " has its character, with a skin for each team", worn, "");
            if (!worn) continue;

            string wrong = "";
            for (int i = 0; i < 3; i++)
            {
                Weapon w = i == 0 ? l.primaryWeapon : i == 1 ? l.secondaryWeapon : l.meleeWeapon;
                if (w == null) continue;
                GameObject view = i == 0 ? l.primaryWeaponModel : i == 1 ? l.secondaryWeaponModel : l.meleeWeaponModel;
                if (view == null || view.GetComponentInParent<Camera>(true) == null) wrong += w.weaponName + " (view) ";
                bool empty = w.weaponName == "Palm Strike";
                if (!empty && (m.slots[i].model == null || (m.slots[i].onShoulder ? m.slots[i].rightWrist == null || m.slots[i].leftWrist == null : m.slots[i].model.transform.parent.name != "RightHandWeapon"))) wrong += w.weaponName + " (hand) ";
                if (string.IsNullOrEmpty(m.slots[i].attack) || !((AnimatorController)m.animator.runtimeAnimatorController).parameters.Any(x => x.name == m.slots[i].attack)) wrong += w.weaponName + " (attack) ";
            }
            ok &= check(cls + " has every weapon in view, in hand, and a clip to use it with", wrong.Length == 0, wrong.Trim());
            string bare = "";
            foreach (GameObject view in new[] { l.primaryWeaponModel, l.secondaryWeaponModel, l.meleeWeaponModel })
                if (view != null && !view.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name.EndsWith(" Hand") && m.alsoSkinned.Contains(r) && r.GetComponent<MeshFilter>().sharedMesh != null)) bare += view.name + " ";
            ok &= check(cls + " has hands on everything it holds, in its team's colours", bare.Length == 0, bare.Trim());
            int stray = p.GetComponentsInChildren<Collider>(true).Count(c => c.gameObject != l.gameObject);
            ok &= check(cls + " has no colliders but its own capsule, and no stand-in shapes", stray == 0 && l.GetComponent<MeshRenderer>() == null, stray + " stray");
        }
        return ok;
    }
}
