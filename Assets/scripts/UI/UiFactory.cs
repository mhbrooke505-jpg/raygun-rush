using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Small helpers that build the menus' uGUI in code, in the HUD's raygun / LCD style.
/// Layout is in 1920x1080 reference pixels (the canvas scales to the screen).
/// </summary>
public static class UiFactory
{
    // Palette shared with the HUD
    public static readonly Color LcdGreen = new Color(0.45f, 1f, 0.62f, 1f);
    public static readonly Color Amber = new Color(1f, 0.78f, 0.25f, 1f);
    public static readonly Color Red = new Color(1f, 0.28f, 0.22f, 1f);
    public static readonly Color RaygunRed = new Color(0.80f, 0.11f, 0.11f, 1f);
    public static readonly Color RaygunRedDark = new Color(0.46f, 0.035f, 0.045f, 1f);
    public static readonly Color Metal = new Color(0.20f, 0.21f, 0.23f, 1f);
    public static readonly Color MetalLight = new Color(0.33f, 0.34f, 0.37f, 1f);
    public static readonly Color Ink = new Color(0.045f, 0.05f, 0.065f, 1f);
    public static readonly Color Paper = new Color(0.90f, 0.91f, 0.93f, 1f);
    public static readonly Color Muted = new Color(0.62f, 0.65f, 0.70f, 1f);

