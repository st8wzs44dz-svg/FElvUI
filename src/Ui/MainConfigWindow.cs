using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.PlayerCastBar;

namespace FElvUI.Ui;

internal sealed class MainConfigWindow : Window
{
    private readonly Configuration _cfg;
    private readonly IReadOnlyList<IUiRedrawModule> _modules;
    private readonly GlobalEditSession _editSession;
    private readonly PresetShareModal _shareModal;
    private readonly LatencyTracker _latencyTracker;
    private readonly Action _saveConfig;
    private readonly Action _saveDiskImmediate;
    private readonly UiStyleScope _styleScope = new();

    private string _selectedId = "global_theme";
    private int _selectedQuickTexture;
    private int _selectedQuickNameFont;
    private int _selectedQuickNumFont;

    private bool _applyPositionsOnPresetSwitch = true;
    private string _newPresetName = string.Empty;
    private string _newPresetDesc = string.Empty;
    private string? _renamingPresetName;
    private string _renameBuffer = string.Empty;
    private string? _pendingDeletePreset;
    private bool _confirmResetActive;
    private GlobalThemePreset? _confirmApplyThemeId;

    private static readonly string[] JobSchemeLabels = ["标准职业色", "莫兰迪柔和色", "自定义职业色"];
    private static readonly string[] RoleBatchLabels = ["防护", "治疗", "近战", "远敏", "法系"];
    private static readonly (string Title, (int Id, string Label)[] Jobs)[] CustomJobGroups =
    [
        ("防护职业", [(19, "骑士 PLD"), (21, "战士 WAR"), (32, "暗骑 DRK"), (37, "绝枪 GNB")]),
        ("治疗职业", [(24, "白魔 WHM"), (28, "学者 SCH"), (33, "占星 AST"), (40, "贤者 SGE")]),
        ("近战进攻", [(20, "武僧 MNK"), (22, "龙骑 DRG"), (30, "忍者 NIN"), (34, "武士 SAM"), (39, "钐镰 RPR"), (41, "蝰蛇 VPR")]),
        ("远程物理", [(23, "诗人 BRD"), (31, "机工 MCH"), (38, "舞者 DNC")]),
        ("远程魔法", [(25, "黑魔 BLM"), (27, "召唤 SMN"), (35, "赤魔 RDM"), (42, "绘灵 PCT"), (36, "青魔 BLU")]),
        ("生产采集与默认", [(8, "能工巧匠 DoH"), (16, "大地使者 DoL"), (0, "默认 / 未知")]),
    ];

    private static readonly (string Title, string[] Ids)[] SidebarGroups =
    [
        ("单位血条", ["player_frame", "target_frame", "target_of_target_frame", "focus_frame"]),
        ("咏唱条", ["player_castbar", "target_cast_bar"]),
        ("团队与战斗", ["party_list", "enemy_list", "name_plates"]),
    ];

    public MainConfigWindow(
        Configuration cfg,
        IReadOnlyList<IUiRedrawModule> modules,
        GlobalEditSession editSession,
        PresetShareModal shareModal,
        LatencyTracker latencyTracker,
        Action saveConfig,
        Action saveDiskImmediate)
        : base("FElvUI 设置##FElvUIMain", ImGuiWindowFlags.NoCollapse)
    {
        _cfg = cfg;
        _modules = modules;
        _editSession = editSession;
        _shareModal = shareModal;
        _latencyTracker = latencyTracker;
        _saveConfig = saveConfig;
        _saveDiskImmediate = saveDiskImmediate;

        Size = new Vector2(880, 620);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(720, 500),
            MaximumSize = new Vector2(1440, 1020),
        };

