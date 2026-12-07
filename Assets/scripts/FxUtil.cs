using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Placeholder visuals so every weapon is testable without art (tracers, primitives, transparent materials).</summary>
public static class FxUtil
{
    public static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        if (c == null) c = go.AddComponent<T>();
        return c;
    }

    /// <summary>Lets go of a trail whose object is about to be destroyed: it stops, thins out and removes itself.</summary>
    public static void Release(ParticleSystem trail)
    {
        if (trail == null) return;
        trail.transform.SetParent(null, true);
        trail.transform.localScale = Vector3.one;
        ParticleSystem.MainModule main = trail.main;
        main.stopAction = ParticleSystemStopAction.Destroy;
        trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    public static void Tracer(Vector3 from, Vector3 to, Color color, float life = 0.06f)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return;

        GameObject go = new GameObject("Tracer");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        lr.startWidth = 0.03f;
        lr.endWidth = 0.03f;
        lr.material = new Material(shader);
        lr.startColor = color;
        lr.endColor = color;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        Object.Destroy(go, life);
    }

    public static void MakeTransparent(Material m, Color color)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.color = color;
    }

    public static GameObject Primitive(PrimitiveType type, Vector3 scale, Color color,
        bool transparent = false, bool keepCollider = true)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.transform.localScale = scale;

        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            Material m = r.material;
            m.color = color;
            if (transparent)
            {
                MakeTransparent(m, color);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        if (!keepCollider)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);
        }
        return go;
    }
}
