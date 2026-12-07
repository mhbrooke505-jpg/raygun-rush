using UnityEngine;

/// <summary>The light of a blast: bright at once, gone in a moment.</summary>
[RequireComponent(typeof(Light))]
public class FxFlash : MonoBehaviour
{
    public float life = 0.25f;

    Light lamp;
    float start, intensity;

    void Awake()
    {
        lamp = GetComponent<Light>();
        intensity = lamp.intensity;
        start = Time.time;
    }

    void Update()
    {
        float k = 1f - Mathf.Clamp01((Time.time - start) / Mathf.Max(0.01f, life));
        lamp.intensity = intensity * k * k;
        if (k <= 0f) lamp.enabled = enabled = false;
    }
}
