using System;
using System.Collections.Generic;
using System.Diagnostics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.EnemyList;
using FElvUI.Modules.NamePlates;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using FElvUI.Modules.TargetCastBar;
using FElvUI.Modules.UnitFrames;
using FElvUI.Ui;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit;
using KamiToolKit.Overlay.UiOverlay;

namespace FElvUI;

public sealed unsafe class Plugin : IDalamudPlugin
{
    public string Name => "FElvUI";
    private const string CommandName = "/felvui";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private readonly Configuration _cfg;
    private readonly WindowSystem _windowSystem = new("FElvUI");
    private readonly UiTextureLibrary _textureLibrary;
    private readonly VanillaAddonHider _addonHider;
    private readonly ActionMetadataResolver _metadataResolver;
    private readonly LatencyTracker _latencyTracker = new();
    private OverlayController? _overlayController;
    private readonly List<IUiRedrawModule> _modules = new();
    private readonly GlobalEditSession _editSession;
    private readonly GlobalEditOverlayWindow _editOverlayWindow;
    private readonly GlobalEditConsoleWindow _editConsoleWindow;
    private readonly ModuleInspectorWindow _inspectorWindow;
    private readonly PresetShareModal _shareModal;
    private readonly MainConfigWindow _configWindow;

    private readonly Stopwatch _frameSw = Stopwatch.StartNew();
    private bool _savePending;
    private readonly Stopwatch _saveDebounceSw = new();
    private bool _nativeInitialized;
    private bool _vanillaRescueDone;
    private bool _disposed;

