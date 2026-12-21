using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using KamiToolKit.Overlay.UiOverlay;

namespace FElvUI.Modules.PlayerCastBar;

internal sealed class PlayerCastBarModule : IUiRedrawModule
{
    private const string VanillaCastBarAddonName = "_CastBar";

    private readonly PlayerCastBarConfig _cfg;
    private readonly UiTextureLibrary _textures;
    private readonly VanillaAddonHider _addonHider;
    private readonly ActionMetadataResolver _resolver;
    private readonly IPluginLog _log;
    private readonly Action _saveConfig;
    private readonly PlayerCastBarState _state = new();

    private OverlayController? _overlayController;
    private PlayerCastBarNode? _node;
    private CastOverlayLayerOption _activeLayer;
    private int _newStatusIdInput;
    private bool _disposed;

    public string Id => "player_castbar";
    public string DisplayName => "人物咏唱条";
    public string Category => "咏唱条";
    public OverlayNode? RootOverlayNode => _node;

    public bool IsEnabled
    {
        get => _cfg.Enabled;
        set
        {
            if (_cfg.Enabled == value) return;
            _cfg.Enabled = value;
            _addonHider.SetHidden(VanillaCastBarAddonName, value && _cfg.HideVanillaCastBar);
            _saveConfig();
        }
    }

    public CastPreviewMode PreviewMode { get; set; } = CastPreviewMode.Off;

    private static readonly string[] IconPosLabels = ["左侧", "右侧", "隐藏"];
    private static readonly string[] LayerLabels = ["游戏界面后方 (BehindUI - 推荐)", "游戏界面上方 (AboveUI)"];
    private static readonly string[] LatencyModeLabels = ["自动实测 (零 Hook RTT)", "手动固定数值"];
    private static readonly string[] FontLabels = ["游戏字体 (Axis)", "数字字体 (MiedingerMed)"];
    private static readonly string[] TimeFormatLabels =
    [
        "已读 / 总计 (1.4 / 2.0)",
        "仅剩余时间 (0.6)",
        "剩余 / 总计 (0.6 / 2.0)",
        "仅已读时间 (1.4)",
        "百分比 (70%)",
    ];

    public PlayerCastBarModule(
        PlayerCastBarConfig cfg,
        UiTextureLibrary textures,
        VanillaAddonHider addonHider,
        ActionMetadataResolver resolver,
        IPluginLog log,
        Action saveConfig)
    {
        _cfg = cfg;
        _textures = textures;
        _addonHider = addonHider;
        _resolver = resolver;
        _log = log;
        _saveConfig = saveConfig;
        _activeLayer = cfg.OverlayLayer;
    }

    public void Initialize(OverlayController overlayController)
    {
        _overlayController = overlayController;
        _node = new PlayerCastBarNode(_cfg, _textures, _saveConfig);
        _activeLayer = _cfg.OverlayLayer;
        _overlayController.AddNode(_node);

        _addonHider.SetHidden(VanillaCastBarAddonName, _cfg.Enabled && _cfg.HideVanillaCastBar);
    }

    public void Update(in UiFrameContext ctx)
    {
        if (_disposed || _node == null) return;

        bool shouldHideVanilla = _cfg.Enabled && _cfg.HideVanillaCastBar && ctx.IsLoggedIn;
        _addonHider.SetHidden(VanillaCastBarAddonName, shouldHideVanilla);

        // Re-attach node if user changed OverlayLayer at runtime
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

        var vanillaAnchor = VanillaHudAnchor.Resolve(VanillaCastBarAddonName);
        var snapshot = _state.Update(_cfg, ctx, _resolver, PreviewMode);
        _node.ApplySnapshot(snapshot, ctx.JobId, ctx.UnlockDragging, vanillaAnchor, _log);
    }

