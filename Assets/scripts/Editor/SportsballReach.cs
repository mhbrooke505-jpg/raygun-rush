#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How far a throw and a jump get on the Sportsball map (the open scene): throws from your own half at the other
/// team's goals with the ball's real physics, and flights (charges, rocket jumps, long hops) from one end to the other.
/// Used by SportsballMapBuilder's self-test, so a change to the map can't quietly open it up again.
/// Blue attacks Red here (toward -Z); the map is the same turned around.
/// </summary>
internal static class SportsballReach
{
    // A standing throw, one at a run, and one out of a Farmer's charge (the ball keeps 0.6 of the thrower's speed)
    static readonly float[] ThrowSpeeds = { 26f, 33f, 41f };
    static readonly Collider[] inside = new Collider[8];

    internal struct Result
    {
        public int tried, through;
        public List<string> examples;
        public float Share { get { return tried > 0 ? through / (float)tried : 0f; } }
        public override string ToString()
        {
            return through + " of " + tried + " (" + (Share * 100f).ToString("F1") + "%)" +
                (examples != null && examples.Count > 0 ? ", e.g. " + string.Join("; ", examples) : "");
        }
    }

    static void Add(ref Result r, bool through, System.Func<string> what)
    {
        r.tried++;
        if (!through) return;
        r.through++;
        if (r.examples == null) r.examples = new List<string>();
        if (r.examples.Count < 4 || (r.examples.Count < 14 && r.through % 40 == 0)) r.examples.Add(what());
    }

