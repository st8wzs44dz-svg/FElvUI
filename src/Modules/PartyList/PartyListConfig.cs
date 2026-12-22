using System.Numerics;
using FElvUI.Core;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace FElvUI.Modules.PartyList;

public enum PartyLayoutDirection
{
    VerticalDown = 0,   // 纵向向下排列（默认，贴合原版 _PartyList）
    VerticalUp = 1,     // 纵向向上排列
    GridHorizontal = 2, // 横向网格（如 2x4 治疗方阵 / 1x8 横排）
}

public enum PartyMpBarMode
{
    HealersAndMpJobsOnly = 0, // 仅耗蓝职业显示（推荐，非耗蓝更紧凑）
    AllMembers = 1,           // 全员显示蓝条
    Hidden = 2,               // 全部隐藏
}

public enum PartyStatusPosition
{
    RightOfBar = 0,        // 血条右侧外置（默认）
    LeftOfBar = 1,         // 血条左侧外置
    InsideBottomRight = 2, // 血条内右下角
}

public enum PartyStatusIconStyle
{
    NativePortrait = 0,    // 原版 3:4 盾形比例（推荐，零裁切零变形）
    ElvSquareZoomCrop = 1, // ElvUI 中心等比方框（1:1 Cover 裁切，不压扁）
}

public enum PartyStatusTimerPosition
{
    BottomInside = 0, // 图标内底部（默认）
    Center = 1,       // 图标正中
    BelowIcon = 2,    // 图标下方（贴近原版 _PartyList）
    TopInside = 3,    // 图标内顶部
}

public enum PartyStatusStackPosition
{
    TopRight = 0,    // 右上角（默认）
    TopLeft = 1,     // 左上角
    BottomRight = 2, // 右下角
    BottomLeft = 3,  // 左下角
}

public enum PartyStatusFilterMode
{
    SmartAll = 0,                 // 智能全部（优先可驱散/无敌/复活/Debuff/减伤）
    DebuffsAndKeyMitigations = 1, // 仅有害 Debuff 与关键减伤/无敌/复活
    DispellableAndCriticalOnly = 2, // 仅可驱散 Debuff 与极危机制
}

public enum PartyPreviewMode
{
    Off = 0,
    Party4Man = 1,
    Raid8Man = 2,
}

public enum PartyHpTextMode
{
    AbbreviatedAndShield = 0, // 142.8K (+22%)
    PercentAndShield = 1,     // 100% (+22%)
    DeficitOrPercent = 2,     // 满血 100% / 掉血 -24.5K
    Hidden = 3,               // 隐藏血量文字
}

public enum PartyCastBarStyle
{
    ReplaceMpBarBottom = 0, // 复用底槽（有读条时覆盖蓝条位，默认）
    OutsideRight = 1,       // 血条右侧外置独立条
    OutsideLeft = 2,        // 血条左侧外置独立条
    MinimalOverlay = 3,     // 极简底条 + 名字位临时切换
}

public enum PartyCastBarFilterMode
{
    All = 0,             // 全部读条（默认）
    HealRaiseLbOnly = 1, // 仅治疗 / 护盾 / 复活 / 极限技
    RaiseAndLbOnly = 2,  // 仅复活与极限技
}

public sealed class PartyListConfig
{
    // General & Placement
    public bool Enabled { get; set; } = true;
    public bool HideVanillaPartyList { get; set; } = true;
    public bool AnchorToVanillaHud { get; set; } = false;
    public bool FollowVanillaHudScale { get; set; } = true;
    public bool PreviewInHudLayout { get; set; } = true;
    public float NormX { get; set; } = 0.04f;
    public float NormY { get; set; } = 0.22f;
    public bool HasNormalizedPosition { get; set; } = false;
    public bool ShowSolo { get; set; } = false;

    public float OffsetX { get; set; } = 0f;
    public float OffsetY { get; set; } = 0f;
    public float X { get; set; } = 80f;
    public float Y { get; set; } = 300f;
    public float Scale { get; set; } = 1.00f;
    public CastOverlayLayerOption OverlayLayer { get; set; } = CastOverlayLayerOption.BehindUserInterface;

    // Layout & Dimensions
    public PartyLayoutDirection LayoutDirection { get; set; } = PartyLayoutDirection.VerticalDown;
    public int GridColumns { get; set; } = 4;
    public float RowWidth { get; set; } = 178f;
    public float RowHeight { get; set; } = 30f;
    public float RowSpacing { get; set; } = 4f;
    public float ColumnSpacing { get; set; } = 6f;

