using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Raygun Rush's menu palette, taken from the game's teaser poster: night-navy sky,
/// cream and signal-red atomic architecture, mustard yellow highlights, a red tin-sign border.
/// </summary>
public static class Retro
{
    public static readonly Color Navy = new Color(0.105f, 0.135f, 0.225f, 1f);
    public static readonly Color NavyDeep = new Color(0.055f, 0.07f, 0.125f, 1f);
    public static readonly Color NavyLight = new Color(0.20f, 0.25f, 0.36f, 1f);
    public static readonly Color Cream = new Color(0.95f, 0.90f, 0.80f, 1f);
    public static readonly Color CreamDim = new Color(0.78f, 0.74f, 0.66f, 1f);
    public static readonly Color Red = new Color(0.72f, 0.17f, 0.12f, 1f);
    public static readonly Color RedDark = new Color(0.46f, 0.10f, 0.08f, 1f);
    public static readonly Color Mustard = new Color(0.97f, 0.78f, 0.14f, 1f);
    public static readonly Color Brass = new Color(0.86f, 0.62f, 0.32f, 1f);
    public static readonly Color Glow = new Color(1f, 0.80f, 0.45f, 1f);

    public static string Hex(Color c) { return "#" + ColorUtility.ToHtmlStringRGB(c); }

    internal static Color32 A(Color c, float a)
    {
        c.a *= a;
        return c;
    }
}

