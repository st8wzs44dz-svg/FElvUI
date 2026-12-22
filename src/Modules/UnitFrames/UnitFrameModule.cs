using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.PlayerCastBar;
using KamiToolKit.Overlay.UiOverlay;

namespace FElvUI.Modules.UnitFrames;

internal sealed class UnitFrameModule : IUiRedrawModule
{
    private readonly UnitFrameKind _kind;
    private readonly UnitFrameConfig _cfg;
    private readonly UnitFrameConfig? _peerCfg;
    private readonly UiTextureLibrary _textures;
    private readonly VanillaAddonHider _addonHider;
    private readonly IObjectTable _objectTable;
    private readonly ActionMetadataResolver _resolver;
    private readonly IPluginLog _log;
    private readonly Action _saveConfig;
    private readonly Action _openSettings;
    private readonly UnitFrameState _state;

    private OverlayController? _overlayController;
    private ElvUnitFrameNode? _node;
    private CastOverlayLayerOption _activeLayer;
    private string _currentHiddenAddon = string.Empty;
    private float _newTickInput = 10f;
    private bool _disposed;

    public UnitFrameKind Kind => _kind;
    public string Id { get; }
    public string DisplayName { get; }
    public string Category => "血条与框体";
    public OverlayNode? RootOverlayNode => _node;

    public bool IsEnabled
    {
        get => _cfg.Enabled;
        set
        {
            if (_cfg.Enabled == value) return;
            _cfg.Enabled = value;
            UpdateVanillaHideState(false);
            _saveConfig();
        }
    }

    public UnitFramePreviewMode PreviewMode { get; set; } = UnitFramePreviewMode.Off;

    private static readonly string[] PreviewLabels =
    [
        "关闭",
        "普通状态",
        "护盾与残影",
        "低血量警示",
        "无敌 / 死而不僵",
    ];

    public string[] PreviewModeLabels => PreviewLabels;
    public int PreviewModeIndex
    {
        get => (int)PreviewMode;
        set => PreviewMode = (UnitFramePreviewMode)Math.Clamp(value, 0, PreviewLabels.Length - 1);
    }
    public int DefaultEditPreviewIndex => _kind == UnitFrameKind.Player
        ? (int)UnitFramePreviewMode.OvershieldAndTrail
        : (int)UnitFramePreviewMode.Normal;
    public bool SupportsHudPositionEdit => true;
    public string? PositionEditHint => null;

    public bool TryGetEditScreenRect(out Vector2 topLeftScreen, out Vector2 sizeScreen)
        => VanillaHudAnchor.TryGetOverlayScreenRect(_node, out topLeftScreen, out sizeScreen);

    public void ApplyEditDragDelta(Vector2 deltaScreen)
    {
        VanillaHudAnchor.GetViewportSize(out float vpW, out float vpH);
        _cfg.AnchorToVanillaHud = false;
        _cfg.HasNormalizedPosition = true;
        _cfg.NormX = Math.Clamp(_cfg.NormX + deltaScreen.X / MathF.Max(1f, vpW), 0.01f, 0.99f);
        _cfg.NormY = Math.Clamp(_cfg.NormY + deltaScreen.Y / MathF.Max(1f, vpH), 0.01f, 0.99f);
    }

    private static readonly string[] NamePosLabels = ["悬浮于血条正上方", "内置于血条左侧"];
    private static readonly string[] LayerLabels = ["游戏界面后方", "游戏界面上方"];
    private static readonly string[] FontLabels = PlayerCastBarConfig.FontChoiceLabels;
    private static readonly string[] TargetAnchorLabels =
    [
        "自动检测",
        "分开显示",
        "合并显示",
    ];
    private static readonly string[] HpFormatLabels =
    [
        "精确数值 | 百分比",
        "缩写数值 | 百分比",
        "仅百分比",
        "当前 / 最大值",
        "仅当前值",
    ];

    public UnitFrameModule(
        UnitFrameKind kind,
        UnitFrameConfig cfg,
        UiTextureLibrary textures,
        VanillaAddonHider addonHider,
        IObjectTable objectTable,
        ActionMetadataResolver resolver,
        IPluginLog log,
        Action saveConfig,
        Action openSettings,
        UnitFrameConfig? peerConfig = null)
    {
        _kind = kind;
        _cfg = cfg;
        _peerCfg = peerConfig;
        _textures = textures;
        _addonHider = addonHider;
        _objectTable = objectTable;
        _resolver = resolver;
        _log = log;
        _saveConfig = saveConfig;
        _openSettings = openSettings;
        _state = new UnitFrameState(kind);
        _activeLayer = cfg.OverlayLayer;

        Id = kind switch
        {
            UnitFrameKind.Target => "target_frame",
            UnitFrameKind.FocusTarget => "focus_frame",
            _ => "player_frame",
        };
        DisplayName = kind switch
        {
            UnitFrameKind.Target => "目标血条",
            UnitFrameKind.FocusTarget => "焦点目标",
            _ => "玩家血条",
        };
    }

