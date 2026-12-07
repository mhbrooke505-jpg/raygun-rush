#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Editor helpers: Raygun Rush menu -> class stat presets and a test dummy.</summary>
public static class RaygunRushMenu
{
    [MenuItem("Raygun Rush/Create Class Stats Presets")]
    private static void CreatePresets()
    {
        string dir = "Assets/ClassStats";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets", "ClassStats");

        //   name      HP   speed  mass                           bhop  impact explosion gas
        Make(dir, "Farmer",  180f, 1.30f, GameConstants.MassMedium,    0f,    1f, 1f, 1f);
        Make(dir, "Master",  115f, 1.35f, GameConstants.MassVeryLight, 0.08f, 0.7f, 1f, 1f);
        Make(dir, "Flapper", 175f, 1.00f, GameConstants.MassMedium,    0f,    1f, 1f, 1f);
        Make(dir, "Ranger",  200f, 0.90f, GameConstants.MassMedium,    0f,    1f, 1f, 1f);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Raygun Rush: class stat presets are in " + dir);
    }

    private static void Make(string dir, string name, float hp, float speed, float mass,
        float bhop, float impact, float explosion, float gas)
    {
        string path = dir + "/" + name + ".asset";
        if (AssetDatabase.LoadAssetAtPath<ClassStats>(path) != null) return; // never overwrite tuned assets

        ClassStats s = ScriptableObject.CreateInstance<ClassStats>();
        s.className = name;
        s.maxHealth = hp;
        s.speedMultiplier = speed;
        s.mass = mass;
        s.bhopGainPerHop = bhop;
        s.impactDamageMultiplier = impact;
        s.explosionDamageMultiplier = explosion;
        s.gasDamageMultiplier = gas;
        AssetDatabase.CreateAsset(s, path);
    }

    [MenuItem("Raygun Rush/Create Test Dummy")]
    private static void CreateDummy()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = "Test Dummy";
        go.transform.position = new Vector3(0f, 1f, 5f);

        Health h = go.AddComponent<Health>();
        h.maxHealth = 300f;
        h.respawnDelay = 2f;

        TeamMember t = go.AddComponent<TeamMember>();
        t.teamId = 2;

        Undo.RegisterCreatedObjectUndo(go, "Create Test Dummy");
        Selection.activeGameObject = go;
    }
}
#endif