    public static Canvas Canvas(string name, int sortingOrder, Transform parent = null)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        if (parent != null) go.transform.SetParent(parent, false);
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = sortingOrder;
        CanvasScaler s = go.AddComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920f, 1080f);
        s.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return c;
    }

    public static void EnsureEventSystem()
    {
        if (EventSystem.current != null || Object.FindFirstObjectByType<EventSystem>() != null) return;
        GameObject go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>();
    }

    /// <summary>A child RectTransform. anchor = both anchorMin and anchorMax (and the pivot).</summary>
    public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    /// <summary>Stretches to fill the parent, with an inset (left, bottom, right, top).</summary>
    public static RectTransform Fill(Transform parent, string name, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
        return rt;
    }

    public static Image Solid(RectTransform rt, Color color, bool raycast = false)
    {
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    public static LcdPanel Lcd(RectTransform rt, float bezel = 9f, float corner = 14f)
    {
        LcdPanel p = rt.gameObject.AddComponent<LcdPanel>();
        p.bezel = bezel;
        p.cornerRadius = corner;
        return p;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Left, bool bold = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>Text placed with Rect().</summary>
    public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
        Vector2 anchor, Vector2 position, Vector2 boxSize, TextAlignmentOptions align = TextAlignmentOptions.Left, bool bold = false)
    {
        TextMeshProUGUI t = Text(parent, name, text, size, color, align, bold);
        RectTransform rt = t.rectTransform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = boxSize;
        return t;
    }

    /// <summary>Primary = red sign, Accent = mustard, Secondary = navy with a cream edge, Danger = dark rust,
    /// Key = a cream typewriter key cap.</summary>
    public enum ButtonStyle { Primary, Secondary, Danger, Accent, Key }

    public static Button Button(Transform parent, string name, string label, Vector2 anchor, Vector2 position, Vector2 size,
        UnityAction onClick, ButtonStyle style = ButtonStyle.Secondary, float fontSize = 30f)
    {
        RectTransform rt = Rect(parent, name, anchor, position, size);
        SignShape bg = rt.gameObject.AddComponent<SignShape>();
        bg.color = Retro.Red;
        bg.raycastTarget = true;
        bg.chamfer = Mathf.Clamp(size.y * 0.2f, 6f, 16f);
        bg.depth = size.y >= 40f ? 4f : 3f;

        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        b.transition = Selectable.Transition.None;
        Navigation nav = b.navigation;
        nav.mode = Navigation.Mode.None;   // mouse-driven menus: no sticky "selected" highlight
        b.navigation = nav;
        if (onClick != null) b.onClick.AddListener(onClick);

        TextMeshProUGUI t = Text(rt, "Label", label, fontSize, Retro.Cream, TextAlignmentOptions.Center, true);
        t.characterSpacing = 6f;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(0f, bg.depth);   // centred on the face, above its lip

        RetroButtonFx fx = rt.gameObject.AddComponent<RetroButtonFx>();
        fx.fill = bg;
        fx.label = t;
        StyleButton(b, style);
        return b;
    }

    /// <summary>Changes a button made by Button() to another style.</summary>
    public static void StyleButton(Button b, ButtonStyle style)
    {
        RetroButtonFx fx = b != null ? b.GetComponent<RetroButtonFx>() : null;
        if (fx == null) return;
        switch (style)
        {
            case ButtonStyle.Primary:
                Set(fx, Retro.Red, Retro.Mustard, Retro.Cream, Retro.Navy, new Color(0.96f, 0.82f, 0.62f, 0.9f), Retro.Cream);
                break;
            case ButtonStyle.Accent:
                Set(fx, Retro.Mustard, Retro.Cream, Retro.Navy, Retro.Navy, new Color(0.45f, 0.32f, 0.05f, 0.9f), Retro.Mustard);
                break;
            case ButtonStyle.Danger:
                Set(fx, Retro.RedDark, Retro.Red, Retro.Cream, Retro.Cream, new Color(0.95f, 0.90f, 0.80f, 0.35f), Retro.Cream);
                break;
            case ButtonStyle.Key:
                Set(fx, Retro.Cream, Retro.Mustard, Retro.Navy, Retro.Navy, new Color(0.02f, 0.02f, 0.04f, 0.9f), Retro.RedDark);
                break;
            default:
                Set(fx, new Color(0.07f, 0.09f, 0.16f, 1f), Retro.Cream, Retro.Cream, Retro.Navy, new Color(0.95f, 0.90f, 0.80f, 0.55f), Retro.Mustard);
                break;
        }
        fx.Apply();
    }

    static void Set(RetroButtonFx fx, Color fill, Color fillHover, Color text, Color textHover, Color edge, Color edgeHover)
    {
        fx.fillNormal = fill; fx.fillHover = fillHover;
        fx.textNormal = text; fx.textHover = textHover;
        fx.edgeNormal = edge; fx.edgeHover = edgeHover;
    }

    /// <summary>A poster-style panel (navy body, red frame, cream rule).</summary>
    public static RetroPanel Panel(RectTransform rt, float headerRule = 0f, float radius = 22f)
    {
        RetroPanel p = rt.gameObject.AddComponent<RetroPanel>();
        p.headerRule = headerRule;
        p.radius = radius;
        return p;
    }

    /// <summary>Spaced-out capitals in the poster's heading style.</summary>
    public static TextMeshProUGUI Heading(Transform parent, string name, string text, float size, Color color,
        Vector2 anchor, Vector2 position, Vector2 boxSize, TextAlignmentOptions align = TextAlignmentOptions.Center, float spacing = 10f)
    {
        TextMeshProUGUI t = Text(parent, name, text, size, color, anchor, position, boxSize, align, true);
        t.characterSpacing = spacing;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    public static TMP_InputField Input(Transform parent, string name, string value, string placeholder,
        Vector2 anchor, Vector2 position, Vector2 size, int characterLimit = 0, float fontSize = 30f)
    {
        GameObject go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
        go.name = name;
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;

        Image bg = go.GetComponent<Image>();
        if (bg != null) bg.color = new Color(0.04f, 0.05f, 0.09f, 1f);
        Outline o = go.AddComponent<Outline>();
        o.effectColor = new Color(0.95f, 0.90f, 0.80f, 0.45f);
        o.effectDistance = new Vector2(2f, -2f);

        TMP_InputField f = go.GetComponent<TMP_InputField>();
        f.characterLimit = characterLimit;
        f.pointSize = fontSize;
        if (f.textComponent != null)
        {
            f.textComponent.color = Retro.Cream;
            f.textComponent.fontSize = fontSize;
            f.textComponent.alignment = TextAlignmentOptions.Left;
        }
        TextMeshProUGUI ph = f.placeholder as TextMeshProUGUI;
        if (ph != null)
        {
            ph.text = placeholder;
            ph.color = new Color(0.95f, 0.90f, 0.80f, 0.3f);
            ph.fontSize = fontSize;
        }
        f.caretColor = Retro.Mustard;
        f.customCaretColor = true;
        f.selectionColor = new Color(0.97f, 0.78f, 0.14f, 0.35f);
        f.text = value ?? "";
        return f;
    }

    public static Slider Slider(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
        float min, float max, float value, UnityAction<float> onChange)
    {
        GameObject go = DefaultControls.CreateSlider(new DefaultControls.Resources());
        go.name = name;
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;

        Slider s = go.GetComponent<Slider>();
        Navigation nav = s.navigation;
        nav.mode = Navigation.Mode.None;
        s.navigation = nav;
        // Track, fill and handle in the poster palette (no sprites: plain shapes)
        Transform track = go.transform.Find("Background");
        if (track != null)
        {
            RectTransform tr = (RectTransform)track;
            tr.anchorMin = new Vector2(0f, 0.5f);
            tr.anchorMax = new Vector2(1f, 0.5f);
            tr.sizeDelta = new Vector2(0f, 10f);
            track.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.09f, 1f);
            Outline o = track.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.95f, 0.90f, 0.80f, 0.4f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
        }
        if (s.fillRect != null)
        {
            s.fillRect.GetComponent<Image>().color = Retro.Red;
            RectTransform area = (RectTransform)s.fillRect.parent;
            area.anchorMin = new Vector2(0f, 0.5f);
            area.anchorMax = new Vector2(1f, 0.5f);
            area.sizeDelta = new Vector2(-size.y * 0.6f, 10f);
        }
        if (s.handleRect != null)
        {
            s.handleRect.sizeDelta = new Vector2(size.y * 0.6f, 0f);
            Image h = s.handleRect.GetComponent<Image>();
            h.color = Retro.Mustard;
            ((RectTransform)s.handleRect.parent).sizeDelta = new Vector2(-size.y * 0.6f, 0f);
        }
        s.minValue = min;
        s.maxValue = max;
        s.SetValueWithoutNotify(value);
        if (onChange != null) s.onValueChanged.AddListener(onChange);
        return s;
    }

    /// <summary>"SENSITIVITY [------o----] 1.00x" row bound to GameSettings.LookSensitivity. width is the whole row.</summary>
    public static Slider SensitivityControl(Transform parent, Vector2 anchor, Vector2 position, float width, float height = 44f,
        float labelW = 200f, string label = "SENSITIVITY")
    {
        return SliderRow(parent, "Sensitivity", label, anchor, position, width, height, labelW,
            GameSettings.MinSensitivity, GameSettings.MaxSensitivity, 0.05f,
            () => GameSettings.LookSensitivity, v => GameSettings.LookSensitivity = v, v => v.ToString("0.00") + "x");
    }

    /// <summary>
    /// "LABEL [------o----] value" bound to a setting. step snaps the value (0 = free); format writes the value text.
    /// width is the whole row; the slider fills what the label and value leave.
    /// </summary>
    public static Slider SliderRow(Transform parent, string name, string label, Vector2 anchor, Vector2 position, float width, float height,
        float labelW, float min, float max, float step, System.Func<float> get, System.Action<float> set, System.Func<float, string> format,
        float valueW = 110f)
    {
        RectTransform row = Rect(parent, name, anchor, position, new Vector2(width, height));
        Vector2 left = new Vector2(0f, 0.5f);
        Heading(row, "Label", label, 20f, Retro.Mustard, left, Vector2.zero, new Vector2(labelW, height), TextAlignmentOptions.Left, 4f);
        TextMeshProUGUI value = Text(row, "Value", "", 24f, Retro.Cream, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(valueW, height),
            TextAlignmentOptions.Right, true);
        value.textWrappingMode = TextWrappingModes.NoWrap;
        Slider s = Slider(row, "Slider", left, new Vector2(labelW, 0f), new Vector2(width - labelW - valueW - 16f, height * 0.7f),
            min, max, get(), v =>
            {
                if (step > 0f) v = Mathf.Round(v / step) * step;
                set(v);
                value.text = format(get());
            });
        value.text = format(get());
        return s;
    }

    /// <summary>"LABEL [ ON ][ OFF ]": two switch buttons, the lit one is the current value.</summary>
    public static void ToggleRow(Transform parent, string name, string label, Vector2 anchor, Vector2 position, float width, float height,
        float labelW, System.Func<bool> get, System.Action<bool> set, string onText = "ON", string offText = "OFF")
    {
        RectTransform row = Rect(parent, name, anchor, position, new Vector2(width, height));
        Vector2 left = new Vector2(0f, 0.5f);
        Heading(row, "Label", label, 20f, Retro.Mustard, left, Vector2.zero, new Vector2(labelW, height), TextAlignmentOptions.Left, 4f);
        Button on = null, off = null;
        System.Action refresh = () =>
        {
            bool v = get();
            StyleButton(on, v ? ButtonStyle.Accent : ButtonStyle.Secondary);
            StyleButton(off, v ? ButtonStyle.Secondary : ButtonStyle.Accent);
        };
        on = Button(row, "On", onText, left, new Vector2(labelW, 0f), new Vector2(150f, height), () => { set(true); refresh(); },
            ButtonStyle.Secondary, 20f);
        off = Button(row, "Off", offText, left, new Vector2(labelW + 160f, 0f), new Vector2(150f, height), () => { set(false); refresh(); },
            ButtonStyle.Secondary, 20f);
        refresh();
    }

    /// <summary>"LABEL [◄]  value  [►]": steps through a list. step(-1 / +1) changes the value; returns the value text.</summary>
    public static TextMeshProUGUI SelectorRow(Transform parent, string name, string label, Vector2 anchor, Vector2 position, float width,
        float height, float labelW, float boxW, System.Action<int> step)
    {
        RectTransform row = Rect(parent, name, anchor, position, new Vector2(width, height));
        Vector2 left = new Vector2(0f, 0.5f);
        Heading(row, "Label", label, 20f, Retro.Mustard, left, Vector2.zero, new Vector2(labelW, height), TextAlignmentOptions.Left, 4f);
        float arrowW = height;
        ArrowButton(row, "Previous", true, new Vector2(labelW, 0f), arrowW, height, () => step(-1));
        RectTransform box = Rect(row, "Value Box", left, new Vector2(labelW + arrowW + 8f, 0f), new Vector2(boxW, height));
        Solid(box, new Color(0.04f, 0.05f, 0.09f, 1f));
        Outline o = box.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0.95f, 0.90f, 0.80f, 0.4f);
        o.effectDistance = new Vector2(1.5f, -1.5f);
        TextMeshProUGUI value = Text(box, "Value", "", 24f, Retro.Cream, TextAlignmentOptions.Center, true);
        Stretch(value.rectTransform);
        value.textWrappingMode = TextWrappingModes.NoWrap;
        value.characterSpacing = 3f;
        ArrowButton(row, "Next", false, new Vector2(labelW + arrowW + boxW + 16f, 0f), arrowW, height, () => step(1));
        return value;
    }

    static Button ArrowButton(Transform row, string name, bool pointLeft, Vector2 pos, float w, float h, UnityAction onClick)
    {
        Button b = Button(row, name, "", new Vector2(0f, 0.5f), pos, new Vector2(w, h), onClick, ButtonStyle.Secondary, 20f);
        float lip = b.GetComponent<SignShape>().depth;
        RectTransform g = Rect(b.transform, "Arrow", new Vector2(0.5f, 0.5f), new Vector2(0f, lip * 0.5f), new Vector2(h * 0.30f, h * 0.40f));
        g.pivot = new Vector2(0.5f, 0.5f);
        TriangleGlyph tri = g.gameObject.AddComponent<TriangleGlyph>();
        tri.pointLeft = pointLeft;
        RetroButtonFx fx = b.GetComponent<RetroButtonFx>();
        fx.glyph = tri;
        fx.Apply();
        return b;
    }

    public static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    public static void SetButtonLabel(Button b, string label)
    {
        TextMeshProUGUI t = b != null ? b.GetComponentInChildren<TextMeshProUGUI>(true) : null;
        if (t != null && t.text != label) t.text = label;
    }
}
