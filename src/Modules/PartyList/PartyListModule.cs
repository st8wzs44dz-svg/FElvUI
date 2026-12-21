using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.PlayerCastBar;
using KamiToolKit.Overlay.UiOverlay;

namespace FElvUI.Modules.PartyList;

internal sealed class PartyListModule : IUiRedrawModule
{
    private const string VanillaPartyListAddonName = "_PartyList";

    private readonly PartyListConfig _cfg;
    private readonly UiTextureLibrary _textures;
    private readonly VanillaAddonHider _addonHider;
    private readonly ActionMetadataResolver _resolver;
    private readonly IPluginLog _log;
    private readonly Action _saveConfig;
    private readonly Action _openSettings;
    private readonly PartyListState _state = new();

    private OverlayController? _overlayController;
    private PartyListNode? _node;
    private CastOverlayLayerOption _activeLayer;
    private bool _disposed;

    public string Id => "party_list";
    public string DisplayName => "小队列表";
    public string Category => "小队与团队";
    public OverlayNode? RootOverlayNode => _node;

    public bool IsEnabled
    {
        get => _cfg.Enabled;
        set
        {
            if (_cfg.Enabled == value) return;
            _cfg.Enabled = value;
            _addonHider.SetHidden(VanillaPartyListAddonName, value && _cfg.HideVanillaPartyList);
            _saveConfig();
        }
    }

    public PartyPreviewMode PreviewMode { get; set; } = PartyPreviewMode.Off;

    private static readonly string[] DirectionLabels = ["纵向向下 (贴合原版)", "纵向向上", "横向网格 (治疗方阵)"];
    private static readonly string[] LayerLabels = ["游戏界面后方 (BehindUI - 推荐)", "游戏界面上方 (AboveUI)"];
    private static readonly string[] MpModeLabels = ["仅耗蓝职业显示 (推荐)", "全员显示蓝条", "全部隐藏"];
    private static readonly string[] StatusPosLabels = ["血条右侧外置 (推荐)", "血条左侧外置", "血条内右下角"];
    private static readonly string[] StatusIconStyleLabels = ["原版 3:4 盾形比例 (推荐)", "ElvUI 中心等比方框 (不压扁)"];
    private static readonly string[] StatusTimerPosLabels = ["图标内底部 (默认)", "图标正中", "图标下方 (贴近原版)", "图标内顶部"];
    private static readonly string[] StatusStackPosLabels = ["右上角 (默认)", "左上角", "右下角", "左下角"];
    private static readonly string[] StatusFilterLabels = ["智能全部 (推荐)", "仅 Debuff + 关键减伤/无敌/复活", "仅可驱散与极危机制"];
    private static readonly string[] FontLabels = ["游戏字体 (Axis)", "数字字体 (MiedingerMed)"];
    private static readonly string[] CastStyleLabels = ["复用底槽 / 覆盖蓝条位（推荐）", "血条右侧外置独立条", "血条左侧外置独立条", "极简底条 + 名字位切换"];
    private static readonly string[] CastFilterLabels = ["全部读条（默认）", "仅治疗 / 护盾 / 复活 / 极限技", "仅复活与极限技"];
    private static readonly string[] HpTextModeLabels = ["缩写 + 护盾 (142.8K)", "百分比 + 护盾 (100%)", "缺口/满血 (-24.5K)", "隐藏"];

    public PartyListModule(
        PartyListConfig cfg,
        UiTextureLibrary textures,
        VanillaAddonHider addonHider,
        ActionMetadataResolver resolver,
        IPluginLog log,
        Action saveConfig,
        Action openSettings)
    {
        _cfg = cfg;
        _textures = textures;
        _addonHider = addonHider;
        _resolver = resolver;
        _log = log;
        _saveConfig = saveConfig;
        _openSettings = openSettings;
        _activeLayer = cfg.OverlayLayer;
    }

    public void Initialize(OverlayController overlayController)
    {
        _overlayController = overlayController;
        _node = new PartyListNode(_cfg, _textures, _saveConfig, _openSettings, _log);
        _activeLayer = _cfg.OverlayLayer;
        _overlayController.AddNode(_node);
        _addonHider.SetHidden(VanillaPartyListAddonName, _cfg.Enabled && _cfg.HideVanillaPartyList);
    }

    public void Update(in UiFrameContext ctx)
    {
        if (_disposed || _node == null) return;

        bool shouldHideVanilla = _cfg.Enabled && _cfg.HideVanillaPartyList && ctx.IsLoggedIn;
        _addonHider.SetHidden(VanillaPartyListAddonName, shouldHideVanilla);

        if (_cfg.OverlayLayer != _activeLayer && _overlayController != null)
        {
            _activeLayer = _cfg.OverlayLayer;
            _node.SetOverlayLayer(PlayerCastBarNode.ToOverlayLayer(_activeLayer));
            _overlayController.RemoveNode(_node);
            _overlayController.AddNode(_node);
        }

        if (!_cfg.Enabled || !ctx.IsLoggedIn || ctx.HideGlobalUi)
        {
            _node.IsVisible = false;
            return;
        }

        var vanillaAnchor = VanillaHudAnchor.Resolve(VanillaPartyListAddonName);
        var snapshot = _state.Update(_cfg, ctx, _resolver, PreviewMode);
        _node.ApplySnapshot(snapshot, ctx.UnlockDragging, vanillaAnchor);
    }