    public void ResetDefaults()
    {
        var def = PlayerCastBarConfig.CreateDefault();
        _cfg.Enabled = def.Enabled;
        _cfg.HideVanillaCastBar = def.HideVanillaCastBar;
        _cfg.AnchorToVanillaHud = def.AnchorToVanillaHud;
        _cfg.FollowVanillaHudScale = def.FollowVanillaHudScale;
        _cfg.PreviewInHudLayout = def.PreviewInHudLayout;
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

        _cfg.IconPosition = def.IconPosition;
        _cfg.IconSize = def.IconSize;
        _cfg.IconGap = def.IconGap;
        _cfg.IconCrop = def.IconCrop;
        _cfg.HideIconWhenMissing = def.HideIconWhenMissing;

        _cfg.UseJobColor = def.UseJobColor;
        _cfg.NormalCastColor = def.NormalCastColor;
        _cfg.ChannelCastColor = def.ChannelCastColor;
        _cfg.SlidecastReadyColor = def.SlidecastReadyColor;
        _cfg.InterruptedColor = def.InterruptedColor;
        _cfg.CompletedColor = def.CompletedColor;
        _cfg.ShowSpark = def.ShowSpark;
        _cfg.SparkWidth = def.SparkWidth;
        _cfg.SparkColor = def.SparkColor;

        _cfg.ShowSlidecastMarker = def.ShowSlidecastMarker;
        _cfg.SlidecastWindowMs = def.SlidecastWindowMs;
        _cfg.SlidecastTickWidth = def.SlidecastTickWidth;
        _cfg.SlidecastTickColor = def.SlidecastTickColor;
        _cfg.RecolorInSlidecastWindow = def.RecolorInSlidecastWindow;

        _cfg.ShowLatencyZone = def.ShowLatencyZone;
        _cfg.LatencyMode = def.LatencyMode;
        _cfg.ManualLatencyMs = def.ManualLatencyMs;
        _cfg.MaxLatencyZoneRatio = def.MaxLatencyZoneRatio;
        _cfg.LatencyZoneColor = def.LatencyZoneColor;
        _cfg.ShowLatencyText = def.ShowLatencyText;
        _cfg.LatencyTextColor = def.LatencyTextColor;
        _cfg.LatencyFontSize = def.LatencyFontSize;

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

        _cfg.EnableChannelingSupport = def.EnableChannelingSupport;
        _cfg.ChannelingStatusIds = def.ChannelingStatusIds;

        _state.Reset();
        _saveConfig();
    }

    public void DrawSettings()
    {
        bool changed = false;

        if (ImGui.BeginTabBar("PlayerCastBarTabs"))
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

            if (ImGui.BeginTabItem("滑步与延迟"))
            {
                changed |= DrawSlideAndLatencyTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("文字排版"))
            {
                changed |= DrawTypographyTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("引导与中断"))
            {
                changed |= DrawChannelAndInterruptTab();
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
        if (ImGui.Checkbox("启用人物咏唱条", ref en)) { _cfg.Enabled = en; c = true; }
        ImGui.SameLine();
        bool hideVanilla = _cfg.HideVanillaCastBar;
        if (ImGui.Checkbox("隐藏原版咏唱条 (_CastBar)", ref hideVanilla)) { _cfg.HideVanillaCastBar = hideVanilla; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("定位模式与尺寸");

        bool anchor = _cfg.AnchorToVanillaHud;
        if (ImGui.Checkbox("跟随原版 _CastBar 位置（在游戏「界面设置」中拖动）", ref anchor)) { _cfg.AnchorToVanillaHud = anchor; c = true; }

        if (_cfg.AnchorToVanillaHud)
        {
            bool followScale = _cfg.FollowVanillaHudScale;
            if (ImGui.Checkbox("同步原版 HUD 缩放百分比", ref followScale)) { _cfg.FollowVanillaHudScale = followScale; c = true; }
            ImGui.SameLine();
            bool prevHud = _cfg.PreviewInHudLayout;
            if (ImGui.Checkbox("打开「界面设置」时自动显示预览", ref prevHud)) { _cfg.PreviewInHudLayout = prevHud; c = true; }

            float ox = _cfg.OffsetX, oy = _cfg.OffsetY;
            ImGui.SetNextItemWidth(160f);
            if (ImGui.DragFloat("微调偏移 X", ref ox, 1f, -400f, 400f, "%.0f px")) { _cfg.OffsetX = ox; c = true; }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(160f);
            if (ImGui.DragFloat("微调偏移 Y", ref oy, 1f, -400f, 400f, "%.0f px")) { _cfg.OffsetY = oy; c = true; }
        }
        else
        {
            float x = _cfg.X, y = _cfg.Y;
            ImGui.SetNextItemWidth(160f);
            if (ImGui.DragFloat("X 坐标", ref x, 1f, 0f, 3840f, "%.0f")) { _cfg.X = x; c = true; }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(160f);
            if (ImGui.DragFloat("Y 坐标", ref y, 1f, 0f, 2160f, "%.0f")) { _cfg.Y = y; c = true; }
        }

        float w = _cfg.Width, h = _cfg.Height, sc = _cfg.Scale;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("总宽度 (px)", ref w, 120f, 600f, "%.0f")) { _cfg.Width = w; c = true; }
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("高度 (px)", ref h, 14f, 64f, "%.0f")) { _cfg.Height = h; c = true; }
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("整体缩放", ref sc, 0.60f, 2.00f, "%.2f")) { _cfg.Scale = sc; c = true; }

