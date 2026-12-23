using System.Reflection; using Dalamud.Configuration; using FElvUI.Modules.EnemyList; using FElvUI.Modules.NamePlates; using FElvUI.Modules.PartyList; using
FElvUI.Modules.PlayerCastBar; using FElvUI.Modules.TargetCastBar; using FElvUI.Modules.UnitFrames; using Newtonsoft.Json; using Newtonsoft.Json.Linq;
namespace FElvUI
{
    public sealed class GlobalThemeConfig : CfgBase {
        public GlobalThemePreset ActivePreset = GlobalThemePreset.ClassicElvUi; public BarTextureStyle DefaultBarTexture; public JobColorScheme JobColorScheme;
        public JobIconStyle JobIconStyle; public bool DarkModeHealth, ApplyBorderThicknessOnPreset = true, UseModernSettingsStyle = true, HideInCutscenes =
        true; public Vector4 DarkHealthFillColor = V(.165f, .178f, .205f); public float DefaultBorderThickness = 1f; public CastFontChoice DefaultNameFont,
        DefaultNumberFont = CastFontChoice.MiedingerMed; }
    public sealed class Configuration : IPluginConfiguration {
        public int Version { get; set; } = 17; public bool Enabled = true, UnlockDragging; public string ActivePresetName = "默认预设"; public List<UserPresetEntry>
        Presets = []; public GlobalThemeConfig Theme = new(); public PlayerCastBarConfig PlayerCastBar = new(); public TargetCastBarConfig TargetCastBar =
        new(); public UnitFrameConfig PlayerFrame = UnitFrameConfig.CreatePlayerDefault(); public UnitFrameConfig TargetFrame =
        UnitFrameConfig.CreateTargetDefault(); public UnitFrameConfig FocusFrame = UnitFrameConfig.CreateFocusDefault(); public PartyListConfig PartyList =
        new(); public EnemyListConfig EnemyList = new(); public NamePlateConfig NamePlates = new(); [JsonExtensionData] public Dictionary<string, JToken>?
        ExtensionData; } }