    public void ResetDefaults()
    {
        var def = PartyListConfig.CreateDefault();
        _cfg.Enabled = def.Enabled;
        _cfg.HideVanillaPartyList = def.HideVanillaPartyList;
        _cfg.AnchorToVanillaHud = def.AnchorToVanillaHud;
        _cfg.FollowVanillaHudScale = def.FollowVanillaHudScale;
        _cfg.PreviewInHudLayout = def.PreviewInHudLayout;
        _cfg.ShowSolo = def.ShowSolo;
        _cfg.OffsetX = def.OffsetX;
        _cfg.OffsetY = def.OffsetY;
        _cfg.X = def.X;
        _cfg.Y = def.Y;
        _cfg.Scale = def.Scale;
        _cfg.OverlayLayer = def.OverlayLayer;

        _cfg.LayoutDirection = def.LayoutDirection;
        _cfg.GridColumns = def.GridColumns;
        _cfg.RowWidth = def.RowWidth;
        _cfg.RowHeight = def.RowHeight;
        _cfg.RowSpacing = def.RowSpacing;
        _cfg.ColumnSpacing = def.ColumnSpacing;

        _cfg.BorderThickness = def.BorderThickness;
        _cfg.BorderColor = def.BorderColor;
        _cfg.BackgroundColor = def.BackgroundColor;
        _cfg.BarTexture = def.BarTexture;

        _cfg.DarkModeHealth = def.DarkModeHealth;
        _cfg.DarkHealthFillColor = def.DarkHealthFillColor;
        _cfg.UseJobColors = def.UseJobColors;
        _cfg.CustomHpColor = def.CustomHpColor;
        _cfg.DeadColor = def.DeadColor;
        _cfg.RaisedColor = def.RaisedColor;
        _cfg.OutOfZoneAlpha = def.OutOfZoneAlpha;

        _cfg.ShowSelectedIndicator = def.ShowSelectedIndicator;
        _cfg.SelectedIndicatorColor = def.SelectedIndicatorColor;

        _cfg.ShowJobIcon = def.ShowJobIcon;
        _cfg.JobIconCrop = def.JobIconCrop;
        _cfg.ShowEnmityRank = def.ShowEnmityRank;
        _cfg.ShowEnmityBar = def.ShowEnmityBar;
        _cfg.EnmityTopColor = def.EnmityTopColor;
        _cfg.EnmitySecondColor = def.EnmitySecondColor;
        _cfg.EnmityOtherColor = def.EnmityOtherColor;

        _cfg.ShowShieldBar = def.ShowShieldBar;
        _cfg.ShieldColor = def.ShieldColor;
        _cfg.ShieldEdgeColor = def.ShieldEdgeColor;
        _cfg.ShowShieldPercentInHpText = def.ShowShieldPercentInHpText;

        _cfg.ShowDamageTrail = def.ShowDamageTrail;
        _cfg.DamageTrailSpeed = def.DamageTrailSpeed;
        _cfg.DamageTrailColor = def.DamageTrailColor;

        _cfg.MpBarMode = def.MpBarMode;
        _cfg.MpBarHeight = def.MpBarHeight;
        _cfg.MpColor = def.MpColor;

        _cfg.EnableLowHpAlert = def.EnableLowHpAlert;
        _cfg.LowHpThresholdPct = def.LowHpThresholdPct;
        _cfg.LowHpBorderColor = def.LowHpBorderColor;
        _cfg.EnableInvulnHighlight = def.EnableInvulnHighlight;
        _cfg.InvulnBorderColor = def.InvulnBorderColor;
        _cfg.WalkingDeadBorderColor = def.WalkingDeadBorderColor;
        _cfg.EnableDispellableRowHighlight = def.EnableDispellableRowHighlight;
        _cfg.DispellableHighlightColor = def.DispellableHighlightColor;

        _cfg.ShowStatusIcons = def.ShowStatusIcons;
        _cfg.StatusPosition = def.StatusPosition;
        _cfg.StatusIconStyle = def.StatusIconStyle;
        _cfg.StatusFilter = def.StatusFilter;
        _cfg.MaxStatusIcons = def.MaxStatusIcons;
        _cfg.StatusIconSize = def.StatusIconSize;
        _cfg.StatusIconGap = def.StatusIconGap;
        _cfg.ShowStatusTimers = def.ShowStatusTimers;
        _cfg.StatusTimerFont = def.StatusTimerFont;
        _cfg.StatusTimerFontSize = def.StatusTimerFontSize;
        _cfg.StatusTimerColor = def.StatusTimerColor;
        _cfg.StatusTimerOutlineColor = def.StatusTimerOutlineColor;
        _cfg.StatusTimerUseLowWarningColor = def.StatusTimerUseLowWarningColor;
        _cfg.StatusTimerLowWarningThreshold = def.StatusTimerLowWarningThreshold;
        _cfg.StatusTimerLowWarningColor = def.StatusTimerLowWarningColor;
        _cfg.StatusTimerDecimalThreshold = def.StatusTimerDecimalThreshold;
        _cfg.StatusTimerPosition = def.StatusTimerPosition;
        _cfg.StatusTimerOffsetX = def.StatusTimerOffsetX;
        _cfg.StatusTimerOffsetY = def.StatusTimerOffsetY;

        _cfg.ShowStatusStacks = def.ShowStatusStacks;
        _cfg.StatusStackFont = def.StatusStackFont;
        _cfg.StatusStackFontSize = def.StatusStackFontSize;
        _cfg.StatusStackColor = def.StatusStackColor;
        _cfg.StatusStackOutlineColor = def.StatusStackOutlineColor;
        _cfg.StatusStackPosition = def.StatusStackPosition;
        _cfg.StatusStackOffsetX = def.StatusStackOffsetX;
        _cfg.StatusStackOffsetY = def.StatusStackOffsetY;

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

        _cfg.ShowCastBar = def.ShowCastBar;
        _cfg.CastBarStyle = def.CastBarStyle;
        _cfg.CastBarFilter = def.CastBarFilter;
        _cfg.CastBarSkipSelf = def.CastBarSkipSelf;
        _cfg.CastBarShowRaiseTarget = def.CastBarShowRaiseTarget;
        _cfg.CastBarShowIcon = def.CastBarShowIcon;
        _cfg.CastBarShowTime = def.CastBarShowTime;
        _cfg.CastBarHeight = def.CastBarHeight;
        _cfg.CastBarOutsideWidth = def.CastBarOutsideWidth;
        _cfg.CastBarOutsideGap = def.CastBarOutsideGap;
        _cfg.CastBarFontSize = def.CastBarFontSize;
        _cfg.CastBarNormalColor = def.CastBarNormalColor;
        _cfg.CastBarHealColor = def.CastBarHealColor;
        _cfg.CastBarRaiseColor = def.CastBarRaiseColor;
        _cfg.CastBarLimitBreakColor = def.CastBarLimitBreakColor;

        _state.Reset();
        _saveConfig();
    }

