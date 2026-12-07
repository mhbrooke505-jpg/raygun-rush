using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Ray Burster in the Ranger's hand while it is equipped (HeroLoadout switches this object on and off).
/// It kicks and flashes with every ray of the burst, and tips up with its glass gone dark while it reloads.
/// The rays are drawn from its muzzle. Looks only. Made by FxBuilder.
/// </summary>
public class HeldRayBurster : MonoBehaviour
{
    public Transform model;
    [Tooltip("Where the rays come out (the weapon's Fire Point).")]
    public Transform muzzle;
    public ParticleSystem flash;
    public Renderer glassRenderer;
    [Tooltip("Which of the model's materials glows.")]
    public int glassSlot;

    [Tooltip("Where it is held, in camera space: right, up, forward (m).")]
    public Vector3 rest = new Vector3(0.235f, -0.165f, 0.56f);
    public Vector3 restAngles = new Vector3(-3f, -14f, 0f);

    static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    RayBurster weapon;
    MaterialPropertyBlock block;
    Color glow;
    float up, kick, tip, heat;

    void Awake()
    {
        weapon = GetComponentInParent<RayBurster>();
        block = new MaterialPropertyBlock();
        glow = glassRenderer.sharedMaterials[glassSlot].GetColor(Emission);
    }

    void OnEnable()
    {
        HitScan.AnyVolley += OnVolley;
        up = kick = heat = tip = 0f;
        Pose();
    }

    void OnDisable() { HitScan.AnyVolley -= OnVolley; }

    void OnVolley(HitScan w, List<HitScan.ShotImpact> impacts)
    {
        if (w != weapon) return;
        kick = Mathf.Min(kick + 0.6f, 1.5f);
        heat = 1f;
        flash.Emit(1);
    }

    void LateUpdate()
    {
        if (weapon == null) return;
        float dt = Time.deltaTime;
        up = Mathf.MoveTowards(up, 1f, dt * 4f);
        kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-14f * dt));
        heat = Mathf.MoveTowards(heat, 0f, dt * 5f);
        bool reloading = weapon.IsReloading;
        // Level again just as the reload ends
        tip = Mathf.MoveTowards(tip, reloading && weapon.ReloadRemaining > 0.25f ? 1f : 0f, dt * 4f);
        // The glass goes dark and fills up again over the reload
        float charge = reloading ? 1f - Mathf.Clamp01(weapon.ReloadRemaining / Mathf.Max(0.01f, weapon.reloadTime)) : 1f;
        block.SetColor(Emission, glow * (Mathf.Lerp(0.03f, 1f, charge * charge) + heat * 1.5f));
        glassRenderer.SetPropertyBlock(block, glassSlot);
        Pose();
    }

    void Pose()
    {
        float down = (1f - up) * (1f - up), t = Mathf.SmoothStep(0f, 1f, tip);
        model.localPosition = rest + new Vector3(-0.02f * t, -0.3f * down - 0.02f * t, -0.035f * kick);
        model.localRotation = Quaternion.Euler(40f * down - 5f * kick - 28f * t, 0f, 12f * t) * Quaternion.Euler(restAngles);
    }
}