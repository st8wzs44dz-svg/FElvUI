using System.Numerics;
using FElvUI.Core;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace FElvUI.Modules.EnemyList;

public enum EnemyLayoutDirection
{
    VerticalDown = 0, // 纵向向下排列（贴合原版 _EnemyList）
    VerticalUp = 1,   // 纵向向上排列
}

public enum EnemyBarColorMode
{
    HostileOrTheme = 0, // 统一敌对色 / 暗黑血条模式
    ThreatColor = 1,    // 随仇恨状态染色
}

public enum EnemyHpTextMode
{
    PercentOnly = 0,           // 85%
    AbbreviatedAndPercent = 1, // 1.4M | 85%
    CurrentOnly = 2,           // 1.4M
    Hidden = 3,                // 隐藏
}

public enum EnemyStatusPosition
{
    RightOfBar = 0, // 血条右侧外置（默认）
    LeftOfBar = 1,  // 血条左侧外置
}

public enum EnemyPreviewMode
{
    Off = 0,
    Dungeon4 = 1,
    Raid8 = 2,
}

public sealed class EnemyListConfig
{
    // General & Placement
    public bool Enabled { get; set; } = true;
    public bool HideVanillaEnemyList { get; set; } = true;
    public bool AnchorToVanillaHud { get; set; } = true;
    public bool FollowVanillaHudScale { get; set; } = true;
    public bool PreviewInHudLayout { get; set; } = true;

    public float OffsetX { get; set; } = 0f;
    public float OffsetY { get; set; } = 0f;
    public float X { get; set; } = 1480f;
    public float Y { get; set; } = 300f;
    public float Scale { get; set; } = 1.00f;
    public CastOverlayLayerOption OverlayLayer { get; set; } = CastOverlayLayerOption.BehindUserInterface;

    // Layout & Dimensions
    public EnemyLayoutDirection LayoutDirection { get; set; } = EnemyLayoutDirection.VerticalDown;
    public int MaxEnemies { get; set; } = 8;
    public float RowWidth { get; set; } = 186f;
    public float RowHeight { get; set; } = 26f;
    public float RowSpacing { get; set; } = 4f;

    // Border & Texture
    public float BorderThickness { get; set; } = 1f;
    public Vector4 BorderColor { get; set; } = new(0f, 0f, 0f, 0.96f);
    public Vector4 BackgroundColor { get; set; } = new(0.08f, 0.085f, 0.10f, 0.88f);
    public BarTextureStyle BarTexture { get; set; } = BarTextureStyle.Smooth;

    // HP Bar Colors & Dark Mode
    public bool DarkModeHealth { get; set; } = false;
    public Vector4 DarkHealthFillColor { get; set; } = new(0.165f, 0.178f, 0.205f, 1.0f);
    public EnemyBarColorMode BarColorMode { get; set; } = EnemyBarColorMode.HostileOrTheme;
    public Vector4 HostileColor { get; set; } = JobPalette.HostileColor;

    // Delayed Damage Trail
    public bool ShowDamageTrail { get; set; } = true;
    public float DamageTrailSpeed { get; set; } = 4.5f;
    public Vector4 DamageTrailColor { get; set; } = new(0.94f, 0.76f, 0.42f, 0.78f);

    // Selected & Focus Indicators
    public bool ShowSelectedIndicator { get; set; } = true;
    public Vector4 SelectedIndicatorColor { get; set; } = new(1.0f, 0.94f, 0.65f, 1.0f);
    public bool ShowFocusTag { get; set; } = true;
    public Vector4 FocusTagColor { get; set; } = new(0.98f, 0.82f, 0.28f, 1.0f);

    // Enmity / Threat Slot & Tank Inversion Alert
    public bool ShowEnmitySlot { get; set; } = true;
    public bool ShowEnmityPercent { get; set; } = true;
    public bool InvertEnmityForTank { get; set; } = true;
    public bool TankLostAggroBorderAlert { get; set; } = true;
    public Vector4 ThreatTopColor { get; set; } = new(0.898f, 0.224f, 0.208f, 1.0f);
    public Vector4 ThreatHighColor { get; set; } = new(0.961f, 0.620f, 0.043f, 1.0f);
    public Vector4 ThreatMidColor { get; set; } = new(0.918f, 0.800f, 0.240f, 1.0f);
    public Vector4 ThreatLowColor { get; set; } = new(0.280f, 0.760f, 0.460f, 1.0f);
    public Vector4 TankSecureColor { get; set; } = new(0.240f, 0.740f, 0.580f, 1.0f);
    public Vector4 TankLostColor { get; set; } = new(0.950f, 0.200f, 0.220f, 1.0f);

    // Embedded Per-Row Castbar & Interruptible Alert
    public bool ShowCastBar { get; set; } = true;
    public float CastBarHeight { get; set; } = 11f;
    public Vector4 CastBarColor { get; set; } = new(0.851f, 0.541f, 0.169f, 1.0f);
    public Vector4 InterruptibleCastColor { get; set; } = new(0.960f, 0.200f, 0.260f, 1.0f);
    public bool InterruptibleBorderAlert { get; set; } = true;
    public int CastFontSize { get; set; } = 9;

    // Own DoTs & Key Raid Mitigations (up to 3 slots)
    public bool ShowStatusIcons { get; set; } = true;
    public EnemyStatusPosition StatusPosition { get; set; } = EnemyStatusPosition.RightOfBar;
    public PartyStatusIconStyle StatusIconStyle { get; set; } = PartyStatusIconStyle.NativePortrait;
    public int MaxStatusIcons { get; set; } = 3;
    public float StatusIconSize { get; set; } = 18f;
    public float StatusIconGap { get; set; } = 2f;
    public bool ShowOwnDebuffs { get; set; } = true;
    public bool ShowKeyRaidMitigations { get; set; } = true;
    public bool ShowStatusTimers { get; set; } = true;
    public bool ShowStatusTooltips { get; set; } = true;

    // Typography (Native TextNodes)
    public CastFontChoice NameFont { get; set; } = CastFontChoice.Axis;
    public int NameFontSize { get; set; } = 11;
    public Vector4 NameColor { get; set; } = Vector4.One;
    public CastFontChoice HpFont { get; set; } = CastFontChoice.MiedingerMed;
    public int HpFontSize { get; set; } = 10;
    public Vector4 HpColor { get; set; } = Vector4.One;
    public Vector4 TextOutlineColor { get; set; } = new(0f, 0f, 0f, 0.95f);
    public EnemyHpTextMode HpTextMode { get; set; } = EnemyHpTextMode.PercentOnly;
    public int MaxNameChars { get; set; } = 14;

    // Interaction
    public bool EnableInteraction { get; set; } = true;
    public bool EnableNativeContextMenu { get; set; } = true;
    public bool EnableMouseOverTarget { get; set; } = true;

    public static EnemyListConfig CreateDefault() => new();
    public static FontType ToFontType(CastFontChoice choice) => PlayerCastBarConfig.ToFontType(choice);
}
