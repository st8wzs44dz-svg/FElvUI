using System.Collections.Generic;
using System.Numerics;
using FElvUI.Core;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace FElvUI.Modules.UnitFrames;

public enum UnitFrameKind
{
    Player = 0,
    Target = 1,
    FocusTarget = 2,
}

public enum UnitNamePosition
{
    FloatingTop = 0, // 方案 B：现代 ElvUI 悬浮极简风（默认，名称置于血条正上方外侧）
    InsideBar = 1,   // 方案 A：经典内置风（名称位于血条内部左侧）
}

public enum UnitHpTextFormat
{
    CurrentAndPercent = 0,     // 142,850 | 100.0%
    AbbreviatedAndPercent = 1, // 142.8K | 100.0%
    PercentOnly = 2,           // 100.0%
    CurrentAndMax = 3,         // 142,850 / 142,850
    CurrentOnly = 4,           // 142,850
}

public enum TargetVanillaAnchorMode
{
    AutoDetect = 0,         // 自动检测（开启分开显示时锚定 _TargetInfoMainTarget，否则 _TargetInfo）
    SplitMainTarget = 1,    // 强制 _TargetInfoMainTarget（推荐，保留原版 Buff/Debuff 和目标咏唱条）
    CombinedTargetInfo = 2, // 强制 _TargetInfo
}

public enum UnitFramePreviewMode
{
    Off = 0,
    Normal = 1,
    OvershieldAndTrail = 2,
    LowHpAlert = 3,
    TankInvuln = 4,
}

public sealed class UnitFrameConfig
{
    // Placement & HUD Layout Anchor
    public bool Enabled { get; set; } = true;
    public bool HideVanillaHud { get; set; } = true;
    public bool AnchorToVanillaHud { get; set; } = false;
    public bool FollowVanillaHudScale { get; set; } = true;
    public bool PreviewInHudLayout { get; set; } = true;
    public float NormX { get; set; } = 0.36f;
    public float NormY { get; set; } = 0.68f;
    public bool HasNormalizedPosition { get; set; } = false;
    public TargetVanillaAnchorMode TargetAnchorMode { get; set; } = TargetVanillaAnchorMode.AutoDetect;
    public float OffsetX { get; set; } = 0f;
    public float OffsetY { get; set; } = 0f;
    public float X { get; set; } = 560f;
    public float Y { get; set; } = 780f;
    public float Width { get; set; } = 250f;
    public float Height { get; set; } = 28f;
    public float Scale { get; set; } = 1.00f;
    public CastOverlayLayerOption OverlayLayer { get; set; } = CastOverlayLayerOption.BehindUserInterface;

    // Border & Texture
    public float BorderThickness { get; set; } = 1f;
    public Vector4 BorderColor { get; set; } = new(0f, 0f, 0f, 0.96f);
    public Vector4 BackgroundColor { get; set; } = new(0.08f, 0.085f, 0.10f, 0.88f);
    public BarTextureStyle BarTexture { get; set; } = BarTextureStyle.Smooth;

    // HP Bar Colors
    public bool DarkModeHealth { get; set; } = false;
    public Vector4 DarkHealthFillColor { get; set; } = new(0.165f, 0.178f, 0.205f, 1.0f);
    public bool UseJobColorForPlayers { get; set; } = true;
    public Vector4 CustomPlayerColor { get; set; } = new(0.227f, 0.510f, 0.392f, 1.0f); // #3A8264
    public Vector4 HostileColor { get; set; } = JobPalette.HostileColor;
    public Vector4 NeutralColor { get; set; } = JobPalette.NeutralColor;
    public Vector4 FriendlyNpcColor { get; set; } = JobPalette.FriendlyColor;
    public Vector4 DeadColor { get; set; } = JobPalette.DeadColor;