    public void DrawSettings()
    {
        bool changed = false;

        if (ImGui.BeginTabBar("PartyListTabs"))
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

            if (ImGui.BeginTabItem("护盾与仇恨"))
            {
                changed |= DrawMechanicsTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("状态图标"))
            {
                changed |= DrawStatusTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("队友咏唱条"))
            {
                changed |= DrawCastBarTab();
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

        bool en = _cfg.Enabled;
        if (ImGui.Checkbox("启用小队列表", ref en)) { _cfg.Enabled = en; c = true; }
        ImGui.SameLine();
        bool hideVanilla = _cfg.HideVanillaPartyList;
        if (ImGui.Checkbox("隐藏原版小队列表 (_PartyList)", ref hideVanilla)) { _cfg.HideVanillaPartyList = hideVanilla; c = true; }

        bool showSolo = _cfg.ShowSolo;
        if (ImGui.Checkbox("单人时也显示小队列表", ref showSolo)) { _cfg.ShowSolo = showSolo; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("排列与尺寸");

        int dir = (int)_cfg.LayoutDirection;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("排列方向", ref dir, DirectionLabels, DirectionLabels.Length))
        {
            _cfg.LayoutDirection = (PartyLayoutDirection)dir;
            c = true;
        }

        if (_cfg.LayoutDirection == PartyLayoutDirection.GridHorizontal)
        {
            int cols = _cfg.GridColumns;
            ImGui.SetNextItemWidth(180f);
            if (ImGui.SliderInt("每行列数", ref cols, 1, 8)) { _cfg.GridColumns = cols; c = true; }
        }

        float rw = _cfg.RowWidth, rh = _cfg.RowHeight, rs = _cfg.RowSpacing, cs = _cfg.ColumnSpacing, sc = _cfg.Scale;
        ImGui.SetNextItemWidth(200f);
        if (ImGui.SliderFloat("单行宽度 (px)", ref rw, 100f, 320f, "%.0f")) { _cfg.RowWidth = rw; c = true; }
        ImGui.SetNextItemWidth(200f);
        if (ImGui.SliderFloat("单行高度 (px)", ref rh, 20f, 52f, "%.0f")) { _cfg.RowHeight = rh; c = true; }
        ImGui.SetNextItemWidth(200f);
        if (ImGui.SliderFloat("行间距 (px)", ref rs, 0f, 16f, "%.0f")) { _cfg.RowSpacing = rs; c = true; }
        if (_cfg.LayoutDirection == PartyLayoutDirection.GridHorizontal)
        {
            ImGui.SetNextItemWidth(200f);
            if (ImGui.SliderFloat("列间距 (px)", ref cs, 0f, 20f, "%.0f")) { _cfg.ColumnSpacing = cs; c = true; }
        }
        ImGui.SetNextItemWidth(200f);
        if (ImGui.SliderFloat("额外缩放倍率", ref sc, 0.60f, 2.00f, "%.2f")) { _cfg.Scale = sc; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("定位锚点");

        bool anchor = _cfg.AnchorToVanillaHud;
        if (ImGui.Checkbox("左上角锚定原版 _PartyList（在游戏「界面设置」中拖动）", ref anchor)) { _cfg.AnchorToVanillaHud = anchor; c = true; }

        if (_cfg.AnchorToVanillaHud)
        {
            bool fs = _cfg.FollowVanillaHudScale;
            if (ImGui.Checkbox("同步原版 HUD 缩放", ref fs)) { _cfg.FollowVanillaHudScale = fs; c = true; }
            ImGui.SameLine();
            bool ph = _cfg.PreviewInHudLayout;
            if (ImGui.Checkbox("界面设置中自动显示 4 人预览", ref ph)) { _cfg.PreviewInHudLayout = ph; c = true; }

            float ox = _cfg.OffsetX, oy = _cfg.OffsetY;
            ImGui.SetNextItemWidth(150f);
            if (ImGui.DragFloat("偏移 X", ref ox, 1f, -400f, 400f, "%.0f px")) { _cfg.OffsetX = ox; c = true; }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(150f);
            if (ImGui.DragFloat("偏移 Y", ref oy, 1f, -400f, 400f, "%.0f px")) { _cfg.OffsetY = oy; c = true; }
        }
        else
        {
            float x = _cfg.X, y = _cfg.Y;
            ImGui.SetNextItemWidth(150f);
            if (ImGui.DragFloat("X 坐标", ref x, 1f, 0f, 3840f, "%.0f")) { _cfg.X = x; c = true; }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(150f);
            if (ImGui.DragFloat("Y 坐标", ref y, 1f, 0f, 2160f, "%.0f")) { _cfg.Y = y; c = true; }
        }

        int layer = (int)_cfg.OverlayLayer;
        ImGui.SetNextItemWidth(250f);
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

        int tex = (int)_cfg.BarTexture;
        ImGui.SetNextItemWidth(250f);
        if (ImGui.Combo("血条材质", ref tex, UiTextureLibrary.StyleLabels, UiTextureLibrary.StyleLabels.Length)) { _cfg.BarTexture = (BarTextureStyle)tex; c = true; }

        float border = _cfg.BorderThickness;
        ImGui.SetNextItemWidth(200f);
        if (ImGui.SliderFloat("边框厚度 (px)", ref border, 0f, 3f, "%.0f")) { _cfg.BorderThickness = border; c = true; }

        Vector4 bc = _cfg.BorderColor;
        if (ImGui.ColorEdit4("默认边框色", ref bc)) { _cfg.BorderColor = bc; c = true; }
        Vector4 bg = _cfg.BackgroundColor;
        if (ImGui.ColorEdit4("暗底背景色", ref bg)) { _cfg.BackgroundColor = bg; c = true; }

        ImGui.Separator();
        bool darkMode = _cfg.DarkModeHealth;
        if (ImGui.Checkbox("暗黑血条模式（深色血条 + 职业色名字）", ref darkMode)) { _cfg.DarkModeHealth = darkMode; c = true; }
        if (_cfg.DarkModeHealth)
        {
            Vector4 df = _cfg.DarkHealthFillColor;
            if (ImGui.ColorEdit4("暗黑血条底色", ref df)) { _cfg.DarkHealthFillColor = df; c = true; }
        }

        bool useJob = _cfg.UseJobColors;
        if (ImGui.Checkbox("使用职业代表色", ref useJob)) { _cfg.UseJobColors = useJob; c = true; }
        if (!_cfg.UseJobColors)
        {
            Vector4 cc = _cfg.CustomHpColor;
            if (ImGui.ColorEdit4("自定义血条色", ref cc)) { _cfg.CustomHpColor = cc; c = true; }
        }

        Vector4 dead = _cfg.DeadColor;
        if (ImGui.ColorEdit4("阵亡灰化色", ref dead)) { _cfg.DeadColor = dead; c = true; }
        Vector4 raised = _cfg.RaisedColor;
        if (ImGui.ColorEdit4("已复活提示色", ref raised)) { _cfg.RaisedColor = raised; c = true; }

        float oza = _cfg.OutOfZoneAlpha;
        ImGui.SetNextItemWidth(200f);
        if (ImGui.SliderFloat("跨区/离线透明度", ref oza, 0.25f, 1.0f, "%.2f")) { _cfg.OutOfZoneAlpha = oza; c = true; }

        ImGui.Separator();
        bool sel = _cfg.ShowSelectedIndicator;
        if (ImGui.Checkbox("显示当前选中目标高亮竖条", ref sel)) { _cfg.ShowSelectedIndicator = sel; c = true; }
        if (_cfg.ShowSelectedIndicator)
        {
            Vector4 sc = _cfg.SelectedIndicatorColor;
            if (ImGui.ColorEdit4("选中高亮颜色", ref sc)) { _cfg.SelectedIndicatorColor = sc; c = true; }
        }

        int mpMode = (int)_cfg.MpBarMode;
        ImGui.SetNextItemWidth(230f);
        if (ImGui.Combo("蓝条 (MP) 显示策略", ref mpMode, MpModeLabels, MpModeLabels.Length)) { _cfg.MpBarMode = (PartyMpBarMode)mpMode; c = true; }
        if (_cfg.MpBarMode != PartyMpBarMode.Hidden)
        {
            float mh = _cfg.MpBarHeight;
            ImGui.SetNextItemWidth(180f);
            if (ImGui.SliderFloat("蓝条高度", ref mh, 2f, 8f, "%.0f px")) { _cfg.MpBarHeight = mh; c = true; }
            Vector4 mc = _cfg.MpColor;
            if (ImGui.ColorEdit4("蓝条颜色", ref mc)) { _cfg.MpColor = mc; c = true; }
        }

        return c;
    }

    private bool DrawMechanicsTab()
    {
        bool c = false;

        ImGui.TextUnformatted("左侧职业与仇恨槽");
        bool ji = _cfg.ShowJobIcon;
        if (ImGui.Checkbox("显示职业图标", ref ji)) { _cfg.ShowJobIcon = ji; c = true; }
        ImGui.SameLine();
        bool er = _cfg.ShowEnmityRank;
        if (ImGui.Checkbox("显示仇恨顺位 (A/2..8)", ref er)) { _cfg.ShowEnmityRank = er; c = true; }
        ImGui.SameLine();
        bool eb = _cfg.ShowEnmityBar;
        if (ImGui.Checkbox("显示迷你仇恨条", ref eb)) { _cfg.ShowEnmityBar = eb; c = true; }

        if (_cfg.ShowEnmityRank || _cfg.ShowEnmityBar)
        {
            Vector4 e1 = _cfg.EnmityTopColor;
            if (ImGui.ColorEdit4("一仇 (A) 颜色", ref e1)) { _cfg.EnmityTopColor = e1; c = true; }
            Vector4 e2 = _cfg.EnmitySecondColor;
            if (ImGui.ColorEdit4("二仇 (2) 颜色", ref e2)) { _cfg.EnmitySecondColor = e2; c = true; }
        }

        ImGui.Separator();
        ImGui.TextUnformatted("吸收盾与掉血残影");
        bool sh = _cfg.ShowShieldBar;
        if (ImGui.Checkbox("显示吸收盾层 (Overshield + EHP)", ref sh)) { _cfg.ShowShieldBar = sh; c = true; }
        if (_cfg.ShowShieldBar)
        {
            Vector4 sc = _cfg.ShieldColor;
            if (ImGui.ColorEdit4("护盾颜色", ref sc)) { _cfg.ShieldColor = sc; c = true; }
            bool sp = _cfg.ShowShieldPercentInHpText;
            if (ImGui.Checkbox("血量文字附带 (+XX%)", ref sp)) { _cfg.ShowShieldPercentInHpText = sp; c = true; }
        }

        bool tr = _cfg.ShowDamageTrail;
        if (ImGui.Checkbox("显示受击延迟残影", ref tr)) { _cfg.ShowDamageTrail = tr; c = true; }
        if (_cfg.ShowDamageTrail)
        {
            float ts = _cfg.DamageTrailSpeed;
            ImGui.SetNextItemWidth(200f);
            if (ImGui.SliderFloat("残影追赶速度", ref ts, 1f, 12f, "%.1f")) { _cfg.DamageTrailSpeed = ts; c = true; }
        }

        ImGui.Separator();
        ImGui.TextUnformatted("整行边框高亮提醒");
        bool disp = _cfg.EnableDispellableRowHighlight;
        if (ImGui.Checkbox("存在可驱散 Debuff 时整行亮青边框", ref disp)) { _cfg.EnableDispellableRowHighlight = disp; c = true; }
        if (_cfg.EnableDispellableRowHighlight)
        {
            Vector4 dc = _cfg.DispellableHighlightColor;
            if (ImGui.ColorEdit4("可驱散警示色", ref dc)) { _cfg.DispellableHighlightColor = dc; c = true; }
        }

        bool inv = _cfg.EnableInvulnHighlight;
        if (ImGui.Checkbox("无敌 / 死而不僵高亮", ref inv)) { _cfg.EnableInvulnHighlight = inv; c = true; }
        bool low = _cfg.EnableLowHpAlert;
        if (ImGui.Checkbox("低血量红框预警", ref low)) { _cfg.EnableLowHpAlert = low; c = true; }
        if (_cfg.EnableLowHpAlert)
        {
            float lt = _cfg.LowHpThresholdPct;
            ImGui.SetNextItemWidth(180f);
            if (ImGui.SliderFloat("低血量阈值 (%)", ref lt, 5f, 60f, "%.0f%%")) { _cfg.LowHpThresholdPct = lt; c = true; }
        }

        return c;
    }

    private bool DrawStatusTab()
    {
        bool c = false;

        bool show = _cfg.ShowStatusIcons;
        if (ImGui.Checkbox("显示队友状态图标 (最多 6 个)", ref show)) { _cfg.ShowStatusIcons = show; c = true; }
        if (!_cfg.ShowStatusIcons) return c;

        int pos = (int)_cfg.StatusPosition;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("图标位置", ref pos, StatusPosLabels, StatusPosLabels.Length)) { _cfg.StatusPosition = (PartyStatusPosition)pos; c = true; }

        int style = (int)_cfg.StatusIconStyle;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("图标比例样式", ref style, StatusIconStyleLabels, StatusIconStyleLabels.Length)) { _cfg.StatusIconStyle = (PartyStatusIconStyle)style; c = true; }

        int flt = (int)_cfg.StatusFilter;
        ImGui.SetNextItemWidth(260f);
        if (ImGui.Combo("过滤策略", ref flt, StatusFilterLabels, StatusFilterLabels.Length)) { _cfg.StatusFilter = (PartyStatusFilterMode)flt; c = true; }

        int max = _cfg.MaxStatusIcons;
        ImGui.SetNextItemWidth(180f);
        if (ImGui.SliderInt("最多显示数量", ref max, 1, 6)) { _cfg.MaxStatusIcons = max; c = true; }

        float sz = _cfg.StatusIconSize;
        ImGui.SetNextItemWidth(180f);
        if (ImGui.SliderFloat("图标高度 (px)", ref sz, 14f, 30f, "%.0f")) { _cfg.StatusIconSize = sz; c = true; }

        float gap = _cfg.StatusIconGap;
        ImGui.SetNextItemWidth(180f);
        if (ImGui.SliderFloat("图标间距 (px)", ref gap, 0f, 8f, "%.0f")) { _cfg.StatusIconGap = gap; c = true; }

        bool tm = _cfg.ShowStatusTimers;
        if (ImGui.Checkbox("显示剩余倒计时", ref tm)) { _cfg.ShowStatusTimers = tm; c = true; }
        ImGui.SameLine();
        bool stk = _cfg.ShowStatusStacks;
        if (ImGui.Checkbox("叠加额外层数角标 (原生图标已自带)", ref stk)) { _cfg.ShowStatusStacks = stk; c = true; }
        ImGui.SameLine();
        bool tt = _cfg.ShowStatusTooltips;
        if (ImGui.Checkbox("悬停显示原生说明 Tooltip", ref tt)) { _cfg.ShowStatusTooltips = tt; c = true; }

        if (_cfg.ShowStatusTimers)
        {
            ImGui.Separator();
            if (ImGui.TreeNodeEx("倒计时文字自定义", ImGuiTreeNodeFlags.DefaultOpen))
            {
                int tFont = (int)_cfg.StatusTimerFont;
                ImGui.SetNextItemWidth(220f);
                if (ImGui.Combo("倒计时字体", ref tFont, FontLabels, FontLabels.Length)) { _cfg.StatusTimerFont = (CastFontChoice)tFont; c = true; }

                int tSize = _cfg.StatusTimerFontSize > 0 ? _cfg.StatusTimerFontSize : 9;
                ImGui.SetNextItemWidth(160f);
                if (ImGui.SliderInt("倒计时字号", ref tSize, 6, 20)) { _cfg.StatusTimerFontSize = tSize; c = true; }

                int tPos = (int)_cfg.StatusTimerPosition;
                ImGui.SetNextItemWidth(220f);
                if (ImGui.Combo("倒计时位置", ref tPos, StatusTimerPosLabels, StatusTimerPosLabels.Length)) { _cfg.StatusTimerPosition = (PartyStatusTimerPosition)tPos; c = true; }

                float tOx = _cfg.StatusTimerOffsetX;
                ImGui.SetNextItemWidth(140f);
                if (ImGui.SliderFloat("倒计时 X 偏移", ref tOx, -20f, 20f, "%.0f")) { _cfg.StatusTimerOffsetX = tOx; c = true; }
                ImGui.SameLine();
                float tOy = _cfg.StatusTimerOffsetY;
                ImGui.SetNextItemWidth(140f);
                if (ImGui.SliderFloat("倒计时 Y 偏移", ref tOy, -20f, 20f, "%.0f")) { _cfg.StatusTimerOffsetY = tOy; c = true; }

                float tDec = _cfg.StatusTimerDecimalThreshold;
                ImGui.SetNextItemWidth(180f);
                if (ImGui.SliderFloat("小数显示阈值 (秒, 0=仅整数)", ref tDec, 0f, 30f, "%.0f")) { _cfg.StatusTimerDecimalThreshold = tDec; c = true; }

                Vector4 tCol = _cfg.StatusTimerColor;
                if (ImGui.ColorEdit4("倒计时颜色", ref tCol)) { _cfg.StatusTimerColor = tCol; c = true; }
                Vector4 tOut = _cfg.StatusTimerOutlineColor;
                if (ImGui.ColorEdit4("倒计时描边色", ref tOut)) { _cfg.StatusTimerOutlineColor = tOut; c = true; }

                bool tWarn = _cfg.StatusTimerUseLowWarningColor;
                if (ImGui.Checkbox("临近结束变色提醒", ref tWarn)) { _cfg.StatusTimerUseLowWarningColor = tWarn; c = true; }
                if (_cfg.StatusTimerUseLowWarningColor)
                {
                    float tWarnSec = _cfg.StatusTimerLowWarningThreshold;
                    ImGui.SetNextItemWidth(160f);
                    if (ImGui.SliderFloat("提醒阈值 (秒)", ref tWarnSec, 1f, 15f, "%.0f")) { _cfg.StatusTimerLowWarningThreshold = tWarnSec; c = true; }
                    Vector4 tWarnCol = _cfg.StatusTimerLowWarningColor;
                    if (ImGui.ColorEdit4("提醒颜色", ref tWarnCol)) { _cfg.StatusTimerLowWarningColor = tWarnCol; c = true; }
                }

                ImGui.TreePop();
            }
        }

        if (_cfg.ShowStatusStacks)
        {
            ImGui.Separator();
            if (ImGui.TreeNodeEx("层数角标自定义", ImGuiTreeNodeFlags.DefaultOpen))
            {
                int sFont = (int)_cfg.StatusStackFont;
                ImGui.SetNextItemWidth(220f);
                if (ImGui.Combo("层数字体", ref sFont, FontLabels, FontLabels.Length)) { _cfg.StatusStackFont = (CastFontChoice)sFont; c = true; }

                int sSize = _cfg.StatusStackFontSize > 0 ? _cfg.StatusStackFontSize : 8;
                ImGui.SetNextItemWidth(160f);
                if (ImGui.SliderInt("层数字号", ref sSize, 6, 18)) { _cfg.StatusStackFontSize = sSize; c = true; }

                int sPos = (int)_cfg.StatusStackPosition;
                ImGui.SetNextItemWidth(220f);
                if (ImGui.Combo("层数位置", ref sPos, StatusStackPosLabels, StatusStackPosLabels.Length)) { _cfg.StatusStackPosition = (PartyStatusStackPosition)sPos; c = true; }

                float sOx = _cfg.StatusStackOffsetX;
                ImGui.SetNextItemWidth(140f);
                if (ImGui.SliderFloat("层数 X 偏移", ref sOx, -20f, 20f, "%.0f")) { _cfg.StatusStackOffsetX = sOx; c = true; }
                ImGui.SameLine();
                float sOy = _cfg.StatusStackOffsetY;
                ImGui.SetNextItemWidth(140f);
                if (ImGui.SliderFloat("层数 Y 偏移", ref sOy, -20f, 20f, "%.0f")) { _cfg.StatusStackOffsetY = sOy; c = true; }

                Vector4 sCol = _cfg.StatusStackColor;
                if (ImGui.ColorEdit4("层数颜色", ref sCol)) { _cfg.StatusStackColor = sCol; c = true; }
                Vector4 sOut = _cfg.StatusStackOutlineColor;
                if (ImGui.ColorEdit4("层数描边色", ref sOut)) { _cfg.StatusStackOutlineColor = sOut; c = true; }

                ImGui.TreePop();
            }
        }

        ImGui.Spacing();
        ImGui.TextDisabled("优先级顺序：可驱散 Debuff (亮青框) > 死而不僵/复活/无敌 (金框) > 有害 Debuff (红框) > 关键减伤/护盾 > 其他 Buff");
        return c;
    }

