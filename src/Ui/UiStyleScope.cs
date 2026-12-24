using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace FElvUI.Ui;

internal sealed class UiStyleScope
{
    private int _colors;
    private int _vars;

    public void PushModernTheme(bool enabled)
    {
        _colors = 0;
        _vars = 0;
        if (!enabled) return;

        PushVar(ImGuiStyleVar.WindowRounding, 8f);
        PushVar(ImGuiStyleVar.ChildRounding, 6f);
        PushVar(ImGuiStyleVar.FrameRounding, 5f);
        PushVar(ImGuiStyleVar.PopupRounding, 6f);
        PushVar(ImGuiStyleVar.GrabRounding, 4f);
        PushVar(ImGuiStyleVar.TabRounding, 5f);
        PushVar(ImGuiStyleVar.WindowBorderSize, 1f);
        PushVar(ImGuiStyleVar.FrameBorderSize, 0f);

        PushColor(ImGuiCol.WindowBg, new Vector4(0.082f, 0.092f, 0.118f, 0.96f));
        PushColor(ImGuiCol.ChildBg, new Vector4(0.105f, 0.118f, 0.150f, 0.92f));
        PushColor(ImGuiCol.PopupBg, new Vector4(0.095f, 0.106f, 0.138f, 0.98f));
        PushColor(ImGuiCol.Border, new Vector4(0.240f, 0.278f, 0.355f, 0.65f));
        PushColor(ImGuiCol.Separator, new Vector4(0.240f, 0.278f, 0.355f, 0.55f));
        PushColor(ImGuiCol.TitleBg, new Vector4(0.068f, 0.076f, 0.100f, 0.98f));
        PushColor(ImGuiCol.TitleBgActive, new Vector4(0.090f, 0.104f, 0.138f, 0.98f));
        PushColor(ImGuiCol.FrameBg, new Vector4(0.150f, 0.170f, 0.215f, 0.95f));
        PushColor(ImGuiCol.FrameBgHovered, new Vector4(0.195f, 0.222f, 0.280f, 0.98f));
        PushColor(ImGuiCol.FrameBgActive, new Vector4(0.230f, 0.265f, 0.335f, 1.00f));
        PushColor(ImGuiCol.Button, new Vector4(0.165f, 0.192f, 0.248f, 0.96f));
        PushColor(ImGuiCol.ButtonHovered, new Vector4(0.240f, 0.345f, 0.500f, 0.98f));
        PushColor(ImGuiCol.ButtonActive, new Vector4(0.290f, 0.450f, 0.660f, 1.00f));
        PushColor(ImGuiCol.Header, new Vector4(0.210f, 0.295f, 0.430f, 0.85f));
        PushColor(ImGuiCol.HeaderHovered, new Vector4(0.255f, 0.370f, 0.540f, 0.92f));
        PushColor(ImGuiCol.HeaderActive, new Vector4(0.290f, 0.440f, 0.640f, 1.00f));
        PushColor(ImGuiCol.Tab, new Vector4(0.125f, 0.142f, 0.182f, 0.92f));
        PushColor(ImGuiCol.TabHovered, new Vector4(0.240f, 0.355f, 0.520f, 0.96f));
        PushColor(ImGuiCol.TabActive, new Vector4(0.215f, 0.325f, 0.485f, 1.00f));
        PushColor(ImGuiCol.CheckMark, new Vector4(0.360f, 0.720f, 0.980f, 1.00f));
        PushColor(ImGuiCol.SliderGrab, new Vector4(0.330f, 0.640f, 0.920f, 0.92f));
        PushColor(ImGuiCol.SliderGrabActive, new Vector4(0.450f, 0.760f, 1.000f, 1.00f));
    }

    public void Pop()
    {
        if (_colors > 0)
        {
            ImGui.PopStyleColor(_colors);
            _colors = 0;
        }
        if (_vars > 0)
        {
            ImGui.PopStyleVar(_vars);
            _vars = 0;
        }
    }

    private void PushColor(ImGuiCol col, Vector4 value)
    {
        ImGui.PushStyleColor(col, value);
        _colors++;
    }

    private void PushVar(ImGuiStyleVar var, float value)
    {
        ImGui.PushStyleVar(var, value);
        _vars++;
    }
}
