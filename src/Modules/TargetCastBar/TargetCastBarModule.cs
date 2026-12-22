using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Client.UI;
using KamiToolKit.Overlay.UiOverlay;

namespace FElvUI.Modules.TargetCastBar;

internal sealed unsafe class TargetCastBarModule : IUiRedrawModule
{
    private const string VanillaTargetCastBarAddonName = "_TargetInfoCastBar";
    private const string VanillaMergedTargetInfoAddonName = "_TargetInfo";
    private const uint MergedTargetInfoCastNodeId = 10;

    private readonly TargetCastBarConfig _cfg;
    private readonly UiTextureLibrary _textures;
    private readonly VanillaAddonHider _addonHider;
    private readonly IObjectTable _objectTable;
    private readonly ActionMetadataResolver _resolver;
    private readonly IPluginLog _log;
    private readonly Action _saveConfig;
    private readonly Func<bool>? _isExternalHudTargetCastHidden;
    private readonly TargetCastBarState _state = new();

    private OverlayController? _overlayController;
    private TargetCastBarNode? _node;
    private CastOverlayLayerOption _activeLayer;
    private bool _hidMergedCastNode;
    private bool _disposed;

    public string Id => "target_cast_bar";
    public string DisplayName => "目标咏唱条";
    public string Category => "咏唱条";
    public OverlayNode? RootOverlayNode => _node;

    public bool WantsHideVanillaHudCastBar => !_disposed && _cfg.Enabled && _cfg.HideVanillaCastBar;

    public bool IsEnabled
    {
        get => _cfg.Enabled;
        set
        {
            if (_cfg.Enabled == value) return;
            _cfg.Enabled = value;
            bool shouldHide = value && _cfg.HideVanillaCastBar || (_isExternalHudTargetCastHidden?.Invoke() == true);
            _addonHider.SetHidden(VanillaTargetCastBarAddonName, shouldHide);
            SyncMergedTargetInfoCastBar(shouldHide);
            _saveConfig();
        }
    }

    public TargetCastPreviewMode PreviewMode { get; set; } = TargetCastPreviewMode.Off;

    private static readonly string[] PreviewLabels =
    [
        "关闭",
        "敌对读条",
        "可打断警示",
        "友方读条",
        "中断状态",
    ];

    public string[] PreviewModeLabels => PreviewLabels;
    public int PreviewModeIndex
    {
        get => (int)PreviewMode;
        set => PreviewMode = (TargetCastPreviewMode)Math.Clamp(value, 0, PreviewLabels.Length - 1);
    }
    public int DefaultEditPreviewIndex => (int)TargetCastPreviewMode.Interruptible;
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

    private static readonly string[] IconPosLabels = ["左侧", "右侧", "隐藏"];
    private static readonly string[] TimeFormatLabels =
    [
        "已读 / 总时长",
        "剩余时间",
        "剩余 / 总时长",
        "已读时间",
        "百分比",
    ];
    private static readonly string[] LayerLabels = ["游戏界面后方", "游戏界面上方"];
    private static readonly string[] FontLabels = PlayerCastBarConfig.FontChoiceLabels;

    public TargetCastBarModule(
        TargetCastBarConfig cfg,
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
        _activeLayer = cfg.OverlayLayer;
    }

    public void Initialize(OverlayController overlayController)
    {
        _overlayController = overlayController;
        _node = new TargetCastBarNode(_cfg, _textures, _saveConfig);
        _activeLayer = _cfg.OverlayLayer;
        _overlayController.AddNode(_node);

        bool shouldHide = (_cfg.Enabled && _cfg.HideVanillaCastBar) || (_isExternalHudTargetCastHidden?.Invoke() == true);
        _addonHider.SetHidden(VanillaTargetCastBarAddonName, shouldHide);
    }

