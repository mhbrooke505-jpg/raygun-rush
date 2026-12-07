#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The tall things on the Sportsball field (used by SportsballArt), in the style of the city around it. They break up the
/// long way between the goals: you run under or around them, but a jump or a throw from one end doesn't clear them.
///   rocket gate: between the hill and each spawn, two rockets holding up a sunburst panel with fins out to the sides;
///   press box: over each catwalk at halfway, closing the side lanes the gates leave open;
///   rocket monument and beacon: in front of each low goal, and across from it;
///   awning: over each hoop, against throws dropping in from far above.
/// Positions are Red's; Blue's are the same turned 180° about the centre. SportsballReach measures the result.
/// </summary>
internal static class SportsballLandmarks
{
    const float GateZ = -20f;
    const float PressFrom = 10.5f, PressHalf = 3.2f, PressFloor = 8.2f;

    // Slots every mesh here uses
    const int Ivory = 0, Gold = 1, Accent = 2, Light = 3, Navy = 4, Windows = 5, Neon = 6;

    static float turn;             // 0 for Red's, 180 for Blue's
    static Material accent, neon;
    static string team;
    static Transform root;

    // ================================================================== cover
    /// <summary>Crates and walls on the open ground (KothMapBuilder calls this for each half).</summary>
    internal static void Cover(string name, float s)
    {
        Crate(name + " Cover Wall", 0f, -30f, 8f, 3f, 1f, s);
        Crate(name + " Crate A", -7f, -39f, 2f, 2f, 2f, s);
        Crate(name + " Crate B", 10f, -28f, 2f, 2f, 2f, s);
        Crate(name + " Crate C", -4f, -14.5f, 1.5f, 1.5f, 1.5f, s);
        Crate(name + " Crate D", -3f, -15.7f, 1f, 1f, 1f, s);
        Crate(name + " Flank Wall", -15.5f, -10f, 1f, 1.2f, 6f, s);
        Crate(name + " Side Wall", 19.5f, -28f, 5f, 2.4f, 1f, s);
        Crate(name + " Low Wall", 7f, -42f, 5f, 1.2f, 1f, s);
    }

    static void Crate(string name, float x, float z, float w, float h, float d, float s)
    {
        KothMapBuilder.Block(name, KothMapBuilder.P(x, h * 0.5f, z, s), new Vector3(w, h, d), KothMapBuilder.coverMat);
    }

    // ================================================================== the landmarks
    internal static void Build()
    {
        Transform all = new GameObject("Landmarks").transform;
        all.SetParent(KothMapBuilder.geoRoot, false);
        for (int side = 0; side < 2; side++)
        {
            bool red = side == 0;
            turn = red ? 0f : 180f;
            team = red ? "Red" : "Blue";
            accent = red ? SportsballCity.crimson : SportsballCity.Metal("Sportsball Cobalt", new Color(0.13f, 0.27f, 0.62f), 0.1f, 0.5f);
            neon = red ? SportsballArt.neonRed : SportsballArt.neonBlue;
            root = new GameObject(team + " Landmarks").transform;
            root.SetParent(all, false);
            root.rotation = Quaternion.Euler(0f, turn, 0f);
            Gate();
            PressBox();
            Monument(new Vector3(-13.5f, 0f, -36f));
            Tank(new Vector3(-22.5f, 0f, -30f));
            Beacon(new Vector3(15f, 0f, -38f));
            Awning();
        }
    }

    /// <summary>Draws a mesh made in Red's coordinates.</summary>
    static void Draw(string name, MeshKit k)
    {
        Material[] all = { SportsballCity.ivory, SportsballCity.gold, accent, SportsballCity.lampGlow, SportsballArt.navy, SportsballCity.winIvory, neon };
        Mesh m = k.Done(team + " " + name, true);
        Material[] mats = new Material[m.subMeshCount];
        System.Array.Copy(all, mats, mats.Length);
        GameObject go = new GameObject(m.name);
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats;
        r.shadowCastingMode = ShadowCastingMode.On;
        UnityEditor.GameObjectUtility.SetStaticEditorFlags(go, UnityEditor.StaticEditorFlags.BatchingStatic |
            UnityEditor.StaticEditorFlags.OccluderStatic | UnityEditor.StaticEditorFlags.OccludeeStatic);
    }

