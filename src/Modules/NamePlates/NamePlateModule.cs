using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Overlay.UiOverlay;

namespace FElvUI.Modules.NamePlates;

internal sealed unsafe class NamePlateModule : IUiRedrawModule
{
    private const string VanillaEnemyCastBarAddonName = "CastBarEnemy";
    private const string VanillaTargetCastBarAddonName = "_TargetInfoCastBar";
    private const string VanillaMergedTargetInfoAddonName = "_TargetInfo";
    private const uint MergedTargetInfoCastNodeId = 10;

    private readonly NamePlateConfig _cfg;
    private readonly UiTextureLibrary _textures;
    private readonly VanillaAddonHider _addonHider;
    private readonly IObjectTable _objectTable;
    private readonly ActionMetadataResolver _resolver;
    private readonly IPluginLog _log;
    private readonly Action _saveConfig;
    private readonly Func<bool>? _isExternalHudTargetCastHidden;
    private readonly NamePlateState _state = new();

    private OverlayController? _overlayController;
    private NamePlateOverlayNode? _node;
    private bool _hidMergedCastNode;
    private bool _loggedCastHideDiag;
    private bool _disposed;

    public string Id => "name_plates";
    public string DisplayName => "头顶名牌";
    public string Category => "战斗信息";
    public OverlayNode? RootOverlayNode => _node;

    public bool WantsHideVanillaHudCastBar => !_disposed && _cfg.Enabled && _cfg.ShowCastBar && _cfg.HideVanillaHudTargetCastBar;

    public bool IsEnabled
    {
        get => _cfg.Enabled;
        set
        {
            if (_cfg.Enabled == value) return;
            _cfg.Enabled = value;
            if (!value)
            {
                _state.RestoreAllVanillaSlots();
                _node?.HideAll();
                _addonHider.SetHidden(VanillaEnemyCastBarAddonName, false);
                bool extHide = _isExternalHudTargetCastHidden?.Invoke() == true;
                if (!extHide)
                {
                    _addonHider.SetHidden(VanillaTargetCastBarAddonName, false);
                    SyncMergedTargetInfoCastBar(false);
                }
            }
            _saveConfig();
        }
    }

    public NamePlatePreviewMode PreviewMode { get; set; } = NamePlatePreviewMode.Off;

    private static readonly string[] PreviewLabels =
    [
        "关闭",
        "敌怪与队友",
    ];

    public string[] PreviewModeLabels => PreviewLabels;
    public int PreviewModeIndex
    {
        get => (int)PreviewMode;
        set => PreviewMode = (NamePlatePreviewMode)Math.Clamp(value, 0, PreviewLabels.Length - 1);
    }
    public int DefaultEditPreviewIndex => (int)NamePlatePreviewMode.BossAndAdd;
    public bool SupportsHudPositionEdit => false;
    public string? PositionEditHint => "跟随目标头顶位置";

    public bool TryGetEditScreenRect(out Vector2 topLeftScreen, out Vector2 sizeScreen)
    {
        topLeftScreen = Vector2.Zero;
        sizeScreen = Vector2.Zero;
        return false;
    }

    public void ApplyEditDragDelta(Vector2 deltaScreen) { }

    private static readonly string[] ColorModeLabels = ["仇恨智能染色", "统一敌对色"];
    private static readonly string[] LayoutStyleLabels = ["悬浮双端对齐", "居中经典"];
    private static readonly string[] HpTextModeLabels = ["仅百分比", "缩写 | 百分比", "仅缩写血量", "隐藏", "缩写 (百分比)"];
    private static readonly string[] StatusIconStyleLabels = ["原生盾形比例", "等比方框"];
    private static readonly string[] FontLabels = PlayerCastBarConfig.FontChoiceLabels;
    private static readonly string[] FriendlyStyleLabels =
    [
        "纯名与掉血细条",
        "常驻小血条",
        "纯名显示",
        "仅职业图标",
    ];
    private static readonly string[] FriendlyNameFormatLabels =
    [
        "玩家原名",
        "中文职业名",
        "英文职业缩写",
        "玩家名 [缩写]",
    ];

    public NamePlateModule(
        NamePlateConfig cfg,
        UiTextureLibrary textures,
        VanillaAddonHider addonHider,
        IObjectTable objectTable,
        ActionMetadataResolver resolver,
        IPluginLog log,
        Action saveConfig,
        Func<bool>? isExternalHudTargetCastHidden = null)
    {
        _cfg = cfg;
        _textures = textures;
        _addonHider = addonHider;
        _objectTable = objectTable;
        _resolver = resolver;
        _log = log;
        _saveConfig = saveConfig;
        _isExternalHudTargetCastHidden = isExternalHudTargetCastHidden;
    }

