using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The hands you see in first person: five round fingers wrapped round whatever is held, in the glove, cuff and sleeve
/// (or skin, bands and pearls) of the class. They wear the character's own skin, so they follow the team's colours:
/// every part takes its colour from one spot of it.
///
/// A hand's frame: the thing held runs along Y with the index finger at the top, the palm is on its right (+X) and the
/// arm comes from behind (-Z). A left hand is the mirror image (X). The forearm is a model of its own ("Arm") that turns
/// in the wrist and runs along its Z, so that HeldWeapon can keep the elbow off the screen while the hand swings.
/// </summary>
public static class HandModels
{
    public enum Hold { Grip, Trigger, Pinch, Ball, Open }

    public class Pose
    {
        public Hold hold;
        public float radius = 0.018f;                                   // of what is held
        public bool left;
        public Vector3 arm = new Vector3(0.10f, -0.35f, -1f);           // from the wrist towards the elbow
        public float size = 1f, reach = 0.42f;
        public float trigger = 0.060f;                                  // how far in front of the middle of the grip the trigger finger is
    }

    // ------------------------------------------------------------------ shape

    struct Limb { public Vector3 a, b; public float ra, rb; }

    /// <summary>A round shape: groups of capsules, melted together.</summary>
    class Clay
    {
        public readonly List<(List<Limb> limbs, float soft)> groups = new List<(List<Limb>, float)>();
        public float between = 0.006f;

        public void Chain(float soft, Vector3[] p, params float[] r)
        {
            var g = new List<Limb>();
            for (int i = 0; i + 1 < p.Length; i++) g.Add(new Limb { a = p[i], b = p[i + 1], ra = r[Mathf.Min(i, r.Length - 1)], rb = r[Mathf.Min(i + 1, r.Length - 1)] });
            groups.Add((g, soft));
        }

        static float Melt(float a, float b, float k) { float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k; return Mathf.Min(a, b) - h * h * k * 0.25f; }

        public float At(Vector3 q)
        {
            float all = 99f;
            for (int g = 0; g < groups.Count; g++)
            {
                float d = 99f; var limbs = groups[g].limbs;
                for (int i = 0; i < limbs.Count; i++)
                {
                    Limb l = limbs[i]; Vector3 ab = l.b - l.a, aq = q - l.a;
                    float t = Mathf.Clamp01(Vector3.Dot(aq, ab) / Mathf.Max(1e-9f, ab.sqrMagnitude));
                    d = Melt(d, (aq - ab * t).magnitude - Mathf.Lerp(l.ra, l.rb, t), 0.004f);
                }
                all = Melt(all, d, groups[g].soft);
            }
            return all;
        }

        public Bounds Box()
        {
            var b = new Bounds(groups[0].limbs[0].a, Vector3.zero);
            foreach (var g in groups) foreach (var l in g.limbs) { b.Encapsulate(new Bounds(l.a, Vector3.one * l.ra * 2f)); b.Encapsulate(new Bounds(l.b, Vector3.one * l.rb * 2f)); }
            b.Expand(0.012f);
            return b;
        }
    }

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    static float Bulk(string cls) => cls == "ranger" ? 1.12f : cls == "flapper" ? 0.90f : 1f;

