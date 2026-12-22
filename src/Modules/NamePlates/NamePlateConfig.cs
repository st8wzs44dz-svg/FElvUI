using System.Numerics;
using FElvUI.Core;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace FElvUI.Modules.NamePlates;

public enum NamePlateColorMode
{
    EnmitySmart = 0, // 仇恨智能染色（坦克稳仇/丢仇，DPS OT 警示）
    HostileFlat = 1, // 统一敌对色 / 暗黑血条模式
}

public enum NamePlateLayoutStyle
{
    FloatingHeader = 0,  // 悬浮双端对齐（默认：左名+特殊编号 / 右血量，图标左对齐，干净血条）
    CenteredClassic = 1, // 居中经典（居中名 + 血条内文字 + 居中图标）
}

public enum NamePlateHpTextMode
{
    Percent = 0,              // 38%
    ValueAndPercent = 1,      // 1.4M | 38%
    ShortValue = 2,           // 1.4M
    Hidden = 3,               // 隐藏
    ValueAndPercentParen = 4, // 120M (84%)
}

public enum NamePlatePreviewMode
{
    Off = 0,
    BossAndAdd = 1,
}

public enum FriendlyNamePlateStyle
{
    NameOnlySmartBar = 0, // ElvUI 纯名极简 + 掉血自动浮现细条（默认推荐）
    AlwaysCompactBar = 1, // 常驻极简小血条（治疗模式）
    NameOnly = 2,         // 始终纯名定位（无血条）
    IconOnly = 3,         // 极简职业徽章（仅职业图标）
}

public enum FriendlyNameFormat
{
    PlayerName = 0,   // 玩家名（去除称号与部队）
    JobNameCn = 1,    // 中文职业名（如：骑士 / 贤者）
    JobAbbrev = 2,    // 英文缩写（如：PLD / SGE）
    PlayerAndJob = 3, // 玩家名 [缩写]
}

public sealed class NamePlateConfig
{
    // General & Scope
    public bool Enabled { get; set; } = true;
    public bool OnlyInCombat { get; set; } = true;
    public bool EnableEnemyPlates { get; set; } = true;
    public bool EnablePvpEnemyPlates { get; set; } = true;
    public bool EnableFriendlyPartyPlates { get; set; } = true;
    public bool FriendlyIncludeSelf { get; set; } = true;
    public bool FriendlyOnlyWhenInjured { get; set; } = false;
    public bool HideVanillaReplacedVisuals { get; set; } = true;
    public bool KeepVanillaHeadMarkers { get; set; } = true;
    public int MaxPlates { get; set; } = 20;
    public float MaxDistance { get; set; } = 55f;

    // Friendly Party NamePlates (ElvUI-inspired)
    public FriendlyNamePlateStyle FriendlyStyle { get; set; } = FriendlyNamePlateStyle.NameOnlySmartBar;
    public float FriendlySmartBarThresholdPct { get; set; } = 98f;
    public FriendlyNameFormat FriendlyNameFormat { get; set; } = FriendlyNameFormat.PlayerName;
    public float FriendlyWidth { get; set; } = 116f;
    public float FriendlyHeight { get; set; } = 7f;
    public float FriendlyScale { get; set; } = 1.00f;
    public float SelfScale { get; set; } = 1.00f;
    public float FriendlyTargetScaleMultiplier { get; set; } = 1.06f;
    public int FriendlyNameFontSize { get; set; } = 14;
    public float FriendlyAlpha { get; set; } = 0.92f;
    public bool FriendlyUseJobColor { get; set; } = true;
    public bool FriendlyShowJobIcon { get; set; } = true;
    public JobIconStyle FriendlyJobIconStyle { get; set; } = JobIconStyle.FramedSquare;
    public float FriendlyJobIconSize { get; set; } = 20f;
    public bool FriendlyShowShieldBar { get; set; } = true;
    public Vector4 FriendlyShieldColor { get; set; } = new(0.45f, 0.88f, 1.00f, 0.72f);
    public bool FriendlyShowDead { get; set; } = true;
    public bool FriendlyShowDispellable { get; set; } = true;
    public Vector4 FriendlyDispellableColor { get; set; } = new(0.220f, 0.910f, 1.00f, 1.0f);
    public bool FriendlyShowInvulnAlert { get; set; } = true;
    public Vector4 FriendlyInvulnColor { get; set; } = new(0.98f, 0.82f, 0.28f, 1.0f);
    public Vector4 FriendlyWalkingDeadColor { get; set; } = new(0.96f, 0.25f, 0.65f, 1.0f);