        int layer = (int)_cfg.OverlayLayer;
        ImGui.SetNextItemWidth(260f);
        if (ImGui.Combo("渲染层级", ref layer, LayerLabels, LayerLabels.Length))
        {
            _cfg.OverlayLayer = (CastOverlayLayerOption)layer;
            c = true;
        }

        ImGui.Separator();
        ImGui.TextUnformatted("技能图标");

        int iconPos = (int)_cfg.IconPosition;
        ImGui.SetNextItemWidth(160f);
        if (ImGui.Combo("图标位置", ref iconPos, IconPosLabels, IconPosLabels.Length))
        {
            _cfg.IconPosition = (CastIconPosition)iconPos;
            c = true;
        }

        if (_cfg.IconPosition != CastIconPosition.Hidden)
        {
            float iconGap = _cfg.IconGap;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("图标间距 (0=共用边框)", ref iconGap, 0f, 12f, "%.0f px")) { _cfg.IconGap = iconGap; c = true; }

            if (_cfg.IconGap > 0f)
            {
                float iconSize = _cfg.IconSize;
                ImGui.SetNextItemWidth(220f);
                if (ImGui.SliderFloat("独立图标尺寸 (0=自动)", ref iconSize, 0f, 72f, "%.0f px")) { _cfg.IconSize = iconSize; c = true; }
            }

