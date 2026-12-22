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

public enum EnemyThreatIndicatorStyle
{
    MinimalStrip = 0,     // 左侧 4px 极简仇恨竖条（默认）
    NativeShapeIcon = 1,  // 游戏原生方块 / 倒三角 / 正三角 / 圆形图标
    LetterBadgeColor = 2, // A~G 编号徽章一体仇恨染色
    PercentBadge = 3,     // 传统百分比数字小槽
    Hidden = 4,           // 隐藏仇恨提示
}

public enum EnemyLetterStyle
{
    BadgeSlot = 0,    // 左侧独立 A~G 编号槽（默认）
    InlinePrefix = 1, // 名称前缀 [A]
    Hidden = 2,       // 隐藏编号
}

public enum EnemyCastBarPlacement
{
    BelowBar = 0,     // 血条下方清晰展开（默认）
    OutsideRight = 1, // 血条右侧外置大条（零行跳动）
    OutsideLeft = 2,  // 血条左侧外置大条（零行跳动）
}

public sealed class EnemyListConfig
{
    // General & Placement
    public bool Enabled { get; set; } = true;
    public bool HideVanillaEnemyList { get; set; } = true;
    public bool AnchorToVanillaHud { get; set; } = false;
    public bool FollowVanillaHudScale { get; set; } = true;
    public bool PreviewInHudLayout { get; set; } = true;
    public float NormX { get; set; } = 0.04f;
    public float NormY { get; set; } = 0.56f;
    public bool HasNormalizedPosition { get; set; } = false;

    public float OffsetX { get; set; } = 0f;
    public float OffsetY { get; set; } = 0f;
    public float X { get; set; } = 1480f;
    public float Y { get; set; } = 300f;
    public float Scale { get; set; } = 1.00f;
    public CastOverlayLayerOption OverlayLayer { get; set; } = CastOverlayLayerOption.BehindUserInterface;

    // Layout & Dimensions
    public EnemyLayoutDirection LayoutDirection { get; set; } = EnemyLayoutDirection.VerticalDown;
    public int MaxEnemies { get; set; } = 8;
    public float RowWidth { get; set; } = 200f;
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

    // Enmity / Threat Indicator & Native A~G Letters
    public EnemyThreatIndicatorStyle ThreatIndicatorStyle { get; set; } = EnemyThreatIndicatorStyle.MinimalStrip;
    public EnemyLetterStyle LetterStyle { get; set; } = EnemyLetterStyle.BadgeSlot;
    public Vector4 LetterBadgeBgColor { get; set; } = new(0.110f, 0.120f, 0.150f, 0.94f);
    public Vector4 LetterBadgeTextColor { get; set; } = new(0.960f, 0.970f, 0.990f, 1.0f);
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

    // Clear Enemy Castbar & Interruptible Alert
    public bool ShowCastBar { get; set; } = true;
    public EnemyCastBarPlacement CastBarPlacement { get; set; } = EnemyCastBarPlacement.BelowBar;
    public bool ShowCastIcon { get; set; } = true;
    public float CastBarHeight { get; set; } = 17f;
    public float CastBarOutsideWidth { get; set; } = 144f;
    public float CastBarOutsideGap { get; set; } = 4f;
    public Vector4 CastBarColor { get; set; } = new(0.851f, 0.541f, 0.169f, 1.0f);
    public Vector4 InterruptibleCastColor { get; set; } = new(0.960f, 0.200f, 0.260f, 1.0f);
    public bool InterruptibleBorderAlert { get; set; } = true;
    public int CastFontSize { get; set; } = 11;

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
    public int MaxNameChars { get; set; } = 0;

    // Interaction
    public bool EnableInteraction { get; set; } = true;
    public bool EnableNativeContextMenu { get; set; } = true;
    public bool EnableMouseOverTarget { get; set; } = true;

    public static EnemyListConfig CreateDefault() => new();
    public static FontType ToFontType(CastFontChoice choice) => PlayerCastBarConfig.ToFontType(choice);
}
