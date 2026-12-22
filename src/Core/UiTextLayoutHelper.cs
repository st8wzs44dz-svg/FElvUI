using System;

namespace FElvUI.Core;

/// <summary>
/// Estimates native AtkTextNode pixel widths dynamically so names are never prematurely truncated
/// by hardcoded worst-case reservations for short HP numbers, distances, or cast timers.
/// </summary>
internal static class UiTextLayoutHelper
{
    public static float EstimateTextWidth(
        string? text,
        uint fontSize,
        float padPx,
        float minWidth,
        float maxWidth)
    {
        if (string.IsNullOrEmpty(text))
            return 0f;

        float units = 0f;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c >= 0x2E80 || (c >= '\uE071' && c <= '\uE08A'))
            {
                units += 1.18f;
            }
            else if (c is '.' or ',' or ':' or ' ' or '|' or '/' or '(' or ')' or '[' or ']' or '\'')
            {
                units += 0.40f;
            }
            else
            {
                units += 0.66f;
            }
        }

        float raw = MathF.Ceiling(units * fontSize + padPx);
        float lo = MathF.Min(minWidth, maxWidth);
        float hi = MathF.Max(minWidth, maxWidth);
        return Math.Clamp(raw, lo, hi);
    }
}
