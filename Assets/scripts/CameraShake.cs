using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Trauma-based screen shake for the local player's camera. The offset (a small jolt and a roll) is
/// added only while the camera renders and taken off straight after, so aiming, hit detection and
/// the pitch sent to other players never see it. Strength follows GameSettings.ScreenShake.
/// </summary>
[DisallowMultipleComponent]
public class CameraShake : MonoBehaviour
{
    [Tooltip("Largest jolt in metres at full trauma.")]
    public float maxOffset = 0.10f;
    [Tooltip("Largest roll in degrees at full trauma.")]
    public float maxRoll = 3.5f;
    [Tooltip("Trauma lost per second.")]
    public float recovery = 1.5f;
    public float frequency = 22f;

    float trauma;
    Camera cam;
    bool applied;
    Vector3 appliedOffset;
    float appliedRoll;
    float seed;

    public float Trauma { get { return trauma; } }

    /// <summary>Adds trauma (0-1). The visible shake is trauma squared, so small knocks stay small.</summary>
    public void Add(float amount)
    {
        if (amount > 0f) trauma = Mathf.Clamp01(trauma + amount);
    }

    void Awake()
    {
        cam = GetComponent<Camera>();
        seed = Random.value * 100f;
    }

    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeginRender;
        RenderPipelineManager.endCameraRendering += EndRender;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeginRender;
        RenderPipelineManager.endCameraRendering -= EndRender;
        Restore();
        trauma = 0f;
    }

    void Update()
    {
        Restore();   // never leave an offset in place for gameplay code
        trauma = Mathf.MoveTowards(trauma, 0f, recovery * Time.deltaTime);
    }

    void BeginRender(ScriptableRenderContext ctx, Camera c)
    {
        if (c != cam) return;
        Restore();
        float s = trauma * trauma * GameSettings.ScreenShake;
        if (s < 0.0005f) return;

        float t = Time.time * frequency;
        Vector3 offset = new Vector3(Perlin(seed, t), Perlin(seed + 17f, t), 0f) * (maxOffset * s);
        float roll = Perlin(seed + 41f, t) * maxRoll * s;
        transform.localPosition += offset;
        transform.localRotation *= Quaternion.Euler(0f, 0f, roll);
        appliedOffset = offset;
        appliedRoll = roll;
        applied = true;
    }

    void EndRender(ScriptableRenderContext ctx, Camera c)
    {
        if (c == cam) Restore();
    }

    void Restore()
    {
        if (!applied) return;
        transform.localRotation *= Quaternion.Euler(0f, 0f, -appliedRoll);
        transform.localPosition -= appliedOffset;
        applied = false;
    }

    static float Perlin(float a, float t) { return Mathf.PerlinNoise(a, t) * 2f - 1f; }
}
