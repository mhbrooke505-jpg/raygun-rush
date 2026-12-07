using UnityEngine;

/// <summary>
/// The playable classes, in menu order. Lives at Resources/ClassRoster so the menu, the session
/// and the network prefab registration all read the same list (the index is what goes over the wire).
/// Built by Raygun Rush > Set Up Prototype Classes.
/// </summary>
[CreateAssetMenu(fileName = "ClassRoster", menuName = "Raygun Rush/Class Roster")]
public class ClassRoster : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public string displayName;
        public GameObject prefab;
        public ClassStats stats;
        [Tooltip("One line shown under the name on the class card.")]
        public string role;
        [Tooltip("A sentence or two about the character, shown on the class card under the role.")]
        [TextArea(2, 4)] public string blurb;
        [Tooltip("One line per item on the class card. \"KEY|Name|detail\" shows the player's key for KEY (a Settings > Controls " +
                 "label: PRIMARY, SECONDARY, MELEE, ABILITY, FIRE, ALT-FIRE...) on a key cap; \"*|text\" is a trait.")]
        [TextArea(2, 8)] public string kit;
        public Color accent = Color.white;
    }

    public Entry[] classes = new Entry[0];

    public const string ResourcePath = "ClassRoster";

    static ClassRoster cached;

    public static ClassRoster Load()
    {
        if (cached == null) cached = Resources.Load<ClassRoster>(ResourcePath);
        return cached;
    }

    public int Count { get { return classes != null ? classes.Length : 0; } }

    public Entry Get(int index)
    {
        if (Count == 0) return null;
        return classes[Mathf.Clamp(index, 0, Count - 1)];
    }

    public int IndexOf(string name)
    {
        for (int i = 0; i < Count; i++)
            if (string.Equals(classes[i].displayName, name, System.StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }
}