    /// <summary>The floors a player could stand on at x, z (no higher than maxY).</summary>
    static List<float> Floors(float x, float z, float maxY)
    {
        List<float> ys = new List<float>();
        foreach (RaycastHit h in Physics.RaycastAll(new Vector3(x, 60f, z), Vector3.down, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (h.normal.y > 0.7f && h.point.y < maxY && h.point.y > -0.1f &&
                Physics.OverlapCapsuleNonAlloc(h.point + Vector3.up * 0.65f, h.point + Vector3.up * 1.5f, 0.45f, inside, ~0, QueryTriggerInteraction.Ignore) == 0)
                ys.Add(h.point.y);
        return ys;
    }

    /// <summary>
    /// Well-aimed throws at a goal from at least fromZ metres on the thrower's side of the middle (low and high arcs, at
    /// five spots in the goal). Counts those that go straight in, touching nothing on the way.
    /// </summary>
    internal static Result Throws(SportsballGoal goal, float fromZ, float toZ, float halfWidth, float step)
    {
        Result r = new Result();
        Vector3 c = goal.shape == SportsballGoal.Shape.Ring ? goal.transform.position : goal.MouthCenter;
        float spread = goal.shape == SportsballGoal.Shape.Ring ? 0.7f : 0.8f;
        Vector3[] aims = { c, c + Vector3.up * spread, c - Vector3.up * spread, c + Vector3.right * spread, c - Vector3.right * spread };
        for (float z = fromZ; z <= toZ; z += step)
            for (float x = -halfWidth + 1f; x <= halfWidth - 1f; x += step)
                foreach (float floor in Floors(x, z, 14f))
                    foreach (float up in new[] { 1.7f, 3.2f, 9f })           // standing, jumping, flying
                    {
                        Vector3 from = new Vector3(x, floor + up, z);
                        if (up > 2f && Physics.Raycast(new Vector3(x, floor + 1f, z), Vector3.up, up, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        foreach (float speed in ThrowSpeeds)
                            foreach (Vector3 aim in aims)
                                for (int arc = 0; arc < 2; arc++)
                                {
                                    Vector3 v;
                                    if (!Aim(from, aim, speed, arc == 1, out v)) continue;
                                    float pitch = Mathf.Asin(v.y / speed) * Mathf.Rad2Deg;
                                    Add(ref r, GoesIn(goal, from, v), () => "from " + from.ToString("F0") + " at " + speed + " m/s, " + pitch.ToString("F0") + "° up");
                                }
                    }
        return r;
    }

    static bool Aim(Vector3 from, Vector3 to, float speed, bool high, out Vector3 v)
    {
        const float g = 9.81f;
        Vector3 flat = new Vector3(to.x - from.x, 0f, to.z - from.z);
        float d = flat.magnitude, h = to.y - from.y, s2 = speed * speed;
        float root = s2 * s2 - g * (g * d * d + 2f * h * s2);
        v = Vector3.zero;
        if (root < 0f || d < 0.1f) return false;
        float a = Mathf.Atan2(s2 + (high ? 1f : -1f) * Mathf.Sqrt(root), g * d);
        v = flat / d * Mathf.Cos(a) * speed + Vector3.up * Mathf.Sin(a) * speed;
        return true;
    }

    static bool GoesIn(SportsballGoal goal, Vector3 p, Vector3 v)
    {
        for (int i = 0; i < 450; i++)
        {
            Vector3 was = p;
            float impact;
            bool touched = Sportsball.Step(ref p, ref v, 0.02f, 0f, out impact);
            if (goal.Crossed(was, p)) return true;
            if (touched) return false;
        }
        return false;
    }

    /// <summary>
    /// Flights from behind startZ on Blue's side: charges at every useful angle, and jumps, rocket jumps and long hops at
    /// up to a Master's top speed. Counts those that touch down, alive, past -startZ without having landed in between.
    /// </summary>
    internal static Result Flights(float startZ, float endZ, float halfWidth, float step)
    {
        Result r = new Result();
        for (float z = startZ; z <= endZ; z += step)
            for (float x = -halfWidth + 1.5f; x <= halfWidth - 1.5f; x += step)
                foreach (float floor in Floors(x, z, 10f))
                    for (float yaw = -60f; yaw <= 60f; yaw += 10f)
                    {
                        Vector3 from = new Vector3(x, floor + 1.1f, z);
                        Vector3 dir = Quaternion.Euler(0f, 180f + yaw, 0f) * Vector3.forward;
                        foreach (float pitch in new[] { 6f, 10f, 15f, 20f, 26f, 33f, 42f })
                        {
                            Vector3 v = (dir * Mathf.Cos(pitch * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(pitch * Mathf.Deg2Rad)) * 25f;
                            foreach (float held in new[] { 1f, 2f, 3f })
                                Add(ref r, Flies(from, v, held, -startZ), () => "charge " + pitch + "° for " + held + " s from " + from.ToString("F0") + " yaw " + yaw);
                        }
                        foreach (float run in new[] { 13.5f, 25f, 40f })
                            foreach (float up in new[] { 5.4f, 12f, 18f })
                                Add(ref r, Flies(from, dir * run + Vector3.up * up, 0f, -startZ), () => "jump " + run + "+" + up + " m/s from " + from.ToString("F0") + " yaw " + yaw);
                    }
        return r;
    }

    /// <summary>A jump pad's flight until it touches a floor: where that is, and the worst damage from hitting a wall on the way.</summary>
    internal static Vector3 PadLanding(Vector3 p, Vector3 v, out float hurt)
    {
        const float dt = 0.02f, radius = 0.45f;
        hurt = 0f;
        for (float t = 0f; t < 8f; t += dt)
        {
            v.y -= 9.8f * dt;
            RaycastHit h;
            if (Physics.CapsuleCast(p + Vector3.up * 0.5f, p - Vector3.up * 0.5f, radius, v.normalized, out h, v.magnitude * dt + 0.02f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.normal.y > 0.5f && v.y <= 0f) return p;
                float into = Mathf.Max(0f, -Vector3.Dot(v, h.normal));
                hurt = Mathf.Max(hurt, MomentumUtil.ImpactDamage(80f, into));
                v += h.normal * into;
                p += h.normal * 0.02f;
            }
            p += v * dt;
        }
        return p;
    }

    static bool Flies(Vector3 p, Vector3 v, float charge, float pastZ)
    {
        const float dt = 0.04f, radius = 0.45f;
        for (float t = 0f; t < 12f; t += dt)
        {
            if (t >= charge) v.y -= 9.8f * dt;
            float left = dt;
            for (int i = 0; i < 3 && left > 0.0001f; i++)
            {
                float speed = v.magnitude;
                if (speed < 1f) return false;
                RaycastHit h;
                if (!Physics.CapsuleCast(p + Vector3.up * 0.5f, p - Vector3.up * 0.5f, radius, v / speed, out h, speed * left + 0.02f, ~0, QueryTriggerInteraction.Ignore))
                { p += v * left; break; }
                float go = Mathf.Max(0f, h.distance - 0.02f);
                p += v / speed * go;
                left -= go / speed;
                float into = -Vector3.Dot(v, h.normal);
                if (h.normal.y > 0.5f && (t > 0.1f || v.y <= 0f))
                    return p.z < pastZ && MomentumUtil.ImpactDamage(80f, Mathf.Max(0f, into)) < 180f;
                if (h.normal.y <= 0.5f && MomentumUtil.ImpactDamage(80f, into) * (t < charge ? 0.4f : 1f) >= 180f) return false;
                if (t < charge && into > 15f) return false;         // a head-on hit ends the charge
                v += h.normal * Mathf.Max(0f, into);
                p += h.normal * 0.01f;
            }
        }
        return false;
    }
}
#endif
