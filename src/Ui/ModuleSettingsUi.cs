using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.EnemyList;
using FElvUI.Modules.NamePlates;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using FElvUI.Modules.TargetCastBar;
using FElvUI.Modules.UnitFrames;

namespace FElvUI.Ui;

internal static class SettingsUiKit
{
    private static readonly string[] FontLabels = PlayerCastBarConfig.FontChoiceLabels;
    private static readonly string[] StatusTimerPosLabels = ["图标内底部", "图标正中", "图标下方", "图标内顶部"];
    private static readonly string[] StatusStackPosLabels = ["右上角", "左上角", "右下角", "左下角"];

    public static bool DrawOffsetXY(string id, string labelPrefix, ref float ox, ref float oy, float min = -240f, float max = 240f, float speed = 0.5f)
    {
        bool c = false;
        ImGui.PushID(id);
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.DragFloat($"{labelPrefix} X 偏移", ref ox, speed, min, max, "%.0f px")) c = true;
        if (MathF.Abs(ox) > 0.01f || MathF.Abs(oy) > 0.01f)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("归零"))
            {
                ox = 0f;
                oy = 0f;
                c = true;
            }
        }
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.DragFloat($"{labelPrefix} Y 偏移", ref oy, speed, min, max, "%.0f px")) c = true;
        ImGui.PopID();
        return c;
    }

    public static bool DrawTextFreedomBlock(
        string id,
        string header,
        ref FrameAnchor anchor,
        ref TextAlignMode align,
        ref TextEffectStyle effect,
        ref float ox,
        ref float oy,
        float oxMin = -240f,
        float oxMax = 240f,
        float oyMin = -120f,
        float oyMax = 120f,
        bool defaultOpen = false)
    {
        bool c = false;
        ImGui.PushID(id);
        var flags = defaultOpen ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None;
        if (ImGui.TreeNodeEx(header, flags))
        {
            int a = (int)anchor;
            ImGui.SetNextItemWidth(210f);
            if (ImGui.Combo("位置锚点", ref a, Fmt.FrameAnchorLabels, Fmt.FrameAnchorLabels.Length))
            {
                anchor = (FrameAnchor)a;
                c = true;
            }
            int al = (int)align;
            ImGui.SetNextItemWidth(160f);
            if (ImGui.Combo("对齐方式", ref al, Fmt.TextAlignLabels, Fmt.TextAlignLabels.Length))
            {
                align = (TextAlignMode)al;
                c = true;
            }
            int fx = (int)effect;
            ImGui.SetNextItemWidth(180f);
            if (ImGui.Combo("文字特效", ref fx, Fmt.TextEffectLabels, Fmt.TextEffectLabels.Length))
            {
                effect = (TextEffectStyle)fx;
                c = true;
            }
            c |= DrawOffsetXY("off", "位置", ref ox, ref oy, MathF.Min(oxMin, oyMin), MathF.Max(oxMax, oyMax));
            ImGui.TreePop();
        }
        ImGui.PopID();
        return c;
    }

    public static bool DrawMiniCastFreedomBlock(
        string id,
        ref float barOx,
        ref float barOy,
        ref CastFontChoice nameFont,
        ref CastFontChoice timeFont,
        ref Vector4 textColor,
        ref Vector4 timeColor,
        ref Vector4 outlineColor,
        ref TextEffectStyle effect,
        ref float nameOx,
        ref float nameOy,
        ref float timeOx,
        ref float timeOy,
        ref float textPadX,
        ref float iconCrop,
        ref float iconGap,
        ref bool iconOnRight,
        bool showTime,
        bool showInlineIconControls = true)
    {
        bool c = false;
        ImGui.PushID(id);
        if (ImGui.TreeNodeEx("咏唱条位置与文字精细排版", ImGuiTreeNodeFlags.None))
        {
            c |= DrawOffsetXY("bar", "条体", ref barOx, ref barOy, -240f, 240f);
            ImGui.SetNextItemWidth(190f);
            if (UiWidgets.SliderFloat("文字内边距 (px)", ref textPadX, 0f, 24f, "%.0f")) c = true;
            if (showInlineIconControls)
            {
                if (ImGui.Checkbox("技能图标放在右侧", ref iconOnRight)) c = true;
                ImGui.SetNextItemWidth(190f);
                if (UiWidgets.SliderFloat("图标间距 (px)", ref iconGap, 0f, 16f, "%.0f")) c = true;
                float cropPct = iconCrop * 100f;
                ImGui.SetNextItemWidth(190f);
                if (UiWidgets.SliderFloat("图标裁切 (%)", ref cropPct, 0f, 25f, "%.1f%%"))
                {
                    iconCrop = cropPct * 0.01f;
                    c = true;
                }
            }
            ImGui.Separator();
            int nf = (int)nameFont;
            ImGui.SetNextItemWidth(200f);
            if (ImGui.Combo("技能名字体", ref nf, FontLabels, FontLabels.Length)) { nameFont = (CastFontChoice)nf; c = true; }
            if (ImGui.ColorEdit4("技能名颜色", ref textColor, ImGuiColorEditFlags.AlphaBar)) c = true;
            int fx = (int)effect;
            ImGui.SetNextItemWidth(180f);
            if (ImGui.Combo("文字特效", ref fx, Fmt.TextEffectLabels, Fmt.TextEffectLabels.Length)) { effect = (TextEffectStyle)fx; c = true; }
            if (ImGui.ColorEdit4("文字描边色", ref outlineColor, ImGuiColorEditFlags.AlphaBar)) c = true;
            c |= DrawOffsetXY("nm", "技能名", ref nameOx, ref nameOy, -160f, 160f);
            if (showTime)
            {
                ImGui.Separator();
                int tf = (int)timeFont;
                ImGui.SetNextItemWidth(200f);
                if (ImGui.Combo("时间字体", ref tf, FontLabels, FontLabels.Length)) { timeFont = (CastFontChoice)tf; c = true; }
                if (ImGui.ColorEdit4("时间颜色", ref timeColor, ImGuiColorEditFlags.AlphaBar)) c = true;
                c |= DrawOffsetXY("tm", "时间", ref timeOx, ref timeOy, -160f, 160f);
            }
            ImGui.TreePop();
        }
        ImGui.PopID();
        return c;
    }

    public static bool DrawStatusFreedomBlock(
        string id,
        ref float stripOx,
        ref float stripOy,
        ref float iconCrop,
        bool showTimers,
        ref CastFontChoice timerFont,
        ref int timerFontSize,
        ref PartyStatusTimerPosition timerPos,
        ref float timerOx,
        ref float timerOy,
        ref float timerDec,
        ref Vector4 timerColor,
        ref Vector4 timerOutlineColor,
        ref TextEffectStyle timerEffect,
        ref bool timerWarn,
        ref float timerWarnThr,
        ref Vector4 timerWarnColor,
        ref bool showStacks,
        ref CastFontChoice stackFont,
        ref int stackFontSize,
        ref PartyStatusStackPosition stackPos,
        ref float stackOx,
        ref float stackOy,
        ref Vector4 stackColor,
        ref Vector4 stackOutlineColor,
        ref TextEffectStyle stackEffect)
    {
        bool c = false;
        ImGui.PushID(id);
        ImGui.Separator();
        c |= DrawOffsetXY("strip", "图标条整体", ref stripOx, ref stripOy, -200f, 200f);
        float cropPct = iconCrop * 100f;
        ImGui.SetNextItemWidth(190f);
        if (UiWidgets.SliderFloat("方框图标裁切 (%)", ref cropPct, 0f, 25f, "%.1f%%"))
        {
            iconCrop = cropPct * 0.01f;
            c = true;
        }
        if (showTimers)
        {
            ImGui.Separator();
            if (ImGui.TreeNodeEx("倒计时文字自定义", ImGuiTreeNodeFlags.DefaultOpen))
            {
                int tFont = (int)timerFont;
                ImGui.SetNextItemWidth(200f);
                if (ImGui.Combo("倒计时字体", ref tFont, FontLabels, FontLabels.Length)) { timerFont = (CastFontChoice)tFont; c = true; }
                int tSize = timerFontSize > 0 ? timerFontSize : 9;
                ImGui.SetNextItemWidth(180f);
                if (UiWidgets.SliderInt("倒计时字号", ref tSize, 6, 32)) { timerFontSize = tSize; c = true; }
                int tPos = (int)timerPos;
                ImGui.SetNextItemWidth(200f);
                if (ImGui.Combo("倒计时位置", ref tPos, StatusTimerPosLabels, StatusTimerPosLabels.Length)) { timerPos = (PartyStatusTimerPosition)tPos; c = true; }
                int tFx = (int)timerEffect;
                ImGui.SetNextItemWidth(180f);
                if (ImGui.Combo("倒计时特效", ref tFx, Fmt.TextEffectLabels, Fmt.TextEffectLabels.Length)) { timerEffect = (TextEffectStyle)tFx; c = true; }
                c |= DrawOffsetXY("tm", "倒计时", ref timerOx, ref timerOy, -40f, 40f);
                ImGui.SetNextItemWidth(190f);
                if (UiWidgets.SliderFloat("小数显示阈值 (秒, 0=仅整数)", ref timerDec, 0f, 30f, "%.0f")) c = true;
                if (ImGui.ColorEdit4("倒计时颜色", ref timerColor, ImGuiColorEditFlags.AlphaBar)) c = true;
                if (ImGui.ColorEdit4("倒计时描边色", ref timerOutlineColor, ImGuiColorEditFlags.AlphaBar)) c = true;
                if (ImGui.Checkbox("临近结束变色提醒", ref timerWarn)) c = true;
                if (timerWarn)
                {
                    ImGui.SetNextItemWidth(180f);
                    if (UiWidgets.SliderFloat("提醒阈值 (秒)", ref timerWarnThr, 1f, 15f, "%.0f")) c = true;
                    if (ImGui.ColorEdit4("提醒颜色", ref timerWarnColor, ImGuiColorEditFlags.AlphaBar)) c = true;
                }
                ImGui.TreePop();
            }
        }
        if (showStacks)
        {
            ImGui.Separator();
            if (ImGui.TreeNodeEx("层数角标自定义", ImGuiTreeNodeFlags.DefaultOpen))
            {
                int sFont = (int)stackFont;
                ImGui.SetNextItemWidth(200f);
                if (ImGui.Combo("层数字体", ref sFont, FontLabels, FontLabels.Length)) { stackFont = (CastFontChoice)sFont; c = true; }
                int sSize = stackFontSize > 0 ? stackFontSize : 8;
                ImGui.SetNextItemWidth(180f);
                if (UiWidgets.SliderInt("层数字号", ref sSize, 6, 28)) { stackFontSize = sSize; c = true; }
                int sPos = (int)stackPos;
                ImGui.SetNextItemWidth(200f);
                if (ImGui.Combo("层数位置", ref sPos, StatusStackPosLabels, StatusStackPosLabels.Length)) { stackPos = (PartyStatusStackPosition)sPos; c = true; }
                int sFx = (int)stackEffect;
                ImGui.SetNextItemWidth(180f);
                if (ImGui.Combo("层数特效", ref sFx, Fmt.TextEffectLabels, Fmt.TextEffectLabels.Length)) { stackEffect = (TextEffectStyle)sFx; c = true; }
                c |= DrawOffsetXY("sk", "层数", ref stackOx, ref stackOy, -40f, 40f);
                if (ImGui.ColorEdit4("层数颜色", ref stackColor, ImGuiColorEditFlags.AlphaBar)) c = true;
                if (ImGui.ColorEdit4("层数描边色", ref stackOutlineColor, ImGuiColorEditFlags.AlphaBar)) c = true;
                ImGui.TreePop();
            }
        }
        ImGui.PopID();
        return c;
    }
}

internal static class PlayerCastBarSettingsUi
{
    private static readonly string[] FontLabels = PlayerCastBarConfig.FontChoiceLabels;

    private static readonly string[] IconPosLabels = ["左侧", "右侧", "隐藏"];
    private static readonly string[] LayerLabels = ["游戏界面后方", "游戏界面上方"];
    private static readonly string[] LatencyModeLabels = ["自动实测", "手动固定"];
    private static readonly string[] TimeFormatLabels =
    [
        "已读 / 总计",
        "仅剩余时间",
        "剩余 / 总计",
        "仅已读时间",
        "百分比",
    ];
    private const string VanillaCastBarAddonName = "_CastBar";
    private static int _newStatusIdInput;
    public static void Draw(PlayerCastBarConfig _cfg, ActionMetadataResolver _resolver, Action saveConfig)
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

        if (changed) { ConfigSanitizer.Bump(); saveConfig(); }
    


        bool DrawLayoutTab()
    {
        bool c = false;
        bool hideVanilla = _cfg.HideVanillaCastBar;
        if (ImGui.Checkbox("隐藏原版咏唱条", ref hideVanilla)) { _cfg.HideVanillaCastBar = hideVanilla; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("定位模式与尺寸");

        bool followScale = _cfg.FollowVanillaHudScale;
        if (ImGui.Checkbox("跟随游戏界面缩放", ref followScale)) { _cfg.FollowVanillaHudScale = followScale; c = true; }
        ImGui.SameLine();
        if (ImGui.SmallButton("对齐到原版位置"))
        {
            if (VanillaHudAnchor.TryReadVanillaNormalizedPosition(VanillaCastBarAddonName, useCenter: true, out float nx, out float ny))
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

        float w = _cfg.Width, h = _cfg.Height, sc = _cfg.Scale;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("总宽度 (px)", ref w, 120f, 600f, "%.0f")) { _cfg.Width = w; c = true; }
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("高度 (px)", ref h, 14f, 64f, "%.0f")) { _cfg.Height = h; c = true; }
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("整体缩放", ref sc, 0.60f, 2.00f, "%.2f")) { _cfg.Scale = sc; c = true; }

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
            ImGui.SetNextItemWidth(210f);
            if (UiWidgets.SliderFloat("图标间距 (0=共用边框)", ref iconGap, 0f, 24f, "%.0f px")) { _cfg.IconGap = iconGap; c = true; }

            float iconSize = _cfg.IconSize;
            ImGui.SetNextItemWidth(210f);
            if (UiWidgets.SliderFloat("图标尺寸 (0=自动)", ref iconSize, 0f, 72f, "%.0f px")) { _cfg.IconSize = iconSize; c = true; }

            bool iconBorder = _cfg.IconShowBorder;
            if (ImGui.Checkbox("显示独立图标边框", ref iconBorder)) { _cfg.IconShowBorder = iconBorder; c = true; }

            float iconCrop = _cfg.IconCrop * 100f;
            ImGui.SetNextItemWidth(210f);
            if (UiWidgets.SliderFloat("裁切原版亮边 (%)", ref iconCrop, 0f, 25f, "%.1f%%")) { _cfg.IconCrop = iconCrop * 0.01f; c = true; }

            c |= SettingsUiKit.DrawOffsetXY("pcb_ic", "图标", ref _cfg.IconOffsetX, ref _cfg.IconOffsetY, -120f, 120f);