    public void Initialize(OverlayController overlayController)
    {
        _overlayController = overlayController;
        _node = new NamePlateOverlayNode(_cfg, _textures);
        _overlayController.AddNode(_node);
        bool hideOverheadCast = _cfg.Enabled && _cfg.ShowCastBar && _cfg.HideVanillaTargetCastBar;
        bool hideHudCast = (_cfg.Enabled && _cfg.ShowCastBar && _cfg.HideVanillaHudTargetCastBar) || (_isExternalHudTargetCastHidden?.Invoke() == true);
        _addonHider.SetHidden(VanillaEnemyCastBarAddonName, hideOverheadCast);
        _addonHider.SetHidden(VanillaTargetCastBarAddonName, hideHudCast);
    }

    public void Update(in UiFrameContext ctx)
    {
        if (_disposed || _node == null) return;

        bool shouldHideOverheadCast = ctx.PluginEnabled && _cfg.Enabled && _cfg.ShowCastBar && _cfg.HideVanillaTargetCastBar && ctx.IsLoggedIn;
        bool shouldHideHudCast = ctx.PluginEnabled && ((_cfg.Enabled && _cfg.ShowCastBar && _cfg.HideVanillaHudTargetCastBar) || (_isExternalHudTargetCastHidden?.Invoke() == true)) && ctx.IsLoggedIn;
        _addonHider.SetHidden(VanillaEnemyCastBarAddonName, shouldHideOverheadCast);
        _addonHider.SetHidden(VanillaTargetCastBarAddonName, shouldHideHudCast);
        SyncMergedTargetInfoCastBar(shouldHideHudCast);

        if ((shouldHideOverheadCast || shouldHideHudCast) && !_loggedCastHideDiag)
            TryLogCastBarHideDiag();

        if (!_cfg.Enabled || !ctx.IsLoggedIn || ctx.HideGlobalUi)
        {
            _state.RestoreAllVanillaSlots();
            _node.HideAll();
            return;
        }

        var snapshot = _state.Update(_cfg, ctx, _objectTable, _resolver, PreviewMode, _log);
        _node.ApplySnapshot(snapshot);
    }

