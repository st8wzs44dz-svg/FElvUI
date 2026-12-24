using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using FElvUI.Core;

namespace FElvUI.Ui;

internal sealed class ModuleInspectorWindow : Window
{
    private readonly Configuration _cfg;
    private readonly GlobalEditSession _session;
    private readonly UiStyleScope _styleScope = new();
    private string? _lastModuleId;

    public ModuleInspectorWindow(Configuration cfg, GlobalEditSession session)
        : base("模块设置##FElvUIModuleInspector", ImGuiWindowFlags.NoCollapse)
    {
        _cfg = cfg;
        _session = session;

        Size = new Vector2(490, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 380),
            MaximumSize = new Vector2(780, 900),
        };
    }

    public override void PreDraw()
    {
        _styleScope.PushModernTheme(_cfg.Theme.UseModernSettingsStyle);
        var mod = _session.FindModule(_session.InspectorModuleId);
        if (mod != null && !string.Equals(_lastModuleId, mod.Id, StringComparison.Ordinal))
        {
            _lastModuleId = mod.Id;
            if (_session.InspectorAnchorScreen.HasValue)
            {
                var vp = ImGui.GetMainViewport();
                Vector2 p = _session.InspectorAnchorScreen.Value;
                _session.InspectorAnchorScreen = null;
                if (p.X + 490f > vp.Pos.X + vp.Size.X - 16f)
                    p.X = MathF.Max(vp.Pos.X + 16f, vp.Pos.X + vp.Size.X - 506f);
                p.Y = Math.Clamp(p.Y, vp.Pos.Y + 40f, MathF.Max(vp.Pos.Y + 40f, vp.Pos.Y + vp.Size.Y - 600f));
                ImGui.SetNextWindowPos(p, ImGuiCond.Always);
            }
        }
    }

    public override void PostDraw() => _styleScope.Pop();

    public override void Draw()
    {
        var mod = _session.FindModule(_session.InspectorModuleId);
        if (mod == null)
        {
            IsOpen = false;
            return;
        }

        // Unified compact header
        ImGui.TextUnformatted(mod.DisplayName);
        ImGui.SameLine();
        bool en = mod.IsEnabled;
        if (ImGui.Checkbox("启用", ref en))
            _session.ToggleModuleEnabledInEdit(mod);

        float resetBtnW = ImGui.CalcTextSize("恢复默认").X + ImGui.GetStyle().FramePadding.X * 2f + 10f;
        float rightEdge = ImGui.GetWindowContentRegionMax().X;
        ImGui.SameLine(MathF.Max(ImGui.GetCursorPosX() + 12f, rightEdge - resetBtnW));
        if (ImGui.Button("恢复默认", new Vector2(resetBtnW, 0)))
        {
            mod.ResetDefaults();
            ConfigSanitizer.Bump();
            _session.HasUnsavedChanges = true;
        }

        if (mod.PreviewModeLabels.Length > 1)
        {
            int pIdx = mod.PreviewModeIndex;
            ImGui.SetNextItemWidth(190f);
            if (ImGui.Combo("预览状态", ref pIdx, mod.PreviewModeLabels, mod.PreviewModeLabels.Length))
                mod.PreviewModeIndex = pIdx;
        }

        if (!string.IsNullOrEmpty(mod.PositionEditHint))
            ImGui.TextDisabled(mod.PositionEditHint);

        ImGui.Separator();
        mod.DrawSettings();
    }

    public override void OnClose()
    {
        _lastModuleId = null;
        _session.CloseInspector();
    }
}