    public void Initialize(OverlayController overlayController)
    {
        _overlayController = overlayController;
        _node = new ElvUnitFrameNode(_kind, _cfg, _textures, _saveConfig, _openSettings, _log);
        _activeLayer = _cfg.OverlayLayer;
        _overlayController.AddNode(_node);
        UpdateVanillaHideState(true);
    }

    public void Update(in UiFrameContext ctx)
    {
        if (_disposed || _node == null) return;

        string targetAddonName = ResolveVanillaAddonName();
        bool shouldHideVanilla = ctx.PluginEnabled && _cfg.Enabled && _cfg.HideVanillaHud && ctx.IsLoggedIn;
        if (!string.Equals(_currentHiddenAddon, targetAddonName, StringComparison.Ordinal))
        {
            if (!string.IsNullOrEmpty(_currentHiddenAddon))
                _addonHider.SetHidden(_currentHiddenAddon, false);
            _currentHiddenAddon = targetAddonName;
        }
        _addonHider.SetHidden(targetAddonName, shouldHideVanilla);

        if (_cfg.OverlayLayer != _activeLayer && _overlayController != null)
        {
            _activeLayer = _cfg.OverlayLayer;
            _node.SetOverlayLayer(PlayerCastBarNode.ToOverlayLayer(_activeLayer));
            _overlayController.RemoveNode(_node);
            _overlayController.AddNode(_node);
        }

        if (!_cfg.Enabled || !ctx.IsLoggedIn || ctx.HideGlobalUi)
        {
            VanillaHudAnchor.SetOverlayVisible(_node, false);
            return;
        }

        if (!_cfg.HasNormalizedPosition && ctx.IsLoggedIn)
        {
            if (VanillaHudAnchor.TryReadVanillaNormalizedPosition(targetAddonName, useCenter: true, out float nx, out float ny))
            {
                _cfg.NormX = nx;
                _cfg.NormY = ny;
            }
            _cfg.AnchorToVanillaHud = false;
            _cfg.HasNormalizedPosition = true;
            _saveConfig();
        }

        var vanillaAnchor = VanillaHudAnchor.Resolve(targetAddonName);
        var snapshot = _state.Update(_cfg, ctx, _objectTable, _resolver, PreviewMode);
        _node.ApplySnapshot(snapshot, false, vanillaAnchor, targetAddonName, ctx.IsGlobalEditMode);
    }

    private string ResolveVanillaAddonName() => _kind switch
    {
        UnitFrameKind.FocusTarget => "_FocusTargetInfo",
        UnitFrameKind.Target => _cfg.TargetAnchorMode switch
        {
            TargetVanillaAnchorMode.SplitMainTarget => "_TargetInfoMainTarget",
            TargetVanillaAnchorMode.CombinedTargetInfo => "_TargetInfo",
            _ => VanillaHudAnchor.IsAddonLoaded("_TargetInfoMainTarget") ? "_TargetInfoMainTarget" : "_TargetInfo",
        },
        _ => "_ParameterWidget",
    };

    private void UpdateVanillaHideState(bool isLoggedIn)
    {
        string name = ResolveVanillaAddonName();
        if (!string.Equals(_currentHiddenAddon, name, StringComparison.Ordinal))
        {
            if (!string.IsNullOrEmpty(_currentHiddenAddon))
                _addonHider.SetHidden(_currentHiddenAddon, false);
            _currentHiddenAddon = name;
        }
        _addonHider.SetHidden(name, _cfg.Enabled && _cfg.HideVanillaHud && isLoggedIn);
    }

