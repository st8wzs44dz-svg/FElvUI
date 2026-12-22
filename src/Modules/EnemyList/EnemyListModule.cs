using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using KamiToolKit.Overlay.UiOverlay;

namespace FElvUI.Modules.EnemyList;

internal sealed class EnemyListModule : IUiRedrawModule
{
    private const string VanillaEnemyListAddonName = "_EnemyList";

    private readonly EnemyListConfig _cfg;
    private readonly UiTextureLibrary _textures;
    private readonly VanillaAddonHider _addonHider;
    private readonly IObjectTable _objectTable;
    private readonly ActionMetadataResolver _resolver;
    private readonly IPluginLog _log;
    private readonly Action _saveConfig;
    private readonly EnemyListState _state = new();

    private OverlayController? _overlayController;
    private EnemyListNode? _node;
    private CastOverlayLayerOption _activeLayer;
    private bool _disposed;

    public string Id => "enemy_list";
    public string DisplayName => "仇恨列表";
    public string Category => "战斗信息";
    public OverlayNode? RootOverlayNode => _node;

    public bool IsEnabled
    {
        get => _cfg.Enabled;
        set
        {
            if (_cfg.Enabled == value) return;
            _cfg.Enabled = value;
            _addonHider.SetHidden(VanillaEnemyListAddonName, value && _cfg.HideVanillaEnemyList);
            _saveConfig();
        }
    }

    public EnemyPreviewMode PreviewMode { get; set; } = EnemyPreviewMode.Off;

    private static readonly string[] PreviewLabels =
    [
        "关闭",
        "4 个目标",
        "8 个目标",
    ];

    public string[] PreviewModeLabels => PreviewLabels;
    public int PreviewModeIndex
    {
        get => (int)PreviewMode;
        set => PreviewMode = (EnemyPreviewMode)Math.Clamp(value, 0, PreviewLabels.Length - 1);
    }
    public int DefaultEditPreviewIndex => (int)EnemyPreviewMode.Dungeon4;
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

    private static readonly string[] DirectionLabels = ["纵向向下", "纵向向上"];
    private static readonly string[] LayerLabels = ["游戏界面后方", "游戏界面上方"];
    private static readonly string[] BarColorModeLabels = ["统一敌对色", "随仇恨染色"];
    private static readonly string[] StatusPosLabels = ["血条右侧", "血条左侧"];
    private static readonly string[] StatusIconStyleLabels = ["原生盾形比例", "等比方框"];
    private static readonly string[] FontLabels = PlayerCastBarConfig.FontChoiceLabels;
    private static readonly string[] HpTextModeLabels = ["仅百分比", "缩写与百分比", "仅当前血量", "隐藏"];
    private static readonly string[] ThreatStyleLabels =
    [
        "左侧仇恨竖条",
        "原生仇恨图标",
        "编号徽章染色",
        "仇恨百分比",
        "隐藏",
    ];
    private static readonly string[] LetterStyleLabels =
    [
        "独立编号槽",
        "名称前缀",
        "隐藏",
    ];
    private static readonly string[] CastPlacementLabels =
    [
        "血条下方",
        "血条右侧",
        "血条左侧",
    ];

    public EnemyListModule(
        EnemyListConfig cfg,
        UiTextureLibrary textures,
        VanillaAddonHider addonHider,
        IObjectTable objectTable,
        ActionMetadataResolver resolver,
        IPluginLog log,
        Action saveConfig)
    {
        _cfg = cfg;
        _textures = textures;
        _addonHider = addonHider;
        _objectTable = objectTable;
        _resolver = resolver;
        _log = log;
        _saveConfig = saveConfig;
        _activeLayer = cfg.OverlayLayer;
    }

    public void Initialize(OverlayController overlayController)
    {
        _overlayController = overlayController;
        _node = new EnemyListNode(_cfg, _textures, _saveConfig, _log);
        _activeLayer = _cfg.OverlayLayer;
        _overlayController.AddNode(_node);
        _addonHider.SetHidden(VanillaEnemyListAddonName, _cfg.Enabled && _cfg.HideVanillaEnemyList);
    }