    public void ResetDefaults()
    {
        var d = NamePlateConfig.CreateDefault();
        _cfg.OnlyInCombat = d.OnlyInCombat;
        _cfg.EnableEnemyPlates = d.EnableEnemyPlates;
        _cfg.EnablePvpEnemyPlates = d.EnablePvpEnemyPlates;
        _cfg.EnableFriendlyPartyPlates = d.EnableFriendlyPartyPlates;
        _cfg.FriendlyIncludeSelf = d.FriendlyIncludeSelf;
        _cfg.FriendlyOnlyWhenInjured = d.FriendlyOnlyWhenInjured;
        _cfg.FriendlyStyle = d.FriendlyStyle;
        _cfg.FriendlySmartBarThresholdPct = d.FriendlySmartBarThresholdPct;
        _cfg.FriendlyNameFormat = d.FriendlyNameFormat;
        _cfg.FriendlyWidth = d.FriendlyWidth;
        _cfg.FriendlyHeight = d.FriendlyHeight;
        _cfg.FriendlyScale = d.FriendlyScale;
        _cfg.SelfScale = d.SelfScale;
        _cfg.FriendlyTargetScaleMultiplier = d.FriendlyTargetScaleMultiplier;
        _cfg.FriendlyNameFontSize = d.FriendlyNameFontSize;
        _cfg.FriendlyAlpha = d.FriendlyAlpha;
        _cfg.FriendlyUseJobColor = d.FriendlyUseJobColor;
        _cfg.FriendlyShowJobIcon = d.FriendlyShowJobIcon;
        _cfg.FriendlyJobIconStyle = d.FriendlyJobIconStyle;
        _cfg.FriendlyJobIconSize = d.FriendlyJobIconSize;
        _cfg.FriendlyShowShieldBar = d.FriendlyShowShieldBar;
        _cfg.FriendlyShieldColor = d.FriendlyShieldColor;
        _cfg.FriendlyShowDead = d.FriendlyShowDead;
        _cfg.FriendlyShowDispellable = d.FriendlyShowDispellable;
        _cfg.FriendlyDispellableColor = d.FriendlyDispellableColor;
        _cfg.FriendlyShowInvulnAlert = d.FriendlyShowInvulnAlert;
        _cfg.FriendlyInvulnColor = d.FriendlyInvulnColor;
        _cfg.FriendlyWalkingDeadColor = d.FriendlyWalkingDeadColor;
        _cfg.HideVanillaReplacedVisuals = d.HideVanillaReplacedVisuals;
        _cfg.KeepVanillaHeadMarkers = d.KeepVanillaHeadMarkers;
        _cfg.MaxPlates = d.MaxPlates;
        _cfg.MaxDistance = d.MaxDistance;

        _cfg.LayoutStyle = d.LayoutStyle;
        _cfg.Width = d.Width;
        _cfg.Height = d.Height;
        _cfg.OffsetY = d.OffsetY;
        _cfg.Scale = d.Scale;
        _cfg.FollowVanillaScale = d.FollowVanillaScale;
        _cfg.BossScaleMultiplier = d.BossScaleMultiplier;
        _cfg.TargetScaleMultiplier = d.TargetScaleMultiplier;
        _cfg.NonTargetAlpha = d.NonTargetAlpha;
        _cfg.ShowTargetArrows = d.ShowTargetArrows;
        _cfg.BorderThickness = d.BorderThickness;
        _cfg.BorderColor = d.BorderColor;
        _cfg.TargetBorderColor = d.TargetBorderColor;
        _cfg.FocusBorderColor = d.FocusBorderColor;
        _cfg.BackgroundColor = d.BackgroundColor;

        _cfg.ClampTargetToScreenTop = d.ClampTargetToScreenTop;
        _cfg.TopClampMargin = d.TopClampMargin;
        _cfg.EnableAntiOverlap = d.EnableAntiOverlap;
        _cfg.AntiOverlapPadding = d.AntiOverlapPadding;

        _cfg.BarTexture = d.BarTexture;
        _cfg.DarkModeHealth = d.DarkModeHealth;
        _cfg.DarkHealthFillColor = d.DarkHealthFillColor;
        _cfg.ColorMode = d.ColorMode;
        _cfg.HostileColor = d.HostileColor;
        _cfg.FriendlyColor = d.FriendlyColor;
        _cfg.InvertEnmityForTank = d.InvertEnmityForTank;
        _cfg.TankSecureColor = d.TankSecureColor;
        _cfg.TankLostColor = d.TankLostColor;
        _cfg.ThreatTopColor = d.ThreatTopColor;
        _cfg.ThreatHighColor = d.ThreatHighColor;
        _cfg.ThreatMidColor = d.ThreatMidColor;
        _cfg.ShowDamageTrail = d.ShowDamageTrail;
        _cfg.DamageTrailSpeed = d.DamageTrailSpeed;
        _cfg.DamageTrailColor = d.DamageTrailColor;
        _cfg.ShowExecuteMarker = d.ShowExecuteMarker;
        _cfg.ExecuteThresholdPercent = d.ExecuteThresholdPercent;
        _cfg.ExecuteMarkerColor = d.ExecuteMarkerColor;

        _cfg.ShowName = d.ShowName;
        _cfg.ShowNameIcon = d.ShowNameIcon;
        _cfg.ShowLevel = d.ShowLevel;
        _cfg.ShowTargetLetter = d.ShowTargetLetter;
        _cfg.NameFont = d.NameFont;
        _cfg.NameFontSize = d.NameFontSize;
        _cfg.NameColor = d.NameColor;
        _cfg.HpTextMode = d.HpTextMode;
        _cfg.HpFont = d.HpFont;
        _cfg.HpFontSize = d.HpFontSize;
        _cfg.HpColor = d.HpColor;
        _cfg.TextOutlineColor = d.TextOutlineColor;

        _cfg.ShowCastBar = d.ShowCastBar;
        _cfg.HideVanillaTargetCastBar = d.HideVanillaTargetCastBar;
        _cfg.HideVanillaHudTargetCastBar = d.HideVanillaHudTargetCastBar;
        _cfg.CastBarHeight = d.CastBarHeight;
        _cfg.CastBarGap = d.CastBarGap;
        _cfg.ShowCastIcon = d.ShowCastIcon;
        _cfg.CastBarColor = d.CastBarColor;
        _cfg.InterruptibleCastColor = d.InterruptibleCastColor;
        _cfg.InterruptiblePulseAlert = d.InterruptiblePulseAlert;
        _cfg.CastFontSize = d.CastFontSize;

        _cfg.ShowStatusIcons = d.ShowStatusIcons;
        _cfg.MaxStatusIcons = d.MaxStatusIcons;
        _cfg.StatusIconSize = d.StatusIconSize;
        _cfg.StatusIconGap = d.StatusIconGap;
        _cfg.StatusIconStyle = d.StatusIconStyle;
        _cfg.ShowOwnDebuffs = d.ShowOwnDebuffs;
        _cfg.ShowKeyRaidMitigations = d.ShowKeyRaidMitigations;
        _cfg.ShowStatusTimers = d.ShowStatusTimers;

        _saveConfig();
    }

    public void DrawSettings()
    {
        bool c = false;

        if (ImGui.BeginTabBar("NamePlateTabs"))
        {
            if (ImGui.BeginTabItem("基础与范围"))
            {
                c |= DrawScopeTab();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("队友名牌"))
            {
                c |= DrawFriendlyTab();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("外观与仇恨"))
            {
                c |= DrawAppearanceTab();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("头顶咏唱条"))
            {
                c |= DrawCastBarTab();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("状态图标"))
            {
                c |= DrawStatusTab();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("文字与排版"))
            {
                c |= DrawTypographyTab();
                ImGui.EndTabItem();
            }
            ImGui.EndTabBar();
        }

        if (c)
            _saveConfig();
    }