            bool hideMissing = _cfg.HideIconWhenMissing;
            if (ImGui.Checkbox("无图标交互读条时自动收起图标位", ref hideMissing)) { _cfg.HideIconWhenMissing = hideMissing; c = true; }
        }

        return c;
    }

        bool DrawAppearanceTab()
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
            if (UiWidgets.SliderFloat("Spark 柔光宽度", ref sparkW, 6f, 32f, "%.0f px")) { _cfg.SparkWidth = sparkW; c = true; }
            Vector4 sparkCol = _cfg.SparkColor;
            if (ImGui.ColorEdit4("Spark 颜色", ref sparkCol)) { _cfg.SparkColor = sparkCol; c = true; }
        }

        return c;
    }

        bool DrawSlideAndLatencyTab()
    {
        bool c = false;

        ImGui.TextUnformatted("滑步线 (Slidecast)");
        bool showSlide = _cfg.ShowSlidecastMarker;
        if (ImGui.Checkbox("显示滑步提示线", ref showSlide)) { _cfg.ShowSlidecastMarker = showSlide; c = true; }
        if (_cfg.ShowSlidecastMarker)
        {
            float swMs = _cfg.SlidecastWindowMs;
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.SliderFloat("滑步窗口时间 (ms)", ref swMs, 100f, 800f, "%.0f ms")) { _cfg.SlidecastWindowMs = swMs; c = true; }

            float tw = _cfg.SlidecastTickWidth;
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.SliderFloat("滑步线宽度 (px)", ref tw, 1f, 4f, "%.0f")) { _cfg.SlidecastTickWidth = tw; c = true; }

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
        if (UiWidgets.SliderFloat(msLabel, ref manualMs, 0f, 350f, "%.0f ms")) { _cfg.ManualLatencyMs = manualMs; c = true; }

        float maxRatio = _cfg.MaxLatencyZoneRatio * 100f;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("红区最大占条宽比例 (%)", ref maxRatio, 10f, 60f, "%.0f%%")) { _cfg.MaxLatencyZoneRatio = maxRatio * 0.01f; c = true; }

        Vector4 latCol = _cfg.LatencyZoneColor;
        if (ImGui.ColorEdit4("延迟红区颜色", ref latCol)) { _cfg.LatencyZoneColor = latCol; c = true; }

        if (_cfg.ShowLatencyText)
        {
            Vector4 latTxtCol = _cfg.LatencyTextColor;
            if (ImGui.ColorEdit4("延迟文字颜色", ref latTxtCol)) { _cfg.LatencyTextColor = latTxtCol; c = true; }
            Vector4 latOutCol = _cfg.LatencyTextOutlineColor;
            if (ImGui.ColorEdit4("延迟文字描边色", ref latOutCol)) { _cfg.LatencyTextOutlineColor = latOutCol; c = true; }
            int latFont = (int)_cfg.LatencyTextFont;
            ImGui.SetNextItemWidth(200f);
            if (ImGui.Combo("延迟文字字体", ref latFont, FontLabels, FontLabels.Length)) { _cfg.LatencyTextFont = (CastFontChoice)latFont; c = true; }
            int latFs = _cfg.LatencyFontSize;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderInt("延迟文字字号", ref latFs, 6, 32)) { _cfg.LatencyFontSize = latFs; c = true; }
            c |= SettingsUiKit.DrawTextFreedomBlock("pcb_lat", "延迟文字定位与偏移", ref _cfg.LatencyTextAnchor, ref _cfg.LatencyTextAlign, ref _cfg.LatencyTextEffect, ref _cfg.LatencyTextOffsetX, ref _cfg.LatencyTextOffsetY);
        }

        return c;
    }

        bool DrawTypographyTab()
    {
        bool c = false;

        float textPad = _cfg.TextPaddingX;
        ImGui.SetNextItemWidth(190f);
        if (UiWidgets.SliderFloat("条内文字左右边距 (px)", ref textPad, 0f, 32f, "%.0f")) { _cfg.TextPaddingX = textPad; c = true; }
        ImGui.Separator();

        ImGui.TextUnformatted("技能名称");
        bool showName = _cfg.ShowSpellName;
        if (ImGui.Checkbox("显示技能名称", ref showName)) { _cfg.ShowSpellName = showName; c = true; }
        if (_cfg.ShowSpellName)
        {
            int nf = (int)_cfg.SpellNameFont;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.Combo("技能名字体", ref nf, FontLabels, FontLabels.Length)) { _cfg.SpellNameFont = (CastFontChoice)nf; c = true; }

            int nfs = _cfg.SpellNameFontSize;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderInt("技能名字号", ref nfs, 6, 48)) { _cfg.SpellNameFontSize = nfs; c = true; }

            Vector4 nc = _cfg.SpellNameColor;
            if (ImGui.ColorEdit4("技能名颜色", ref nc)) { _cfg.SpellNameColor = nc; c = true; }

            Vector4 noc = _cfg.SpellNameOutlineColor;
            if (ImGui.ColorEdit4("技能名描边色", ref noc)) { _cfg.SpellNameOutlineColor = noc; c = true; }

            c |= SettingsUiKit.DrawTextFreedomBlock("pcb_nm", "技能名锚点 / 对齐 / 偏移", ref _cfg.SpellNameAnchor, ref _cfg.SpellNameAlign, ref _cfg.SpellNameEffect, ref _cfg.SpellNameOffsetX, ref _cfg.SpellNameOffsetY, -240f, 240f, -120f, 120f, true);
        }

        ImGui.Separator();
        ImGui.TextUnformatted("读条时间");
        bool showTime = _cfg.ShowCastTime;
        if (ImGui.Checkbox("显示读条时间", ref showTime)) { _cfg.ShowCastTime = showTime; c = true; }
        if (_cfg.ShowCastTime)
        {
            int tf = (int)_cfg.TimeFormat;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.Combo("时间格式", ref tf, TimeFormatLabels, TimeFormatLabels.Length)) { _cfg.TimeFormat = (CastTimeFormat)tf; c = true; }

            if (_cfg.TimeFormat != CastTimeFormat.Percent)
            {
                int dec = _cfg.TimeDecimals;
                ImGui.SetNextItemWidth(180f);
                if (UiWidgets.SliderInt("小数位数", ref dec, 1, 2)) { _cfg.TimeDecimals = dec; c = true; }
            }

            int tfFont = (int)_cfg.CastTimeFont;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.Combo("时间字体", ref tfFont, FontLabels, FontLabels.Length)) { _cfg.CastTimeFont = (CastFontChoice)tfFont; c = true; }

            int tfs = _cfg.CastTimeFontSize;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderInt("时间字号", ref tfs, 6, 48)) { _cfg.CastTimeFontSize = tfs; c = true; }

            Vector4 tc = _cfg.CastTimeColor;
            if (ImGui.ColorEdit4("时间颜色", ref tc)) { _cfg.CastTimeColor = tc; c = true; }

            Vector4 toc = _cfg.CastTimeOutlineColor;
            if (ImGui.ColorEdit4("时间描边色", ref toc)) { _cfg.CastTimeOutlineColor = toc; c = true; }

            c |= SettingsUiKit.DrawTextFreedomBlock("pcb_tm", "时间锚点 / 对齐 / 偏移", ref _cfg.CastTimeAnchor, ref _cfg.CastTimeAlign, ref _cfg.CastTimeEffect, ref _cfg.CastTimeOffsetX, ref _cfg.CastTimeOffsetY, -240f, 240f, -120f, 120f, true);
        }

        return c;
    }

        bool DrawChannelAndInterruptTab()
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
            if (UiWidgets.SliderFloat("中断保持时间 (秒)", ref hold, 0f, 1.5f, "%.2f s")) { _cfg.InterruptedHoldSec = hold; c = true; }

            float fade = _cfg.InterruptedFadeSec;
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.SliderFloat("中断淡出时间 (秒)", ref fade, 0.05f, 1.5f, "%.2f s")) { _cfg.InterruptedFadeSec = fade; c = true; }
        }

        float compFade = _cfg.CompletedFadeSec;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("完成淡出时间 (0=立即消失)", ref compFade, 0f, 0.8f, "%.2f s")) { _cfg.CompletedFadeSec = compFade; c = true; }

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

    }
}
internal static class TargetCastBarSettingsUi
{
    private static readonly string[] FontLabels = PlayerCastBarConfig.FontChoiceLabels;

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
    private const string VanillaTargetCastBarAddonName = "_TargetInfoCastBar";
    public static void Draw(TargetCastBarConfig _cfg, Action saveConfig)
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

        if (c) { ConfigSanitizer.Bump(); saveConfig(); }
    


        bool DrawLayoutTab()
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
        if (_cfg.ShowCastTarget)
        {
            string sep = _cfg.CastTargetSeparator ?? " → ";
            ImGui.SetNextItemWidth(140f);
            if (ImGui.InputText("指向分隔符", ref sep, 16)) { _cfg.CastTargetSeparator = sep; c = true; }
        }
        bool showTag = _cfg.ShowInterruptibleTag;
        if (ImGui.Checkbox("可打断技能显示标识", ref showTag)) { _cfg.ShowInterruptibleTag = showTag; c = true; }
        if (_cfg.ShowInterruptibleTag)
        {
            string tag = _cfg.InterruptibleTagText ?? "[可打断]";
            ImGui.SetNextItemWidth(160f);
            if (ImGui.InputText("可打断标识文字", ref tag, 24)) { _cfg.InterruptibleTagText = tag; c = true; }
        }

        return c;
    }

        bool DrawAppearanceTab()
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
            ImGui.SetNextItemWidth(210f);
            if (UiWidgets.SliderFloat("图标间距 (0=一体拼接)", ref gap, 0f, 24f, "%.0f px")) { _cfg.IconGap = gap; c = true; }
            float isz = _cfg.IconSize;
            ImGui.SetNextItemWidth(210f);
            if (UiWidgets.SliderFloat("图标尺寸 (0=自动)", ref isz, 0f, 72f, "%.0f px")) { _cfg.IconSize = isz; c = true; }
            bool iconBorder = _cfg.IconShowBorder;
            if (ImGui.Checkbox("显示独立图标边框", ref iconBorder)) { _cfg.IconShowBorder = iconBorder; c = true; }
            float crop = _cfg.IconCrop;
            ImGui.SetNextItemWidth(210f);
            if (UiWidgets.SliderFloat("图标边缘裁切", ref crop, 0f, 0.25f, "%.2f")) { _cfg.IconCrop = crop; c = true; }
            c |= SettingsUiKit.DrawOffsetXY("tcb_ic", "图标", ref _cfg.IconOffsetX, ref _cfg.IconOffsetY, -120f, 120f);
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

        bool DrawColorsTab()
    {
        bool c = false;

        Vector4 ec = _cfg.EnemyCastColor;
        if (ImGui.ColorEdit4("敌对普通读条色", ref ec, ImGuiColorEditFlags.AlphaBar)) { _cfg.EnemyCastColor = ec; c = true; }
        Vector4 ic = _cfg.InterruptibleCastColor;
        if (ImGui.ColorEdit4("可打断读条色", ref ic, ImGuiColorEditFlags.AlphaBar)) { _cfg.InterruptibleCastColor = ic; c = true; }
        bool pulse = _cfg.InterruptiblePulseAlert;
        if (ImGui.Checkbox("可打断技能外框呼吸闪烁", ref pulse)) { _cfg.InterruptiblePulseAlert = pulse; c = true; }
        if (_cfg.InterruptiblePulseAlert)
        {
            float gs = _cfg.InterruptibleGlowSize;
            ImGui.SetNextItemWidth(190f);
            if (UiWidgets.SliderFloat("外发光厚度 (px)", ref gs, 1f, 8f, "%.0f")) { _cfg.InterruptibleGlowSize = gs; c = true; }
        }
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

        bool DrawTypographyTab()
    {
        bool c = false;

        float textPad = _cfg.TextPaddingX;
        ImGui.SetNextItemWidth(190f);
        if (UiWidgets.SliderFloat("条内文字左右边距 (px)", ref textPad, 0f, 32f, "%.0f")) { _cfg.TextPaddingX = textPad; c = true; }
        ImGui.Separator();

        ImGui.TextUnformatted("技能名称");
        bool showName = _cfg.ShowSpellName;
        if (ImGui.Checkbox("显示技能名称", ref showName)) { _cfg.ShowSpellName = showName; c = true; }
        if (_cfg.ShowSpellName)
        {
            int nf = (int)_cfg.SpellNameFont;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.Combo("技能名字体", ref nf, FontLabels, FontLabels.Length)) { _cfg.SpellNameFont = (CastFontChoice)nf; c = true; }
            int nfs = _cfg.SpellNameFontSize;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderInt("技能名字号", ref nfs, 6, 48)) { _cfg.SpellNameFontSize = nfs; c = true; }
            Vector4 nc = _cfg.SpellNameColor;
            if (ImGui.ColorEdit4("技能名颜色", ref nc, ImGuiColorEditFlags.AlphaBar)) { _cfg.SpellNameColor = nc; c = true; }
            Vector4 noc = _cfg.SpellNameOutlineColor;
            if (ImGui.ColorEdit4("技能名描边色", ref noc, ImGuiColorEditFlags.AlphaBar)) { _cfg.SpellNameOutlineColor = noc; c = true; }
            c |= SettingsUiKit.DrawTextFreedomBlock("tcb_nm", "技能名锚点 / 对齐 / 偏移", ref _cfg.SpellNameAnchor, ref _cfg.SpellNameAlign, ref _cfg.SpellNameEffect, ref _cfg.SpellNameOffsetX, ref _cfg.SpellNameOffsetY, -240f, 240f, -120f, 120f, true);
        }

        ImGui.Separator();
        ImGui.TextUnformatted("读条时间");
        bool showTime = _cfg.ShowCastTime;
        if (ImGui.Checkbox("显示读条时间", ref showTime)) { _cfg.ShowCastTime = showTime; c = true; }
        if (_cfg.ShowCastTime)
        {
            int tf = (int)_cfg.TimeFormat;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.Combo("时间格式", ref tf, TimeFormatLabels, TimeFormatLabels.Length)) { _cfg.TimeFormat = (CastTimeFormat)tf; c = true; }
            if (_cfg.TimeFormat != CastTimeFormat.Percent)
            {
                int dec = _cfg.TimeDecimals;
                ImGui.SetNextItemWidth(180f);
                if (UiWidgets.SliderInt("小数位数", ref dec, 0, 2)) { _cfg.TimeDecimals = dec; c = true; }
            }
            int tfFont = (int)_cfg.CastTimeFont;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.Combo("时间字体", ref tfFont, FontLabels, FontLabels.Length)) { _cfg.CastTimeFont = (CastFontChoice)tfFont; c = true; }
            int tfs = _cfg.CastTimeFontSize;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderInt("时间字号", ref tfs, 6, 48)) { _cfg.CastTimeFontSize = tfs; c = true; }
            Vector4 tc = _cfg.CastTimeColor;
            if (ImGui.ColorEdit4("时间颜色", ref tc, ImGuiColorEditFlags.AlphaBar)) { _cfg.CastTimeColor = tc; c = true; }
            Vector4 toc = _cfg.CastTimeOutlineColor;
            if (ImGui.ColorEdit4("时间描边色", ref toc, ImGuiColorEditFlags.AlphaBar)) { _cfg.CastTimeOutlineColor = toc; c = true; }
            c |= SettingsUiKit.DrawTextFreedomBlock("tcb_tm", "时间锚点 / 对齐 / 偏移", ref _cfg.CastTimeAnchor, ref _cfg.CastTimeAlign, ref _cfg.CastTimeEffect, ref _cfg.CastTimeOffsetX, ref _cfg.CastTimeOffsetY, -240f, 240f, -120f, 120f, true);
        }

        return c;
    }

    }
}
internal static class UnitFrameSettingsUi
{
    private static readonly string[] FontLabels = PlayerCastBarConfig.FontChoiceLabels;
    private static string ResolveVanillaAddonName(UnitFrameKind kind, UnitFrameConfig cfg) => kind switch
    {
        UnitFrameKind.TargetOfTarget => "",
        UnitFrameKind.FocusTarget => "_FocusTargetInfo",
        UnitFrameKind.Target => cfg.TargetAnchorMode switch
        {
            TargetVanillaAnchorMode.SplitMainTarget => "_TargetInfoMainTarget",
            TargetVanillaAnchorMode.CombinedTargetInfo => "_TargetInfo",
            _ => VanillaHudAnchor.Loaded("_TargetInfoMainTarget") ? "_TargetInfoMainTarget" : "_TargetInfo",
        },
        _ => "_ParameterWidget",
    };

