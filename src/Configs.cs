using System.Reflection;
using Dalamud.Configuration;
using FElvUI.Modules.EnemyList;
using FElvUI.Modules.NamePlates;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using FElvUI.Modules.TargetCastBar;
using FElvUI.Modules.UnitFrames;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace FElvUI
{
public sealed class GlobalThemeConfig : CfgBase
{
public GlobalThemePreset ActivePreset = GlobalThemePreset.ClassicElvUi;
public BarTextureStyle DefaultBarTexture;
public JobColorScheme JobColorScheme;
public JobIconStyle JobIconStyle;
public bool DarkModeHealth, ApplyBorderThicknessOnPreset = true, UseModernSettingsStyle = true, HideInCutscenes = true;
public Vector4 DarkHealthFillColor = V(.165f, .178f, .205f);
public float DefaultBorderThickness = 1f;
public CastFontChoice DefaultNameFont, DefaultNumberFont = CastFontChoice.MiedingerMed;
[JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace, NullValueHandling = NullValueHandling.Ignore)] public Dictionary<int, Vector4>? CustomJobColors;
}
public sealed class Configuration : IPluginConfiguration
{
public int Version { get; set; } = 19;
public bool Enabled = true, UnlockDragging;
public string ActivePresetName = "默认预设";
public List<UserPresetEntry> Presets = [];
public GlobalThemeConfig Theme = new();
public PlayerCastBarConfig PlayerCastBar = new();
public TargetCastBarConfig TargetCastBar = new();
public UnitFrameConfig PlayerFrame = UnitFrameConfig.CreatePlayerDefault();
public UnitFrameConfig TargetFrame = UnitFrameConfig.CreateTargetDefault();
public UnitFrameConfig TargetOfTargetFrame = UnitFrameConfig.CreateTargetOfTargetDefault();
public UnitFrameConfig FocusFrame = UnitFrameConfig.CreateFocusDefault();
public PartyListConfig PartyList = new();
public EnemyListConfig EnemyList = new();
public NamePlateConfig NamePlates = new();
[JsonExtensionData] public Dictionary<string, JToken>? ExtensionData;
}
}
namespace FElvUI.Core
{
public enum BarTextureStyle
{
Smooth, Flat, Glossy, Minimalist, LeadingSheen, GlassFrost, SilkBevel, TechStripe, EndfieldTactical
}
public enum JobColorScheme
{
Standard, NordicSoft, Custom
}
public enum JobIconStyle
{
FramedSquare, GlowingTransparent
}
public enum GlobalThemePreset
{
ObsidianRaid, FrostedGlass, EorzeaGold, NeonTactical, NordicMatte, ClassicElvUi, Endfield
}
public enum FrameAnchor
{
Auto,
InsideLeft, InsideCenter, InsideRight,
TopLeft, TopCenter, TopRight,
BottomLeft, BottomCenter, BottomRight,
OutsideLeft, OutsideRight
}
public enum TextAlignMode
{
Auto, Left, Center, Right
}
public enum TextEffectStyle
{
Edge, Glare, Emboss, None, BoldEdge, BoldOnly, ItalicEdge
}
public enum ResourceTextFormat
{
Abbreviated, Exact, Percent, CurrentAndMax
}
public enum SubBarAnchor
{
BottomRight, BottomLeft, TopRight, TopLeft, OutsideRight, OutsideLeft
}
public enum CornerAnchor
{
TopLeft, TopRight, BottomLeft, BottomRight, Center
}
public enum SelectedIndicatorPlacement
{
LeftInside, RightInside, FullBorder
}
public enum FriendlyIconPlacement
{
LeftOfName, RightOfName, AboveName, BelowName
}
public enum NamePlateStatusAnchor
{
AboveName, AboveBar, BelowBar, LeftOfBar, RightOfBar
}
[Flags] public enum PresetScopeMask
{
None = 0, Theme = 1, PlayerCastBar = 2, TargetCastBar = 4, PlayerFrame = 8, TargetFrame = 16, FocusFrame = 32, PartyList = 64, EnemyList = 128, NamePlates = 256, ModulePositions = 512, TargetOfTargetFrame = 1024, AllStyles = 511 | 1024, All = AllStyles | ModulePositions,
}
public sealed class PresetPayload
{
public GlobalThemeConfig? Theme;
public PlayerCastBarConfig? PlayerCastBar;
public TargetCastBarConfig? TargetCastBar;
public UnitFrameConfig? PlayerFrame, TargetFrame, TargetOfTargetFrame, FocusFrame;
public PartyListConfig? PartyList;
public EnemyListConfig? EnemyList;
public NamePlateConfig? NamePlates;
}
public sealed class UserPresetEntry
{
public string Name = "默认预设", Description = "";
public DateTime UpdatedAtUtc = DateTime.UtcNow;
public PresetPayload Data = new();
}
public sealed class PresetShareEnvelope
{
public int FormatVersion = 1;
public string PluginVersion = "2.2.0", Name = "未命名预设", Description = "";
public DateTime CreatedAtUtc = DateTime.UtcNow;
public PresetScopeMask Scope = PresetScopeMask.All;
public PresetPayload Payload = new();
}
public abstract class CfgBase
{
protected static Vector4 V(float r, float g, float b, float a = 1f) => new(r, g, b, a);
}
public abstract class HudPosConfig : CfgBase
{
public bool Enabled = true, AnchorToVanillaHud, FollowVanillaHudScale = true, PreviewInHudLayout = true;
public bool HasNormalizedPosition;
public float Scale = 1f, BorderThickness = 1f, NormX = .5f, NormY = .72f, OffsetX, OffsetY, X = 820f, Y = 820f;
public Vector4 BorderColor = V(0, 0, 0, .96f), BackgroundColor = V(.08f, .085f, .1f, .88f);
public BarTextureStyle BarTexture;
public CastOverlayLayerOption OverlayLayer;
}
public abstract class CastBarConfigBase : HudPosConfig
{
public bool HideVanillaCastBar = true, HideIconWhenMissing = true, ShowSpark = true, ShowSpellName = true;
public bool ShowCastTime = true, ShowInterruptedState = true, IconShowBorder = true;
public float Width = 280f, Height = 26f, IconSize, IconGap, IconCrop = .08f, SparkWidth = 14f;
public float TextPaddingX = 6f, IconOffsetX, IconOffsetY;
public float SpellNameOffsetX, SpellNameOffsetY, CastTimeOffsetX, CastTimeOffsetY;
public float InterruptedHoldSec = .35f, InterruptedFadeSec = .45f, CompletedFadeSec = .15f;
public int TimeDecimals = 1, SpellNameFontSize = 13, CastTimeFontSize = 13;
public string InterruptedText = "已中断";
public CastIconPosition IconPosition;
public CastTimeFormat TimeFormat;
public CastFontChoice SpellNameFont, CastTimeFont = CastFontChoice.MiedingerMed;
public FrameAnchor SpellNameAnchor, CastTimeAnchor;
public TextAlignMode SpellNameAlign, CastTimeAlign;
public TextEffectStyle SpellNameEffect, CastTimeEffect;
public Vector4 InterruptedColor = V(.761f, .153f, .153f), CompletedColor = V(.239f, .722f, .42f);
public Vector4 SparkColor = V(1, 1, 1, .95f), SpellNameColor = Vector4.One, CastTimeColor = Vector4.One;
public Vector4 SpellNameOutlineColor = V(0, 0, 0, .95f), CastTimeOutlineColor = V(0, 0, 0, .95f);
}
public abstract class HealthStyleConfig : HudPosConfig
{
public bool DarkModeHealth, ShowDamageTrail = true;
public float DamageTrailSpeed = 4.5f;
public float TextPaddingX = 5f, NameOffsetX, NameOffsetY, HpOffsetX, HpOffsetY;
public CastFontChoice NameFont, HpFont = CastFontChoice.MiedingerMed;
public FrameAnchor NameAnchor, HpAnchor;
public TextAlignMode NameAlign, HpAlign;
public TextEffectStyle NameEffect, HpEffect;
public Vector4 DarkHealthFillColor = V(.165f, .178f, .205f), DamageTrailColor = V(.94f, .76f, .42f, .78f);
public Vector4 NameColor = Vector4.One, HpColor = Vector4.One;
public Vector4 NameOutlineColor = V(0, 0, 0, .95f), HpOutlineColor = V(0, 0, 0, .95f);
}
public abstract class ShieldAlertConfig : HealthStyleConfig
{
public bool ShowShieldBar = true, ShowShieldPercentInHpText = true, EnableLowHpAlert = true, EnableInvulnHighlight = true;
public bool EnableInteraction = true, EnableNativeContextMenu = true, EnableMouseOverTarget = true;
public float LowHpThresholdPct = 30f;
public Vector4 MpColor = JobPalette.MpColor, ShieldColor = V(.45f, .88f, 1, .72f), ShieldEdgeColor = V(.85f, .97f, 1, .95f);
public Vector4 LowHpBorderColor = V(.95f, .22f, .22f), InvulnBorderColor = V(.98f, .82f, .28f);
public Vector4 WalkingDeadBorderColor = V(.96f, .25f, .65f);
}
public abstract class StatusBarConfigBase : HealthStyleConfig
{
public bool ShowStatusIcons = true, ShowStatusTimers = true, InvertEnmityForTank = true;
public bool ShowStatusStacks, StatusTimerUseLowWarningColor;
public float StatusIconSize = 18f, StatusIconGap = 2f, StatusOffsetX, StatusOffsetY, StatusIconCrop = .06f;
public float StatusTimerLowWarningThreshold = 5f, StatusTimerDecimalThreshold;
public float StatusTimerOffsetX, StatusTimerOffsetY, StatusStackOffsetX, StatusStackOffsetY;
public int MaxStatusIcons = 3, StatusTimerFontSize = 9, StatusStackFontSize = 8;
public PartyStatusIconStyle StatusIconStyle;
public CastFontChoice StatusTimerFont = CastFontChoice.MiedingerMed, StatusStackFont = CastFontChoice.MiedingerMed;
public PartyStatusTimerPosition StatusTimerPosition;
public PartyStatusStackPosition StatusStackPosition;
public TextEffectStyle StatusTimerEffect, StatusStackEffect;
public Vector4 TextOutlineColor = V(0, 0, 0, .95f);
public Vector4 StatusTimerColor = Vector4.One, StatusTimerOutlineColor = V(0, 0, 0, .98f);
public Vector4 StatusTimerLowWarningColor = V(1, .35f, .25f), StatusStackColor = V(1, .92f, .45f);
public Vector4 StatusStackOutlineColor = V(0, 0, 0, .98f);
internal StatusStripStyle ToStatusStyle() => new(StatusOffsetX, StatusOffsetY, StatusIconCrop, StatusTimerFont, StatusTimerFontSize, StatusTimerPosition, StatusTimerOffsetX, StatusTimerOffsetY, StatusTimerDecimalThreshold, StatusTimerColor, StatusTimerOutlineColor, StatusTimerUseLowWarningColor, StatusTimerLowWarningThreshold, StatusTimerLowWarningColor, StatusTimerEffect, ShowStatusStacks, StatusStackFont, StatusStackFontSize, StatusStackPosition, StatusStackOffsetX, StatusStackOffsetY, StatusStackColor, StatusStackOutlineColor, StatusStackEffect);
}
public abstract class ThreatCastConfig : StatusBarConfigBase
{
public bool ShowCastBar = true, ShowCastIcon = true, ShowCastTime = true, CastBarIconOnRight, ShowOwnDebuffs = true, ShowKeyRaidMitigations = true;
public float CastBarOffsetX, CastBarOffsetY, CastBarNameOffsetX, CastBarNameOffsetY, CastBarTimeOffsetX, CastBarTimeOffsetY;
public float CastBarIconCrop = .06f, CastBarIconGap = 1f, CastBarTextPaddingX = 3f;
public CastFontChoice CastBarNameFont, CastBarTimeFont = CastFontChoice.MiedingerMed;
public TextEffectStyle CastBarTextEffect;
public Vector4 CastBarTextColor = Vector4.One, CastBarTimeColor = Vector4.One, CastBarOutlineColor = V(0, 0, 0, .96f);
public Vector4 TankSecureColor = V(.24f, .74f, .58f), TankLostColor = V(.95f, .2f, .22f);
public Vector4 InterruptibleCastColor = V(.96f, .2f, .26f);
internal MiniCastStyle ToMiniCastStyle(bool showTime) => new(CastBarNameFont, CastBarTimeFont, CastBarTextColor, CastBarTimeColor, CastBarOutlineColor, CastBarTextEffect, CastBarNameOffsetX, CastBarNameOffsetY, CastBarTimeOffsetX, CastBarTimeOffsetY, CastBarTextPaddingX, CastBarIconCrop, CastBarIconGap, CastBarIconOnRight, showTime);
}
internal static class ConfigSanitizer
{
public static uint Epoch = 1;
public static void Bump()
{
unchecked
{
if (++Epoch == 0) Epoch = 1;
}
}
private sealed record Rule(FieldInfo F, float Mn, float Mx, float Df, Vector4 Dv, int Mi, int[]? Ev);
private static readonly Dictionary<Type, Rule[]> Rc = new();
private static readonly FieldInfo[] Cf = Array.FindAll(typeof(Configuration).GetFields(), f => f.FieldType.IsSubclassOf(typeof(CfgBase)));
public static bool Migrate(Configuration c)
{
Ensure(c);
bool m = false;
if (c.Version < 17)
{
var p = ThemePresetCatalog.GetPreset(c.Theme.ActivePreset);
if (c.Version < 8) ThemePresetCatalog.ApplyToNamePlates(c.NamePlates, p, true);
if (c.Version < 15) ThemePresetCatalog.ApplyToTargetCastBar(c.TargetCastBar, p, true);
foreach (var f in Cf) if (f.GetValue(c) is HudPosConfig x && x is not NamePlateConfig) x.AnchorToVanillaHud = x.HasNormalizedPosition = false;
c.Version = 17;
m = true;
}
if (c.Version < 18)
{
static void Inherit(PartyListConfig? pl, EnemyListConfig? el, NamePlateConfig? np)
{
if (pl != null) pl.NameOutlineColor = pl.HpOutlineColor = pl.CastBarOutlineColor = pl.TextOutlineColor;
if (el != null) el.NameOutlineColor = el.HpOutlineColor = el.CastBarOutlineColor = el.TextOutlineColor;
if (np != null) np.NameOutlineColor = np.HpOutlineColor = np.CastBarOutlineColor = np.FriendlyNameOutlineColor = np.TextOutlineColor;
}
Inherit(c.PartyList, c.EnemyList, c.NamePlates);
foreach (var p in c.Presets) if (p?.Data != null) Inherit(p.Data.PartyList, p.Data.EnemyList, p.Data.NamePlates);
c.Version = 18;
m = true;
}
if (c.Version < 19)
{
static void MigrateTot(UnitFrameConfig? tgt, UnitFrameConfig? tot)
{
if (tgt == null || tot == null) return;
tot.Enabled = tgt.ShowTargetOfTarget;
tot.BarTexture = tgt.BarTexture;
tot.BorderThickness = tgt.BorderThickness;
tot.BorderColor = tgt.BorderColor;
tot.BackgroundColor = tgt.BackgroundColor;
tot.DarkModeHealth = tgt.DarkModeHealth;
tot.DarkHealthFillColor = tgt.DarkHealthFillColor;
tot.DamageTrailColor = tgt.DamageTrailColor;
tot.HostileColor = tgt.HostileColor;
tot.NeutralColor = tgt.NeutralColor;
tot.FriendlyNpcColor = tgt.FriendlyNpcColor;
tot.DeadColor = tgt.DeadColor;
tot.ShieldColor = tgt.ShieldColor;
tot.ShieldEdgeColor = tgt.ShieldEdgeColor;
tot.LowHpBorderColor = tgt.LowHpBorderColor;
tot.InvulnBorderColor = tgt.InvulnBorderColor;
tot.WalkingDeadBorderColor = tgt.WalkingDeadBorderColor;
tot.OverlayLayer = tgt.OverlayLayer;
tot.FollowVanillaHudScale = tgt.FollowVanillaHudScale;
tot.Scale = tgt.Scale;
tot.HpColor = tgt.HpColor;
tot.HpOutlineColor = tgt.HpOutlineColor;
tot.AnchorToTargetFrame = true;
tot.TotAnchor = tgt.TotAnchor;
tot.TotGap = tgt.TotGap;
tot.TotOffsetX = tgt.TotOffsetX;
tot.TotOffsetY = tgt.TotOffsetY;
tot.Width = tgt.TotWidth >= 56f ? tgt.TotWidth : 148f;
tot.Height = MathF.Max(14f, tgt.TotHeight);
tot.NameFont = tgt.TotFont;
tot.NameFontSize = tgt.TotFontSize;
tot.NameColor = tgt.TotTextColor;
tot.NameOutlineColor = tgt.TotTextOutlineColor;
tot.NameAlign = tgt.TotTextAlign;
tot.NameEffect = tgt.TotTextEffect;
tot.NameOffsetX = tgt.TotTextOffsetX;
tot.NameOffsetY = tgt.TotTextOffsetY;
tot.ShowHpText = tgt.TotShowHpPercent;
tgt.ShowTargetOfTarget = false;
}
MigrateTot(c.TargetFrame, c.TargetOfTargetFrame);
foreach (var p in c.Presets)
{
if (p?.Data == null) continue;
p.Data.TargetOfTargetFrame ??= UnitFrameConfig.CreateTargetOfTargetDefault();
MigrateTot(p.Data.TargetFrame, p.Data.TargetOfTargetFrame);
}
c.Version = 19;
m = true;
}
Sanitize(c);
return m;
}
private static void Ensure(Configuration c)
{
c.Presets ??= [];
c.PlayerFrame ??= UnitFrameConfig.CreatePlayerDefault();
c.TargetFrame ??= UnitFrameConfig.CreateTargetDefault();
c.TargetOfTargetFrame ??= UnitFrameConfig.CreateTargetOfTargetDefault();
c.FocusFrame ??= UnitFrameConfig.CreateFocusDefault();
foreach (var f in Cf) if (f.GetValue(c) == null) f.SetValue(c, Activator.CreateInstance(f.FieldType));
}
public static void Sanitize(Configuration c)
{
Ensure(c);
if (string.IsNullOrWhiteSpace(c.ActivePresetName)) c.ActivePresetName = "默认预设";
foreach (var f in Cf) Clean(f.GetValue(c)!);
CleanJobColors(c.Theme);
c.PlayerCastBar.ChannelingStatusIds = Dedup(c.PlayerCastBar.ChannelingStatusIds ?? PlayerCastBarConfig.CreateDefaultChannelingStatuses());
foreach (var u in new[] { c.PlayerFrame, c.TargetFrame, c.TargetOfTargetFrame, c.FocusFrame }) u.ThresholdTickPercents = DedupTicks(u.ThresholdTickPercents);
foreach (var p in c.Presets)
{
if (p?.Data == null) continue;
foreach (var pf in PresetManager.Pf) if (pf.GetValue(p.Data) is CfgBase cb) Clean(cb);
CleanJobColors(p.Data.Theme);
if (p.Data.PlayerCastBar != null) p.Data.PlayerCastBar.ChannelingStatusIds = Dedup(p.Data.PlayerCastBar.ChannelingStatusIds);
foreach (var u in new[] { p.Data.PlayerFrame, p.Data.TargetFrame, p.Data.TargetOfTargetFrame, p.Data.FocusFrame }) if (u != null) u.ThresholdTickPercents = DedupTicks(u.ThresholdTickPercents);
}
Bump();
}
private static void CleanJobColors(GlobalThemeConfig? t)
{
if (t?.CustomJobColors == null) return;
var cleaned = new Dictionary<int, Vector4>(t.CustomJobColors.Count);
foreach (var (k, v) in t.CustomJobColors)
{
if ((uint)k >= 43u) continue;
var cv = Fmt.Vec4(v, JobPalette.DefaultColor((uint)k));
cv.W = 1f;
cleaned[k] = cv;
}
t.CustomJobColors = cleaned.Count > 0 ? cleaned : null;
}
private static List<uint> Dedup(List<uint>? src)
{
if (src == null) return [];
var res = new List<uint>(src.Count);
foreach (var x in src) if (!res.Contains(x)) res.Add(x);
return res;
}
private static List<float> DedupTicks(List<float>? src)
{
if (src == null) return [];
var res = new List<float>(src.Count);
foreach (var x in src)
{
float v = Fmt.Clamp(x, 2f, 98f, 20f);
if (!res.Contains(v)) res.Add(v);
}
return res;
}
private static void Clean(object o)
{
var t = o.GetType();
if (!Rc.TryGetValue(t, out var rs))
{
var def = Activator.CreateInstance(t)!;
var ls = new List<Rule>();
foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
{
if (f.IsInitOnly || f.IsLiteral) continue;
string n = f.Name;
if (f.FieldType == typeof(float))
{
var (mn, mx) = n is "NormX" or "NormY" ? (.01f, .99f) : n.Contains("Alpha") ? (.1f, 1f) : n.Contains("Crop") ? (0f, .45f) : n.Contains("Ratio") ? (.05f, .95f) : n.Contains("Scale") ? (.35f, 3f) : n.Contains("Offset") ? (-2000f, 2000f) : n is "X" or "Y" ? (-4000f, 8000f) : (0f, 2000f);
ls.Add(new(f, mn, mx, (float)f.GetValue(def)!, default, 0, null));
}
else if (f.FieldType == typeof(Vector4)) ls.Add(new(f, 0, 1, 0, (Vector4)f.GetValue(def)!, 0, null));
else if (f.FieldType == typeof(int)) ls.Add(new(f, 0, 0, 0, default, 200, null));
else if (f.FieldType == typeof(string)) ls.Add(new(f, 0, 0, 0, default, -1, null));
else if (f.FieldType.IsEnum)
{
var rawVals = Enum.GetValues(f.FieldType);
var ev = new int[rawVals.Length];
for (int i = 0; i < rawVals.Length; i++) ev[i] = Convert.ToInt32(rawVals.GetValue(i)!);
Array.Sort(ev);
ls.Add(new(f, 0, 0, 0, default, Convert.ToInt32(f.GetValue(def)!), ev));
}
}
Rc[t] = rs = [.. ls];
}
foreach (var r in rs)
{
var ft = r.F.FieldType;
if (ft == typeof(float)) r.F.SetValue(o, Fmt.Clamp((float)r.F.GetValue(o)!, r.Mn, r.Mx, r.Df));
else if (ft == typeof(Vector4)) r.F.SetValue(o, Fmt.Vec4((Vector4)r.F.GetValue(o)!, r.Dv));
else if (ft == typeof(int)) r.F.SetValue(o, Math.Clamp((int)r.F.GetValue(o)!, 0, r.Mi));
else if (ft.IsEnum && r.Ev != null)
{
int cur = Convert.ToInt32(r.F.GetValue(o)!);
if (Array.BinarySearch(r.Ev, cur) < 0) r.F.SetValue(o, Enum.ToObject(ft, r.Mi));
}
else if (r.F.GetValue(o) == null) r.F.SetValue(o, "");
}
}
}
}
namespace FElvUI.Modules.PlayerCastBar
{
public enum CastIconPosition
{
Left, Right, Hidden
}
public enum CastTimeFormat
{
ElapsedSlashTotal, Remaining, RemainingSlashTotal, Elapsed, Percent
}
public enum LatencySourceMode
{
AutoMeasured, ManualFixed
}
public enum CastOverlayLayerOption
{
BehindUserInterface, AboveUserInterface
}
public enum CastFontChoice
{
Axis, MiedingerMed, Miedinger, TrumpGothic, Jupiter, JupiterLarge
}
public sealed class PlayerCastBarConfig : CastBarConfigBase
{
public bool UseJobColor, ShowSlidecastMarker = true, RecolorInSlidecastWindow, ShowLatencyZone = true;
public bool ShowLatencyText = true, EnableChannelingSupport = true;
public float SlidecastWindowMs = 500f, SlidecastTickWidth = 2f, ManualLatencyMs = 60f, MaxLatencyZoneRatio = .45f;
public float LatencyTextOffsetX, LatencyTextOffsetY;
public int LatencyFontSize = 11;
public LatencySourceMode LatencyMode;
public FrameAnchor LatencyTextAnchor;
public TextAlignMode LatencyTextAlign;
public CastFontChoice LatencyTextFont = CastFontChoice.MiedingerMed;
public TextEffectStyle LatencyTextEffect;
public Vector4 NormalCastColor = V(.851f, .541f, .169f), ChannelCastColor = V(.329f, .361f, .878f);
public Vector4 SlidecastReadyColor = V(.922f, .706f, .231f), SlidecastTickColor = V(1, 1, 1, .92f);
public Vector4 LatencyZoneColor = V(.863f, .149f, .149f, .68f), LatencyTextColor = V(1, .353f, .353f), LatencyTextOutlineColor = V(0, 0, 0, .95f);
[JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<uint> ChannelingStatusIds = CreateDefaultChannelingStatuses();
public static List<uint> CreateDefaultChannelingStatuses() => [1175, 848, 1205, 1231, 1827, 1186, 2502];
public static readonly string[] FontChoiceLabels = ["游戏字体", "数字中粗字体", "数字常规字体", "标题窄体", "衬线艺术体", "大号衬线体"];
}
}
namespace FElvUI.Modules.TargetCastBar
{
public sealed class TargetCastBarConfig : CastBarConfigBase
{
public bool ShowFriendlyTargetCasts = true, SkipSelfTarget = true, ShowCastTarget = true;
public bool ShowInterruptibleTag = true, InterruptiblePulseAlert = true;
public string InterruptibleTagText = "[可打断]", CastTargetSeparator = " → ";
public float InterruptibleGlowSize = 2f;
public Vector4 EnemyCastColor = V(.851f, .541f, .169f), InterruptibleCastColor = V(.941f, .2f, .24f);
public Vector4 FriendlyCastColor = V(.24f, .72f, .54f);
public TargetCastBarConfig()
{
NormX = .5f;
NormY = .18f;
X = 810f;
Y = 260f;
Height = 24f;
TimeFormat = CastTimeFormat.RemainingSlashTotal;
InterruptedFadeSec = .4f;
}
}
}
namespace FElvUI.Modules.UnitFrames
{
public enum UnitFrameKind
{
Player, Target, FocusTarget, TargetOfTarget
}
public enum UnitNamePosition
{
FloatingTop, InsideBar
}
public enum UnitHpTextFormat
{
CurrentAndPercent, AbbreviatedAndPercent, PercentOnly, CurrentAndMax, CurrentOnly
}
public enum TargetVanillaAnchorMode
{
AutoDetect, SplitMainTarget, CombinedTargetInfo
}
public sealed class UnitFrameConfig : ShieldAlertConfig
{
public bool HideVanillaHud = true, UseJobColorForPlayers = true, ShowResourceBar = true, AutoCollapseNonMpJobs = true;
public bool ShowResourceText, ShowName = true, ShowEnemyIcon = true, ShowLevelAndJob = true, ShowHpText = true, ShowInvulnText = true;
public bool ShowDistance, ShowTargetOfTarget, TotShowHpPercent, ShowThresholdTicks, ShowEmbeddedCastBar, ShowOutOfCombat = true;
public bool EmbeddedCastShowIcon, EmbeddedCastShowTime = true, EmbeddedCastIconOnRight, AnchorToTargetFrame, HideWhenTargetIsSelf;
public float Width = 250f, Height = 28f, ResourceBarHeight = 5f, ResourceBarWidth, ResourceBarGap, ResourceBarOffsetX, ResourceBarOffsetY;
public float DistanceAlertYalms = 25f, ThresholdTickWidth = 1f;
public float EnemyIconSize, EnemyIconGap = 2f, EnemyIconOffsetX, EnemyIconOffsetY;
public float MetaOffsetX, MetaOffsetY, ResourceTextOffsetX, ResourceTextOffsetY;
public float TotWidth = 108f, TotHeight = 14f, TotGap = 2f, TotOffsetX, TotOffsetY, TotTextOffsetX, TotTextOffsetY;
public float EmbeddedCastBarHeight = 7f, EmbeddedCastBarWidth, EmbeddedCastBarGap = 1f, EmbeddedCastBarOffsetX, EmbeddedCastBarOffsetY;
public float EmbeddedCastNameOffsetX, EmbeddedCastNameOffsetY, EmbeddedCastTimeOffsetX, EmbeddedCastTimeOffsetY;
public float EmbeddedCastIconCrop = .06f, EmbeddedCastIconGap = 1f, EmbeddedCastTextPaddingX = 3f;
public int NameFontSize = 13, HpFontSize = 13, PercentDecimals, MaxNameChars;
public int MetaFontSize = 11, ResourceTextFontSize = 10, TotFontSize = 10, EmbeddedCastFontSize = 10;
public TargetVanillaAnchorMode TargetAnchorMode;
public UnitNamePosition NamePosition;
public UnitHpTextFormat HpTextFormat;
public ResourceTextFormat ResourceTextFormat;
public FrameAnchor MetaAnchor, ResourceTextAnchor;
public TextAlignMode MetaAlign, ResourceTextAlign, TotTextAlign;
public CastFontChoice MetaFont = CastFontChoice.MiedingerMed, ResourceTextFont = CastFontChoice.MiedingerMed, TotFont;
public CastFontChoice EmbeddedCastFont, EmbeddedCastTimeFont = CastFontChoice.MiedingerMed;
public TextEffectStyle MetaEffect, ResourceTextEffect, TotTextEffect, EmbeddedCastTextEffect;
public SubBarAnchor TotAnchor;
[JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<float> ThresholdTickPercents = [20f];
public Vector4 CustomPlayerColor = V(.227f, .51f, .392f), HostileColor = JobPalette.HostileColor;
public Vector4 NeutralColor = JobPalette.NeutralColor, FriendlyNpcColor = JobPalette.FriendlyColor;
public Vector4 DeadColor = JobPalette.DeadColor, GpColor = JobPalette.GpColor, CpColor = JobPalette.CpColor;
public Vector4 MetaOutlineColor = V(0, 0, 0, .95f), ResourceTextColor = Vector4.One, ResourceTextOutlineColor = V(0, 0, 0, .95f);
public Vector4 TotTextColor = Vector4.One, TotTextOutlineColor = V(0, 0, 0, .95f);
public Vector4 DistanceNormalColor = V(.86f, .9f, .96f, .95f), DistanceOutOfRangeColor = V(1, .36f, .36f);
public Vector4 ThresholdTickColor = V(1, 1, 1, .75f), EmbeddedCastBarColor = V(.851f, .541f, .169f);
public Vector4 EmbeddedCastInterruptibleColor = V(.91f, .29f, .29f);
public Vector4 EmbeddedCastTextColor = Vector4.One, EmbeddedCastTimeColor = Vector4.One, EmbeddedCastOutlineColor = V(0, 0, 0, .95f);
internal MiniCastStyle ToEmbeddedCastStyle() => new(EmbeddedCastFont, EmbeddedCastTimeFont, EmbeddedCastTextColor, EmbeddedCastTimeColor, EmbeddedCastOutlineColor, EmbeddedCastTextEffect, EmbeddedCastNameOffsetX, EmbeddedCastNameOffsetY, EmbeddedCastTimeOffsetX, EmbeddedCastTimeOffsetY, EmbeddedCastTextPaddingX, EmbeddedCastIconCrop, EmbeddedCastIconGap, EmbeddedCastIconOnRight, EmbeddedCastShowTime);
public UnitFrameConfig()
{
NormX = .36f;
NormY = .68f;
X = 560f;
Y = 780f;
TextPaddingX = 6f;
}
public void CopyLayoutAndTypographyFrom(UnitFrameConfig s)
{
Width = s.Width;
Height = s.Height;
Scale = s.Scale;
BorderThickness = s.BorderThickness;
FollowVanillaHudScale = s.FollowVanillaHudScale;
TextPaddingX = s.TextPaddingX;
MaxNameChars = s.MaxNameChars;
ShowResourceBar = s.ShowResourceBar;
ResourceBarHeight = s.ResourceBarHeight;
ResourceBarWidth = s.ResourceBarWidth;
ResourceBarGap = s.ResourceBarGap;
ResourceBarOffsetX = s.ResourceBarOffsetX;
ResourceBarOffsetY = s.ResourceBarOffsetY;
AutoCollapseNonMpJobs = s.AutoCollapseNonMpJobs;
ShowResourceText = s.ShowResourceText;
ResourceTextFormat = s.ResourceTextFormat;
ResourceTextAnchor = s.ResourceTextAnchor;
ResourceTextAlign = s.ResourceTextAlign;
ResourceTextFont = s.ResourceTextFont;
ResourceTextFontSize = s.ResourceTextFontSize;
ResourceTextOffsetX = s.ResourceTextOffsetX;
ResourceTextOffsetY = s.ResourceTextOffsetY;
ResourceTextEffect = s.ResourceTextEffect;
NamePosition = s.NamePosition;
NameAnchor = s.NameAnchor;
NameAlign = s.NameAlign;
NameOffsetX = s.NameOffsetX;
NameOffsetY = s.NameOffsetY;
NameEffect = s.NameEffect;
ShowLevelAndJob = s.ShowLevelAndJob;
NameFont = s.NameFont;
NameFontSize = s.NameFontSize;
HpFont = s.HpFont;
HpFontSize = s.HpFontSize;
HpAnchor = s.HpAnchor;
HpAlign = s.HpAlign;
HpOffsetX = s.HpOffsetX;
HpOffsetY = s.HpOffsetY;
HpEffect = s.HpEffect;
HpTextFormat = s.HpTextFormat;
PercentDecimals = s.PercentDecimals;
ShowShieldPercentInHpText = s.ShowShieldPercentInHpText;
MetaAnchor = s.MetaAnchor;
MetaAlign = s.MetaAlign;
MetaFont = s.MetaFont;
MetaFontSize = s.MetaFontSize;
MetaOffsetX = s.MetaOffsetX;
MetaOffsetY = s.MetaOffsetY;
MetaEffect = s.MetaEffect;
OverlayLayer = s.OverlayLayer;
}
public static UnitFrameConfig CreatePlayerDefault() => new()
{
Width = 260, ShowEnemyIcon = false, HpTextFormat = UnitHpTextFormat.AbbreviatedAndPercent, PercentDecimals = 1, ThresholdTickPercents = []
};
public static UnitFrameConfig CreateTargetDefault() => new()
{
NormX = .64f, X = 1110, Width = 260, ShowResourceBar = false, ShowDistance = true, ShowTargetOfTarget = false, HpTextFormat = UnitHpTextFormat.AbbreviatedAndPercent, PercentDecimals = 1, ShowThresholdTicks = true
};
public static UnitFrameConfig CreateTargetOfTargetDefault() => new()
{
HasNormalizedPosition = true, NormX = .68f, NormY = .725f, X = 1220, Y = 820, Width = 148, Height = 20, NameFontSize = 11, HpFontSize = 11, NamePosition = UnitNamePosition.InsideBar, ShowLevelAndJob = false, ShowResourceBar = false, ResourceBarHeight = 4, ShowDistance = false, ShowTargetOfTarget = false, ShowThresholdTicks = false, ShowEmbeddedCastBar = false, HpTextFormat = UnitHpTextFormat.PercentOnly, PercentDecimals = 0, ThresholdTickPercents = [], AnchorToTargetFrame = true, TotAnchor = SubBarAnchor.BottomRight, TotGap = 3f
};
public static UnitFrameConfig CreateFocusDefault() => new()
{
NormX = .76f, NormY = .44f, X = 1140, Y = 660, Width = 210, Height = 22, NameFontSize = 12, HpFontSize = 12, ShowResourceBar = false, ResourceBarHeight = 4, HpTextFormat = UnitHpTextFormat.PercentOnly, PercentDecimals = 1, ThresholdTickPercents = [], ShowEmbeddedCastBar = true
};
public static UnitFrameConfig CreateDefaultForKind(UnitFrameKind k) => k == UnitFrameKind.Target ? CreateTargetDefault() : k == UnitFrameKind.TargetOfTarget ? CreateTargetOfTargetDefault() : k == UnitFrameKind.FocusTarget ? CreateFocusDefault() : CreatePlayerDefault();
}
}
namespace FElvUI.Modules.PartyList
{
public enum PartyLayoutDirection
{
VerticalDown, VerticalUp, GridHorizontal
}
public enum PartyMpBarMode
{
HealersAndMpJobsOnly, AllMembers, Hidden
}
public enum PartyStatusPosition
{
RightOfBar, LeftOfBar, InsideBottomRight
}
public enum PartyStatusIconStyle
{
NativePortrait, ElvSquareZoomCrop
}
public enum PartyStatusTimerPosition
{
BottomInside, Center, BelowIcon, TopInside
}
public enum PartyStatusStackPosition
{
TopRight, TopLeft, BottomRight, BottomLeft
}
public enum PartyStatusFilterMode
{
SmartAll, DebuffsAndKeyMitigations, DispellableAndCriticalOnly
}
public enum PartyHpTextMode
{
AbbreviatedAndShield, PercentAndShield, DeficitOrPercent, Hidden
}
public enum PartyCastBarStyle
{
ReplaceMpBarBottom, OutsideRight, OutsideLeft, MinimalOverlay
}
public enum PartyCastBarFilterMode
{
All, HealRaiseLbOnly, RaiseAndLbOnly
}
public sealed class PartyListConfig : ShieldAlertConfig
{
public bool HideVanillaPartyList = true, ShowSolo, UseJobColors = true, ShowSelectedIndicator = true, ShowJobIcon = true;
public bool ShowEnmityRank = true, ShowEnmityBar = true, ShowCastBar = true, CastBarSkipSelf = true;
public bool CastBarShowRaiseTarget = true, CastBarShowIcon = true, CastBarShowTime = true, CastBarIconOnRight, EnableDispellableRowHighlight = true;
public bool ShowStatusIcons = true, ShowStatusTimers = true, InvertEnmityForTank = true, StatusTimerUseLowWarningColor;
public bool ShowStatusStacks, ShowStatusTooltips = true;
public int GridColumns = 4, CastBarFontSize = 9, StatusTimerFontSize = 9, StatusStackFontSize = 8;
public int NameFontSize = 12, HpFontSize = 11, MaxNameChars, MaxStatusIcons = 5, EnmityRankFontSize = 11;
public float RowWidth = 178f, RowHeight = 30f, RowSpacing = 4f, ColumnSpacing = 6f, OutOfZoneAlpha = .55f;
public float JobSlotWidth, JobIconSize, JobIconOffsetX, JobIconOffsetY, JobIconCrop = .11f;
public float EnmityBarHeight = 3f, EnmityRankOffsetX, EnmityRankOffsetY, SelectedIndicatorWidth = 2f;
public float MpBarHeight = 3f, CastBarHeight = 11f, CastBarOutsideWidth = 118f, CastBarOutsideGap = 4f;
public float CastBarOffsetX, CastBarOffsetY, CastBarNameOffsetX, CastBarNameOffsetY, CastBarTimeOffsetX, CastBarTimeOffsetY;
public float CastBarIconCrop = .06f, CastBarIconGap = 1f, CastBarTextPaddingX = 3f;
public float StatusIconSize = 20f, StatusIconGap = 2f, StatusOffsetX, StatusOffsetY, StatusIconCrop = .06f;
public float StatusTimerLowWarningThreshold = 5f, StatusTimerDecimalThreshold = 10f;
public float StatusTimerOffsetX, StatusTimerOffsetY, StatusStackOffsetX, StatusStackOffsetY;
public PartyLayoutDirection LayoutDirection;
public JobIconStyle JobIconStyle;
public CornerAnchor EnmityRankAnchor;
public SelectedIndicatorPlacement SelectedIndicatorPlacement;
public PartyMpBarMode MpBarMode;
public PartyCastBarStyle CastBarStyle;
public PartyCastBarFilterMode CastBarFilter;
public PartyStatusPosition StatusPosition;
public PartyStatusIconStyle StatusIconStyle;
public PartyStatusFilterMode StatusFilter;
public CastFontChoice EnmityRankFont = CastFontChoice.MiedingerMed, CastBarNameFont, CastBarTimeFont = CastFontChoice.MiedingerMed;
public CastFontChoice StatusTimerFont = CastFontChoice.MiedingerMed, StatusStackFont = CastFontChoice.MiedingerMed;
public PartyStatusTimerPosition StatusTimerPosition;
public PartyStatusStackPosition StatusStackPosition;
public TextEffectStyle CastBarTextEffect, StatusTimerEffect, StatusStackEffect;
public PartyHpTextMode HpTextMode;
public Vector4 TextOutlineColor = V(0, 0, 0, .95f), CustomHpColor = V(.227f, .51f, .392f), DeadColor = JobPalette.DeadColor;
public Vector4 RaisedColor = V(.149f, .722f, .518f), SelectedIndicatorColor = V(1, .94f, .65f);
public Vector4 EnmityRankBgColor = V(.04f, .05f, .08f, .88f);
public Vector4 EnmityTopColor = V(.898f, .224f, .208f), EnmitySecondColor = V(.961f, .62f, .043f);
public Vector4 EnmityOtherColor = V(.945f, .961f, .98f), CastBarNormalColor = V(.29f, .561f, .906f);
public Vector4 CastBarHealColor = V(.22f, .78f, .62f), CastBarRaiseColor = V(.16f, .86f, .52f);
public Vector4 CastBarLimitBreakColor = V(.98f, .78f, .22f), DispellableHighlightColor = V(.22f, .91f, 1);
public Vector4 CastBarTextColor = Vector4.One, CastBarTimeColor = Vector4.One, CastBarOutlineColor = V(0, 0, 0, .96f);
public Vector4 StatusTimerColor = Vector4.One, StatusTimerOutlineColor = V(0, 0, 0, .98f);
public Vector4 StatusTimerLowWarningColor = V(1, .35f, .25f), StatusStackColor = V(1, .92f, .45f);
public Vector4 StatusStackOutlineColor = V(0, 0, 0, .98f);
internal MiniCastStyle ToMiniCastStyle() => new(CastBarNameFont, CastBarTimeFont, CastBarTextColor, CastBarTimeColor, CastBarOutlineColor, CastBarTextEffect, CastBarNameOffsetX, CastBarNameOffsetY, CastBarTimeOffsetX, CastBarTimeOffsetY, CastBarTextPaddingX, CastBarIconCrop, CastBarIconGap, CastBarIconOnRight, CastBarShowTime);
internal StatusStripStyle ToStatusStyle() => new(StatusOffsetX, StatusOffsetY, StatusIconCrop, StatusTimerFont, StatusTimerFontSize, StatusTimerPosition, StatusTimerOffsetX, StatusTimerOffsetY, StatusTimerDecimalThreshold, StatusTimerColor, StatusTimerOutlineColor, StatusTimerUseLowWarningColor, StatusTimerLowWarningThreshold, StatusTimerLowWarningColor, StatusTimerEffect, ShowStatusStacks, StatusStackFont, StatusStackFontSize, StatusStackPosition, StatusStackOffsetX, StatusStackOffsetY, StatusStackColor, StatusStackOutlineColor, StatusStackEffect);
public PartyListConfig()
{
NormX = .04f;
NormY = .22f;
X = 80f;
Y = 300f;
}
}
}
namespace FElvUI.Modules.EnemyList
{
public enum EnemyLayoutDirection
{
VerticalDown, VerticalUp
}
public enum EnemyBarColorMode
{
HostileOrTheme, ThreatColor
}
public enum EnemyHpTextMode
{
PercentOnly, AbbreviatedAndPercent, CurrentOnly, Hidden
}
public enum EnemyStatusPosition
{
RightOfBar, LeftOfBar
}
public enum EnemyThreatIndicatorStyle
{
MinimalStrip, NativeShapeIcon, LetterBadgeColor, PercentBadge, Hidden
}
public enum EnemyLetterStyle
{
BadgeSlot, InlinePrefix, Hidden
}
public enum EnemyCastBarPlacement
{
BelowBar, OutsideRight, OutsideLeft
}
public sealed class EnemyListConfig : ThreatCastConfig
{
public bool HideVanillaEnemyList = true, ShowSelectedIndicator = true, ShowFocusTag = true, ShowEnmitySlot = true;
public bool ShowEnmityPercent = true, TankLostAggroBorderAlert = true, InterruptibleBorderAlert = true;
public bool ShowStatusTooltips = true, EnableInteraction = true, EnableNativeContextMenu = true, EnableMouseOverTarget = true;
public int MaxEnemies = 8, CastFontSize = 11, NameFontSize = 11, HpFontSize = 10, MaxNameChars;
public int ThreatTextFontSize = 9, LetterFontSize = 12;
public float RowWidth = 200f, RowHeight = 26f, RowSpacing = 4f, CastBarHeight = 17f;
public float CastBarOutsideWidth = 144f, CastBarOutsideGap = 4f;
public float ThreatStripWidth = 4f, ThreatSlotWidth, ThreatIconSize, ThreatIconOffsetX, ThreatIconOffsetY;
public float ThreatTextOffsetX, ThreatTextOffsetY, LetterSlotWidth, LetterOffsetX, LetterOffsetY, SelectedIndicatorWidth = 2f;
public CastFontChoice ThreatTextFont = CastFontChoice.MiedingerMed, LetterFont;
public SelectedIndicatorPlacement SelectedIndicatorPlacement;
public EnemyLayoutDirection LayoutDirection;
public EnemyBarColorMode BarColorMode;
public EnemyThreatIndicatorStyle ThreatIndicatorStyle;
public EnemyLetterStyle LetterStyle;
public EnemyCastBarPlacement CastBarPlacement;
public EnemyStatusPosition StatusPosition;
public EnemyHpTextMode HpTextMode;
public Vector4 HostileColor = JobPalette.HostileColor, SelectedIndicatorColor = V(1, .94f, .65f);
public Vector4 FocusTagColor = V(.98f, .82f, .28f), LetterBadgeBgColor = V(.11f, .12f, .15f, .94f);
public Vector4 LetterBadgeTextColor = V(.96f, .97f, .99f), ThreatTopColor = V(.898f, .224f, .208f);
public Vector4 ThreatHighColor = V(.961f, .62f, .043f), ThreatMidColor = V(.918f, .8f, .24f);
public Vector4 ThreatLowColor = V(.28f, .76f, .46f), CastBarColor = V(.851f, .541f, .169f);
public EnemyListConfig()
{
NormX = .04f;
NormY = .56f;
X = 1480f;
Y = 300f;
}
}
}
namespace FElvUI.Modules.NamePlates
{
public enum NamePlateColorMode
{
EnmitySmart, HostileFlat
}
public enum NamePlateLayoutStyle
{
FloatingHeader, CenteredClassic
}
public enum NamePlateHpTextMode
{
Percent, ValueAndPercent, ShortValue, Hidden, ValueAndPercentParen
}
public enum FriendlyNamePlateStyle
{
NameOnlySmartBar, AlwaysCompactBar, NameOnly, IconOnly
}
public enum FriendlyNameFormat
{
PlayerName, JobNameCn, JobAbbrev, PlayerAndJob
}
public sealed class NamePlateConfig : ThreatCastConfig
{
public bool OnlyInCombat = true, EnableEnemyPlates = true, EnablePvpEnemyPlates = true, EnableFriendlyPartyPlates = true;
public bool FriendlyIncludeSelf = true, FriendlyOnlyWhenInjured, HideVanillaReplacedVisuals = true, KeepVanillaHeadMarkers = true;
public bool FriendlyUseJobColor = true, FriendlyShowJobIcon = true, FriendlyShowShieldBar = true, FriendlyShowDead = true;
public bool FriendlyShowDispellable = true, FriendlyShowInvulnAlert = true, FollowVanillaScale = true, ShowTargetArrows;
public bool ClampTargetToScreenTop = true, EnableAntiOverlap = true, ShowExecuteMarker = true, ShowName = true;
public bool ShowNameIcon = true, ShowLevel, ShowTargetLetter = true, HideVanillaTargetCastBar = true;
public bool HideVanillaHudTargetCastBar, InterruptiblePulseAlert = true, FriendlyUseCustomFont, CastIconOnRight;
public int MaxPlates = 20, FriendlyNameFontSize = 14, NameFontSize = 14, HpFontSize = 10, CastFontSize = 10;
public float MaxDistance = 55f, FriendlySmartBarThresholdPct = 98f, FriendlyWidth = 116f, FriendlyHeight = 7f;
public float FriendlyScale = 1f, SelfScale = 1f, FriendlyTargetScaleMultiplier = 1.06f, FriendlyAlpha = .92f;
public float FriendlyOffsetX, FriendlyOffsetY, FriendlyNameOffsetX, FriendlyNameOffsetY;
public float FriendlyJobIconSize = 20f, FriendlyJobIconGap = 2f, FriendlyJobIconOffsetX, FriendlyJobIconOffsetY, FriendlyJobIconCrop = .11f;
public float Width = 140f, Height = 10f, BossScaleMultiplier = 1.08f;
public float TargetScaleMultiplier = 1.08f, NonTargetAlpha = .68f, TopClampMargin = 52f, AntiOverlapPadding = 4f;
public float TargetArrowWidth = 3f, TargetArrowGap = 3f, ExecuteThresholdPercent = 20f, ExecuteMarkerWidth = 1f;
public float NameIconSize, NameIconGap = 2f, NameIconOffsetX, NameIconOffsetY;
public float CastBarHeight = 10f, CastBarGap = 2f, CastBarWidth;
public float CastIconSize, CastIconGap = 2f, CastIconOffsetX, CastIconOffsetY, CastIconCrop = .06f;
public FriendlyNamePlateStyle FriendlyStyle;
public FriendlyNameFormat FriendlyNameFormat;
public JobIconStyle FriendlyJobIconStyle;
public FriendlyIconPlacement FriendlyJobIconPlacement;
public CastFontChoice FriendlyNameFont;
public FrameAnchor FriendlyNameAnchor;
public TextAlignMode FriendlyNameAlign;
public TextEffectStyle FriendlyNameEffect;
public NamePlateLayoutStyle LayoutStyle;
public NamePlateColorMode ColorMode;
public NamePlateHpTextMode HpTextMode = NamePlateHpTextMode.ValueAndPercentParen;
public NamePlateStatusAnchor StatusAnchor;
public Vector4 FriendlyNameColor = Vector4.One, FriendlyNameOutlineColor = V(0, 0, 0, .96f);
public Vector4 FriendlyShieldColor = V(.45f, .88f, 1, .72f), FriendlyDispellableColor = V(.22f, .91f, 1);
public Vector4 FriendlyInvulnColor = V(.98f, .82f, .28f), FriendlyWalkingDeadColor = V(.96f, .25f, .65f);
public Vector4 TargetBorderColor = V(.95f, .97f, 1), FocusBorderColor = V(.98f, .82f, .28f);
public Vector4 HostileColor = V(.78f, .24f, .24f), FriendlyColor = V(.28f, .74f, .48f);
public Vector4 ThreatTopColor = V(.9f, .22f, .21f), ThreatHighColor = V(.96f, .62f, .04f), ThreatMidColor = V(.92f, .8f, .24f);
public Vector4 ExecuteMarkerColor = V(1, .88f, .35f, .92f), CastBarColor = V(.85f, .54f, .17f);
public NamePlateConfig()
{
BarTexture = BarTextureStyle.Minimalist;
BackgroundColor = V(.07f, .08f, .1f, .9f);
DarkHealthFillColor = V(.165f, .18f, .215f);
TextOutlineColor = V(0, 0, 0, .96f);
NameOutlineColor = HpOutlineColor = CastBarOutlineColor = FriendlyNameOutlineColor = TextOutlineColor;
TextPaddingX = 4f;
MaxStatusIcons = 4;
}
}
}
