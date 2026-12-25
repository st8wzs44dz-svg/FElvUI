using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using FElvUI.Core;

namespace FElvUI.Ui;

internal sealed class PresetShareModal : Window
{
    public enum ModalMode
    {
        Export = 0,
        Import = 1,
    }

    private static readonly (PresetScopeMask Flag, string Label)[] ScopeItems =
    [
        (PresetScopeMask.Theme, "全局主题"),
        (PresetScopeMask.PlayerFrame, "玩家血条"),
        (PresetScopeMask.TargetFrame, "目标血条"),
        (PresetScopeMask.TargetOfTargetFrame, "目标的目标"),
        (PresetScopeMask.FocusFrame, "焦点目标"),
        (PresetScopeMask.PlayerCastBar, "人物咏唱条"),
        (PresetScopeMask.TargetCastBar, "目标咏唱条"),
        (PresetScopeMask.PartyList, "小队列表"),
        (PresetScopeMask.EnemyList, "仇恨列表"),
        (PresetScopeMask.NamePlates, "头顶名牌"),
    ];

    private readonly Configuration _cfg;
    private readonly GlobalEditSession _editSession;
    private readonly Action _saveDiskImmediate;
    private readonly UiStyleScope _styleScope = new();

    private ModalMode _mode = ModalMode.Export;
    private string _exportName = string.Empty;
    private string _exportDesc = string.Empty;
    private PresetScopeMask _exportScope = PresetScopeMask.All;
    private string _exportCode = string.Empty;
    private string _exportFeedback = string.Empty;

    private string _importRaw = string.Empty;
    private string _importError = string.Empty;
    private PresetShareEnvelope? _decoded;
    private PresetScopeMask _importScope = PresetScopeMask.All;
    private bool _importPositions = true;
    private string _importNewName = string.Empty;
    private string _importFeedback = string.Empty;