    private static readonly string[] NamePosLabels = ["悬浮于血条正上方", "内置于血条左侧"];
    private static readonly string[] LayerLabels = ["游戏界面后方", "游戏界面上方"];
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
    private static float _newTickInput = 10f;
    public static void Draw(UnitFrameKind _kind, UnitFrameConfig _cfg, UnitFrameConfig? _peerCfg, Action saveConfig)
    {

        bool changed = false;

        if (ImGui.BeginTabBar($"UnitFrameTabs_{_kind}"))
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

        if (changed) { ConfigSanitizer.Bump(); saveConfig(); }
    


        bool DrawLayoutTab()
    {
        bool c = false;

        if (_kind != UnitFrameKind.TargetOfTarget)
        {
            bool hideVanilla = _cfg.HideVanillaHud;
            if (ImGui.Checkbox("隐藏原版框体", ref hideVanilla)) { _cfg.HideVanillaHud = hideVanilla; c = true; }
        }

        bool showOoc = _cfg.ShowOutOfCombat;
        if (ImGui.Checkbox("脱战时依然显示", ref showOoc)) { _cfg.ShowOutOfCombat = showOoc; c = true; }

        if (_kind == UnitFrameKind.TargetOfTarget)
        {
            bool hideSelf = _cfg.HideWhenTargetIsSelf;
            if (ImGui.Checkbox("目标的目标是自己时隐藏", ref hideSelf)) { _cfg.HideWhenTargetIsSelf = hideSelf; c = true; }
        }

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
        if (_kind != UnitFrameKind.TargetOfTarget)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("对齐到原版位置"))
            {
                if (VanillaHudAnchor.TryReadVanillaNormalizedPosition(ResolveVanillaAddonName(_kind, _cfg), useCenter: true, out float nx, out float ny))
                {
                    _cfg.NormX = nx;
                    _cfg.NormY = ny;
                    _cfg.AnchorToVanillaHud = false;
                    _cfg.HasNormalizedPosition = true;
                    c = true;
                }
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
            else if (_kind == UnitFrameKind.TargetOfTarget && ImGui.SmallButton("与目标血条同步排版"))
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

        if (_kind == UnitFrameKind.TargetOfTarget && _peerCfg != null)
        {
            bool anchorTgt = _cfg.AnchorToTargetFrame;
            if (ImGui.Checkbox("跟随目标血条自动停靠", ref anchorTgt))
            {
                if (!anchorTgt && _cfg.AnchorToTargetFrame)
                {
                    // Convert current docked center into free NormX/NormY to prevent visual jump
                    VanillaHudAnchor.Vp(out float vw, out float vh);
                    float uiSc = VanillaHudAnchor.UiScale();
                    float scSelf = Math.Clamp((_cfg.FollowVanillaHudScale ? uiSc : 1f) * Fmt.Clamp(_cfg.Scale, .4f, 3f, 1f), .4f, 3f);
                    float scTgt = Math.Clamp((_peerCfg.FollowVanillaHudScale ? uiSc : 1f) * Fmt.Clamp(_peerCfg.Scale, .4f, 3f, 1f), .4f, 3f);
                    float pW = MathF.Max(90f, _peerCfg.Width * scTgt), pH = MathF.Max(14f, _peerCfg.Height * scTgt);
                    float sW = MathF.Max(90f, _cfg.Width * scSelf), sH = MathF.Max(14f, _cfg.Height * scSelf);
                    float pX = _peerCfg.NormX * vw - pW * .5f, pY = _peerCfg.NormY * vh - pH * .5f;
                    float gap = _cfg.TotGap * scSelf;
                    var (bx, by) = _cfg.TotAnchor switch
                    {
                        SubBarAnchor.BottomLeft => (pX, pY + pH + gap), SubBarAnchor.TopRight => (pX + pW - sW, pY - sH - gap), SubBarAnchor.TopLeft => (pX, pY - sH - gap), SubBarAnchor.OutsideRight => (pX + pW + gap, pY + (pH - sH) * .5f), SubBarAnchor.OutsideLeft => (pX - sW - gap, pY + (pH - sH) * .5f), _ => (pX + pW - sW, pY + pH + gap)
                    };
                    _cfg.NormX = Fmt.Clamp((bx + _cfg.TotOffsetX * scSelf + sW * .5f) / MathF.Max(1f, vw), .01f, .99f, .68f);
                    _cfg.NormY = Fmt.Clamp((by + _cfg.TotOffsetY * scSelf + sH * .5f) / MathF.Max(1f, vh), .01f, .99f, .725f);
                    _cfg.HasNormalizedPosition = true;
                }
                _cfg.AnchorToTargetFrame = anchorTgt;
                c = true;
            }
            if (_cfg.AnchorToTargetFrame)
            {
                int tAnc = (int)_cfg.TotAnchor;
                ImGui.SetNextItemWidth(200f);
                if (ImGui.Combo("停靠方位", ref tAnc, Fmt.SubBarAnchorLabels, Fmt.SubBarAnchorLabels.Length)) { _cfg.TotAnchor = (SubBarAnchor)tAnc; c = true; }
                float tGap = _cfg.TotGap;
                ImGui.SetNextItemWidth(190f);
                if (UiWidgets.SliderFloat("与目标间距 (px)", ref tGap, 0f, 36f, "%.0f px")) { _cfg.TotGap = tGap; c = true; }
                c |= SettingsUiKit.DrawOffsetXY("tot_anc", "相对目标", ref _cfg.TotOffsetX, ref _cfg.TotOffsetY, -400f, 400f);
                ImGui.TextDisabled("在 /felvui edit 编辑模式中拖动将自动微调相对偏移。");
            }
            else
            {
                float pxPct = _cfg.NormX * 100f, pyPct = _cfg.NormY * 100f;
                ImGui.SetNextItemWidth(220f);
                if (UiWidgets.DragFloat("水平位置 (%)", ref pxPct, 0.1f, 1f, 99f, "%.1f%%")) { _cfg.NormX = pxPct / 100f; _cfg.AnchorToVanillaHud = false; _cfg.HasNormalizedPosition = true; c = true; }
                ImGui.SetNextItemWidth(220f);
                if (UiWidgets.DragFloat("垂直位置 (%)", ref pyPct, 0.1f, 1f, 99f, "%.1f%%")) { _cfg.NormY = pyPct / 100f; _cfg.AnchorToVanillaHud = false; _cfg.HasNormalizedPosition = true; c = true; }
                if (ImGui.SmallButton("对齐到目标下方"))
                {
                    _cfg.NormX = _peerCfg.NormX;
                    _cfg.NormY = Fmt.Clamp(_peerCfg.NormY + 0.045f, .01f, .99f, .725f);
                    _cfg.HasNormalizedPosition = true;
                    c = true;
                }
                ImGui.SameLine();
                if (ImGui.SmallButton("对齐到目标右侧"))
                {
                    _cfg.NormX = Fmt.Clamp(_peerCfg.NormX + 0.12f, .01f, .99f, .76f);
                    _cfg.NormY = _peerCfg.NormY;
                    _cfg.HasNormalizedPosition = true;
                    c = true;
                }
            }
        }
        else
        {
            float pxPct = _cfg.NormX * 100f, pyPct = _cfg.NormY * 100f;
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.DragFloat("水平位置 (%)", ref pxPct, 0.1f, 1f, 99f, "%.1f%%")) { _cfg.NormX = pxPct / 100f; _cfg.AnchorToVanillaHud = false; _cfg.HasNormalizedPosition = true; c = true; }
            ImGui.SetNextItemWidth(220f);
            if (UiWidgets.DragFloat("垂直位置 (%)", ref pyPct, 0.1f, 1f, 99f, "%.1f%%")) { _cfg.NormY = pyPct / 100f; _cfg.AnchorToVanillaHud = false; _cfg.HasNormalizedPosition = true; c = true; }
        }

        float w = _cfg.Width, h = _cfg.Height, sc = _cfg.Scale;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("宽度 (px)", ref w, 90f, 520f, "%.0f")) { _cfg.Width = w; c = true; }
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("总高度 (px)", ref h, 14f, 64f, "%.0f")) { _cfg.Height = h; c = true; }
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

        bool DrawAppearanceTab()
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

        bool DrawMechanicsTab()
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
            if (UiWidgets.SliderFloat("资源条高度 (px)", ref rh, 2f, 24f, "%.0f px")) { _cfg.ResourceBarHeight = rh; c = true; }
            float rw = _cfg.ResourceBarWidth;
            ImGui.SetNextItemWidth(200f);
            if (UiWidgets.SliderFloat("资源条宽度 (0=同血条)", ref rw, 0f, 520f, "%.0f px")) { _cfg.ResourceBarWidth = rw; c = true; }
            float rg = _cfg.ResourceBarGap;
            ImGui.SetNextItemWidth(200f);
            if (UiWidgets.SliderFloat("分离间距 (0=贴合内嵌)", ref rg, 0f, 32f, "%.0f px")) { _cfg.ResourceBarGap = rg; c = true; }
            c |= SettingsUiKit.DrawOffsetXY("uf_res", "资源条", ref _cfg.ResourceBarOffsetX, ref _cfg.ResourceBarOffsetY, -240f, 240f);

            bool autoCol = _cfg.AutoCollapseNonMpJobs;
            if (ImGui.Checkbox("非耗蓝战斗职业自动折叠蓝条", ref autoCol)) { _cfg.AutoCollapseNonMpJobs = autoCol; c = true; }

            bool resTxt = _cfg.ShowResourceText;
            if (ImGui.Checkbox("显示资源数值文字", ref resTxt)) { _cfg.ShowResourceText = resTxt; c = true; }
            if (_cfg.ShowResourceText)
            {
                int rf = (int)_cfg.ResourceTextFormat;
                ImGui.SetNextItemWidth(190f);
                if (ImGui.Combo("资源文字格式", ref rf, Fmt.ResourceFormatLabels, Fmt.ResourceFormatLabels.Length)) { _cfg.ResourceTextFormat = (ResourceTextFormat)rf; c = true; }
                int rFont = (int)_cfg.ResourceTextFont;
                ImGui.SetNextItemWidth(200f);
                if (ImGui.Combo("资源文字字体", ref rFont, FontLabels, FontLabels.Length)) { _cfg.ResourceTextFont = (CastFontChoice)rFont; c = true; }
                int rFs = _cfg.ResourceTextFontSize;
                ImGui.SetNextItemWidth(160f);
                if (UiWidgets.SliderInt("资源文字字号", ref rFs, 6, 36)) { _cfg.ResourceTextFontSize = rFs; c = true; }
                Vector4 rtc = _cfg.ResourceTextColor;
                if (ImGui.ColorEdit4("资源文字颜色", ref rtc, ImGuiColorEditFlags.AlphaBar)) { _cfg.ResourceTextColor = rtc; c = true; }
                Vector4 rtoc = _cfg.ResourceTextOutlineColor;
                if (ImGui.ColorEdit4("资源文字描边色", ref rtoc, ImGuiColorEditFlags.AlphaBar)) { _cfg.ResourceTextOutlineColor = rtoc; c = true; }
                c |= SettingsUiKit.DrawTextFreedomBlock("uf_rest", "资源文字锚点 / 对齐 / 偏移", ref _cfg.ResourceTextAnchor, ref _cfg.ResourceTextAlign, ref _cfg.ResourceTextEffect, ref _cfg.ResourceTextOffsetX, ref _cfg.ResourceTextOffsetY);
            }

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

        bool DrawTypographyTab()
    {
        bool c = false;

        int np = (int)_cfg.NamePosition;
        ImGui.SetNextItemWidth(240f);
        if (ImGui.Combo("名称默认位置", ref np, NamePosLabels, NamePosLabels.Length)) { _cfg.NamePosition = (UnitNamePosition)np; c = true; }
        float pad = _cfg.TextPaddingX;
        ImGui.SetNextItemWidth(190f);
        if (UiWidgets.SliderFloat("条内文字左右边距 (px)", ref pad, 0f, 32f, "%.0f")) { _cfg.TextPaddingX = pad; c = true; }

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
            if (_cfg.ShowEnemyIcon)
            {
                float eSz = _cfg.EnemyIconSize;
                ImGui.SetNextItemWidth(180f);
                if (UiWidgets.SliderFloat("标志大小 (0=自动)", ref eSz, 0f, 36f, "%.0f px")) { _cfg.EnemyIconSize = eSz; c = true; }
                float eGap = _cfg.EnemyIconGap;
                ImGui.SetNextItemWidth(180f);
                if (UiWidgets.SliderFloat("标志间距 (px)", ref eGap, 0f, 16f, "%.0f px")) { _cfg.EnemyIconGap = eGap; c = true; }
                c |= SettingsUiKit.DrawOffsetXY("uf_eic", "标志", ref _cfg.EnemyIconOffsetX, ref _cfg.EnemyIconOffsetY, -120f, 120f);
            }
        }

        if (_cfg.ShowName)
        {
            int nf = (int)_cfg.NameFont;
            ImGui.SetNextItemWidth(210f);
            if (ImGui.Combo("名称字体", ref nf, FontLabels, FontLabels.Length)) { _cfg.NameFont = (CastFontChoice)nf; c = true; }
            int nfs = _cfg.NameFontSize;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderInt("名称字号", ref nfs, 6, 48)) { _cfg.NameFontSize = nfs; c = true; }
            int mnc = _cfg.MaxNameChars;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderInt("最大字符数 (0=不限)", ref mnc, 0, 40)) { _cfg.MaxNameChars = mnc; c = true; }
            Vector4 nc = _cfg.NameColor;
            if (ImGui.ColorEdit4("名称颜色", ref nc)) { _cfg.NameColor = nc; c = true; }
            Vector4 noc = _cfg.NameOutlineColor;
            if (ImGui.ColorEdit4("名称描边色", ref noc)) { _cfg.NameOutlineColor = noc; c = true; }
            c |= SettingsUiKit.DrawTextFreedomBlock("uf_nm", "名称锚点 / 对齐 / 偏移", ref _cfg.NameAnchor, ref _cfg.NameAlign, ref _cfg.NameEffect, ref _cfg.NameOffsetX, ref _cfg.NameOffsetY, -240f, 240f, -120f, 120f, true);
        }

        ImGui.Separator();
        ImGui.TextUnformatted("血量文字");
        bool showHp = _cfg.ShowHpText;
        if (ImGui.Checkbox("显示血量文字", ref showHp)) { _cfg.ShowHpText = showHp; c = true; }
        if (_cfg.ShowHpText)
        {
            int hf = (int)_cfg.HpTextFormat;
            ImGui.SetNextItemWidth(240f);
            if (ImGui.Combo("血量格式", ref hf, HpFormatLabels, HpFormatLabels.Length)) { _cfg.HpTextFormat = (UnitHpTextFormat)hf; c = true; }

            int dec = _cfg.PercentDecimals;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderInt("百分比小数位数", ref dec, 0, 2)) { _cfg.PercentDecimals = dec; c = true; }

            int hFont = (int)_cfg.HpFont;
            ImGui.SetNextItemWidth(210f);
            if (ImGui.Combo("血量字体", ref hFont, FontLabels, FontLabels.Length)) { _cfg.HpFont = (CastFontChoice)hFont; c = true; }
            int hfs = _cfg.HpFontSize;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderInt("血量字号", ref hfs, 6, 48)) { _cfg.HpFontSize = hfs; c = true; }
            Vector4 hc = _cfg.HpColor;
            if (ImGui.ColorEdit4("血量颜色", ref hc)) { _cfg.HpColor = hc; c = true; }
            Vector4 hoc = _cfg.HpOutlineColor;
            if (ImGui.ColorEdit4("血量描边色", ref hoc)) { _cfg.HpOutlineColor = hoc; c = true; }
            c |= SettingsUiKit.DrawTextFreedomBlock("uf_hp", "血量锚点 / 对齐 / 偏移", ref _cfg.HpAnchor, ref _cfg.HpAlign, ref _cfg.HpEffect, ref _cfg.HpOffsetX, ref _cfg.HpOffsetY, -240f, 240f, -120f, 120f, true);
        }

        return c;
    }

        bool DrawExtrasTab()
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
        ImGui.TextUnformatted("距离与无敌文字指示");
        bool showDist = _cfg.ShowDistance;
        if (ImGui.Checkbox("显示目标距离 (y)", ref showDist)) { _cfg.ShowDistance = showDist; c = true; }
        bool showInvTxt = _cfg.ShowInvulnText;
        if (ImGui.Checkbox("显示无敌 / 死而不僵文字", ref showInvTxt)) { _cfg.ShowInvulnText = showInvTxt; c = true; }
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
        if (_cfg.ShowDistance || _cfg.ShowInvulnText)
        {
            int mFont = (int)_cfg.MetaFont;
            ImGui.SetNextItemWidth(200f);
            if (ImGui.Combo("提示文字字体", ref mFont, FontLabels, FontLabels.Length)) { _cfg.MetaFont = (CastFontChoice)mFont; c = true; }
            int mFs = _cfg.MetaFontSize;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderInt("提示文字字号", ref mFs, 6, 36)) { _cfg.MetaFontSize = mFs; c = true; }
            Vector4 mOut = _cfg.MetaOutlineColor;
            if (ImGui.ColorEdit4("提示文字描边色", ref mOut, ImGuiColorEditFlags.AlphaBar)) { _cfg.MetaOutlineColor = mOut; c = true; }
            c |= SettingsUiKit.DrawTextFreedomBlock("uf_meta", "距离/无敌文字锚点与偏移", ref _cfg.MetaAnchor, ref _cfg.MetaAlign, ref _cfg.MetaEffect, ref _cfg.MetaOffsetX, ref _cfg.MetaOffsetY);
        }

        if (_kind == UnitFrameKind.Target)
        {
            ImGui.Separator();
            ImGui.TextUnformatted("目标的目标 (旧版内嵌迷你条)");
            ImGui.TextDisabled("提示：已升级为左侧「单位血条 → 目标的目标」独立完整框体；如无特殊需要请使用独立框体，避免重复显示。");
            bool showTot = _cfg.ShowTargetOfTarget;
            if (ImGui.Checkbox("显示旧版内嵌 ToT 迷你血条", ref showTot)) { _cfg.ShowTargetOfTarget = showTot; c = true; }
            if (_cfg.ShowTargetOfTarget)
            {
                int tAnc = (int)_cfg.TotAnchor;
                ImGui.SetNextItemWidth(200f);
                if (ImGui.Combo("ToT 停靠位置", ref tAnc, Fmt.SubBarAnchorLabels, Fmt.SubBarAnchorLabels.Length)) { _cfg.TotAnchor = (SubBarAnchor)tAnc; c = true; }
                float tw = _cfg.TotWidth, th = _cfg.TotHeight, tGap = _cfg.TotGap;
                ImGui.SetNextItemWidth(180f);
                if (UiWidgets.SliderFloat("ToT 宽度", ref tw, 56f, 240f, "%.0f px")) { _cfg.TotWidth = tw; c = true; }
                ImGui.SetNextItemWidth(180f);
                if (UiWidgets.SliderFloat("ToT 高度", ref th, 10f, 36f, "%.0f px")) { _cfg.TotHeight = th; c = true; }
                ImGui.SetNextItemWidth(180f);
                if (UiWidgets.SliderFloat("ToT 间距", ref tGap, 0f, 24f, "%.0f px")) { _cfg.TotGap = tGap; c = true; }
                c |= SettingsUiKit.DrawOffsetXY("uf_tot", "ToT 条体", ref _cfg.TotOffsetX, ref _cfg.TotOffsetY, -240f, 240f);
                if (ImGui.TreeNodeEx("ToT 文字排版", ImGuiTreeNodeFlags.None))
                {
                    bool totPct = _cfg.TotShowHpPercent;
                    if (ImGui.Checkbox("附加血量百分比", ref totPct)) { _cfg.TotShowHpPercent = totPct; c = true; }
                    int tf = (int)_cfg.TotFont;
                    ImGui.SetNextItemWidth(200f);
                    if (ImGui.Combo("ToT 字体", ref tf, FontLabels, FontLabels.Length)) { _cfg.TotFont = (CastFontChoice)tf; c = true; }
                    int tfs = _cfg.TotFontSize;
                    ImGui.SetNextItemWidth(160f);
                    if (UiWidgets.SliderInt("ToT 字号", ref tfs, 6, 32)) { _cfg.TotFontSize = tfs; c = true; }
                    int tal = (int)_cfg.TotTextAlign;
                    ImGui.SetNextItemWidth(160f);
                    if (ImGui.Combo("ToT 对齐", ref tal, Fmt.TextAlignLabels, Fmt.TextAlignLabels.Length)) { _cfg.TotTextAlign = (TextAlignMode)tal; c = true; }
                    int tfx = (int)_cfg.TotTextEffect;
                    ImGui.SetNextItemWidth(160f);
                    if (ImGui.Combo("ToT 文字特效", ref tfx, Fmt.TextEffectLabels, Fmt.TextEffectLabels.Length)) { _cfg.TotTextEffect = (TextEffectStyle)tfx; c = true; }
                    Vector4 ttc = _cfg.TotTextColor;
                    if (ImGui.ColorEdit4("ToT 文字颜色", ref ttc, ImGuiColorEditFlags.AlphaBar)) { _cfg.TotTextColor = ttc; c = true; }
                    Vector4 ttoc = _cfg.TotTextOutlineColor;
                    if (ImGui.ColorEdit4("ToT 文字描边色", ref ttoc, ImGuiColorEditFlags.AlphaBar)) { _cfg.TotTextOutlineColor = ttoc; c = true; }
                    c |= SettingsUiKit.DrawOffsetXY("uf_tott", "ToT 文字", ref _cfg.TotTextOffsetX, ref _cfg.TotTextOffsetY, -120f, 120f);
                    ImGui.TreePop();
                }
            }
        }

        if (_kind is UnitFrameKind.Target or UnitFrameKind.TargetOfTarget)
        {
            ImGui.Separator();
            ImGui.TextUnformatted("高难转场 / 斩杀刻度线");
            bool showTicks = _cfg.ShowThresholdTicks;
            if (ImGui.Checkbox("启用血量百分比刻度线 (最多 5 条)", ref showTicks)) { _cfg.ShowThresholdTicks = showTicks; c = true; }
            if (_cfg.ShowThresholdTicks)
            {
                float tkW = _cfg.ThresholdTickWidth;
                ImGui.SetNextItemWidth(180f);
                if (UiWidgets.SliderFloat("刻度线粗细 (px)", ref tkW, 1f, 6f, "%.0f")) { _cfg.ThresholdTickWidth = tkW; c = true; }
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

        if (_kind is UnitFrameKind.FocusTarget or UnitFrameKind.TargetOfTarget)
        {
            ImGui.Separator();
            ImGui.TextUnformatted(_kind == UnitFrameKind.TargetOfTarget ? "目标的目标迷你咏唱条" : "焦点目标迷你咏唱条");
            bool showCast = _cfg.ShowEmbeddedCastBar;
            if (ImGui.Checkbox("在血条下方嵌入迷你咏唱条", ref showCast)) { _cfg.ShowEmbeddedCastBar = showCast; c = true; }
            if (_cfg.ShowEmbeddedCastBar)
            {
                float cw = _cfg.EmbeddedCastBarWidth, ch = _cfg.EmbeddedCastBarHeight, cg = _cfg.EmbeddedCastBarGap;
                ImGui.SetNextItemWidth(200f);
                if (UiWidgets.SliderFloat("咏唱条宽度 (0=同血条)", ref cw, 0f, 520f, "%.0f px")) { _cfg.EmbeddedCastBarWidth = cw; c = true; }
                ImGui.SetNextItemWidth(200f);
                if (UiWidgets.SliderFloat("迷你咏唱条高度", ref ch, 5f, 28f, "%.0f px")) { _cfg.EmbeddedCastBarHeight = ch; c = true; }
                ImGui.SetNextItemWidth(200f);
                if (UiWidgets.SliderFloat("与血条间距", ref cg, 0f, 24f, "%.0f px")) { _cfg.EmbeddedCastBarGap = cg; c = true; }
                bool eIcon = _cfg.EmbeddedCastShowIcon;
                if (ImGui.Checkbox("显示技能图标", ref eIcon)) { _cfg.EmbeddedCastShowIcon = eIcon; c = true; }
                bool eTime = _cfg.EmbeddedCastShowTime;
                if (ImGui.Checkbox("显示剩余时间", ref eTime)) { _cfg.EmbeddedCastShowTime = eTime; c = true; }
                int eFs = _cfg.EmbeddedCastFontSize;
                ImGui.SetNextItemWidth(160f);
                if (UiWidgets.SliderInt("咏唱字号", ref eFs, 6, 32)) { _cfg.EmbeddedCastFontSize = eFs; c = true; }
                Vector4 cc = _cfg.EmbeddedCastBarColor;
                if (ImGui.ColorEdit4("普通读条色", ref cc)) { _cfg.EmbeddedCastBarColor = cc; c = true; }
                Vector4 cic = _cfg.EmbeddedCastInterruptibleColor;
                if (ImGui.ColorEdit4("可打断读条色", ref cic)) { _cfg.EmbeddedCastInterruptibleColor = cic; c = true; }
                c |= SettingsUiKit.DrawMiniCastFreedomBlock("uf_emb", ref _cfg.EmbeddedCastBarOffsetX, ref _cfg.EmbeddedCastBarOffsetY, ref _cfg.EmbeddedCastFont, ref _cfg.EmbeddedCastTimeFont, ref _cfg.EmbeddedCastTextColor, ref _cfg.EmbeddedCastTimeColor, ref _cfg.EmbeddedCastOutlineColor, ref _cfg.EmbeddedCastTextEffect, ref _cfg.EmbeddedCastNameOffsetX, ref _cfg.EmbeddedCastNameOffsetY, ref _cfg.EmbeddedCastTimeOffsetX, ref _cfg.EmbeddedCastTimeOffsetY, ref _cfg.EmbeddedCastTextPaddingX, ref _cfg.EmbeddedCastIconCrop, ref _cfg.EmbeddedCastIconGap, ref _cfg.EmbeddedCastIconOnRight, _cfg.EmbeddedCastShowTime);
            }
        }

        return c;
    }

    }
}
internal static class PartyListSettingsUi
{
    private static readonly string[] FontLabels = PlayerCastBarConfig.FontChoiceLabels;