    /// <summary>Fingers, palm and wrist. tips: where the nails go.</summary>
    static Clay Shape(Pose s, float bulk, out Vector3 wrist, List<(Vector3 at, Vector3 outwards, Vector3 along)> tips)
    {
        var c = new Clay();
        float[] height = { 0.0300f, 0.0100f, -0.0100f, -0.0285f }, thick = { 0.0098f, 0.0102f, 0.0096f, 0.0084f }, length = { 0.086f, 0.094f, 0.088f, 0.070f };
        var knuckle = new Vector3[4]; var finger = new Vector3[4][]; Vector3[] thumb; Vector3 w;
        float r = s.radius / bulk;                 // what is held keeps its size in a bigger hand
        switch (s.hold)
        {
            case Hold.Open:         // a palm held out flat: the fingers go up (Z), the palm faces left (-X)
                w = V(0.004f, 0f, -0.095f);
                for (int i = 0; i < 4; i++)
                {
                    float y = height[i] * 1.02f, l = length[i] * 0.94f, lean = (height[i] - 0.004f) * 0.20f, bend = 0.7f + 0.35f * i;     // (the little finger bends the most)
                    knuckle[i] = V(0.004f, y, -0.004f - Mathf.Abs(i - 1) * 0.004f);
                    finger[i] = new[] { knuckle[i], knuckle[i] + V(0.002f - 0.002f * bend, lean, l * 0.44f), knuckle[i] + V(-0.007f * bend, lean * 1.6f, l * 0.75f), knuckle[i] + V(-0.017f * bend, lean * 1.9f, l * 0.97f) };
                }
                thumb = new[] { V(-0.004f, 0.016f, -0.072f), V(-0.016f, 0.038f, -0.044f), V(-0.024f, 0.052f, -0.016f), V(-0.026f, 0.055f, 0.010f) };
                break;
            case Hold.Pinch:        // between the tips of the first two fingers and the thumb, the others fanned out
                w = V(0.052f, -0.030f, -0.088f);
                knuckle = new[] { V(0.034f, 0.014f, -0.010f), V(0.036f, -0.006f, -0.008f), V(0.037f, -0.025f, -0.014f), V(0.036f, -0.042f, -0.024f) };
                finger[0] = new[] { knuckle[0], V(0.034f, 0.022f, 0.026f), V(0.018f, 0.018f, 0.044f), V(r + 0.007f, 0.011f, 0.046f) };
                finger[1] = new[] { knuckle[1], V(0.037f, -0.004f, 0.032f), V(0.021f, -0.007f, 0.050f), V(r + 0.007f, -0.010f, 0.046f) };
                finger[2] = new[] { knuckle[2], V(0.044f, -0.026f, 0.030f), V(0.034f, -0.029f, 0.054f), V(0.018f, -0.031f, 0.064f) };
                finger[3] = new[] { knuckle[3], V(0.050f, -0.050f, 0.012f), V(0.050f, -0.056f, 0.036f), V(0.044f, -0.060f, 0.055f) };
                thumb = new[] { V(0.036f, 0.004f, -0.060f), V(0.014f, 0.010f, -0.028f), V(-r - 0.005f, 0.006f, 0.008f), V(-r - 0.008f, 0.000f, 0.036f) };
                break;
            default:
            {
                bool big = r > 0.035f;
                float from = (big ? 62f : 58f) * Mathf.Deg2Rad;
                Vector3 Round(float a, float y, float off) { float rr = s.hold == Hold.Ball ? Mathf.Sqrt(Mathf.Max(0.0004f, r * r - y * y * 1.4f)) : r; return V(Mathf.Sin(a) * (rr + off), y, Mathf.Cos(a) * (rr + off)); }
                float spread = s.hold == Hold.Ball ? 1.25f : 1f;
                for (int i = 0; i < 4; i++)
                {
                    float y = height[i] * spread, tf = thick[i], rho = r + tf, turn = Mathf.Min(length[i] / rho, 3.9f);
                    knuckle[i] = Round(from, y, tf + 0.003f);
                    finger[i] = new Vector3[4];
                    float[] part = { 0f, 0.42f, 0.74f, 1f };
                    for (int k = 0; k < 4; k++)
                    {
                        float bulge = k == 1 || k == 2 ? rho * (1f / Mathf.Cos(Mathf.Min(0.9f, turn * 0.17f)) - 1f) * 0.8f : 0f;
                        finger[i][k] = k == 0 ? knuckle[i] : Round(from - turn * part[k], y * (1f - 0.05f * k), tf + bulge);
                    }
                }
                if (s.hold == Hold.Trigger)
                    finger[0] = new[] { knuckle[0], V(r + 0.008f, 0.036f, s.trigger - 0.020f), V(r - 0.002f, 0.038f, s.trigger), V(-0.010f, 0.036f, s.trigger) };
                if (big)
                {
                    float palm = Mathf.Min(0.085f / (r + 0.016f), 1.25f);
                    w = Round(from + palm * 0.96f, -0.004f, 0.024f);
                    // round a ball opposite the fingers, along a barrel
                    thumb = s.hold == Hold.Ball
                        ? new[] { Round(from + palm * 0.72f, 0.026f, 0.014f), Round(from + palm * 0.98f, 0.046f, 0.0125f), Round(from + palm * 1.30f, 0.054f, 0.011f), Round(from + palm * 1.58f, 0.056f, 0.010f) }
                        : new[] { Round(from + palm * 0.80f, 0.016f, 0.014f), Round(from + palm * 1.10f, 0.038f, 0.0100f), Round(from + palm * 1.32f, 0.060f, 0.0060f), Round(from + palm * 1.46f, 0.082f, 0.0030f) };
                }
                else
                {
                    w = V(r + 0.012f, -0.006f, -0.080f);
                    thumb = s.hold == Hold.Trigger
                        ? new[] { V(r + 0.006f, 0.016f, -0.052f), V(r * 0.4f, 0.034f, -r - 0.017f), V(-r - 0.011f, 0.040f, -0.004f), V(-r - 0.012f, 0.036f, 0.024f) }
                        : new[] { V(r + 0.002f, 0.012f, -0.054f), V(r * 0.1f, 0.026f, -r - 0.021f), V(-r - 0.016f, 0.025f, -0.012f), V(-r - 0.025f, 0.014f, 0.012f) };     // over the tips of the fingers
                    // the balls of the thumb and of the little finger lie against what is held
                    c.Chain(0.014f, new[] { w, V(r * 0.55f, 0.010f, -r - 0.022f) }, 0.0205f, 0.0170f);
                    c.Chain(0.014f, new[] { w, V(r * 0.85f, -0.020f, -r - 0.016f) }, 0.0205f, 0.0145f);
                }
                break;
            }
        }
        // the palm: a fan of soft ridges from the wrist
        c.Chain(0.010f, new[] { w, Vector3.Lerp(w, knuckle[0], 0.55f) + V(0f, 0.004f, 0f), knuckle[0] }, 0.0215f, 0.0165f, 0.0128f);
        for (int i = 1; i < 4; i++) c.Chain(0.016f, new[] { w, Vector3.Lerp(w, knuckle[i], 0.55f), knuckle[i] }, 0.0215f, 0.0160f, 0.0124f - i * 0.0005f);
        c.Chain(0.014f, thumb.Take(2).ToArray(), 0.0165f, 0.0128f);
        c.Chain(0.006f, thumb.Skip(1).ToArray(), 0.0126f, 0.0112f, 0.0098f);
        for (int i = 0; i < 4; i++) c.Chain(0.0035f, finger[i], thick[i] + 0.0016f, thick[i] + 0.0004f, thick[i] - 0.0002f, thick[i] - 0.0012f);
        foreach (var f in finger.Append(thumb))
        {
            Vector3 along = (f[3] - f[2]).normalized, back = f == thumb && s.hold != Hold.Open ? (f[3] - V(0f, f[3].y, f[3].z)) : f[2] - (f[1] + f[3]) / 2f;
            if (s.hold == Hold.Open) back = Vector3.right;
            tips.Add((f[3], Vector3.ProjectOnPlane(back, along).normalized, along));
        }
        wrist = w;
        return c;
    }