    // Border & Texture
    public float BorderThickness { get; set; } = 1f;
    public Vector4 BorderColor { get; set; } = new(0f, 0f, 0f, 0.96f);
    public Vector4 BackgroundColor { get; set; } = new(0.08f, 0.085f, 0.10f, 0.88f);
    public BarTextureStyle BarTexture { get; set; } = BarTextureStyle.Smooth;

    // Member Bar Colors
    public bool DarkModeHealth { get; set; } = false;
    public Vector4 DarkHealthFillColor { get; set; } = new(0.165f, 0.178f, 0.205f, 1.0f);
    public bool UseJobColors { get; set; } = true;
    public Vector4 CustomHpColor { get; set; } = new(0.227f, 0.510f, 0.392f, 1.0f); // #3A8264
    public Vector4 DeadColor { get; set; } = JobPalette.DeadColor;
    public Vector4 RaisedColor { get; set; } = new(0.149f, 0.722f, 0.518f, 1.0f);   // #26B884
    public float OutOfZoneAlpha { get; set; } = 0.55f;

    // Selected Target Indicator
    public bool ShowSelectedIndicator { get; set; } = true;
    public Vector4 SelectedIndicatorColor { get; set; } = new(1.0f, 0.94f, 0.65f, 1.0f);

    // Left Job Icon & Enmity Slot
    public bool ShowJobIcon { get; set; } = true;
    public JobIconStyle JobIconStyle { get; set; } = JobIconStyle.FramedSquare;
    public float JobIconCrop { get; set; } = 0.11f;
    public bool ShowEnmityRank { get; set; } = true;
    public bool ShowEnmityBar { get; set; } = true;
    public Vector4 EnmityTopColor { get; set; } = new(0.898f, 0.224f, 0.208f, 1.0f);    // #E53935
    public Vector4 EnmitySecondColor { get; set; } = new(0.961f, 0.620f, 0.043f, 1.0f); // #F59E0B
    public Vector4 EnmityOtherColor { get; set; } = new(0.945f, 0.961f, 0.980f, 1.0f);  // #F1F5F9

    // Overshield + EHP
    public bool ShowShieldBar { get; set; } = true;
    public Vector4 ShieldColor { get; set; } = new(0.45f, 0.88f, 1.00f, 0.72f);
    public Vector4 ShieldEdgeColor { get; set; } = new(0.85f, 0.97f, 1.00f, 0.95f);
    public bool ShowShieldPercentInHpText { get; set; } = true;

    // Delayed Damage Trail
    public bool ShowDamageTrail { get; set; } = true;
    public float DamageTrailSpeed { get; set; } = 4.5f;
    public Vector4 DamageTrailColor { get; set; } = new(0.94f, 0.76f, 0.42f, 0.78f);

    // Slim MP Bar
    public PartyMpBarMode MpBarMode { get; set; } = PartyMpBarMode.HealersAndMpJobsOnly;
    public float MpBarHeight { get; set; } = 3f;
    public Vector4 MpColor { get; set; } = JobPalette.MpColor;

    // Teammate Castbar (default shares bottom MP slot and covers MP bar whenever casting)
    public bool ShowCastBar { get; set; } = true;
    public PartyCastBarStyle CastBarStyle { get; set; } = PartyCastBarStyle.ReplaceMpBarBottom;
    public PartyCastBarFilterMode CastBarFilter { get; set; } = PartyCastBarFilterMode.All;
    public bool CastBarSkipSelf { get; set; } = true;
    public bool CastBarShowRaiseTarget { get; set; } = true;
    public bool CastBarShowIcon { get; set; } = true;
    public bool CastBarShowTime { get; set; } = true;
    public float CastBarHeight { get; set; } = 11f;
    public float CastBarOutsideWidth { get; set; } = 118f;
    public float CastBarOutsideGap { get; set; } = 4f;
    public int CastBarFontSize { get; set; } = 9;
    public Vector4 CastBarNormalColor { get; set; } = new(0.290f, 0.561f, 0.906f, 1.0f);
    public Vector4 CastBarHealColor { get; set; } = new(0.220f, 0.780f, 0.620f, 1.0f);
    public Vector4 CastBarRaiseColor { get; set; } = new(0.160f, 0.860f, 0.520f, 1.0f);
    public Vector4 CastBarLimitBreakColor { get; set; } = new(0.980f, 0.780f, 0.220f, 1.0f);

