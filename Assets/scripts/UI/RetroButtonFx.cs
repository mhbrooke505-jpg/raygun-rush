using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Poster-style button states: the fill and the label swap colours on hover (a "lit sign" flip),
/// darken and sink while pressed and fade when the button is disabled. Replaces uGUI's colour tint.
/// The face is a SignShape (edge, lamps and press drawn by it) or any Graphic with an optional Outline.
/// </summary>
[RequireComponent(typeof(Button))]
public class RetroButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
    IPointerClickHandler
{
    public Graphic fill;
    public Outline outline;
    public TextMeshProUGUI label;
    [Tooltip("Optional shape drawn instead of (or beside) the label; takes the label's colour.")]
    public Graphic glyph;
    public Color fillNormal, fillHover, textNormal, textHover, edgeNormal, edgeHover;
    [Tooltip("Dial tick on hover and a switch 'ka-chunk' on press.")]
    public bool sounds = true;

    Button button;
    bool hover, down;

    void Awake() { button = GetComponent<Button>(); }

    void OnDisable() { hover = down = false; Apply(); }

    bool Live { get { if (button == null) button = GetComponent<Button>(); return button != null && button.IsInteractable(); } }

    public void OnPointerEnter(PointerEventData e)
    {
        hover = true;
        if (sounds && Live) Sfx.Ui(SfxId.UiHover, 0.5f);
    }
    public void OnPointerExit(PointerEventData e) { hover = false; down = false; }
    public void OnPointerDown(PointerEventData e) { down = true; }
    public void OnPointerUp(PointerEventData e) { down = false; }
    public void OnPointerClick(PointerEventData e)
    {
        if (sounds && Live && e.button == PointerEventData.InputButton.Left) Sfx.Ui(SfxId.UiClick);
    }

    void LateUpdate() { Apply(); }

    public void Apply()
    {
        if (button == null) button = GetComponent<Button>();
        bool on = button == null || button.IsInteractable();
        bool hot = on && hover;
        float k = on ? (down && hot ? 0.82f : 1f) : 1f;
        Color f = hot ? fillHover : fillNormal;
        f = new Color(f.r * k, f.g * k, f.b * k, f.a * (on ? 1f : 0.45f));
        Color t = hot ? textHover : textNormal;
        t.a *= on ? 1f : 0.45f;
        Color o = hot ? edgeHover : edgeNormal;
        o.a *= on ? 1f : 0.35f;
        SignShape sign = fill as SignShape;
        if (sign != null) sign.SetState(f, o, hot, down && hot);
        else if (fill != null && fill.color != f) fill.color = f;
        if (label != null && label.color != t) label.color = t;
        if (glyph != null && glyph.color != t) glyph.color = t;
        if (outline != null && outline.effectColor != o) outline.effectColor = o;
    }
}