    /// <summary>Where the wrist of a character is that holds something like this, for CharacterModel: a point under the weapon, turned like the
    /// hand bones are (+Y along the fingers, +Z out of the back of the hand).</summary>
    public static Transform Wrist(Pose s, Transform weapon, Vector3 at, Vector3 axis, Vector3 palm)
    {
        var t = new GameObject(s.left ? "Left Wrist" : "Right Wrist").transform;
        t.SetParent(weapon, false);
        Vector3 y = axis.normalized, x = Vector3.ProjectOnPlane(palm, y).normalized, z = Vector3.Cross(s.left ? -x : x, y);
        bool big = s.radius > 0.035f;
        // round a tube the middle of the palm lies against its side, and the fingers start along it
        float tilt = big ? 14f * Mathf.Deg2Rad : 0f;
        Vector3 fingers = z * Mathf.Cos(tilt) - x * Mathf.Sin(tilt), back = x * Mathf.Cos(tilt) + z * Mathf.Sin(tilt);
        t.localPosition = at + back * (s.radius + 0.020f) - fingers * (big ? 0.075f : 0.095f);
        t.localRotation = Quaternion.LookRotation(back, fingers);
        return t;
    }

    // ------------------------------------------------------------------ clothes

    /// <summary>The middle of the triangle of the character's right arm nearest to a place along it: 0 the elbow, 1 the wrist, 2 the fingertips.</summary>
    class Skin
    {
        readonly Mesh m; readonly Vector3[] mid; readonly Vector2[] uv; readonly Vector3 elbow, wrist, tip, back;
        public Skin(string name)
        {
            var smr = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterSkins.ModelDir}/{name}.fbx").GetComponentInChildren<SkinnedMeshRenderer>();
            m = AssetDatabase.LoadAssetAtPath<Mesh>(CharacterSkins.MeshPath(name));
            Matrix4x4 Bind(string b) => m.bindposes[Array.FindIndex(smr.bones, x => x.name == b)].inverse;
            Matrix4x4 hand = Bind("RightHand");
            elbow = Bind("RightLowerArm").GetColumn(3); wrist = hand.GetColumn(3);
            tip = wrist + (wrist - elbow) * 0.7f; back = ((Vector3)hand.GetColumn(2)).normalized * (wrist - elbow).magnitude * 0.16f;
            var v = m.vertices; var u = m.uv; var t = m.triangles;
            mid = new Vector3[t.Length / 3]; uv = new Vector2[mid.Length];
            for (int i = 0; i < mid.Length; i++) { mid[i] = (v[t[i * 3]] + v[t[i * 3 + 1]] + v[t[i * 3 + 2]]) / 3f; uv[i] = (u[t[i * 3]] + u[t[i * 3 + 1]] + u[t[i * 3 + 2]]) / 3f; }
        }
        public Vector2 At(float along) { return Near((along < 1f ? Vector3.LerpUnclamped(elbow, wrist, along) : Vector3.LerpUnclamped(wrist, tip, along - 1f)) + back); }
        public Vector2 Near(Vector3 p) { int best = 0; for (int i = 1; i < mid.Length; i++) if ((mid[i] - p).sqrMagnitude < (mid[best] - p).sqrMagnitude) best = i; return uv[best]; }
        /// <summary>A spot of the team's red on the body, at this height on its front (m).</summary>
        public Vector2 Front(string name, float x, float y)
        {
            var smr = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterSkins.ModelDir}/{name}.fbx").GetComponentInChildren<SkinnedMeshRenderer>();
            return Near(smr.transform.worldToLocalMatrix.MultiplyPoint3x4(new Vector3(x, y, 0.25f)));
        }
    }

    /// <summary>Puts a hand under a weapon: at is where the middle of the palm's grip is, axis where its index finger side points,
    /// palm the side of the weapon that the palm lies on.</summary>
    public static Renderer Add(string cls, Pose s, Transform weapon, Vector3 at, Vector3 axis, Vector3 palm, CharacterModel who)
    {
        var go = new GameObject(s.left ? "Left Hand" : "Right Hand");
        go.transform.SetParent(weapon, false);
        go.transform.localPosition = at;
        // +Y the index finger's side, +X the palm's side (-X for a left hand)
        Vector3 y = axis.normalized, x = Vector3.ProjectOnPlane(palm, y).normalized * (s.left ? -1f : 1f);
        go.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(x, y), y);
        if (s.hold == Hold.Pinch) go.transform.localPosition -= go.transform.localRotation * Vector3.forward * (0.044f * Bulk(cls));      // (it is held by the fingertips)
        go.AddComponent<MeshFilter>().sharedMesh = Build(cls, s, $"{cls} {weapon.name} {go.name}");
        Renderer r = Dressed(go, who);
        var arm = new GameObject("Arm");
        arm.transform.SetParent(go.transform, false);
        Shape(s, Bulk(cls) * s.size, out Vector3 wrist, new List<(Vector3, Vector3, Vector3)>());
        Vector3 side = new Vector3(s.left ? -1f : 1f, 1f, 1f);
        arm.transform.localPosition = Vector3.Scale(wrist, side) * (Bulk(cls) * s.size);
        arm.transform.localRotation = Quaternion.LookRotation(Vector3.Scale(s.arm, side));
        arm.AddComponent<MeshFilter>().sharedMesh = Build(cls, s, $"{cls} {weapon.name} {(s.left ? "Left" : "Right")} Arm", true);
        Dressed(arm, who);
        return r;
    }

    /// <summary>The same for an arm given as you see it: elbow points from the wrist to the elbow in camera space, held is how the weapon is
    /// turned there. The hand turns round what it holds until its wrist is as straight as it can be, or until the palm is on this side of it.</summary>
    public static Renderer Add(string cls, Pose s, Transform weapon, Vector3 at, Vector3 axis, Quaternion held, Vector3 elbow, Vector3? side, CharacterModel who)
    {
        Vector3 y = axis.normalized, arm = (Quaternion.Inverse(held) * elbow).normalized, z = Vector3.ProjectOnPlane(-arm, y).normalized, x = Vector3.Cross(y, z);
        if (side != null) { x = Vector3.ProjectOnPlane(Quaternion.Inverse(held) * side.Value, y).normalized * (s.left ? -1f : 1f); z = Vector3.Cross(x, y); }
        s.arm = Quaternion.Inverse(Quaternion.LookRotation(z, y)) * arm;
        if (s.left) { s.arm.x = -s.arm.x; x = -x; }
        return Add(cls, s, weapon, at, axis, x, who);
    }

    static Renderer Dressed(GameObject go, CharacterModel who)
    {
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = who.teamSkins[0];
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return r;
    }

    const string Dir = "Assets/Models/Characters/Hands";

    /// <summary>The hand up to its wrist, or the arm from there on.</summary>
    public static Mesh Build(string cls, Pose s, string name, bool forearm = false)
    {
        var skin = new Skin(cls);
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        void Colour(Vector2 c) { while (uv.Count < v.Count) uv.Add(c); }
        void Kit(Vector2 c, Action<MeshKit> make)
        {
            var k = new MeshKit(); make(k); var m = k.Done("part"); int first = v.Count;
            v.AddRange(m.vertices); n.AddRange(m.normals); t.AddRange(m.triangles.Select(i => i + first)); Colour(c);
            UnityEngine.Object.DestroyImmediate(m);
        }

        var tips = new List<(Vector3 at, Vector3 outwards, Vector3 along)>();
        float bulk = Bulk(cls) * s.size;
        Clay hand = Shape(s, bulk, out Vector3 wrist, tips);
        float joint = -hand.At(wrist);          // how thick the hand is there: the arm starts as a ball of that size
        if (forearm) { hand = new Clay(); wrist = Vector3.zero; }
        Vector3 arm = Vector3.forward;
        Quaternion along = Quaternion.FromToRotation(Vector3.up, arm);
        bool bare = cls == "flapper" || cls == "master";
        float gloved = cls == "farmer" ? 0.17f : cls == "flapper" ? s.reach : 0.07f;
        if (forearm) hand.Chain(0.014f, new[] { wrist, wrist + arm * 0.040f, wrist + arm * gloved }, joint, cls == "flapper" ? 0.0225f : 0.0255f, cls == "flapper" ? 0.034f : cls == "farmer" ? 0.040f : 0.030f);
        MeshKit.Net(hand.At, hand.Box(), forearm ? 0.0050f : 0.0030f, v, n, t);
        Colour(skin.At(bare ? 1.25f : 1.30f));

        void Sleeve(float from, float r0, float r1, float spot) => Kit(skin.At(spot), k => k.At(wrist + arm * from, along).Lathe(Vector3.zero, MeshKit.Pts(r0 - 0.012f, 0.004f, r0 - 0.003f, 0.000f, r0, 0.003f, r0 + 0.002f, 0.010f, r1, s.reach - from), 36));
        void Band(float from, float wide, float r, Vector2 spot) => Kit(spot, k => k.At(wrist + arm * from, along).Lathe(Vector3.zero, MeshKit.Pts(r - 0.012f, 0f, r - 0.002f, 0f, r, 0.002f, r, wide - 0.002f, r - 0.002f, wide, r - 0.012f, wide), 36));
        if (!forearm)
        {
            if (cls == "flapper")           // painted nails
                foreach (var tip in tips)
                    Kit(skin.Front(cls, 0.02f, 1.02f), k => k.At(tip.at + tip.outwards * 0.0062f + tip.along * 0.0030f, Quaternion.LookRotation(tip.along, tip.outwards)).Lathe(Vector3.zero, MeshKit.Pts(0.0060f, -0.001f, 0.0058f, 0.0012f, 0.0040f, 0.0026f, 0f, 0.0032f), 14));
        }
        else switch (cls)
        {
            case "ranger":
                Kit(skin.At(0.86f), k => k.At(wrist + arm * 0.040f, along).Lathe(Vector3.zero, MeshKit.Pts(0.026f, 0.004f, 0.036f, 0f, 0.041f, 0.004f, 0.0435f, 0.012f, 0.0440f, 0.040f, 0.0425f, 0.050f, 0.038f, 0.055f, 0.030f, 0.056f), 36));
                Sleeve(0.090f, 0.0385f, 0.060f, 0.45f);
                break;
            case "farmer":
                Sleeve(0.160f, 0.0440f, 0.062f, 0.30f);
                break;
            case "master":
                Vector2 white = skin.Front(cls, 0.03f, 1.158f);          // the sash
                Band(0.034f, 0.016f, 0.0375f, white); Band(0.049f, 0.012f, 0.0370f, skin.At(0.50f)); Band(0.060f, 0.016f, 0.0385f, white);
                Sleeve(0.075f, 0.0375f, 0.056f, 0.50f);
                break;
            default:
                // pearls round the wrist
                Vector2 pearl = skin.At(0.97f);
                foreach (float at in new[] { 0.030f, 0.043f })
                    Kit(pearl, k => { k.At(wrist + arm * at, along * Quaternion.Euler(at > 0.04f ? 6f : -5f, 0f, 4f)); for (int i = 0; i < 18; i++) { float a = (i + (at > 0.04f ? 0.5f : 0f)) * Mathf.PI / 9f; k.Ball(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.0285f, 0.0054f, 1f, 10); } });
                break;
        }

        Matrix4x4 to = Matrix4x4.Scale(new Vector3(s.left ? -1f : 1f, 1f, 1f) * bulk);      // (the arm is round: mirroring it does no harm)
        var mesh = new Mesh { name = name };
        if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(v.Select(p => to.MultiplyPoint3x4(p)).ToList());
        mesh.SetNormals(n.Select(p => s.left ? new Vector3(-p.x, p.y, p.z) : p).ToList());
        mesh.SetUVs(0, uv);
        if (s.left) for (int i = 0; i < t.Count; i += 3) (t[i], t[i + 1]) = (t[i + 1], t[i]);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
        mesh.Optimize();
        Directory.CreateDirectory(Dir);
        string path = $"{Dir}/{name}.asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old == null) { AssetDatabase.Refresh(); AssetDatabase.CreateAsset(mesh, path); return mesh; }
        EditorUtility.CopySerialized(mesh, old); old.name = name; old.UploadMeshData(false); EditorUtility.SetDirty(old);
        UnityEngine.Object.DestroyImmediate(mesh);
        return old;
    }

}
