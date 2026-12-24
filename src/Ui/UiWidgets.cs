using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FElvUI.Core;

internal static class UiWidgets
{
    private const float ControlGap = 3f;

    private static uint _focusedWidgetId;
    private static int _sliderInteractFrame = -100;

    public static bool ShouldYieldArrowKeysToSlider => ImGui.GetFrameCount() - _sliderInteractFrame <= 1;

    public static void ClearFocusedSlider() => _focusedWidgetId = 0;

    public static bool SliderFloat(string label, ref float v, float vMin, float vMax, string format = "%.2f")
        => DrawFloatControl(label, ref v, vMin, vMax, format, isDrag: false, vSpeed: 0f);

    public static bool DragFloat(string label, ref float v, float vSpeed, float vMin, float vMax, string format = "%.1f")
        => DrawFloatControl(label, ref v, vMin, vMax, format, isDrag: true, vSpeed: vSpeed);

    public static bool SliderInt(string label, ref int v, int vMin, int vMax, string format = "%d")
    {
        float targetW = ImGui.CalcItemWidth();
        var style = ImGui.GetStyle();
        float frameH = ImGui.GetFrameHeight();
        float btnW = frameH;
        float inputW = MathF.Max(48f, ImGui.CalcTextSize("9999").X + style.FramePadding.X * 2f + 4f);
        float sliderW = MathF.Max(100f, targetW - btnW * 2f - inputW - ControlGap * 3f);

        int shiftStep = Math.Max(5, (vMax - vMin) >= 50 ? 10 : 5);
        int curStep = ImGui.GetIO().KeyShift ? shiftStep : 1;

        ImGui.PushID(label);
        uint wid = ImGui.GetID("##widget");
        bool changed = false;
        bool hoveredAny = false;

        ImGui.PushButtonRepeat(true);
        if (ImGui.Button("-", new Vector2(btnW, frameH)))
        {
            int next = Math.Clamp(v - curStep, vMin, vMax);
            if (next != v) { v = next; changed = true; }
            _focusedWidgetId = wid;
        }
        hoveredAny |= ImGui.IsItemHovered();
        ImGui.PopButtonRepeat();

        ImGui.SameLine(0f, ControlGap);
        ImGui.SetNextItemWidth(sliderW);
        if (ImGui.SliderInt("##s", ref v, vMin, vMax, format))
            changed = true;
        if (ImGui.IsItemActivated())
            _focusedWidgetId = wid;
        hoveredAny |= ImGui.IsItemHovered() || ImGui.IsItemActive();

        ImGui.SameLine(0f, ControlGap);
        ImGui.PushButtonRepeat(true);
        if (ImGui.Button("+", new Vector2(btnW, frameH)))
        {
            int next = Math.Clamp(v + curStep, vMin, vMax);
            if (next != v) { v = next; changed = true; }
            _focusedWidgetId = wid;
        }
        hoveredAny |= ImGui.IsItemHovered();
        ImGui.PopButtonRepeat();

        ImGui.SameLine(0f, ControlGap);
        int editVal = v;
        ImGui.SetNextItemWidth(inputW);
        bool enterPressed = ImGui.InputInt(
            "##in",
            ref editVal,
            0,
            0,
            "%d",
            ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.AutoSelectAll);
        bool inputEdited = enterPressed || ImGui.IsItemDeactivatedAfterEdit();
        bool inputActive = ImGui.IsItemActive();
        if (inputActive)
            _focusedWidgetId = 0;

        if (inputEdited)
        {
            int clamped = Math.Clamp(editVal, vMin, vMax);
            if (clamped != v)
            {
                v = clamped;
                changed = true;
            }
        }

        string visLabel = SplitVisibleLabel(label);
        if (!string.IsNullOrEmpty(visLabel))
        {
            ImGui.SameLine(0f, style.ItemInnerSpacing.X);
            ImGui.TextUnformatted(visLabel);
        }

        if (!inputActive && !ImGui.GetIO().WantTextInput && (hoveredAny || _focusedWidgetId == wid))
        {
            _sliderInteractFrame = ImGui.GetFrameCount();
            if (ImGui.IsKeyPressed(ImGuiKey.LeftArrow, true))
            {
                int next = Math.Clamp(v - curStep, vMin, vMax);
                if (next != v) { v = next; changed = true; }
                _focusedWidgetId = wid;
            }
            else if (ImGui.IsKeyPressed(ImGuiKey.RightArrow, true))
            {
                int next = Math.Clamp(v + curStep, vMin, vMax);
                if (next != v) { v = next; changed = true; }
                _focusedWidgetId = wid;
            }
        }

        ImGui.PopID();
        if (changed) ConfigSanitizer.Bump();
        return changed;
    }