    // Dimensions, Scaling & Target Focus
    public NamePlateLayoutStyle LayoutStyle { get; set; } = NamePlateLayoutStyle.FloatingHeader;
    public float Width { get; set; } = 140f;
    public float Height { get; set; } = 10f;
    public float OffsetY { get; set; } = 0f;
    public float Scale { get; set; } = 1.00f;
    public bool FollowVanillaScale { get; set; } = true;
    public float BossScaleMultiplier { get; set; } = 1.08f;
    public float TargetScaleMultiplier { get; set; } = 1.08f;
    public float NonTargetAlpha { get; set; } = 0.68f;
    public bool ShowTargetArrows { get; set; } = false;
    public float BorderThickness { get; set; } = 1.0f;
    public Vector4 BorderColor { get; set; } = new(0f, 0f, 0f, 0.96f);
    public Vector4 TargetBorderColor { get; set; } = new(0.95f, 0.97f, 1.0f, 1.0f);
    public Vector4 FocusBorderColor { get; set; } = new(0.98f, 0.82f, 0.28f, 1.0f);
    public Vector4 BackgroundColor { get; set; } = new(0.07f, 0.08f, 0.10f, 0.90f);

    // Positioning & Anti-Overlap
    public bool ClampTargetToScreenTop { get; set; } = true;
    public float TopClampMargin { get; set; } = 52f;
    public bool EnableAntiOverlap { get; set; } = true;
    public float AntiOverlapPadding { get; set; } = 4f;

    // Bar Visuals, Dark Mode & Enmity Coloring
    public BarTextureStyle BarTexture { get; set; } = BarTextureStyle.Minimalist;
    public bool DarkModeHealth { get; set; } = false;
    public Vector4 DarkHealthFillColor { get; set; } = new(0.165f, 0.180f, 0.215f, 1.0f);
    public NamePlateColorMode ColorMode { get; set; } = NamePlateColorMode.EnmitySmart;
    public Vector4 HostileColor { get; set; } = new(0.780f, 0.240f, 0.240f, 1.0f);
    public Vector4 FriendlyColor { get; set; } = new(0.280f, 0.740f, 0.480f, 1.0f);
    public bool InvertEnmityForTank { get; set; } = true;
    public Vector4 TankSecureColor { get; set; } = new(0.240f, 0.740f, 0.580f, 1.0f);
    public Vector4 TankLostColor { get; set; } = new(0.950f, 0.200f, 0.220f, 1.0f);
    public Vector4 ThreatTopColor { get; set; } = new(0.900f, 0.220f, 0.210f, 1.0f);
    public Vector4 ThreatHighColor { get; set; } = new(0.960f, 0.620f, 0.040f, 1.0f);
    public Vector4 ThreatMidColor { get; set; } = new(0.920f, 0.800f, 0.240f, 1.0f);
    public bool ShowDamageTrail { get; set; } = true;
    public float DamageTrailSpeed { get; set; } = 4.5f;
    public Vector4 DamageTrailColor { get; set; } = new(0.940f, 0.760f, 0.420f, 0.78f);
    public bool ShowExecuteMarker { get; set; } = true;
    public float ExecuteThresholdPercent { get; set; } = 20f;
    public Vector4 ExecuteMarkerColor { get; set; } = new(1.00f, 0.880f, 0.350f, 0.92f);

    // Typography
    public bool ShowName { get; set; } = true;
    public bool ShowNameIcon { get; set; } = true;
    public bool ShowLevel { get; set; } = false;
    public bool ShowTargetLetter { get; set; } = true;
    public CastFontChoice NameFont { get; set; } = CastFontChoice.Axis;
    public int NameFontSize { get; set; } = 14;
    public Vector4 NameColor { get; set; } = Vector4.One;
    public NamePlateHpTextMode HpTextMode { get; set; } = NamePlateHpTextMode.ValueAndPercentParen;
    public CastFontChoice HpFont { get; set; } = CastFontChoice.MiedingerMed;
    public int HpFontSize { get; set; } = 10;
    public Vector4 HpColor { get; set; } = Vector4.One;
    public Vector4 TextOutlineColor { get; set; } = new(0f, 0f, 0f, 0.96f);

    // Per-Mob Overhead Castbar
    public bool ShowCastBar { get; set; } = true;
    public bool HideVanillaTargetCastBar { get; set; } = true;
    public bool HideVanillaHudTargetCastBar { get; set; } = false;
    public float CastBarHeight { get; set; } = 10f;
    public float CastBarGap { get; set; } = 2f;
    public bool ShowCastIcon { get; set; } = true;
    public Vector4 CastBarColor { get; set; } = new(0.850f, 0.540f, 0.170f, 1.0f);
    public Vector4 InterruptibleCastColor { get; set; } = new(0.960f, 0.200f, 0.260f, 1.0f);
    public bool InterruptiblePulseAlert { get; set; } = true;
    public int CastFontSize { get; set; } = 10;

    // Overhead Status Icons (Own DoTs & Key Raid Mitigations)
    public bool ShowStatusIcons { get; set; } = true;
    public int MaxStatusIcons { get; set; } = 4;
    public float StatusIconSize { get; set; } = 18f;
    public float StatusIconGap { get; set; } = 2f;
    public PartyStatusIconStyle StatusIconStyle { get; set; } = PartyStatusIconStyle.NativePortrait;
    public bool ShowOwnDebuffs { get; set; } = true;
    public bool ShowKeyRaidMitigations { get; set; } = true;
    public bool ShowStatusTimers { get; set; } = true;

    public static NamePlateConfig CreateDefault() => new();
    public static FontType ToFontType(CastFontChoice choice) => PlayerCastBarConfig.ToFontType(choice);
}
