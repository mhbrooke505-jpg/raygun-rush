using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A goal for Sportsball. Each team defends two on its own half; a free ball going into one scores
/// for the other team (also when the defenders put it in themselves).
///  - Box: a framed net on the ground. Scores once the ball's centre is inside Box Center / Box Size
///    (local space, the mouth faces local +Z and the box ends a little behind the goal line).
///  - Ring: a hoop on a backboard. Scores when the ball's centre passes through the ring's plane
///    (local Z = 0) toward the backboard (-Z) less than Ring Radius from the centre.
/// The host checks the ball's path every physics step (Sportsball.cs), so a fast ball can't skip a goal.
/// </summary>
public class SportsballGoal : MonoBehaviour
{
    public enum Shape { Box, Ring }

    public static readonly List<SportsballGoal> All = new List<SportsballGoal>();

    [Tooltip("The team that defends this goal (1 = Red, 2 = Blue). The other team scores in it.")]
    public int team = TeamMember.Red;
    [Tooltip("Points for a goal here.")]
    public int points = 1;
    public Shape shape = Shape.Box;

    [Header("Box")]
    public Vector3 boxCenter = new Vector3(0f, 1.25f, -0.15f);
    public Vector3 boxSize = new Vector3(4f, 2.5f, 1.7f);

    [Header("Ring")]
    [Tooltip("The ball's centre must pass this close to the ring's centre.")]
    public float ringRadius = 1.35f;

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    /// <summary>The team that scores in this goal.</summary>
    public int ScoringTeam { get { return team == TeamMember.Red ? TeamMember.Blue : TeamMember.Red; } }

    /// <summary>True if a ball moving from 'from' to 'to' (world) goes in.</summary>
    public bool Crossed(Vector3 from, Vector3 to)
    {
        Vector3 a = transform.InverseTransformPoint(from);
        Vector3 b = transform.InverseTransformPoint(to);
        if (shape == Shape.Ring)
        {
            // Through the plane from the field side toward the backboard
            if (!(a.z > 0f && b.z <= 0f)) return false;
            float t = a.z / (a.z - b.z);
            Vector3 p = Vector3.Lerp(a, b, t);
            return new Vector2(p.x, p.y).magnitude <= ringRadius;
        }

        // Box: test points along the way (the frame closes every side but the mouth). Only a ball coming
        // in counts: one thrown or dropped by a player standing inside never "went in".
        if (InBox(a)) return false;
        int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a, b) / 0.2f), 1, 64);
        for (int i = 1; i <= steps; i++)
            if (InBox(Vector3.Lerp(a, b, i / (float)steps))) return true;
        return false;
    }

    bool InBox(Vector3 local)
    {
        Vector3 d = local - boxCenter;
        return Mathf.Abs(d.x) <= boxSize.x * 0.5f && Mathf.Abs(d.y) <= boxSize.y * 0.5f && Mathf.Abs(d.z) <= boxSize.z * 0.5f;
    }

    /// <summary>Where the ball goes in (world), for aiming and tests.</summary>
    public Vector3 MouthCenter
    {
        get
        {
            return shape == Shape.Ring ? transform.position
                : transform.TransformPoint(new Vector3(boxCenter.x, boxCenter.y, boxCenter.z + boxSize.z * 0.5f));
        }
    }

    void OnDrawGizmos()
    {
        Gizmos.color = TeamMember.ColorOf(team);
        Gizmos.matrix = transform.localToWorldMatrix;
        if (shape == Shape.Box) Gizmos.DrawWireCube(boxCenter, boxSize);
        else
        {
            const int n = 24;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Gizmos.DrawLine(new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f) * ringRadius,
                                new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f) * ringRadius);
            }
        }
    }
}
