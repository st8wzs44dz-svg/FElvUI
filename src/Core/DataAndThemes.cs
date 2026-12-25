using System.IO.Compression;
using System.Reflection;
using System.Text;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using FElvUI.Modules.EnemyList;
using FElvUI.Modules.NamePlates;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.UnitFrames;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using KamiToolKit.Overlay.UiOverlay;
using Newtonsoft.Json;
namespace FElvUI.Core;
internal interface IUiRedrawModule : IDisposable
{
string Id
{
get;
}
string DisplayName
{
get;
}
string Category
{
get;
}
bool IsEnabled { get; set; } OverlayNode? RootOverlayNode
{
get;
}
string[] PreviewModeLabels
{
get;
}
int PreviewModeIndex { get; set; } int DefaultEditPreviewIndex
{
get;
}
bool SupportsHudPositionEdit
{
get;
}
string? PositionEditHint
{
get;
}
bool TryGetEditScreenRect(out Vector2 tl, out Vector2 sz);
void ApplyEditDragDelta(Vector2 d);
void ResetDefaults();
void Initialize(OverlayController oc);
void Update(in UiFrameContext ctx);
void DrawSettings();
}
internal static class JobPalette
{
public static readonly string[] JobIconStyleLabels = ["方框底色图标", "透明发光图标"];
public static JobColorScheme ActiveScheme { get; set; } public static readonly Vector4 HostileColor = Hex(0xC23B3B), NeutralColor = Hex(0xC99A36);
public static readonly Vector4 FriendlyColor = Hex(0x3F9A66), DeadColor = Hex(0x3D3F47);
public static readonly Vector4 MpColor = Hex(0x2B6BC9), GpColor = Hex(0x2FA86E), CpColor = Hex(0x9A5BD6);
private const ulong MpMask = 0x4190F00E0C2UL;
private static readonly Vector4[] Std = new Vector4[43], Nor = new Vector4[43], Cus = new Vector4[43], RS = new Vector4[43], RN = new Vector4[43], RC = new Vector4[43];
private static readonly (int BaseId, int JobId)[] BaseMirrors = [(1, 19), (2, 20), (3, 21), (4, 22), (5, 23), (6, 24), (7, 25), (26, 27), (29, 30)];
private static readonly string[] Ab = (",GLA,PGL,MRD,LNC,ARC,CNJ,THM,CRP,BSM,ARM,GSM,LTW,WVR,ALC,CUL,MIN,BTN,FSH," + "PLD,MNK,WAR,DRG,BRD,WHM,BLM,ACN,SMN,SCH,ROG,NIN,MCH,DRK,AST,SAM,RDM,BLU,GNB,DNC,RPR,SGE,VPR,PCT").Split(',');
private static readonly string[] Cn = (",剑术,格斗,斧术,枪术,弓箭,幻术,咒术,刻木,锻铁,铸甲,雕金,制革,裁衣,炼金,烹调,采矿,园艺,捕鱼," + "骑士,武僧,战士,龙骑,诗人,白魔,黑魔,秘术,召唤,学者,双剑,忍者,机工,暗骑,占星,武士,赤魔,青魔,绝枪,舞者,钐镰,贤者,蝰蛇,绘灵").Split(',');
static JobPalette()
{
uint[] sh = [0xD98A2B,0x3E6FB8,0xC68734,0xB83A3A,0x435AB8,0x6E9648,0x4C9A72,0x6B4EA6,0x6B7B8C,0x6B7B8C,0x6B7B8C, 0x6B7B8C,0x6B7B8C,0x6B7B8C,0x6B7B8C,0x6B7B8C,0x528C63,0x528C63,0x528C63,0x3E6FB8,0xC68734,0xB83A3A,0x435AB8, 0x6E9648,0x4C9A72,0x6B4EA6,0x398A5D,0x398A5D,0x4A73B5,0x9E3862,0x9E3862,0x4798A6,0x743DA8,0xC89B45,0xBD6734, 0xBD3B52,0x3B63B8,0x5E6F9A,0xC46A78,0x7E3D82,0x3682B8,0x2F8B6B,0xC25498];
uint[] nh = [0xD4A46A,0x6E95C4,0xD09A66,0xBF616A,0x7888C2,0x98B57A,0x88B89A,0x8E78BD,0x8492A6,0x8492A6,0x8492A6, 0x8492A6,0x8492A6,0x8492A6,0x8492A6,0x8492A6,0x7CAB8C,0x7CAB8C,0x7CAB8C,0x6E95C4,0xD09A66,0xBF616A,0x7888C2, 0x98B57A,0x88B89A,0x8E78BD,0x72AC8B,0x72AC8B,0x7A9DC4,0xB46E88,0xB46E88,0x75B2BD,0x9A7AB8,0xD4B478,0xC98464, 0xC66E7F,0x6F8EC6,0x7B8FB2,0xCE8D98,0x9F72A6,0x71A8BE,0x6AAD95,0xC981AB];
for (int i = 0; i < 43; i++)
{
Std[i] = Hex(sh[i]);
Nor[i] = Hex(nh[i]);
Cus[i] = Std[i];
RS[i] = Rd(Std[i]);
RN[i] = Rd(Nor[i]);
RC[i] = RS[i];
}
}
public static uint JobIconId(uint id, JobIconStyle s) => id == 0 ? 0u : (s == JobIconStyle.GlowingTransparent ? 62000u : 62100u) + id;
public static Vector4 DefaultColor(uint id) => Std[id < 43u ? id : 0u];
public static Vector4 NordicColor(uint id) => Nor[id < 43u ? id : 0u];
public static Vector4 CustomColor(uint id) => Cus[id < 43u ? id : 0u];
public static Vector4 PreviewReadable(Vector4 c) => Rd(c);
public static void Sync(GlobalThemeConfig? theme)
{
if (theme == null) return;
ActiveScheme = theme.JobColorScheme;
for (int i = 0; i < 43; i++)
{
Cus[i] = Std[i];
RC[i] = RS[i];
}
if (theme.CustomJobColors is not { Count: > 0 } map) return;
foreach (var (k, v) in map)
{
if ((uint)k >= 43u) continue;
var c = Fmt.Vec4(v, Std[k]);
c.W = 1f;
Cus[k] = c;
RC[k] = Rd(c);
}
foreach (var (bId, jId) in BaseMirrors)
{
if (!map.ContainsKey(bId) && map.ContainsKey(jId))
{
Cus[bId] = Cus[jId];
RC[bId] = RC[jId];
}
}
if (map.ContainsKey(8))
{
for (int i = 9; i <= 15; i++)
{
if (!map.ContainsKey(i))
{
Cus[i] = Cus[8];
RC[i] = RC[8];
}
}
}
if (map.ContainsKey(16))
{
for (int i = 17; i <= 18; i++)
{
if (!map.ContainsKey(i))
{
Cus[i] = Cus[16];
RC[i] = RC[16];
}
}
}
}
public static Vector4 JobColor(uint id)
{
uint ix = id < 43u ? id : 0u;
return ActiveScheme == JobColorScheme.NordicSoft ? Nor[ix] : ActiveScheme == JobColorScheme.Custom ? Cus[ix] : Std[ix];
}
public static Vector4 RdColor(uint id)
{
uint ix = id < 43u ? id : 0u;
return ActiveScheme == JobColorScheme.NordicSoft ? RN[ix] : ActiveScheme == JobColorScheme.Custom ? RC[ix] : RS[ix];
}
public static string Abbr(uint id) => id < 43 ? Ab[id] : "";
public static string CnName(uint id) => id < 43 ? Cn[id] : "";
public static bool IsMp(uint id) => id < 64 && (MpMask & (1UL << (int)id)) != 0;
public static Vector4 Hex(uint rgb, float a = 1f) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
public static Vector4 Lift(Vector4 c, float k = .24f) => new(c.X + (1 - c.X) * k, c.Y + (1 - c.Y) * k, c.Z + (1 - c.Z) * k, 1f);
private static Vector4 Rd(Vector4 c)
{
var l = Lift(c, .3f);
float y = .2126f * l.X + .7152f * l.Y + .0722f * l.Z;
return y < .62f ? Lift(l, Math.Clamp((.62f - y) / MathF.Max(.05f, 1 - y), 0, .62f)) : l;
}
}
internal sealed class ThemePresetDef
{
public GlobalThemePreset Id;
public string DisplayName = "", Subtitle = "";
public Vector4[] Swatches = [];
public BarTextureStyle Tex;
public bool Dark;
public JobColorScheme Scheme;
public Vector4[] C = [];
public static ThemePresetDef Parse(GlobalThemePreset id, string n, string sub, Vector4[] sw, BarTextureStyle t, bool dk, JobColorScheme sc, string csv)
{
var p = csv.Split(',');
var c = new Vector4[p.Length];
for (int i = 0; i < p.Length; i++)
{
var s = p[i].Split(':');
c[i] = JobPalette.Hex(Convert.ToUInt32(s[0], 16), s.Length > 1 ? int.Parse(s[1]) * .01f : 1f);
}
return new()
{
Id = id, DisplayName = n, Subtitle = sub, Swatches = sw, Tex = t, Dark = dk, Scheme = sc, C = c
};
}
}
internal static class ThemePresetCatalog
{
private static Vector4 Sw(uint rgb, float a = 1f) => JobPalette.Hex(rgb, a);
public static readonly ThemePresetDef[] Presets = [ ThemePresetDef.Parse(GlobalThemePreset.ObsidianRaid, "暗曜高难", "深黑底板 + 暗黑血条 + 职业色名字", [Sw(0x101216), Sw(0x2A2E37), Sw(0x4A8FE7), Sw(0x34D399)], BarTextureStyle.Minimalist, true, JobColorScheme.Standard, "101216:92,040507:98,2A2E37,3A7E62,4A8FE7,6366F1,34D399,DC2626,10B981,EF4444:60,F87171,FFFFFF:92," + "60C8FA:72,E0F2FE:96,F59E0B:76,3B82F6,10B981,A855F7,D14343,D6A642,3A9E6F,2F333B,26B884,F3F4F6,E5E7EB,000000:96," + "60A5FA,22D3EE,FACC15,F43F5E,EF4444,EF4444,F59E0B"), ThemePresetDef.Parse(GlobalThemePreset.FrostedGlass, "现代毛玻璃", "半透明蓝灰底板 + 微光细边框", [Sw(0x161D2B, 0.85f), Sw(0x9AB8D8, 0.70f), Sw(0x56B4E9), Sw(0x7DD3FC)], BarTextureStyle.GlassFrost, false, JobColorScheme.Standard, "0E121C:58,FFFFFF:18,222A3B:82,38A392:90,56B4E9:94,7289DA:94,5EEAD4:95,F87171:95,4ADE80:95," + "FB7185:55,FDA4AF,FFFFFF:96,7DD3FC:65,FFFFFF:92,FDBA74:72,38BDF8:95,34D399:95,C084FC:95,E05662:92,E5BE5B:92,4EBA88:92," + "404859:78,2DD4BF:92,F8FAFC,F1F5F9,000000:90,FFFFFF:95,38E8FF,FDE047,FB7185,F87171,FB7185,FBBF24"), ThemePresetDef.Parse(GlobalThemePreset.EorzeaGold, "艾欧泽亚暗金", "深海蓝炭底 + 暗金边框 + 丝绸光泽", [Sw(0x0D1018), Sw(0xA68C58), Sw(0xD8A24A), Sw(0xF2D28B)], BarTextureStyle.SilkBevel, false, JobColorScheme.Standard, "0D1018:92,A68C58:92,232630,468C6E,D8A24A,5B73B8,F2D28B,B83232,4EA874,B83232:62,E87A6E," + "FFF3D1:95,E6C87A:68,FFF2C6:96,D99B4A:78,3D74B8,4EA372,9E72BF,B83C3C,C9A24B,46966D,383A42,3AB08C,F7F2E7,F3ECDD," + "000000:96,F2D28B,4AE0F2,F5CA5A,E04E7E,DC3838,DC3838,E6A842"), ThemePresetDef.Parse(GlobalThemePreset.NeonTactical, "赛博战术", "深靛黑底 + 霓虹青边框 + 微斜纹材质", [Sw(0x080B12), Sw(0x00D4FF), Sw(0xFF2E93), Sw(0x1A2233)], BarTextureStyle.TechStripe, true, JobColorScheme.Standard, "080B12:94,1FD8E8:80,1A2233,00B8A9,00D4FF,7C3AED,2DF5B8,FF2E93,00F5A0,FF2E93:60,FF6BB3," + "E0FFFF,00E5FF:66,B8FFFF:98,FF9E00:78,0096FF,00E699,D946EF,FF3366,FFBE0B,06D6A0,1E2430,00F5D4,ECFEFF,D5F5FF," + "000000:96,00F5FF,00F5FF,FFE600,FF2E93,FF2E63,FF2E63,FF9E00"), ThemePresetDef.Parse(GlobalThemePreset.NordicMatte, "北欧莫兰迪", "极夜蓝灰 + 低饱和职业色 + 极简哑光", [Sw(0x1E222E), Sw(0x81A1C1), Sw(0x88C0D0), Sw(0xEBCB8B)], BarTextureStyle.Minimalist, false, JobColorScheme.NordicSoft, "1E222E:92,353D50:96,2E3440,7AA88F,81A1C1,B48EAD,A3BE8C,BF616A,A3BE8C,BF616A:62,D88C94," + "ECEFF4:92,88C0D0:70,D8DEE9:95,EBCB8B:74,5E81AC,8FBC8F,B48EAD,BF616A,EBCB8B,88B89A,3B4252,8FBCBB,ECEFF4,E5E9F0," + "000000:94,EBCB8B,88C0D0,EBCB8B,C97A9E,BF616A,BF616A,D08770"), new() { Id = GlobalThemePreset.ClassicElvUi, DisplayName = "经典 ElvUI", Subtitle = "柔和光泽 + 纯黑框 + 标准职业色", Swatches = [Sw(0x141519), Sw(0xD98A2B), Sw(0x3A8264), Sw(0x545CE0)], Tex = BarTextureStyle.Smooth, Dark = false, Scheme = JobColorScheme.Standard, C = [ new(.08f,.085f,.1f,.88f), new(0,0,0,.96f), new(.165f,.178f,.205f,1), new(.227f,.51f,.392f,1), new(.851f,.541f,.169f,1), new(.329f,.361f,.878f,1), new(.922f,.706f,.231f,1), new(.761f,.153f,.153f,1), new(.239f,.722f,.42f,1), new(.863f,.149f,.149f,.68f), new(1,.353f,.353f,1), new(1,1,1,.95f), new(.45f,.88f,1,.72f), new(.85f,.97f,1,.95f), new(.94f,.76f,.42f,.78f), JobPalette.MpColor, JobPalette.GpColor, JobPalette.CpColor, JobPalette.HostileColor, JobPalette.NeutralColor, JobPalette.FriendlyColor, JobPalette.DeadColor, new(.149f,.722f,.518f,1), Vector4.One, Vector4.One, new(0,0,0,.95f), new(1,.94f,.65f,1), new(.22f,.91f,1,1), new(.98f,.82f,.28f,1), new(.96f,.25f,.65f,1), new(.95f,.22f,.22f,1), new(.898f,.224f,.208f,1), new(.961f,.62f,.043f,1) ] }, ThemePresetDef.Parse(GlobalThemePreset.Endfield, "冷钢工业", "深石墨碳底 + 冷钢细框 + 工业电黄 / 战术青 / 绯红", [Sw(0x12151A), Sw(0xF5EC24), Sw(0x1CC4F0), Sw(0xE64B66)], BarTextureStyle.EndfieldTactical, false, JobColorScheme.Standard, "12151A:92,5E6A7A:92,232832,1CC4F0,E6BD24,28B8EB,F5EC24,F2542D,9EE032,E64B66:62,F5EC24,FFFCE0:96," + "E2F5FC:72,FFFFFF:96,F2D8DD:82,1CAEE8,A4DC34,9E7CF0,E64B66,E6BD24,1CC4F0,2D323B,4CD68A,F5F7FA,E8EDF2,080A0E:96," + "F5EC24,26E2FF,F2C229,FF4D79,F24838,E64B66,F09028") ];
static ThemePresetCatalog()
{
Presets[0].C[11] = new(.95f, .98f, 1, .92f);
Presets[1].C[25] = new(.03f, .05f, .09f, .9f);
Presets[1].C[26] = new(.92f, .97f, 1, .95f);
Presets[2].C[25] = new(.02f, .02f, .03f, .96f);
Presets[3].C[25] = new(0, .02f, .05f, .96f);
Presets[4].C[25] = new(.08f, .1f, .14f, .94f);
}
public static ThemePresetDef GetPreset(GlobalThemePreset id) => (uint)id < (uint)Presets.Length ? Presets[(int)id] : Presets[5];
public static void ApplyPreset(Configuration cfg, GlobalThemePreset id, bool bt)
{
var p = GetPreset(id);
var c = p.C;
cfg.Theme.ActivePreset = p.Id;
cfg.Theme.DefaultBarTexture = p.Tex;
cfg.Theme.JobColorScheme = p.Scheme;
cfg.Theme.DarkModeHealth = p.Dark;
cfg.Theme.DarkHealthFillColor = c[2];
if (bt) cfg.Theme.DefaultBorderThickness = 1;
JobPalette.Sync(cfg.Theme);
Cast(cfg.PlayerCastBar, p, bt);
cfg.PlayerCastBar.NormalCastColor = c[4];
cfg.PlayerCastBar.ChannelCastColor = c[5];
cfg.PlayerCastBar.SlidecastReadyColor = c[6];
cfg.PlayerCastBar.LatencyZoneColor = c[9];
cfg.PlayerCastBar.LatencyTextColor = c[10];
cfg.PlayerCastBar.LatencyTextOutlineColor = c[25];
ApplyToTargetCastBar(cfg.TargetCastBar, p, bt);
foreach (var u in new[] { cfg.PlayerFrame, cfg.TargetFrame, cfg.TargetOfTargetFrame, cfg.FocusFrame })
{
Hp(u, p, bt);
u.CustomPlayerColor = c[3];
u.HostileColor = c[18];
u.NeutralColor = c[19];
u.FriendlyNpcColor = c[20];
u.DeadColor = c[21];
u.GpColor = c[16];
u.CpColor = c[17];
u.NameOutlineColor = u.HpOutlineColor = u.MetaOutlineColor = u.ResourceTextOutlineColor = u.TotTextOutlineColor = u.EmbeddedCastOutlineColor = c[25];
u.EmbeddedCastBarColor = c[4];
u.EmbeddedCastInterruptibleColor = c[7];
u.ThresholdTickColor = new(c[23].X, c[23].Y, c[23].Z, .72f);
}
var pl = cfg.PartyList;
Hp(pl, p, bt);
pl.TextOutlineColor = pl.NameOutlineColor = pl.HpOutlineColor = pl.CastBarOutlineColor = c[25];
pl.CustomHpColor = c[3];
pl.DeadColor = c[21];
pl.RaisedColor = c[22];
pl.SelectedIndicatorColor = c[26];
pl.CastBarNormalColor = c[4];
pl.CastBarHealColor = c[22];
pl.CastBarRaiseColor = c[8];
pl.CastBarLimitBreakColor = c[28];
pl.DispellableHighlightColor = c[27];
pl.EnmityTopColor = c[31];
pl.EnmitySecondColor = c[32];
Th(cfg.EnemyList, p, bt);
cfg.EnemyList.TankSecureColor = c[22];
cfg.EnemyList.LetterBadgeBgColor = c[0];
cfg.EnemyList.LetterBadgeTextColor = c[23];
cfg.EnemyList.SelectedIndicatorColor = c[26];
cfg.EnemyList.FocusTagColor = c[28];
ApplyToNamePlates(cfg.NamePlates, p, bt);
ConfigSanitizer.Bump();
}
internal static void ApplyToTargetCastBar(Modules.TargetCastBar.TargetCastBarConfig t, ThemePresetDef p, bool bt)
{
Cast(t, p, bt);
t.EnemyCastColor = p.C[4];
t.InterruptibleCastColor = p.C[7];
t.FriendlyCastColor = p.C[3];
}
internal static void ApplyToNamePlates(NamePlateConfig n, ThemePresetDef p, bool bt)
{
Th(n, p, bt);
n.FriendlyColor = p.C[20];
n.FriendlyShieldColor = p.C[12];
n.FriendlyDispellableColor = p.C[27];
n.FriendlyInvulnColor = p.C[28];
n.FriendlyWalkingDeadColor = p.C[29];
n.ExecuteMarkerColor = p.C[28];
n.TankSecureColor = p.C[22];
n.TargetBorderColor = p.C[26];
n.FocusBorderColor = p.C[28];
}
private static void Cast(CastBarConfigBase b, ThemePresetDef p, bool bt)
{
var c = p.C;
b.BarTexture = p.Tex;
if (bt) b.BorderThickness = 1;
b.BackgroundColor = c[0];
b.BorderColor = c[1];
b.InterruptedColor = c[7];
b.CompletedColor = c[8];
b.SparkColor = c[11];
b.SpellNameColor = c[23];
b.CastTimeColor = c[24];
b.SpellNameOutlineColor = b.CastTimeOutlineColor = c[25];
}
private static void Hp(ShieldAlertConfig s, ThemePresetDef p, bool bt)
{
var c = p.C;
s.BarTexture = p.Tex;
if (bt) s.BorderThickness = 1;
s.BackgroundColor = c[0];
s.BorderColor = c[1];
s.DarkModeHealth = p.Dark;
s.DarkHealthFillColor = c[2];
s.DamageTrailColor = c[14];
s.NameColor = c[23];
s.HpColor = c[24];
s.ShieldColor = c[12];
s.ShieldEdgeColor = c[13];
s.MpColor = c[15];
s.LowHpBorderColor = c[30];
s.InvulnBorderColor = c[28];
s.WalkingDeadBorderColor = c[29];
}
private static void Th(ThreatCastConfig s, ThemePresetDef p, bool bt)
{
var c = p.C;
s.BarTexture = p.Tex;
if (bt) s.BorderThickness = 1;
s.BackgroundColor = c[0];
s.BorderColor = c[1];
s.DarkModeHealth = p.Dark;
s.DarkHealthFillColor = c[2];
s.DamageTrailColor = c[14];
s.NameColor = c[23];
s.HpColor = c[24];
s.TextOutlineColor = s.NameOutlineColor = s.HpOutlineColor = s.CastBarOutlineColor = c[25];
s.TankLostColor = c[30];
s.InterruptibleCastColor = c[7];
if (s is EnemyListConfig el)
{
el.HostileColor = c[18];
el.CastBarColor = c[4];
el.ThreatTopColor = c[31];
el.ThreatHighColor = c[32];
}
else if (s is NamePlateConfig np)
{
np.FriendlyNameOutlineColor = c[25];
np.HostileColor = c[18];
np.CastBarColor = c[4];
np.ThreatTopColor = c[31];
np.ThreatHighColor = c[32];
}
}
}
internal static class PresetManager
{
public const string DefaultPresetName = "默认预设";
public static void ApplyPayloadInPlace(Configuration c, PresetPayload p, PresetScopeMask s) => ApplyInPlace(c, p, s);
public static int CountEnabledModules(PresetPayload d) => CountEnabled(d);
public static UserPresetEntry CreatePreset(Configuration c, string raw, string d, PresetPayload p) => Create(c, raw, d, p);
public static bool DeletePreset(Configuration c, string n) => Delete(c, n);
public static UserPresetEntry? DuplicatePreset(Configuration c, string n) => Find(c, n) is {} e ? Create(c, $"{e.Name} 副本", e.Description, e.Data) : null;
public static UserPresetEntry? FindPreset(Configuration c, string? n) => Find(c, n);
public static string MakeUniqueName(Configuration c, string raw) => UniqueName(c, raw);
public static bool OverwritePresetFromLive(Configuration c, string n)
{
if (Find(c, n) is not { } e) return false;
e.Data = CapturePayload(c, PresetScopeMask.All);
e.UpdatedAtUtc = DateTime.UtcNow;
return true;
}
public static bool RenamePreset(Configuration c, string o, string n) => Rename(c, o, n);
public static void ResetActivePresetToDefaults(Configuration c) => ResetActive(c);
public static bool SwitchPreset(Configuration c, string n, bool pos) => Switch(c, n, pos);
internal static readonly FieldInfo[] Pf = typeof(PresetPayload).GetFields();
internal static readonly (FieldInfo PayloadField, FieldInfo ConfigField, PresetScopeMask Flag)[] Entries =
[
(typeof(PresetPayload).GetField(nameof(PresetPayload.Theme))!, typeof(Configuration).GetField(nameof(Configuration.Theme))!, PresetScopeMask.Theme),
(typeof(PresetPayload).GetField(nameof(PresetPayload.PlayerCastBar))!, typeof(Configuration).GetField(nameof(Configuration.PlayerCastBar))!, PresetScopeMask.PlayerCastBar),
(typeof(PresetPayload).GetField(nameof(PresetPayload.TargetCastBar))!, typeof(Configuration).GetField(nameof(Configuration.TargetCastBar))!, PresetScopeMask.TargetCastBar),
(typeof(PresetPayload).GetField(nameof(PresetPayload.PlayerFrame))!, typeof(Configuration).GetField(nameof(Configuration.PlayerFrame))!, PresetScopeMask.PlayerFrame),
(typeof(PresetPayload).GetField(nameof(PresetPayload.TargetFrame))!, typeof(Configuration).GetField(nameof(Configuration.TargetFrame))!, PresetScopeMask.TargetFrame),
(typeof(PresetPayload).GetField(nameof(PresetPayload.TargetOfTargetFrame))!, typeof(Configuration).GetField(nameof(Configuration.TargetOfTargetFrame))!, PresetScopeMask.TargetOfTargetFrame),
(typeof(PresetPayload).GetField(nameof(PresetPayload.FocusFrame))!, typeof(Configuration).GetField(nameof(Configuration.FocusFrame))!, PresetScopeMask.FocusFrame),
(typeof(PresetPayload).GetField(nameof(PresetPayload.PartyList))!, typeof(Configuration).GetField(nameof(Configuration.PartyList))!, PresetScopeMask.PartyList),
(typeof(PresetPayload).GetField(nameof(PresetPayload.EnemyList))!, typeof(Configuration).GetField(nameof(Configuration.EnemyList))!, PresetScopeMask.EnemyList),
(typeof(PresetPayload).GetField(nameof(PresetPayload.NamePlates))!, typeof(Configuration).GetField(nameof(Configuration.NamePlates))!, PresetScopeMask.NamePlates),
];
private static readonly JsonSerializerSettings Js = new()
{
ObjectCreationHandling = ObjectCreationHandling.Replace, MissingMemberHandling = MissingMemberHandling.Ignore, NullValueHandling = NullValueHandling.Ignore
};
public static object CloneObj(object s) => JsonConvert.DeserializeObject(JsonConvert.SerializeObject(s, Js), s.GetType(), Js)!;
public static T Clone<T>(T s) where T : class => (T)CloneObj(s);
public static void Populate(object d, object s) => JsonConvert.PopulateObject(JsonConvert.SerializeObject(s, Js), d, Js);
public static PresetPayload CapturePayload(Configuration c, PresetScopeMask s)
{
var p = new PresetPayload();
foreach (var e in Entries) if (s.HasFlag(e.Flag)) e.PayloadField.SetValue(p, CloneObj(e.ConfigField.GetValue(c)!));
return p;
}
public static void ApplyInPlace(Configuration c, PresetPayload p, PresetScopeMask s)
{
bool kp = s.HasFlag(PresetScopeMask.ModulePositions);
foreach (var e in Entries)
{
var src = e.PayloadField.GetValue(p);
if (src == null || !s.HasFlag(e.Flag)) continue;
var dst = e.ConfigField.GetValue(c)!;
var sv = dst is HudPosConfig d0 ? (d0.NormX, d0.NormY, d0.HasNormalizedPosition, d0.OffsetX, d0.OffsetY) : default;
var svTot = e.Flag == PresetScopeMask.TargetOfTargetFrame && dst is UnitFrameConfig u0 ? (u0.AnchorToTargetFrame, u0.TotAnchor, u0.TotGap, u0.TotOffsetX, u0.TotOffsetY) : default;
if (dst is GlobalThemeConfig gt) gt.CustomJobColors = null;
Populate(dst, src);
if (dst is HudPosConfig d1 && d1 is not NamePlateConfig)
{
d1.AnchorToVanillaHud = false;
if (!kp)
{
(d1.NormX, d1.NormY, d1.HasNormalizedPosition, d1.OffsetX, d1.OffsetY) = sv;
if (e.Flag == PresetScopeMask.TargetOfTargetFrame && dst is UnitFrameConfig u1) (u1.AnchorToTargetFrame, u1.TotAnchor, u1.TotGap, u1.TotOffsetX, u1.TotOffsetY) = svTot;
}
}
}
ConfigSanitizer.Sanitize(c);
JobPalette.Sync(c.Theme);
}
public static void EnsureInitialized(Configuration c)
{
c.Presets ??= [];
if (c.Presets.Count == 0)
{
string n = string.IsNullOrWhiteSpace(c.ActivePresetName) ? "默认预设" : c.ActivePresetName.Trim();
c.Presets.Add(new() { Name = n, Data = CapturePayload(c, PresetScopeMask.All) });
c.ActivePresetName = n;
}
else if (Find(c, c.ActivePresetName) == null) c.ActivePresetName = c.Presets[0].Name;
}
public static UserPresetEntry? Find(Configuration c, string? n) => string.IsNullOrWhiteSpace(n) ? null : c.Presets.Find(p => p.Name == n);
public static void SyncActivePresetFromLive(Configuration c)
{
EnsureInitialized(c);
if (Find(c, c.ActivePresetName) is { } a)
{
a.Data = CapturePayload(c, PresetScopeMask.All);
a.UpdatedAtUtc = DateTime.UtcNow;
}
}
public static bool Switch(Configuration c, string n, bool pos)
{
if (Find(c, n) is not { } e) return false;
ApplyInPlace(c, e.Data, pos ? PresetScopeMask.All : PresetScopeMask.AllStyles);
c.ActivePresetName = e.Name;
return true;
}
public static UserPresetEntry Create(Configuration c, string raw, string d, PresetPayload p)
{
var e = new UserPresetEntry
{
Name = UniqueName(c, raw), Description = d.Trim(), Data = Clone(p)
};
c.Presets.Add(e);
return e;
}
public static bool Rename(Configuration c, string o, string n)
{
string t = n.Trim();
if (t.Length == 0 || Find(c, o) is not { } e || (o != t && Find(c, t) != null)) return false;
e.Name = t;
e.UpdatedAtUtc = DateTime.UtcNow;
if (c.ActivePresetName == o) c.ActivePresetName = t;
return true;
}
public static bool Delete(Configuration c, string n)
{
int i = c.Presets.Count <= 1 ? -1 : c.Presets.FindIndex(p => p.Name == n);
if (i < 0) return false;
bool act = c.ActivePresetName == n;
c.Presets.RemoveAt(i);
if (act) Switch(c, c.Presets[0].Name, false);
return true;
}
public static void ResetActive(Configuration c)
{
var def = new Configuration();
var p = CapturePayload(def, PresetScopeMask.All);
ApplyInPlace(c, p, PresetScopeMask.All);
if (Find(c, c.ActivePresetName) is { } a)
{
a.Data = p;
a.UpdatedAtUtc = DateTime.UtcNow;
}
}
public static int CountEnabled(PresetPayload d)
{
int n = 0;
foreach (var e in Entries) if (e.Flag != PresetScopeMask.Theme && e.PayloadField.GetValue(d) is HudPosConfig h && h.Enabled) n++;
return n;
}
public static string UniqueName(Configuration c, string raw)
{
string b = string.IsNullOrWhiteSpace(raw) ? "新预设" : raw.Trim();
if (Find(c, b) == null) return b;
for (int i = 2; i < 999; i++) if (Find(c, $"{b} {i}") == null) return $"{b} {i}";
return $"{b} {DateTime.UtcNow:HHmmss}";
}
}
internal static class PresetShareCodec
{
public const int CurrentFormatVersion = 1;
public const string Prefix = "FELVUI1:";
private static readonly JsonSerializerSettings Js = new()
{
NullValueHandling = NullValueHandling.Ignore, ObjectCreationHandling = ObjectCreationHandling.Replace, MaxDepth = 16
};
public static string Encode(PresetShareEnvelope e)
{
var p = new PresetPayload();
foreach (var en in PresetManager.Entries) if (e.Scope.HasFlag(en.Flag)) en.PayloadField.SetValue(p, en.PayloadField.GetValue(e.Payload));
var f = new PresetShareEnvelope
{
Name = string.IsNullOrWhiteSpace(e.Name) ? "未命名预设" : e.Name.Trim(), Description = e.Description?.Trim() ?? "", Scope = e.Scope, Payload = p
};
using var ms = new MemoryStream();
using (var gz = new GZipStream(ms, CompressionLevel.SmallestSize, true)) gz.Write(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(f, Js)));
return Prefix + Convert.ToBase64String(ms.ToArray());
}
public static bool TryDecode(string? raw, out PresetShareEnvelope? env, out string err)
{
env = null;
err = "";
if (string.IsNullOrWhiteSpace(raw) || raw.Length > 262_144)
{
err = "分享码为空或超限。";
return false;
}
var sb = new StringBuilder(raw.Length);
foreach (char c in raw) if (!char.IsWhiteSpace(c)) sb.Append(c);
string cl = sb.ToString();
if (!cl.StartsWith(Prefix, StringComparison.Ordinal))
{
err = "需以 FELVUI1: 开头。";
return false;
}
try
{
using var gz = new GZipStream(new MemoryStream(Convert.FromBase64String(cl[8..])), CompressionMode.Decompress);
using var o = new MemoryStream();
byte[] b = new byte[4096];
int t = 0, r;
while ((r = gz.Read(b)) > 0)
{
if ((t += r) > 524_288)
{
err = "解压超限。";
return false;
}
o.Write(b, 0, r);
}
var pd = JsonConvert.DeserializeObject<PresetShareEnvelope>(Encoding.UTF8.GetString(o.ToArray()), Js);
if (pd?.Payload == null || pd.FormatVersion != 1)
{
err = "版本或内容无效。";
return false;
}
PresetScopeMask a = 0;
foreach (var en in PresetManager.Entries) if (en.PayloadField.GetValue(pd.Payload) != null) a |= en.Flag;
if (a == 0)
{
err = "无模块配置。";
return false;
}
pd.Scope = a | (pd.Scope & PresetScopeMask.ModulePositions);
env = pd;
return true;
}
catch (Exception ex)
{
err = $"解析失败 ({ex.GetType().Name})。";
return false;
}
}
}
internal sealed unsafe class UiTextureLibrary(ITextureProvider tp, IPluginLog log) : IDisposable
{
public const float ShPadX = .16f, ShPadY = .12f, SqPad = .16f;
public static readonly string[] StyleLabels = ["柔和光泽", "纯平极简", "玻璃高光", "极简微渐变", "前沿提亮", "毛玻璃微光", "丝绸微倒角", "微斜纹科技", "工业哑光"];
private readonly nint[] _b = new nint[StyleLabels.Length];
private nint _sp, _su, _sd, _sq;
private bool _init, _dis;
public Texture* SparkTexture => (Texture*)_sp;
public Texture* ShieldGlowUpTexture => (Texture*)_su;
public Texture* ShieldGlowDownTexture => (Texture*)_sd;
public Texture* SquareGlowTexture => (Texture*)_sq;
public Texture* GetBar(BarTextureStyle s) => (Texture*)((uint)s < (uint)_b.Length && _b[(int)s] != 0 ? _b[(int)s] : _b[0]);
public void Initialize()
{
if (_init || _dis) return;
_init = true;
try
{
Func<float, float, float>[] ev = [Sm, (_, _) => 1f, (_, v) => v < .05f ? 1 : v < .46f ? L(.98f, .84f, (v - .05f) / .41f) : v < .5f ? L(.76f, .66f, (v - .46f) / .04f) : L(.68f, .82f, (v - .5f) * 2), (_, v) => L(1, .88f, v), (u, v) => Math.Clamp(Sm(u, v) * L(.84f, 1.05f, MathF.Pow(u, 1.3f)), 0, 1), (_, v) => v < .04f ? 1 : v < .14f ? L(.98f, .88f, (v - .04f) * 10) : v < .55f ? L(.88f, .78f, (v - .14f) / .41f) : L(.78f, .68f, (v - .55f) / .45f), (_, v) => v < .08f ? L(.98f, .9f, v / .08f) : v < .5f ? L(.9f, .94f, MathF.Sin((v - .08f) / .42f * MathF.PI)) : v > .9f ? L(.74f, .64f, (v - .9f) * 10) : L(.9f, .74f, (v - .5f) / .4f), (u, v) => { float p = (u + v) * 8; return Math.Clamp(L(.96f, .82f, v) + (p - MathF.Floor(p) < .5f ? .03f : -.03f), 0, 1); }, Ef];
for (int i = 0; i < _b.Length; i++)
{
int w = i == 1 ? 8 : i == 8 ? 128 : 64;
int h = i == 1 ? 8 : 64;
var fn = ev[i];
_b[i] = Build($"FB{i}", w, h, (x, y) => { byte v = (byte)MathF.Round(Math.Clamp(fn((float)x / (w - 1), (float)y / (h - 1)), 0, 1) * 255); return (v, v, v, 255); });
}
_sp = Build("FSp", 32, 64, (x, y) => { float v = (y + .5f) / 64, d = MathF.Abs((x + .5f) / 32 - .5f) * 2; float a = (MathF.Exp(-d * d * 46) + MathF.Exp(-d * d * 5.2f) * .55f * Math.Clamp(1 - d, 0, 1)) * MathF.Min(S0(0, .14f, v), S0(1, .86f, v)); return (255, 255, 255, (byte)MathF.Round(Math.Clamp(a, 0, 1) * 255)); });
_su = Sh("FSu", true);
_sd = Sh("FSd", false);
_sq = Build("FSq", 80, 80, (x, y) => { float dx = MathF.Abs(((x + .5f) / 80 - .5f) * (1 + 2 * SqPad)) - .46f; float dy = MathF.Abs(((y + .5f) / 80 - .5f) * (1 + 2 * SqPad)) - .46f; float sd = new Vector2(MathF.Max(dx, 0), MathF.Max(dy, 0)).Length() + MathF.Min(MathF.Max(dx, dy), 0) - .04f; return (255, 255, 255, (byte)MathF.Round(Glow(sd, .155f, .11f) * 255)); });
}
catch (Exception ex)
{
log.Error(ex, "[FElvUI] Tex init failed.");
}
}
public bool ContainsTexture(Texture* t)
{
if (t == null) return false;
nint p = (nint)t;
if (p == _sp || p == _su || p == _sd || p == _sq) return true;
foreach (nint b in _b) if (b == p) return true;
return false;
}
private nint Sh(string n, bool up)
{
const float a = .75f;
Vector2[] v = up ? [new(.5f * a, .056f), new(.917f * a, .228f), new(.917f * a, .807f), new(.083f * a, .807f), new(.083f * a, .228f)] : [new(.083f * a, .193f), new(.917f * a, .193f), new(.917f * a, .772f), new(.5f * a, .944f), new(.083f * a, .772f)];
return Build(n, 80, 100, (x, y) => { var pt = new Vector2((((x + .5f) / 80 - .5f) * (1 + 2 * ShPadX) + .5f) * a, ((y + .5f) / 100 - .5f) * (1 + 2 * ShPadY) + .5f); float ms = float.MaxValue; bool po = false, ne = false; for (int i = 0; i < 5; i++) { var e = v[(i + 1) % 5] - v[i]; var w = pt - v[i]; ms = MathF.Min(ms, (w - e * Math.Clamp(Vector2.Dot(w, e) / MathF.Max(1e-8f, e.LengthSquared()), 0, 1)).LengthSquared()); float cr = e.X * w.Y - e.Y * w.X; if (cr > 1e-7f) po = true; else if (cr < -1e-7f) ne = true; } return (255, 255, 255, (byte)MathF.Round(Glow((po && ne ? MathF.Sqrt(ms) : -MathF.Sqrt(ms)) - .028f, .115f, .082f) * 255)); });
}
private nint Build(string n, int w, int h, Func<int, int, (byte R, byte G, byte B, byte A)> fn)
{
byte[] buf = new byte[w * h * 4];
for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
{
var (r, g, b, a) = fn(x, y);
int i = (y * w + x) * 4;
buf[i] = r;
buf[i + 1] = g;
buf[i + 2] = b;
buf[i + 3] = a;
}
return tp.ConvertToKernelTexture(tp.CreateFromRaw(RawImageSpecification.Rgba32(w, h), buf, n), false);
}
private static float Ef(float u, float v)
{
float vert = v < .05f ? L(1f, .95f, v / .05f) : v <= .89f ? L(.95f, .90f, (v - .05f) / .84f) : L(.90f, .78f, (v - .89f) / .11f);
float horiz = u < .92f ? L(.96f, .99f, u / .92f) : 1f;
float lead = (u > .92f ? S0(.92f, .99f, u) * .06f : 0f) + (u >= .984f && v <= .94f ? .05f : 0f);
return Math.Clamp(vert * horiz + lead, 0f, 1f);
}
private static float Sm(float _, float v) => v < .06f ? L(1, .94f, v / .06f) : v < .42f ? L(.94f, .98f, MathF.Sin((v - .06f) / .36f * MathF.PI)) : L(.92f, .62f, MathF.Pow((v - .42f) / .58f, 1.15f));
private static float Glow(float sd, float end, float fs)
{
if (sd <= -.024f) return 0;
if (sd < 0) return S0(-.024f, 0, sd);
float t = MathF.Max(0, sd - .022f) / .048f;
return sd <= .022f ? 1 : Math.Clamp(MathF.Exp(-t * t) * .9f * S0(end, fs, sd), 0, 1);
}
private static float L(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0, 1);
private static float S0(float e0, float e1, float x)
{
float t = Math.Clamp((x - e0) / (e1 - e0), 0, 1);
return t * t * (3 - 2 * t);
}
private void Rel(ref nint p)
{
if (p == 0) return;
try
{
((Texture*)p)->DecRef();
}
catch (Exception ex)
{
log.Warning($"[FElvUI] DecRef: {ex.Message}");
}
p = 0;
}
public void Dispose()
{
if (_dis) return;
_dis = true;
for (int i = 0; i < _b.Length; i++) Rel(ref _b[i]);
Rel(ref _sp);
Rel(ref _su);
Rel(ref _sd);
Rel(ref _sq);
}
}