    /// <summary>Solid to players, shots and the ball. Convex: the ball needs that to be pushed out of it.</summary>
    static void Hull(string name, System.Action<MeshKit> shape)
    {
        MeshKit k = new MeshKit();
        shape(k);
        Mesh m = k.Done(team + " " + name + " Collision");
        GameObject go = new GameObject(m.name);
        go.transform.SetParent(root, false);
        MeshCollider c = go.AddComponent<MeshCollider>();
        c.convex = true;
        c.sharedMesh = m;
    }

    // ------------------------------------------------------------------ gate
    static void Gate()
    {
        MeshKit k = new MeshKit();
        Vector3 at = new Vector3(0f, 0f, GateZ);

        // The panel between the rockets: shoulders and a crest, so nothing comes to rest on top
        Vector2[] panel = MeshKit.Pts(-7.6f, 6.6f, 7.6f, 6.6f, 7.6f, 15.5f, 4.5f, 18.6f, -4.5f, 18.6f, -7.6f, 15.5f);
        Vector2[] crest = MeshKit.Pts(-4.5f, 18.6f, 4.5f, 18.6f, 1.2f, 22f, -1.2f, 22f);
        Slab(k, Ivory, panel, at, 1.5f);
        Slab(k, Accent, crest, at, 1.3f);
        Hull("Gate Panel", h => Slab(h, 0, panel, at, 1.5f));
        Hull("Gate Crest", h => Slab(h, 0, crest, at, 1.3f));
        k.Slot(Gold).Ball(at + Vector3.up * 22.9f, 1.15f, 1f, 20);
        k.Slot(Gold).Lathe(at, MeshKit.Pts(0.16f, 23.9f, 0.05f, 27.5f), 8);
        k.Slot(Light).Ball(at + Vector3.up * 27.6f, 0.3f, 1f, 12);
        Hull("Gate Ball", h => h.Ball(at + Vector3.up * 22.9f, 1.15f, 1f, 12));

        foreach (float f in new[] { -1f, 1f })
        {
            Vector3 face = at + Vector3.forward * (0.75f * f);
            Outline(k, Gold, panel, face, 0.16f);
            Outline(k, Gold, crest, at + Vector3.forward * (0.65f * f), 0.12f);
            // A sunburst in a neon ring
            Disc(k, Navy, face + new Vector3(0f, 12.3f, 0.05f * f), 4.5f, f);
            Burst(k, Gold, face + new Vector3(0f, 12.3f, 0.09f * f), 16, 4.1f, 2.3f, f);
            Disc(k, Accent, face + new Vector3(0f, 12.3f, 0.13f * f), 1.75f, f);
            Burst(k, Light, face + new Vector3(0f, 12.3f, 0.17f * f), 8, 1.5f, 0.5f, f);
            Hoop(k, Gold, face + new Vector3(0f, 12.3f, 0.06f * f), 4.6f, 0.17f);
            Hoop(k, Neon, face + new Vector3(0f, 12.3f, 0.16f * f), 4.95f, 0.08f);
            // Ribs at the sides, a lit band along the bottom
            foreach (float x in new[] { -6.4f, -5.75f, 5.75f, 6.4f })
                k.Slot(Accent).Box(face + new Vector3(x, 11.4f, 0.08f * f), new Vector3(0.3f, 7.4f, 0.22f), 0.04f);
            k.Slot(Navy).Box(face + new Vector3(0f, 7.15f, 0.04f * f), new Vector3(15f, 0.85f, 0.14f));
            k.Slot(Neon).Tube(new[] { face + new Vector3(-7f, 7.15f, 0.2f * f), face + new Vector3(7f, 7.15f, 0.2f * f) }, 0.07f, 8);
        }

        foreach (float x in new[] { -1f, 1f })
        {
            string n = x < 0f ? " L" : " R";
            Vector3 rocket = at + Vector3.right * (9.2f * x);
            Rocket(k, "Gate Rocket" + n, rocket, 1f, 1f);

            // Fins sweeping out to a pylon
            Vector2[] wing = MeshKit.Pts(9.2f * x, 7f, 17.9f * x, 7f, 17.9f * x, 10.4f, 14.6f * x, 13.4f, 9.2f * x, 15.8f);
            Slab(k, Accent, wing, at, 1.1f);
            Hull("Gate Wing" + n, h => Slab(h, 0, wing, at, 1.1f));
            foreach (float f in new[] { -0.55f, 0.55f })
            {
                Outline(k, Gold, wing, at + Vector3.forward * f, 0.12f);
                for (int i = 0; i < 3; i++)
                    k.Slot(Ivory).Box(at + new Vector3((12.6f + i * 1.7f) * x, 9.4f, f * 1.08f), new Vector3(0.5f, 3.4f - i * 0.5f, 0.12f), 0.03f);
            }
            Vector3 foot = at + Vector3.right * (17.9f * x);
            Vector2[] pylon = MeshKit.Pts(1.5f, 0f, 1.5f, 0.5f, 1f, 1.3f, 0.75f, 3f, 0.7f, 10f, 1.15f, 11.2f, 0.8f, 11.9f);
            k.Slot(Ivory).Lathe(foot, pylon, 20);
            k.Slot(Gold).Lathe(foot, MeshKit.Pts(0.75f, 5f, 0.95f, 5.15f, 0.95f, 5.45f, 0.75f, 5.6f), 20);
            k.Slot(Light).Ball(foot + Vector3.up * 12.5f, 0.95f, 1f, 18);
            Hull("Gate Pylon" + n, h => h.Lathe(foot, MeshKit.Pts(1f, 0f, 0.8f, 3f, 0.8f, 11.5f, 0.95f, 12.5f, 0f, 13.4f), 10));
        }
        Draw("Rocket Gate", k);
    }

