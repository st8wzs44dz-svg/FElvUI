using System.Numerics;
using FElvUI.Core;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace FElvUI.Modules.TargetCastBar;

public enum TargetCastPreviewMode
{
    Off = 0,
    NormalEnemy = 1,
    Interruptible = 2,
    Friendly = 3,
    Interrupted = 4,
}

public sealed class TargetCastBarConfig
{
    // General & Placement
    public bool Enabled { get; set; } = true;
    public bool HideVanillaCastBar { get; set; } = true;
    public bool AnchorToVanillaHud { get; set; } = false;
    public bool FollowVanillaHudScale { get; set; } = true;
    public bool PreviewInHudLayout { get; set; } = true;
    public float NormX { get; set; } = 0.50f;
    public float NormY { get; set; } = 0.18f;
    public bool HasNormalizedPosition { get; set; } = false;
    public float OffsetX { get; set; } = 0f;
    public float OffsetY { get; set; } = 0f;
    public float X { get; set; } = 810f;
    public float Y { get; set; } = 260f;
    public float Width { get; set; } = 280f;
    public float Height { get; set; } = 24f;
    public float Scale { get; set; } = 1.00f;
    public CastOverlayLayerOption OverlayLayer { get; set; } = CastOverlayLayerOption.BehindUserInterface;

    // Scope & Combat Readability
    public bool ShowFriendlyTargetCasts { get; set; } = true;
    public bool SkipSelfTarget { get; set; } = true;
    public bool ShowCastTarget { get; set; } = true;
    public bool ShowInterruptibleTag { get; set; } = true;

    // Border & Texture
    public float BorderThickness { get; set; } = 1f;
    public Vector4 BorderColor { get; set; } = new(0f, 0f, 0f, 0.96f);
    public Vector4 BackgroundColor { get; set; } = new(0.08f, 0.085f, 0.10f, 0.88f);
    public BarTextureStyle BarTexture { get; set; } = BarTextureStyle.Smooth;

    // Action Icon
    public CastIconPosition IconPosition { get; set; } = CastIconPosition.Left;
    public float IconSize { get; set; } = 0f; // 0 = auto match bar height
    public float IconGap { get; set; } = 0f;  // 0 = flush with shared divider
    public float IconCrop { get; set; } = 0.08f;
    public bool HideIconWhenMissing { get; set; } = true;

    // Colors & Interrupt Alert
    public Vector4 EnemyCastColor { get; set; } = new(0.851f, 0.541f, 0.169f, 1.0f);
    public Vector4 InterruptibleCastColor { get; set; } = new(0.941f, 0.200f, 0.240f, 1.0f);
    public bool InterruptiblePulseAlert { get; set; } = true;
    public Vector4 FriendlyCastColor { get; set; } = new(0.240f, 0.720f, 0.540f, 1.0f);
    public Vector4 InterruptedColor { get; set; } = new(0.761f, 0.153f, 0.153f, 1.0f);
    public Vector4 CompletedColor { get; set; } = new(0.239f, 0.722f, 0.420f, 1.0f);

    public bool ShowSpark { get; set; } = true;
    public float SparkWidth { get; set; } = 14f;
    public Vector4 SparkColor { get; set; } = new(1f, 1f, 1f, 0.95f);

    // Typography (Native TextNodes)
    public bool ShowSpellName { get; set; } = true;
    public CastFontChoice SpellNameFont { get; set; } = CastFontChoice.Axis;
    public int SpellNameFontSize { get; set; } = 13;
    public Vector4 SpellNameColor { get; set; } = Vector4.One;
    public Vector4 SpellNameOutlineColor { get; set; } = new(0f, 0f, 0f, 0.95f);
    public float SpellNameOffsetX { get; set; } = 0f;
    public float SpellNameOffsetY { get; set; } = 0f;

    public bool ShowCastTime { get; set; } = true;
    public CastTimeFormat TimeFormat { get; set; } = CastTimeFormat.RemainingSlashTotal;
    public int TimeDecimals { get; set; } = 1;
    public CastFontChoice CastTimeFont { get; set; } = CastFontChoice.MiedingerMed;
    public int CastTimeFontSize { get; set; } = 13;
    public Vector4 CastTimeColor { get; set; } = Vector4.One;
    public Vector4 CastTimeOutlineColor { get; set; } = new(0f, 0f, 0f, 0.95f);
    public float CastTimeOffsetX { get; set; } = 0f;
    public float CastTimeOffsetY { get; set; } = 0f;

    // Interrupt & Completion Animation
    public bool ShowInterruptedState { get; set; } = true;
    public string InterruptedText { get; set; } = "已中断";
    public float InterruptedHoldSec { get; set; } = 0.35f;
    public float InterruptedFadeSec { get; set; } = 0.40f;
    public float CompletedFadeSec { get; set; } = 0.15f;

    public static TargetCastBarConfig CreateDefault() => new();
    public static FontType ToFontType(CastFontChoice choice) => PlayerCastBarConfig.ToFontType(choice);
}
