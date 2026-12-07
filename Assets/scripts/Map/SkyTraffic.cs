using UnityEngine;

/// <summary>Turns a lane of rocket cars around the arena. Decoration: every machine runs its own.</summary>
public class SkyTraffic : MonoBehaviour
{
    public float degreesPerSecond = 8f;

    void Update()
    {
        transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World);
    }
}