    private static readonly string[] DirectionLabels = ["纵向向下", "纵向向上", "横向网格"];
    private static readonly string[] LayerLabels = ["游戏界面后方", "游戏界面上方"];
    private static readonly string[] MpModeLabels = ["仅耗蓝职业", "全员显示", "全部隐藏"];
    private static readonly string[] StatusPosLabels = ["血条右侧", "血条左侧", "血条内右下角"];
    private static readonly string[] StatusIconStyleLabels = ["原生盾形比例", "等比方框"];
    private static readonly string[] StatusTimerPosLabels = ["图标内底部", "图标正中", "图标下方", "图标内顶部"];
    private static readonly string[] StatusStackPosLabels = ["右上角", "左上角", "右下角", "左下角"];
    private static readonly string[] StatusFilterLabels = ["智能全部", "负面与关键增益", "仅可驱散与极危"];
    private static readonly string[] CastStyleLabels = ["覆盖蓝条位", "右侧独立条", "左侧独立条", "底条与名字切换"];
    private static readonly string[] CastFilterLabels = ["全部读条", "治疗 / 护盾 / 复活 / 极限技", "仅复活与极限技"];
    private static readonly string[] HpTextModeLabels = ["缩写与护盾", "百分比与护盾", "缺口与满血", "隐藏"];
    private const string VanillaPartyListAddonName = "_PartyList";
    public static void Draw(PartyListConfig _cfg, Action saveConfig)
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

        if (changed) { ConfigSanitizer.Bump(); saveConfig(); }
    


        bool DrawLayoutTab()
    {
        bool c = false;

        bool hideVanilla = _cfg.HideVanillaPartyList;
        if (ImGui.Checkbox("隐藏原版小队列表", ref hideVanilla)) { _cfg.HideVanillaPartyList = hideVanilla; c = true; }
        ImGui.SameLine();
        bool showSolo = _cfg.ShowSolo;
        if (ImGui.Checkbox("单人时显示", ref showSolo)) { _cfg.ShowSolo = showSolo; c = true; }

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
            if (UiWidgets.SliderInt("每行列数", ref cols, 1, 8)) { _cfg.GridColumns = cols; c = true; }
        }

