using UnityEngine;

/// <summary>
/// The cigarette between your lips after smoking it (right click): it sticks up from the bottom of the view in its long
/// holder, trails a thin wisp, and burns down to the holder as the speed buff runs out. Only its smoker sees it.
/// The bottom edge is worked out from the camera, so it shows the same at any field of view. Made by FxBuilder.
/// </summary>
public class SmokedCigarette : MonoBehaviour
{
    [Tooltip("Everything but the wisp. Its +Z runs from the lips to the ember, its origin is where the paper starts.")]
    public Transform body;
    public Transform paper;
    public Transform tip;
    public ParticleSystem wisp;

    [Header("Shape (metres in the model)")]
    public float paperLength = 0.29f;
    [Tooltip("How much of the paper is left when the buff ends.")]
    [Range(0f, 1f)] public float leftAtEnd = 0.22f;

    [Header("Place in the view (m)")]
    public float depth = 0.42f;
    public float sideways = 0.13f;
    [Tooltip("How much of the screen's height a fresh one sticks up, up to its burning end. The holder stays there while the paper burns.")]
    [Range(0f, 0.5f)] public float showing = 0.36f;
    [Tooltip("Comes into view when the hand has brought it to the lips (s).")]
    public float delay = 0.22f;

    Camera cam;
    playerMotor motor;
    string key;
    float duration, burned, up, wait;
    bool lit;

    /// <summary>How much of it has burned (0: just lit, 1: the buff is over).</summary>
    public float Burned { get { return burned; } }
    public bool Showing { get { return body != null && body.gameObject.activeSelf; } }

    void Awake()
    {
        cam = GetComponentInParent<Camera>();
        if (!lit) Hide();
    }

    /// <summary>A fresh one, burning for as long as this speed bonus lasts.</summary>
    public void Light(playerMotor who, string buffKey, float buffDuration)
    {
        motor = who;
        key = buffKey;
        duration = Mathf.Max(0.1f, buffDuration);
        burned = up = 0f;
        wait = delay;
        lit = true;
        body.gameObject.SetActive(true);
        Place();
    }

    void Hide()
    {
        if (body != null) body.gameObject.SetActive(false);
        if (wisp != null) wisp.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void LateUpdate()
    {
        if (!Showing) return;
        if (lit)
        {
            float left = motor != null ? motor.SpeedBonusRemaining(key) : 0f;
            // Walking through your own smoke cloud renews the buff: it burns on from there, it never grows back
            burned = Mathf.Max(burned, 1f - Mathf.Clamp01(left / duration));
            if (left <= 0f)
            {
                lit = false;
                if (wisp != null) wisp.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
        wait -= Time.deltaTime;
        up = Mathf.MoveTowards(up, lit && wait <= 0f ? 1f : 0f, Time.deltaTime * 4f);
        if (lit && up >= 1f && wisp != null && !wisp.isEmitting) wisp.Play();
        if (!lit && up <= 0f) { Hide(); return; }
        Place();
    }

    void Place()
    {
        float length = paperLength * Mathf.Lerp(1f, leftAtEnd, burned);
        paper.localScale = new Vector3(1f, 1f, length / paperLength);
        tip.localPosition = Vector3.forward * length;

        // Where the burning end of a fresh one is says where the lips are
        Vector3 stick = body.localRotation * Vector3.forward * body.localScale.z * paperLength;
        Vector3 end = new Vector3(sideways, 0f, depth);
        end.y = Mathf.Tan((cam != null ? cam.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad) * end.z * (2f * showing - 1f);
        body.localPosition = end - stick + Vector3.down * ((1f - Mathf.SmoothStep(0f, 1f, up)) * 0.25f);
        if (wisp != null) wisp.transform.position = tip.position;
    }
}