    public void Update(in UiFrameContext ctx)
    {
        if (_disposed || _node == null) return;

        bool shouldHideVanilla = ctx.PluginEnabled && ((_cfg.Enabled && _cfg.HideVanillaCastBar) || (_isExternalHudTargetCastHidden?.Invoke() == true)) && ctx.IsLoggedIn;
        _addonHider.SetHidden(VanillaTargetCastBarAddonName, shouldHideVanilla);
        SyncMergedTargetInfoCastBar(shouldHideVanilla);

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

        var vanillaAnchor = VanillaHudAnchor.Resolve(VanillaTargetCastBarAddonName);
        if (!vanillaAnchor.Valid)
            vanillaAnchor = VanillaHudAnchor.ResolveNode(VanillaMergedTargetInfoAddonName, MergedTargetInfoCastNodeId);

        if (!_cfg.HasNormalizedPosition && ctx.IsLoggedIn)
        {
            if (vanillaAnchor.Valid)
            {
                VanillaHudAnchor.GetViewportSize(out float vpW, out float vpH);
                float nx = vanillaAnchor.CenterScreen.X / MathF.Max(1f, vpW);
                float ny = vanillaAnchor.CenterScreen.Y / MathF.Max(1f, vpH);
                if (nx is >= 0.01f and <= 0.99f && ny is >= 0.01f and <= 0.99f)
                {
                    _cfg.NormX = Math.Clamp(nx, 0.02f, 0.98f);
                    _cfg.NormY = Math.Clamp(ny, 0.02f, 0.98f);
                }
            }
            else if (VanillaHudAnchor.TryReadVanillaNormalizedPosition(VanillaTargetCastBarAddonName, useCenter: true, out float nx, out float ny))
            {
                _cfg.NormX = nx;
                _cfg.NormY = ny;
            }
            _cfg.AnchorToVanillaHud = false;
            _cfg.HasNormalizedPosition = true;
            _saveConfig();
        }

        var snap = _state.Update(_cfg, ctx, _objectTable, _resolver, PreviewMode, _log);
        _node.ApplySnapshot(snap, false, vanillaAnchor, _log);
    }

    public void ResetDefaults()
    {
        var def = TargetCastBarConfig.CreateDefault();
        _cfg.Enabled = def.Enabled;
        _cfg.HideVanillaCastBar = def.HideVanillaCastBar;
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
        _cfg.Width = def.Width;
        _cfg.Height = def.Height;
        _cfg.Scale = def.Scale;
        _cfg.OverlayLayer = def.OverlayLayer;

        _cfg.ShowFriendlyTargetCasts = def.ShowFriendlyTargetCasts;
        _cfg.SkipSelfTarget = def.SkipSelfTarget;
        _cfg.ShowCastTarget = def.ShowCastTarget;
        _cfg.ShowInterruptibleTag = def.ShowInterruptibleTag;

        _cfg.BorderThickness = def.BorderThickness;
        _cfg.BorderColor = def.BorderColor;
        _cfg.BackgroundColor = def.BackgroundColor;
        _cfg.BarTexture = def.BarTexture;

        _cfg.IconPosition = def.IconPosition;
        _cfg.IconSize = def.IconSize;
        _cfg.IconGap = def.IconGap;
        _cfg.IconCrop = def.IconCrop;
        _cfg.HideIconWhenMissing = def.HideIconWhenMissing;

        _cfg.EnemyCastColor = def.EnemyCastColor;
        _cfg.InterruptibleCastColor = def.InterruptibleCastColor;
        _cfg.InterruptiblePulseAlert = def.InterruptiblePulseAlert;
        _cfg.FriendlyCastColor = def.FriendlyCastColor;
        _cfg.InterruptedColor = def.InterruptedColor;
        _cfg.CompletedColor = def.CompletedColor;
        _cfg.ShowSpark = def.ShowSpark;
        _cfg.SparkWidth = def.SparkWidth;
        _cfg.SparkColor = def.SparkColor;

        _cfg.ShowSpellName = def.ShowSpellName;
        _cfg.SpellNameFont = def.SpellNameFont;
        _cfg.SpellNameFontSize = def.SpellNameFontSize;
        _cfg.SpellNameColor = def.SpellNameColor;
        _cfg.SpellNameOutlineColor = def.SpellNameOutlineColor;
        _cfg.SpellNameOffsetX = def.SpellNameOffsetX;
        _cfg.SpellNameOffsetY = def.SpellNameOffsetY;

        _cfg.ShowCastTime = def.ShowCastTime;
        _cfg.TimeFormat = def.TimeFormat;
        _cfg.TimeDecimals = def.TimeDecimals;
        _cfg.CastTimeFont = def.CastTimeFont;
        _cfg.CastTimeFontSize = def.CastTimeFontSize;
        _cfg.CastTimeColor = def.CastTimeColor;
        _cfg.CastTimeOutlineColor = def.CastTimeOutlineColor;
        _cfg.CastTimeOffsetX = def.CastTimeOffsetX;
        _cfg.CastTimeOffsetY = def.CastTimeOffsetY;

        _cfg.ShowInterruptedState = def.ShowInterruptedState;
        _cfg.InterruptedText = def.InterruptedText;
        _cfg.InterruptedHoldSec = def.InterruptedHoldSec;
        _cfg.InterruptedFadeSec = def.InterruptedFadeSec;
        _cfg.CompletedFadeSec = def.CompletedFadeSec;

        _state.Reset();
        _saveConfig();
    }

