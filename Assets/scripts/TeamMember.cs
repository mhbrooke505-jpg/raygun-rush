using UnityEngine;

/// <summary>Add to players/dummies. Team 0 = no team (everyone else is an enemy).
/// In a team mode (King of the Hill) the host gives each player team 1 (Red) or 2 (Blue).</summary>
public class TeamMember : MonoBehaviour
{
    public int teamId = 0;

    public const int Red = 1;
    public const int Blue = 2;

    public static bool AreAllies(GameObject a, GameObject b)
    {
        if (a == null || b == null) return false;
        TeamMember ta = a.GetComponentInParent<TeamMember>();
        TeamMember tb = b.GetComponentInParent<TeamMember>();
        return ta != null && tb != null && ta.teamId != 0 && ta.teamId == tb.teamId;
    }

    /// <summary>Team id of a player/object (0 = none).</summary>
    public static int TeamOf(GameObject go)
    {
        TeamMember t = go != null ? go.GetComponentInParent<TeamMember>() : null;
        return t != null ? t.teamId : 0;
    }

    /// <summary>Display colour for a team (matches the control point's defaults).</summary>
    public static Color ColorOf(int team)
    {
        switch (team)
        {
            case Red: return new Color(0.86f, 0.17f, 0.12f);
            case Blue: return new Color(0.20f, 0.45f, 0.95f);
            default: return new Color(0.75f, 0.72f, 0.65f);
        }
    }

    /// <summary>Brighter version of the team colour for text on dark backgrounds.</summary>
    public static Color TextColorOf(int team)
    {
        switch (team)
        {
            case Red: return new Color(1f, 0.42f, 0.36f);
            case Blue: return new Color(0.45f, 0.68f, 1f);
            default: return new Color(0.95f, 0.90f, 0.80f);
        }
    }

    public static string NameOf(int team)
    {
        switch (team)
        {
            case Red: return "Red";
            case Blue: return "Blue";
            default: return "";
        }
    }
}
