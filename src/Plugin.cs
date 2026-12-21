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
    private readonly OverlayController _overlayController;
    private readonly List<IUiRedrawModule> _modules = new();
    private readonly MainConfigWindow _configWindow;

    private readonly Stopwatch _frameSw = Stopwatch.StartNew();
    private bool _savePending;
    private readonly Stopwatch _saveDebounceSw = new();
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

        if (migrated)
            PluginInterface.SavePluginConfig(_cfg);

        JobPalette.ActiveScheme = _cfg.Theme.JobColorScheme;

        KamiToolKitLibrary.Initialize(PluginInterface, "FElvUI");

        _textureLibrary = new UiTextureLibrary(TextureProvider, Log);
        _textureLibrary.Initialize();

        _addonHider = new VanillaAddonHider(AddonLifecycle, Log);
        _metadataResolver = new ActionMetadataResolver(DataManager);
        _overlayController = new OverlayController();

        Action openSettings = () => _configWindow!.IsOpen = true;

        var playerCastBarModule = new PlayerCastBarModule(
            _cfg.PlayerCastBar,
            _textureLibrary,
            _addonHider,
            _metadataResolver,
            Log,
            RequestSaveConfig);
        playerCastBarModule.Initialize(_overlayController);
        _modules.Add(playerCastBarModule);

        var playerFrameModule = new UnitFrameModule(
            UnitFrameKind.Player,
            _cfg.PlayerFrame,
            _textureLibrary,
            _addonHider,
            ObjectTable,
            _metadataResolver,
            Log,
            RequestSaveConfig,
            openSettings);
        playerFrameModule.Initialize(_overlayController);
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
            openSettings);
        targetFrameModule.Initialize(_overlayController);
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
        focusFrameModule.Initialize(_overlayController);
        _modules.Add(focusFrameModule);

        var partyListModule = new PartyListModule(
            _cfg.PartyList,
            _textureLibrary,
            _addonHider,
            _metadataResolver,
            Log,
            RequestSaveConfig,
            openSettings);
        partyListModule.Initialize(_overlayController);
        _modules.Add(partyListModule);

        var enemyListModule = new EnemyListModule(
            _cfg.EnemyList,
            _textureLibrary,
            _addonHider,
            ObjectTable,
            _metadataResolver,
            Log,
            RequestSaveConfig);
        enemyListModule.Initialize(_overlayController);
        _modules.Add(enemyListModule);

        var namePlateModule = new NamePlateModule(
            _cfg.NamePlates,
            _textureLibrary,
            _addonHider,
            ObjectTable,
            _metadataResolver,
            Log,
            RequestSaveConfig);
        namePlateModule.Initialize(_overlayController);
        _modules.Add(namePlateModule);

        _configWindow = new MainConfigWindow(
            _cfg,
            _modules,
            playerCastBarModule,
            _latencyTracker,
            RequestSaveConfig);
        _windowSystem.AddWindow(_configWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo((_, _) => _configWindow.Toggle())
        {
            HelpMessage = "打开或关闭 FElvUI 系统界面重绘设置",
        });

        PluginInterface.UiBuilder.Draw += _windowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi += OnOpenConfigUi;
        PluginInterface.UiBuilder.OpenMainUi += OnOpenMainUi;

        Framework.Update += OnFrameworkUpdate;

        Log.Information("[FElvUI] Initialized (CastBar + Player/Target/Focus UnitFrames + PartyList + EnemyList + NamePlates + Global Themes).");
    }

    private void OnOpenConfigUi() => _configWindow.IsOpen = true;
    private void OnOpenMainUi() => _configWindow.Toggle();

    private void RequestSaveConfig()
    {
        _savePending = true;
        _saveDebounceSw.Restart();
    }

    private void FlushSaveConfig()
    {
        if (!_savePending) return;
        _savePending = false;
        _saveDebounceSw.Stop();
        try
        {
            PluginInterface.SavePluginConfig(_cfg);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FElvUI] Failed to save plugin configuration.");
        }
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        if (_disposed) return;

        float dt = Math.Clamp((float)_frameSw.Elapsed.TotalSeconds, 0.001f, 0.1f);
        _frameSw.Restart();

        if (_savePending && _saveDebounceSw.ElapsedMilliseconds >= 250)
            FlushSaveConfig();

        bool isLoggedIn = ClientState.IsLoggedIn;
        bool inCutscene = _cfg.Theme.HideInCutscenes && (
            Condition[ConditionFlag.OccupiedInCutSceneEvent] ||
            Condition[ConditionFlag.WatchingCutscene] ||
            Condition[ConditionFlag.WatchingCutscene78] ||
            Condition[ConditionFlag.BetweenAreas] ||
            Condition[ConditionFlag.BetweenAreas51]);

        bool hideGlobalUi = !isLoggedIn || inCutscene || !_cfg.Enabled;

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
            hasMeasuredLatency: _latencyTracker.HasSample);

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
        try
        {
            SafeNodeTeardown.PrepareModulesForDispose(_modules, _textureLibrary, trackedNodes, Log);
        }
        catch (Exception ex)
        {
            Log.Warning($"[FElvUI] Pre-dispose node cleanup warning: {ex.Message}");
        }

        // 2) Dispose modules -> overlayController -> addonHider -> textureLibrary -> KamiToolKit
        foreach (var module in _modules)
        {
            try { module.Dispose(); }
            catch (Exception ex) { Log.Warning($"[FElvUI] Module dispose warning ({module.Id}): {ex.Message}"); }
        }
        _modules.Clear();

        _overlayController.Dispose();
        _addonHider.Dispose();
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