    public PresetShareModal(
        Configuration cfg,
        GlobalEditSession editSession,
        Action saveDiskImmediate)
        : base("预设分享码##FElvUIPresetShare", ImGuiWindowFlags.NoCollapse)
    {
        _cfg = cfg;
        _editSession = editSession;
        _saveDiskImmediate = saveDiskImmediate;

        Size = new Vector2(620, 520);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(540, 440),
            MaximumSize = new Vector2(900, 760),
        };
    }

    public void OpenExport(string? presetName = null)
    {
        _mode = ModalMode.Export;
        var entry = PresetManager.FindPreset(_cfg, presetName ?? _cfg.ActivePresetName);
        _exportName = entry?.Name ?? _cfg.ActivePresetName;
        _exportDesc = entry?.Description ?? string.Empty;
        _exportScope = PresetScopeMask.All;
        _exportCode = string.Empty;
        _exportFeedback = string.Empty;
        IsOpen = true;
    }

    public void OpenImport()
    {
        _mode = ModalMode.Import;
        _importRaw = string.Empty;
        _importError = string.Empty;
        _decoded = null;
        _importFeedback = string.Empty;
        _importPositions = true;
        IsOpen = true;
    }

    public override void PreDraw() => _styleScope.PushModernTheme(_cfg.Theme.UseModernSettingsStyle);
    public override void PostDraw() => _styleScope.Pop();

    private static Vector2 CalcBtnSize(string label, float extraW = 16f, float extraH = 6f)
    {
        var style = ImGui.GetStyle();
        return new Vector2(
            ImGui.CalcTextSize(label).X + style.FramePadding.X * 2f + extraW,
            ImGui.GetFrameHeight() + extraH);
    }

    public override void Draw()
    {
        bool isExp = _mode == ModalMode.Export;
        if (isExp) ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.12f, 0.45f, 0.72f, 1f));
        if (ImGui.Button("导出分享码", CalcBtnSize("导出分享码"))) _mode = ModalMode.Export;
        if (isExp) ImGui.PopStyleColor();

        ImGui.SameLine();
        bool isImp = _mode == ModalMode.Import;
        if (isImp) ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.12f, 0.45f, 0.72f, 1f));
        if (ImGui.Button("导入分享码", CalcBtnSize("导入分享码"))) _mode = ModalMode.Import;
        if (isImp) ImGui.PopStyleColor();

        ImGui.Separator();
        ImGui.Spacing();

        if (_mode == ModalMode.Export)
            DrawExportPane();
        else
            DrawImportPane();
    }

    private void DrawExportPane()
    {
        ImGui.SetNextItemWidth(340f);
        ImGui.InputText("预设名称", ref _exportName, 64);
        ImGui.SetNextItemWidth(340f);
        ImGui.InputText("备注说明", ref _exportDesc, 160);

        ImGui.Spacing();
        ImGui.TextUnformatted("导出范围");
        ImGui.SameLine();
        if (ImGui.SmallButton("全选")) _exportScope = PresetScopeMask.All;
        ImGui.SameLine();
        if (ImGui.SmallButton("仅外观")) _exportScope = PresetScopeMask.AllStyles;
        ImGui.SameLine();
        if (ImGui.SmallButton("清空")) _exportScope = PresetScopeMask.None;

        if (ImGui.BeginTable("ExportScopeGrid", 3, ImGuiTableFlags.SizingStretchSame))
        {
            foreach (var (flag, label) in ScopeItems)
            {
                ImGui.TableNextColumn();
                bool has = _exportScope.HasFlag(flag);
                if (ImGui.Checkbox(label, ref has))
                {
                    if (has) _exportScope |= flag;
                    else _exportScope &= ~flag;
                }
            }
            ImGui.EndTable();
        }

        bool incPos = _exportScope.HasFlag(PresetScopeMask.ModulePositions);
        if (ImGui.Checkbox("包含模块位置", ref incPos))
        {
            if (incPos) _exportScope |= PresetScopeMask.ModulePositions;
            else _exportScope &= ~PresetScopeMask.ModulePositions;
        }

        ImGui.Spacing();
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.08f, 0.56f, 0.39f, 1f));
        if (ImGui.Button("生成并复制分享码", CalcBtnSize("生成并复制分享码", 20f, 8f)))
        {
            if ((_exportScope & PresetScopeMask.AllStyles) == PresetScopeMask.None)
            {
                _exportFeedback = "请至少选择一项模块内容。";
            }
            else
            {
                var payload = PresetManager.CapturePayload(_cfg, _exportScope);
                var env = new PresetShareEnvelope
                {
                    FormatVersion = PresetShareCodec.CurrentFormatVersion,
                    PluginVersion = "2.2.0",
                    Name = string.IsNullOrWhiteSpace(_exportName) ? _cfg.ActivePresetName : _exportName.Trim(),
                    Description = _exportDesc.Trim(),
                    CreatedAtUtc = DateTime.UtcNow,
                    Scope = _exportScope,
                    Payload = payload,
                };
                _exportCode = PresetShareCodec.Encode(env);
                ImGui.SetClipboardText(_exportCode);
                _exportFeedback = $"已复制到剪贴板，共 {_exportCode.Length} 字符。";
            }
        }
        ImGui.PopStyleColor();

        if (!string.IsNullOrEmpty(_exportFeedback))
        {
            ImGui.SameLine();
            ImGui.TextColored(new Vector4(0.45f, 0.90f, 0.62f, 1f), _exportFeedback);
        }

        if (!string.IsNullOrEmpty(_exportCode))
        {
            ImGui.Spacing();
            ImGui.InputTextMultiline("##ExportCodeBox", ref _exportCode, 131072, new Vector2(-1, 160), ImGuiInputTextFlags.ReadOnly);
        }
    }

    private void DrawImportPane()
    {
        ImGui.TextUnformatted("粘贴分享码");
        ImGui.SameLine();
        if (ImGui.SmallButton("从剪贴板粘贴"))
        {
            _importRaw = ImGui.GetClipboardText() ?? string.Empty;
            TryParseImport();
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("解析"))
            TryParseImport();

        if (ImGui.InputTextMultiline("##ImportCodeBox", ref _importRaw, 131072, new Vector2(-1, 110)))
            TryParseImport();

        if (!string.IsNullOrEmpty(_importError))
        {
            ImGui.TextColored(new Vector4(0.98f, 0.45f, 0.45f, 1f), _importError);
            return;
        }

        if (_decoded == null)
        {
            ImGui.TextDisabled("支持以 FELVUI1: 开头的压缩分享码。");
            return;
        }

        ImGui.Spacing();
        var st = ImGui.GetStyle();
        float lineH = ImGui.GetTextLineHeight();
        float frameH = ImGui.GetFrameHeight();
        float previewCardH = st.WindowPadding.Y * 2f + lineH * 2f + frameH * 6f + st.ItemSpacing.Y * 8f + 16f;
        if (ImGui.BeginChild("ImportPreviewCard", new Vector2(-1, previewCardH), true))
        {
            ImGui.TextColored(new Vector4(0.45f, 0.92f, 0.66f, 1f), $"校验通过：{(_decoded.Name)}");
            ImGui.SameLine();
            ImGui.TextDisabled($"v{_decoded.PluginVersion}");
            if (!string.IsNullOrWhiteSpace(_decoded.Description))
                ImGui.TextDisabled(_decoded.Description);

            ImGui.Separator();
            if (ImGui.BeginTable("ImportScopeGrid", 3, ImGuiTableFlags.SizingStretchSame))
            {
                foreach (var (flag, label) in ScopeItems)
                {
                    if (!_decoded.Scope.HasFlag(flag)) continue;
                    ImGui.TableNextColumn();
                    bool sel = _importScope.HasFlag(flag);
                    if (ImGui.Checkbox(label, ref sel))
                    {
                        if (sel) _importScope |= flag;
                        else _importScope &= ~flag;
                    }
                }
                ImGui.EndTable();
            }

            if (_decoded.Scope.HasFlag(PresetScopeMask.ModulePositions))
                ImGui.Checkbox("应用模块位置", ref _importPositions);

            ImGui.SetNextItemWidth(260f);
            ImGui.InputText("新建预设名称", ref _importNewName, 64);
        }
        ImGui.EndChild();

        ImGui.Spacing();
        PresetScopeMask finalMask = _importScope & ~PresetScopeMask.ModulePositions;
        if (_importPositions && _decoded.Scope.HasFlag(PresetScopeMask.ModulePositions))
            finalMask |= PresetScopeMask.ModulePositions;

        if (_editSession.IsActive)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.12f, 0.48f, 0.78f, 1f));
            if (ImGui.Button("导入到当前预览", CalcBtnSize("导入到当前预览", 20f, 8f)))
            {
                PresetManager.ApplyPayloadInPlace(_cfg, _decoded.Payload, finalMask);
                _editSession.HasUnsavedChanges = true;
                _editSession.ShowToast("已载入分享码到编辑预览");
                IsOpen = false;
            }
            ImGui.PopStyleColor();
            ImGui.SameLine();
        }

        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.08f, 0.56f, 0.39f, 1f));
        if (ImGui.Button("新建预设并应用", CalcBtnSize("新建预设并应用", 20f, 8f)))
        {
            var merged = PresetManager.CapturePayload(_cfg, PresetScopeMask.All);
            var created = PresetManager.CreatePreset(_cfg, _importNewName, _decoded.Description, merged);
            PresetManager.ApplyPayloadInPlace(_cfg, _decoded.Payload, finalMask);
            created.Data = PresetManager.CapturePayload(_cfg, PresetScopeMask.All);
            _cfg.ActivePresetName = created.Name;
            if (_editSession.IsActive)
                _editSession.HasUnsavedChanges = true;
            else
                ConfigSanitizer.Bump();
            _saveDiskImmediate();
            _importFeedback = $"已创建并应用预设：{created.Name}";
            _editSession.ShowToast(_importFeedback);
            IsOpen = false;
        }
        ImGui.PopStyleColor();

        ImGui.SameLine();
        if (ImGui.Button("覆盖当前预设", CalcBtnSize("覆盖当前预设", 20f, 8f)))
        {
            PresetManager.ApplyPayloadInPlace(_cfg, _decoded.Payload, finalMask);
            if (_editSession.IsActive)
                _editSession.HasUnsavedChanges = true;
            else
            {
                PresetManager.SyncActivePresetFromLive(_cfg);
                ConfigSanitizer.Bump();
            _saveDiskImmediate();
            }
            _editSession.ShowToast("已覆盖当前预设");
            IsOpen = false;
        }

        if (!string.IsNullOrEmpty(_importFeedback))
            ImGui.TextColored(new Vector4(0.45f, 0.90f, 0.62f, 1f), _importFeedback);
    }

    private void TryParseImport()
    {
        _decoded = null;
        _importError = string.Empty;
        _importFeedback = string.Empty;

        if (string.IsNullOrWhiteSpace(_importRaw)) return;

        if (!PresetShareCodec.TryDecode(_importRaw, out var env, out string err) || env == null)
        {
            _importError = err;
            return;
        }

        _decoded = env;
        _importScope = env.Scope;
        _importPositions = env.Scope.HasFlag(PresetScopeMask.ModulePositions);
        _importNewName = PresetManager.MakeUniqueName(_cfg, env.Name);
    }
}