    private static bool DrawFloatControl(
        string label,
        ref float v,
        float vMin,
        float vMax,
        string format,
        bool isDrag,
        float vSpeed)
    {
        float targetW = ImGui.CalcItemWidth();
        ExtractFloatFormat(format, out string inputFmt, out float step, out int decimals);

        var style = ImGui.GetStyle();
        float frameH = ImGui.GetFrameHeight();
        float btnW = frameH;
        float inputW = MathF.Max(56f, ImGui.CalcTextSize("999.9").X + style.FramePadding.X * 2f + 4f);
        float sliderW = MathF.Max(100f, targetW - btnW * 2f - inputW - ControlGap * 3f);

        float curStep = step * (ImGui.GetIO().KeyShift ? 10f : 1f);

        ImGui.PushID(label);
        uint wid = ImGui.GetID("##widget");
        bool changed = false;
        bool hoveredAny = false;

        ImGui.PushButtonRepeat(true);
        if (ImGui.Button("-", new Vector2(btnW, frameH)))
        {
            float next = ClampRound(v - curStep, vMin, vMax, decimals);
            if (MathF.Abs(next - v) > 1e-5f) { v = next; changed = true; }
            _focusedWidgetId = wid;
        }
        hoveredAny |= ImGui.IsItemHovered();
        ImGui.PopButtonRepeat();

        ImGui.SameLine(0f, ControlGap);
        ImGui.SetNextItemWidth(sliderW);
        bool barChanged = isDrag
            ? ImGui.DragFloat("##s", ref v, vSpeed, vMin, vMax, format)
            : ImGui.SliderFloat("##s", ref v, vMin, vMax, format);
        if (barChanged)
            changed = true;
        if (ImGui.IsItemActivated())
            _focusedWidgetId = wid;
        hoveredAny |= ImGui.IsItemHovered() || ImGui.IsItemActive();

        ImGui.SameLine(0f, ControlGap);
        ImGui.PushButtonRepeat(true);
        if (ImGui.Button("+", new Vector2(btnW, frameH)))
        {
            float next = ClampRound(v + curStep, vMin, vMax, decimals);
            if (MathF.Abs(next - v) > 1e-5f) { v = next; changed = true; }
            _focusedWidgetId = wid;
        }
        hoveredAny |= ImGui.IsItemHovered();
        ImGui.PopButtonRepeat();

        ImGui.SameLine(0f, ControlGap);
        float editVal = v;
        ImGui.SetNextItemWidth(inputW);
        bool enterPressed = ImGui.InputFloat(
            "##in",
            ref editVal,
            0f,
            0f,
            inputFmt,
            ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.AutoSelectAll);
        bool inputEdited = enterPressed || ImGui.IsItemDeactivatedAfterEdit();
        bool inputActive = ImGui.IsItemActive();
        if (inputActive)
            _focusedWidgetId = 0;

        if (inputEdited)
        {
            float clamped = ClampRound(editVal, vMin, vMax, decimals);
            if (MathF.Abs(clamped - v) > 1e-5f)
            {
                v = clamped;
                changed = true;
            }
        }

        string visLabel = SplitVisibleLabel(label);
        if (!string.IsNullOrEmpty(visLabel))
        {
            ImGui.SameLine(0f, style.ItemInnerSpacing.X);
            ImGui.TextUnformatted(visLabel);
        }

        if (!inputActive && !ImGui.GetIO().WantTextInput && (hoveredAny || _focusedWidgetId == wid))
        {
            _sliderInteractFrame = ImGui.GetFrameCount();
            if (ImGui.IsKeyPressed(ImGuiKey.LeftArrow, true))
            {
                float next = ClampRound(v - curStep, vMin, vMax, decimals);
                if (MathF.Abs(next - v) > 1e-5f) { v = next; changed = true; }
                _focusedWidgetId = wid;
            }
            else if (ImGui.IsKeyPressed(ImGuiKey.RightArrow, true))
            {
                float next = ClampRound(v + curStep, vMin, vMax, decimals);
                if (MathF.Abs(next - v) > 1e-5f) { v = next; changed = true; }
                _focusedWidgetId = wid;
            }
        }

        ImGui.PopID();
        if (changed) ConfigSanitizer.Bump();
        return changed;
    }

    private static float ClampRound(float val, float min, float max, int decimals)
    {
        if (float.IsNaN(val) || float.IsInfinity(val))
            return min;
        float clamped = Math.Clamp(val, min, max);
        return MathF.Round(clamped, decimals, MidpointRounding.AwayFromZero);
    }

    private static void ExtractFloatFormat(string? format, out string inputFormat, out float step, out int decimals)
    {
        if (!string.IsNullOrEmpty(format))
        {
            if (format.Contains("%.2f", StringComparison.Ordinal))
            {
                inputFormat = "%.2f";
                step = 0.01f;
                decimals = 2;
                return;
            }
            if (format.Contains("%.1f", StringComparison.Ordinal))
            {
                inputFormat = "%.1f";
                step = 0.1f;
                decimals = 1;
                return;
            }
            if (format.Contains("%.0f", StringComparison.Ordinal))
            {
                inputFormat = "%.0f";
                step = 1f;
                decimals = 0;
                return;
            }
        }

        inputFormat = "%.2f";
        step = 0.01f;
        decimals = 2;
    }

    private static string SplitVisibleLabel(string label)
    {
        if (string.IsNullOrEmpty(label)) return string.Empty;
        int idx = label.IndexOf("##", StringComparison.Ordinal);
        return idx >= 0 ? label[..idx] : label;
    }
}
