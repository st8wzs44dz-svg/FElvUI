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
                _addonHider.SetHidden(VanillaTargetCastBarAddonName, false);
                SyncMergedTargetInfoCastBar(false);
            }
            _saveConfig();
        }
    }

    public NamePlatePreviewMode PreviewMode { get; set; } = NamePlatePreviewMode.Off;

    private static readonly string[] ColorModeLabels = ["仇恨智能染色（推荐）", "统一敌对色 / 暗黑血条模式"];
    private static readonly string[] HpTextModeLabels = ["仅百分比 (38.4%)", "缩写 + 百分比 (3.8M | 38.4%)", "仅缩写血量 (3.8M)", "隐藏"];
    private static readonly string[] StatusIconStyleLabels = ["原版 3:4 盾形比例 (推荐)", "ElvUI 中心等比方框 (不压扁)"];
    private static readonly string[] FontLabels = ["游戏字体 (Axis)", "数字字体 (MiedingerMed)"];

    public NamePlateModule(
        NamePlateConfig cfg,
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
    }

    public void Initialize(OverlayController overlayController)
    {
        _overlayController = overlayController;
        _node = new NamePlateOverlayNode(_cfg, _textures);
        _overlayController.AddNode(_node);
        bool hideOverheadCast = _cfg.Enabled && _cfg.ShowCastBar && _cfg.HideVanillaTargetCastBar;
        bool hideHudCast = _cfg.Enabled && _cfg.ShowCastBar && _cfg.HideVanillaHudTargetCastBar;
        _addonHider.SetHidden(VanillaEnemyCastBarAddonName, hideOverheadCast);
        _addonHider.SetHidden(VanillaTargetCastBarAddonName, hideHudCast);
    }

    public void Update(in UiFrameContext ctx)
    {
        if (_disposed || _node == null) return;

        bool shouldHideOverheadCast = _cfg.Enabled && _cfg.ShowCastBar && _cfg.HideVanillaTargetCastBar && ctx.IsLoggedIn;
        bool shouldHideHudCast = _cfg.Enabled && _cfg.ShowCastBar && _cfg.HideVanillaHudTargetCastBar && ctx.IsLoggedIn;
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
        _cfg.EnableEnemyPlates = d.EnableEnemyPlates;
        _cfg.EnablePvpEnemyPlates = d.EnablePvpEnemyPlates;
        _cfg.EnableFriendlyPartyPlates = d.EnableFriendlyPartyPlates;
        _cfg.FriendlyOnlyWhenInjured = d.FriendlyOnlyWhenInjured;
        _cfg.HideVanillaReplacedVisuals = d.HideVanillaReplacedVisuals;
        _cfg.KeepVanillaHeadMarkers = d.KeepVanillaHeadMarkers;
        _cfg.MaxPlates = d.MaxPlates;
        _cfg.MaxDistance = d.MaxDistance;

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

        bool enabled = IsEnabled;
        if (ImGui.Checkbox("启用头顶名牌重绘", ref enabled))
            IsEnabled = enabled;

        ImGui.SameLine();
        bool previewing = PreviewMode != NamePlatePreviewMode.Off;
        if (ImGui.Button(previewing ? "关闭预览" : "预览效果 (Boss+小怪)"))
            PreviewMode = previewing ? NamePlatePreviewMode.Off : NamePlatePreviewMode.BossAndAdd;

        ImGui.SameLine();
        if (ImGui.Button("重置默认"))
            ResetDefaults();

        ImGui.TextDisabled("锚点与点击均直接复用游戏原生名牌系统，严格渲染在所有界面面板与 HUD 下方。");
        ImGui.Separator();

        if (ImGui.BeginTabBar("NamePlateTabs"))
        {
            if (ImGui.BeginTabItem("基础与范围"))
            {
                c |= DrawScopeTab();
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
        ImGui.TextUnformatted("接管范围");
        bool enemy = _cfg.EnableEnemyPlates;
        if (ImGui.Checkbox("接管敌对怪物 / Boss 名牌", ref enemy)) { _cfg.EnableEnemyPlates = enemy; c = true; }
        bool pvp = _cfg.EnablePvpEnemyPlates;
        if (ImGui.Checkbox("接管 PvP 敌对玩家名牌", ref pvp)) { _cfg.EnablePvpEnemyPlates = pvp; c = true; }
        bool party = _cfg.EnableFriendlyPartyPlates;
        if (ImGui.Checkbox("接管小队队友极简名牌（可选）", ref party)) { _cfg.EnableFriendlyPartyPlates = party; c = true; }
        if (party)
        {
            ImGui.Indent();
            bool inj = _cfg.FriendlyOnlyWhenInjured;
            if (ImGui.Checkbox("队友仅在掉血时显示名牌", ref inj)) { _cfg.FriendlyOnlyWhenInjured = inj; c = true; }
            ImGui.Unindent();
        }

        ImGui.Separator();
        bool hideV = _cfg.HideVanillaReplacedVisuals;
        if (ImGui.Checkbox("隐藏已接管单位的原版文字与血条（保留点击区域）", ref hideV)) { _cfg.HideVanillaReplacedVisuals = hideV; c = true; }
        bool keepMk = _cfg.KeepVanillaHeadMarkers;
        if (ImGui.Checkbox("保留游戏原生头标（攻击 1/2/3、禁止、锁链等）", ref keepMk)) { _cfg.KeepVanillaHeadMarkers = keepMk; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("定位保护与防重叠");
        bool clampTop = _cfg.ClampTargetToScreenTop;
        if (ImGui.Checkbox("当前目标 / 焦点 Boss 超出屏幕上边缘时固定在顶部", ref clampTop)) { _cfg.ClampTargetToScreenTop = clampTop; c = true; }
        if (clampTop)
        {
            float margin = _cfg.TopClampMargin;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("顶部安全边距 (px)", ref margin, 24f, 160f, "%.0f")) { _cfg.TopClampMargin = margin; c = true; }
        }

        bool antiOverlap = _cfg.EnableAntiOverlap;
        if (ImGui.Checkbox("开启多怪 Y 轴防重叠堆叠（推开遮挡的敌对血条）", ref antiOverlap)) { _cfg.EnableAntiOverlap = antiOverlap; c = true; }
        if (antiOverlap)
        {
            float pad = _cfg.AntiOverlapPadding;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("防重叠最小间距 (px)", ref pad, 0f, 16f, "%.0f")) { _cfg.AntiOverlapPadding = pad; c = true; }
        }

        ImGui.Separator();
        int maxP = _cfg.MaxPlates;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderInt("同屏最大重绘数量", ref maxP, 4, NamePlateFrameSnapshot.MaxPlates)) { _cfg.MaxPlates = maxP; c = true; }
        float maxDist = _cfg.MaxDistance;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("非目标最大显示距离 (米)", ref maxDist, 15f, 100f, "%.0f")) { _cfg.MaxDistance = maxDist; c = true; }
        float offY = _cfg.OffsetY;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("全局垂直偏移 (px)", ref offY, -60f, 60f, "%.0f")) { _cfg.OffsetY = offY; c = true; }

        return c;
    }

    private bool DrawAppearanceTab()
    {
        bool c = false;
        ImGui.TextUnformatted("尺寸与焦点缩放");
        float w = _cfg.Width;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("血条宽度", ref w, 80f, 260f, "%.0f")) { _cfg.Width = w; c = true; }
        float h = _cfg.Height;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("血条高度", ref h, 6f, 28f, "%.0f")) { _cfg.Height = h; c = true; }
        bool followScale = _cfg.FollowVanillaScale;
        if (ImGui.Checkbox("跟随游戏界面缩放（推荐 4K / 高分屏开启）", ref followScale)) { _cfg.FollowVanillaScale = followScale; c = true; }
        float sc = _cfg.Scale;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("额外缩放倍率", ref sc, 0.60f, 1.80f, "%.2f")) { _cfg.Scale = sc; c = true; }
        float bossMult = _cfg.BossScaleMultiplier;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("Boss 放大倍率", ref bossMult, 0.90f, 1.50f, "%.2f")) { _cfg.BossScaleMultiplier = bossMult; c = true; }
        float tgtMult = _cfg.TargetScaleMultiplier;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("当前目标放大倍率", ref tgtMult, 0.90f, 1.50f, "%.2f")) { _cfg.TargetScaleMultiplier = tgtMult; c = true; }
        float nonAlpha = _cfg.NonTargetAlpha;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("非目标透明度", ref nonAlpha, 0.30f, 1.00f, "%.2f")) { _cfg.NonTargetAlpha = nonAlpha; c = true; }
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
        if (ImGui.Checkbox("暗黑血条模式（深色血条 + 仇恨/阵营色名称）", ref dark)) { _cfg.DarkModeHealth = dark; c = true; }

        int cmIdx = (int)_cfg.ColorMode;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("血条染色策略", ref cmIdx, ColorModeLabels, ColorModeLabels.Length))
        {
            _cfg.ColorMode = (NamePlateColorMode)cmIdx;
            c = true;
        }
        bool invTank = _cfg.InvertEnmityForTank;
        if (ImGui.Checkbox("坦克反转仇恨色（稳仇青绿 / 丢仇亮红闪烁）", ref invTank)) { _cfg.InvertEnmityForTank = invTank; c = true; }

        float bt = _cfg.BorderThickness;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("边框粗细", ref bt, 0f, 3f, "%.1f")) { _cfg.BorderThickness = bt; c = true; }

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
            if (ImGui.SliderFloat("斩杀线百分比 (%)", ref exPct, 5f, 50f, "%.0f%%")) { _cfg.ExecuteThresholdPercent = exPct; c = true; }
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
        if (ImGui.Checkbox("可打断技能（插言/扫腿）红框呼吸闪烁", ref pulse)) { _cfg.InterruptiblePulseAlert = pulse; c = true; }

        float h = _cfg.CastBarHeight;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("咏唱条高度", ref h, 7f, 22f, "%.0f")) { _cfg.CastBarHeight = h; c = true; }
        float gap = _cfg.CastBarGap;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("与血条间距", ref gap, 0f, 10f, "%.0f")) { _cfg.CastBarGap = gap; c = true; }
        int fs = _cfg.CastFontSize;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderInt("咏唱字号", ref fs, 7, 16)) { _cfg.CastFontSize = fs; c = true; }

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
        if (ImGui.Checkbox("显示关键团减与增伤（雪仇 / 昏乱 / 牵制 / 连环计等）", ref mit)) { _cfg.ShowKeyRaidMitigations = mit; c = true; }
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
        if (ImGui.SliderInt("最大图标数量", ref maxS, 1, NamePlateEntrySnapshot.MaxStatuses)) { _cfg.MaxStatusIcons = maxS; c = true; }
        float sz = _cfg.StatusIconSize;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("图标高度", ref sz, 14f, 30f, "%.0f")) { _cfg.StatusIconSize = sz; c = true; }
        float gap = _cfg.StatusIconGap;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("图标间距", ref gap, 0f, 8f, "%.0f")) { _cfg.StatusIconGap = gap; c = true; }

        ImGui.TextDisabled("多层数状态直接调用游戏原生带层数图标。");
        return c;
    }

    private bool DrawTypographyTab()
    {
        bool c = false;
        bool showName = _cfg.ShowName;
        if (ImGui.Checkbox("显示单位名称", ref showName)) { _cfg.ShowName = showName; c = true; }
        bool showLv = _cfg.ShowLevel;
        if (ImGui.Checkbox("显示等级前缀（Lv.90）", ref showLv)) { _cfg.ShowLevel = showLv; c = true; }
        bool showLtr = _cfg.ShowTargetLetter;
        if (ImGui.Checkbox("显示目标字母编号（[A] / [B]）", ref showLtr)) { _cfg.ShowTargetLetter = showLtr; c = true; }

        int nFont = (int)_cfg.NameFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("名称字体", ref nFont, FontLabels, FontLabels.Length)) { _cfg.NameFont = (CastFontChoice)nFont; c = true; }
        int nFs = _cfg.NameFontSize;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderInt("名称字号", ref nFs, 8, 22)) { _cfg.NameFontSize = nFs; c = true; }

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
        if (ImGui.SliderInt("血量字号", ref hFs, 7, 18)) { _cfg.HpFontSize = hFs; c = true; }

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
