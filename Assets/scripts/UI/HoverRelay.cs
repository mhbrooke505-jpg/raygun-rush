using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Calls back when the pointer enters or leaves this UI element (class cards light up on hover).</summary>
public class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public System.Action<bool> changed;
    public bool Hovered { get; private set; }

    public void OnPointerEnter(PointerEventData e) { Set(true); }
    public void OnPointerExit(PointerEventData e) { Set(false); }
    void OnDisable() { Set(false); }

    void Set(bool on)
    {
        if (Hovered == on) return;
        Hovered = on;
        if (changed != null) changed(on);
    }
}