    public void DrawSettings()
    {
        bool c = false;

        if (ImGui.BeginTabBar("TargetCastBarTabs"))
        {
            if (ImGui.BeginTabItem("基础与定位"))
            {
                c |= DrawLayoutTab();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("外观与图标"))
            {
                c |= DrawAppearanceTab();
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("配色与打断警示"))
            {
                c |= DrawColorsTab();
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

    private bool DrawLayoutTab()
    {
        bool c = false;

        bool hide = _cfg.HideVanillaCastBar;
        if (ImGui.Checkbox("隐藏原版目标咏唱条", ref hide))
        {
            _cfg.HideVanillaCastBar = hide;
            c = true;
        }

        bool followScale = _cfg.FollowVanillaHudScale;
        if (ImGui.Checkbox("跟随游戏界面缩放", ref followScale)) { _cfg.FollowVanillaHudScale = followScale; c = true; }
        ImGui.SameLine();
        if (ImGui.SmallButton("对齐到原版位置"))
        {
            if (VanillaHudAnchor.TryReadVanillaNormalizedPosition(VanillaTargetCastBarAddonName, useCenter: true, out float nx, out float ny))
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

        float w = _cfg.Width, h = _cfg.Height, s = _cfg.Scale;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("宽度", ref w, 120f, 520f, "%.0f px")) { _cfg.Width = w; c = true; }
        ImGui.SameLine();
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("高度", ref h, 14f, 56f, "%.0f px")) { _cfg.Height = h; c = true; }
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("缩放倍率", ref s, 0.50f, 2.50f, "%.2f")) { _cfg.Scale = s; c = true; }

        int layer = (int)_cfg.OverlayLayer;
        ImGui.SetNextItemWidth(260f);
        if (ImGui.Combo("渲染层级", ref layer, LayerLabels, LayerLabels.Length)) { _cfg.OverlayLayer = (CastOverlayLayerOption)layer; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("显示范围与信息");
        bool friendly = _cfg.ShowFriendlyTargetCasts;
        if (ImGui.Checkbox("显示友方目标的读条", ref friendly)) { _cfg.ShowFriendlyTargetCasts = friendly; c = true; }
        bool skipSelf = _cfg.SkipSelfTarget;
        if (ImGui.Checkbox("跳过自己目标", ref skipSelf)) { _cfg.SkipSelfTarget = skipSelf; c = true; }
        bool showTarget = _cfg.ShowCastTarget;
        if (ImGui.Checkbox("标注技能指向目标", ref showTarget)) { _cfg.ShowCastTarget = showTarget; c = true; }
        bool showTag = _cfg.ShowInterruptibleTag;
        if (ImGui.Checkbox("可打断技能显示标识", ref showTag)) { _cfg.ShowInterruptibleTag = showTag; c = true; }

        return c;
    }

    private bool DrawAppearanceTab()
    {
        bool c = false;

        int texIdx = (int)_cfg.BarTexture;
        ImGui.SetNextItemWidth(260f);
        if (ImGui.Combo("条体材质", ref texIdx, UiTextureLibrary.StyleLabels, UiTextureLibrary.StyleLabels.Length))
        {
            _cfg.BarTexture = (BarTextureStyle)texIdx;
            c = true;
        }

        float bt = _cfg.BorderThickness;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("边框粗细", ref bt, 0f, 4f, "%.0f px")) { _cfg.BorderThickness = bt; c = true; }

        Vector4 bc = _cfg.BorderColor;
        if (ImGui.ColorEdit4("边框颜色", ref bc, ImGuiColorEditFlags.AlphaBar)) { _cfg.BorderColor = bc; c = true; }
        Vector4 bg = _cfg.BackgroundColor;
        if (ImGui.ColorEdit4("背景底色", ref bg, ImGuiColorEditFlags.AlphaBar)) { _cfg.BackgroundColor = bg; c = true; }

        ImGui.Separator();
        int ip = (int)_cfg.IconPosition;
        ImGui.SetNextItemWidth(180f);
        if (ImGui.Combo("技能图标位置", ref ip, IconPosLabels, IconPosLabels.Length)) { _cfg.IconPosition = (CastIconPosition)ip; c = true; }

        if (_cfg.IconPosition != CastIconPosition.Hidden)
        {
            float gap = _cfg.IconGap;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("图标间距 (0=一体拼接)", ref gap, 0f, 20f, "%.0f px")) { _cfg.IconGap = gap; c = true; }
            if (_cfg.IconGap > 0f)
            {
                float isz = _cfg.IconSize;
                ImGui.SetNextItemWidth(180f);
                if (UiWidgets.SliderFloat("分离图标大小 (0=跟随条高)", ref isz, 0f, 64f, "%.0f px")) { _cfg.IconSize = isz; c = true; }
            }
            float crop = _cfg.IconCrop;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("图标边缘裁切", ref crop, 0f, 0.20f, "%.2f")) { _cfg.IconCrop = crop; c = true; }
            bool hideMissing = _cfg.HideIconWhenMissing;
            if (ImGui.Checkbox("无图标时自动隐藏图标槽", ref hideMissing)) { _cfg.HideIconWhenMissing = hideMissing; c = true; }
        }

