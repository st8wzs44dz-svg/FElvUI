global using System.Numerics; global using FElvUI.Core; global using Vector2 = System.Numerics.Vector2; global using Vector4 = System.Numerics.Vector4; using
System.Diagnostics; using System.Runtime.CompilerServices; using Dalamud.Game.ClientState.Conditions; using Dalamud.Interface.Windowing; using Dalamud.IoC;
using Dalamud.Plugin; using Dalamud.Plugin.Services; using FElvUI.Modules; using FElvUI.Modules.UnitFrames; using FElvUI.Ui; using
FFXIVClientStructs.FFXIV.Client.Game.Character; using FFXIVClientStructs.FFXIV.Client.Game.Control; using KamiToolKit; using KamiToolKit.Overlay.UiOverlay;
[assembly: InternalsVisibleTo("FElvUI.Verify")]
namespace FElvUI;
public sealed unsafe class Plugin : IDalamudPlugin {
    public string Name => "FElvUI"; [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!; [PluginService]
    internal static ICommandManager CommandManager { get; private set; } = null!; [PluginService] internal static IFramework Framework { get; private set; } =
    null!; [PluginService] internal static IClientState ClientState { get; private set; } = null!; [PluginService] internal static IObjectTable ObjectTable {
    get; private set; } = null!; [PluginService] internal static ICondition Condition { get; private set; } = null!; [PluginService] internal static
    IDataManager DataManager { get; private set; } = null!; [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!; [PluginService] internal static IPluginLog Log { get; private
    set; } = null!; private readonly Configuration _c; private readonly WindowSystem _ws = new("FElvUI"); private readonly UiTextureLibrary _tex; private
    readonly VanillaAddonHider _h; private readonly LatencyTracker _lat = new(); private readonly FrameCache _fc = new(); private readonly List<IUiRedrawModule>
    _m = []; private readonly GlobalEditSession _ed; private readonly Stopwatch _fsw = Stopwatch.StartNew(), _ssw = new(); private OverlayController? _oc;
    private bool _sp, _ni, _dis; public Plugin() { _c = PluginInterface.GetPluginConfig() as Configuration ?? new(); if (ConfigSanitizer.Migrate(_c))
    PluginInterface.SavePluginConfig(_c); JobPalette.ActiveScheme = _c.Theme.JobColorScheme; PresetManager.EnsureInitialized(_c); _tex = new(TextureProvider,
    Log); _h = new(AddonLifecycle, Log); var res = new ActionMetadataResolver(DataManager); MainConfigWindow? main = null; Action openSet = () => main!.IsOpen =
    true; NamePlateModule? np = null; var tcb = new TargetCastBarModule(_c.TargetCastBar, _tex, _h, res, Log, ReqSave, () => np?.WantsHideVanillaHudCastBar ==
    true); np = new(_c.NamePlates, _tex, _h, res, Log, ReqSave, () => tcb.WantsHideVanillaHudCastBar); _m.AddRange([ new PlayerCastBarModule(_c.PlayerCastBar,
    _tex, _h, res, Log, ReqSave), tcb, new UnitFrameModule(UnitFrameKind.Player, _c.PlayerFrame, _tex, _h, res, Log, ReqSave, openSet, _c.TargetFrame), new
    UnitFrameModule(UnitFrameKind.Target, _c.TargetFrame, _tex, _h, res, Log, ReqSave, openSet, _c.PlayerFrame), new UnitFrameModule(UnitFrameKind.FocusTarget,
    _c.FocusFrame, _tex, _h, res, Log, ReqSave, openSet), new PartyListModule(_c.PartyList, _tex, _h, res, Log, ReqSave, openSet), new
    EnemyListModule(_c.EnemyList, _tex, _h, res, Log, ReqSave), np]); _ed = new(_c, _m, Log, SaveNow, () => { _sp = false; _ssw.Stop(); }); var sh = new
    PresetShareModal(_c, _ed, SaveNow); var ov = new GlobalEditOverlayWindow(_m, _ed); var insp = new ModuleInspectorWindow(_c, _ed); var con = new
    GlobalEditConsoleWindow(_c, _m, _ed, sh); main = new(_c, _m, _ed, sh, _lat, ReqSave, SaveNow); _ed.SetMain = o => main.IsOpen = o; _ed.SetInsp = o =>
    insp.IsOpen = o; _ed.SetEdit = o => { ov.IsOpen = con.IsOpen = o; if (o) con.ResetPos(); else insp.IsOpen = sh.IsOpen = false; }; foreach (var w in new
    Window[] { ov, main, insp, con, sh }) _ws.AddWindow(w); CommandManager.AddHandler("/felvui", new((_, a) => { if (a.Trim().ToLowerInvariant() is "edit" or
    "move" or "preview") { if (_ed.IsActive) _ed.Cancel(); else _ed.Enter(false); } else if (_ed.IsActive) con.IsOpen = true; else main.Toggle(); }) {
    HelpMessage = "打开 FElvUI (/felvui edit 编辑模式)" }); PluginInterface.UiBuilder.Draw += _ws.Draw; PluginInterface.UiBuilder.OpenConfigUi += () => { if
    (_ed.IsActive) con.IsOpen = true; else main.IsOpen = true; }; PluginInterface.UiBuilder.OpenMainUi += () => { if (_ed.IsActive) con.IsOpen = true; else
    main.Toggle(); }; Framework.Update += OnUpdate; } private void ReqSave() { if (_ed.IsActive) { _ed.HasUnsaved = true; return; } _sp = true; _ssw.Restart();
    } private void SaveNow() { _sp = false; _ssw.Stop(); try { PresetManager.SyncActivePresetFromLive(_c); PluginInterface.SavePluginConfig(_c); } catch
    (Exception ex) { Log.Error(ex, "[FElvUI] Save failed."); } } private void OnUpdate(IFramework _) { if (_dis) return; float dt =
    Math.Clamp((float)_fsw.Elapsed.TotalSeconds, .001f, .1f); _fsw.Restart(); if (_sp && !_ed.IsActive && _ssw.ElapsedMilliseconds >= 250) SaveNow(); bool li =
    ClientState.IsLoggedIn; bool tr = li && (Condition[ConditionFlag.BetweenAreas] || Condition[ConditionFlag.BetweenAreas51]); if (!li || tr) { _lat.Reset();
    _fc.Reset(); if (_ni) { var t = new UiFrameContext(dt, null, null, null, false, false, true, 0, 0f, false, false, _c.Enabled, _fc); foreach (var m in _m)
    m.Update(in t); _h.Update(dt); } return; } if (!_ni) { _ni = true; VanillaHudLayoutSync.Rescue(Log); KamiToolKitLibrary.Initialize(PluginInterface,
    "FElvUI"); _tex.Initialize(); _oc = new(); foreach (var m in _m) m.Initialize(_oc); } _lat.Update(); var lp = ObjectTable.LocalPlayer is { Address: not 0 }
    l ? (Character*)l.Address : null; var ts = TargetSystem.Instance(); ushort terr = (ushort)ClientState.TerritoryType; _fc.BeginFrame(dt, terr,
    _c.PartyList.Enabled, _c.EnemyList.Enabled, _c.NamePlates.Enabled); bool cut = _c.Theme.HideInCutscenes && (Condition[ConditionFlag.OccupiedInCutSceneEvent]
    || Condition[ConditionFlag.WatchingCutscene] || Condition[ConditionFlag.WatchingCutscene78]); var ctx = new UiFrameContext(dt, lp, ts != null ?
    ts->GetTargetObject() : null, ts != null ? ts->FocusTarget : null, true, Condition[ConditionFlag.InCombat], cut || !_c.Enabled, lp != null ?
    lp->CharacterData.ClassJob : (byte)0, _lat.MeasuredLatencyMs, _lat.HasSample, _ed.IsActive, _c.Enabled, _fc); foreach (var m in _m) m.Update(in ctx);
    _h.Update(dt); } public void Dispose() { if (_dis) return; _dis = true; if (_ed.IsActive) _ed.Cancel(true); if (_sp) SaveNow(); Framework.Update -=
    OnUpdate; CommandManager.RemoveHandler("/felvui"); PluginInterface.UiBuilder.Draw -= _ws.Draw; _ws.RemoveAllWindows(); SafeNodeTeardown.DisposePlugin(_m,
    _oc, _tex, _h, _ni, Log); } }