    // Alerts (Low HP / Invuln / Walking Dead / Dispellable)
    public bool EnableLowHpAlert { get; set; } = true;
    public float LowHpThresholdPct { get; set; } = 30f;
    public Vector4 LowHpBorderColor { get; set; } = new(0.95f, 0.22f, 0.22f, 1.0f);
    public bool EnableInvulnHighlight { get; set; } = true;
    public Vector4 InvulnBorderColor { get; set; } = new(0.98f, 0.82f, 0.28f, 1.0f);
    public Vector4 WalkingDeadBorderColor { get; set; } = new(0.96f, 0.25f, 0.65f, 1.0f);
    public bool EnableDispellableRowHighlight { get; set; } = true;
    public Vector4 DispellableHighlightColor { get; set; } = new(0.220f, 0.910f, 1.00f, 1.0f); // #38E8FF

    // Status Icons (up to 6 per row)
    public bool ShowStatusIcons { get; set; } = true;
    public PartyStatusPosition StatusPosition { get; set; } = PartyStatusPosition.RightOfBar;
    public PartyStatusIconStyle StatusIconStyle { get; set; } = PartyStatusIconStyle.NativePortrait;
    public PartyStatusFilterMode StatusFilter { get; set; } = PartyStatusFilterMode.SmartAll;
    public int MaxStatusIcons { get; set; } = 5;
    public float StatusIconSize { get; set; } = 20f;
    public float StatusIconGap { get; set; } = 2f;
    public bool ShowStatusTimers { get; set; } = true;
    public CastFontChoice StatusTimerFont { get; set; } = CastFontChoice.MiedingerMed;
    public int StatusTimerFontSize { get; set; } = 9;
    public Vector4 StatusTimerColor { get; set; } = Vector4.One;
    public Vector4 StatusTimerOutlineColor { get; set; } = new(0f, 0f, 0f, 0.98f);
    public bool StatusTimerUseLowWarningColor { get; set; } = false;
    public float StatusTimerLowWarningThreshold { get; set; } = 5f;
    public Vector4 StatusTimerLowWarningColor { get; set; } = new(1.0f, 0.35f, 0.25f, 1.0f);
    public float StatusTimerDecimalThreshold { get; set; } = 10f;
    public PartyStatusTimerPosition StatusTimerPosition { get; set; } = PartyStatusTimerPosition.BottomInside;
    public float StatusTimerOffsetX { get; set; } = 0f;
    public float StatusTimerOffsetY { get; set; } = 0f;

    public bool ShowStatusStacks { get; set; } = false;
    public CastFontChoice StatusStackFont { get; set; } = CastFontChoice.MiedingerMed;
    public int StatusStackFontSize { get; set; } = 8;
    public Vector4 StatusStackColor { get; set; } = new(1f, 0.92f, 0.45f, 1f);
    public Vector4 StatusStackOutlineColor { get; set; } = new(0f, 0f, 0f, 0.98f);
    public PartyStatusStackPosition StatusStackPosition { get; set; } = PartyStatusStackPosition.TopRight;
    public float StatusStackOffsetX { get; set; } = 0f;
    public float StatusStackOffsetY { get; set; } = 0f;

    public bool ShowStatusTooltips { get; set; } = true;

    // Typography (Native TextNodes)
    public CastFontChoice NameFont { get; set; } = CastFontChoice.Axis;
    public int NameFontSize { get; set; } = 12;
    public Vector4 NameColor { get; set; } = Vector4.One;
    public CastFontChoice HpFont { get; set; } = CastFontChoice.MiedingerMed;
    public int HpFontSize { get; set; } = 11;
    public Vector4 HpColor { get; set; } = Vector4.One;
    public Vector4 TextOutlineColor { get; set; } = new(0f, 0f, 0f, 0.95f);
    public PartyHpTextMode HpTextMode { get; set; } = PartyHpTextMode.AbbreviatedAndShield;
    public int MaxNameChars { get; set; } = 0;

    // Interaction
    public bool EnableInteraction { get; set; } = true;
    public bool EnableNativeContextMenu { get; set; } = true;
    public bool EnableMouseOverTarget { get; set; } = true;

    public static PartyListConfig CreateDefault() => new();
    public static FontType ToFontType(CastFontChoice choice) => PlayerCastBarConfig.ToFontType(choice);
}
