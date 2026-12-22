using System.Collections.Generic;
using System.Numerics;
using FElvUI.Core;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace FElvUI.Modules.PlayerCastBar;

public enum CastIconPosition
{
    Left = 0,
    Right = 1,
    Hidden = 2,
}

public enum CastTimeFormat
{
    ElapsedSlashTotal = 0,   // 1.4 / 2.0
    Remaining = 1,           // 0.6
    RemainingSlashTotal = 2, // 0.6 / 2.0
    Elapsed = 3,             // 1.4
    Percent = 4,             // 70%
}

public enum LatencySourceMode
{
    AutoMeasured = 0,
    ManualFixed = 1,
}

public enum CastPreviewMode
{
    Off = 0,
    NormalCast = 1,
    Channeling = 2,
    SlidecastWindow = 3,
    Interrupted = 4,
}

public enum CastOverlayLayerOption
{
    BehindUserInterface = 0,
    AboveUserInterface = 1,
}

public enum CastFontChoice
{
    Axis = 0,
    MiedingerMed = 1,
    Miedinger = 2,
    TrumpGothic = 3,
    Jupiter = 4,
    JupiterLarge = 5,
}

public sealed class PlayerCastBarConfig
{
    // General & Placement
    public bool Enabled { get; set; } = true;
    public bool HideVanillaCastBar { get; set; } = true;
    public bool AnchorToVanillaHud { get; set; } = false;
    public bool FollowVanillaHudScale { get; set; } = true;
    public bool PreviewInHudLayout { get; set; } = true;
    public float NormX { get; set; } = 0.50f;
    public float NormY { get; set; } = 0.72f;
    public bool HasNormalizedPosition { get; set; } = false;
    public float OffsetX { get; set; } = 0f;
    public float OffsetY { get; set; } = 0f;
    public float X { get; set; } = 820f;
    public float Y { get; set; } = 820f;
    public float Width { get; set; } = 280f;
    public float Height { get; set; } = 26f;
    public float Scale { get; set; } = 1.00f;
    public CastOverlayLayerOption OverlayLayer { get; set; } = CastOverlayLayerOption.BehindUserInterface;

    // Border & Texture
    public float BorderThickness { get; set; } = 1f;
    public Vector4 BorderColor { get; set; } = new(0f, 0f, 0f, 0.96f);
    public Vector4 BackgroundColor { get; set; } = new(0.08f, 0.085f, 0.10f, 0.88f);
    public BarTextureStyle BarTexture { get; set; } = BarTextureStyle.Smooth;

    // Action Icon
    public CastIconPosition IconPosition { get; set; } = CastIconPosition.Left;
    public float IconSize { get; set; } = 0f; // 0 = auto match bar height
    public float IconGap { get; set; } = 0f;  // 0 = flush with shared border divider
    public float IconCrop { get; set; } = 0.08f;
    public bool HideIconWhenMissing { get; set; } = true;

    // Colors & Spark
    public bool UseJobColor { get; set; } = false;
    public Vector4 NormalCastColor { get; set; } = new(0.851f, 0.541f, 0.169f, 1.0f);    // #D98A2B
    public Vector4 ChannelCastColor { get; set; } = new(0.329f, 0.361f, 0.878f, 1.0f);   // #545CE0
    public Vector4 SlidecastReadyColor { get; set; } = new(0.922f, 0.706f, 0.231f, 1.0f);// #EBB43B
    public Vector4 InterruptedColor { get; set; } = new(0.761f, 0.153f, 0.153f, 1.0f);   // #C22727
    public Vector4 CompletedColor { get; set; } = new(0.239f, 0.722f, 0.420f, 1.0f);     // #3DB86B

    public bool ShowSpark { get; set; } = true;
    public float SparkWidth { get; set; } = 14f;
    public Vector4 SparkColor { get; set; } = new(1f, 1f, 1f, 0.95f);