    public Plugin()
    {
        _cfg = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        bool migrated = false;

        if (_cfg.Version < 2)
        {
            _cfg.PlayerCastBar.AnchorToVanillaHud = true;
            _cfg.PlayerCastBar.FollowVanillaHudScale = true;
            _cfg.PlayerCastBar.PreviewInHudLayout = true;
            _cfg.PlayerCastBar.Scale = 1.0f;
            _cfg.PlayerCastBar.OffsetX = 0f;
            _cfg.PlayerCastBar.OffsetY = 0f;
            _cfg.UnlockDragging = false;
            _cfg.Version = 2;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v2 (AnchorToVanillaHud=true, Scale=1.0).");
        }

        if (_cfg.Version < 3)
        {
            _cfg.PlayerFrame ??= UnitFrameConfig.CreatePlayerDefault();
            _cfg.TargetFrame ??= UnitFrameConfig.CreateTargetDefault();
            _cfg.FocusFrame ??= UnitFrameConfig.CreateFocusDefault();
            _cfg.Version = 3;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v3 (added Player/Target/Focus unit frames).");
        }

        if (_cfg.Version < 4)
        {
            _cfg.PartyList ??= PartyListConfig.CreateDefault();
            _cfg.Version = 4;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v4 (added PartyList).");
        }

        if (_cfg.Version < 5)
        {
            _cfg.Theme ??= new GlobalThemeConfig();
            _cfg.Version = 5;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v5 (added modern global theme presets & dark mode).");
        }

        if (_cfg.Version < 6)
        {
            _cfg.EnemyList ??= EnemyListConfig.CreateDefault();
            _cfg.Version = 6;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v6 (added EnemyList).");
        }

        if (_cfg.Version < 7)
        {
            _cfg.PartyList.ShowStatusStacks = false;
            _cfg.Version = 7;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v7 (use native stacked status icons by default).");
        }

        if (_cfg.Version < 8)
        {
            _cfg.NamePlates ??= NamePlateConfig.CreateDefault();
            var activePreset = ThemePresetCatalog.GetPreset(_cfg.Theme.ActivePreset);
            ThemePresetCatalog.ApplyToNamePlates(_cfg.NamePlates, activePreset, _cfg.Theme.ApplyBorderThicknessOnPreset);
            _cfg.NamePlates.DarkModeHealth = _cfg.Theme.DarkModeHealth;
            _cfg.Version = 8;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v8 (added Native NamePlates).");
        }

        if (_cfg.Version < 9)
        {
            _cfg.NamePlates ??= NamePlateConfig.CreateDefault();
            _cfg.NamePlates.FollowVanillaScale = true;
            _cfg.NamePlates.StatusIconSize = 22f;
            _cfg.NamePlates.StatusIconGap = 4f;
            _cfg.Version = 9;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v9 (NamePlate scale, marker, and status timer fixes).");
        }

        if (_cfg.Version < 10)
        {
            _cfg.NamePlates ??= NamePlateConfig.CreateDefault();
            _cfg.NamePlates.ShowTargetArrows = false;
            _cfg.NamePlates.HideVanillaTargetCastBar = true;
            _cfg.Version = 10;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v10 (hide native target castbar, remove side target bars).");
        }

        if (_cfg.Version < 11)
        {
            var activePreset = ThemePresetCatalog.GetPreset(_cfg.Theme.ActivePreset);
            _cfg.PartyList.ShowCastBar = true;
            _cfg.PartyList.CastBarStyle = PartyCastBarStyle.ReplaceMpBarBottom;
            _cfg.PartyList.CastBarFilter = PartyCastBarFilterMode.All;
            _cfg.PartyList.CastBarSkipSelf = true;
            _cfg.PartyList.CastBarNormalColor = activePreset.CastNormal;
            _cfg.PartyList.CastBarRaiseColor = activePreset.CastCompleted;
            _cfg.Version = 11;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v11 (added PartyList castbars sharing bottom MP slot).");
        }

        if (_cfg.Version < 12)
        {
            _cfg.EnemyList ??= EnemyListConfig.CreateDefault();
            _cfg.EnemyList.RowWidth = MathF.Max(_cfg.EnemyList.RowWidth, 200f);
            _cfg.EnemyList.ThreatIndicatorStyle = EnemyThreatIndicatorStyle.MinimalStrip;
            _cfg.EnemyList.LetterStyle = EnemyLetterStyle.BadgeSlot;
            _cfg.EnemyList.CastBarPlacement = EnemyCastBarPlacement.BelowBar;
            _cfg.EnemyList.ShowCastIcon = true;
            _cfg.EnemyList.CastBarHeight = 17f;
            _cfg.EnemyList.CastFontSize = 11;
            _cfg.Version = 12;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v12 (redesigned EnemyList with A~G letters, compact threat, and clear castbars).");
        }

        if (_cfg.Version < 13)
        {
            _cfg.NamePlates ??= NamePlateConfig.CreateDefault();
            _cfg.NamePlates.LayoutStyle = NamePlateLayoutStyle.FloatingHeader;
            _cfg.NamePlates.HpTextMode = NamePlateHpTextMode.ValueAndPercentParen;
            _cfg.NamePlates.Width = 172f;
            _cfg.NamePlates.Height = 12f;
            _cfg.NamePlates.HpFontSize = 11;
            _cfg.NamePlates.StatusIconSize = 20f;
            _cfg.NamePlates.StatusIconGap = 2f;
            _cfg.NamePlates.ShowTargetLetter = true;
            _cfg.Version = 13;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v13 (FloatingHeader NamePlates + native boxed A~G letters).");
        }

        if (_cfg.Version < 14)
        {
            _cfg.PartyList ??= PartyListConfig.CreateDefault();
            if (_cfg.PartyList.JobIconCrop < 0.10f)
                _cfg.PartyList.JobIconCrop = 0.11f;
            var eOther = _cfg.PartyList.EnmityOtherColor;
            if (MathF.Abs(eOther.X - 0.580f) < 0.02f && MathF.Abs(eOther.Y - 0.639f) < 0.02f)
                _cfg.PartyList.EnmityOtherColor = new System.Numerics.Vector4(0.945f, 0.961f, 0.980f, 1.0f);
            _cfg.Version = 14;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v14 (shield-contour status glow, PartyList icon crop & crisp enmity badge, native TargetSuffix A~Z letters).");
        }

        if (_cfg.Version < 15)
        {
            _cfg.TargetCastBar ??= TargetCastBarConfig.CreateDefault();
            var activePreset = ThemePresetCatalog.GetPreset(_cfg.Theme.ActivePreset);
            ThemePresetCatalog.ApplyToTargetCastBar(_cfg.TargetCastBar, activePreset, _cfg.Theme.ApplyBorderThicknessOnPreset);
            if (_cfg.PartyList.MaxNameChars == 12)
                _cfg.PartyList.MaxNameChars = 0;
            if (_cfg.EnemyList.MaxNameChars == 14)
                _cfg.EnemyList.MaxNameChars = 0;
            _cfg.Version = 15;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v15 (added TargetCastBar module, dynamic anti-truncation, expanded 6-font & size ranges).");
        }

        if (_cfg.Version < 16)
        {
            _cfg.NamePlates ??= NamePlateConfig.CreateDefault();
            _cfg.NamePlates.EnableEnemyPlates = true;
            _cfg.NamePlates.EnableFriendlyPartyPlates = true;
            _cfg.NamePlates.OnlyInCombat = true;
            _cfg.NamePlates.FriendlyStyle = FriendlyNamePlateStyle.NameOnlySmartBar;
            _cfg.Version = 16;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v16 (combat-only NamePlates default + ElvUI Friendly Party NamePlates).");
        }

        if (_cfg.Version < 17)
        {
            _cfg.PlayerCastBar.AnchorToVanillaHud = false;
            _cfg.PlayerCastBar.HasNormalizedPosition = false;
            _cfg.TargetCastBar.AnchorToVanillaHud = false;
            _cfg.TargetCastBar.HasNormalizedPosition = false;
            _cfg.PlayerFrame.AnchorToVanillaHud = false;
            _cfg.PlayerFrame.HasNormalizedPosition = false;
            _cfg.TargetFrame.AnchorToVanillaHud = false;
            _cfg.TargetFrame.HasNormalizedPosition = false;
            _cfg.FocusFrame.AnchorToVanillaHud = false;
            _cfg.FocusFrame.HasNormalizedPosition = false;
            _cfg.PartyList.AnchorToVanillaHud = false;
            _cfg.PartyList.HasNormalizedPosition = false;
            _cfg.EnemyList.AnchorToVanillaHud = false;
            _cfg.EnemyList.HasNormalizedPosition = false;
            _cfg.Version = 17;
            migrated = true;
            Log.Information("[FElvUI] Migrated configuration to v17 (fully decoupled normalized FElvUI layout; zero writes to native ADDON.DAT).");
        }

        if (migrated)
            PluginInterface.SavePluginConfig(_cfg);

        JobPalette.ActiveScheme = _cfg.Theme.JobColorScheme;
        PresetManager.EnsureInitialized(_cfg);

        _textureLibrary = new UiTextureLibrary(TextureProvider, Log);
        _addonHider = new VanillaAddonHider(AddonLifecycle, Log);
        _metadataResolver = new ActionMetadataResolver(DataManager);

        Action openSettings = () => _configWindow!.IsOpen = true;

        var playerCastBarModule = new PlayerCastBarModule(
            _cfg.PlayerCastBar,
            _textureLibrary,
            _addonHider,
            _metadataResolver,
            Log,
            RequestSaveConfig);
        _modules.Add(playerCastBarModule);

        NamePlateModule? namePlateModule = null;
        var targetCastBarModule = new TargetCastBarModule(
            _cfg.TargetCastBar,
            _textureLibrary,
            _addonHider,
            ObjectTable,
            _metadataResolver,
            Log,
            RequestSaveConfig,
            () => namePlateModule?.WantsHideVanillaHudCastBar == true);
        _modules.Add(targetCastBarModule);

        var playerFrameModule = new UnitFrameModule(
            UnitFrameKind.Player,
            _cfg.PlayerFrame,
            _textureLibrary,
            _addonHider,
            ObjectTable,
            _metadataResolver,
            Log,
            RequestSaveConfig,
            openSettings,
            peerConfig: _cfg.TargetFrame);
        _modules.Add(playerFrameModule);

        var targetFrameModule = new UnitFrameModule(
            UnitFrameKind.Target,
            _cfg.TargetFrame,
            _textureLibrary,
            _addonHider,
            ObjectTable,
            _metadataResolver,
            Log,
            RequestSaveConfig,
            openSettings,
            peerConfig: _cfg.PlayerFrame);
        _modules.Add(targetFrameModule);

        var focusFrameModule = new UnitFrameModule(
            UnitFrameKind.FocusTarget,
            _cfg.FocusFrame,
            _textureLibrary,
            _addonHider,
            ObjectTable,
            _metadataResolver,
            Log,
            RequestSaveConfig,
            openSettings);
        _modules.Add(focusFrameModule);

        var partyListModule = new PartyListModule(
            _cfg.PartyList,
            _textureLibrary,
            _addonHider,
            _metadataResolver,
            Log,
            RequestSaveConfig,
            openSettings);
        _modules.Add(partyListModule);

        var enemyListModule = new EnemyListModule(
            _cfg.EnemyList,
            _textureLibrary,
            _addonHider,
            ObjectTable,
            _metadataResolver,
            Log,
            RequestSaveConfig);
        _modules.Add(enemyListModule);

        namePlateModule = new NamePlateModule(
            _cfg.NamePlates,
            _textureLibrary,
            _addonHider,
            ObjectTable,
            _metadataResolver,
            Log,
            RequestSaveConfig,
            () => targetCastBarModule.WantsHideVanillaHudCastBar);
        _modules.Add(namePlateModule);

        _editSession = new GlobalEditSession(
            _cfg,
            _modules,
            Log,
            SaveConfigImmediate,
            ClearDeferredSave);

        _shareModal = new PresetShareModal(
            _cfg,
            _editSession,
            SaveConfigImmediate);

        _editOverlayWindow = new GlobalEditOverlayWindow(
            _modules,
            _editSession);

        _inspectorWindow = new ModuleInspectorWindow(_cfg, _editSession);

        _editConsoleWindow = new GlobalEditConsoleWindow(
            _cfg,
            _modules,
            _editSession,
            _shareModal);

        _configWindow = new MainConfigWindow(
            _cfg,
            _modules,
            _editSession,
            _shareModal,
            _latencyTracker,
            RequestSaveConfig,
            SaveConfigImmediate);

        _editSession.SetMainWindowOpen = open => _configWindow.IsOpen = open;
        _editSession.SetInspectorOpen = open => _inspectorWindow.IsOpen = open;
        _editSession.SetEditWindowsOpen = open =>
        {
            _editOverlayWindow.IsOpen = open;
            _editConsoleWindow.IsOpen = open;
            if (open)
                _editConsoleWindow.ResetPosition();
            else
            {
                _inspectorWindow.IsOpen = false;
                _shareModal.IsOpen = false;
            }
        };

        // Add overlay BEFORE floating inspector/console/share modal so z-order stays clean.
        _windowSystem.AddWindow(_editOverlayWindow);
        _windowSystem.AddWindow(_configWindow);
        _windowSystem.AddWindow(_inspectorWindow);
        _windowSystem.AddWindow(_editConsoleWindow);
        _windowSystem.AddWindow(_shareModal);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "打开 FElvUI 设置，使用 /felvui edit 进入全局编辑模式",
        });

        PluginInterface.UiBuilder.Draw += _windowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi += OnOpenConfigUi;
        PluginInterface.UiBuilder.OpenMainUi += OnOpenMainUi;

        Framework.Update += OnFrameworkUpdate;

        Log.Information("[FElvUI] Loaded (native UI layer initialization deferred to main Framework thread upon login).");
    }

    private void EnsureNativeInitialized()
    {
        if (_nativeInitialized || _disposed) return;
        _nativeInitialized = true;

        if (!_vanillaRescueDone)
        {
            _vanillaRescueDone = true;
            VanillaHudLayoutSync.RescueOutOfBoundsVanillaEntries(Log);
        }

        KamiToolKitLibrary.Initialize(PluginInterface, "FElvUI");
        _textureLibrary.Initialize();
        _overlayController = new OverlayController();

        foreach (var module in _modules)
            module.Initialize(_overlayController);

        Log.Information($"[FElvUI] Native UI layer initialized on Framework thread ({_modules.Count} modules + UiTextureLibrary + OverlayController).");
    }

    private void OnCommand(string command, string args)
    {
        string trimmed = args.Trim().ToLowerInvariant();
        if (trimmed is "edit" or "move" or "preview")
        {
            if (_editSession.IsActive)
                _editSession.Cancel();
            else
                _editSession.Enter(restoreMainWindowOnExit: false);
            return;
        }

        if (_editSession.IsActive)
        {
            _editConsoleWindow.IsOpen = true;
            return;
        }
        _configWindow.Toggle();
    }

    private void OnOpenConfigUi()
    {
        if (_editSession.IsActive) { _editConsoleWindow.IsOpen = true; return; }
        _configWindow.IsOpen = true;
    }

    private void OnOpenMainUi()
    {
        if (_editSession.IsActive) { _editConsoleWindow.IsOpen = true; return; }
        _configWindow.Toggle();
    }

    private void RequestSaveConfig()
    {
        if (_editSession.IsActive)
        {
            _editSession.HasUnsavedChanges = true;
            return;
        }
        _savePending = true;
        _saveDebounceSw.Restart();
    }

    private void ClearDeferredSave()
    {
        _savePending = false;
        _saveDebounceSw.Stop();
    }

    private void SaveConfigImmediate()
    {
        _savePending = false;
        _saveDebounceSw.Stop();
        try
        {
            PresetManager.SyncActivePresetFromLive(_cfg);
            PluginInterface.SavePluginConfig(_cfg);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FElvUI] Failed to save plugin configuration.");
        }
    }

    private void FlushSaveConfig()
    {
        if (!_savePending || _editSession.IsActive) return;
        SaveConfigImmediate();
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        if (_disposed) return;

        float dt = Math.Clamp((float)_frameSw.Elapsed.TotalSeconds, 0.001f, 0.1f);
        _frameSw.Restart();

        if (_savePending && _saveDebounceSw.ElapsedMilliseconds >= 250)
            FlushSaveConfig();

        bool isLoggedIn = ClientState.IsLoggedIn;
        bool inTransition = isLoggedIn && (
            Condition[ConditionFlag.BetweenAreas] ||
            Condition[ConditionFlag.BetweenAreas51]);

        if (!isLoggedIn || inTransition)
        {
            _latencyTracker.Reset();
            if (_nativeInitialized)
            {
                var transitionCtx = new UiFrameContext(
                    deltaTime: dt,
                    localPlayer: null,
                    target: null,
                    focusTarget: null,
                    isLoggedIn: false,
                    inCombat: false,
                    hideGlobalUi: true,
                    unlockDragging: false,
                    isHudLayoutOpen: false,
                    jobId: 0,
                    measuredLatencyMs: 0f,
                    hasMeasuredLatency: false,
                    territoryType: 0,
                    isGlobalEditMode: false,
                    pluginEnabled: _cfg.Enabled);
                foreach (var module in _modules)
                    module.Update(transitionCtx);
                _addonHider.Update();
            }
            return;
        }

        EnsureNativeInitialized();

        bool inCutscene = _cfg.Theme.HideInCutscenes && (
            Condition[ConditionFlag.OccupiedInCutSceneEvent] ||
            Condition[ConditionFlag.WatchingCutscene] ||
            Condition[ConditionFlag.WatchingCutscene78]);

        bool hideGlobalUi = inCutscene || !_cfg.Enabled;

        Character* playerPtr = null;
        GameObject* targetPtr = null;
        GameObject* focusPtr = null;
        byte jobId = 0;

        if (isLoggedIn)
        {
            _latencyTracker.Update();
            var local = ObjectTable.LocalPlayer;
            if (local != null && local.Address != 0)
            {
                playerPtr = (Character*)local.Address;
                jobId = playerPtr->CharacterData.ClassJob;
            }

            var ts = TargetSystem.Instance();
            if (ts != null)
            {
                targetPtr = ts->GetTargetObject();
                focusPtr = ts->FocusTarget;
            }
        }
        else
        {
            _latencyTracker.Reset();
        }

        bool isHudLayoutOpen = isLoggedIn && VanillaHudAnchor.IsHudLayoutOpen();

        var ctx = new UiFrameContext(
            deltaTime: dt,
            localPlayer: playerPtr,
            target: targetPtr,
            focusTarget: focusPtr,
            isLoggedIn: isLoggedIn,
            inCombat: isLoggedIn && Condition[ConditionFlag.InCombat],
            hideGlobalUi: hideGlobalUi,
            unlockDragging: _cfg.UnlockDragging,
            isHudLayoutOpen: isHudLayoutOpen,
            jobId: jobId,
            measuredLatencyMs: _latencyTracker.MeasuredLatencyMs,
            hasMeasuredLatency: _latencyTracker.HasSample,
            territoryType: isLoggedIn ? (ushort)ClientState.TerritoryType : (ushort)0,
            isGlobalEditMode: _editSession.IsActive,
            pluginEnabled: _cfg.Enabled);

        foreach (var module in _modules)
        {
            module.Update(ctx);
        }

        _addonHider.Update();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_editSession.IsActive)
            _editSession.Cancel(silent: true);

        FlushSaveConfig();

        Framework.Update -= OnFrameworkUpdate;
        CommandManager.RemoveHandler(CommandName);

        PluginInterface.UiBuilder.Draw -= _windowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi -= OnOpenConfigUi;
        PluginInterface.UiBuilder.OpenMainUi -= OnOpenMainUi;

        _windowSystem.RemoveAllWindows();

        // Strict reverse teardown:
        // 1) Synchronously unbind procedural KernelTexture* & detach owned OverlayNodes from KTK_Overlay_*
        var trackedNodes = new HashSet<nint>();
        if (_nativeInitialized)
        {
            try
            {
                SafeNodeTeardown.PrepareModulesForDispose(_modules, _textureLibrary, trackedNodes, Log);
            }
            catch (Exception ex)
            {
                Log.Warning($"[FElvUI] Pre-dispose node cleanup warning: {ex.Message}");
            }
        }

        // 2) Dispose modules -> overlayController -> addonHider -> textureLibrary -> KamiToolKit
        foreach (var module in _modules)
        {
            try { module.Dispose(); }
            catch (Exception ex) { Log.Warning($"[FElvUI] Module dispose warning ({module.Id}): {ex.Message}"); }
        }
        _modules.Clear();

        if (_nativeInitialized)
            _overlayController?.Dispose();
        _addonHider.Dispose();
        if (_nativeInitialized)
        {
            _textureLibrary.Dispose();
            KamiToolKitLibrary.Dispose();

            // 3) Restore shared KTK_Overlay VirtualTables & sanitize any surviving tracked nodes
            try
            {
                SanitizeSharedOverlayVirtualTables();
                SafeNodeTeardown.SanitizeSurvivingOverlayNodes(trackedNodes, Log);
            }
            catch (Exception ex)
            {
                Log.Warning($"[FElvUI] Failed to sanitize shared overlay VirtualTables/nodes: {ex.Message}");
            }
        }

        Log.Information("[FElvUI] Disposed cleanly.");
    }

    private static void SanitizeSharedOverlayVirtualTables()
    {
        var mgr = RaptureAtkUnitManager.Instance();
        var nativeVtable = AtkUnitBase.StaticVirtualTablePointer;
        if (mgr == null || nativeVtable == null) return;

        ReadOnlySpan<string> overlayNames =
        [
            "KTK_Overlay_Back",
            "KTK_Overlay_Middle",
            "KTK_Overlay_Higher",
            "KTK_Overlay_Front",
        ];

        int restored = 0;
        foreach (var name in overlayNames)
        {
            for (int index = 1; index <= 2; index++)
            {
                var addon = mgr->GetAddonByName(name, index);
                if (addon != null && addon->VirtualTable != nativeVtable)
                {
                    // Restore native VTable without freeing the old heap copy (may belong to another plugin's KamiToolKit instance).
                    addon->VirtualTable = nativeVtable;
                    restored++;
                }
            }
        }

        Log.Information($"[FElvUI] Sanitized shared KTK_Overlay VirtualTables: restored={restored}.");
    }
}
