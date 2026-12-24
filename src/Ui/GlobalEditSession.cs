using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Dalamud.Plugin.Services;
using FElvUI.Core;

namespace FElvUI.Ui;

internal sealed class GlobalEditSession
{
    private readonly Configuration _cfg;
    private readonly IReadOnlyList<IUiRedrawModule> _modules;
    private readonly IPluginLog _log;
    private readonly Action _saveDiskImmediate;
    private readonly Action _clearDeferredSave;

    private PresetPayload? _baselinePayload;
    private string _baselineActivePresetName = PresetManager.DefaultPresetName;
    private readonly Stopwatch _toastSw = new();
    private string _toastText = string.Empty;
    private bool _toastIsError;
    private bool _restoreMainWindowOnExit;

    public bool IsActive { get; private set; }
    public bool HasUnsavedChanges { get; set; }
    public bool ShowGrid { get; set; } = true;
    public bool SnapEnabled { get; set; } = true;
    public string? SelectedModuleId { get; set; }
    public string? InspectorModuleId { get; set; }
    public Vector2? InspectorAnchorScreen { get; set; }

    public bool HasToast => _toastText.Length > 0 && _toastSw.Elapsed.TotalSeconds < 3.2;
    public string ToastText => _toastText;
    public bool ToastIsError => _toastIsError;

    public Action<bool>? SetMainWindowOpen { get; set; }
    public Action<bool>? SetEditWindowsOpen { get; set; }
    public Action<bool>? SetInspectorOpen { get; set; }

    public GlobalEditSession(
        Configuration cfg,
        IReadOnlyList<IUiRedrawModule> modules,
        IPluginLog log,
        Action saveDiskImmediate,
        Action clearDeferredSave)
    {
        _cfg = cfg;
        _modules = modules;
        _log = log;
        _saveDiskImmediate = saveDiskImmediate;
        _clearDeferredSave = clearDeferredSave;
    }

    public void Enter(bool restoreMainWindowOnExit = true)
    {
        if (IsActive)
        {
            SetEditWindowsOpen?.Invoke(true);
            return;
        }

        _restoreMainWindowOnExit = restoreMainWindowOnExit;
        _baselinePayload = PresetManager.CapturePayload(_cfg, PresetScopeMask.All);
        _baselineActivePresetName = _cfg.ActivePresetName;

        foreach (var m in _modules)
            m.PreviewModeIndex = m.IsEnabled ? m.DefaultEditPreviewIndex : 0;

        SelectedModuleId = null;
        InspectorModuleId = null;
        InspectorAnchorScreen = null;
        HasUnsavedChanges = false;
        IsActive = true;

        SetMainWindowOpen?.Invoke(false);
        SetEditWindowsOpen?.Invoke(true);
        ConfigSanitizer.Bump();
        _log.Information("[FElvUI] Entered Global Edit Mode.");
    }

    public void Save()
    {
        if (!IsActive) return;

        PresetManager.SyncActivePresetFromLive(_cfg);
        ConfigSanitizer.Bump();
        _clearDeferredSave();
        _saveDiskImmediate();

        ExitInternal(restoreMainWindow: _restoreMainWindowOnExit);
        ShowToast("已保存当前配置与布局");
        _log.Information("[FElvUI] Saved Global Edit Mode.");
    }

    public void Cancel(bool silent = false)
    {
        if (!IsActive) return;

        if (_baselinePayload != null)
            PresetManager.ApplyPayloadInPlace(_cfg, _baselinePayload, PresetScopeMask.All);

        _cfg.ActivePresetName = _baselineActivePresetName;
        ConfigSanitizer.Bump();
        _clearDeferredSave();

        ExitInternal(restoreMainWindow: !silent && _restoreMainWindowOnExit);
        if (!silent)
            ShowToast("已取消并恢复编辑前状态");
        _log.Information("[FElvUI] Cancelled Global Edit Mode and rolled back changes.");
    }

    public void ToggleModuleEnabledInEdit(IUiRedrawModule module)
    {
        bool next = !module.IsEnabled;
        module.IsEnabled = next;
        module.PreviewModeIndex = next ? module.DefaultEditPreviewIndex : 0;
        HasUnsavedChanges = true;
        if (!next && InspectorModuleId == module.Id)
            CloseInspector();
    }

    public void OpenInspector(IUiRedrawModule module, Vector2 anchorScreen)
    {
        bool wasClosed = string.IsNullOrEmpty(InspectorModuleId);
        SelectedModuleId = module.Id;
        InspectorModuleId = module.Id;
        InspectorAnchorScreen = wasClosed ? anchorScreen : null;
        SetInspectorOpen?.Invoke(true);
    }

    public void SwitchInspectorTarget(IUiRedrawModule module)
    {
        SelectedModuleId = module.Id;
        InspectorModuleId = module.Id;
        InspectorAnchorScreen = null;
        SetInspectorOpen?.Invoke(true);
    }

    public void CloseInspector()
    {
        InspectorModuleId = null;
        InspectorAnchorScreen = null;
        SetInspectorOpen?.Invoke(false);
    }

    public IUiRedrawModule? FindModule(string? id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var m in _modules)
        {
            if (string.Equals(m.Id, id, StringComparison.Ordinal))
                return m;
        }
        return null;
    }

    public void ShowToast(string message, bool isError = false)
    {
        _toastText = message;
        _toastIsError = isError;
        _toastSw.Restart();
    }

    private void ExitInternal(bool restoreMainWindow)
    {
        foreach (var m in _modules)
            m.PreviewModeIndex = 0;

        _baselinePayload = null;
        SelectedModuleId = null;
        InspectorModuleId = null;
        InspectorAnchorScreen = null;
        HasUnsavedChanges = false;
        IsActive = false;

        SetInspectorOpen?.Invoke(false);
        SetEditWindowsOpen?.Invoke(false);
        if (restoreMainWindow)
            SetMainWindowOpen?.Invoke(true);
    }
}