    // Slidecast Marker
    public bool ShowSlidecastMarker { get; set; } = true;
    public float SlidecastWindowMs { get; set; } = 500f;
    public float SlidecastTickWidth { get; set; } = 2f;
    public Vector4 SlidecastTickColor { get; set; } = new(1f, 1f, 1f, 0.92f);
    public bool RecolorInSlidecastWindow { get; set; } = false;

    // Latency Safe Zone
    public bool ShowLatencyZone { get; set; } = true;
    public LatencySourceMode LatencyMode { get; set; } = LatencySourceMode.AutoMeasured;
    public float ManualLatencyMs { get; set; } = 60f;
    public float MaxLatencyZoneRatio { get; set; } = 0.45f;
    public Vector4 LatencyZoneColor { get; set; } = new(0.863f, 0.149f, 0.149f, 0.68f); // #DC2626
    public bool ShowLatencyText { get; set; } = true;
    public Vector4 LatencyTextColor { get; set; } = new(1f, 0.353f, 0.353f, 1.0f);      // #FF5A5A
    public int LatencyFontSize { get; set; } = 11;

    // Typography (Native TextNodes)
    public bool ShowSpellName { get; set; } = true;
    public CastFontChoice SpellNameFont { get; set; } = CastFontChoice.Axis;
    public int SpellNameFontSize { get; set; } = 13;
    public Vector4 SpellNameColor { get; set; } = new(1f, 1f, 1f, 1f);
    public Vector4 SpellNameOutlineColor { get; set; } = new(0f, 0f, 0f, 0.95f);
    public float SpellNameOffsetX { get; set; } = 0f;
    public float SpellNameOffsetY { get; set; } = 0f;

    public bool ShowCastTime { get; set; } = true;
    public CastTimeFormat TimeFormat { get; set; } = CastTimeFormat.ElapsedSlashTotal;
    public int TimeDecimals { get; set; } = 1;
    public CastFontChoice CastTimeFont { get; set; } = CastFontChoice.MiedingerMed;
    public int CastTimeFontSize { get; set; } = 13;
    public Vector4 CastTimeColor { get; set; } = new(1f, 1f, 1f, 1f);
    public Vector4 CastTimeOutlineColor { get; set; } = new(0f, 0f, 0f, 0.95f);
    public float CastTimeOffsetX { get; set; } = 0f;
    public float CastTimeOffsetY { get; set; } = 0f;

    // Interrupt & Completion Animation
    public bool ShowInterruptedState { get; set; } = true;
    public string InterruptedText { get; set; } = "已中断";
    public float InterruptedHoldSec { get; set; } = 0.35f;
    public float InterruptedFadeSec { get; set; } = 0.45f;
    public float CompletedFadeSec { get; set; } = 0.15f;

    // Channeling Support
    public bool EnableChannelingSupport { get; set; } = true;
    public List<uint> ChannelingStatusIds { get; set; } = CreateDefaultChannelingStatuses();

    public static List<uint> CreateDefaultChannelingStatuses() =>
    [
        1175, // 武装戍卫 (Passage of Arms)
        848,  // 命运之轮 (Collective Unconscious)
        1205, // 喷火 (Flamethrower)
        1231, // 默想 (Meditate)
        1827, // 即兴表演 (Improvisation)
        1186, // 天地人 (Ten Chi Jin)
        2502, // 梦幻连击 (Phantom Flurry)
    ];

    public static readonly string[] FontChoiceLabels =
    [
        "游戏字体",
        "数字中粗字体",
        "数字常规字体",
        "标题窄体",
        "衬线艺术体",
        "大号衬线体",
    ];

    public static FontType ToFontType(CastFontChoice choice) => choice switch
    {
        CastFontChoice.MiedingerMed => FontType.MiedingerMed,
        CastFontChoice.Miedinger    => FontType.Miedinger,
        CastFontChoice.TrumpGothic  => FontType.TrumpGothic,
        CastFontChoice.Jupiter      => FontType.Jupiter,
        CastFontChoice.JupiterLarge => FontType.JupiterLarge,
        _                           => FontType.Axis,
    };

    public static PlayerCastBarConfig CreateDefault() => new();
}