    private bool DrawScopeTab()
    {
        bool c = false;
        ImGui.TextUnformatted("接管范围与时机");
        bool combatOnly = _cfg.OnlyInCombat;
        if (ImGui.Checkbox("仅在战斗状态下接管", ref combatOnly)) { _cfg.OnlyInCombat = combatOnly; c = true; }
        bool enemy = _cfg.EnableEnemyPlates;
        if (ImGui.Checkbox("接管敌对怪物 / Boss 名牌", ref enemy)) { _cfg.EnableEnemyPlates = enemy; c = true; }
        bool pvp = _cfg.EnablePvpEnemyPlates;
        if (ImGui.Checkbox("接管 PvP 敌对玩家名牌", ref pvp)) { _cfg.EnablePvpEnemyPlates = pvp; c = true; }
        bool party = _cfg.EnableFriendlyPartyPlates;
        if (ImGui.Checkbox("接管小队队友名牌", ref party)) { _cfg.EnableFriendlyPartyPlates = party; c = true; }

        ImGui.Separator();
        bool hideV = _cfg.HideVanillaReplacedVisuals;
        if (ImGui.Checkbox("隐藏已接管原版名牌", ref hideV)) { _cfg.HideVanillaReplacedVisuals = hideV; c = true; }
        bool keepMk = _cfg.KeepVanillaHeadMarkers;
        if (ImGui.Checkbox("保留游戏原生头标", ref keepMk)) { _cfg.KeepVanillaHeadMarkers = keepMk; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("定位保护与防重叠");
        bool clampTop = _cfg.ClampTargetToScreenTop;
        if (ImGui.Checkbox("当前目标 / 焦点 Boss 超出屏幕上边缘时固定在顶部", ref clampTop)) { _cfg.ClampTargetToScreenTop = clampTop; c = true; }
        if (clampTop)
        {
            float margin = _cfg.TopClampMargin;
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.SliderFloat("顶部安全边距 (px)", ref margin, 24f, 160f, "%.0f")) { _cfg.TopClampMargin = margin; c = true; }
        }

        bool antiOverlap = _cfg.EnableAntiOverlap;
        if (ImGui.Checkbox("开启多怪防重叠堆叠", ref antiOverlap)) { _cfg.EnableAntiOverlap = antiOverlap; c = true; }
        if (antiOverlap)
        {
            float pad = _cfg.AntiOverlapPadding;
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.SliderFloat("防重叠最小间距 (px)", ref pad, 0f, 16f, "%.0f")) { _cfg.AntiOverlapPadding = pad; c = true; }
        }