    // Adaptive Resource Bar (MP / GP / CP)
    public bool ShowResourceBar { get; set; } = true;
    public float ResourceBarHeight { get; set; } = 5f;
    public bool AutoCollapseNonMpJobs { get; set; } = true;
    public bool ShowResourceText { get; set; } = false;
    public Vector4 MpColor { get; set; } = JobPalette.MpColor;
    public Vector4 GpColor { get; set; } = JobPalette.GpColor;
    public Vector4 CpColor { get; set; } = JobPalette.CpColor;

    // Overshield + EHP Visualization
    public bool ShowShieldBar { get; set; } = true;
    public Vector4 ShieldColor { get; set; } = new(0.45f, 0.88f, 1.00f, 0.72f);
    public Vector4 ShieldEdgeColor { get; set; } = new(0.85f, 0.97f, 1.00f, 0.95f);
    public bool ShowShieldPercentInHpText { get; set; } = true;

    // Delayed Damage Trail
    public bool ShowDamageTrail { get; set; } = true;
    public float DamageTrailSpeed { get; set; } = 4.5f;
    public Vector4 DamageTrailColor { get; set; } = new(0.94f, 0.76f, 0.42f, 0.78f);

    // Low-HP & Tank Invuln Alerts
    public bool EnableLowHpAlert { get; set; } = true;
    public float LowHpThresholdPct { get; set; } = 30f;
    public Vector4 LowHpBorderColor { get; set; } = new(0.95f, 0.22f, 0.22f, 1.0f);
    public bool EnableInvulnHighlight { get; set; } = true;
    public Vector4 InvulnBorderColor { get; set; } = new(0.98f, 0.82f, 0.28f, 1.0f);
    public Vector4 WalkingDeadBorderColor { get; set; } = new(0.96f, 0.25f, 0.65f, 1.0f);

    // Typography (Native TextNodes)
    public UnitNamePosition NamePosition { get; set; } = UnitNamePosition.FloatingTop;
    public bool ShowName { get; set; } = true;
    public bool ShowEnemyIcon { get; set; } = true;
    public bool ShowLevelAndJob { get; set; } = true;
    public CastFontChoice NameFont { get; set; } = CastFontChoice.Axis;
    public int NameFontSize { get; set; } = 13;
    public Vector4 NameColor { get; set; } = new(1f, 1f, 1f, 1f);
    public Vector4 NameOutlineColor { get; set; } = new(0f, 0f, 0f, 0.95f);

    public bool ShowHpText { get; set; } = true;
    public UnitHpTextFormat HpTextFormat { get; set; } = UnitHpTextFormat.CurrentAndPercent;
    public int PercentDecimals { get; set; } = 0;
    public CastFontChoice HpFont { get; set; } = CastFontChoice.MiedingerMed;
    public int HpFontSize { get; set; } = 13;
    public Vector4 HpColor { get; set; } = new(1f, 1f, 1f, 1f);
    public Vector4 HpOutlineColor { get; set; } = new(0f, 0f, 0f, 0.95f);

    // Target-specific enhancements
    public bool ShowDistance { get; set; } = false;
    public float DistanceAlertYalms { get; set; } = 25f;
    public Vector4 DistanceNormalColor { get; set; } = new(0.86f, 0.90f, 0.96f, 0.95f);
    public Vector4 DistanceOutOfRangeColor { get; set; } = new(1.00f, 0.36f, 0.36f, 1.0f);

    public bool ShowTargetOfTarget { get; set; } = false;
    public float TotWidth { get; set; } = 108f;
    public float TotHeight { get; set; } = 14f;

    public bool ShowThresholdTicks { get; set; } = false;
    public List<float> ThresholdTickPercents { get; set; } = [20f];
    public Vector4 ThresholdTickColor { get; set; } = new(1f, 1f, 1f, 0.75f);

    // Focus-specific enhancements
    public bool ShowEmbeddedCastBar { get; set; } = false;
    public float EmbeddedCastBarHeight { get; set; } = 7f;
    public Vector4 EmbeddedCastBarColor { get; set; } = new(0.851f, 0.541f, 0.169f, 1.0f); // #D98A2B
    public Vector4 EmbeddedCastInterruptibleColor { get; set; } = new(0.910f, 0.290f, 0.290f, 1.0f); // #E84A4A