    public void Update(in UiFrameContext ctx)
    {
        if (_disposed || _node == null) return;

        bool shouldHideVanilla = ctx.PluginEnabled && _cfg.Enabled && _cfg.HideVanillaEnemyList && ctx.IsLoggedIn;
        _addonHider.SetHidden(VanillaEnemyListAddonName, shouldHideVanilla);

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
            if (VanillaHudAnchor.TryReadVanillaNormalizedPosition(VanillaEnemyListAddonName, useCenter: false, out float nx, out float ny))
            {
                _cfg.NormX = nx;
                _cfg.NormY = ny;
            }
            _cfg.AnchorToVanillaHud = false;
            _cfg.HasNormalizedPosition = true;
            _saveConfig();
        }

        var vanillaAnchor = VanillaHudAnchor.Resolve(VanillaEnemyListAddonName);
        var snapshot = _state.Update(_cfg, ctx, _objectTable, _resolver, PreviewMode, _log);
        _node.ApplySnapshot(snapshot, false, vanillaAnchor, ctx.IsGlobalEditMode);
    }

    public void ResetDefaults()
    {
        var def = EnemyListConfig.CreateDefault();
        _cfg.Enabled = def.Enabled;
        _cfg.HideVanillaEnemyList = def.HideVanillaEnemyList;
        _cfg.AnchorToVanillaHud = false;
        _cfg.FollowVanillaHudScale = def.FollowVanillaHudScale;
        _cfg.PreviewInHudLayout = def.PreviewInHudLayout;
        _cfg.NormX = def.NormX;
        _cfg.NormY = def.NormY;
        _cfg.HasNormalizedPosition = true;
        _cfg.OffsetX = def.OffsetX;
        _cfg.OffsetY = def.OffsetY;
        _cfg.X = def.X;
        _cfg.Y = def.Y;
        _cfg.Scale = def.Scale;
        _cfg.OverlayLayer = def.OverlayLayer;

        _cfg.LayoutDirection = def.LayoutDirection;
        _cfg.MaxEnemies = def.MaxEnemies;
        _cfg.RowWidth = def.RowWidth;
        _cfg.RowHeight = def.RowHeight;
        _cfg.RowSpacing = def.RowSpacing;

        _cfg.BorderThickness = def.BorderThickness;
        _cfg.BorderColor = def.BorderColor;
        _cfg.BackgroundColor = def.BackgroundColor;
        _cfg.BarTexture = def.BarTexture;

        _cfg.DarkModeHealth = def.DarkModeHealth;
        _cfg.DarkHealthFillColor = def.DarkHealthFillColor;
        _cfg.BarColorMode = def.BarColorMode;
        _cfg.HostileColor = def.HostileColor;

        _cfg.ShowDamageTrail = def.ShowDamageTrail;
        _cfg.DamageTrailSpeed = def.DamageTrailSpeed;
        _cfg.DamageTrailColor = def.DamageTrailColor;

        _cfg.ShowSelectedIndicator = def.ShowSelectedIndicator;
        _cfg.SelectedIndicatorColor = def.SelectedIndicatorColor;
        _cfg.ShowFocusTag = def.ShowFocusTag;
        _cfg.FocusTagColor = def.FocusTagColor;

        _cfg.ThreatIndicatorStyle = def.ThreatIndicatorStyle;
        _cfg.LetterStyle = def.LetterStyle;
        _cfg.LetterBadgeBgColor = def.LetterBadgeBgColor;
        _cfg.LetterBadgeTextColor = def.LetterBadgeTextColor;
        _cfg.ShowEnmitySlot = def.ShowEnmitySlot;
        _cfg.ShowEnmityPercent = def.ShowEnmityPercent;
        _cfg.InvertEnmityForTank = def.InvertEnmityForTank;
        _cfg.TankLostAggroBorderAlert = def.TankLostAggroBorderAlert;
        _cfg.ThreatTopColor = def.ThreatTopColor;
        _cfg.ThreatHighColor = def.ThreatHighColor;
        _cfg.ThreatMidColor = def.ThreatMidColor;
        _cfg.ThreatLowColor = def.ThreatLowColor;
        _cfg.TankSecureColor = def.TankSecureColor;
        _cfg.TankLostColor = def.TankLostColor;

        _cfg.ShowCastBar = def.ShowCastBar;
        _cfg.CastBarPlacement = def.CastBarPlacement;
        _cfg.ShowCastIcon = def.ShowCastIcon;
        _cfg.CastBarHeight = def.CastBarHeight;
        _cfg.CastBarOutsideWidth = def.CastBarOutsideWidth;
        _cfg.CastBarOutsideGap = def.CastBarOutsideGap;
        _cfg.CastBarColor = def.CastBarColor;
        _cfg.InterruptibleCastColor = def.InterruptibleCastColor;
        _cfg.InterruptibleBorderAlert = def.InterruptibleBorderAlert;
        _cfg.CastFontSize = def.CastFontSize;

        _cfg.ShowStatusIcons = def.ShowStatusIcons;
        _cfg.StatusPosition = def.StatusPosition;
        _cfg.StatusIconStyle = def.StatusIconStyle;
        _cfg.MaxStatusIcons = def.MaxStatusIcons;
        _cfg.StatusIconSize = def.StatusIconSize;
        _cfg.StatusIconGap = def.StatusIconGap;
        _cfg.ShowOwnDebuffs = def.ShowOwnDebuffs;
        _cfg.ShowKeyRaidMitigations = def.ShowKeyRaidMitigations;
        _cfg.ShowStatusTimers = def.ShowStatusTimers;
        _cfg.ShowStatusTooltips = def.ShowStatusTooltips;

        _cfg.NameFont = def.NameFont;
        _cfg.NameFontSize = def.NameFontSize;
        _cfg.NameColor = def.NameColor;
        _cfg.HpFont = def.HpFont;
        _cfg.HpFontSize = def.HpFontSize;
        _cfg.HpColor = def.HpColor;
        _cfg.TextOutlineColor = def.TextOutlineColor;
        _cfg.HpTextMode = def.HpTextMode;
        _cfg.MaxNameChars = def.MaxNameChars;

        _cfg.EnableInteraction = def.EnableInteraction;
        _cfg.EnableNativeContextMenu = def.EnableNativeContextMenu;
        _cfg.EnableMouseOverTarget = def.EnableMouseOverTarget;

        _state.Reset();
        _saveConfig();
    }

    public void DrawSettings()
    {
        bool changed = false;

        if (ImGui.BeginTabBar("EnemyListTabs"))
        {
            if (ImGui.BeginTabItem("基础布局"))
            {
                changed |= DrawLayoutTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("外观与仇恨"))
            {
                changed |= DrawAppearanceTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("内嵌咏唱条"))
            {
                changed |= DrawCastBarTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("DoT与减伤"))
            {
                changed |= DrawStatusTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("文字与交互"))
            {
                changed |= DrawTypographyTab();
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

        bool hide = _cfg.HideVanillaEnemyList;
        if (ImGui.Checkbox("隐藏原版仇恨列表", ref hide))
        {
            _cfg.HideVanillaEnemyList = hide;
            _addonHider.SetHidden(VanillaEnemyListAddonName, _cfg.Enabled && hide);
            c = true;
        }

        bool follow = _cfg.FollowVanillaHudScale;
        if (ImGui.Checkbox("跟随游戏界面缩放", ref follow)) { _cfg.FollowVanillaHudScale = follow; c = true; }
        ImGui.SameLine();
        if (ImGui.SmallButton("对齐到原版位置"))
        {
            if (VanillaHudAnchor.TryReadVanillaNormalizedPosition(VanillaEnemyListAddonName, useCenter: false, out float nx, out float ny))
            {
                _cfg.NormX = nx;
                _cfg.NormY = ny;
                _cfg.AnchorToVanillaHud = false;
                _cfg.HasNormalizedPosition = true;
                c = true;
            }
        }

        float pxPct = _cfg.NormX * 100f, pyPct = _cfg.NormY * 100f;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.DragFloat("水平位置 (%)", ref pxPct, 0.1f, 1f, 99f, "%.1f%%")) { _cfg.NormX = pxPct / 100f; _cfg.AnchorToVanillaHud = false; _cfg.HasNormalizedPosition = true; c = true; }
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.DragFloat("垂直位置 (%)", ref pyPct, 0.1f, 1f, 99f, "%.1f%%")) { _cfg.NormY = pyPct / 100f; _cfg.AnchorToVanillaHud = false; _cfg.HasNormalizedPosition = true; c = true; }

        float scale = _cfg.Scale;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("缩放倍率", ref scale, 0.5f, 2.0f, "%.2f")) { _cfg.Scale = scale; c = true; }

        int layer = (int)_cfg.OverlayLayer;
        ImGui.SetNextItemWidth(250f);
        if (ImGui.Combo("渲染层级", ref layer, LayerLabels, LayerLabels.Length)) { _cfg.OverlayLayer = (CastOverlayLayerOption)layer; c = true; }

        ImGui.Separator();
        int dir = (int)_cfg.LayoutDirection;
        ImGui.SetNextItemWidth(230f);
        if (ImGui.Combo("排列方向", ref dir, DirectionLabels, DirectionLabels.Length)) { _cfg.LayoutDirection = (EnemyLayoutDirection)dir; c = true; }

        int maxE = _cfg.MaxEnemies;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderInt("最多显示敌人数量", ref maxE, 1, 8)) { _cfg.MaxEnemies = maxE; c = true; }

        float rw = _cfg.RowWidth;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("行宽 (px)", ref rw, 120f, 340f, "%.0f")) { _cfg.RowWidth = rw; c = true; }

        float rh = _cfg.RowHeight;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("基础行高 (px)", ref rh, 18f, 44f, "%.0f")) { _cfg.RowHeight = rh; c = true; }

        float rg = _cfg.RowSpacing;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("行间距 (px)", ref rg, 0f, 16f, "%.0f")) { _cfg.RowSpacing = rg; c = true; }

        return c;
    }

    private bool DrawAppearanceTab()
    {
        bool c = false;

        int tex = (int)_cfg.BarTexture;
        ImGui.SetNextItemWidth(250f);
        if (ImGui.Combo("血条材质", ref tex, UiTextureLibrary.StyleLabels, UiTextureLibrary.StyleLabels.Length)) { _cfg.BarTexture = (BarTextureStyle)tex; c = true; }

        float border = _cfg.BorderThickness;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("边框厚度 (px)", ref border, 0f, 3f, "%.0f")) { _cfg.BorderThickness = border; c = true; }

        Vector4 bc = _cfg.BorderColor;
        if (ImGui.ColorEdit4("默认边框色", ref bc)) { _cfg.BorderColor = bc; c = true; }
        Vector4 bg = _cfg.BackgroundColor;
        if (ImGui.ColorEdit4("暗底背景色", ref bg)) { _cfg.BackgroundColor = bg; c = true; }

        ImGui.Separator();
        bool darkMode = _cfg.DarkModeHealth;
        if (ImGui.Checkbox("暗黑血条模式", ref darkMode)) { _cfg.DarkModeHealth = darkMode; c = true; }
        if (_cfg.DarkModeHealth)
        {
            Vector4 df = _cfg.DarkHealthFillColor;
            if (ImGui.ColorEdit4("暗黑血条底色", ref df)) { _cfg.DarkHealthFillColor = df; c = true; }
        }

        int cm = (int)_cfg.BarColorMode;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("血条染色方式", ref cm, BarColorModeLabels, BarColorModeLabels.Length)) { _cfg.BarColorMode = (EnemyBarColorMode)cm; c = true; }

        Vector4 hc = _cfg.HostileColor;
        if (ImGui.ColorEdit4("敌对血条颜色", ref hc)) { _cfg.HostileColor = hc; c = true; }

        bool tr = _cfg.ShowDamageTrail;
        if (ImGui.Checkbox("显示掉血延迟残影", ref tr)) { _cfg.ShowDamageTrail = tr; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("仇恨提示与系统 A~G 编号");
        int tsIdx = (int)_cfg.ThreatIndicatorStyle;
        ImGui.SetNextItemWidth(280f);
        if (ImGui.Combo("仇恨提示样式", ref tsIdx, ThreatStyleLabels, ThreatStyleLabels.Length))
        {
            _cfg.ThreatIndicatorStyle = (EnemyThreatIndicatorStyle)tsIdx;
            c = true;
        }
        int lsIdx = (int)_cfg.LetterStyle;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("系统 A~G 编号", ref lsIdx, LetterStyleLabels, LetterStyleLabels.Length))
        {
            _cfg.LetterStyle = (EnemyLetterStyle)lsIdx;
            c = true;
        }
        if (_cfg.LetterStyle == EnemyLetterStyle.BadgeSlot && _cfg.ThreatIndicatorStyle != EnemyThreatIndicatorStyle.LetterBadgeColor)
        {
            Vector4 lbg = _cfg.LetterBadgeBgColor;
            if (ImGui.ColorEdit4("编号槽背景色", ref lbg, ImGuiColorEditFlags.AlphaBar)) { _cfg.LetterBadgeBgColor = lbg; c = true; }
            Vector4 lfg = _cfg.LetterBadgeTextColor;
            if (ImGui.ColorEdit4("编号槽文字色", ref lfg, ImGuiColorEditFlags.AlphaBar)) { _cfg.LetterBadgeTextColor = lfg; c = true; }
        }

        bool inv = _cfg.InvertEnmityForTank;
        if (ImGui.Checkbox("坦克职业仇恨反色", ref inv)) { _cfg.InvertEnmityForTank = inv; c = true; }
        bool lostAlert = _cfg.TankLostAggroBorderAlert;
        if (ImGui.Checkbox("坦克漏仇时整行红框警示", ref lostAlert)) { _cfg.TankLostAggroBorderAlert = lostAlert; c = true; }

        Vector4 tSec = _cfg.TankSecureColor;
        if (ImGui.ColorEdit4("坦克稳仇色", ref tSec)) { _cfg.TankSecureColor = tSec; c = true; }
        Vector4 tLost = _cfg.TankLostColor;
        if (ImGui.ColorEdit4("坦克漏仇色", ref tLost)) { _cfg.TankLostColor = tLost; c = true; }

        ImGui.Separator();
        bool sel = _cfg.ShowSelectedIndicator;
        if (ImGui.Checkbox("当前目标高亮竖条与边框", ref sel)) { _cfg.ShowSelectedIndicator = sel; c = true; }
        ImGui.SameLine();
        bool ft = _cfg.ShowFocusTag;
        if (ImGui.Checkbox("显示焦点标记", ref ft)) { _cfg.ShowFocusTag = ft; c = true; }

        return c;
    }

    private bool DrawCastBarTab()
    {
        bool c = false;

        bool show = _cfg.ShowCastBar;
        if (ImGui.Checkbox("显示敌人咏唱条", ref show)) { _cfg.ShowCastBar = show; c = true; }
        if (!_cfg.ShowCastBar) return c;

        int cpIdx = (int)_cfg.CastBarPlacement;
        ImGui.SetNextItemWidth(250f);
        if (ImGui.Combo("咏唱条位置", ref cpIdx, CastPlacementLabels, CastPlacementLabels.Length))
        {
            _cfg.CastBarPlacement = (EnemyCastBarPlacement)cpIdx;
            c = true;
        }
        bool showIcon = _cfg.ShowCastIcon;
        if (ImGui.Checkbox("左侧显示技能图标", ref showIcon)) { _cfg.ShowCastIcon = showIcon; c = true; }

        float h = _cfg.CastBarHeight;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("咏唱条高度 (px)", ref h, 10f, 26f, "%.0f")) { _cfg.CastBarHeight = h; c = true; }

        int fs = _cfg.CastFontSize;
        ImGui.SetNextItemWidth(160f);
        if (UiWidgets.SliderInt("咏唱文字字号", ref fs, 6, 28)) { _cfg.CastFontSize = fs; c = true; }

        if (_cfg.CastBarPlacement is EnemyCastBarPlacement.OutsideLeft or EnemyCastBarPlacement.OutsideRight)
        {
            float cw = _cfg.CastBarOutsideWidth;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("外置宽度 (px)", ref cw, 80f, 260f, "%.0f")) { _cfg.CastBarOutsideWidth = cw; c = true; }
            float cg = _cfg.CastBarOutsideGap;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("外置间距 (px)", ref cg, 0f, 16f, "%.0f")) { _cfg.CastBarOutsideGap = cg; c = true; }
        }

        Vector4 col = _cfg.CastBarColor;
        if (ImGui.ColorEdit4("普通读条颜色", ref col)) { _cfg.CastBarColor = col; c = true; }

        Vector4 intrCol = _cfg.InterruptibleCastColor;
        if (ImGui.ColorEdit4("可打断读条颜色", ref intrCol)) { _cfg.InterruptibleCastColor = intrCol; c = true; }

        bool alert = _cfg.InterruptibleBorderAlert;
        if (ImGui.Checkbox("可打断读条时整行边框闪烁警示", ref alert)) { _cfg.InterruptibleBorderAlert = alert; c = true; }

        return c;
    }

    private bool DrawStatusTab()
    {
        bool c = false;

        bool show = _cfg.ShowStatusIcons;
        if (ImGui.Checkbox("显示敌人状态图标", ref show)) { _cfg.ShowStatusIcons = show; c = true; }
        if (!_cfg.ShowStatusIcons) return c;

        int pos = (int)_cfg.StatusPosition;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("图标位置", ref pos, StatusPosLabels, StatusPosLabels.Length)) { _cfg.StatusPosition = (EnemyStatusPosition)pos; c = true; }

        int style = (int)_cfg.StatusIconStyle;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("图标比例样式", ref style, StatusIconStyleLabels, StatusIconStyleLabels.Length)) { _cfg.StatusIconStyle = (PartyStatusIconStyle)style; c = true; }

        int max = _cfg.MaxStatusIcons;
        ImGui.SetNextItemWidth(160f);
        if (UiWidgets.SliderInt("最多显示数量", ref max, 1, 3)) { _cfg.MaxStatusIcons = max; c = true; }

        float sz = _cfg.StatusIconSize;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("图标高度 (px)", ref sz, 14f, 28f, "%.0f")) { _cfg.StatusIconSize = sz; c = true; }

        float gap = _cfg.StatusIconGap;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("图标间距 (px)", ref gap, 0f, 8f, "%.0f")) { _cfg.StatusIconGap = gap; c = true; }

        bool own = _cfg.ShowOwnDebuffs;
        if (ImGui.Checkbox("显示自身施加的 DoT / Debuff", ref own)) { _cfg.ShowOwnDebuffs = own; c = true; }
        bool mit = _cfg.ShowKeyRaidMitigations;
        if (ImGui.Checkbox("显示关键团队减伤与易伤", ref mit)) { _cfg.ShowKeyRaidMitigations = mit; c = true; }

        bool tm = _cfg.ShowStatusTimers;
        if (ImGui.Checkbox("显示剩余倒计时", ref tm)) { _cfg.ShowStatusTimers = tm; c = true; }
        ImGui.SameLine();
        bool tt = _cfg.ShowStatusTooltips;
        if (ImGui.Checkbox("悬停显示原生说明 Tooltip", ref tt)) { _cfg.ShowStatusTooltips = tt; c = true; }

        return c;
    }

    private bool DrawTypographyTab()
    {
        bool c = false;

        int nf = (int)_cfg.NameFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("敌人名字体", ref nf, FontLabels, FontLabels.Length)) { _cfg.NameFont = (CastFontChoice)nf; c = true; }
        int nfs = _cfg.NameFontSize;
        ImGui.SetNextItemWidth(160f);
        if (UiWidgets.SliderInt("名字字号", ref nfs, 6, 36)) { _cfg.NameFontSize = nfs; c = true; }
        int mnc = _cfg.MaxNameChars;
        ImGui.SetNextItemWidth(160f);
        if (UiWidgets.SliderInt("名字最大字符数 (0=不限)", ref mnc, 0, 40)) { _cfg.MaxNameChars = mnc; c = true; }

        ImGui.Separator();
        int hm = (int)_cfg.HpTextMode;
        ImGui.SetNextItemWidth(230f);
        if (ImGui.Combo("血量文字模式", ref hm, HpTextModeLabels, HpTextModeLabels.Length)) { _cfg.HpTextMode = (EnemyHpTextMode)hm; c = true; }
        int hf = (int)_cfg.HpFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("血量字体", ref hf, FontLabels, FontLabels.Length)) { _cfg.HpFont = (CastFontChoice)hf; c = true; }
        int hfs = _cfg.HpFontSize;
        ImGui.SetNextItemWidth(160f);
        if (UiWidgets.SliderInt("血量字号", ref hfs, 6, 36)) { _cfg.HpFontSize = hfs; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("原生鼠标交互");
        bool inter = _cfg.EnableInteraction;
        if (ImGui.Checkbox("左键点击选中敌人", ref inter)) { _cfg.EnableInteraction = inter; c = true; }
        bool menu = _cfg.EnableNativeContextMenu;
        if (ImGui.Checkbox("右键打开原生菜单", ref menu)) { _cfg.EnableNativeContextMenu = menu; c = true; }
        bool mo = _cfg.EnableMouseOverTarget;
        if (ImGui.Checkbox("悬停支持 <mo> 宏", ref mo)) { _cfg.EnableMouseOverTarget = mo; c = true; }

        return c;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _addonHider.SetHidden(VanillaEnemyListAddonName, false);
        if (_overlayController != null && _node != null)
        {
            try { _overlayController.RemoveNode(_node); } catch { }
        }
        _node?.Dispose();
        _node = null;
    }
}