    /// <summary>A finned rocket standing on a drum: 26 m tall at size 1.</summary>
    static void Rocket(MeshKit k, string name, Vector3 at, float size, float stout)
    {
        System.Func<float[], Vector2[]> Pts = xy =>
        {
            Vector2[] p = MeshKit.Pts(xy);
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(p[i].x * size * stout, p[i].y * size);
            return p;
        };
        k.Slot(Navy).Lathe(at, Pts(new[] { 2.7f, 0f, 2.7f, 0.5f, 2.2f, 0.9f, 1.6f, 1f }), 28);
        k.Slot(Gold).Lathe(at, Pts(new[] { 1.5f, 0.9f, 1.9f, 1.4f, 1.75f, 1.9f }), 28);
        k.Slot(Ivory).Lathe(at, Pts(new[] { 1.75f, 1.9f, 2.1f, 5f, 2.35f, 9f, 2.32f, 13f, 2.15f, 16.5f }), 32);
        k.Slot(Gold).Lathe(at, Pts(new[] { 2.15f, 16.4f, 2.4f, 16.6f, 2.4f, 17.1f, 2.15f, 17.3f }), 32);
        k.Slot(Gold).Lathe(at, Pts(new[] { 2.3f, 8.6f, 2.48f, 8.75f, 2.48f, 9.1f, 2.3f, 9.25f }), 32);
        k.Slot(Accent).Lathe(at, Pts(new[] { 2.2f, 17.3f, 1.95f, 19.5f, 1.45f, 22f, 0.75f, 24.4f, 0.12f, 26f }), 32);
        k.Slot(Gold).Lathe(at, Pts(new[] { 0.14f, 25.8f, 0.03f, 28.5f }), 8);
        k.Slot(Light).Ball(at + Vector3.up * 28.5f * size, 0.26f * size, 1f, 10);
        // Portholes up both faces
        foreach (float f in new[] { -1f, 1f })
            foreach (float y in new[] { 11.2f, 14f })
            {
                Vector3 c = at + new Vector3(0f, y * size, (y < 12f ? 2.36f : 2.3f) * size * stout * f);
                Hoop(k, Gold, c, 0.62f * size, 0.14f * size);
                Disc(k, Light, c + Vector3.forward * 0.06f * f, 0.6f * size, f);
            }
        Hull(name, h => h.Lathe(at, Pts(new[] { 1.9f, 0f, 1.9f, 2f, 2.35f, 9f, 2.3f, 14f, 2.2f, 17.3f, 1.45f, 22f, 0.1f, 26f }), 14));
        Hull(name + " Drum", h => h.Lathe(at, Pts(new[] { 2.7f, 0f, 2.7f, 0.5f, 1.9f, 0.95f }), 14));
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f + 45f;
            Vector2[] inner = Pts(new[] { 1.6f, 1.6f, 2f, 5f, 2.2f, 8.2f }), outer = Pts(new[] { 3.7f, 0.1f, 3.4f, 4.2f, 2.35f, 8.8f });
            k.Slot(Accent).Fin(at, inner, outer, 0.35f * size, a);
            Hull(name + " Fin " + (i + 1), h => h.Fin(at, inner, outer, 0.35f * size, a));
        }
    }

    // ------------------------------------------------------------------ press box
    /// <summary>A streamlined cabin standing out from the side wall, over the catwalk and the balcony's pad.</summary>
    static void PressBox()
    {
        MeshKit k = new MeshKit();
        float wall = SportsballMapBuilder.SideWall + 0.9f, nose = PressFrom + PressHalf;
        // The plan: straight sides from the wall, then half a circle. (x, share of the width)
        List<Vector2> plan = new List<Vector2> { new Vector2(wall, 1f) };
        for (int i = 0; i <= 10; i++)
        {
            float a = i * 9f * Mathf.Deg2Rad;
            plan.Add(new Vector2(nose - Mathf.Sin(a) * PressHalf, Mathf.Cos(a)));
        }
        // The section from the keel up to the ridge: (half width, height)
        Loft(k, Navy, plan, 0f, PressFloor, 2.4f, PressFloor);
        Loft(k, Gold, plan, 2.4f, PressFloor, PressHalf, 9f);
        Loft(k, Ivory, plan, PressHalf, 9f, PressHalf, 9.8f);
        Loft(k, Windows, plan, PressHalf, 9.8f, PressHalf, 13.8f);
        Loft(k, Ivory, plan, PressHalf, 13.8f, PressHalf, 14.6f);
        Loft(k, Accent, plan, PressHalf, 14.6f, 2.7f, 16.1f);
        Loft(k, Accent, plan, 2.7f, 16.1f, 1.5f, 17.2f);
        Loft(k, Accent, plan, 1.5f, 17.2f, 0f, 17.7f);
        foreach (float y in new[] { 9.6f, 13.85f, 14.5f }) Belt(k, Gold, plan, y, 0.16f);
        Belt(k, Neon, plan, 14.18f, 0.07f);
        Hull("Press Box", h =>
        {
            Loft(h, 0, plan, 0f, PressFloor, 2.4f, PressFloor, 2);
            Loft(h, 0, plan, 2.4f, PressFloor, PressHalf, 9f, 2);
            Loft(h, 0, plan, PressHalf, 9f, PressHalf, 14.6f, 2);
            Loft(h, 0, plan, PressHalf, 14.6f, 2.7f, 16.1f, 2);
            Loft(h, 0, plan, 2.7f, 16.1f, 0f, 17.7f, 2);
        });

        // A tall tail along the roof with a mast, and the two posts under the nose
        Vector2[] fin = MeshKit.Pts(14.5f, 17f, 32.6f, 17f, 32.6f, 25f, 29.5f, 24.6f, 21.5f, 21f);
        Slab(k, Accent, fin, Vector3.zero, 0.7f);
        foreach (float f in new[] { -0.35f, 0.35f }) Outline(k, Gold, fin, Vector3.forward * f, 0.1f);
        Hull("Press Box Fin", h => Slab(h, 0, fin, Vector3.zero, 0.7f));
        Vector3 mast = new Vector3(30f, 0f, 0f);
        k.Slot(Gold).Lathe(mast, MeshKit.Pts(0.2f, 24.2f, 0.05f, 30.5f), 8);
        for (int i = 0; i < 3; i++) k.Slot(Gold).Ball(mast + Vector3.up * (25.8f + i * 1.2f), 0.75f - i * 0.18f, 0.3f, 14);
        k.Slot(Light).Ball(mast + Vector3.up * 30.5f, 0.28f, 1f, 10);
        foreach (float z in new[] { -2.4f, 2.4f })
        {
            Vector3 foot = new Vector3(13.2f, 0f, z);
            k.Slot(Ivory).Lathe(foot, MeshKit.Pts(0.75f, 0f, 0.75f, 0.3f, 0.45f, 0.8f, 0.38f, 4f, 0.45f, 7.4f, 0.8f, 8.6f), 16);
            foreach (float y in new[] { 2.4f, 2.9f, 3.4f })
                k.Slot(Gold).Lathe(foot, MeshKit.Pts(0.4f, y, 0.52f, y + 0.07f, 0.52f, y + 0.17f, 0.4f, y + 0.24f), 16);
            Hull("Press Box Post " + (z < 0f ? "A" : "B"), h => h.Lathe(foot, MeshKit.Pts(0.5f, 0f, 0.5f, 8.8f, 0f, 8.8f), 10));
        }
        // The name of the game toward both teams
        foreach (float f in new[] { -1f, 1f })
        {
            Vector3 c = new Vector3(22.5f, 11.8f, (PressHalf + 0.08f) * f);
            k.Slot(Navy).Box(c, new Vector3(13.4f, 2.5f, 0.16f));
            foreach (float y in new[] { -1.3f, 1.3f }) k.Slot(Gold).Box(c + Vector3.up * y, new Vector3(13.7f, 0.16f, 0.26f));
            foreach (float x in new[] { -6.8f, 6.8f }) k.Slot(Gold).Box(c + Vector3.right * x, new Vector3(0.16f, 2.7f, 0.26f));
            Vector3 world = root.rotation * (c + Vector3.forward * (0.12f * f));
            Transform keep = KothMapBuilder.geoRoot;
            KothMapBuilder.geoRoot = root;
            SportsballArt.Text(team + " Press Box Sign " + (f < 0f ? "A" : "B"), "SPORTSBALL", 17f, world, turn + (f < 0f ? 0f : 180f), Retro.Mustard);
            KothMapBuilder.geoRoot = keep;
        }
        Draw("Press Box", k);
    }

    /// <summary>One strip of the cabin's skin, on both sides and around the nose: from (half width, height) to (half width, height).</summary>
    static void Loft(MeshKit k, int slot, List<Vector2> plan, float w0, float y0, float w1, float y1, int every = 1)
    {
        k.Slot(slot);
        float run = 0f;
        for (int i = 0; i < plan.Count - 1; i += i == 0 ? 1 : every)
        {
            int next = Mathf.Min(plan.Count - 1, i + (i == 0 ? 1 : every));
            Vector2 p = plan[i], q = plan[next];
            float len = new Vector2(p.x - q.x, (p.y - q.y) * PressHalf).magnitude;
            foreach (float f in new[] { -1f, 1f })
            {
                Vector3 a = Skin(p, w0, y0, f), b = Skin(q, w0, y0, f), c = Skin(q, w1, y1, f), d = Skin(p, w1, y1, f);
                // Smooth around the nose
                System.Func<Vector2, Vector3> normal = v => (new Vector3(-Mathf.Sqrt(Mathf.Max(0f, 1f - v.y * v.y)), 0f, v.y * f) * (y1 - y0) +
                    Vector3.up * (w0 - w1)).normalized;
                Vector3 np = normal(p), nq = normal(q);
                // The window texture is 16 m across and up; its floors are 2 m high
                System.Func<Vector3, float, Vector2> uv = (v, r) => slot == Windows ? new Vector2(r / 16f, (v.y - y0) / 16f) : new Vector2(r, v.y);
                k.Quad(a, b, c, d, np, nq, nq, np, uv(a, run), uv(b, run + len), uv(c, run + len), uv(d, run));
            }
            run += len;
        }
    }

    /// <summary>A point on the cabin: plan position, half width, height, side. The roof comes down to the nose.</summary>
    static Vector3 Skin(Vector2 plan, float w, float y, float f)
    {
        const float eaves = 14.6f;
        return new Vector3(plan.x, y > eaves ? eaves + (y - eaves) * Mathf.Sqrt(Mathf.Max(0f, plan.y)) : y, w * plan.y * f);
    }

    /// <summary>A round moulding along the cabin's side at a height, around the nose and back.</summary>
    static void Belt(MeshKit k, int slot, List<Vector2> plan, float y, float radius)
    {
        List<Vector3> path = new List<Vector3>();
        for (int i = 0; i < plan.Count; i++) path.Add(new Vector3(plan[i].x, y, plan[i].y * PressHalf));
        for (int i = plan.Count - 2; i >= 0; i--) path.Add(new Vector3(plan[i].x, y, -plan[i].y * PressHalf));
        k.Slot(slot).Tube(path.ToArray(), radius, 8);
    }

    // ------------------------------------------------------------------ monument, beacon, awning
    /// <summary>A stout rocket on a plinth, between the middle of the field and the low goal.</summary>
    static void Monument(Vector3 at)
    {
        MeshKit k = new MeshKit();
        Vector2[] plinth = MeshKit.Pts(3.5f, 0f, 3.5f, 0.6f, 3.2f, 0.6f, 3.2f, 1.1f, 0f, 1.1f);
        k.Slot(Navy).Lathe(at, MeshKit.Pts(3.5f, 0f, 3.5f, 0.6f, 3.2f, 0.6f), 36);
        k.Slot(Ivory).Lathe(at, MeshKit.Pts(3.2f, 0.6f, 3.2f, 1.1f), 36);
        k.Slot(Gold).Lathe(at, MeshKit.Pts(3.24f, 1f, 3.24f, 1.12f, 0f, 1.12f), 36);
        Hull("Monument Plinth", h => h.Lathe(at, MeshKit.Pts(3.5f, 0f, 3.5f, 0.6f, 3.2f, 1.1f, 0f, 1.1f), 16));
        Rocket(k, "Monument", at + Vector3.up * 1.1f, 0.5f, 1.75f);
        Draw("Rocket Monument", k);
    }

    /// <summary>A fuel tank on legs, in the lane beside the low goal. You can run under it.</summary>
    static void Tank(Vector3 at)
    {
        MeshKit k = new MeshKit();
        Vector3 c = at + Vector3.up * 5.2f;
        k.Slot(Ivory).Ball(c, 2.6f, 1f, 32);
        k.Slot(Gold).Lathe(c, MeshKit.Pts(2.58f, -0.3f, 2.75f, -0.2f, 2.75f, 0.2f, 2.58f, 0.3f), 36);
        k.Slot(Accent).Lathe(c, MeshKit.Pts(2.42f, 1.05f, 2.2f, 1.5f, 1.7f, 2.05f, 1f, 2.46f, 0f, 2.68f), 32);
        k.Slot(Gold).Lathe(c, MeshKit.Pts(0.3f, 2.5f, 0.3f, 3f, 0.55f, 3.1f, 0.55f, 3.3f, 0f, 3.4f), 14);
        Hull("Tank", h => h.Ball(c, 2.6f, 1f, 14));
        k.Slot(Ivory).Lathe(at, MeshKit.Pts(1.5f, 0f, 1.5f, 0.35f, 0.95f, 0.8f, 0.7f, 1.6f, 0.8f, 2.4f, 1.5f, 3.3f), 24);
        Hull("Tank Stem", h => h.Lathe(at, MeshKit.Pts(1.3f, 0f, 0.95f, 0.8f, 0.8f, 2.4f, 1.3f, 3.2f), 12));
        for (int i = 0; i < 3; i++)
        {
            float a = i * 120f + 30f;
            Vector2[] inner = MeshKit.Pts(0.8f, 0.4f, 0.8f, 2.2f, 1.9f, 3.6f), outer = MeshKit.Pts(2.6f, 0f, 2.1f, 2.6f, 2.5f, 4.4f);
            k.Slot(Accent).Fin(at, inner, outer, 0.3f, a);
            Hull("Tank Fin " + (i + 1), h => h.Fin(at, inner, outer, 0.3f, a));
        }
        Draw("Fuel Tank", k);
    }

    /// <summary>Saucers on a spindle with a glowing globe on top.</summary>
    static void Beacon(Vector3 at)
    {
        MeshKit k = new MeshKit();
        k.Slot(Navy).Lathe(at, MeshKit.Pts(2f, 0f, 2f, 0.5f, 1.5f, 0.8f), 28);
        k.Slot(Ivory).Lathe(at, MeshKit.Pts(1.5f, 0.8f, 1.05f, 2.5f, 0.9f, 5f, 0.9f, 12.5f, 1.3f, 13.6f), 24);
        Hull("Beacon", h => h.Lathe(at, MeshKit.Pts(1.7f, 0f, 1.5f, 0.8f, 1.05f, 2.5f, 1f, 13.6f), 12));
        float[] ys = { 6.2f, 8.8f, 11.2f }, rs = { 3.3f, 2.7f, 2.1f };
        for (int i = 0; i < 3; i++)
        {
            float y = ys[i], r = rs[i];
            k.Slot(Ivory).Lathe(at, MeshKit.Pts(0.9f, y - 0.8f, r * 0.85f, y - 0.25f, r, y), 36);
            k.Slot(Gold).Lathe(at, MeshKit.Pts(r, y, r + 0.12f, y + 0.1f, r, y + 0.2f), 36);
            k.Slot(Accent).Lathe(at, MeshKit.Pts(r, y + 0.2f, r * 0.6f, y + 0.65f, 0.9f, y + 0.95f), 36);
            Hull("Beacon Saucer " + (i + 1), h => h.Lathe(at, MeshKit.Pts(0.9f, y - 0.8f, r, y, r, y + 0.2f, 0.9f, y + 0.95f), 14));
        }
        k.Slot(Light).Ball(at + Vector3.up * 14.7f, 1.6f, 1f, 24);
        k.Slot(Gold).Lathe(at, MeshKit.Pts(1.62f, 14.5f, 1.95f, 14.6f, 1.95f, 14.8f, 1.62f, 14.9f), 32);
        k.Slot(Gold).Lathe(at, MeshKit.Pts(0.14f, 16.2f, 0.04f, 18.6f), 8);
        Hull("Beacon Globe", h => h.Ball(at + Vector3.up * 14.7f, 1.6f, 1f, 12));
        Draw("Beacon", k);
    }

    /// <summary>A shell over the hoop. Throws from the field come in under it.</summary>
    static void Awning()
    {
        MeshKit k = new MeshKit();
        Vector3 at = new Vector3(0f, 0f, -SportsballMapBuilder.EndWall);
        const float y = 15f, r = 4f;
        k.Slot(Accent).Lathe(at, MeshKit.Pts(r, y + 0.2f, r * 0.8f, y + 0.6f, r * 0.45f, y + 0.95f, 0f, y + 1.1f), 36, 1f, 1f, 0.04f, 0f, 180f);
        k.Slot(Ivory).Lathe(at, MeshKit.Pts(0f, y, r, y), 36, 1f, 1f, 0f, 0f, 180f);
        k.Slot(Gold).Lathe(at, MeshKit.Pts(r, y, r + 0.12f, y + 0.05f, r + 0.12f, y + 0.2f, r, y + 0.25f), 36, 1f, 1f, 0f, 0f, 180f);
        Hull("Awning", h =>
        {
            h.Lathe(at, MeshKit.Pts(0f, y, r, y, r, y + 0.2f, r * 0.45f, y + 0.95f, 0f, y + 1.1f), 12, 1f, 1f, 0f, 0f, 180f);
        });
        // The sign stands on its front edge
        Vector3 sign = at + new Vector3(0f, y + 1.35f, r - 0.5f);
        k.Slot(Navy).Box(sign, new Vector3(5.2f, 1.9f, 0.2f));
        foreach (float e in new[] { -0.97f, 0.97f }) k.Slot(Gold).Box(sign + Vector3.up * e, new Vector3(5.5f, 0.15f, 0.32f));
        foreach (float e in new[] { -2.65f, 2.65f }) k.Slot(Gold).Box(sign + Vector3.right * e, new Vector3(0.15f, 2.05f, 0.32f));
        Hull("Awning Sign", h => h.Box(sign, new Vector3(5.4f, 2.1f, 0.3f)));
        Transform keep = KothMapBuilder.geoRoot;
        KothMapBuilder.geoRoot = root;
        SportsballArt.Text(team + " Hoop Label", "3 PTS", 15f, root.rotation * (sign + Vector3.forward * 0.13f), turn + 180f, Retro.Mustard);
        KothMapBuilder.geoRoot = keep;
        Draw("Hoop Awning", k);
    }

    // ================================================================== shapes
    /// <summary>A convex outline (x, y) given thickness along Z.</summary>
    static void Slab(MeshKit k, int slot, Vector2[] shape, Vector3 at, float thick)
    {
        k.Slot(slot);
        Vector3 half = Vector3.forward * (thick * 0.5f);
        Vector2 mid = Vector2.zero;
        foreach (Vector2 p in shape) mid += p / shape.Length;
        System.Func<Vector2, Vector3> v = p => at + new Vector3(p.x, p.y, 0f);
        for (int i = 0; i < shape.Length; i++)
        {
            Vector2 a = shape[i], b = shape[(i + 1) % shape.Length], out_ = new Vector2(b.y - a.y, a.x - b.x).normalized;
            if (Vector2.Dot(out_, (a + b) * 0.5f - mid) < 0f) out_ = -out_;
            k.Face(v(a) - half, v(b) - half, v(b) + half, v(a) + half, out_);
            if (i == 0 || i == shape.Length - 1) continue;
            k.Face(v(shape[0]) + half, v(a) + half, v(b) + half, v(b) + half, Vector3.forward);
            k.Face(v(shape[0]) - half, v(a) - half, v(b) - half, v(b) - half, Vector3.back);
        }
    }

    static void Outline(MeshKit k, int slot, Vector2[] shape, Vector3 at, float radius)
    {
        k.Slot(slot);
        for (int i = 0; i < shape.Length; i++)
        {
            Vector2 a = shape[i], b = shape[(i + 1) % shape.Length];
            k.Tube(new[] { at + (Vector3)a, at + (Vector3)b }, radius, 8);
            k.Ball(at + (Vector3)a, radius, 1f, 8);
        }
    }

    /// <summary>A flat disc facing +Z (f 1) or -Z (f -1).</summary>
    static void Disc(MeshKit k, int slot, Vector3 c, float radius, float f)
    {
        k.Slot(slot);
        Vector3 n = Vector3.forward * f;
        for (int i = 0; i < 40; i++) k.Face(c, c + Around(radius, i * 9f), c + Around(radius, i * 9f + 9f), c + Around(radius, i * 9f + 9f), n);
    }

    static void Burst(MeshKit k, int slot, Vector3 c, int points, float outer, float inner, float f)
    {
        k.Slot(slot);
        Vector3 n = Vector3.forward * f;
        float step = 360f / points;
        for (int i = 0; i < points; i++)
            k.Face(c, c + Around(inner, 90f + (i - 0.5f) * step), c + Around(outer, 90f + i * step), c + Around(inner, 90f + (i + 0.5f) * step), n);
    }

    /// <summary>An upright ring facing along Z.</summary>
    static void Hoop(MeshKit k, int slot, Vector3 c, float radius, float tube)
    {
        Vector3[] path = new Vector3[40];
        for (int i = 0; i < path.Length; i++) path[i] = c + Around(radius, i * 9f);
        k.Slot(slot).Tube(path, tube, 8, true);
    }

    static Vector3 Around(float radius, float degrees)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
    }
}
#endif