    private bool DrawTypographyTab()
    {
        bool c = false;

        int nf = (int)_cfg.NameFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("队友名字体", ref nf, FontLabels, FontLabels.Length)) { _cfg.NameFont = (CastFontChoice)nf; c = true; }
        int nfs = _cfg.NameFontSize;
        ImGui.SetNextItemWidth(160f);
        if (ImGui.SliderInt("名字字号", ref nfs, 9, 20)) { _cfg.NameFontSize = nfs; c = true; }
        int mnc = _cfg.MaxNameChars;
        ImGui.SetNextItemWidth(160f);
        if (ImGui.SliderInt("名字最大字符数 (0=不限)", ref mnc, 0, 24)) { _cfg.MaxNameChars = mnc; c = true; }

        ImGui.Separator();
        int hm = (int)_cfg.HpTextMode;
        ImGui.SetNextItemWidth(230f);
        if (ImGui.Combo("血量文字模式", ref hm, HpTextModeLabels, HpTextModeLabels.Length)) { _cfg.HpTextMode = (PartyHpTextMode)hm; c = true; }
        int hf = (int)_cfg.HpFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("血量字体", ref hf, FontLabels, FontLabels.Length)) { _cfg.HpFont = (CastFontChoice)hf; c = true; }
        int hfs = _cfg.HpFontSize;
        ImGui.SetNextItemWidth(160f);
        if (ImGui.SliderInt("血量字号", ref hfs, 9, 20)) { _cfg.HpFontSize = hfs; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("原生鼠标交互");
        bool inter = _cfg.EnableInteraction;
        if (ImGui.Checkbox("左键点击选中队员", ref inter)) { _cfg.EnableInteraction = inter; c = true; }
        bool menu = _cfg.EnableNativeContextMenu;
        if (ImGui.Checkbox("右键打开原生菜单（拖动 >6px 旋转视角）", ref menu)) { _cfg.EnableNativeContextMenu = menu; c = true; }
        bool mo = _cfg.EnableMouseOverTarget;
        if (ImGui.Checkbox("悬停支持 <mo> 宏", ref mo)) { _cfg.EnableMouseOverTarget = mo; c = true; }

        return c;
    }

    private bool DrawCastBarTab()
    {
        bool c = false;

        bool show = _cfg.ShowCastBar;
        if (ImGui.Checkbox("启用小队列表队友咏唱条", ref show)) { _cfg.ShowCastBar = show; c = true; }
        ImGui.TextDisabled("默认与蓝条共用行底槽位：有读条时自动覆盖蓝条（无论是否显示蓝条），零行高跳动。");

        int st = (int)_cfg.CastBarStyle;
        ImGui.SetNextItemWidth(250f);
        if (ImGui.Combo("显示样式", ref st, CastStyleLabels, CastStyleLabels.Length)) { _cfg.CastBarStyle = (PartyCastBarStyle)st; c = true; }

        int flt = (int)_cfg.CastBarFilter;
        ImGui.SetNextItemWidth(250f);
        if (ImGui.Combo("读条过滤", ref flt, CastFilterLabels, CastFilterLabels.Length)) { _cfg.CastBarFilter = (PartyCastBarFilterMode)flt; c = true; }

        bool skipSelf = _cfg.CastBarSkipSelf;
        if (ImGui.Checkbox("跳过本人（已有主咏唱条时不重复显示）", ref skipSelf)) { _cfg.CastBarSkipSelf = skipSelf; c = true; }
        bool raiseTgt = _cfg.CastBarShowRaiseTarget;
        if (ImGui.Checkbox("复活技能标注目标队友名（如：复活 → 武士）", ref raiseTgt)) { _cfg.CastBarShowRaiseTarget = raiseTgt; c = true; }
        bool showIcon = _cfg.CastBarShowIcon;
        if (ImGui.Checkbox("显示技能图标", ref showIcon)) { _cfg.CastBarShowIcon = showIcon; c = true; }
        bool showTime = _cfg.CastBarShowTime;
        if (ImGui.Checkbox("显示剩余时间", ref showTime)) { _cfg.CastBarShowTime = showTime; c = true; }

        ImGui.Separator();
        float ch = _cfg.CastBarHeight;
        ImGui.SetNextItemWidth(200f);
        if (ImGui.SliderFloat("咏唱条高度", ref ch, 6f, 18f, "%.0f")) { _cfg.CastBarHeight = ch; c = true; }
        int cfs = _cfg.CastBarFontSize;
        ImGui.SetNextItemWidth(200f);
        if (ImGui.SliderInt("咏唱字号", ref cfs, 7, 16)) { _cfg.CastBarFontSize = cfs; c = true; }

        if (_cfg.CastBarStyle is PartyCastBarStyle.OutsideLeft or PartyCastBarStyle.OutsideRight)
        {
            float cw = _cfg.CastBarOutsideWidth;
            ImGui.SetNextItemWidth(200f);
            if (ImGui.SliderFloat("外置宽度", ref cw, 60f, 220f, "%.0f")) { _cfg.CastBarOutsideWidth = cw; c = true; }
            float cg = _cfg.CastBarOutsideGap;
            ImGui.SetNextItemWidth(200f);
            if (ImGui.SliderFloat("外置间距", ref cg, 0f, 16f, "%.0f")) { _cfg.CastBarOutsideGap = cg; c = true; }
        }

        ImGui.Separator();
        Vector4 cn = _cfg.CastBarNormalColor;
        if (ImGui.ColorEdit4("常规读条色", ref cn, ImGuiColorEditFlags.AlphaBar)) { _cfg.CastBarNormalColor = cn; c = true; }
        Vector4 chl = _cfg.CastBarHealColor;
        if (ImGui.ColorEdit4("治疗 / 护盾色", ref chl, ImGuiColorEditFlags.AlphaBar)) { _cfg.CastBarHealColor = chl; c = true; }
        Vector4 cr = _cfg.CastBarRaiseColor;
        if (ImGui.ColorEdit4("复活技能高亮色", ref cr, ImGuiColorEditFlags.AlphaBar)) { _cfg.CastBarRaiseColor = cr; c = true; }
        Vector4 clb = _cfg.CastBarLimitBreakColor;
        if (ImGui.ColorEdit4("极限技 (LB) 高亮色", ref clb, ImGuiColorEditFlags.AlphaBar)) { _cfg.CastBarLimitBreakColor = clb; c = true; }

        return c;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _addonHider.SetHidden(VanillaPartyListAddonName, false);
        if (_overlayController != null && _node != null)
        {
            try { _overlayController.RemoveNode(_node); } catch { }
        }
        _node?.Dispose();
        _node = null;
    }
}
