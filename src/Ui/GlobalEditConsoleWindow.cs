using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using FElvUI.Core;

namespace FElvUI.Ui;

internal sealed class GlobalEditConsoleWindow : Window
{
    private readonly Configuration _cfg;
    private readonly IReadOnlyList<IUiRedrawModule> _modules;
    private readonly GlobalEditSession _session;
    private readonly PresetShareModal _shareModal;
    private readonly UiStyleScope _styleScope = new();
    private bool _positionedOnce;

    public GlobalEditConsoleWindow(
        Configuration cfg,
        IReadOnlyList<IUiRedrawModule> modules,
        GlobalEditSession session,
        PresetShareModal shareModal)
        : base("FElvUI 全局控制台##FElvUIEditConsole",
            ImGuiWindowFlags.NoTitleBar |
            ImGuiWindowFlags.NoResize |
            ImGuiWindowFlags.AlwaysAutoResize |
            ImGuiWindowFlags.NoCollapse |
            ImGuiWindowFlags.NoSavedSettings)
    {
        _cfg = cfg;
        _modules = modules;
        _session = session;
        _shareModal = shareModal;
        RespectCloseHotkey = false;
    }

    public void ResetPosition() => _positionedOnce = false;

    public override void PreDraw()
    {
        _styleScope.PushModernTheme(_cfg.Theme.UseModernSettingsStyle);
        if (!_positionedOnce)
        {
            _positionedOnce = true;
            var vp = ImGui.GetMainViewport();
            ImGui.SetNextWindowPos(
                new Vector2(vp.Pos.X + vp.Size.X * 0.5f, vp.Pos.Y + vp.Size.Y - 36f),
                ImGuiCond.Always,
                new Vector2(0.5f, 1.0f));
        }
    }

    public override void PostDraw() => _styleScope.Pop();

    public override void Draw()
    {
        // Row 1: status + toggles
        ImGui.TextColored(new Vector4(0.36f, 0.78f, 1.0f, 1.0f), "编辑模式");
        ImGui.SameLine();
        ImGui.TextDisabled($"· {_cfg.ActivePresetName}");
        if (_session.HasUnsavedChanges)
        {
            ImGui.SameLine();
            ImGui.TextColored(new Vector4(0.98f, 0.75f, 0.22f, 1.0f), "未保存");
        }

        ImGui.SameLine(0f, 18f);
        bool grid = _session.ShowGrid;
        if (ImGui.Checkbox("网格", ref grid)) _session.ShowGrid = grid;
        ImGui.SameLine();
        bool snap = _session.SnapEnabled;
        if (ImGui.Checkbox("吸附", ref snap)) _session.SnapEnabled = snap;
        ImGui.SameLine();
        if (ImGui.SmallButton("模块"))
            ImGui.OpenPopup("##EditModulesPopup");

        if (ImGui.BeginPopup("##EditModulesPopup"))
        {
            foreach (var m in _modules)
            {
                bool en = m.IsEnabled;
                if (ImGui.Checkbox(m.DisplayName, ref en))
                    _session.ToggleModuleEnabledInEdit(m);
            }
            ImGui.EndPopup();
        }

        ImGui.Separator();

        // Row 2: 4 core console actions
        float btnH = ImGui.GetFrameHeight() + 8f;
        float btnW = MathF.Max(104f, ImGui.CalcTextSize("导出预设").X + ImGui.GetStyle().FramePadding.X * 2f + 22f);

        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.06f, 0.56f, 0.39f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.10f, 0.66f, 0.46f, 1f));
        if (ImGui.Button("保存", new Vector2(btnW, btnH)))
            _session.Save();
        ImGui.PopStyleColor(2);

        ImGui.SameLine();
        if (ImGui.Button("导出预设", new Vector2(btnW, btnH)))
            _shareModal.OpenExport(_cfg.ActivePresetName);

        ImGui.SameLine();
        if (ImGui.Button("导入预设", new Vector2(btnW, btnH)))
            _shareModal.OpenImport();

        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.45f, 0.16f, 0.19f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.58f, 0.21f, 0.25f, 1f));
        if (ImGui.Button("取消", new Vector2(btnW, btnH)))
            _session.Cancel();
        ImGui.PopStyleColor(2);

        if (_session.HasToast)
        {
            ImGui.Spacing();
            var col = _session.ToastIsError
                ? new Vector4(0.98f, 0.45f, 0.45f, 1f)
                : new Vector4(0.45f, 0.92f, 0.66f, 1f);
            ImGui.TextColored(col, _session.ToastText);
        }
    }
}
