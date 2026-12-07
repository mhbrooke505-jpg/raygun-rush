using UnityEngine;

/// <summary>
/// The gas grenade in the Flapper's hand while it is equipped (HeroLoadout switches this object on and off).
/// It comes up from below, is gone once thrown until the next one is ready, and is pulled in and shakes harder
/// and harder while it cooks. Looks only: the thrown one is the Gas Grenade Projectile. Made by FxBuilder.
/// </summary>
public class HeldGrenade : MonoBehaviour
{
    public Transform model;
    [Tooltip("Where it is held, in camera space: right, up, forward (m).")]
    public Vector3 rest = new Vector3(0.25f, -0.22f, 0.62f);
    [Tooltip("How it moves from there while cooking.")]
    public Vector3 cookOffset = new Vector3(-0.05f, 0.05f, -0.06f);
    public Vector3 restAngles = new Vector3(-12f, 200f, 14f);

    [Tooltip("The gas inside: it turns, faster while it cooks.")]
    public Transform gas;

    GasGrenadeLauncher launcher;
    float up, cook, lastWait, since = 99f;
    const float Follow = 0.20f;         // the empty hand goes on for this long

    void Awake() { launcher = GetComponentInParent<GasGrenadeLauncher>(); }

    void OnEnable()
    {
        up = cook = 0f;
        since = 99f;
        Pose(0f);
    }

    void LateUpdate()
    {
        if (launcher == null) return;
        float wait = launcher.NextShotIn;
        bool thrown = wait > lastWait + 0.01f;
        lastWait = wait;
        bool have = launcher.CurrentAmmo > 0 && !launcher.IsReloading && wait < 0.25f;
        since = thrown ? 0f : since + Time.deltaTime;
        if (since >= Follow) up = since - Time.deltaTime < Follow ? 0f : Mathf.MoveTowards(up, have || launcher.IsCooking ? 1f : 0f, Time.deltaTime * 4f);
        cook = Mathf.MoveTowards(cook, launcher.IsCooking ? 1f : 0f, Time.deltaTime * 6f);
        Pose(launcher.CookFraction);
        if (gas != null) gas.Rotate(0f, (35f + 500f * launcher.CookFraction) * Time.deltaTime, 0f, Space.Self);
    }

    /// <summary>Puts the model where it belongs. fuse: how much of the fuse has burned (0 to 1).</summary>
    void Pose(float fuse)
    {
        if (model == null) return;
        if (model.gameObject.activeSelf != up > 0f) model.gameObject.SetActive(up > 0f);
        float down = (1f - up) * (1f - up);
        Vector3 shake = Random.insideUnitSphere * (fuse * fuse * 0.008f);
        model.localPosition = rest + cookOffset * Mathf.SmoothStep(0f, 1f, cook) + Vector3.down * (0.35f * down) + shake;
        model.localRotation = Quaternion.Euler(50f * down, 0f, 0f) * Quaternion.Euler(restAngles);
        bool gone = since < Follow;
        foreach (Transform t in model) if (!t.name.EndsWith(" Hand") && t.gameObject.activeSelf == gone) t.gameObject.SetActive(!gone);
        if (!gone) return;
        float f = Mathf.SmoothStep(0f, 1f, since / Follow);
        model.localPosition = rest + Vector3.Lerp(new Vector3(-0.12f, 0.12f, 0.20f), new Vector3(-0.22f, -0.45f, 0.05f), f);
        model.localRotation = Quaternion.Euler(Mathf.Lerp(20f, 80f, f), 0f, 0f) * Quaternion.Euler(restAngles);
    }
}