    public void ResetDefaults()
    {
        var def = UnitFrameConfig.CreateDefaultForKind(_kind);
        _cfg.Enabled = def.Enabled;
        _cfg.HideVanillaHud = def.HideVanillaHud;
        _cfg.AnchorToVanillaHud = false;
        _cfg.FollowVanillaHudScale = def.FollowVanillaHudScale;
        _cfg.PreviewInHudLayout = def.PreviewInHudLayout;
        _cfg.NormX = def.NormX;
        _cfg.NormY = def.NormY;
        _cfg.HasNormalizedPosition = true;
        _cfg.TargetAnchorMode = def.TargetAnchorMode;
        _cfg.OffsetX = def.OffsetX;
        _cfg.OffsetY = def.OffsetY;
        _cfg.X = def.X;
        _cfg.Y = def.Y;
        _cfg.Width = def.Width;
        _cfg.Height = def.Height;
        _cfg.Scale = def.Scale;
        _cfg.OverlayLayer = def.OverlayLayer;

        _cfg.BorderThickness = def.BorderThickness;
        _cfg.BorderColor = def.BorderColor;
        _cfg.BackgroundColor = def.BackgroundColor;
        _cfg.BarTexture = def.BarTexture;

        _cfg.DarkModeHealth = def.DarkModeHealth;
        _cfg.DarkHealthFillColor = def.DarkHealthFillColor;
        _cfg.UseJobColorForPlayers = def.UseJobColorForPlayers;
        _cfg.CustomPlayerColor = def.CustomPlayerColor;
        _cfg.HostileColor = def.HostileColor;
        _cfg.NeutralColor = def.NeutralColor;
        _cfg.FriendlyNpcColor = def.FriendlyNpcColor;
        _cfg.DeadColor = def.DeadColor;

        _cfg.ShowResourceBar = def.ShowResourceBar;
        _cfg.ResourceBarHeight = def.ResourceBarHeight;
        _cfg.AutoCollapseNonMpJobs = def.AutoCollapseNonMpJobs;
        _cfg.ShowResourceText = def.ShowResourceText;
        _cfg.MpColor = def.MpColor;
        _cfg.GpColor = def.GpColor;
        _cfg.CpColor = def.CpColor;

        _cfg.ShowShieldBar = def.ShowShieldBar;
        _cfg.ShieldColor = def.ShieldColor;
        _cfg.ShieldEdgeColor = def.ShieldEdgeColor;
        _cfg.ShowShieldPercentInHpText = def.ShowShieldPercentInHpText;

        _cfg.ShowDamageTrail = def.ShowDamageTrail;
        _cfg.DamageTrailSpeed = def.DamageTrailSpeed;
        _cfg.DamageTrailColor = def.DamageTrailColor;

        _cfg.EnableLowHpAlert = def.EnableLowHpAlert;
        _cfg.LowHpThresholdPct = def.LowHpThresholdPct;
        _cfg.LowHpBorderColor = def.LowHpBorderColor;
        _cfg.EnableInvulnHighlight = def.EnableInvulnHighlight;
        _cfg.InvulnBorderColor = def.InvulnBorderColor;
        _cfg.WalkingDeadBorderColor = def.WalkingDeadBorderColor;

        _cfg.NamePosition = def.NamePosition;
        _cfg.ShowName = def.ShowName;
        _cfg.ShowEnemyIcon = def.ShowEnemyIcon;
        _cfg.ShowLevelAndJob = def.ShowLevelAndJob;
        _cfg.NameFont = def.NameFont;
        _cfg.NameFontSize = def.NameFontSize;
        _cfg.NameColor = def.NameColor;
        _cfg.NameOutlineColor = def.NameOutlineColor;

        _cfg.ShowHpText = def.ShowHpText;
        _cfg.HpTextFormat = def.HpTextFormat;
        _cfg.PercentDecimals = def.PercentDecimals;
        _cfg.HpFont = def.HpFont;
        _cfg.HpFontSize = def.HpFontSize;
        _cfg.HpColor = def.HpColor;
        _cfg.HpOutlineColor = def.HpOutlineColor;

        _cfg.ShowDistance = def.ShowDistance;
        _cfg.DistanceAlertYalms = def.DistanceAlertYalms;
        _cfg.DistanceNormalColor = def.DistanceNormalColor;
        _cfg.DistanceOutOfRangeColor = def.DistanceOutOfRangeColor;

        _cfg.ShowTargetOfTarget = def.ShowTargetOfTarget;
        _cfg.TotWidth = def.TotWidth;
        _cfg.TotHeight = def.TotHeight;

        _cfg.ShowThresholdTicks = def.ShowThresholdTicks;
        _cfg.ThresholdTickPercents = def.ThresholdTickPercents;
        _cfg.ThresholdTickColor = def.ThresholdTickColor;

        _cfg.ShowEmbeddedCastBar = def.ShowEmbeddedCastBar;
        _cfg.EmbeddedCastBarHeight = def.EmbeddedCastBarHeight;
        _cfg.EmbeddedCastBarColor = def.EmbeddedCastBarColor;
        _cfg.EmbeddedCastInterruptibleColor = def.EmbeddedCastInterruptibleColor;

        _cfg.EnableInteraction = def.EnableInteraction;
        _cfg.EnableNativeContextMenu = def.EnableNativeContextMenu;
        _cfg.EnableMouseOverTarget = def.EnableMouseOverTarget;
        _cfg.ShowOutOfCombat = def.ShowOutOfCombat;

        _state.Reset();
        _saveConfig();
    }