        ImGui.Separator();
        bool spark = _cfg.ShowSpark;
        if (ImGui.Checkbox("显示进度前沿高光 (Spark)", ref spark)) { _cfg.ShowSpark = spark; c = true; }
        if (_cfg.ShowSpark)
        {
            float sw = _cfg.SparkWidth;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("高光宽度", ref sw, 4f, 36f, "%.0f px")) { _cfg.SparkWidth = sw; c = true; }
            Vector4 sc = _cfg.SparkColor;
            if (ImGui.ColorEdit4("高光颜色", ref sc, ImGuiColorEditFlags.AlphaBar)) { _cfg.SparkColor = sc; c = true; }
        }

        return c;
    }

    private bool DrawColorsTab()
    {
        bool c = false;

        Vector4 ec = _cfg.EnemyCastColor;
        if (ImGui.ColorEdit4("敌对普通读条色", ref ec, ImGuiColorEditFlags.AlphaBar)) { _cfg.EnemyCastColor = ec; c = true; }
        Vector4 ic = _cfg.InterruptibleCastColor;
        if (ImGui.ColorEdit4("可打断读条色", ref ic, ImGuiColorEditFlags.AlphaBar)) { _cfg.InterruptibleCastColor = ic; c = true; }
        bool pulse = _cfg.InterruptiblePulseAlert;
        if (ImGui.Checkbox("可打断技能外框呼吸闪烁", ref pulse)) { _cfg.InterruptiblePulseAlert = pulse; c = true; }
        Vector4 fc = _cfg.FriendlyCastColor;
        if (ImGui.ColorEdit4("友方读条色", ref fc, ImGuiColorEditFlags.AlphaBar)) { _cfg.FriendlyCastColor = fc; c = true; }
        Vector4 intCol = _cfg.InterruptedColor;
        if (ImGui.ColorEdit4("中断提示色", ref intCol, ImGuiColorEditFlags.AlphaBar)) { _cfg.InterruptedColor = intCol; c = true; }
        Vector4 compCol = _cfg.CompletedColor;
        if (ImGui.ColorEdit4("完成闪光色", ref compCol, ImGuiColorEditFlags.AlphaBar)) { _cfg.CompletedColor = compCol; c = true; }

        ImGui.Separator();
        bool showInt = _cfg.ShowInterruptedState;
        if (ImGui.Checkbox("显示被打断提示与淡出动画", ref showInt)) { _cfg.ShowInterruptedState = showInt; c = true; }
        if (_cfg.ShowInterruptedState)
        {
            string txt = _cfg.InterruptedText;
            ImGui.SetNextItemWidth(180f);
            if (ImGui.InputText("中断提示文字", ref txt, 32)) { _cfg.InterruptedText = txt; c = true; }
            float hold = _cfg.InterruptedHoldSec, fade = _cfg.InterruptedFadeSec;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderFloat("中断停留", ref hold, 0f, 1.5f, "%.2f s")) { _cfg.InterruptedHoldSec = hold; c = true; }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderFloat("中断淡出", ref fade, 0.05f, 1.5f, "%.2f s")) { _cfg.InterruptedFadeSec = fade; c = true; }
        }
        float cf = _cfg.CompletedFadeSec;
        ImGui.SetNextItemWidth(160f);
        if (UiWidgets.SliderFloat("完成淡出时长", ref cf, 0f, 0.8f, "%.2f s")) { _cfg.CompletedFadeSec = cf; c = true; }

        return c;
    }

    private bool DrawTypographyTab()
    {
        bool c = false;

        ImGui.TextUnformatted("技能名称");
        bool showName = _cfg.ShowSpellName;
        if (ImGui.Checkbox("显示技能名称", ref showName)) { _cfg.ShowSpellName = showName; c = true; }
        if (_cfg.ShowSpellName)
        {
            int nf = (int)_cfg.SpellNameFont;
            ImGui.SetNextItemWidth(260f);
            if (ImGui.Combo("技能名字体", ref nf, FontLabels, FontLabels.Length)) { _cfg.SpellNameFont = (CastFontChoice)nf; c = true; }
            int nfs = _cfg.SpellNameFontSize;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderInt("技能名字号", ref nfs, 6, 48)) { _cfg.SpellNameFontSize = nfs; c = true; }
            Vector4 nc = _cfg.SpellNameColor;
            if (ImGui.ColorEdit4("技能名颜色", ref nc, ImGuiColorEditFlags.AlphaBar)) { _cfg.SpellNameColor = nc; c = true; }
            Vector4 noc = _cfg.SpellNameOutlineColor;
            if (ImGui.ColorEdit4("技能名描边色", ref noc, ImGuiColorEditFlags.AlphaBar)) { _cfg.SpellNameOutlineColor = noc; c = true; }
            float ox = _cfg.SpellNameOffsetX, oy = _cfg.SpellNameOffsetY;
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.DragFloat("技能名 X 偏移", ref ox, 0.5f, -40f, 40f, "%.0f")) { _cfg.SpellNameOffsetX = ox; c = true; }
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.DragFloat("技能名 Y 偏移", ref oy, 0.5f, -20f, 20f, "%.0f")) { _cfg.SpellNameOffsetY = oy; c = true; }
        }

        ImGui.Separator();
        ImGui.TextUnformatted("读条时间");
        bool showTime = _cfg.ShowCastTime;
        if (ImGui.Checkbox("显示读条时间", ref showTime)) { _cfg.ShowCastTime = showTime; c = true; }
        if (_cfg.ShowCastTime)
        {
            int tf = (int)_cfg.TimeFormat;
            ImGui.SetNextItemWidth(260f);
            if (ImGui.Combo("时间格式", ref tf, TimeFormatLabels, TimeFormatLabels.Length)) { _cfg.TimeFormat = (CastTimeFormat)tf; c = true; }
            if (_cfg.TimeFormat != CastTimeFormat.Percent)
            {
                int dec = _cfg.TimeDecimals;
                ImGui.SetNextItemWidth(180f);
                if (UiWidgets.SliderInt("小数位数", ref dec, 0, 2)) { _cfg.TimeDecimals = dec; c = true; }
            }
            int tfFont = (int)_cfg.CastTimeFont;
            ImGui.SetNextItemWidth(260f);
            if (ImGui.Combo("时间字体", ref tfFont, FontLabels, FontLabels.Length)) { _cfg.CastTimeFont = (CastFontChoice)tfFont; c = true; }
            int tfs = _cfg.CastTimeFontSize;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderInt("时间字号", ref tfs, 6, 48)) { _cfg.CastTimeFontSize = tfs; c = true; }
            Vector4 tc = _cfg.CastTimeColor;
            if (ImGui.ColorEdit4("时间颜色", ref tc, ImGuiColorEditFlags.AlphaBar)) { _cfg.CastTimeColor = tc; c = true; }
            Vector4 toc = _cfg.CastTimeOutlineColor;
            if (ImGui.ColorEdit4("时间描边色", ref toc, ImGuiColorEditFlags.AlphaBar)) { _cfg.CastTimeOutlineColor = toc; c = true; }
            float ox = _cfg.CastTimeOffsetX, oy = _cfg.CastTimeOffsetY;
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.DragFloat("时间 X 偏移", ref ox, 0.5f, -40f, 40f, "%.0f")) { _cfg.CastTimeOffsetX = ox; c = true; }
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.DragFloat("时间 Y 偏移", ref oy, 0.5f, -20f, 20f, "%.0f")) { _cfg.CastTimeOffsetY = oy; c = true; }
        }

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

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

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