        float rw = _cfg.RowWidth, rh = _cfg.RowHeight, rs = _cfg.RowSpacing, cs = _cfg.ColumnSpacing, sc = _cfg.Scale;
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderFloat("单行宽度 (px)", ref rw, 100f, 320f, "%.0f")) { _cfg.RowWidth = rw; c = true; }
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderFloat("单行高度 (px)", ref rh, 20f, 52f, "%.0f")) { _cfg.RowHeight = rh; c = true; }
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderFloat("行间距 (px)", ref rs, 0f, 16f, "%.0f")) { _cfg.RowSpacing = rs; c = true; }
        if (_cfg.LayoutDirection == PartyLayoutDirection.GridHorizontal)
        {
            ImGui.SetNextItemWidth(200f);
            if (UiWidgets.SliderFloat("列间距 (px)", ref cs, 0f, 20f, "%.0f")) { _cfg.ColumnSpacing = cs; c = true; }
        }
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderFloat("额外缩放倍率", ref sc, 0.60f, 2.00f, "%.2f")) { _cfg.Scale = sc; c = true; }

        ImGui.Separator();
        ImGui.TextUnformatted("定位锚点");

        bool fs = _cfg.FollowVanillaHudScale;
        if (ImGui.Checkbox("跟随游戏界面缩放", ref fs)) { _cfg.FollowVanillaHudScale = fs; c = true; }
        ImGui.SameLine();
        if (ImGui.SmallButton("对齐到原版位置"))
        {
            if (VanillaHudAnchor.TryReadVanillaNormalizedPosition(VanillaPartyListAddonName, useCenter: false, out float nx, out float ny))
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

        int layer = (int)_cfg.OverlayLayer;
        ImGui.SetNextItemWidth(250f);
        if (ImGui.Combo("渲染层级", ref layer, LayerLabels, LayerLabels.Length))
        {
            _cfg.OverlayLayer = (CastOverlayLayerOption)layer;
            c = true;
        }

        return c;
    }

        bool DrawAppearanceTab()
    {
        bool c = false;

        int tex = (int)_cfg.BarTexture;
        ImGui.SetNextItemWidth(250f);
        if (ImGui.Combo("血条材质", ref tex, UiTextureLibrary.StyleLabels, UiTextureLibrary.StyleLabels.Length)) { _cfg.BarTexture = (BarTextureStyle)tex; c = true; }

        float border = _cfg.BorderThickness;
        ImGui.SetNextItemWidth(200f);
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
        if (UiWidgets.SliderFloat("跨区/离线透明度", ref oza, 0.25f, 1.0f, "%.2f")) { _cfg.OutOfZoneAlpha = oza; c = true; }

        ImGui.Separator();
        bool sel = _cfg.ShowSelectedIndicator;
        if (ImGui.Checkbox("显示当前选中目标指示器", ref sel)) { _cfg.ShowSelectedIndicator = sel; c = true; }
        if (_cfg.ShowSelectedIndicator)
        {
            int slp = (int)_cfg.SelectedIndicatorPlacement;
            ImGui.SetNextItemWidth(190f);
            if (ImGui.Combo("选中样式", ref slp, Fmt.SelectedPlacementLabels, Fmt.SelectedPlacementLabels.Length)) { _cfg.SelectedIndicatorPlacement = (SelectedIndicatorPlacement)slp; c = true; }
            if (_cfg.SelectedIndicatorPlacement != SelectedIndicatorPlacement.FullBorder)
            {
                float slw = _cfg.SelectedIndicatorWidth;
                ImGui.SetNextItemWidth(170f);
                if (UiWidgets.SliderFloat("指示条宽度 (px)", ref slw, 1f, 8f, "%.0f")) { _cfg.SelectedIndicatorWidth = slw; c = true; }
            }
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
            if (UiWidgets.SliderFloat("蓝条高度", ref mh, 2f, 8f, "%.0f px")) { _cfg.MpBarHeight = mh; c = true; }
            Vector4 mc = _cfg.MpColor;
            if (ImGui.ColorEdit4("蓝条颜色", ref mc)) { _cfg.MpColor = mc; c = true; }
        }

        return c;
    }

        bool DrawMechanicsTab()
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

        if (_cfg.ShowJobIcon || _cfg.ShowEnmityRank || _cfg.ShowEnmityBar)
        {
            float jsw = _cfg.JobSlotWidth;
            ImGui.SetNextItemWidth(190f);
            if (UiWidgets.SliderFloat("左侧槽宽度 (0=自动)", ref jsw, 0f, 60f, "%.0f px")) { _cfg.JobSlotWidth = jsw; c = true; }
        }

        if (_cfg.ShowJobIcon)
        {
            int jiStyleIdx = (int)_cfg.JobIconStyle;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.Combo("职业图标样式", ref jiStyleIdx, JobPalette.JobIconStyleLabels, JobPalette.JobIconStyleLabels.Length))
            {
                _cfg.JobIconStyle = (JobIconStyle)jiStyleIdx;
                c = true;
            }
            float jis = _cfg.JobIconSize;
            ImGui.SetNextItemWidth(190f);
            if (UiWidgets.SliderFloat("职业图标大小 (0=自动)", ref jis, 0f, 48f, "%.0f px")) { _cfg.JobIconSize = jis; c = true; }
            float jCrop = _cfg.JobIconCrop * 100f;
            ImGui.SetNextItemWidth(190f);
            if (UiWidgets.SliderFloat("职业图标裁切 (%)", ref jCrop, 0f, 25f, "%.1f%%")) { _cfg.JobIconCrop = jCrop * 0.01f; c = true; }
            c |= SettingsUiKit.DrawOffsetXY("pl_jic", "职业图标", ref _cfg.JobIconOffsetX, ref _cfg.JobIconOffsetY, -40f, 40f);
        }

        if (_cfg.ShowEnmityRank || _cfg.ShowEnmityBar)
        {
            Vector4 e1 = _cfg.EnmityTopColor;
            if (ImGui.ColorEdit4("一仇 (A) 颜色", ref e1)) { _cfg.EnmityTopColor = e1; c = true; }
            Vector4 e2 = _cfg.EnmitySecondColor;
            if (ImGui.ColorEdit4("二仇 (2) 颜色", ref e2)) { _cfg.EnmitySecondColor = e2; c = true; }
            Vector4 eo = _cfg.EnmityOtherColor;
            if (ImGui.ColorEdit4("其他仇恨颜色", ref eo)) { _cfg.EnmityOtherColor = eo; c = true; }
        }
        if (_cfg.ShowEnmityRank && ImGui.TreeNodeEx("仇恨顺位角标排版", ImGuiTreeNodeFlags.None))
        {
            int ea = (int)_cfg.EnmityRankAnchor;
            ImGui.SetNextItemWidth(170f);
            if (ImGui.Combo("角标停靠位置", ref ea, Fmt.CornerAnchorLabels, Fmt.CornerAnchorLabels.Length)) { _cfg.EnmityRankAnchor = (CornerAnchor)ea; c = true; }
            int ef = (int)_cfg.EnmityRankFont;
            ImGui.SetNextItemWidth(200f);
            if (ImGui.Combo("角标字体", ref ef, FontLabels, FontLabels.Length)) { _cfg.EnmityRankFont = (CastFontChoice)ef; c = true; }
            int efs = _cfg.EnmityRankFontSize;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderInt("角标字号", ref efs, 6, 28)) { _cfg.EnmityRankFontSize = efs; c = true; }
            Vector4 ebg = _cfg.EnmityRankBgColor;
            if (ImGui.ColorEdit4("角标底色", ref ebg, ImGuiColorEditFlags.AlphaBar)) { _cfg.EnmityRankBgColor = ebg; c = true; }
            c |= SettingsUiKit.DrawOffsetXY("pl_erk", "角标", ref _cfg.EnmityRankOffsetX, ref _cfg.EnmityRankOffsetY, -40f, 40f);
            ImGui.TreePop();
        }
        if (_cfg.ShowEnmityBar)
        {
            float ebh = _cfg.EnmityBarHeight;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("仇恨条高度 (px)", ref ebh, 1f, 10f, "%.0f")) { _cfg.EnmityBarHeight = ebh; c = true; }
        }

        ImGui.Separator();
        ImGui.TextUnformatted("吸收盾与掉血残影");
        bool sh = _cfg.ShowShieldBar;
        if (ImGui.Checkbox("显示吸收盾层", ref sh)) { _cfg.ShowShieldBar = sh; c = true; }
        if (_cfg.ShowShieldBar)
        {
            Vector4 sc = _cfg.ShieldColor;
            if (ImGui.ColorEdit4("护盾颜色", ref sc)) { _cfg.ShieldColor = sc; c = true; }
            Vector4 sec = _cfg.ShieldEdgeColor;
            if (ImGui.ColorEdit4("护盾亮边分割线", ref sec)) { _cfg.ShieldEdgeColor = sec; c = true; }
            bool sp = _cfg.ShowShieldPercentInHpText;
            if (ImGui.Checkbox("血量文字附带 (+XX%)", ref sp)) { _cfg.ShowShieldPercentInHpText = sp; c = true; }
        }

        bool tr = _cfg.ShowDamageTrail;
        if (ImGui.Checkbox("显示受击延迟残影", ref tr)) { _cfg.ShowDamageTrail = tr; c = true; }
        if (_cfg.ShowDamageTrail)
        {
            float ts = _cfg.DamageTrailSpeed;
            ImGui.SetNextItemWidth(200f);
            if (UiWidgets.SliderFloat("残影追赶速度", ref ts, 1f, 12f, "%.1f")) { _cfg.DamageTrailSpeed = ts; c = true; }
            Vector4 tc = _cfg.DamageTrailColor;
            if (ImGui.ColorEdit4("残影颜色", ref tc, ImGuiColorEditFlags.AlphaBar)) { _cfg.DamageTrailColor = tc; c = true; }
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
        if (_cfg.EnableInvulnHighlight)
        {
            Vector4 ic = _cfg.InvulnBorderColor;
            if (ImGui.ColorEdit4("无敌边框色", ref ic)) { _cfg.InvulnBorderColor = ic; c = true; }
            Vector4 wc = _cfg.WalkingDeadBorderColor;
            if (ImGui.ColorEdit4("死而不僵边框色", ref wc)) { _cfg.WalkingDeadBorderColor = wc; c = true; }
        }
        bool low = _cfg.EnableLowHpAlert;
        if (ImGui.Checkbox("低血量红框预警", ref low)) { _cfg.EnableLowHpAlert = low; c = true; }
        if (_cfg.EnableLowHpAlert)
        {
            float lt = _cfg.LowHpThresholdPct;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("低血量阈值 (%)", ref lt, 5f, 60f, "%.0f%%")) { _cfg.LowHpThresholdPct = lt; c = true; }
            Vector4 lc = _cfg.LowHpBorderColor;
            if (ImGui.ColorEdit4("低血量边框色", ref lc)) { _cfg.LowHpBorderColor = lc; c = true; }
        }

        return c;
    }

        bool DrawStatusTab()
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
        if (UiWidgets.SliderInt("最多显示数量", ref max, 1, 6)) { _cfg.MaxStatusIcons = max; c = true; }

        float sz = _cfg.StatusIconSize;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("图标高度 (px)", ref sz, 14f, 30f, "%.0f")) { _cfg.StatusIconSize = sz; c = true; }

        float gap = _cfg.StatusIconGap;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("图标间距 (px)", ref gap, 0f, 8f, "%.0f")) { _cfg.StatusIconGap = gap; c = true; }

        bool tm = _cfg.ShowStatusTimers;
        if (ImGui.Checkbox("显示剩余倒计时", ref tm)) { _cfg.ShowStatusTimers = tm; c = true; }
        ImGui.SameLine();
        bool stk = _cfg.ShowStatusStacks;
        if (ImGui.Checkbox("叠加额外层数角标 (原生图标已自带)", ref stk)) { _cfg.ShowStatusStacks = stk; c = true; }
        ImGui.SameLine();
        bool tt = _cfg.ShowStatusTooltips;
        if (ImGui.Checkbox("悬停显示原生说明 Tooltip", ref tt)) { _cfg.ShowStatusTooltips = tt; c = true; }

        c |= SettingsUiKit.DrawStatusFreedomBlock("pl_st", ref _cfg.StatusOffsetX, ref _cfg.StatusOffsetY, ref _cfg.StatusIconCrop, _cfg.ShowStatusTimers, ref _cfg.StatusTimerFont, ref _cfg.StatusTimerFontSize, ref _cfg.StatusTimerPosition, ref _cfg.StatusTimerOffsetX, ref _cfg.StatusTimerOffsetY, ref _cfg.StatusTimerDecimalThreshold, ref _cfg.StatusTimerColor, ref _cfg.StatusTimerOutlineColor, ref _cfg.StatusTimerEffect, ref _cfg.StatusTimerUseLowWarningColor, ref _cfg.StatusTimerLowWarningThreshold, ref _cfg.StatusTimerLowWarningColor, ref _cfg.ShowStatusStacks, ref _cfg.StatusStackFont, ref _cfg.StatusStackFontSize, ref _cfg.StatusStackPosition, ref _cfg.StatusStackOffsetX, ref _cfg.StatusStackOffsetY, ref _cfg.StatusStackColor, ref _cfg.StatusStackOutlineColor, ref _cfg.StatusStackEffect);

        ImGui.Spacing();
        ImGui.TextDisabled("优先级顺序：可驱散 Debuff (亮青框) > 死而不僵/复活/无敌 (金框) > 有害 Debuff (红框) > 关键减伤/护盾 > 其他 Buff");
        return c;
    }

        bool DrawTypographyTab()
    {
        bool c = false;

        float pad = _cfg.TextPaddingX;
        ImGui.SetNextItemWidth(190f);
        if (UiWidgets.SliderFloat("条内文字左右边距 (px)", ref pad, 0f, 32f, "%.0f")) { _cfg.TextPaddingX = pad; c = true; }
        ImGui.Separator();

        int nf = (int)_cfg.NameFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("队友名字体", ref nf, FontLabels, FontLabels.Length)) { _cfg.NameFont = (CastFontChoice)nf; c = true; }
        int nfs = _cfg.NameFontSize;
        ImGui.SetNextItemWidth(160f);
        if (UiWidgets.SliderInt("名字字号", ref nfs, 6, 36)) { _cfg.NameFontSize = nfs; c = true; }
        int mnc = _cfg.MaxNameChars;
        ImGui.SetNextItemWidth(160f);
        if (UiWidgets.SliderInt("名字最大字符数 (0=不限)", ref mnc, 0, 40)) { _cfg.MaxNameChars = mnc; c = true; }
        Vector4 nc = _cfg.NameColor;
        if (ImGui.ColorEdit4("名字颜色", ref nc, ImGuiColorEditFlags.AlphaBar)) { _cfg.NameColor = nc; c = true; }
        Vector4 noc = _cfg.NameOutlineColor;
        if (ImGui.ColorEdit4("名字描边色", ref noc, ImGuiColorEditFlags.AlphaBar)) { _cfg.NameOutlineColor = noc; c = true; }
        c |= SettingsUiKit.DrawTextFreedomBlock("pl_nm", "名字锚点 / 对齐 / 偏移", ref _cfg.NameAnchor, ref _cfg.NameAlign, ref _cfg.NameEffect, ref _cfg.NameOffsetX, ref _cfg.NameOffsetY, -240f, 240f, -120f, 120f, true);

        ImGui.Separator();
        int hm = (int)_cfg.HpTextMode;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("血量文字模式", ref hm, HpTextModeLabels, HpTextModeLabels.Length)) { _cfg.HpTextMode = (PartyHpTextMode)hm; c = true; }
        int hf = (int)_cfg.HpFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("血量字体", ref hf, FontLabels, FontLabels.Length)) { _cfg.HpFont = (CastFontChoice)hf; c = true; }
        int hfs = _cfg.HpFontSize;
        ImGui.SetNextItemWidth(160f);
        if (UiWidgets.SliderInt("血量字号", ref hfs, 6, 36)) { _cfg.HpFontSize = hfs; c = true; }
        Vector4 hc = _cfg.HpColor;
        if (ImGui.ColorEdit4("血量颜色", ref hc, ImGuiColorEditFlags.AlphaBar)) { _cfg.HpColor = hc; c = true; }
        Vector4 hoc = _cfg.HpOutlineColor;
        if (ImGui.ColorEdit4("血量描边色", ref hoc, ImGuiColorEditFlags.AlphaBar)) { _cfg.HpOutlineColor = hoc; c = true; }
        c |= SettingsUiKit.DrawTextFreedomBlock("pl_hp", "血量锚点 / 对齐 / 偏移", ref _cfg.HpAnchor, ref _cfg.HpAlign, ref _cfg.HpEffect, ref _cfg.HpOffsetX, ref _cfg.HpOffsetY, -240f, 240f, -120f, 120f, true);

        ImGui.Separator();
        ImGui.TextUnformatted("原生鼠标交互");
        bool inter = _cfg.EnableInteraction;
        if (ImGui.Checkbox("左键点击选中队员", ref inter)) { _cfg.EnableInteraction = inter; c = true; }
        bool menu = _cfg.EnableNativeContextMenu;
        if (ImGui.Checkbox("右键打开原生菜单", ref menu)) { _cfg.EnableNativeContextMenu = menu; c = true; }
        bool mo = _cfg.EnableMouseOverTarget;
        if (ImGui.Checkbox("悬停支持 <mo> 宏", ref mo)) { _cfg.EnableMouseOverTarget = mo; c = true; }

        return c;
    }

        bool DrawCastBarTab()
    {
        bool c = false;

        bool show = _cfg.ShowCastBar;
        if (ImGui.Checkbox("启用小队列表队友咏唱条", ref show)) { _cfg.ShowCastBar = show; c = true; }
        ImGui.TextDisabled("覆盖蓝条位时，读条期间自动替换底槽显示。");

        int st = (int)_cfg.CastBarStyle;
        ImGui.SetNextItemWidth(250f);
        if (ImGui.Combo("显示样式", ref st, CastStyleLabels, CastStyleLabels.Length)) { _cfg.CastBarStyle = (PartyCastBarStyle)st; c = true; }

        int flt = (int)_cfg.CastBarFilter;
        ImGui.SetNextItemWidth(250f);
        if (ImGui.Combo("读条过滤", ref flt, CastFilterLabels, CastFilterLabels.Length)) { _cfg.CastBarFilter = (PartyCastBarFilterMode)flt; c = true; }

        bool skipSelf = _cfg.CastBarSkipSelf;
        if (ImGui.Checkbox("跳过本人", ref skipSelf)) { _cfg.CastBarSkipSelf = skipSelf; c = true; }
        bool raiseTgt = _cfg.CastBarShowRaiseTarget;
        if (ImGui.Checkbox("复活技能标注目标名", ref raiseTgt)) { _cfg.CastBarShowRaiseTarget = raiseTgt; c = true; }
        bool showIcon = _cfg.CastBarShowIcon;
        if (ImGui.Checkbox("显示技能图标", ref showIcon)) { _cfg.CastBarShowIcon = showIcon; c = true; }
        bool showTime = _cfg.CastBarShowTime;
        if (ImGui.Checkbox("显示剩余时间", ref showTime)) { _cfg.CastBarShowTime = showTime; c = true; }

        ImGui.Separator();
        float ch = _cfg.CastBarHeight;
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderFloat("咏唱条高度", ref ch, 6f, 18f, "%.0f")) { _cfg.CastBarHeight = ch; c = true; }
        int cfs = _cfg.CastBarFontSize;
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderInt("咏唱字号", ref cfs, 6, 28)) { _cfg.CastBarFontSize = cfs; c = true; }

        if (_cfg.CastBarStyle is PartyCastBarStyle.OutsideLeft or PartyCastBarStyle.OutsideRight)
        {
            float cw = _cfg.CastBarOutsideWidth;
            ImGui.SetNextItemWidth(200f);
            if (UiWidgets.SliderFloat("外置宽度", ref cw, 60f, 220f, "%.0f")) { _cfg.CastBarOutsideWidth = cw; c = true; }
            float cg = _cfg.CastBarOutsideGap;
            ImGui.SetNextItemWidth(200f);
            if (UiWidgets.SliderFloat("外置间距", ref cg, 0f, 16f, "%.0f")) { _cfg.CastBarOutsideGap = cg; c = true; }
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
        c |= SettingsUiKit.DrawMiniCastFreedomBlock("pl_cast", ref _cfg.CastBarOffsetX, ref _cfg.CastBarOffsetY, ref _cfg.CastBarNameFont, ref _cfg.CastBarTimeFont, ref _cfg.CastBarTextColor, ref _cfg.CastBarTimeColor, ref _cfg.CastBarOutlineColor, ref _cfg.CastBarTextEffect, ref _cfg.CastBarNameOffsetX, ref _cfg.CastBarNameOffsetY, ref _cfg.CastBarTimeOffsetX, ref _cfg.CastBarTimeOffsetY, ref _cfg.CastBarTextPaddingX, ref _cfg.CastBarIconCrop, ref _cfg.CastBarIconGap, ref _cfg.CastBarIconOnRight, _cfg.CastBarShowTime);

        return c;
    }

    }
}
internal static class EnemyListSettingsUi
{
    private static readonly string[] FontLabels = PlayerCastBarConfig.FontChoiceLabels;