    public void DrawSettings()
    {
        bool changed = false;

        if (ImGui.BeginTabBar($"UnitFrameTabs_{Id}"))
        {
            if (ImGui.BeginTabItem("基础布局"))
            {
                changed |= DrawLayoutTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("外观与配色"))
            {
                changed |= DrawAppearanceTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("护盾与机制"))
            {
                changed |= DrawMechanicsTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("文字排版"))
            {
                changed |= DrawTypographyTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("交互与专属"))
            {
                changed |= DrawExtrasTab();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }

        if (changed)
            _saveConfig();
    }

    private bool DrawLayoutTab()
    {
        bool c = false;

        bool hideVanilla = _cfg.HideVanillaHud;
        if (ImGui.Checkbox("隐藏原版框体", ref hideVanilla)) { _cfg.HideVanillaHud = hideVanilla; c = true; }

        bool showOoc = _cfg.ShowOutOfCombat;
        if (ImGui.Checkbox("脱战时依然显示", ref showOoc)) { _cfg.ShowOutOfCombat = showOoc; c = true; }

        if (_kind == UnitFrameKind.Target)
        {
            int am = (int)_cfg.TargetAnchorMode;
            ImGui.SetNextItemWidth(320f);
            if (ImGui.Combo("原版目标框体锚点", ref am, TargetAnchorLabels, TargetAnchorLabels.Length))
            {
                _cfg.TargetAnchorMode = (TargetVanillaAnchorMode)am;
                c = true;
            }
            ImGui.TextDisabled("提示：建议在游戏「界面设置」中开启分开显示目标信息，以完整保留原版 Buff/Debuff 和目标咏唱条。");
        }

        ImGui.Separator();
        ImGui.TextUnformatted("定位模式与尺寸");

        bool followScale = _cfg.FollowVanillaHudScale;
        if (ImGui.Checkbox("跟随游戏界面缩放", ref followScale)) { _cfg.FollowVanillaHudScale = followScale; c = true; }
        ImGui.SameLine();
        if (ImGui.SmallButton("对齐到原版位置"))
        {
            if (VanillaHudAnchor.TryReadVanillaNormalizedPosition(ResolveVanillaAddonName(), useCenter: true, out float nx, out float ny))
            {
                _cfg.NormX = nx;
                _cfg.NormY = ny;
                _cfg.AnchorToVanillaHud = false;
                _cfg.HasNormalizedPosition = true;
                c = true;
            }
        }
        if (_peerCfg != null)
        {
            ImGui.SameLine();
            if (_kind == UnitFrameKind.Target && ImGui.SmallButton("与玩家血条保持一致"))
            {
                _cfg.CopyLayoutAndTypographyFrom(_peerCfg);
                c = true;
            }
            else if (_kind == UnitFrameKind.Player && ImGui.SmallButton("同步尺寸排版到目标血条"))
            {
                _peerCfg.CopyLayoutAndTypographyFrom(_cfg);
                c = true;
            }
        }

        float pxPct = _cfg.NormX * 100f, pyPct = _cfg.NormY * 100f;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.DragFloat("水平位置 (%)", ref pxPct, 0.1f, 1f, 99f, "%.1f%%")) { _cfg.NormX = pxPct / 100f; _cfg.AnchorToVanillaHud = false; _cfg.HasNormalizedPosition = true; c = true; }
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.DragFloat("垂直位置 (%)", ref pyPct, 0.1f, 1f, 99f, "%.1f%%")) { _cfg.NormY = pyPct / 100f; _cfg.AnchorToVanillaHud = false; _cfg.HasNormalizedPosition = true; c = true; }

