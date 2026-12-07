using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where players appear. The host picks the free point farthest from living enemies
/// (with a little randomness so respawns are not predictable).
/// Team: 0 = anyone may spawn here; 1/2 = only that team (King of the Hill spawn rooms).
/// </summary>
public class SpawnPoint : MonoBehaviour
{
    public static readonly List<SpawnPoint> All = new List<SpawnPoint>();

    [Tooltip("0 = any player. 1 (Red) / 2 (Blue) = only players on that team spawn here.")]
    public int team = 0;

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    /// <summary>Player pivot position + facing. Falls back to the world origin if the scene has none.</summary>
    public static void Pick(out Vector3 position, out Quaternion rotation)
    {
        Pick(out position, out rotation, 0, null);
    }

    /// <summary>
    /// For a player on team (0 = no team). Points of that team come first; with none, any point.
    /// taken: positions already handed out this frame (several players spawning at once), kept clear.
    /// </summary>
    public static void Pick(out Vector3 position, out Quaternion rotation, int forTeam, List<Vector3> taken)
    {
        position = Vector3.up;
        rotation = Quaternion.identity;
        if (All.Count == 0) return;

        bool haveTeamPoints = false;
        if (forTeam != 0)
            for (int i = 0; i < All.Count; i++)
                if (All[i] != null && All[i].team == forTeam) { haveTeamPoints = true; break; }

        SpawnPoint best = null;
        float bestScore = float.MinValue;
        for (int i = 0; i < All.Count; i++)
        {
            SpawnPoint s = All[i];
            if (s == null) continue;
            if (haveTeamPoints ? s.team != forTeam : (s.team != 0 && forTeam != 0 && s.team != forTeam)) continue;

            Vector3 sp = s.transform.position;
            float nearestEnemy = 1000f;
            float crowd = 0f;
            for (int p = 0; p < NetPlayer.All.Count; p++)
            {
                NetPlayer np = NetPlayer.All[p];
                if (np == null || np.IsDead) continue;
                float d = Vector3.Distance(np.transform.position, sp);
                if (d < 1.5f) crowd += 1f;                                   // someone is standing on it
                if (forTeam != 0 && np.Team == forTeam) continue;            // teammates are not a threat
                nearestEnemy = Mathf.Min(nearestEnemy, d);
            }
            if (taken != null)
                for (int t = 0; t < taken.Count; t++)
                    if (Vector3.Distance(taken[t], sp) < 1.5f) crowd += 1f;

            float score = Mathf.Min(nearestEnemy, 60f) + Random.value * 3f - crowd * 100f;
            if (score > bestScore) { bestScore = score; best = s; }
        }
        if (best == null) return;
        position = best.transform.position;
        rotation = Quaternion.Euler(0f, best.transform.eulerAngles.y, 0f);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = team == 0 ? new Color(0.3f, 1f, 0.5f, 0.8f) : TeamMember.ColorOf(team);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 1f, 0.5f);
        Gizmos.DrawLine(transform.position + Vector3.up * 1f, transform.position + Vector3.up * 1f + transform.forward);
    }
}