    private static readonly string[] DirectionLabels = ["纵向向下", "纵向向上"];
    private static readonly string[] LayerLabels = ["游戏界面后方", "游戏界面上方"];
    private static readonly string[] BarColorModeLabels = ["统一敌对色", "随仇恨染色"];
    private static readonly string[] StatusPosLabels = ["血条右侧", "血条左侧"];
    private static readonly string[] StatusIconStyleLabels = ["原生盾形比例", "等比方框"];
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
    private const string VanillaEnemyListAddonName = "_EnemyList";
    public static void Draw(EnemyListConfig _cfg, VanillaAddonHider _addonHider, Action saveConfig)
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

        if (changed) { ConfigSanitizer.Bump(); saveConfig(); }
    


        bool DrawLayoutTab()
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

        bool DrawAppearanceTab()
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
        if (_cfg.ShowDamageTrail)
        {
            float ts = _cfg.DamageTrailSpeed;
            ImGui.SetNextItemWidth(190f);
            if (UiWidgets.SliderFloat("残影追赶速度", ref ts, 1f, 12f, "%.1f")) { _cfg.DamageTrailSpeed = ts; c = true; }
            Vector4 tc = _cfg.DamageTrailColor;
            if (ImGui.ColorEdit4("残影颜色", ref tc, ImGuiColorEditFlags.AlphaBar)) { _cfg.DamageTrailColor = tc; c = true; }
        }

        ImGui.Separator();
        ImGui.TextUnformatted("仇恨提示与系统 A~G 编号");
        int tsIdx = (int)_cfg.ThreatIndicatorStyle;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("仇恨提示样式", ref tsIdx, ThreatStyleLabels, ThreatStyleLabels.Length))
        {
            _cfg.ThreatIndicatorStyle = (EnemyThreatIndicatorStyle)tsIdx;
            c = true;
        }
        if (_cfg.ThreatIndicatorStyle == EnemyThreatIndicatorStyle.MinimalStrip)
        {
            float tsw = _cfg.ThreatStripWidth;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("仇恨竖条宽度 (px)", ref tsw, 1f, 16f, "%.0f")) { _cfg.ThreatStripWidth = tsw; c = true; }
        }
        else if (_cfg.ThreatIndicatorStyle == EnemyThreatIndicatorStyle.NativeShapeIcon)
        {
            float tsw = _cfg.ThreatSlotWidth;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("仇恨槽宽度 (0=自动)", ref tsw, 0f, 48f, "%.0f")) { _cfg.ThreatSlotWidth = tsw; c = true; }
            float tis = _cfg.ThreatIconSize;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("仇恨图标大小 (0=自动)", ref tis, 0f, 36f, "%.0f")) { _cfg.ThreatIconSize = tis; c = true; }
            c |= SettingsUiKit.DrawOffsetXY("el_tic", "仇恨图标", ref _cfg.ThreatIconOffsetX, ref _cfg.ThreatIconOffsetY, -32f, 32f);
        }
        else if (_cfg.ThreatIndicatorStyle == EnemyThreatIndicatorStyle.PercentBadge)
        {
            float tsw = _cfg.ThreatSlotWidth;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("百分比槽宽 (0=自动)", ref tsw, 0f, 56f, "%.0f")) { _cfg.ThreatSlotWidth = tsw; c = true; }
            int tf = (int)_cfg.ThreatTextFont;
            ImGui.SetNextItemWidth(200f);
            if (ImGui.Combo("百分比字体", ref tf, FontLabels, FontLabels.Length)) { _cfg.ThreatTextFont = (CastFontChoice)tf; c = true; }
            int tfs = _cfg.ThreatTextFontSize;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderInt("百分比字号", ref tfs, 6, 28)) { _cfg.ThreatTextFontSize = tfs; c = true; }
            c |= SettingsUiKit.DrawOffsetXY("el_ttxt", "百分比文字", ref _cfg.ThreatTextOffsetX, ref _cfg.ThreatTextOffsetY, -32f, 32f);
        }

        int lsIdx = (int)_cfg.LetterStyle;
        ImGui.SetNextItemWidth(210f);
        if (ImGui.Combo("系统 A~G 编号", ref lsIdx, LetterStyleLabels, LetterStyleLabels.Length))
        {
            _cfg.LetterStyle = (EnemyLetterStyle)lsIdx;
            c = true;
        }
        if (_cfg.LetterStyle == EnemyLetterStyle.BadgeSlot)
        {
            float lsw = _cfg.LetterSlotWidth;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("编号槽宽度 (0=自动)", ref lsw, 0f, 48f, "%.0f")) { _cfg.LetterSlotWidth = lsw; c = true; }
            int lf = (int)_cfg.LetterFont;
            ImGui.SetNextItemWidth(200f);
            if (ImGui.Combo("编号字体", ref lf, FontLabels, FontLabels.Length)) { _cfg.LetterFont = (CastFontChoice)lf; c = true; }
            int lfs = _cfg.LetterFontSize;
            ImGui.SetNextItemWidth(160f);
            if (UiWidgets.SliderInt("编号字号", ref lfs, 6, 28)) { _cfg.LetterFontSize = lfs; c = true; }
            c |= SettingsUiKit.DrawOffsetXY("el_ltr", "编号文字", ref _cfg.LetterOffsetX, ref _cfg.LetterOffsetY, -32f, 32f);
            if (_cfg.ThreatIndicatorStyle != EnemyThreatIndicatorStyle.LetterBadgeColor)
            {
                Vector4 lbg = _cfg.LetterBadgeBgColor;
                if (ImGui.ColorEdit4("编号槽背景色", ref lbg, ImGuiColorEditFlags.AlphaBar)) { _cfg.LetterBadgeBgColor = lbg; c = true; }
                Vector4 lfg = _cfg.LetterBadgeTextColor;
                if (ImGui.ColorEdit4("编号槽文字色", ref lfg, ImGuiColorEditFlags.AlphaBar)) { _cfg.LetterBadgeTextColor = lfg; c = true; }
            }
        }

        if (ImGui.TreeNodeEx("仇恨分档配色", ImGuiTreeNodeFlags.None))
        {
            Vector4 tTop = _cfg.ThreatTopColor;
            if (ImGui.ColorEdit4("一仇/满仇颜色", ref tTop, ImGuiColorEditFlags.AlphaBar)) { _cfg.ThreatTopColor = tTop; c = true; }
            Vector4 tHi = _cfg.ThreatHighColor;
            if (ImGui.ColorEdit4("高仇恨颜色 (>=75%)", ref tHi, ImGuiColorEditFlags.AlphaBar)) { _cfg.ThreatHighColor = tHi; c = true; }
            Vector4 tMid = _cfg.ThreatMidColor;
            if (ImGui.ColorEdit4("中仇恨颜色 (>=50%)", ref tMid, ImGuiColorEditFlags.AlphaBar)) { _cfg.ThreatMidColor = tMid; c = true; }
            Vector4 tLow = _cfg.ThreatLowColor;
            if (ImGui.ColorEdit4("低仇恨颜色", ref tLow, ImGuiColorEditFlags.AlphaBar)) { _cfg.ThreatLowColor = tLow; c = true; }
            ImGui.TreePop();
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
        if (ImGui.Checkbox("当前目标选中指示器", ref sel)) { _cfg.ShowSelectedIndicator = sel; c = true; }
        if (_cfg.ShowSelectedIndicator)
        {
            int slp = (int)_cfg.SelectedIndicatorPlacement;
            ImGui.SetNextItemWidth(190f);
            if (ImGui.Combo("选中样式", ref slp, Fmt.SelectedPlacementLabels, Fmt.SelectedPlacementLabels.Length)) { _cfg.SelectedIndicatorPlacement = (SelectedIndicatorPlacement)slp; c = true; }
            if (_cfg.SelectedIndicatorPlacement != SelectedIndicatorPlacement.FullBorder)
            {
                float slw = _cfg.SelectedIndicatorWidth;
                ImGui.SetNextItemWidth(170f);
                if (UiWidgets.SliderFloat("指示条宽度 (px)", ref slw, 1f, 8f, "%.0f")) { _cfg.SelectedIndicatorWidth = slw; c = true; }
            }
            Vector4 sc = _cfg.SelectedIndicatorColor;
            if (ImGui.ColorEdit4("选中高亮颜色", ref sc, ImGuiColorEditFlags.AlphaBar)) { _cfg.SelectedIndicatorColor = sc; c = true; }
        }
        bool ft = _cfg.ShowFocusTag;
        if (ImGui.Checkbox("显示焦点标记", ref ft)) { _cfg.ShowFocusTag = ft; c = true; }
        if (_cfg.ShowFocusTag)
        {
            Vector4 fc = _cfg.FocusTagColor;
            if (ImGui.ColorEdit4("焦点目标文字色", ref fc, ImGuiColorEditFlags.AlphaBar)) { _cfg.FocusTagColor = fc; c = true; }
        }

        return c;
    }

        bool DrawCastBarTab()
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
        if (ImGui.Checkbox("显示技能图标", ref showIcon)) { _cfg.ShowCastIcon = showIcon; c = true; }
        bool showTime = _cfg.ShowCastTime;
        if (ImGui.Checkbox("显示剩余时间", ref showTime)) { _cfg.ShowCastTime = showTime; c = true; }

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

        c |= SettingsUiKit.DrawMiniCastFreedomBlock("el_cast", ref _cfg.CastBarOffsetX, ref _cfg.CastBarOffsetY, ref _cfg.CastBarNameFont, ref _cfg.CastBarTimeFont, ref _cfg.CastBarTextColor, ref _cfg.CastBarTimeColor, ref _cfg.CastBarOutlineColor, ref _cfg.CastBarTextEffect, ref _cfg.CastBarNameOffsetX, ref _cfg.CastBarNameOffsetY, ref _cfg.CastBarTimeOffsetX, ref _cfg.CastBarTimeOffsetY, ref _cfg.CastBarTextPaddingX, ref _cfg.CastBarIconCrop, ref _cfg.CastBarIconGap, ref _cfg.CastBarIconOnRight, _cfg.ShowCastTime);

        return c;
    }

        bool DrawStatusTab()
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
        bool stk = _cfg.ShowStatusStacks;
        if (ImGui.Checkbox("叠加额外层数角标 (原生图标已自带)", ref stk)) { _cfg.ShowStatusStacks = stk; c = true; }
        bool tt = _cfg.ShowStatusTooltips;
        if (ImGui.Checkbox("悬停显示原生说明 Tooltip", ref tt)) { _cfg.ShowStatusTooltips = tt; c = true; }

        c |= SettingsUiKit.DrawStatusFreedomBlock("el_st", ref _cfg.StatusOffsetX, ref _cfg.StatusOffsetY, ref _cfg.StatusIconCrop, _cfg.ShowStatusTimers, ref _cfg.StatusTimerFont, ref _cfg.StatusTimerFontSize, ref _cfg.StatusTimerPosition, ref _cfg.StatusTimerOffsetX, ref _cfg.StatusTimerOffsetY, ref _cfg.StatusTimerDecimalThreshold, ref _cfg.StatusTimerColor, ref _cfg.StatusTimerOutlineColor, ref _cfg.StatusTimerEffect, ref _cfg.StatusTimerUseLowWarningColor, ref _cfg.StatusTimerLowWarningThreshold, ref _cfg.StatusTimerLowWarningColor, ref _cfg.ShowStatusStacks, ref _cfg.StatusStackFont, ref _cfg.StatusStackFontSize, ref _cfg.StatusStackPosition, ref _cfg.StatusStackOffsetX, ref _cfg.StatusStackOffsetY, ref _cfg.StatusStackColor, ref _cfg.StatusStackOutlineColor, ref _cfg.StatusStackEffect);

        return c;
    }

        bool DrawTypographyTab()
    {
        bool c = false;

        float pad = _cfg.TextPaddingX;
        ImGui.SetNextItemWidth(190f);
        if (UiWidgets.SliderFloat("条内文字左右边距 (px)", ref pad, 0f, 32f, "%.0f")) { _cfg.TextPaddingX = pad; c = true; }
        ImGui.Separator();

        int nf = (int)_cfg.NameFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("敌人名字体", ref nf, FontLabels, FontLabels.Length)) { _cfg.NameFont = (CastFontChoice)nf; c = true; }
        int nfs = _cfg.NameFontSize;
        ImGui.SetNextItemWidth(160f);
        if (UiWidgets.SliderInt("名字字号", ref nfs, 6, 36)) { _cfg.NameFontSize = nfs; c = true; }
        int mnc = _cfg.MaxNameChars;
        ImGui.SetNextItemWidth(160f);
        if (UiWidgets.SliderInt("名字最大字符数 (0=不限)", ref mnc, 0, 40)) { _cfg.MaxNameChars = mnc; c = true; }
        Vector4 nc = _cfg.NameColor;
        if (ImGui.ColorEdit4("名字颜色", ref nc, ImGuiColorEditFlags.AlphaBar)) { _cfg.NameColor = nc; c = true; }
        Vector4 noc = _cfg.NameOutlineColor;
        if (ImGui.ColorEdit4("名字描边色", ref noc, ImGuiColorEditFlags.AlphaBar)) { _cfg.NameOutlineColor = noc; c = true; }
        c |= SettingsUiKit.DrawTextFreedomBlock("el_nm", "名字锚点 / 对齐 / 偏移", ref _cfg.NameAnchor, ref _cfg.NameAlign, ref _cfg.NameEffect, ref _cfg.NameOffsetX, ref _cfg.NameOffsetY, -240f, 240f, -120f, 120f, true);

        ImGui.Separator();
        int hm = (int)_cfg.HpTextMode;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("血量文字模式", ref hm, HpTextModeLabels, HpTextModeLabels.Length)) { _cfg.HpTextMode = (EnemyHpTextMode)hm; c = true; }
        int hf = (int)_cfg.HpFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("血量字体", ref hf, FontLabels, FontLabels.Length)) { _cfg.HpFont = (CastFontChoice)hf; c = true; }
        int hfs = _cfg.HpFontSize;
        ImGui.SetNextItemWidth(160f);
        if (UiWidgets.SliderInt("血量字号", ref hfs, 6, 36)) { _cfg.HpFontSize = hfs; c = true; }
        Vector4 hc = _cfg.HpColor;
        if (ImGui.ColorEdit4("血量颜色", ref hc, ImGuiColorEditFlags.AlphaBar)) { _cfg.HpColor = hc; c = true; }
        Vector4 hoc = _cfg.HpOutlineColor;
        if (ImGui.ColorEdit4("血量描边色", ref hoc, ImGuiColorEditFlags.AlphaBar)) { _cfg.HpOutlineColor = hoc; c = true; }
        c |= SettingsUiKit.DrawTextFreedomBlock("el_hp", "血量锚点 / 对齐 / 偏移", ref _cfg.HpAnchor, ref _cfg.HpAlign, ref _cfg.HpEffect, ref _cfg.HpOffsetX, ref _cfg.HpOffsetY, -240f, 240f, -120f, 120f, true);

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

    }
}
internal static class NamePlateSettingsUi
{
    private static readonly string[] FontLabels = PlayerCastBarConfig.FontChoiceLabels;
    private static readonly string[] FriendlyNameFormatLabels =
    [
        "玩家原名",
        "中文职业名",
        "英文职业缩写",
        "玩家名 [缩写]",
    ];