namespace FElvUI.Core
{
    public enum BarTextureStyle { Smooth, Flat, Glossy, Minimalist, LeadingSheen, GlassFrost, SilkBevel, TechStripe }
    public enum JobColorScheme { Standard, NordicSoft }
    public enum JobIconStyle { FramedSquare, GlowingTransparent }
    public enum GlobalThemePreset { ObsidianRaid, FrostedGlass, EorzeaGold, NeonTactical, NordicMatte, ClassicElvUi }
    [Flags] public enum PresetScopeMask { None = 0, Theme = 1, PlayerCastBar = 2, TargetCastBar = 4, PlayerFrame = 8, TargetFrame = 16, FocusFrame = 32,
    PartyList = 64, EnemyList = 128, NamePlates = 256, ModulePositions = 512, AllStyles = 511, All = 1023, }
    public sealed class PresetPayload {
        public GlobalThemeConfig? Theme; public PlayerCastBarConfig? PlayerCastBar; public TargetCastBarConfig? TargetCastBar; public UnitFrameConfig?
        PlayerFrame, TargetFrame, FocusFrame; public PartyListConfig? PartyList; public EnemyListConfig? EnemyList; public NamePlateConfig? NamePlates; }
    public sealed class UserPresetEntry {
        public string Name = "默认预设", Description = ""; public DateTime UpdatedAtUtc = DateTime.UtcNow; public PresetPayload Data = new(); }
    public sealed class PresetShareEnvelope {
        public int FormatVersion = 1; public string PluginVersion = "2.1.0", Name = "未命名预设", Description = ""; public DateTime CreatedAtUtc = DateTime.UtcNow;
        public PresetScopeMask Scope = PresetScopeMask.All; public PresetPayload Payload = new(); }
    public abstract class CfgBase {
        protected static Vector4 V(float r, float g, float b, float a = 1f) => new(r, g, b, a); }
    public abstract class HudPosConfig : CfgBase {
        public bool Enabled = true, AnchorToVanillaHud, FollowVanillaHudScale = true, PreviewInHudLayout = true; public bool HasNormalizedPosition; public float
        Scale = 1f, BorderThickness = 1f, NormX = .5f, NormY = .72f, OffsetX, OffsetY, X = 820f, Y = 820f; public Vector4 BorderColor = V(0, 0, 0, .96f),
        BackgroundColor = V(.08f, .085f, .1f, .88f); public BarTextureStyle BarTexture; public CastOverlayLayerOption OverlayLayer; }
    public abstract class CastBarConfigBase : HudPosConfig {
        public bool HideVanillaCastBar = true, HideIconWhenMissing = true, ShowSpark = true, ShowSpellName = true; public bool ShowCastTime = true,
        ShowInterruptedState = true; public float Width = 280f, Height = 26f, IconSize, IconGap, IconCrop = .08f, SparkWidth = 14f; public float
        SpellNameOffsetX, SpellNameOffsetY, CastTimeOffsetX, CastTimeOffsetY; public float InterruptedHoldSec = .35f, InterruptedFadeSec = .45f,
        CompletedFadeSec = .15f; public int TimeDecimals = 1, SpellNameFontSize = 13, CastTimeFontSize = 13; public string InterruptedText = "已中断"; public
        CastIconPosition IconPosition; public CastTimeFormat TimeFormat; public CastFontChoice SpellNameFont, CastTimeFont = CastFontChoice.MiedingerMed; public
        Vector4 InterruptedColor = V(.761f, .153f, .153f), CompletedColor = V(.239f, .722f, .42f); public Vector4 SparkColor = V(1, 1, 1, .95f), SpellNameColor
        = Vector4.One, CastTimeColor = Vector4.One; public Vector4 SpellNameOutlineColor = V(0, 0, 0, .95f), CastTimeOutlineColor = V(0, 0, 0, .95f); }
    public abstract class HealthStyleConfig : HudPosConfig {
        public bool DarkModeHealth, ShowDamageTrail = true; public float DamageTrailSpeed = 4.5f; public CastFontChoice NameFont, HpFont =
        CastFontChoice.MiedingerMed; public Vector4 DarkHealthFillColor = V(.165f, .178f, .205f), DamageTrailColor = V(.94f, .76f, .42f, .78f); public Vector4
        NameColor = Vector4.One, HpColor = Vector4.One; }
    public abstract class ShieldAlertConfig : HealthStyleConfig {
        public bool ShowShieldBar = true, ShowShieldPercentInHpText = true, EnableLowHpAlert = true, EnableInvulnHighlight = true; public bool EnableInteraction
        = true, EnableNativeContextMenu = true, EnableMouseOverTarget = true; public float LowHpThresholdPct = 30f; public Vector4 MpColor = JobPalette.MpColor,
        ShieldColor = V(.45f, .88f, 1, .72f), ShieldEdgeColor = V(.85f, .97f, 1, .95f); public Vector4 LowHpBorderColor = V(.95f, .22f, .22f), InvulnBorderColor
        = V(.98f, .82f, .28f); public Vector4 WalkingDeadBorderColor = V(.96f, .25f, .65f); }
    public abstract class StatusBarConfigBase : HealthStyleConfig {
        public bool ShowStatusIcons = true, ShowStatusTimers = true, InvertEnmityForTank = true; public float StatusIconSize = 18f, StatusIconGap = 2f; public
        int MaxStatusIcons = 3; public PartyStatusIconStyle StatusIconStyle; public Vector4 TextOutlineColor = V(0, 0, 0, .95f); }
    public abstract class ThreatCastConfig : StatusBarConfigBase {
        public bool ShowCastBar = true, ShowCastIcon = true, ShowOwnDebuffs = true, ShowKeyRaidMitigations = true; public Vector4 TankSecureColor = V(.24f,
        .74f, .58f), TankLostColor = V(.95f, .2f, .22f); public Vector4 InterruptibleCastColor = V(.96f, .2f, .26f); }
    internal static class ConfigSanitizer {
        public static uint Epoch = 1; public static void Bump() { unchecked { if (++Epoch == 0) Epoch = 1; } }
        private sealed record Rule(FieldInfo F, float Mn, float Mx, float Df, Vector4 Dv, int Mi);
        private static readonly Dictionary<Type, Rule[]> Rc = new(); private static readonly FieldInfo[] Cf = Array.FindAll(typeof(Configuration).GetFields(), f
        => f.FieldType.IsSubclassOf(typeof(CfgBase))); public static bool Migrate(Configuration c) { Ensure(c); bool m = false; if (c.Version < 17) { var p =
        ThemePresetCatalog.GetPreset(c.Theme.ActivePreset); if (c.Version < 8) ThemePresetCatalog.ApplyToNamePlates(c.NamePlates, p, true); if (c.Version < 15)
        ThemePresetCatalog.ApplyToTargetCastBar(c.TargetCastBar, p, true); foreach (var f in Cf) if (f.GetValue(c) is HudPosConfig x && x is not
        NamePlateConfig) x.AnchorToVanillaHud = x.HasNormalizedPosition = false; c.Version = 17; m = true; } Sanitize(c); return m; } private static void
        Ensure(Configuration c) { c.Presets ??= []; c.PlayerFrame ??= UnitFrameConfig.CreatePlayerDefault(); c.TargetFrame ??=
        UnitFrameConfig.CreateTargetDefault(); c.FocusFrame ??= UnitFrameConfig.CreateFocusDefault(); foreach (var f in Cf) if (f.GetValue(c) == null)
        f.SetValue(c, Activator.CreateInstance(f.FieldType)); } public static void Sanitize(Configuration c) { Ensure(c); if
        (string.IsNullOrWhiteSpace(c.ActivePresetName)) c.ActivePresetName = "默认预设"; foreach (var f in Cf) Clean(f.GetValue(c)!);
        c.PlayerCastBar.ChannelingStatusIds = Dedup(c.PlayerCastBar.ChannelingStatusIds ?? PlayerCastBarConfig.CreateDefaultChannelingStatuses()); foreach (var
        u in new[] { c.PlayerFrame, c.TargetFrame, c.FocusFrame }) u.ThresholdTickPercents = DedupTicks(u.ThresholdTickPercents); foreach (var p in c.Presets) {
        if (p?.Data?.PlayerCastBar != null) p.Data.PlayerCastBar.ChannelingStatusIds = Dedup(p.Data.PlayerCastBar.ChannelingStatusIds); foreach (var u in new[]
        { p?.Data?.PlayerFrame, p?.Data?.TargetFrame, p?.Data?.FocusFrame }) if (u != null) u.ThresholdTickPercents = DedupTicks(u.ThresholdTickPercents); }
        Bump(); } private static List<uint> Dedup(List<uint>? src) { if (src == null) return []; var res = new List<uint>(src.Count); foreach (var x in src) if
        (!res.Contains(x)) res.Add(x); return res; } private static List<float> DedupTicks(List<float>? src) { if (src == null) return []; var res = new
        List<float>(src.Count); foreach (var x in src) { float v = Fmt.Clamp(x, 2f, 98f, 20f); if (!res.Contains(v)) res.Add(v); } return res; } private static
        void Clean(object o) { var t = o.GetType(); if (!Rc.TryGetValue(t, out var rs)) { var def = Activator.CreateInstance(t)!; var ls = new List<Rule>();
        foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance)) { if (f.IsInitOnly || f.IsLiteral) continue; string n = f.Name; if
        (f.FieldType == typeof(float)) { var (mn, mx) = n is "NormX" or "NormY" ? (.01f, .99f) : n.Contains("Scale") ? (.35f, 3f) : n.Contains("Offset") ?
        (-2000f, 2000f) : n is "X" or "Y" ? (-4000f, 8000f) : (0f, 2000f); ls.Add(new(f, mn, mx, (float)f.GetValue(def)!, default, 0)); } else if (f.FieldType
        == typeof(Vector4)) ls.Add(new(f, 0, 1, 0, (Vector4)f.GetValue(def)!, 0)); else if (f.FieldType == typeof(int)) ls.Add(new(f, 0, 0, 0, default, 200));
        else if (f.FieldType == typeof(string)) ls.Add(new(f, 0, 0, 0, default, -1)); } Rc[t] = rs = [.. ls]; } foreach (var r in rs) { var ft = r.F.FieldType;
        if (ft == typeof(float)) r.F.SetValue(o, Fmt.Clamp((float)r.F.GetValue(o)!, r.Mn, r.Mx, r.Df)); else if (ft == typeof(Vector4)) r.F.SetValue(o,
        Fmt.Vec4((Vector4)r.F.GetValue(o)!, r.Dv)); else if (ft == typeof(int)) r.F.SetValue(o, Math.Clamp((int)r.F.GetValue(o)!, 0, r.Mi)); else if
        (r.F.GetValue(o) == null) r.F.SetValue(o, ""); } } } }
