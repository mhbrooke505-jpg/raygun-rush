using UnityEngine;

/// <summary>
/// What a GasCloud looks like (the cloud itself is an invisible hitbox). The gas grenade's column: after the pop, light
/// purple smoke shoots up from the canister to the top and keeps billowing upward until the gas runs out.
/// The cigarette's ball: pale smoke swells out from where it hit and hangs there.
/// Every puff is placed so it stays inside the hitbox, so the smoke shows exactly where the gas is.
/// Decoration only. The prefab is made by FxBuilder (Raygun Rush > Build Weapon Effects).
/// </summary>
public class GasSmoke : MonoBehaviour
{
    public const string PrefabPath = "Fx/Gas Smoke";
    public const string PopPath = "Fx/Gas Pop";
    public const string BallPrefabPath = "Fx/Cigarette Smoke";
    public const string CigarettePopPath = "Fx/Cigarette Pop";

    public ParticleSystem puffs;
    [Tooltip("The pop comes first: seconds before the smoke starts.")]
    public float delay = 0.07f;
    [Tooltip("Puffs per metre of column.")]
    public float density = 9f;
    [Tooltip("Puffs in a ball of smoke.")]
    public int ballPuffs = 90;
    [Tooltip("Colour of the smoke, and how thick its thickest puffs are (alpha).")]
    public Color tint = new Color(0.76f, 1f, 0.64f, 0.62f);

    /// <summary>The part of a puff's sprite that is actually smoke, from its middle (fraction of its size).</summary>
    public const float Filled = 0.44f;

    bool ball;
    float radius, height, duration, age, owed;
    float front;        // how high the smoke has climbed
    float spread;       // steps evenly through the heights, so the column never has holes

    /// <summary>Smoke filling a cylinder that stands on basePoint. Removes itself when it's done.</summary>
    public static GasSmoke Spawn(Vector3 basePoint, float radius, float height, float duration)
    {
        GameObject prefab = Resources.Load<GameObject>(PrefabPath);
        if (prefab == null) return null;
        GameObject go = Instantiate(prefab, basePoint, Quaternion.identity);
        GasSmoke s = go.GetComponent<GasSmoke>();
        s.radius = radius;
        s.height = height;
        s.duration = duration;
        return s;
    }

    /// <summary>Smoke filling a ball around center. Removes itself when it's done.</summary>
    public static GasSmoke SpawnBall(Vector3 center, float radius, float duration)
    {
        GameObject prefab = Resources.Load<GameObject>(BallPrefabPath);
        if (prefab == null) return null;
        GasSmoke s = Instantiate(prefab, center, Quaternion.identity).GetComponent<GasSmoke>();
        s.ball = true;
        s.radius = radius;
        s.duration = duration;
        return s;
    }

    /// <summary>The canister (or the cigarette) bursting: a flash, bits flying off and a puff.</summary>
    public static void Pop(Vector3 at, float blastRadius, string path = PopPath)
    {
        GameObject prefab = Resources.Load<GameObject>(path);
        if (prefab == null) return;
        Instantiate(prefab, at, Quaternion.identity).transform.localScale = Vector3.one * blastRadius;
    }

    void Update()
    {
        Advance(Time.deltaTime);
        if (age > duration + 0.5f) Destroy(gameObject);
    }

    /// <summary>Emits what is due in the next dt seconds (the particle system itself moves the puffs).</summary>
    public void Advance(float dt)
    {
        age += dt;
        float t = age - delay;
        if (t <= 0f || age > duration - 0.2f || puffs == null) return;
        if (ball) { AdvanceBall(t, dt); return; }

        // The head of the smoke races up, slowing down as it nears the top
        float climb = Mathf.Clamp(height / 18f, 0.3f, 1.5f);
        float k = 1f - Mathf.Clamp01(t / climb);
        float before = front;
        front = height * (1f - k * k);
        for (owed += (front - before) * density; owed >= 1f; owed -= 1f)
            Puff(Random.Range(before, front), dt > 0f ? Mathf.Min(3f, (front - before) / dt * 0.3f) : 0f);

        // Behind it, new puffs replace the ones that thin out, most of them pouring from the canister
        float due = front * density / AverageLife * dt;
        int n = Mathf.FloorToInt(due);
        if (Random.value < due - n) n++;
        for (int i = 0; i < n; i++)
        {
            spread = Mathf.Repeat(spread + 0.618034f, 1f);
            Puff(spread * front - 1f, 0f);      // (they rise about this far before they are at their thickest)
        }
        if (Random.value < 22f * dt) Puff(0f, 2f);
    }

    const float AverageLife = 1.5f, AverageBallLife = 2f;

    void AdvanceBall(float t, float dt)
    {
        // Swells out fast, then new puffs replace the ones that thin out
        float k = 1f - Mathf.Clamp01(t / 0.4f), before = front;
        front = 1f - k * k;
        owed += (front - before) * ballPuffs + front * ballPuffs / AverageBallLife * dt;
        for (; owed >= 1f; owed -= 1f) BallPuff();
    }

    void BallPuff()
    {
        float size = Random.Range(0.5f, 0.8f) * radius, reach = size * Filled, room = radius - reach;
        Vector3 center = transform.position, dir = Random.onUnitSphere;
        float far = Mathf.Pow(Random.Range(0.15f, 1f), 1f / 3f) * room * front;
        // Nothing inside the floor or a wall: it spreads along it instead
        RaycastHit hit;
        if (Blocked(center, dir, far, out hit))
        {
            dir = Vector3.Reflect(dir, hit.normal);
            if (Blocked(center, dir, far, out hit)) far = hit.distance * 0.8f;
        }
        Vector3 at = dir * far;
        float life = Mathf.Min(Random.Range(1.4f, 2.6f), duration + 0.25f - age);
        float top = Mathf.Sqrt(Mathf.Max(0f, room * room - at.x * at.x - at.z * at.z));
        Emit(at, Mathf.Clamp((top - at.y) / life, 0f, Random.Range(0.15f, 0.55f)), life, size);
    }

    static bool Blocked(Vector3 from, Vector3 dir, float far, out RaycastHit hit)
    {
        return Physics.Raycast(from, dir, out hit, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<Health>() == null;
    }

    void Puff(float y, float push)
    {
        float size = Mathf.Min(Random.Range(0.9f, 1.3f) * radius, height * 0.9f);
        float reach = size * Filled;
        float top = height - reach;
        y = Mathf.Clamp(y, reach, Mathf.Max(reach, top));
        float rise = Random.Range(1.6f, 3.4f) + push;
        float life = Mathf.Min(Random.Range(1f, 2f), duration + 0.25f - age);
        if (y + rise * life > top) rise = Mathf.Max(0f, (top - y) / life);   // rolls under the ceiling

        // More of them toward the rim: it gives the column its edge
        float r = Mathf.Sqrt(Random.Range(0.1f, 1f)) * Mathf.Max(0f, radius - reach);
        float a = Random.Range(0f, Mathf.PI * 2f);

        Emit(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), rise, life, size);
    }

    void Emit(Vector3 at, float rise, float life, float size)
    {
        ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
        p.position = at;
        p.velocity = Vector3.up * rise;
        p.startLifetime = life;
        p.startSize = size;
        p.rotation = Random.Range(0f, 360f);
        p.angularVelocity = Random.Range(-35f, 35f);
        float shade = Random.Range(0.86f, 1f);
        p.startColor = new Color(tint.r * shade, tint.g * shade, tint.b * shade, tint.a * Random.Range(0.68f, 1f));
        puffs.Emit(p, 1);
    }
}