        ImGui.Separator();
        int maxP = _cfg.MaxPlates;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderInt("同屏最大重绘数量", ref maxP, 4, NamePlateFrameSnapshot.MaxPlates)) { _cfg.MaxPlates = maxP; c = true; }
        float maxDist = _cfg.MaxDistance;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("非目标最大显示距离 (米)", ref maxDist, 15f, 100f, "%.0f")) { _cfg.MaxDistance = maxDist; c = true; }
        float offY = _cfg.OffsetY;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("全局垂直偏移 (px)", ref offY, -60f, 60f, "%.0f")) { _cfg.OffsetY = offY; c = true; }

        return c;
    }

    private bool DrawFriendlyTab()
    {
        bool c = false;

        bool en = _cfg.EnableFriendlyPartyPlates;
        if (ImGui.Checkbox("启用小队队友名牌接管", ref en)) { _cfg.EnableFriendlyPartyPlates = en; c = true; }
        bool incSelf = _cfg.FriendlyIncludeSelf;
        if (ImGui.Checkbox("同时接管自己名牌", ref incSelf)) { _cfg.FriendlyIncludeSelf = incSelf; c = true; }
        ImGui.TextDisabled("自动剥离冗长称号与部队简称，不参与敌怪防重叠推挤，完整保留原生点击与头标。");

        ImGui.Separator();
        int styleIdx = (int)_cfg.FriendlyStyle;
        ImGui.SetNextItemWidth(260f);
        if (ImGui.Combo("队友名牌风格", ref styleIdx, FriendlyStyleLabels, FriendlyStyleLabels.Length))
        {
            _cfg.FriendlyStyle = (FriendlyNamePlateStyle)styleIdx;
            c = true;
        }

        if (_cfg.FriendlyStyle == FriendlyNamePlateStyle.NameOnlySmartBar)
        {
            float thr = _cfg.FriendlySmartBarThresholdPct;
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.SliderFloat("掉血细条浮现阈值 (%)", ref thr, 50f, 100f, "%.0f%%")) { _cfg.FriendlySmartBarThresholdPct = thr; c = true; }
        }

        int fmtIdx = (int)_cfg.FriendlyNameFormat;
        ImGui.SetNextItemWidth(260f);
        if (ImGui.Combo("队友名称格式", ref fmtIdx, FriendlyNameFormatLabels, FriendlyNameFormatLabels.Length))
        {
            _cfg.FriendlyNameFormat = (FriendlyNameFormat)fmtIdx;
            c = true;
        }

        float fw = _cfg.FriendlyWidth, fh = _cfg.FriendlyHeight;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("细条宽度 (px)", ref fw, 50f, 180f, "%.0f")) { _cfg.FriendlyWidth = fw; c = true; }
        ImGui.SameLine();
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("细条高度 (px)", ref fh, 4f, 16f, "%.0f")) { _cfg.FriendlyHeight = fh; c = true; }

        float fSc = _cfg.FriendlyScale, sSc = _cfg.SelfScale;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("队友缩放倍率", ref fSc, 0.40f, 2.20f, "%.2f")) { _cfg.FriendlyScale = fSc; c = true; }
        ImGui.SameLine();
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("自己缩放倍率", ref sSc, 0.40f, 2.20f, "%.2f")) { _cfg.SelfScale = sSc; c = true; }
        float fTgtMult = _cfg.FriendlyTargetScaleMultiplier;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("选中友方放大倍率", ref fTgtMult, 0.80f, 1.60f, "%.2f")) { _cfg.FriendlyTargetScaleMultiplier = fTgtMult; c = true; }

        int fFs = _cfg.FriendlyNameFontSize;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderInt("队友名字号", ref fFs, 6, 36)) { _cfg.FriendlyNameFontSize = fFs; c = true; }
        ImGui.SameLine();
        float fAlpha = _cfg.FriendlyAlpha;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("透明度", ref fAlpha, 0.30f, 1.00f, "%.2f")) { _cfg.FriendlyAlpha = fAlpha; c = true; }

        bool showIcon = _cfg.FriendlyShowJobIcon;
        if (ImGui.Checkbox("显示职业图标", ref showIcon)) { _cfg.FriendlyShowJobIcon = showIcon; c = true; }
        if (_cfg.FriendlyShowJobIcon || _cfg.FriendlyStyle == FriendlyNamePlateStyle.IconOnly)
        {
            ImGui.SameLine();
            float isz = _cfg.FriendlyJobIconSize;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderFloat("图标大小", ref isz, 10f, 36f, "%.0f px")) { _cfg.FriendlyJobIconSize = isz; c = true; }

            int jiStyleIdx = (int)_cfg.FriendlyJobIconStyle;
            ImGui.SetNextItemWidth(240f);
            if (ImGui.Combo("职业图标样式", ref jiStyleIdx, JobPalette.JobIconStyleLabels, JobPalette.JobIconStyleLabels.Length))
            {
                _cfg.FriendlyJobIconStyle = (JobIconStyle)jiStyleIdx;
                c = true;
            }
        }

        ImGui.Separator();
        bool useJobCol = _cfg.FriendlyUseJobColor;
        if (ImGui.Checkbox("使用职业色染色", ref useJobCol)) { _cfg.FriendlyUseJobColor = useJobCol; c = true; }
        bool showShield = _cfg.FriendlyShowShieldBar;
        if (ImGui.Checkbox("在细条上显示吸收盾", ref showShield)) { _cfg.FriendlyShowShieldBar = showShield; c = true; }
        if (_cfg.FriendlyShowShieldBar)
        {
            Vector4 sc = _cfg.FriendlyShieldColor;
            if (ImGui.ColorEdit4("队友护盾色", ref sc, ImGuiColorEditFlags.AlphaBar)) { _cfg.FriendlyShieldColor = sc; c = true; }
        }

        bool showDead = _cfg.FriendlyShowDead;
        if (ImGui.Checkbox("保留阵亡与待起队友名牌", ref showDead)) { _cfg.FriendlyShowDead = showDead; c = true; }

        bool showDisp = _cfg.FriendlyShowDispellable;
        if (ImGui.Checkbox("高亮可驱散负面状态", ref showDisp)) { _cfg.FriendlyShowDispellable = showDisp; c = true; }
        if (_cfg.FriendlyShowDispellable)
        {
            Vector4 dc = _cfg.FriendlyDispellableColor;
            if (ImGui.ColorEdit4("可驱散高亮色", ref dc, ImGuiColorEditFlags.AlphaBar)) { _cfg.FriendlyDispellableColor = dc; c = true; }
        }

        bool showInv = _cfg.FriendlyShowInvulnAlert;
        if (ImGui.Checkbox("突出显示坦克无敌 / 死而不僵", ref showInv)) { _cfg.FriendlyShowInvulnAlert = showInv; c = true; }
        if (_cfg.FriendlyShowInvulnAlert)
        {
            Vector4 ic = _cfg.FriendlyInvulnColor;
            if (ImGui.ColorEdit4("无敌高亮色", ref ic, ImGuiColorEditFlags.AlphaBar)) { _cfg.FriendlyInvulnColor = ic; c = true; }
            Vector4 wc = _cfg.FriendlyWalkingDeadColor;
            if (ImGui.ColorEdit4("死而不僵高亮色", ref wc, ImGuiColorEditFlags.AlphaBar)) { _cfg.FriendlyWalkingDeadColor = wc; c = true; }
        }

        return c;
    }

    private bool DrawAppearanceTab()
    {
        bool c = false;
        ImGui.TextUnformatted("尺寸与焦点缩放");
        float w = _cfg.Width;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("血条宽度", ref w, 80f, 260f, "%.0f")) { _cfg.Width = w; c = true; }
        float h = _cfg.Height;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("血条高度", ref h, 6f, 28f, "%.0f")) { _cfg.Height = h; c = true; }
        bool followScale = _cfg.FollowVanillaScale;
        if (ImGui.Checkbox("跟随游戏界面缩放", ref followScale)) { _cfg.FollowVanillaScale = followScale; c = true; }
        float sc = _cfg.Scale;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("敌对额外缩放倍率", ref sc, 0.60f, 1.80f, "%.2f")) { _cfg.Scale = sc; c = true; }
        float bossMult = _cfg.BossScaleMultiplier;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("Boss 放大倍率", ref bossMult, 0.90f, 1.50f, "%.2f")) { _cfg.BossScaleMultiplier = bossMult; c = true; }
        float tgtMult = _cfg.TargetScaleMultiplier;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("敌对当前目标放大倍率", ref tgtMult, 0.90f, 1.50f, "%.2f")) { _cfg.TargetScaleMultiplier = tgtMult; c = true; }
        float nonAlpha = _cfg.NonTargetAlpha;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("非目标透明度", ref nonAlpha, 0.30f, 1.00f, "%.2f")) { _cfg.NonTargetAlpha = nonAlpha; c = true; }
        bool arrows = _cfg.ShowTargetArrows;
        if (ImGui.Checkbox("当前目标两侧显示高亮竖条标记", ref arrows)) { _cfg.ShowTargetArrows = arrows; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("材质、暗黑模式与仇恨染色");
        int texIdx = (int)_cfg.BarTexture;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("血条材质", ref texIdx, UiTextureLibrary.StyleLabels, UiTextureLibrary.StyleLabels.Length))
        {
            _cfg.BarTexture = (BarTextureStyle)texIdx;
            c = true;
        }
        bool dark = _cfg.DarkModeHealth;
        if (ImGui.Checkbox("暗黑血条模式", ref dark)) { _cfg.DarkModeHealth = dark; c = true; }

        int cmIdx = (int)_cfg.ColorMode;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("血条染色策略", ref cmIdx, ColorModeLabels, ColorModeLabels.Length))
        {
            _cfg.ColorMode = (NamePlateColorMode)cmIdx;
            c = true;
        }
        bool invTank = _cfg.InvertEnmityForTank;
        if (ImGui.Checkbox("坦克职业仇恨反色", ref invTank)) { _cfg.InvertEnmityForTank = invTank; c = true; }

        float bt = _cfg.BorderThickness;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("边框粗细", ref bt, 0f, 3f, "%.1f")) { _cfg.BorderThickness = bt; c = true; }

        Vector4 bg = _cfg.BackgroundColor;
        if (ImGui.ColorEdit4("底板背景色", ref bg, ImGuiColorEditFlags.AlphaBar)) { _cfg.BackgroundColor = bg; c = true; }
        Vector4 bc = _cfg.BorderColor;
        if (ImGui.ColorEdit4("默认边框色", ref bc, ImGuiColorEditFlags.AlphaBar)) { _cfg.BorderColor = bc; c = true; }
        Vector4 tc = _cfg.TargetBorderColor;
        if (ImGui.ColorEdit4("目标边框 / 箭头色", ref tc, ImGuiColorEditFlags.AlphaBar)) { _cfg.TargetBorderColor = tc; c = true; }
        Vector4 hc = _cfg.HostileColor;
        if (ImGui.ColorEdit4("基础敌对色", ref hc, ImGuiColorEditFlags.AlphaBar)) { _cfg.HostileColor = hc; c = true; }
        Vector4 tSec = _cfg.TankSecureColor;
        if (ImGui.ColorEdit4("坦克稳仇色", ref tSec, ImGuiColorEditFlags.AlphaBar)) { _cfg.TankSecureColor = tSec; c = true; }
        Vector4 tLost = _cfg.TankLostColor;
        if (ImGui.ColorEdit4("坦克丢仇警示色", ref tLost, ImGuiColorEditFlags.AlphaBar)) { _cfg.TankLostColor = tLost; c = true; }

        ImGui.Separator();
        bool trail = _cfg.ShowDamageTrail;
        if (ImGui.Checkbox("显示延迟掉血残影", ref trail)) { _cfg.ShowDamageTrail = trail; c = true; }
        bool exMark = _cfg.ShowExecuteMarker;
        if (ImGui.Checkbox("显示斩杀线刻度", ref exMark)) { _cfg.ShowExecuteMarker = exMark; c = true; }
        if (exMark)
        {
            float exPct = _cfg.ExecuteThresholdPercent;
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.SliderFloat("斩杀线百分比 (%)", ref exPct, 5f, 50f, "%.0f%%")) { _cfg.ExecuteThresholdPercent = exPct; c = true; }
        }

        return c;
    }

    private bool DrawCastBarTab()
    {
        bool c = false;
        bool show = _cfg.ShowCastBar;
        if (ImGui.Checkbox("为每只敌怪显示独立头顶咏唱条", ref show)) { _cfg.ShowCastBar = show; c = true; }
        bool hideVanillaCast = _cfg.HideVanillaTargetCastBar;
        if (ImGui.Checkbox("隐藏游戏原生头顶浮空咏唱条 (CastBarEnemy)", ref hideVanillaCast)) { _cfg.HideVanillaTargetCastBar = hideVanillaCast; c = true; }
        bool hideHudCast = _cfg.HideVanillaHudTargetCastBar;
        if (ImGui.Checkbox("同时隐藏原生目标栏咏唱条 (_TargetInfoCastBar / 合并目标)", ref hideHudCast)) { _cfg.HideVanillaHudTargetCastBar = hideHudCast; c = true; }
        bool icon = _cfg.ShowCastIcon;
        if (ImGui.Checkbox("左侧显示技能图标", ref icon)) { _cfg.ShowCastIcon = icon; c = true; }
        bool pulse = _cfg.InterruptiblePulseAlert;
        if (ImGui.Checkbox("可打断技能红框闪烁", ref pulse)) { _cfg.InterruptiblePulseAlert = pulse; c = true; }

        float h = _cfg.CastBarHeight;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("咏唱条高度", ref h, 7f, 22f, "%.0f")) { _cfg.CastBarHeight = h; c = true; }
        float gap = _cfg.CastBarGap;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("与血条间距", ref gap, 0f, 10f, "%.0f")) { _cfg.CastBarGap = gap; c = true; }
        int fs = _cfg.CastFontSize;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderInt("咏唱字号", ref fs, 6, 28)) { _cfg.CastFontSize = fs; c = true; }

        Vector4 cc = _cfg.CastBarColor;
        if (ImGui.ColorEdit4("普通咏唱颜色", ref cc, ImGuiColorEditFlags.AlphaBar)) { _cfg.CastBarColor = cc; c = true; }
        Vector4 ic = _cfg.InterruptibleCastColor;
        if (ImGui.ColorEdit4("可打断咏唱颜色", ref ic, ImGuiColorEditFlags.AlphaBar)) { _cfg.InterruptibleCastColor = ic; c = true; }

        return c;
    }

    private bool DrawStatusTab()
    {
        bool c = false;
        bool show = _cfg.ShowStatusIcons;
        if (ImGui.Checkbox("在名牌上方显示关键 Debuff / 减伤图标", ref show)) { _cfg.ShowStatusIcons = show; c = true; }
        bool own = _cfg.ShowOwnDebuffs;
        if (ImGui.Checkbox("显示自己施加的 DoT / 负面效果", ref own)) { _cfg.ShowOwnDebuffs = own; c = true; }
        bool mit = _cfg.ShowKeyRaidMitigations;
        if (ImGui.Checkbox("显示关键团减与增伤", ref mit)) { _cfg.ShowKeyRaidMitigations = mit; c = true; }
        bool timer = _cfg.ShowStatusTimers;
        if (ImGui.Checkbox("显示图标剩余时间", ref timer)) { _cfg.ShowStatusTimers = timer; c = true; }

        int styleIdx = (int)_cfg.StatusIconStyle;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("图标比例模式", ref styleIdx, StatusIconStyleLabels, StatusIconStyleLabels.Length))
        {
            _cfg.StatusIconStyle = (PartyStatusIconStyle)styleIdx;
            c = true;
        }
        int maxS = _cfg.MaxStatusIcons;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderInt("最大图标数量", ref maxS, 1, NamePlateEntrySnapshot.MaxStatuses)) { _cfg.MaxStatusIcons = maxS; c = true; }
        float sz = _cfg.StatusIconSize;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("图标高度", ref sz, 14f, 30f, "%.0f")) { _cfg.StatusIconSize = sz; c = true; }
        float gap = _cfg.StatusIconGap;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("图标间距", ref gap, 0f, 8f, "%.0f")) { _cfg.StatusIconGap = gap; c = true; }

        ImGui.TextDisabled("多层数状态直接调用游戏原生带层数图标。");
        return c;
    }

    private bool DrawTypographyTab()
    {
        bool c = false;
        int ls = (int)_cfg.LayoutStyle;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("名牌排版样式", ref ls, LayoutStyleLabels, LayoutStyleLabels.Length)) { _cfg.LayoutStyle = (NamePlateLayoutStyle)ls; c = true; }

        bool showName = _cfg.ShowName;
        if (ImGui.Checkbox("显示单位名称", ref showName)) { _cfg.ShowName = showName; c = true; }
        bool showNameIcon = _cfg.ShowNameIcon;
        if (ImGui.Checkbox("显示原版敌怪小标志", ref showNameIcon)) { _cfg.ShowNameIcon = showNameIcon; c = true; }
        bool showLv = _cfg.ShowLevel;
        if (ImGui.Checkbox("显示等级前缀", ref showLv)) { _cfg.ShowLevel = showLv; c = true; }
        bool showLtr = _cfg.ShowTargetLetter;
        if (ImGui.Checkbox("显示目标特殊编号", ref showLtr)) { _cfg.ShowTargetLetter = showLtr; c = true; }

        int nFont = (int)_cfg.NameFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("名称字体", ref nFont, FontLabels, FontLabels.Length)) { _cfg.NameFont = (CastFontChoice)nFont; c = true; }
        int nFs = _cfg.NameFontSize;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderInt("名称字号", ref nFs, 6, 36)) { _cfg.NameFontSize = nFs; c = true; }

        ImGui.Separator();
        int hpMode = (int)_cfg.HpTextMode;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("血量文字格式", ref hpMode, HpTextModeLabels, HpTextModeLabels.Length))
        {
            _cfg.HpTextMode = (NamePlateHpTextMode)hpMode;
            c = true;
        }
        int hFont = (int)_cfg.HpFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("血量字体", ref hFont, FontLabels, FontLabels.Length)) { _cfg.HpFont = (CastFontChoice)hFont; c = true; }
        int hFs = _cfg.HpFontSize;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderInt("血量字号", ref hFs, 6, 36)) { _cfg.HpFontSize = hFs; c = true; }

        Vector4 nc = _cfg.NameColor;
        if (ImGui.ColorEdit4("默认名称颜色", ref nc, ImGuiColorEditFlags.AlphaBar)) { _cfg.NameColor = nc; c = true; }
        Vector4 hc = _cfg.HpColor;
        if (ImGui.ColorEdit4("血量文字颜色", ref hc, ImGuiColorEditFlags.AlphaBar)) { _cfg.HpColor = hc; c = true; }
        Vector4 oc = _cfg.TextOutlineColor;
        if (ImGui.ColorEdit4("文字描边颜色", ref oc, ImGuiColorEditFlags.AlphaBar)) { _cfg.TextOutlineColor = oc; c = true; }

        return c;
    }

    private void SyncMergedTargetInfoCastBar(bool shouldHide)
    {
        var mgr = RaptureAtkUnitManager.Instance();
        var ti = mgr != null ? mgr->GetAddonByName(VanillaMergedTargetInfoAddonName, 1) : null;
        if (ti == null || ti->RootNode == null)
        {
            if (!shouldHide) _hidMergedCastNode = false;
            return;
        }

        // Skip when the entire merged _TargetInfo addon is already hidden by TargetFrame.
        if (shouldHide && !ti->RootNode->IsVisible()) return;

        var castNode = ti->GetNodeById(MergedTargetInfoCastNodeId);
        if (castNode == null) return;

        if (shouldHide)
        {
            if (castNode->Alpha_2 != 0) castNode->SetAlpha(0);
            if (castNode->IsVisible()) castNode->ToggleVisibility(false);
            _hidMergedCastNode = true;
        }
        else if (_hidMergedCastNode)
        {
            castNode->SetAlpha(255);
            if (!castNode->IsVisible()) castNode->ToggleVisibility(true);
            _hidMergedCastNode = false;
        }
    }

    private void TryLogCastBarHideDiag()
    {
        var mgr = RaptureAtkUnitManager.Instance();
        if (mgr == null) return;

        var cbe = mgr->GetAddonByName(VanillaEnemyCastBarAddonName, 1);
        var split = mgr->GetAddonByName(VanillaTargetCastBarAddonName, 1);
        var merged = mgr->GetAddonByName(VanillaMergedTargetInfoAddonName, 1);
        if (cbe == null && split == null && merged == null) return;

        _loggedCastHideDiag = true;
        bool cbeVis = cbe != null && cbe->RootNode != null && cbe->RootNode->IsVisible();
        bool splitVis = split != null && split->RootNode != null && split->RootNode->IsVisible();
        bool mergedVis = merged != null && merged->RootNode != null && merged->RootNode->IsVisible();
        var mergedCast = merged != null ? merged->GetNodeById(MergedTargetInfoCastNodeId) : null;
        bool mergedCastVis = mergedCast != null && mergedCast->IsVisible();
        _log.Information(
            $"[FElvUI] NamePlate native castbar hide active: " +
            $"CastBarEnemy={(cbe != null ? "loaded" : "null")}(vis={cbeVis}), " +
            $"_TargetInfoCastBar={(split != null ? "loaded" : "null")}(vis={splitVis}), " +
            $"_TargetInfo={(merged != null ? "loaded" : "null")}(vis={mergedVis}, node10Vis={mergedCastVis})");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _state.RestoreAllVanillaSlots();
        _addonHider.SetHidden(VanillaEnemyCastBarAddonName, false);
        _addonHider.SetHidden(VanillaTargetCastBarAddonName, false);
        SyncMergedTargetInfoCastBar(false);
        if (_overlayController != null && _node != null)
        {
            try { _overlayController.RemoveNode(_node); } catch { }
        }
        _node?.Dispose();
        _node = null;
    }
}
