using UnityEngine;

/// <summary>
/// OBSOLETE - replaced by FarmerBoots. This stub only exists so prefabs that still have a
/// Dash component don't show "missing script". Remove the component and delete this file when convenient.
/// </summary>
public class Dash : MonoBehaviour
{
    public Camera cam;
    public GameObject player;

    void Awake()
    {
        Debug.LogWarning("Dash is obsolete. Replace it with FarmerBoots on the Farmer prefab.", this);
        enabled = false;
    }
}