namespace FElvUI.Modules.PlayerCastBar
{
    public enum CastIconPosition { Left, Right, Hidden }
    public enum CastTimeFormat { ElapsedSlashTotal, Remaining, RemainingSlashTotal, Elapsed, Percent }
    public enum LatencySourceMode { AutoMeasured, ManualFixed }
    public enum CastOverlayLayerOption { BehindUserInterface, AboveUserInterface }
    public enum CastFontChoice { Axis, MiedingerMed, Miedinger, TrumpGothic, Jupiter, JupiterLarge }
    public sealed class PlayerCastBarConfig : CastBarConfigBase {
        public bool UseJobColor, ShowSlidecastMarker = true, RecolorInSlidecastWindow, ShowLatencyZone = true; public bool ShowLatencyText = true,
        EnableChannelingSupport = true; public float SlidecastWindowMs = 500f, SlidecastTickWidth = 2f, ManualLatencyMs = 60f, MaxLatencyZoneRatio = .45f;
        public int LatencyFontSize = 11; public LatencySourceMode LatencyMode; public Vector4 NormalCastColor = V(.851f, .541f, .169f), ChannelCastColor =
        V(.329f, .361f, .878f); public Vector4 SlidecastReadyColor = V(.922f, .706f, .231f), SlidecastTickColor = V(1, 1, 1, .92f); public Vector4
        LatencyZoneColor = V(.863f, .149f, .149f, .68f), LatencyTextColor = V(1, .353f, .353f); [JsonProperty(ObjectCreationHandling =
        ObjectCreationHandling.Replace)] public List<uint> ChannelingStatusIds = CreateDefaultChannelingStatuses(); public static List<uint>
        CreateDefaultChannelingStatuses() => [1175, 848, 1205, 1231, 1827, 1186, 2502]; public static readonly string[] FontChoiceLabels = ["游戏字体", "数字中粗",
        "数字常规", "标题窄体", "衬线艺术", "大号衬线"]; } }
