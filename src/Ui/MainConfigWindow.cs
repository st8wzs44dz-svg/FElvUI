using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using FElvUI.Core;
using FElvUI.Modules.EnemyList;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using FElvUI.Modules.UnitFrames;

namespace FElvUI.Ui;

internal sealed class MainConfigWindow : Window
{
    private readonly Configuration _cfg;
    private readonly IReadOnlyList<IUiRedrawModule> _modules;
    private readonly PlayerCastBarModule _playerCastBarModule;
    private readonly LatencyTracker _latencyTracker;
    private readonly Action _saveConfig;

    private string _selectedId = "global_theme";
    private int _selectedQuickTexture;
    private int _pushedStyleColors;
    private int _pushedStyleVars;

    private static readonly string[] JobSchemeLabels = ["标准职业色", "莫兰迪柔和职业色 (护眼耐看)"];

    private static readonly string[] CastPreviewModeLabels =
    [
        "预览: 关闭 (实况)",
        "预览: 普通读条 (炽炎)",
        "预览: 引导排空 (武装戍卫)",
        "预览: 滑步窗口",
        "预览: 中断状态",
    ];

    private static readonly string[] UnitPreviewModeLabels =
    [
        "预览: 关闭 (实况)",
        "预览: 普通状态",
        "预览: 满血护盾 + 残影",
        "预览: 低血量警示",
        "预览: 坦克无敌 / 死而不僵",
    ];

    private static readonly string[] PartyPreviewModeLabels =
    [
        "预览: 关闭 (实况)",
        "预览: 4人小队",
        "预览: 8人高难满编",
    ];

    private static readonly string[] EnemyPreviewModeLabels =
    [
        "预览: 关闭 (实况)",
        "预览: 4怪小队本",
        "预览: 8怪高难满编",
    ];