        float w = _cfg.Width, h = _cfg.Height, sc = _cfg.Scale;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("宽度 (px)", ref w, 120f, 520f, "%.0f")) { _cfg.Width = w; c = true; }
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("总高度 (px)", ref h, 16f, 64f, "%.0f")) { _cfg.Height = h; c = true; }
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("额外缩放倍率", ref sc, 0.60f, 2.00f, "%.2f")) { _cfg.Scale = sc; c = true; }

        int layer = (int)_cfg.OverlayLayer;
        ImGui.SetNextItemWidth(260f);
        if (ImGui.Combo("渲染层级", ref layer, LayerLabels, LayerLabels.Length))
        {
            _cfg.OverlayLayer = (CastOverlayLayerOption)layer;
            c = true;
        }

        return c;
    }

    private bool DrawAppearanceTab()
    {
        bool c = false;

        int texIdx = (int)_cfg.BarTexture;
        ImGui.SetNextItemWidth(260f);
        if (ImGui.Combo("进度条材质", ref texIdx, UiTextureLibrary.StyleLabels, UiTextureLibrary.StyleLabels.Length))
        {
            _cfg.BarTexture = (BarTextureStyle)texIdx;
            c = true;
        }

        float border = _cfg.BorderThickness;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("边框厚度 (px)", ref border, 0f, 3f, "%.0f")) { _cfg.BorderThickness = border; c = true; }

        Vector4 borderCol = _cfg.BorderColor;
        if (ImGui.ColorEdit4("默认边框色", ref borderCol)) { _cfg.BorderColor = borderCol; c = true; }

        Vector4 bgCol = _cfg.BackgroundColor;
        if (ImGui.ColorEdit4("暗底背景色", ref bgCol)) { _cfg.BackgroundColor = bgCol; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("血条阵营与职业配色");

        bool darkMode = _cfg.DarkModeHealth;
        if (ImGui.Checkbox("暗黑血条模式", ref darkMode)) { _cfg.DarkModeHealth = darkMode; c = true; }
        if (_cfg.DarkModeHealth)
        {
            Vector4 df = _cfg.DarkHealthFillColor;
            if (ImGui.ColorEdit4("暗黑血条底色", ref df)) { _cfg.DarkHealthFillColor = df; c = true; }
        }

        bool useJob = _cfg.UseJobColorForPlayers;
        if (ImGui.Checkbox("玩家使用职业代表色", ref useJob)) { _cfg.UseJobColorForPlayers = useJob; c = true; }

        if (!_cfg.UseJobColorForPlayers)
        {
            Vector4 cp = _cfg.CustomPlayerColor;
            if (ImGui.ColorEdit4("自定义玩家血条色", ref cp)) { _cfg.CustomPlayerColor = cp; c = true; }
        }

        Vector4 hostile = _cfg.HostileColor;
        if (ImGui.ColorEdit4("敌对目标颜色", ref hostile)) { _cfg.HostileColor = hostile; c = true; }
        Vector4 neutral = _cfg.NeutralColor;
        if (ImGui.ColorEdit4("中立 NPC 颜色", ref neutral)) { _cfg.NeutralColor = neutral; c = true; }
        Vector4 friendly = _cfg.FriendlyNpcColor;
        if (ImGui.ColorEdit4("友方 NPC 颜色", ref friendly)) { _cfg.FriendlyNpcColor = friendly; c = true; }
        Vector4 dead = _cfg.DeadColor;
        if (ImGui.ColorEdit4("阵亡颜色", ref dead)) { _cfg.DeadColor = dead; c = true; }

        return c;
    }

    private bool DrawMechanicsTab()
    {
        bool c = false;

        ImGui.TextUnformatted("吸收盾");
        bool showShield = _cfg.ShowShieldBar;
        if (ImGui.Checkbox("显示吸收盾层与分割线", ref showShield)) { _cfg.ShowShieldBar = showShield; c = true; }
        if (_cfg.ShowShieldBar)
        {
            Vector4 sc = _cfg.ShieldColor;
            if (ImGui.ColorEdit4("护盾颜色", ref sc)) { _cfg.ShieldColor = sc; c = true; }
            Vector4 sec = _cfg.ShieldEdgeColor;
            if (ImGui.ColorEdit4("护盾亮边分割线", ref sec)) { _cfg.ShieldEdgeColor = sec; c = true; }
            bool showPct = _cfg.ShowShieldPercentInHpText;
            if (ImGui.Checkbox("血量文字附带 (+XX%) 护盾百分比", ref showPct)) { _cfg.ShowShieldPercentInHpText = showPct; c = true; }
        }

        ImGui.Separator();
        ImGui.TextUnformatted("延迟掉血残影");
        bool showTrail = _cfg.ShowDamageTrail;
        if (ImGui.Checkbox("启用受击延迟残影", ref showTrail)) { _cfg.ShowDamageTrail = showTrail; c = true; }
        if (_cfg.ShowDamageTrail)
        {
            float spd = _cfg.DamageTrailSpeed;
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.SliderFloat("残影追赶速度", ref spd, 1.0f, 12.0f, "%.1f")) { _cfg.DamageTrailSpeed = spd; c = true; }
            Vector4 tc = _cfg.DamageTrailColor;
            if (ImGui.ColorEdit4("残影颜色", ref tc)) { _cfg.DamageTrailColor = tc; c = true; }
        }

        ImGui.Separator();
        ImGui.TextUnformatted("低血量与坦克无敌边框高亮");
        bool lowHp = _cfg.EnableLowHpAlert;
        if (ImGui.Checkbox("低血量边框警示", ref lowHp)) { _cfg.EnableLowHpAlert = lowHp; c = true; }
        if (_cfg.EnableLowHpAlert)
        {
            float thr = _cfg.LowHpThresholdPct;
            ImGui.SetNextItemWidth(200f);
            if (UiWidgets.SliderFloat("低血量阈值 (%)", ref thr, 5f, 60f, "%.0f%%")) { _cfg.LowHpThresholdPct = thr; c = true; }
            Vector4 lc = _cfg.LowHpBorderColor;
            if (ImGui.ColorEdit4("低血量边框色", ref lc)) { _cfg.LowHpBorderColor = lc; c = true; }
        }

        bool inv = _cfg.EnableInvulnHighlight;
        if (ImGui.Checkbox("坦克无敌/死而不僵高亮 (神圣领域/死斗/行尸/超火)", ref inv)) { _cfg.EnableInvulnHighlight = inv; c = true; }
        if (_cfg.EnableInvulnHighlight)
        {
            Vector4 ic = _cfg.InvulnBorderColor;
            if (ImGui.ColorEdit4("无敌边框色", ref ic)) { _cfg.InvulnBorderColor = ic; c = true; }
            Vector4 wc = _cfg.WalkingDeadBorderColor;
            if (ImGui.ColorEdit4("死而不僵警示色", ref wc)) { _cfg.WalkingDeadBorderColor = wc; c = true; }
        }

        ImGui.Separator();
        ImGui.TextUnformatted("自适应资源条 (MP / GP / CP)");
        bool showRes = _cfg.ShowResourceBar;
        if (ImGui.Checkbox("显示资源条", ref showRes)) { _cfg.ShowResourceBar = showRes; c = true; }
        if (_cfg.ShowResourceBar)
        {
            float rh = _cfg.ResourceBarHeight;
            ImGui.SetNextItemWidth(200f);
            if (UiWidgets.SliderFloat("资源条高度 (px)", ref rh, 2f, 16f, "%.0f px")) { _cfg.ResourceBarHeight = rh; c = true; }

            bool autoCol = _cfg.AutoCollapseNonMpJobs;
            if (ImGui.Checkbox("非耗蓝战斗职业自动折叠蓝条", ref autoCol)) { _cfg.AutoCollapseNonMpJobs = autoCol; c = true; }

            bool resTxt = _cfg.ShowResourceText;
            if (ImGui.Checkbox("在资源条内显示数值 (需高度 >= 9px)", ref resTxt)) { _cfg.ShowResourceText = resTxt; c = true; }

            Vector4 mp = _cfg.MpColor;
            if (ImGui.ColorEdit4("MP 颜色", ref mp)) { _cfg.MpColor = mp; c = true; }
            if (_kind == UnitFrameKind.Player)
            {
                Vector4 gp = _cfg.GpColor;
                if (ImGui.ColorEdit4("采集 GP 颜色", ref gp)) { _cfg.GpColor = gp; c = true; }
                Vector4 cp = _cfg.CpColor;
                if (ImGui.ColorEdit4("生产 CP 颜色", ref cp)) { _cfg.CpColor = cp; c = true; }
            }
        }

        return c;
    }

    private bool DrawTypographyTab()
    {
        bool c = false;

        int np = (int)_cfg.NamePosition;
        ImGui.SetNextItemWidth(290f);
        if (ImGui.Combo("名称位置样式", ref np, NamePosLabels, NamePosLabels.Length)) { _cfg.NamePosition = (UnitNamePosition)np; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("名称文字");
        bool showName = _cfg.ShowName;
        if (ImGui.Checkbox("显示名称", ref showName)) { _cfg.ShowName = showName; c = true; }
        ImGui.SameLine();
        bool showJob = _cfg.ShowLevelAndJob;
        if (ImGui.Checkbox("附带等级 / 职业缩写", ref showJob)) { _cfg.ShowLevelAndJob = showJob; c = true; }
        if (_kind != UnitFrameKind.Player)
        {
            bool showEnemyIcon = _cfg.ShowEnemyIcon;
            if (ImGui.Checkbox("显示原版敌怪小标志", ref showEnemyIcon)) { _cfg.ShowEnemyIcon = showEnemyIcon; c = true; }
        }

        if (_cfg.ShowName)
        {
            int nf = (int)_cfg.NameFont;
            ImGui.SetNextItemWidth(230f);
            if (ImGui.Combo("名称字体", ref nf, FontLabels, FontLabels.Length)) { _cfg.NameFont = (CastFontChoice)nf; c = true; }
            int nfs = _cfg.NameFontSize;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderInt("名称字号", ref nfs, 6, 48)) { _cfg.NameFontSize = nfs; c = true; }
            Vector4 nc = _cfg.NameColor;
            if (ImGui.ColorEdit4("名称颜色", ref nc)) { _cfg.NameColor = nc; c = true; }
            Vector4 noc = _cfg.NameOutlineColor;
            if (ImGui.ColorEdit4("名称描边色", ref noc)) { _cfg.NameOutlineColor = noc; c = true; }
        }

        ImGui.Separator();
        ImGui.TextUnformatted("血量文字");
        bool showHp = _cfg.ShowHpText;
        if (ImGui.Checkbox("显示血量文字", ref showHp)) { _cfg.ShowHpText = showHp; c = true; }
        if (_cfg.ShowHpText)
        {
            int hf = (int)_cfg.HpTextFormat;
            ImGui.SetNextItemWidth(290f);
            if (ImGui.Combo("血量格式", ref hf, HpFormatLabels, HpFormatLabels.Length)) { _cfg.HpTextFormat = (UnitHpTextFormat)hf; c = true; }

            int dec = _cfg.PercentDecimals;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderInt("百分比小数位数", ref dec, 0, 2)) { _cfg.PercentDecimals = dec; c = true; }

            int hFont = (int)_cfg.HpFont;
            ImGui.SetNextItemWidth(230f);
            if (ImGui.Combo("血量字体", ref hFont, FontLabels, FontLabels.Length)) { _cfg.HpFont = (CastFontChoice)hFont; c = true; }
            int hfs = _cfg.HpFontSize;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderInt("血量字号", ref hfs, 6, 48)) { _cfg.HpFontSize = hfs; c = true; }
            Vector4 hc = _cfg.HpColor;
            if (ImGui.ColorEdit4("血量颜色", ref hc)) { _cfg.HpColor = hc; c = true; }
            Vector4 hoc = _cfg.HpOutlineColor;
            if (ImGui.ColorEdit4("血量描边色", ref hoc)) { _cfg.HpOutlineColor = hoc; c = true; }
        }

        return c;
    }

    private bool DrawExtrasTab()
    {
        bool c = false;

        ImGui.TextUnformatted("原生鼠标交互");
        bool inter = _cfg.EnableInteraction;
        if (ImGui.Checkbox("启用左键选中目标", ref inter)) { _cfg.EnableInteraction = inter; c = true; }
        bool menu = _cfg.EnableNativeContextMenu;
        if (ImGui.Checkbox("右键打开原生菜单", ref menu)) { _cfg.EnableNativeContextMenu = menu; c = true; }
        bool mo = _cfg.EnableMouseOverTarget;
        if (ImGui.Checkbox("启用鼠标悬停 <mo> 宏支持", ref mo)) { _cfg.EnableMouseOverTarget = mo; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("距离指示");
        bool showDist = _cfg.ShowDistance;
        if (ImGui.Checkbox("在右上角显示目标距离 (y)", ref showDist)) { _cfg.ShowDistance = showDist; c = true; }
        if (_cfg.ShowDistance)
        {
            float alertY = _cfg.DistanceAlertYalms;
            ImGui.SetNextItemWidth(200f);
            if (UiWidgets.SliderFloat("超距变红阈值 (y)", ref alertY, 2f, 40f, "%.1f y")) { _cfg.DistanceAlertYalms = alertY; c = true; }
            Vector4 dNorm = _cfg.DistanceNormalColor;
            if (ImGui.ColorEdit4("正常距离颜色", ref dNorm)) { _cfg.DistanceNormalColor = dNorm; c = true; }
            Vector4 dOut = _cfg.DistanceOutOfRangeColor;
            if (ImGui.ColorEdit4("超距警戒颜色", ref dOut)) { _cfg.DistanceOutOfRangeColor = dOut; c = true; }
        }

        if (_kind == UnitFrameKind.Target)
        {
            ImGui.Separator();
            ImGui.TextUnformatted("目标的目标 (ToT)");
            bool showTot = _cfg.ShowTargetOfTarget;
            if (ImGui.Checkbox("显示可点击的 ToT 迷你血条", ref showTot)) { _cfg.ShowTargetOfTarget = showTot; c = true; }
            if (_cfg.ShowTargetOfTarget)
            {
                float tw = _cfg.TotWidth, th = _cfg.TotHeight;
                ImGui.SetNextItemWidth(160f);
                if (UiWidgets.SliderFloat("ToT 宽度", ref tw, 64f, 180f, "%.0f px")) { _cfg.TotWidth = tw; c = true; }
                ImGui.SameLine();
                ImGui.SetNextItemWidth(160f);
                if (UiWidgets.SliderFloat("ToT 高度", ref th, 10f, 26f, "%.0f px")) { _cfg.TotHeight = th; c = true; }
            }

            ImGui.Separator();
            ImGui.TextUnformatted("高难转场 / 斩杀刻度线");
            bool showTicks = _cfg.ShowThresholdTicks;
            if (ImGui.Checkbox("启用血量百分比刻度线 (最多 5 条)", ref showTicks)) { _cfg.ShowThresholdTicks = showTicks; c = true; }
            if (_cfg.ShowThresholdTicks)
            {
                Vector4 tc = _cfg.ThresholdTickColor;
                if (ImGui.ColorEdit4("刻度线颜色", ref tc)) { _cfg.ThresholdTickColor = tc; c = true; }

                ImGui.SetNextItemWidth(130f);
                ImGui.InputFloat("新增百分比 (%)", ref _newTickInput, 5f, 10f, "%.0f");
                ImGui.SameLine();
                if (ImGui.Button("添加刻度") && _cfg.ThresholdTickPercents.Count < 5)
                {
                    float v = Math.Clamp(MathF.Round(_newTickInput), 2f, 98f);
                    if (!_cfg.ThresholdTickPercents.Contains(v))
                    {
                        _cfg.ThresholdTickPercents.Add(v);
                        _cfg.ThresholdTickPercents.Sort();
                        c = true;
                    }
                }

                for (int i = _cfg.ThresholdTickPercents.Count - 1; i >= 0; i--)
                {
                    float v = _cfg.ThresholdTickPercents[i];
                    ImGui.TextUnformatted($"  • {v:0}%");
                    ImGui.SameLine(140f);
                    if (ImGui.SmallButton($"移除##Tick{i}"))
                    {
                        _cfg.ThresholdTickPercents.RemoveAt(i);
                        c = true;
                    }
                }
            }
        }

        if (_kind == UnitFrameKind.FocusTarget)
        {
            ImGui.Separator();
            ImGui.TextUnformatted("焦点目标迷你咏唱条");
            bool showCast = _cfg.ShowEmbeddedCastBar;
            if (ImGui.Checkbox("在焦点血条下方嵌入迷你咏唱条", ref showCast)) { _cfg.ShowEmbeddedCastBar = showCast; c = true; }
            if (_cfg.ShowEmbeddedCastBar)
            {
                float ch = _cfg.EmbeddedCastBarHeight;
                ImGui.SetNextItemWidth(200f);
                if (UiWidgets.SliderFloat("迷你咏唱条高度", ref ch, 5f, 18f, "%.0f px")) { _cfg.EmbeddedCastBarHeight = ch; c = true; }
                Vector4 cc = _cfg.EmbeddedCastBarColor;
                if (ImGui.ColorEdit4("普通读条色", ref cc)) { _cfg.EmbeddedCastBarColor = cc; c = true; }
                Vector4 cic = _cfg.EmbeddedCastInterruptibleColor;
                if (ImGui.ColorEdit4("可打断读条色", ref cic)) { _cfg.EmbeddedCastInterruptibleColor = cic; c = true; }
            }
        }

        return c;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (!string.IsNullOrEmpty(_currentHiddenAddon))
            _addonHider.SetHidden(_currentHiddenAddon, false);

        if (_overlayController != null && _node != null)
        {
            try { _overlayController.RemoveNode(_node); } catch { }
        }
        _node?.Dispose();
        _node = null;
    }
}