namespace FElvUI.Modules.TargetCastBar
{
    public sealed class TargetCastBarConfig : CastBarConfigBase {
        public bool ShowFriendlyTargetCasts = true, SkipSelfTarget = true, ShowCastTarget = true; public bool ShowInterruptibleTag = true,
        InterruptiblePulseAlert = true; public Vector4 EnemyCastColor = V(.851f, .541f, .169f), InterruptibleCastColor = V(.941f, .2f, .24f); public Vector4
        FriendlyCastColor = V(.24f, .72f, .54f); public TargetCastBarConfig() { NormX = .5f; NormY = .18f; X = 810f; Y = 260f; Height = 24f; TimeFormat =
        CastTimeFormat.RemainingSlashTotal; InterruptedFadeSec = .4f; } } }
namespace FElvUI.Modules.UnitFrames
{
    public enum UnitFrameKind { Player, Target, FocusTarget }
    public enum UnitNamePosition { FloatingTop, InsideBar }
    public enum UnitHpTextFormat { CurrentAndPercent, AbbreviatedAndPercent, PercentOnly, CurrentAndMax, CurrentOnly }
    public enum TargetVanillaAnchorMode { AutoDetect, SplitMainTarget, CombinedTargetInfo }
    public sealed class UnitFrameConfig : ShieldAlertConfig {
        public bool HideVanillaHud = true, UseJobColorForPlayers = true, ShowResourceBar = true, AutoCollapseNonMpJobs = true; public bool ShowResourceText,
        ShowName = true, ShowEnemyIcon = true, ShowLevelAndJob = true, ShowHpText = true; public bool ShowDistance, ShowTargetOfTarget, ShowThresholdTicks,
        ShowEmbeddedCastBar, ShowOutOfCombat = true; public float Width = 250f, Height = 28f, ResourceBarHeight = 5f, DistanceAlertYalms = 25f; public float
        TotWidth = 108f, TotHeight = 14f, EmbeddedCastBarHeight = 7f; public int NameFontSize = 13, HpFontSize = 13, PercentDecimals; public
        TargetVanillaAnchorMode TargetAnchorMode; public UnitNamePosition NamePosition; public UnitHpTextFormat HpTextFormat;
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<float> ThresholdTickPercents = [20f]; public Vector4
        CustomPlayerColor = V(.227f, .51f, .392f), HostileColor = JobPalette.HostileColor; public Vector4 NeutralColor = JobPalette.NeutralColor,
        FriendlyNpcColor = JobPalette.FriendlyColor; public Vector4 DeadColor = JobPalette.DeadColor, GpColor = JobPalette.GpColor, CpColor =
        JobPalette.CpColor; public Vector4 NameOutlineColor = V(0, 0, 0, .95f), HpOutlineColor = V(0, 0, 0, .95f); public Vector4 DistanceNormalColor = V(.86f,
        .9f, .96f, .95f), DistanceOutOfRangeColor = V(1, .36f, .36f); public Vector4 ThresholdTickColor = V(1, 1, 1, .75f), EmbeddedCastBarColor = V(.851f,
        .541f, .169f); public Vector4 EmbeddedCastInterruptibleColor = V(.91f, .29f, .29f); public UnitFrameConfig() { NormX = .36f; NormY = .68f; X = 560f; Y =
        780f; } public void CopyLayoutAndTypographyFrom(UnitFrameConfig s) { Width = s.Width; Height = s.Height; Scale = s.Scale; BorderThickness =
        s.BorderThickness; FollowVanillaHudScale = s.FollowVanillaHudScale; ShowResourceBar = s.ShowResourceBar; ResourceBarHeight = s.ResourceBarHeight;
        AutoCollapseNonMpJobs = s.AutoCollapseNonMpJobs; NamePosition = s.NamePosition; ShowLevelAndJob = s.ShowLevelAndJob; NameFont = s.NameFont; NameFontSize
        = s.NameFontSize; HpFont = s.HpFont; HpFontSize = s.HpFontSize; HpTextFormat = s.HpTextFormat; PercentDecimals = s.PercentDecimals;
        ShowShieldPercentInHpText = s.ShowShieldPercentInHpText; OverlayLayer = s.OverlayLayer; } public static UnitFrameConfig CreatePlayerDefault() => new() {
        Width = 260, ShowEnemyIcon = false, HpTextFormat = UnitHpTextFormat.AbbreviatedAndPercent, PercentDecimals = 1, ThresholdTickPercents = [] }; public
        static UnitFrameConfig CreateTargetDefault() => new() { NormX = .64f, X = 1110, Width = 260, ShowResourceBar = false, ShowDistance = true,
        ShowTargetOfTarget = true, HpTextFormat = UnitHpTextFormat.AbbreviatedAndPercent, PercentDecimals = 1, ShowThresholdTicks = true }; public static
        UnitFrameConfig CreateFocusDefault() => new() { NormX = .76f, NormY = .44f, X = 1140, Y = 660, Width = 210, Height = 22, NameFontSize = 12, HpFontSize =
        12, ShowResourceBar = false, ResourceBarHeight = 4, HpTextFormat = UnitHpTextFormat.PercentOnly, PercentDecimals = 1, ThresholdTickPercents = [],
        ShowEmbeddedCastBar = true }; public static UnitFrameConfig CreateDefaultForKind(UnitFrameKind k) => k == UnitFrameKind.Target ? CreateTargetDefault() :
        k == UnitFrameKind.FocusTarget ? CreateFocusDefault() : CreatePlayerDefault(); } }