        _selectedQuickTexture = (int)_cfg.Theme.DefaultBarTexture;
        _selectedQuickNameFont = (int)_cfg.Theme.DefaultNameFont;
        _selectedQuickNumFont = (int)_cfg.Theme.DefaultNumberFont;
    }

    public override void PreDraw() => _styleScope.PushModernTheme(_cfg.Theme.UseModernSettingsStyle);
    public override void PostDraw() => _styleScope.Pop();

    public override void Draw()
    {
        DrawTopCommandBar();
        ImGui.Separator();

        var style = ImGui.GetStyle();
        float sidebarWidth = MathF.Max(186f, ImGui.CalcTextSize("    人物咏唱条  ").X + style.WindowPadding.X * 2f + 22f);
        if (ImGui.BeginChild("FElvUISidebar", new Vector2(sidebarWidth, 0), true))
            DrawSidebar();
        ImGui.EndChild();

        ImGui.SameLine();

        if (ImGui.BeginChild("FElvUIContent", new Vector2(0, 0), false))
            DrawContentPane();
        ImGui.EndChild();
    }

    private IUiRedrawModule? FindModule(string id)
    {
        foreach (var m in _modules)
        {
            if (string.Equals(m.Id, id, StringComparison.Ordinal))
                return m;
        }
        return null;
    }

    private void DrawTopCommandBar()
    {
        bool globalEn = _cfg.Enabled;
        if (ImGui.Checkbox("启用 FElvUI", ref globalEn))
        {
            _cfg.Enabled = globalEn;
            _saveConfig();
        }

        var style = ImGui.GetStyle();
        ImGui.SameLine();
        float presetComboW = MathF.Max(150f, ImGui.CalcTextSize("默认预设名称").X + style.FramePadding.X * 2f + ImGui.GetFrameHeight());
        ImGui.SetNextItemWidth(presetComboW);
        if (ImGui.BeginCombo("##TopPresetCombo", _cfg.ActivePresetName))
        {
            foreach (var p in _cfg.Presets)
            {
                bool active = string.Equals(p.Name, _cfg.ActivePresetName, StringComparison.Ordinal);
                if (ImGui.Selectable(p.Name, active) && !active)
                {
                    PresetManager.SwitchPreset(_cfg, p.Name, _applyPositionsOnPresetSwitch);
                    SyncQuickSelectorsFromCfg();
                    _saveDiskImmediate();
                    _editSession.ShowToast($"已切换到预设：{p.Name}");
                }
                if (active) ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }

        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.08f, 0.48f, 0.78f, 1f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.14f, 0.58f, 0.90f, 1f));
        if (ImGui.Button("进入全局预览与编辑"))
            _editSession.Enter(restoreMainWindowOnExit: true);
        ImGui.PopStyleColor(2);

        ImGui.SameLine();
        if (ImGui.Button("导入 / 分享"))
            _shareModal.OpenImport();

        ImGui.SameLine();
        if (_latencyTracker.HasSample)
            ImGui.TextColored(new Vector4(0.45f, 0.92f, 0.55f, 1f), $"RTT {(int)MathF.Round(_latencyTracker.MeasuredLatencyMs)}ms");
        else
            ImGui.TextDisabled("RTT --");

        if (_editSession.HasToast)
        {
            var col = _editSession.ToastIsError
                ? new Vector4(0.98f, 0.45f, 0.45f, 1f)
                : new Vector4(0.45f, 0.92f, 0.66f, 1f);
            ImGui.TextColored(col, _editSession.ToastText);
        }
    }

    private void DrawSidebar()
    {
        ImGui.TextDisabled("全局");
        if (ImGui.Selectable("全局主题", _selectedId == "global_theme"))
            _selectedId = "global_theme";
        if (ImGui.Selectable("预设管理", _selectedId == "presets"))
            _selectedId = "presets";

        foreach (var (title, ids) in SidebarGroups)
        {
            ImGui.Spacing();
            ImGui.Separator();
            ImGui.TextDisabled(title);

            foreach (var id in ids)
            {
                var mod = FindModule(id);
                if (mod == null) continue;

                var dl = ImGui.GetWindowDrawList();
                Vector2 cursor = ImGui.GetCursorScreenPos();
                uint dotCol = mod.IsEnabled ? 0xFF22C55Eu : 0xFF64748Bu;
                dl.AddCircleFilled(new Vector2(cursor.X + 7f, cursor.Y + ImGui.GetTextLineHeight() * 0.5f + 1f), 3.5f, dotCol);

                bool selected = _selectedId == mod.Id;
                if (ImGui.Selectable($"    {mod.DisplayName}##sb_{mod.Id}", selected))
                    _selectedId = mod.Id;
            }
        }
    }

    private void DrawContentPane()
    {
        if (_selectedId == "global_theme")
        {
            DrawGlobalThemePage();
            return;
        }
        if (_selectedId == "presets")
        {
            DrawPresetManagementPage();
            return;
        }

        var module = FindModule(_selectedId);
        if (module == null) return;

        DrawModuleHeader(module);
        ImGui.Separator();
        module.DrawSettings();
    }

    private void DrawModuleHeader(IUiRedrawModule module)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(module.DisplayName);

        ImGui.SameLine();
        bool en = module.IsEnabled;
        if (ImGui.Checkbox("启用##mod_en", ref en))
            module.IsEnabled = en;

        if (module.PreviewModeLabels.Length > 1)
        {
            ImGui.SameLine();
            int pIdx = module.PreviewModeIndex;
            var style = ImGui.GetStyle();
            float maxLabelW = 0f;
            foreach (var lbl in module.PreviewModeLabels)
                maxLabelW = MathF.Max(maxLabelW, ImGui.CalcTextSize(lbl).X);
            float prevComboW = MathF.Max(130f, maxLabelW + ImGui.GetFrameHeight() + style.FramePadding.X * 2f + 12f);
            ImGui.SetNextItemWidth(prevComboW);
            if (ImGui.Combo("##mod_prev", ref pIdx, module.PreviewModeLabels, module.PreviewModeLabels.Length))
            {
                module.PreviewModeIndex = pIdx;
                ConfigSanitizer.Bump();
            }
        }

        float resetBtnW = ImGui.CalcTextSize("恢复默认").X + ImGui.GetStyle().FramePadding.X * 2f + 10f;
        float rightEdge = ImGui.GetWindowContentRegionMax().X;
        ImGui.SameLine(MathF.Max(ImGui.GetCursorPosX() + 12f, rightEdge - resetBtnW));
        if (ImGui.Button("恢复默认", new Vector2(resetBtnW, 0)))
            module.ResetDefaults();

        if (!string.IsNullOrEmpty(module.PositionEditHint))
            ImGui.TextDisabled(module.PositionEditHint);
    }

    private void DrawGlobalThemePage()
    {
        bool c = false;
        ImGui.TextUnformatted("全局主题");
        ImGui.Separator();

        bool hideCut = _cfg.Theme.HideInCutscenes;
        if (ImGui.Checkbox("过场动画与读图时隐藏", ref hideCut)) { _cfg.Theme.HideInCutscenes = hideCut; c = true; }
        ImGui.SameLine();
        bool modernUi = _cfg.Theme.UseModernSettingsStyle;
        if (ImGui.Checkbox("现代深色设置界面", ref modernUi)) { _cfg.Theme.UseModernSettingsStyle = modernUi; c = true; }
        ImGui.SameLine();
        bool applyBorder = _cfg.Theme.ApplyBorderThicknessOnPreset;
        if (ImGui.Checkbox("切换主题时同步边框粗细", ref applyBorder)) { _cfg.Theme.ApplyBorderThicknessOnPreset = applyBorder; c = true; }

        bool darkMode = _cfg.Theme.DarkModeHealth;
        if (ImGui.Checkbox("暗黑血条模式", ref darkMode))
        {
            _cfg.Theme.DarkModeHealth = darkMode;
            _cfg.PlayerFrame.DarkModeHealth = darkMode;
            _cfg.TargetFrame.DarkModeHealth = darkMode;
            _cfg.TargetOfTargetFrame.DarkModeHealth = darkMode;
            _cfg.FocusFrame.DarkModeHealth = darkMode;
            _cfg.PartyList.DarkModeHealth = darkMode;
            _cfg.EnemyList.DarkModeHealth = darkMode;
            _cfg.NamePlates.DarkModeHealth = darkMode;
            c = true;
        }

        int schemeIdx = (int)_cfg.Theme.JobColorScheme;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("职业调色方案", ref schemeIdx, JobSchemeLabels, JobSchemeLabels.Length))
        {
            _cfg.Theme.JobColorScheme = (JobColorScheme)schemeIdx;
            JobPalette.Sync(_cfg.Theme);
            ConfigSanitizer.Bump();
            c = true;
        }

        int jiStyleIdx = (int)_cfg.Theme.JobIconStyle;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("职业图标样式", ref jiStyleIdx, JobPalette.JobIconStyleLabels, JobPalette.JobIconStyleLabels.Length))
        {
            var chosen = (JobIconStyle)jiStyleIdx;
            _cfg.Theme.JobIconStyle = chosen;
            _cfg.PartyList.JobIconStyle = chosen;
            _cfg.NamePlates.FriendlyJobIconStyle = chosen;
            c = true;
        }

        if (_cfg.Theme.JobColorScheme == JobColorScheme.Custom)
            DrawCustomJobPaletteEditor(ref c);

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextUnformatted("主题预设");
        ImGui.Spacing();

        if (ImGui.BeginTable("ThemePresetGrid", 2, ImGuiTableFlags.SizingStretchSame))
        {
            var cardStyle = ImGui.GetStyle();
            float lineH = ImGui.GetTextLineHeight();
            float frameH = ImGui.GetFrameHeight();
            float cardH = cardStyle.WindowPadding.Y * 2f + 10f + cardStyle.ItemSpacing.Y * 3f + lineH * 2f + frameH + 8f;

            for (int i = 0; i < ThemePresetCatalog.Presets.Length; i++)
            {
                var preset = ThemePresetCatalog.Presets[i];
                bool isActive = _cfg.Theme.ActivePreset == preset.Id;
                ImGui.TableNextColumn();

                ImGui.PushID((int)preset.Id);
                if (isActive)
                    ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(0.36f, 0.72f, 0.98f, 0.92f));

                if (ImGui.BeginChild("PresetCard", new Vector2(0, cardH), true, ImGuiWindowFlags.NoScrollbar))
                {
                    var dl = ImGui.GetWindowDrawList();
                    var p0 = ImGui.GetCursorScreenPos();
                    float cardW = MathF.Max(80f, ImGui.GetContentRegionAvail().X);
                    float segW = cardW / preset.Swatches.Length;
                    for (int s = 0; s < preset.Swatches.Length; s++)
                    {
                        dl.AddRectFilled(
                            new Vector2(p0.X + s * segW, p0.Y),
                            new Vector2(p0.X + (s + 1) * segW, p0.Y + 8f),
                            ImGui.ColorConvertFloat4ToU32(preset.Swatches[s]));
                    }
                    ImGui.Dummy(new Vector2(cardW, 10f));

                    if (isActive)
                        ImGui.TextColored(new Vector4(0.45f, 0.80f, 1.0f, 1.0f), $"{preset.DisplayName}  [当前]");
                    else
                        ImGui.TextUnformatted(preset.DisplayName);

                    ImGui.TextDisabled(preset.Subtitle);
                    ImGui.Spacing();
                    if (_confirmApplyThemeId == preset.Id)
                    {
                        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.68f, 0.24f, 0.18f, 1f));
                        if (ImGui.Button("确认覆盖各模块配色"))
                        {
                            ThemePresetCatalog.ApplyPreset(_cfg, preset.Id, _cfg.Theme.ApplyBorderThicknessOnPreset);
                            _selectedQuickTexture = (int)preset.Tex;
                            _confirmApplyThemeId = null;
                            c = true;
                            _editSession.ShowToast($"已应用主题：{preset.DisplayName}");
                        }
                        ImGui.PopStyleColor();
                        if (ImGui.IsItemHovered())
                            ImGui.SetTooltip("将使用此主题默认配色覆盖各模块当前自定义颜色（不改动位置与尺寸）。");
                        ImGui.SameLine();
                        if (ImGui.Button("取消##thc"))
                            _confirmApplyThemeId = null;
                    }
                    else
                    {
                        if (ImGui.Button(isActive ? "重新应用" : "应用"))
                            _confirmApplyThemeId = preset.Id;
                        if (ImGui.IsItemHovered())
                            ImGui.SetTooltip("点击后需二次确认，避免误触覆盖单模块自定义配色。");
                    }
                }
                ImGui.EndChild();

                if (isActive) ImGui.PopStyleColor();
                ImGui.PopID();
            }
            ImGui.EndTable();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextUnformatted("材质与字体");
        ImGui.SetNextItemWidth(220f);
        ImGui.Combo("##GlobalBarTexture", ref _selectedQuickTexture, UiTextureLibrary.StyleLabels, UiTextureLibrary.StyleLabels.Length);
        ImGui.SameLine();
        if (ImGui.Button("应用材质到全部"))
        {
            ApplyTextureToAll((BarTextureStyle)Math.Clamp(_selectedQuickTexture, 0, UiTextureLibrary.StyleLabels.Length - 1));
            c = true;
        }

        ImGui.SetNextItemWidth(220f);
        ImGui.Combo("名称字体##GlobalNameFont", ref _selectedQuickNameFont, PlayerCastBarConfig.FontChoiceLabels, PlayerCastBarConfig.FontChoiceLabels.Length);
        ImGui.SetNextItemWidth(220f);
        ImGui.Combo("数字字体##GlobalNumFont", ref _selectedQuickNumFont, PlayerCastBarConfig.FontChoiceLabels, PlayerCastBarConfig.FontChoiceLabels.Length);
        if (ImGui.Button("应用字体到全部"))
        {
            ApplyFontsToAll(
                (CastFontChoice)Math.Clamp(_selectedQuickNameFont, 0, PlayerCastBarConfig.FontChoiceLabels.Length - 1),
                (CastFontChoice)Math.Clamp(_selectedQuickNumFont, 0, PlayerCastBarConfig.FontChoiceLabels.Length - 1));
            c = true;
        }

        if (c) _saveConfig();
    }

    private void DrawCustomJobPaletteEditor(ref bool changed)
    {
        ImGui.Spacing();
        if (!ImGui.CollapsingHeader("自定义职业调色板##CustomJobPalette", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        if (ImGui.Button("从标准色导入"))
        {
            var map = _cfg.Theme.CustomJobColors ??= new();
            for (int g = 0; g < CustomJobGroups.Length; g++)
            {
                foreach (var (id, _) in CustomJobGroups[g].Jobs)
                    map[id] = JobPalette.DefaultColor((uint)id);
            }
            JobPalette.Sync(_cfg.Theme);
            ConfigSanitizer.Bump();
            changed = true;
        }
        ImGui.SameLine();
        if (ImGui.Button("从莫兰迪导入"))
        {
            var map = _cfg.Theme.CustomJobColors ??= new();
            for (int g = 0; g < CustomJobGroups.Length; g++)
            {
                foreach (var (id, _) in CustomJobGroups[g].Jobs)
                    map[id] = JobPalette.NordicColor((uint)id);
            }
            JobPalette.Sync(_cfg.Theme);
            ConfigSanitizer.Bump();
            changed = true;
        }
        ImGui.SameLine();
        if (ImGui.Button("重置全部"))
        {
            _cfg.Theme.CustomJobColors = null;
            JobPalette.Sync(_cfg.Theme);
            ConfigSanitizer.Bump();
            changed = true;
        }

        ImGui.Spacing();
        ImGui.TextDisabled("按职能统一:");
        for (int g = 0; g < RoleBatchLabels.Length; g++)
        {
            ImGui.SameLine(0f, 8f);
            Vector4 rCol = JobPalette.CustomColor((uint)CustomJobGroups[g].Jobs[0].Id);
            if (ImGui.ColorEdit4($"##role_batch_{g}", ref rCol, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoLabel | ImGuiColorEditFlags.NoAlpha))
            {
                var map = _cfg.Theme.CustomJobColors ??= new();
                rCol.W = 1f;
                foreach (var (id, _) in CustomJobGroups[g].Jobs)
                    map[id] = rCol;
                JobPalette.Sync(_cfg.Theme);
                ConfigSanitizer.Bump();
                changed = true;
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"统一设置全部{RoleBatchLabels[g]}职业颜色（可随时对单个职业单独微调）");
            ImGui.SameLine(0f, 4f);
            ImGui.TextDisabled(RoleBatchLabels[g]);
        }

        for (int g = 0; g < CustomJobGroups.Length; g++)
        {
            var group = CustomJobGroups[g];
            ImGui.Spacing();
            ImGui.TextDisabled(group.Title);
            if (ImGui.BeginTable($"##JobTbl_{g}", 4, ImGuiTableFlags.SizingStretchSame))
            {
                foreach (var (jobId, label) in group.Jobs)
                {
                    ImGui.TableNextColumn();
                    Vector4 cur = JobPalette.CustomColor((uint)jobId);
                    bool isCustom = _cfg.Theme.CustomJobColors != null && _cfg.Theme.CustomJobColors.ContainsKey(jobId);
                    if (ImGui.ColorEdit4($"##jc_{jobId}", ref cur, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoLabel | ImGuiColorEditFlags.NoAlpha))
                    {
                        var map = _cfg.Theme.CustomJobColors ??= new();
                        cur.W = 1f;
                        map[jobId] = cur;
                        JobPalette.Sync(_cfg.Theme);
                        ConfigSanitizer.Bump();
                        changed = true;
                    }
                    if (ImGui.IsItemHovered())
                    {
                        int r = Math.Clamp((int)MathF.Round(cur.X * 255f), 0, 255);
                        int gr = Math.Clamp((int)MathF.Round(cur.Y * 255f), 0, 255);
                        int b = Math.Clamp((int)MathF.Round(cur.Z * 255f), 0, 255);
                        string state = isCustom ? "(已自定义)" : "(默认标准色)";
                        ImGui.SetTooltip($"{label}  #{r:X2}{gr:X2}{b:X2} {state}\n左键拾色 · 右键调色菜单 · 拖放复制到其他职业 · 中键恢复默认");
                    }
                    if (isCustom && ImGui.IsItemClicked(ImGuiMouseButton.Middle))
                    {
                        _cfg.Theme.CustomJobColors!.Remove(jobId);
                        if (_cfg.Theme.CustomJobColors.Count == 0) _cfg.Theme.CustomJobColors = null;
                        JobPalette.Sync(_cfg.Theme);
                        ConfigSanitizer.Bump();
                        changed = true;
                    }
                    ImGui.SameLine(0f, 6f);
                    ImGui.TextColored(JobPalette.PreviewReadable(cur), label);
                }
                ImGui.EndTable();
            }
        }

        ImGui.Spacing();
        ImGui.TextDisabled("生效范围：小队列表、玩家/目标/焦点血条、人物咏唱条与友方头顶名牌。");
        ImGui.TextDisabled("基础职业自动跟随对应特职颜色，暗黑血条文字自动提亮；配色随预设与 FELVUI1: 分享码保存。");
    }

    private void DrawPresetManagementPage()
    {
        ImGui.TextUnformatted("预设管理");
        ImGui.Separator();

        var activeEntry = PresetManager.FindPreset(_cfg, _cfg.ActivePresetName);
        int enabledCount = activeEntry != null ? PresetManager.CountEnabledModules(activeEntry.Data) : _modules.Count;

        bool openNewPresetPopup = false;
        var pStyle = ImGui.GetStyle();
        float pLineH = ImGui.GetTextLineHeight();
        float pFrameH = ImGui.GetFrameHeight();
        float btnH = pFrameH + 4f;
        float wNew = ImGui.CalcTextSize("另存为新预设").X + pStyle.FramePadding.X * 2f + 12f;
        float wExp = ImGui.CalcTextSize("导出分享码").X + pStyle.FramePadding.X * 2f + 12f;
        float wImp = ImGui.CalcTextSize("导入分享码").X + pStyle.FramePadding.X * 2f + 12f;
        float btnsTotalW = wNew + wExp + wImp + pStyle.ItemSpacing.X * 2f;
        string summaryLine = $"{_cfg.ActivePresetName} · {enabledCount}/{_modules.Count} 模块启用";
        float leftInfoW = MathF.Max(ImGui.CalcTextSize("当前预设").X, ImGui.CalcTextSize(summaryLine).X);
        float availBannerW = ImGui.GetContentRegionAvail().X;
        bool singleRowBanner = leftInfoW + 24f + btnsTotalW <= availBannerW;
        float bannerH = singleRowBanner
            ? MathF.Max(pLineH * 2f + pStyle.ItemSpacing.Y, btnH) + pStyle.WindowPadding.Y * 2f + 4f
            : pLineH * 2f + pStyle.ItemSpacing.Y * 2f + btnH + pStyle.WindowPadding.Y * 2f + 6f;

        if (ImGui.BeginChild("ActivePresetSummary", new Vector2(-1, bannerH), true, ImGuiWindowFlags.NoScrollbar))
        {
            ImGui.TextDisabled("当前预设");
            ImGui.TextColored(new Vector4(0.45f, 0.82f, 1.0f, 1.0f), _cfg.ActivePresetName);
            ImGui.SameLine();
            ImGui.TextDisabled($"· {enabledCount}/{_modules.Count} 模块启用");

            if (singleRowBanner)
            {
                float bx = MathF.Max(leftInfoW + 20f, ImGui.GetWindowWidth() - pStyle.WindowPadding.X - btnsTotalW);
                float by = MathF.Max(pStyle.WindowPadding.Y, (ImGui.GetWindowHeight() - btnH) * 0.5f);
                ImGui.SetCursorPos(new Vector2(bx, by));
            }
            else
            {
                ImGui.Spacing();
            }

            if (ImGui.Button("另存为新预设", new Vector2(wNew, btnH)))
            {
                _newPresetName = PresetManager.MakeUniqueName(_cfg, $"{_cfg.ActivePresetName} 副本");
                _newPresetDesc = activeEntry?.Description ?? string.Empty;
                openNewPresetPopup = true;
            }
            ImGui.SameLine();
            if (ImGui.Button("导出分享码", new Vector2(wExp, btnH)))
                _shareModal.OpenExport(_cfg.ActivePresetName);
            ImGui.SameLine();
            if (ImGui.Button("导入分享码", new Vector2(wImp, btnH)))
                _shareModal.OpenImport();
        }
        ImGui.EndChild();

        if (openNewPresetPopup)
            ImGui.OpenPopup("##NewPresetPopup");

        if (ImGui.BeginPopup("##NewPresetPopup"))
        {
            ImGui.SetNextItemWidth(240f);
            ImGui.InputText("名称", ref _newPresetName, 64);
            ImGui.SetNextItemWidth(240f);
            ImGui.InputText("备注", ref _newPresetDesc, 160);
            if (ImGui.Button("创建并启用"))
            {
                var payload = PresetManager.CapturePayload(_cfg, PresetScopeMask.All);
                var created = PresetManager.CreatePreset(_cfg, _newPresetName, _newPresetDesc, payload);
                _cfg.ActivePresetName = created.Name;
                _saveDiskImmediate();
                _editSession.ShowToast($"已创建预设：{created.Name}");
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (ImGui.Button("取消"))
                ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }

        ImGui.Spacing();
        ImGui.Checkbox("切换预设时同步应用模块位置", ref _applyPositionsOnPresetSwitch);
        ImGui.Spacing();

        string? pendingSwitch = null;
        string? pendingOverwrite = null;
        string? pendingDuplicate = null;
        string? pendingDeleteExecute = null;
        string? pendingShare = null;

        int presetCols = ImGui.GetContentRegionAvail().X >= 680f ? 2 : 1;
        if (ImGui.BeginTable("UserPresetGrid", presetCols, ImGuiTableFlags.SizingStretchSame))
        {
            float presetCardH = pStyle.WindowPadding.Y * 2f + pFrameH + pLineH * 2f + pStyle.ItemSpacing.Y * 4f + pFrameH + 6f;

            for (int i = 0; i < _cfg.Presets.Count; i++)
            {
                var p = _cfg.Presets[i];
                bool isActive = string.Equals(p.Name, _cfg.ActivePresetName, StringComparison.Ordinal);
                ImGui.TableNextColumn();

                ImGui.PushID($"preset_card_{i}_{p.Name}");
                if (isActive)
                    ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(0.36f, 0.72f, 0.98f, 0.92f));

                if (ImGui.BeginChild("UserPresetCard", new Vector2(0, presetCardH), true, ImGuiWindowFlags.NoScrollbar))
                {
                    if (string.Equals(_renamingPresetName, p.Name, StringComparison.Ordinal))
                    {
                        ImGui.SetNextItemWidth(170f);
                        ImGui.InputText("##RenameBox", ref _renameBuffer, 64);
                        ImGui.SameLine();
                        if (ImGui.SmallButton("确定"))
                        {
                            if (PresetManager.RenamePreset(_cfg, p.Name, _renameBuffer))
                            {
                                _saveDiskImmediate();
                                _editSession.ShowToast("已重命名预设");
                            }
                            _renamingPresetName = null;
                        }
                        ImGui.SameLine();
                        if (ImGui.SmallButton("取消"))
                            _renamingPresetName = null;
                    }
                    else
                    {
                        if (isActive)
                            ImGui.TextColored(new Vector4(0.45f, 0.82f, 1.0f, 1.0f), $"{p.Name}  [当前]");
                        else
                            ImGui.TextUnformatted(p.Name);
                    }

                    ImGui.TextDisabled(string.IsNullOrWhiteSpace(p.Description) ? "无备注" : p.Description);
                    ImGui.TextDisabled($"更新 {p.UpdatedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm} · {PresetManager.CountEnabledModules(p.Data)}/{_modules.Count} 启用");

                    ImGui.Spacing();
                    if (isActive)
                    {
                        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.08f, 0.48f, 0.78f, 1f));
                        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.14f, 0.58f, 0.90f, 1f));
                        if (ImGui.SmallButton("编辑布局"))
                            _editSession.Enter(restoreMainWindowOnExit: true);
                        ImGui.PopStyleColor(2);
                    }
                    else
                    {
                        if (ImGui.SmallButton("切换"))
                            pendingSwitch = p.Name;
                    }

                    ImGui.SameLine();
                    if (ImGui.SmallButton("覆盖"))
                        pendingOverwrite = p.Name;
                    ImGui.SameLine();
                    if (ImGui.SmallButton("复制"))
                        pendingDuplicate = p.Name;
                    ImGui.SameLine();
                    if (ImGui.SmallButton("改名"))
                    {
                        _renamingPresetName = p.Name;
                        _renameBuffer = p.Name;
                    }
                    ImGui.SameLine();
                    if (ImGui.SmallButton("分享"))
                        pendingShare = p.Name;

                    if (_cfg.Presets.Count > 1)
                    {
                        ImGui.SameLine();
                        if (string.Equals(_pendingDeletePreset, p.Name, StringComparison.Ordinal))
                        {
                            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.68f, 0.18f, 0.22f, 1f));
                            if (ImGui.SmallButton("确认删"))
                            {
                                pendingDeleteExecute = p.Name;
                                _pendingDeletePreset = null;
                            }
                            ImGui.PopStyleColor();
                        }
                        else
                        {
                            if (ImGui.SmallButton("删除"))
                                _pendingDeletePreset = p.Name;
                        }
                    }
                }
                ImGui.EndChild();

                if (isActive) ImGui.PopStyleColor();
                ImGui.PopID();
            }
            ImGui.EndTable();
        }

        if (pendingSwitch != null)
        {
            PresetManager.SwitchPreset(_cfg, pendingSwitch, _applyPositionsOnPresetSwitch);
            SyncQuickSelectorsFromCfg();
            _saveDiskImmediate();
            _editSession.ShowToast($"已切换到预设：{pendingSwitch}");
        }
        else if (pendingOverwrite != null)
        {
            PresetManager.OverwritePresetFromLive(_cfg, pendingOverwrite);
            _saveDiskImmediate();
            _editSession.ShowToast($"已覆盖预设：{pendingOverwrite}");
        }
        else if (pendingDuplicate != null)
        {
            PresetManager.DuplicatePreset(_cfg, pendingDuplicate);
            _saveDiskImmediate();
        }
        else if (pendingDeleteExecute != null)
        {
            PresetManager.DeletePreset(_cfg, pendingDeleteExecute);
            SyncQuickSelectorsFromCfg();
            _saveDiskImmediate();
        }
        else if (pendingShare != null)
        {
            _shareModal.OpenExport(pendingShare);
        }

        ImGui.Spacing();
        ImGui.Separator();
        if (!_confirmResetActive)
        {
            if (ImGui.Button("重置当前预设为默认"))
                _confirmResetActive = true;
        }
        else
        {
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.68f, 0.18f, 0.22f, 1f));
            if (ImGui.Button("确认重置当前预设"))
            {
                PresetManager.ResetActivePresetToDefaults(_cfg);
                SyncQuickSelectorsFromCfg();
                _saveDiskImmediate();
                _confirmResetActive = false;
                _editSession.ShowToast("当前预设已重置为默认");
            }
            ImGui.PopStyleColor();
            ImGui.SameLine();
            if (ImGui.Button("取消"))
                _confirmResetActive = false;
        }
    }

    private void SyncQuickSelectorsFromCfg()
    {
        _selectedQuickTexture = (int)_cfg.Theme.DefaultBarTexture;
        _selectedQuickNameFont = (int)_cfg.Theme.DefaultNameFont;
        _selectedQuickNumFont = (int)_cfg.Theme.DefaultNumberFont;
    }

    private void ApplyTextureToAll(BarTextureStyle style)
    {
        _cfg.Theme.DefaultBarTexture = style;
        _cfg.PlayerCastBar.BarTexture = style;
        _cfg.TargetCastBar.BarTexture = style;
        _cfg.PlayerFrame.BarTexture = style;
        _cfg.TargetFrame.BarTexture = style;
        _cfg.TargetOfTargetFrame.BarTexture = style;
        _cfg.FocusFrame.BarTexture = style;
        _cfg.PartyList.BarTexture = style;
        _cfg.EnemyList.BarTexture = style;
        _cfg.NamePlates.BarTexture = style;
    }

    private void ApplyFontsToAll(CastFontChoice nameFont, CastFontChoice numFont)
    {
        _cfg.Theme.DefaultNameFont = nameFont;
        _cfg.Theme.DefaultNumberFont = numFont;

        _cfg.PlayerCastBar.SpellNameFont = nameFont;
        _cfg.PlayerCastBar.CastTimeFont = numFont;
        _cfg.PlayerCastBar.LatencyTextFont = numFont;

        _cfg.TargetCastBar.SpellNameFont = nameFont;
        _cfg.TargetCastBar.CastTimeFont = numFont;

        foreach (var uf in new[] { _cfg.PlayerFrame, _cfg.TargetFrame, _cfg.TargetOfTargetFrame, _cfg.FocusFrame })
        {
            uf.NameFont = nameFont;
            uf.HpFont = numFont;
            uf.MetaFont = numFont;
            uf.ResourceTextFont = numFont;
            uf.TotFont = nameFont;
            uf.EmbeddedCastFont = nameFont;
            uf.EmbeddedCastTimeFont = numFont;
        }

        _cfg.PartyList.NameFont = nameFont;
        _cfg.PartyList.HpFont = numFont;
        _cfg.PartyList.EnmityRankFont = numFont;
        _cfg.PartyList.CastBarNameFont = nameFont;
        _cfg.PartyList.CastBarTimeFont = numFont;
        _cfg.PartyList.StatusTimerFont = numFont;
        _cfg.PartyList.StatusStackFont = numFont;

        _cfg.EnemyList.NameFont = nameFont;
        _cfg.EnemyList.HpFont = numFont;
        _cfg.EnemyList.ThreatTextFont = numFont;
        _cfg.EnemyList.LetterFont = nameFont;
        _cfg.EnemyList.CastBarNameFont = nameFont;
        _cfg.EnemyList.CastBarTimeFont = numFont;
        _cfg.EnemyList.StatusTimerFont = numFont;
        _cfg.EnemyList.StatusStackFont = numFont;

        _cfg.NamePlates.NameFont = nameFont;
        _cfg.NamePlates.HpFont = numFont;
        _cfg.NamePlates.FriendlyNameFont = nameFont;
        _cfg.NamePlates.CastBarNameFont = nameFont;
        _cfg.NamePlates.CastBarTimeFont = numFont;
        _cfg.NamePlates.StatusTimerFont = numFont;
        _cfg.NamePlates.StatusStackFont = numFont;
    }
}