    private static readonly string[] ColorModeLabels = ["仇恨智能染色", "统一敌对色"];
    private static readonly string[] LayoutStyleLabels = ["悬浮双端对齐", "居中经典"];
    private static readonly string[] HpTextModeLabels = ["仅百分比", "缩写 | 百分比", "仅缩写血量", "隐藏", "缩写 (百分比)"];
    private static readonly string[] StatusIconStyleLabels = ["原生盾形比例", "等比方框"];
    private static readonly string[] FriendlyStyleLabels =
    [
        "纯名与掉血细条",
        "常驻小血条",
        "纯名显示",
        "仅职业图标",
    ];

    public static void Draw(NamePlateConfig _cfg, Action saveConfig)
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

        if (c) { ConfigSanitizer.Bump(); saveConfig(); }
    


        bool DrawScopeTab()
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
        if (UiWidgets.SliderInt("同屏最大重绘数量", ref maxP, 4, 24)) { _cfg.MaxPlates = maxP; c = true; }
        float maxDist = _cfg.MaxDistance;
        ImGui.SetNextItemWidth(220f);
        if (UiWidgets.SliderFloat("非目标最大显示距离 (米)", ref maxDist, 15f, 100f, "%.0f")) { _cfg.MaxDistance = maxDist; c = true; }
        c |= SettingsUiKit.DrawOffsetXY("np_glob", "全局敌对", ref _cfg.OffsetX, ref _cfg.OffsetY, -120f, 120f);