namespace FElvUI.Modules.PartyList
{
    public enum PartyLayoutDirection { VerticalDown, VerticalUp, GridHorizontal }
    public enum PartyMpBarMode { HealersAndMpJobsOnly, AllMembers, Hidden }
    public enum PartyStatusPosition { RightOfBar, LeftOfBar, InsideBottomRight }
    public enum PartyStatusIconStyle { NativePortrait, ElvSquareZoomCrop }
    public enum PartyStatusTimerPosition { BottomInside, Center, BelowIcon, TopInside }
    public enum PartyStatusStackPosition { TopRight, TopLeft, BottomRight, BottomLeft }
    public enum PartyStatusFilterMode { SmartAll, DebuffsAndKeyMitigations, DispellableAndCriticalOnly }
    public enum PartyHpTextMode { AbbreviatedAndShield, PercentAndShield, DeficitOrPercent, Hidden }
    public enum PartyCastBarStyle { ReplaceMpBarBottom, OutsideRight, OutsideLeft, MinimalOverlay }
    public enum PartyCastBarFilterMode { All, HealRaiseLbOnly, RaiseAndLbOnly }
    public sealed class PartyListConfig : ShieldAlertConfig {
        public bool HideVanillaPartyList = true, ShowSolo, UseJobColors = true, ShowSelectedIndicator = true, ShowJobIcon = true; public bool ShowEnmityRank =
        true, ShowEnmityBar = true, ShowCastBar = true, CastBarSkipSelf = true; public bool CastBarShowRaiseTarget = true, CastBarShowIcon = true,
        CastBarShowTime = true, EnableDispellableRowHighlight = true; public bool ShowStatusIcons = true, ShowStatusTimers = true, InvertEnmityForTank = true,
        StatusTimerUseLowWarningColor; public bool ShowStatusStacks, ShowStatusTooltips = true; public int GridColumns = 4, CastBarFontSize = 9,
        StatusTimerFontSize = 9, StatusStackFontSize = 8; public int NameFontSize = 12, HpFontSize = 11, MaxNameChars, MaxStatusIcons = 5; public float RowWidth
        = 178f, RowHeight = 30f, RowSpacing = 4f, ColumnSpacing = 6f, OutOfZoneAlpha = .55f; public float JobIconCrop = .11f, MpBarHeight = 3f, CastBarHeight =
        11f, CastBarOutsideWidth = 118f, CastBarOutsideGap = 4f; public float StatusIconSize = 20f, StatusIconGap = 2f, StatusTimerLowWarningThreshold = 5f,
        StatusTimerDecimalThreshold = 10f; public float StatusTimerOffsetX, StatusTimerOffsetY, StatusStackOffsetX, StatusStackOffsetY; public
        PartyLayoutDirection LayoutDirection; public JobIconStyle JobIconStyle; public PartyMpBarMode MpBarMode; public PartyCastBarStyle CastBarStyle; public
        PartyCastBarFilterMode CastBarFilter; public PartyStatusPosition StatusPosition; public PartyStatusIconStyle StatusIconStyle; public
        PartyStatusFilterMode StatusFilter; public CastFontChoice StatusTimerFont = CastFontChoice.MiedingerMed, StatusStackFont = CastFontChoice.MiedingerMed;
        public PartyStatusTimerPosition StatusTimerPosition; public PartyStatusStackPosition StatusStackPosition; public PartyHpTextMode HpTextMode; public
        Vector4 TextOutlineColor = V(0, 0, 0, .95f), CustomHpColor = V(.227f, .51f, .392f), DeadColor = JobPalette.DeadColor; public Vector4 RaisedColor =
        V(.149f, .722f, .518f), SelectedIndicatorColor = V(1, .94f, .65f); public Vector4 EnmityTopColor = V(.898f, .224f, .208f), EnmitySecondColor = V(.961f,
        .62f, .043f); public Vector4 EnmityOtherColor = V(.945f, .961f, .98f), CastBarNormalColor = V(.29f, .561f, .906f); public Vector4 CastBarHealColor =
        V(.22f, .78f, .62f), CastBarRaiseColor = V(.16f, .86f, .52f); public Vector4 CastBarLimitBreakColor = V(.98f, .78f, .22f), DispellableHighlightColor =
        V(.22f, .91f, 1); public Vector4 StatusTimerColor = Vector4.One, StatusTimerOutlineColor = V(0, 0, 0, .98f); public Vector4 StatusTimerLowWarningColor =
        V(1, .35f, .25f), StatusStackColor = V(1, .92f, .45f); public Vector4 StatusStackOutlineColor = V(0, 0, 0, .98f); public PartyListConfig() { NormX =
        .04f; NormY = .22f; X = 80f; Y = 300f; } } }