    public MainConfigWindow(
        Configuration cfg,
        IReadOnlyList<IUiRedrawModule> modules,
        PlayerCastBarModule playerCastBarModule,
        LatencyTracker latencyTracker,
        Action saveConfig)
        : base("FElvUI — 系统界面重绘设置##FElvUIMain", ImGuiWindowFlags.NoCollapse)
    {
        _cfg = cfg;
        _modules = modules;
        _playerCastBarModule = playerCastBarModule;
        _latencyTracker = latencyTracker;
        _saveConfig = saveConfig;

        Size = new Vector2(820, 600);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(680, 480),
            MaximumSize = new Vector2(1400, 1000),
        };
        _selectedQuickTexture = (int)_cfg.Theme.DefaultBarTexture;
    }

    public override void PreDraw()
    {
        _pushedStyleColors = 0;
        _pushedStyleVars = 0;
        if (!_cfg.Theme.UseModernSettingsStyle) return;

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

    public override void PostDraw()
    {
        if (_pushedStyleColors > 0)
        {
            ImGui.PopStyleColor(_pushedStyleColors);
            _pushedStyleColors = 0;
        }
        if (_pushedStyleVars > 0)
        {
            ImGui.PopStyleVar(_pushedStyleVars);
            _pushedStyleVars = 0;
        }
    }

    private void PushColor(ImGuiCol col, Vector4 value)
    {
        ImGui.PushStyleColor(col, value);
        _pushedStyleColors++;
    }

    private void PushVar(ImGuiStyleVar var, float value)
    {
        ImGui.PushStyleVar(var, value);
        _pushedStyleVars++;
    }

    public override void Draw()
    {
        DrawTopToolbar();
        ImGui.Separator();

        float sidebarWidth = 175f;
        if (ImGui.BeginChild("FElvUISidebar", new Vector2(sidebarWidth, 0), true))
        {
            DrawSidebar();
        }
        ImGui.EndChild();

        ImGui.SameLine();

        if (ImGui.BeginChild("FElvUIContent", new Vector2(0, 0), false))
        {
            DrawContentPane();
        }
        ImGui.EndChild();
    }

    private IUiRedrawModule? FindSelectedModule()
    {
        foreach (var m in _modules)
            if (m.Id == _selectedId) return m;
        return null;
    }

    private void DrawTopToolbar()
    {
        bool globalEn = _cfg.Enabled;
        if (ImGui.Checkbox("启用总开关", ref globalEn))
        {
            _cfg.Enabled = globalEn;
            _saveConfig();
        }

        var selected = FindSelectedModule();
        bool isAnchored = selected switch
        {
            PlayerCastBarModule => _cfg.PlayerCastBar.AnchorToVanillaHud,
            UnitFrameModule uf => GetUnitConfig(uf.Kind).AnchorToVanillaHud,
            PartyListModule => _cfg.PartyList.AnchorToVanillaHud,
            EnemyListModule => _cfg.EnemyList.AnchorToVanillaHud,
            _ => _cfg.PlayerCastBar.AnchorToVanillaHud,
        };

        ImGui.SameLine();
        if (isAnchored)
        {
            ImGui.TextColored(new Vector4(0.45f, 0.78f, 1.0f, 1.0f), "定位: 游戏界面设置");
        }
        else
        {
            bool unlock = _cfg.UnlockDragging;
            if (unlock)
                ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.82f, 0.48f, 0.12f, 1f));
            if (ImGui.Button(unlock ? "锁定位置 (当前可拖动)" : "解锁拖动"))
            {
                _cfg.UnlockDragging = !unlock;
                _saveConfig();
            }
            if (unlock)
                ImGui.PopStyleColor();
        }

        ImGui.SameLine();
        if (selected is PartyListModule plm)
        {
            int prevMode = (int)plm.PreviewMode;
            ImGui.SetNextItemWidth(215f);
            if (ImGui.Combo("##PartyPreviewMode", ref prevMode, PartyPreviewModeLabels, PartyPreviewModeLabels.Length))
                plm.PreviewMode = (PartyPreviewMode)prevMode;
        }
        else if (selected is EnemyListModule elm)
        {
            int prevMode = (int)elm.PreviewMode;
            ImGui.SetNextItemWidth(215f);
            if (ImGui.Combo("##EnemyPreviewMode", ref prevMode, EnemyPreviewModeLabels, EnemyPreviewModeLabels.Length))
                elm.PreviewMode = (EnemyPreviewMode)prevMode;
        }
        else if (selected is UnitFrameModule ufm)
        {
            int prevMode = (int)ufm.PreviewMode;
            ImGui.SetNextItemWidth(215f);
            if (ImGui.Combo("##UnitPreviewMode", ref prevMode, UnitPreviewModeLabels, UnitPreviewModeLabels.Length))
                ufm.PreviewMode = (UnitFramePreviewMode)prevMode;
        }
        else
        {
            int prevMode = (int)_playerCastBarModule.PreviewMode;
            ImGui.SetNextItemWidth(215f);
            if (ImGui.Combo("##CastPreviewMode", ref prevMode, CastPreviewModeLabels, CastPreviewModeLabels.Length))
                _playerCastBarModule.PreviewMode = (CastPreviewMode)prevMode;
        }

        ImGui.SameLine();
        if (_latencyTracker.HasSample)
            ImGui.TextColored(new Vector4(0.45f, 0.92f, 0.55f, 1f), $"RTT: {(int)MathF.Round(_latencyTracker.MeasuredLatencyMs)}ms");
        else
            ImGui.TextDisabled("RTT: 待采样");
    }

    private UnitFrameConfig GetUnitConfig(UnitFrameKind kind) => kind switch
    {
        UnitFrameKind.Target => _cfg.TargetFrame,
        UnitFrameKind.FocusTarget => _cfg.FocusFrame,
        _ => _cfg.PlayerFrame,
    };

    private void DrawSidebar()
    {
        if (ImGui.Selectable("全局主题", _selectedId == "global_theme"))
            _selectedId = "global_theme";

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextDisabled("已实现模块");

        foreach (var module in _modules)
        {
            bool selected = _selectedId == module.Id;
            if (ImGui.Selectable(module.DisplayName, selected))
                _selectedId = module.Id;
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextDisabled("后续规划 (占位)");
        ImGui.BeginDisabled(true);
        ImGui.Selectable("目标咏唱条", false);
        ImGui.Selectable("Buff / Debuff 栏", false);
        ImGui.EndDisabled();
    }

    private void DrawContentPane()
    {
        if (_selectedId == "global_theme")
        {
            DrawGlobalThemeSettings();
            return;
        }

        var module = FindSelectedModule();
        if (module == null) return;

        ImGui.TextUnformatted(module.DisplayName);
        if (module is PlayerCastBarModule pcb)
        {
            ImGui.SameLine(MathF.Max(140f, ImGui.GetWindowWidth() - 125f));
            if (ImGui.Button("恢复默认设置"))
                pcb.ResetDefaults();
        }
        else if (module is UnitFrameModule uf)
        {
            ImGui.SameLine(MathF.Max(140f, ImGui.GetWindowWidth() - 125f));
            if (ImGui.Button("恢复默认设置"))
                uf.ResetDefaults();
        }
        else if (module is PartyListModule pl)
        {
            ImGui.SameLine(MathF.Max(140f, ImGui.GetWindowWidth() - 125f));
            if (ImGui.Button("恢复默认设置"))
                pl.ResetDefaults();
        }
        else if (module is EnemyListModule el)
        {
            ImGui.SameLine(MathF.Max(140f, ImGui.GetWindowWidth() - 125f));
            if (ImGui.Button("恢复默认设置"))
                el.ResetDefaults();
        }

        ImGui.Separator();
        module.DrawSettings();
    }

    private void DrawGlobalThemeSettings()
    {
        bool c = false;
        ImGui.TextUnformatted("全局主题与通用行为");
        ImGui.Separator();

        bool hideCut = _cfg.Theme.HideInCutscenes;
        if (ImGui.Checkbox("过场动画与读图切换时自动隐藏全部重绘界面", ref hideCut))
        {
            _cfg.Theme.HideInCutscenes = hideCut;
            c = true;
        }

        bool modernUi = _cfg.Theme.UseModernSettingsStyle;
        if (ImGui.Checkbox("使用现代深色设置窗口样式", ref modernUi))
        {
            _cfg.Theme.UseModernSettingsStyle = modernUi;
            c = true;
        }
        ImGui.SameLine();
        bool applyBorder = _cfg.Theme.ApplyBorderThicknessOnPreset;
        if (ImGui.Checkbox("应用主题时同步调整边框粗细", ref applyBorder))
        {
            _cfg.Theme.ApplyBorderThicknessOnPreset = applyBorder;
            c = true;
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextUnformatted("快捷全局样式");

        bool darkMode = _cfg.Theme.DarkModeHealth;
        if (ImGui.Checkbox("暗黑血条模式 (Dark Mode：深色血条 + 职业/阵营色名称)", ref darkMode))
        {
            _cfg.Theme.DarkModeHealth = darkMode;
            _cfg.PlayerFrame.DarkModeHealth = darkMode;
            _cfg.TargetFrame.DarkModeHealth = darkMode;
            _cfg.FocusFrame.DarkModeHealth = darkMode;
            _cfg.PartyList.DarkModeHealth = darkMode;
            _cfg.EnemyList.DarkModeHealth = darkMode;
            _cfg.NamePlates.DarkModeHealth = darkMode;
            c = true;
        }

        int schemeIdx = (int)_cfg.Theme.JobColorScheme;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("职业调色方案", ref schemeIdx, JobSchemeLabels, JobSchemeLabels.Length))
        {
            _cfg.Theme.JobColorScheme = (JobColorScheme)schemeIdx;
            JobPalette.ActiveScheme = _cfg.Theme.JobColorScheme;
            c = true;
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextUnformatted("现代全局主题预设（一键换装，不改动已调好的位置与尺寸）");
        ImGui.Spacing();

        if (ImGui.BeginTable("ThemePresetGrid", 2, ImGuiTableFlags.SizingStretchSame))
        {
            for (int i = 0; i < ThemePresetCatalog.Presets.Length; i++)
            {
                var preset = ThemePresetCatalog.Presets[i];
                bool isActive = _cfg.Theme.ActivePreset == preset.Id;
                ImGui.TableNextColumn();

                ImGui.PushID((int)preset.Id);
                if (isActive)
                    ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(0.36f, 0.72f, 0.98f, 0.92f));

                if (ImGui.BeginChild("PresetCard", new Vector2(0, 104f), true, ImGuiWindowFlags.NoScrollbar))
                {
                    var drawList = ImGui.GetWindowDrawList();
                    var p0 = ImGui.GetCursorScreenPos();
                    float cardW = MathF.Max(80f, ImGui.GetContentRegionAvail().X);
                    float swatchH = 10f;
                    float segW = cardW / preset.Swatches.Length;
                    for (int s = 0; s < preset.Swatches.Length; s++)
                    {
                        var col = ImGui.ColorConvertFloat4ToU32(preset.Swatches[s]);
                        drawList.AddRectFilled(
                            new Vector2(p0.X + s * segW, p0.Y),
                            new Vector2(p0.X + (s + 1) * segW, p0.Y + swatchH),
                            col);
                    }
                    ImGui.Dummy(new Vector2(cardW, swatchH + 4f));

                    if (isActive)
                        ImGui.TextColored(new Vector4(0.45f, 0.80f, 1.0f, 1.0f), $"{preset.DisplayName}  [当前]");
                    else
                        ImGui.TextUnformatted(preset.DisplayName);

                    ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + cardW);
                    ImGui.TextDisabled(preset.Subtitle);
                    ImGui.PopTextWrapPos();

                    ImGui.SetCursorPosY(ImGui.GetWindowHeight() - 28f);
                    if (ImGui.Button(isActive ? "重新应用" : "应用此主题", new Vector2(110f, 22f)))
                    {
                        ThemePresetCatalog.ApplyPreset(_cfg, preset.Id, _cfg.Theme.ApplyBorderThicknessOnPreset);
                        _selectedQuickTexture = (int)preset.BarTexture;
                        c = true;
                    }
                    ImGui.SameLine();
                    ImGui.TextDisabled($"材质: {preset.BarTexture}");
                }
                ImGui.EndChild();

                if (isActive)
                    ImGui.PopStyleColor();
                ImGui.PopID();
            }
            ImGui.EndTable();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextDisabled("单独统一所有模块（咏唱条 + 三套血条 + 小队列表 + 仇恨列表 + 头顶名牌）条体材质：");
        ImGui.SetNextItemWidth(260f);
        ImGui.Combo("##GlobalBarTexture", ref _selectedQuickTexture, UiTextureLibrary.StyleLabels, UiTextureLibrary.StyleLabels.Length);
        ImGui.SameLine();
        if (ImGui.Button("一键应用材质到全部模块"))
        {
            ApplyTextureToAll((BarTextureStyle)Math.Clamp(_selectedQuickTexture, 0, UiTextureLibrary.StyleLabels.Length - 1));
            c = true;
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextWrapped("提示：所有模块均直接渲染在游戏原生界面层，默认锚定「系统 → 界面设置」拖动与缩放，完整保留原生文字表现与鼠标交互。命令 /felvui 可随时开关本窗口。");

        if (c)
            _saveConfig();
    }

    private void ApplyTextureToAll(BarTextureStyle style)
    {
        _cfg.Theme.DefaultBarTexture = style;
        _cfg.PlayerCastBar.BarTexture = style;
        _cfg.PlayerFrame.BarTexture = style;
        _cfg.TargetFrame.BarTexture = style;
        _cfg.FocusFrame.BarTexture = style;
        _cfg.PartyList.BarTexture = style;
        _cfg.EnemyList.BarTexture = style;
        _cfg.NamePlates.BarTexture = style;
    }
}