        return c;
    }

        bool DrawFriendlyTab()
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
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("细条高度 (px)", ref fh, 4f, 16f, "%.0f")) { _cfg.FriendlyHeight = fh; c = true; }

        float fSc = _cfg.FriendlyScale, sSc = _cfg.SelfScale;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("队友缩放倍率", ref fSc, 0.40f, 2.20f, "%.2f")) { _cfg.FriendlyScale = fSc; c = true; }
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("自己缩放倍率", ref sSc, 0.40f, 2.20f, "%.2f")) { _cfg.SelfScale = sSc; c = true; }
        float fTgtMult = _cfg.FriendlyTargetScaleMultiplier;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("选中友方放大倍率", ref fTgtMult, 0.80f, 1.60f, "%.2f")) { _cfg.FriendlyTargetScaleMultiplier = fTgtMult; c = true; }
        c |= SettingsUiKit.DrawOffsetXY("np_frobj", "队友整体", ref _cfg.FriendlyOffsetX, ref _cfg.FriendlyOffsetY, -120f, 120f);

        int fFs = _cfg.FriendlyNameFontSize;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderInt("队友名字号", ref fFs, 6, 36)) { _cfg.FriendlyNameFontSize = fFs; c = true; }
        float fAlpha = _cfg.FriendlyAlpha;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderFloat("透明度", ref fAlpha, 0.30f, 1.00f, "%.2f")) { _cfg.FriendlyAlpha = fAlpha; c = true; }

        if (ImGui.TreeNodeEx("队友名字排版与颜色", ImGuiTreeNodeFlags.None))
        {
            bool useCustomFont = _cfg.FriendlyUseCustomFont;
            if (ImGui.Checkbox("使用独立字体 (不随敌怪名称字体)", ref useCustomFont)) { _cfg.FriendlyUseCustomFont = useCustomFont; c = true; }
            if (_cfg.FriendlyUseCustomFont)
            {
                int fnf = (int)_cfg.FriendlyNameFont;
                ImGui.SetNextItemWidth(200f);
                if (ImGui.Combo("队友字体", ref fnf, FontLabels, FontLabels.Length)) { _cfg.FriendlyNameFont = (CastFontChoice)fnf; c = true; }
            }
            Vector4 fnc = _cfg.FriendlyNameColor;
            if (ImGui.ColorEdit4("默认队友名颜色", ref fnc, ImGuiColorEditFlags.AlphaBar)) { _cfg.FriendlyNameColor = fnc; c = true; }
            Vector4 fnoc = _cfg.FriendlyNameOutlineColor;
            if (ImGui.ColorEdit4("队友名描边色", ref fnoc, ImGuiColorEditFlags.AlphaBar)) { _cfg.FriendlyNameOutlineColor = fnoc; c = true; }
            c |= SettingsUiKit.DrawTextFreedomBlock("np_frnm", "队友名锚点 / 对齐 / 偏移", ref _cfg.FriendlyNameAnchor, ref _cfg.FriendlyNameAlign, ref _cfg.FriendlyNameEffect, ref _cfg.FriendlyNameOffsetX, ref _cfg.FriendlyNameOffsetY, -160f, 160f, -80f, 80f, true);
            ImGui.TreePop();
        }

        bool showIcon = _cfg.FriendlyShowJobIcon;
        if (ImGui.Checkbox("显示职业图标", ref showIcon)) { _cfg.FriendlyShowJobIcon = showIcon; c = true; }
        if (_cfg.FriendlyShowJobIcon || _cfg.FriendlyStyle == FriendlyNamePlateStyle.IconOnly)
        {
            float isz = _cfg.FriendlyJobIconSize;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("图标大小", ref isz, 10f, 40f, "%.0f px")) { _cfg.FriendlyJobIconSize = isz; c = true; }
            int jiStyleIdx = (int)_cfg.FriendlyJobIconStyle;
            ImGui.SetNextItemWidth(210f);
            if (ImGui.Combo("职业图标样式", ref jiStyleIdx, JobPalette.JobIconStyleLabels, JobPalette.JobIconStyleLabels.Length))
            {
                _cfg.FriendlyJobIconStyle = (JobIconStyle)jiStyleIdx;
                c = true;
            }
            int fip = (int)_cfg.FriendlyJobIconPlacement;
            ImGui.SetNextItemWidth(200f);
            if (ImGui.Combo("图标相对名字位置", ref fip, Fmt.FriendlyIconPlacementLabels, Fmt.FriendlyIconPlacementLabels.Length)) { _cfg.FriendlyJobIconPlacement = (FriendlyIconPlacement)fip; c = true; }
            float fig = _cfg.FriendlyJobIconGap;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("图标与名字间距", ref fig, 0f, 20f, "%.0f px")) { _cfg.FriendlyJobIconGap = fig; c = true; }
            float fCrop = _cfg.FriendlyJobIconCrop * 100f;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("方框图标裁切 (%)", ref fCrop, 0f, 25f, "%.1f%%")) { _cfg.FriendlyJobIconCrop = fCrop * 0.01f; c = true; }
            c |= SettingsUiKit.DrawOffsetXY("np_fric", "职业图标", ref _cfg.FriendlyJobIconOffsetX, ref _cfg.FriendlyJobIconOffsetY, -80f, 80f);
        }

        ImGui.Separator();
        bool useJobCol = _cfg.FriendlyUseJobColor;
        if (ImGui.Checkbox("使用职业色染色", ref useJobCol)) { _cfg.FriendlyUseJobColor = useJobCol; c = true; }
        if (!_cfg.FriendlyUseJobColor)
        {
            Vector4 fCol = _cfg.FriendlyColor;
            if (ImGui.ColorEdit4("统一友方血条色", ref fCol, ImGuiColorEditFlags.AlphaBar)) { _cfg.FriendlyColor = fCol; c = true; }
        }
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

        bool DrawAppearanceTab()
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
        if (_cfg.ShowTargetArrows)
        {
            float aw = _cfg.TargetArrowWidth, ag = _cfg.TargetArrowGap;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("竖条宽度 (px)", ref aw, 1f, 10f, "%.0f")) { _cfg.TargetArrowWidth = aw; c = true; }
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("竖条间距 (px)", ref ag, 0f, 12f, "%.0f")) { _cfg.TargetArrowGap = ag; c = true; }
        }

        ImGui.Separator();
        ImGui.TextUnformatted("材质、暗黑模式与仇恨染色");
        int texIdx = (int)_cfg.BarTexture;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("血条材质", ref texIdx, UiTextureLibrary.StyleLabels, UiTextureLibrary.StyleLabels.Length))
        {
            _cfg.BarTexture = (BarTextureStyle)texIdx;
            c = true;
        }
        bool dark = _cfg.DarkModeHealth;
        if (ImGui.Checkbox("暗黑血条模式", ref dark)) { _cfg.DarkModeHealth = dark; c = true; }
        if (_cfg.DarkModeHealth)
        {
            Vector4 df = _cfg.DarkHealthFillColor;
            if (ImGui.ColorEdit4("暗黑血条底色", ref df, ImGuiColorEditFlags.AlphaBar)) { _cfg.DarkHealthFillColor = df; c = true; }
        }

        int cmIdx = (int)_cfg.ColorMode;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("血条染色策略", ref cmIdx, ColorModeLabels, ColorModeLabels.Length))
        {
            _cfg.ColorMode = (NamePlateColorMode)cmIdx;
            c = true;
        }
        bool invTank = _cfg.InvertEnmityForTank;
        if (ImGui.Checkbox("坦克职业仇恨反色", ref invTank)) { _cfg.InvertEnmityForTank = invTank; c = true; }

        float bt = _cfg.BorderThickness;
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderFloat("边框粗细", ref bt, 0f, 3f, "%.1f")) { _cfg.BorderThickness = bt; c = true; }

        Vector4 bg = _cfg.BackgroundColor;
        if (ImGui.ColorEdit4("底板背景色", ref bg, ImGuiColorEditFlags.AlphaBar)) { _cfg.BackgroundColor = bg; c = true; }
        Vector4 bc = _cfg.BorderColor;
        if (ImGui.ColorEdit4("默认边框色", ref bc, ImGuiColorEditFlags.AlphaBar)) { _cfg.BorderColor = bc; c = true; }
        Vector4 tc = _cfg.TargetBorderColor;
        if (ImGui.ColorEdit4("目标边框 / 箭头色", ref tc, ImGuiColorEditFlags.AlphaBar)) { _cfg.TargetBorderColor = tc; c = true; }
        Vector4 fbc = _cfg.FocusBorderColor;
        if (ImGui.ColorEdit4("焦点边框色", ref fbc, ImGuiColorEditFlags.AlphaBar)) { _cfg.FocusBorderColor = fbc; c = true; }
        Vector4 hc = _cfg.HostileColor;
        if (ImGui.ColorEdit4("基础敌对色", ref hc, ImGuiColorEditFlags.AlphaBar)) { _cfg.HostileColor = hc; c = true; }
        Vector4 tSec = _cfg.TankSecureColor;
        if (ImGui.ColorEdit4("坦克稳仇色", ref tSec, ImGuiColorEditFlags.AlphaBar)) { _cfg.TankSecureColor = tSec; c = true; }
        Vector4 tLost = _cfg.TankLostColor;
        if (ImGui.ColorEdit4("坦克丢仇警示色", ref tLost, ImGuiColorEditFlags.AlphaBar)) { _cfg.TankLostColor = tLost; c = true; }
        if (ImGui.TreeNodeEx("DPS/治疗仇恨分档色", ImGuiTreeNodeFlags.None))
        {
            Vector4 tt = _cfg.ThreatTopColor;
            if (ImGui.ColorEdit4("一仇/满仇颜色", ref tt, ImGuiColorEditFlags.AlphaBar)) { _cfg.ThreatTopColor = tt; c = true; }
            Vector4 th = _cfg.ThreatHighColor;
            if (ImGui.ColorEdit4("高仇恨颜色 (>=75%)", ref th, ImGuiColorEditFlags.AlphaBar)) { _cfg.ThreatHighColor = th; c = true; }
            Vector4 tm = _cfg.ThreatMidColor;
            if (ImGui.ColorEdit4("中仇恨颜色 (>=50%)", ref tm, ImGuiColorEditFlags.AlphaBar)) { _cfg.ThreatMidColor = tm; c = true; }
            ImGui.TreePop();
        }

        ImGui.Separator();
        bool trail = _cfg.ShowDamageTrail;
        if (ImGui.Checkbox("显示延迟掉血残影", ref trail)) { _cfg.ShowDamageTrail = trail; c = true; }
        if (_cfg.ShowDamageTrail)
        {
            float ts = _cfg.DamageTrailSpeed;
            ImGui.SetNextItemWidth(190f);
            if (UiWidgets.SliderFloat("残影追赶速度", ref ts, 1f, 12f, "%.1f")) { _cfg.DamageTrailSpeed = ts; c = true; }
            Vector4 tCol = _cfg.DamageTrailColor;
            if (ImGui.ColorEdit4("残影颜色", ref tCol, ImGuiColorEditFlags.AlphaBar)) { _cfg.DamageTrailColor = tCol; c = true; }
        }
        bool exMark = _cfg.ShowExecuteMarker;
        if (ImGui.Checkbox("显示斩杀线刻度", ref exMark)) { _cfg.ShowExecuteMarker = exMark; c = true; }
        if (exMark)
        {
            float exPct = _cfg.ExecuteThresholdPercent;
            ImGui.SetNextItemWidth(200f);
            if (UiWidgets.SliderFloat("斩杀线百分比 (%)", ref exPct, 5f, 50f, "%.0f%%")) { _cfg.ExecuteThresholdPercent = exPct; c = true; }
            float exW = _cfg.ExecuteMarkerWidth;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("斩杀线粗细 (px)", ref exW, 1f, 6f, "%.0f")) { _cfg.ExecuteMarkerWidth = exW; c = true; }
            Vector4 exCol = _cfg.ExecuteMarkerColor;
            if (ImGui.ColorEdit4("斩杀线颜色", ref exCol, ImGuiColorEditFlags.AlphaBar)) { _cfg.ExecuteMarkerColor = exCol; c = true; }
        }

        return c;
    }

        bool DrawCastBarTab()
    {
        bool c = false;
        bool show = _cfg.ShowCastBar;
        if (ImGui.Checkbox("为每只敌怪显示独立头顶咏唱条", ref show)) { _cfg.ShowCastBar = show; c = true; }
        bool hideVanillaCast = _cfg.HideVanillaTargetCastBar;
        if (ImGui.Checkbox("隐藏游戏原生头顶浮空咏唱条 (CastBarEnemy)", ref hideVanillaCast)) { _cfg.HideVanillaTargetCastBar = hideVanillaCast; c = true; }
        bool hideHudCast = _cfg.HideVanillaHudTargetCastBar;
        if (ImGui.Checkbox("同时隐藏原生目标栏咏唱条 (_TargetInfoCastBar / 合并目标)", ref hideHudCast)) { _cfg.HideVanillaHudTargetCastBar = hideHudCast; c = true; }
        bool icon = _cfg.ShowCastIcon;
        if (ImGui.Checkbox("显示技能图标", ref icon)) { _cfg.ShowCastIcon = icon; c = true; }
        bool showTime = _cfg.ShowCastTime;
        if (ImGui.Checkbox("显示剩余时间", ref showTime)) { _cfg.ShowCastTime = showTime; c = true; }
        bool pulse = _cfg.InterruptiblePulseAlert;
        if (ImGui.Checkbox("可打断技能红框闪烁", ref pulse)) { _cfg.InterruptiblePulseAlert = pulse; c = true; }

        float cw = _cfg.CastBarWidth;
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderFloat("咏唱条宽度 (0=同血条)", ref cw, 0f, 320f, "%.0f")) { _cfg.CastBarWidth = cw; c = true; }
        float h = _cfg.CastBarHeight;
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderFloat("咏唱条高度", ref h, 7f, 28f, "%.0f")) { _cfg.CastBarHeight = h; c = true; }
        float gap = _cfg.CastBarGap;
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderFloat("与血条间距", ref gap, 0f, 20f, "%.0f")) { _cfg.CastBarGap = gap; c = true; }
        int fs = _cfg.CastFontSize;
        ImGui.SetNextItemWidth(180f);
        if (UiWidgets.SliderInt("咏唱字号", ref fs, 6, 28)) { _cfg.CastFontSize = fs; c = true; }

        Vector4 cc = _cfg.CastBarColor;
        if (ImGui.ColorEdit4("普通咏唱颜色", ref cc, ImGuiColorEditFlags.AlphaBar)) { _cfg.CastBarColor = cc; c = true; }
        Vector4 ic = _cfg.InterruptibleCastColor;
        if (ImGui.ColorEdit4("可打断咏唱颜色", ref ic, ImGuiColorEditFlags.AlphaBar)) { _cfg.InterruptibleCastColor = ic; c = true; }

        if (_cfg.ShowCastIcon && ImGui.TreeNodeEx("独立技能图标位置与大小", ImGuiTreeNodeFlags.None))
        {
            bool icRight = _cfg.CastIconOnRight;
            if (ImGui.Checkbox("图标放在咏唱条右侧", ref icRight)) { _cfg.CastIconOnRight = icRight; c = true; }
            float cis = _cfg.CastIconSize;
            ImGui.SetNextItemWidth(190f);
            if (UiWidgets.SliderFloat("图标大小 (0=自动)", ref cis, 0f, 44f, "%.0f px")) { _cfg.CastIconSize = cis; c = true; }
            float cig = _cfg.CastIconGap;
            ImGui.SetNextItemWidth(190f);
            if (UiWidgets.SliderFloat("与咏唱条间距 (px)", ref cig, 0f, 20f, "%.0f")) { _cfg.CastIconGap = cig; c = true; }
            float cic = _cfg.CastIconCrop * 100f;
            ImGui.SetNextItemWidth(190f);
            if (UiWidgets.SliderFloat("图标裁切 (%)", ref cic, 0f, 25f, "%.1f%%")) { _cfg.CastIconCrop = cic * 0.01f; c = true; }
            c |= SettingsUiKit.DrawOffsetXY("np_cic", "图标", ref _cfg.CastIconOffsetX, ref _cfg.CastIconOffsetY, -80f, 80f);
            ImGui.TreePop();
        }
        c |= SettingsUiKit.DrawMiniCastFreedomBlock("np_cast", ref _cfg.CastBarOffsetX, ref _cfg.CastBarOffsetY, ref _cfg.CastBarNameFont, ref _cfg.CastBarTimeFont, ref _cfg.CastBarTextColor, ref _cfg.CastBarTimeColor, ref _cfg.CastBarOutlineColor, ref _cfg.CastBarTextEffect, ref _cfg.CastBarNameOffsetX, ref _cfg.CastBarNameOffsetY, ref _cfg.CastBarTimeOffsetX, ref _cfg.CastBarTimeOffsetY, ref _cfg.CastBarTextPaddingX, ref _cfg.CastBarIconCrop, ref _cfg.CastBarIconGap, ref _cfg.CastBarIconOnRight, _cfg.ShowCastTime, showInlineIconControls: false);

        return c;
    }

        bool DrawStatusTab()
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
        bool stk = _cfg.ShowStatusStacks;
        if (ImGui.Checkbox("叠加额外层数角标 (原生图标已自带)", ref stk)) { _cfg.ShowStatusStacks = stk; c = true; }

        int sAnc = (int)_cfg.StatusAnchor;
        ImGui.SetNextItemWidth(200f);
        if (ImGui.Combo("图标条停靠位置", ref sAnc, Fmt.NamePlateStatusAnchorLabels, Fmt.NamePlateStatusAnchorLabels.Length)) { _cfg.StatusAnchor = (NamePlateStatusAnchor)sAnc; c = true; }

        int styleIdx = (int)_cfg.StatusIconStyle;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("图标比例模式", ref styleIdx, StatusIconStyleLabels, StatusIconStyleLabels.Length))
        {
            _cfg.StatusIconStyle = (PartyStatusIconStyle)styleIdx;
            c = true;
        }
        int maxS = _cfg.MaxStatusIcons;
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderInt("最大图标数量", ref maxS, 1, 4)) { _cfg.MaxStatusIcons = maxS; c = true; }
        float sz = _cfg.StatusIconSize;
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderFloat("图标高度", ref sz, 14f, 32f, "%.0f")) { _cfg.StatusIconSize = sz; c = true; }
        float gap = _cfg.StatusIconGap;
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderFloat("图标间距", ref gap, 0f, 10f, "%.0f")) { _cfg.StatusIconGap = gap; c = true; }

        c |= SettingsUiKit.DrawStatusFreedomBlock("np_st", ref _cfg.StatusOffsetX, ref _cfg.StatusOffsetY, ref _cfg.StatusIconCrop, _cfg.ShowStatusTimers, ref _cfg.StatusTimerFont, ref _cfg.StatusTimerFontSize, ref _cfg.StatusTimerPosition, ref _cfg.StatusTimerOffsetX, ref _cfg.StatusTimerOffsetY, ref _cfg.StatusTimerDecimalThreshold, ref _cfg.StatusTimerColor, ref _cfg.StatusTimerOutlineColor, ref _cfg.StatusTimerEffect, ref _cfg.StatusTimerUseLowWarningColor, ref _cfg.StatusTimerLowWarningThreshold, ref _cfg.StatusTimerLowWarningColor, ref _cfg.ShowStatusStacks, ref _cfg.StatusStackFont, ref _cfg.StatusStackFontSize, ref _cfg.StatusStackPosition, ref _cfg.StatusStackOffsetX, ref _cfg.StatusStackOffsetY, ref _cfg.StatusStackColor, ref _cfg.StatusStackOutlineColor, ref _cfg.StatusStackEffect);

        ImGui.TextDisabled("多层数状态直接调用游戏原生带层数图标。");
        return c;
    }

        bool DrawTypographyTab()
    {
        bool c = false;
        int ls = (int)_cfg.LayoutStyle;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("名牌默认排版", ref ls, LayoutStyleLabels, LayoutStyleLabels.Length)) { _cfg.LayoutStyle = (NamePlateLayoutStyle)ls; c = true; }
        float pad = _cfg.TextPaddingX;
        ImGui.SetNextItemWidth(190f);
        if (UiWidgets.SliderFloat("条内文字左右边距 (px)", ref pad, 0f, 24f, "%.0f")) { _cfg.TextPaddingX = pad; c = true; }

        ImGui.Separator();
        bool showName = _cfg.ShowName;
        if (ImGui.Checkbox("显示单位名称", ref showName)) { _cfg.ShowName = showName; c = true; }
        bool showNameIcon = _cfg.ShowNameIcon;
        if (ImGui.Checkbox("显示原版敌怪小标志", ref showNameIcon)) { _cfg.ShowNameIcon = showNameIcon; c = true; }
        if (_cfg.ShowNameIcon)
        {
            float nis = _cfg.NameIconSize;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("标志大小 (0=自动)", ref nis, 0f, 36f, "%.0f px")) { _cfg.NameIconSize = nis; c = true; }
            float nig = _cfg.NameIconGap;
            ImGui.SetNextItemWidth(180f);
            if (UiWidgets.SliderFloat("标志间距 (px)", ref nig, 0f, 16f, "%.0f px")) { _cfg.NameIconGap = nig; c = true; }
            c |= SettingsUiKit.DrawOffsetXY("np_nic", "敌怪标志", ref _cfg.NameIconOffsetX, ref _cfg.NameIconOffsetY, -80f, 80f);
        }
        bool showLv = _cfg.ShowLevel;
        if (ImGui.Checkbox("显示等级前缀", ref showLv)) { _cfg.ShowLevel = showLv; c = true; }
        bool showLtr = _cfg.ShowTargetLetter;
        if (ImGui.Checkbox("显示目标特殊编号", ref showLtr)) { _cfg.ShowTargetLetter = showLtr; c = true; }

        int nFont = (int)_cfg.NameFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("名称字体", ref nFont, FontLabels, FontLabels.Length)) { _cfg.NameFont = (CastFontChoice)nFont; c = true; }
        int nFs = _cfg.NameFontSize;
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderInt("名称字号", ref nFs, 6, 36)) { _cfg.NameFontSize = nFs; c = true; }
        Vector4 nc = _cfg.NameColor;
        if (ImGui.ColorEdit4("默认名称颜色", ref nc, ImGuiColorEditFlags.AlphaBar)) { _cfg.NameColor = nc; c = true; }
        Vector4 noc = _cfg.NameOutlineColor;
        if (ImGui.ColorEdit4("名称描边色", ref noc, ImGuiColorEditFlags.AlphaBar)) { _cfg.NameOutlineColor = noc; c = true; }
        c |= SettingsUiKit.DrawTextFreedomBlock("np_nm", "名称锚点 / 对齐 / 偏移", ref _cfg.NameAnchor, ref _cfg.NameAlign, ref _cfg.NameEffect, ref _cfg.NameOffsetX, ref _cfg.NameOffsetY, -200f, 200f, -100f, 100f, true);

        ImGui.Separator();
        int hpMode = (int)_cfg.HpTextMode;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("血量文字格式", ref hpMode, HpTextModeLabels, HpTextModeLabels.Length))
        {
            _cfg.HpTextMode = (NamePlateHpTextMode)hpMode;
            c = true;
        }
        int hFont = (int)_cfg.HpFont;
        ImGui.SetNextItemWidth(220f);
        if (ImGui.Combo("血量字体", ref hFont, FontLabels, FontLabels.Length)) { _cfg.HpFont = (CastFontChoice)hFont; c = true; }
        int hFs = _cfg.HpFontSize;
        ImGui.SetNextItemWidth(200f);
        if (UiWidgets.SliderInt("血量字号", ref hFs, 6, 36)) { _cfg.HpFontSize = hFs; c = true; }
        Vector4 hc = _cfg.HpColor;
        if (ImGui.ColorEdit4("血量文字颜色", ref hc, ImGuiColorEditFlags.AlphaBar)) { _cfg.HpColor = hc; c = true; }
        Vector4 hoc = _cfg.HpOutlineColor;
        if (ImGui.ColorEdit4("血量描边色", ref hoc, ImGuiColorEditFlags.AlphaBar)) { _cfg.HpOutlineColor = hoc; c = true; }
        c |= SettingsUiKit.DrawTextFreedomBlock("np_hp", "血量锚点 / 对齐 / 偏移", ref _cfg.HpAnchor, ref _cfg.HpAlign, ref _cfg.HpEffect, ref _cfg.HpOffsetX, ref _cfg.HpOffsetY, -200f, 200f, -100f, 100f, true);

        return c;
    }

    }
}