namespace FElvUI.Modules.EnemyList
{
    public enum EnemyLayoutDirection { VerticalDown, VerticalUp }
    public enum EnemyBarColorMode { HostileOrTheme, ThreatColor }
    public enum EnemyHpTextMode { PercentOnly, AbbreviatedAndPercent, CurrentOnly, Hidden }
    public enum EnemyStatusPosition { RightOfBar, LeftOfBar }
    public enum EnemyThreatIndicatorStyle { MinimalStrip, NativeShapeIcon, LetterBadgeColor, PercentBadge, Hidden }
    public enum EnemyLetterStyle { BadgeSlot, InlinePrefix, Hidden }
    public enum EnemyCastBarPlacement { BelowBar, OutsideRight, OutsideLeft }
    public sealed class EnemyListConfig : ThreatCastConfig {
        public bool HideVanillaEnemyList = true, ShowSelectedIndicator = true, ShowFocusTag = true, ShowEnmitySlot = true; public bool ShowEnmityPercent = true,
        TankLostAggroBorderAlert = true, InterruptibleBorderAlert = true; public bool ShowStatusTooltips = true, EnableInteraction = true,
        EnableNativeContextMenu = true, EnableMouseOverTarget = true; public int MaxEnemies = 8, CastFontSize = 11, NameFontSize = 11, HpFontSize = 10,
        MaxNameChars; public float RowWidth = 200f, RowHeight = 26f, RowSpacing = 4f, CastBarHeight = 17f; public float CastBarOutsideWidth = 144f,
        CastBarOutsideGap = 4f; public EnemyLayoutDirection LayoutDirection; public EnemyBarColorMode BarColorMode; public EnemyThreatIndicatorStyle
        ThreatIndicatorStyle; public EnemyLetterStyle LetterStyle; public EnemyCastBarPlacement CastBarPlacement; public EnemyStatusPosition StatusPosition;
        public EnemyHpTextMode HpTextMode; public Vector4 HostileColor = JobPalette.HostileColor, SelectedIndicatorColor = V(1, .94f, .65f); public Vector4
        FocusTagColor = V(.98f, .82f, .28f), LetterBadgeBgColor = V(.11f, .12f, .15f, .94f); public Vector4 LetterBadgeTextColor = V(.96f, .97f, .99f),
        ThreatTopColor = V(.898f, .224f, .208f); public Vector4 ThreatHighColor = V(.961f, .62f, .043f), ThreatMidColor = V(.918f, .8f, .24f); public Vector4
        ThreatLowColor = V(.28f, .76f, .46f), CastBarColor = V(.851f, .541f, .169f); public EnemyListConfig() { NormX = .04f; NormY = .56f; X = 1480f; Y = 300f;
        } } }