            float iconCrop = _cfg.IconCrop * 100f;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("裁切原版亮边 (%)", ref iconCrop, 0f, 16f, "%.1f%%")) { _cfg.IconCrop = iconCrop * 0.01f; c = true; }

            bool hideMissing = _cfg.HideIconWhenMissing;
            if (ImGui.Checkbox("无图标交互读条时自动收起图标位", ref hideMissing)) { _cfg.HideIconWhenMissing = hideMissing; c = true; }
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
        if (ImGui.SliderFloat("边框厚度 (px)", ref border, 0f, 3f, "%.0f")) { _cfg.BorderThickness = border; c = true; }

        Vector4 borderCol = _cfg.BorderColor;
        if (ImGui.ColorEdit4("边框颜色", ref borderCol)) { _cfg.BorderColor = borderCol; c = true; }

        Vector4 bgCol = _cfg.BackgroundColor;
        if (ImGui.ColorEdit4("读条暗底颜色", ref bgCol)) { _cfg.BackgroundColor = bgCol; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("状态配色");

        bool useJobCol = _cfg.UseJobColor;
        if (ImGui.Checkbox("普通读条使用当前职业色", ref useJobCol)) { _cfg.UseJobColor = useJobCol; c = true; }

        if (!_cfg.UseJobColor)
        {
            Vector4 normalCol = _cfg.NormalCastColor;
            if (ImGui.ColorEdit4("普通读条颜色", ref normalCol)) { _cfg.NormalCastColor = normalCol; c = true; }
        }

        Vector4 chCol = _cfg.ChannelCastColor;
        if (ImGui.ColorEdit4("引导排空颜色", ref chCol)) { _cfg.ChannelCastColor = chCol; c = true; }

        Vector4 intCol = _cfg.InterruptedColor;
        if (ImGui.ColorEdit4("中断状态颜色", ref intCol)) { _cfg.InterruptedColor = intCol; c = true; }

        Vector4 compCol = _cfg.CompletedColor;
        if (ImGui.ColorEdit4("完成淡出颜色", ref compCol)) { _cfg.CompletedColor = compCol; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("前沿发光 (Spark)");

        bool showSpark = _cfg.ShowSpark;
        if (ImGui.Checkbox("显示前沿发光竖线", ref showSpark)) { _cfg.ShowSpark = showSpark; c = true; }
        if (_cfg.ShowSpark)
        {
            float sparkW = _cfg.SparkWidth;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("Spark 柔光宽度", ref sparkW, 6f, 32f, "%.0f px")) { _cfg.SparkWidth = sparkW; c = true; }
            Vector4 sparkCol = _cfg.SparkColor;
            if (ImGui.ColorEdit4("Spark 颜色", ref sparkCol)) { _cfg.SparkColor = sparkCol; c = true; }
        }

        return c;
    }

    private bool DrawSlideAndLatencyTab()
    {
        bool c = false;

        ImGui.TextUnformatted("滑步线 (Slidecast)");
        bool showSlide = _cfg.ShowSlidecastMarker;
        if (ImGui.Checkbox("显示滑步提示线", ref showSlide)) { _cfg.ShowSlidecastMarker = showSlide; c = true; }
        if (_cfg.ShowSlidecastMarker)
        {
            float swMs = _cfg.SlidecastWindowMs;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("滑步窗口时间 (ms)", ref swMs, 100f, 800f, "%.0f ms")) { _cfg.SlidecastWindowMs = swMs; c = true; }

            float tw = _cfg.SlidecastTickWidth;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("滑步线宽度 (px)", ref tw, 1f, 4f, "%.0f")) { _cfg.SlidecastTickWidth = tw; c = true; }

            Vector4 tc = _cfg.SlidecastTickColor;
            if (ImGui.ColorEdit4("滑步线颜色", ref tc)) { _cfg.SlidecastTickColor = tc; c = true; }

            bool recolor = _cfg.RecolorInSlidecastWindow;
            if (ImGui.Checkbox("进入滑步区间时自动变色", ref recolor)) { _cfg.RecolorInSlidecastWindow = recolor; c = true; }
            if (_cfg.RecolorInSlidecastWindow)
            {
                Vector4 sc = _cfg.SlidecastReadyColor;
                if (ImGui.ColorEdit4("滑步区间进度条色", ref sc)) { _cfg.SlidecastReadyColor = sc; c = true; }
            }
        }

        ImGui.Separator();
        ImGui.TextUnformatted("延迟安全区红条 (Latency Safe Zone)");

        bool showLat = _cfg.ShowLatencyZone;
        if (ImGui.Checkbox("显示延迟安全区红条", ref showLat)) { _cfg.ShowLatencyZone = showLat; c = true; }
        ImGui.SameLine();
        bool showLatTxt = _cfg.ShowLatencyText;
        if (ImGui.Checkbox("显示顶部 XXXms 标签", ref showLatTxt)) { _cfg.ShowLatencyText = showLatTxt; c = true; }

        int mode = (int)_cfg.LatencyMode;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("延迟数据来源", ref mode, LatencyModeLabels, LatencyModeLabels.Length))
        {
            _cfg.LatencyMode = (LatencySourceMode)mode;
            c = true;
        }

        float manualMs = _cfg.ManualLatencyMs;
        ImGui.SetNextItemWidth(220f);
        string msLabel = _cfg.LatencyMode == LatencySourceMode.AutoMeasured ? "未采样时回退延迟 (ms)" : "固定延迟数值 (ms)";
        if (ImGui.SliderFloat(msLabel, ref manualMs, 0f, 350f, "%.0f ms")) { _cfg.ManualLatencyMs = manualMs; c = true; }

        float maxRatio = _cfg.MaxLatencyZoneRatio * 100f;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("红区最大占条宽比例 (%)", ref maxRatio, 10f, 60f, "%.0f%%")) { _cfg.MaxLatencyZoneRatio = maxRatio * 0.01f; c = true; }

        Vector4 latCol = _cfg.LatencyZoneColor;
        if (ImGui.ColorEdit4("延迟红区颜色", ref latCol)) { _cfg.LatencyZoneColor = latCol; c = true; }

        if (_cfg.ShowLatencyText)
        {
            Vector4 latTxtCol = _cfg.LatencyTextColor;
            if (ImGui.ColorEdit4("延迟文字颜色", ref latTxtCol)) { _cfg.LatencyTextColor = latTxtCol; c = true; }
            int latFs = _cfg.LatencyFontSize;
            ImGui.SetNextItemWidth(160f);
            if (ImGui.SliderInt("延迟文字字号", ref latFs, 8, 20)) { _cfg.LatencyFontSize = latFs; c = true; }
        }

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
            ImGui.SetNextItemWidth(240f);
            if (ImGui.Combo("技能名字体", ref nf, FontLabels, FontLabels.Length)) { _cfg.SpellNameFont = (CastFontChoice)nf; c = true; }

            int nfs = _cfg.SpellNameFontSize;
            ImGui.SetNextItemWidth(180f);
            if (ImGui.SliderInt("技能名字号", ref nfs, 9, 28)) { _cfg.SpellNameFontSize = nfs; c = true; }

            Vector4 nc = _cfg.SpellNameColor;
            if (ImGui.ColorEdit4("技能名颜色", ref nc)) { _cfg.SpellNameColor = nc; c = true; }

            Vector4 noc = _cfg.SpellNameOutlineColor;
            if (ImGui.ColorEdit4("技能名描边色", ref noc)) { _cfg.SpellNameOutlineColor = noc; c = true; }

            float ox = _cfg.SpellNameOffsetX, oy = _cfg.SpellNameOffsetY;
            ImGui.SetNextItemWidth(130f);
            if (ImGui.DragFloat("技能名 X 偏移", ref ox, 0.5f, -40f, 40f, "%.0f")) { _cfg.SpellNameOffsetX = ox; c = true; }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(130f);
            if (ImGui.DragFloat("技能名 Y 偏移", ref oy, 0.5f, -20f, 20f, "%.0f")) { _cfg.SpellNameOffsetY = oy; c = true; }
        }

        ImGui.Separator();
        ImGui.TextUnformatted("读条时间");
        bool showTime = _cfg.ShowCastTime;
        if (ImGui.Checkbox("显示读条时间", ref showTime)) { _cfg.ShowCastTime = showTime; c = true; }
        if (_cfg.ShowCastTime)
        {
            int tf = (int)_cfg.TimeFormat;
            ImGui.SetNextItemWidth(240f);
            if (ImGui.Combo("时间格式", ref tf, TimeFormatLabels, TimeFormatLabels.Length)) { _cfg.TimeFormat = (CastTimeFormat)tf; c = true; }

            if (_cfg.TimeFormat != CastTimeFormat.Percent)
            {
                int dec = _cfg.TimeDecimals;
                ImGui.SetNextItemWidth(180f);
                if (ImGui.SliderInt("小数位数", ref dec, 1, 2)) { _cfg.TimeDecimals = dec; c = true; }
            }

            int tfFont = (int)_cfg.CastTimeFont;
            ImGui.SetNextItemWidth(240f);
            if (ImGui.Combo("时间字体", ref tfFont, FontLabels, FontLabels.Length)) { _cfg.CastTimeFont = (CastFontChoice)tfFont; c = true; }

            int tfs = _cfg.CastTimeFontSize;
            ImGui.SetNextItemWidth(180f);
            if (ImGui.SliderInt("时间字号", ref tfs, 9, 28)) { _cfg.CastTimeFontSize = tfs; c = true; }

            Vector4 tc = _cfg.CastTimeColor;
            if (ImGui.ColorEdit4("时间颜色", ref tc)) { _cfg.CastTimeColor = tc; c = true; }

            Vector4 toc = _cfg.CastTimeOutlineColor;
            if (ImGui.ColorEdit4("时间描边色", ref toc)) { _cfg.CastTimeOutlineColor = toc; c = true; }

            float ox = _cfg.CastTimeOffsetX, oy = _cfg.CastTimeOffsetY;
            ImGui.SetNextItemWidth(130f);
            if (ImGui.DragFloat("时间 X 偏移", ref ox, 0.5f, -40f, 40f, "%.0f")) { _cfg.CastTimeOffsetX = ox; c = true; }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(130f);
            if (ImGui.DragFloat("时间 Y 偏移", ref oy, 0.5f, -20f, 20f, "%.0f")) { _cfg.CastTimeOffsetY = oy; c = true; }
        }

        return c;
    }

    private bool DrawChannelAndInterruptTab()
    {
        bool c = false;

        ImGui.TextUnformatted("中断与完成动画");
        bool showInt = _cfg.ShowInterruptedState;
        if (ImGui.Checkbox("启用中断/取消红色状态", ref showInt)) { _cfg.ShowInterruptedState = showInt; c = true; }
        if (_cfg.ShowInterruptedState)
        {
            string intText = _cfg.InterruptedText ?? "已中断";
            ImGui.SetNextItemWidth(200f);
            if (ImGui.InputText("中断提示文案", ref intText, 32)) { _cfg.InterruptedText = intText; c = true; }

            float hold = _cfg.InterruptedHoldSec;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("中断保持时间 (秒)", ref hold, 0f, 1.5f, "%.2f s")) { _cfg.InterruptedHoldSec = hold; c = true; }

            float fade = _cfg.InterruptedFadeSec;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("中断淡出时间 (秒)", ref fade, 0.05f, 1.5f, "%.2f s")) { _cfg.InterruptedFadeSec = fade; c = true; }
        }

        float compFade = _cfg.CompletedFadeSec;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.SliderFloat("完成淡出时间 (0=立即消失)", ref compFade, 0f, 0.8f, "%.2f s")) { _cfg.CompletedFadeSec = compFade; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("引导类技能反向排空 (Channeling)");
        bool enCh = _cfg.EnableChannelingSupport;
        if (ImGui.Checkbox("启用引导状态检测", ref enCh)) { _cfg.EnableChannelingSupport = enCh; c = true; }

        if (_cfg.EnableChannelingSupport)
        {
            ImGui.SetNextItemWidth(160f);
            ImGui.InputInt("新增 Status ID", ref _newStatusIdInput);
            ImGui.SameLine();
            if (ImGui.Button("添加##AddChannelStatus") && _newStatusIdInput > 0)
            {
                uint id = (uint)_newStatusIdInput;
                if (!_cfg.ChannelingStatusIds.Contains(id))
                {
                    _cfg.ChannelingStatusIds.Add(id);
                    c = true;
                }
                _newStatusIdInput = 0;
            }
            ImGui.SameLine();
            if (ImGui.Button("恢复默认引导列表"))
            {
                _cfg.ChannelingStatusIds = PlayerCastBarConfig.CreateDefaultChannelingStatuses();
                c = true;
            }

            if (ImGui.BeginChild("ChannelStatusList", new Vector2(0, 160), true))
            {
                for (int i = _cfg.ChannelingStatusIds.Count - 1; i >= 0; i--)
                {
                    uint id = _cfg.ChannelingStatusIds[i];
                    var meta = _resolver.ResolveStatus(id);
                    string label = string.IsNullOrEmpty(meta.Name) ? $"未知状态 ({id})" : $"{meta.Name}  [ID: {id}]";
                    ImGui.TextUnformatted(label);
                    ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - 52f);
                    if (ImGui.SmallButton($"移除##{id}"))
                    {
                        _cfg.ChannelingStatusIds.RemoveAt(i);
                        c = true;
                    }
                }
            }
            ImGui.EndChild();
        }

        return c;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _addonHider.SetHidden(VanillaCastBarAddonName, false);
        if (_overlayController != null && _node != null)
        {
            try { _overlayController.RemoveNode(_node); } catch { }
        }
        _node?.Dispose();
        _node = null;
    }
}