    // Interactions & visibility
    public bool EnableInteraction { get; set; } = true;
    public bool EnableNativeContextMenu { get; set; } = true;
    public bool EnableMouseOverTarget { get; set; } = true;
    public bool ShowOutOfCombat { get; set; } = true;

    public static UnitFrameConfig CreatePlayerDefault() => new()
    {
        X = 560f,
        Y = 780f,
        Width = 260f,
        Height = 28f,
        ShowResourceBar = true,
        ShowEnemyIcon = false,
        ResourceBarHeight = 5f,
        AutoCollapseNonMpJobs = true,
        NameFontSize = 13,
        HpFontSize = 13,
        HpTextFormat = UnitHpTextFormat.AbbreviatedAndPercent,
        PercentDecimals = 1,
        ShowDistance = false,
        ShowTargetOfTarget = false,
        ShowThresholdTicks = false,
        ThresholdTickPercents = [],
        ShowEmbeddedCastBar = false,
    };

    public static UnitFrameConfig CreateTargetDefault() => new()
    {
        NormX = 0.64f,
        NormY = 0.68f,
        X = 1110f,
        Y = 780f,
        Width = 260f,
        Height = 28f,
        ShowResourceBar = false,
        ResourceBarHeight = 5f,
        AutoCollapseNonMpJobs = true,
        NameFontSize = 13,
        HpFontSize = 13,
        HpTextFormat = UnitHpTextFormat.AbbreviatedAndPercent,
        PercentDecimals = 1,
        ShowDistance = true,
        DistanceAlertYalms = 25f,
        ShowTargetOfTarget = true,
        TotWidth = 108f,
        TotHeight = 14f,
        ShowThresholdTicks = true,
        ThresholdTickPercents = [20f],
        ShowEmbeddedCastBar = false,
    };

    public void CopyLayoutAndTypographyFrom(UnitFrameConfig src)
    {
        Width = src.Width;
        Height = src.Height;
        Scale = src.Scale;
        FollowVanillaHudScale = src.FollowVanillaHudScale;
        BorderThickness = src.BorderThickness;
        ShowResourceBar = src.ShowResourceBar;
        ResourceBarHeight = src.ResourceBarHeight;
        AutoCollapseNonMpJobs = src.AutoCollapseNonMpJobs;
        NamePosition = src.NamePosition;
        ShowLevelAndJob = src.ShowLevelAndJob;
        NameFont = src.NameFont;
        NameFontSize = src.NameFontSize;
        HpFont = src.HpFont;
        HpFontSize = src.HpFontSize;
        HpTextFormat = src.HpTextFormat;
        PercentDecimals = src.PercentDecimals;
        ShowShieldPercentInHpText = src.ShowShieldPercentInHpText;
        OverlayLayer = src.OverlayLayer;
    }

    public static UnitFrameConfig CreateFocusDefault() => new()
    {
        NormX = 0.76f,
        NormY = 0.44f,
        X = 1140f,
        Y = 660f,
        Width = 210f,
        Height = 22f,
        NameFontSize = 12,
        HpFontSize = 12,
        ShowResourceBar = false,
        ResourceBarHeight = 4f,
        AutoCollapseNonMpJobs = true,
        HpTextFormat = UnitHpTextFormat.PercentOnly,
        PercentDecimals = 1,
        ShowDistance = false,
        ShowTargetOfTarget = false,
        ShowThresholdTicks = false,
        ThresholdTickPercents = [],
        ShowEmbeddedCastBar = true,
        EmbeddedCastBarHeight = 7f,
    };

    public static UnitFrameConfig CreateDefaultForKind(UnitFrameKind kind) => kind switch
    {
        UnitFrameKind.Target => CreateTargetDefault(),
        UnitFrameKind.FocusTarget => CreateFocusDefault(),
        _ => CreatePlayerDefault(),
    };

    public static FontType ToFontType(CastFontChoice choice) => PlayerCastBarConfig.ToFontType(choice);
}