namespace FElvUI.Modules.NamePlates
{
    public enum NamePlateColorMode { EnmitySmart, HostileFlat }
    public enum NamePlateLayoutStyle { FloatingHeader, CenteredClassic }
    public enum NamePlateHpTextMode { Percent, ValueAndPercent, ShortValue, Hidden, ValueAndPercentParen }
    public enum FriendlyNamePlateStyle { NameOnlySmartBar, AlwaysCompactBar, NameOnly, IconOnly }
    public enum FriendlyNameFormat { PlayerName, JobNameCn, JobAbbrev, PlayerAndJob }
    public sealed class NamePlateConfig : ThreatCastConfig {
        public bool OnlyInCombat = true, EnableEnemyPlates = true, EnablePvpEnemyPlates = true, EnableFriendlyPartyPlates = true; public bool
        FriendlyIncludeSelf = true, FriendlyOnlyWhenInjured, HideVanillaReplacedVisuals = true, KeepVanillaHeadMarkers = true; public bool FriendlyUseJobColor =
        true, FriendlyShowJobIcon = true, FriendlyShowShieldBar = true, FriendlyShowDead = true; public bool FriendlyShowDispellable = true,
        FriendlyShowInvulnAlert = true, FollowVanillaScale = true, ShowTargetArrows; public bool ClampTargetToScreenTop = true, EnableAntiOverlap = true,
        ShowExecuteMarker = true, ShowName = true; public bool ShowNameIcon = true, ShowLevel, ShowTargetLetter = true, HideVanillaTargetCastBar = true; public
        bool HideVanillaHudTargetCastBar, InterruptiblePulseAlert = true; public int MaxPlates = 20, FriendlyNameFontSize = 14, NameFontSize = 14, HpFontSize =
        10, CastFontSize = 10; public float MaxDistance = 55f, FriendlySmartBarThresholdPct = 98f, FriendlyWidth = 116f, FriendlyHeight = 7f; public float
        FriendlyScale = 1f, SelfScale = 1f, FriendlyTargetScaleMultiplier = 1.06f, FriendlyAlpha = .92f; public float FriendlyJobIconSize = 20f, Width = 140f,
        Height = 10f, BossScaleMultiplier = 1.08f; public float TargetScaleMultiplier = 1.08f, NonTargetAlpha = .68f, TopClampMargin = 52f, AntiOverlapPadding =
        4f; public float ExecuteThresholdPercent = 20f, CastBarHeight = 10f, CastBarGap = 2f; public FriendlyNamePlateStyle FriendlyStyle; public
        FriendlyNameFormat FriendlyNameFormat; public JobIconStyle FriendlyJobIconStyle; public NamePlateLayoutStyle LayoutStyle; public NamePlateColorMode
        ColorMode; public NamePlateHpTextMode HpTextMode = NamePlateHpTextMode.ValueAndPercentParen; public Vector4 FriendlyShieldColor = V(.45f, .88f, 1,
        .72f), FriendlyDispellableColor = V(.22f, .91f, 1); public Vector4 FriendlyInvulnColor = V(.98f, .82f, .28f), FriendlyWalkingDeadColor = V(.96f, .25f,
        .65f); public Vector4 TargetBorderColor = V(.95f, .97f, 1), FocusBorderColor = V(.98f, .82f, .28f); public Vector4 HostileColor = V(.78f, .24f, .24f),
        FriendlyColor = V(.28f, .74f, .48f); public Vector4 ThreatTopColor = V(.9f, .22f, .21f), ThreatHighColor = V(.96f, .62f, .04f), ThreatMidColor = V(.92f,
        .8f, .24f); public Vector4 ExecuteMarkerColor = V(1, .88f, .35f, .92f), CastBarColor = V(.85f, .54f, .17f); public NamePlateConfig() { BarTexture =
        BarTextureStyle.Minimalist; BackgroundColor = V(.07f, .08f, .1f, .9f); DarkHealthFillColor = V(.165f, .18f, .215f); TextOutlineColor = V(0, 0, 0, .96f);
        MaxStatusIcons = 4; } } }
