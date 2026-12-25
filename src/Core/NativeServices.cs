using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Group;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using FFXIVClientStructs.FFXIV.Client.System.Framework;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Arrays;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Common.Math;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit;
using KamiToolKit.Overlay.UiOverlay;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using Lumina.Text;
using ActS = Lumina.Excel.Sheets.Action;
using CmpS = Lumina.Excel.Sheets.Companion;
using OrnS = Lumina.Excel.Sheets.Ornament;
using StS = Lumina.Excel.Sheets.Status;
namespace FElvUI.Core;
internal static class Fmt
{
public static readonly string[] Ints = new string[1000], Tns = new string[301], Mns = new string[100];
public static readonly string[] P0 = new string[101], P1 = new string[1001], Box = new string[27];
static Fmt()
{
var ci = CultureInfo.InvariantCulture;
for (int i = 0; i < 1000; i++) Ints[i] = i.ToString(ci);
for (int i = 0; i < 301; i++) Tns[i] = (i * .1f).ToString("0.0", ci);
for (int i = 0; i < 100; i++) Mns[i] = $"{i}m";
for (int i = 0; i <= 100; i++) P0[i] = $"{i}%";
for (int i = 0; i <= 1000; i++) P1[i] = (i * .1f).ToString("0.0", ci) + "%";
Box[0] = "";
for (int i = 0; i < 26; i++) Box[i + 1] = ((char)(0xE071 + i)).ToString();
}
public static FontType Ft(CastFontChoice c) => c switch
{
CastFontChoice.MiedingerMed => FontType.MiedingerMed, CastFontChoice.Miedinger => FontType.Miedinger, CastFontChoice.TrumpGothic => FontType.TrumpGothic, CastFontChoice.Jupiter => FontType.Jupiter, CastFontChoice.JupiterLarge => FontType.JupiterLarge, _ => FontType.Axis
};
public static TextFlags Tf(TextEffectStyle s, bool el)
{
var f = s switch
{
TextEffectStyle.Glare => TextFlags.Glare, TextEffectStyle.Emboss => TextFlags.Emboss, TextEffectStyle.None => TextFlags.None, TextEffectStyle.BoldEdge => TextFlags.Bold | TextFlags.Edge, TextEffectStyle.BoldOnly => TextFlags.Bold, TextEffectStyle.ItalicEdge => TextFlags.Italic | TextFlags.Edge, _ => TextFlags.Edge
};
return el ? f | TextFlags.Ellipsis : f;
}
public static AlignmentType Al(TextAlignMode m, AlignmentType fb) => m switch
{
TextAlignMode.Left => AlignmentType.Left, TextAlignMode.Center => AlignmentType.Center, TextAlignMode.Right => AlignmentType.Right, _ => fb
};
public static readonly string[] FrameAnchorLabels = ["自动 (默认布局)", "条内左侧", "条内居中", "条内右侧", "条外左上", "条外正上", "条外右上", "条外左下", "条外正下", "条外右下", "条外左侧", "条外右侧"];
public static readonly string[] TextAlignLabels = ["自动", "左对齐", "居中", "右对齐"];
public static readonly string[] TextEffectLabels = ["描边", "光晕", "浮雕", "无描边", "加粗+描边", "仅加粗", "斜体+描边"];
public static readonly string[] ResourceFormatLabels = ["缩写数值", "精确数值", "百分比", "当前 / 最大"];
public static readonly string[] SubBarAnchorLabels = ["下方靠右", "下方靠左", "上方靠右", "上方靠左", "外侧右侧", "外侧左侧"];
public static readonly string[] CornerAnchorLabels = ["左上角", "右上角", "左下角", "右下角", "正中"];
public static readonly string[] SelectedPlacementLabels = ["内侧左竖条", "内侧右竖条", "整行高亮框"];
public static readonly string[] FriendlyIconPlacementLabels = ["名字左侧", "名字右侧", "名字正上方", "名字正下方"];
public static readonly string[] NamePlateStatusAnchorLabels = ["名称正上方", "血条正上方", "血条正下方", "血条左侧", "血条右侧"];
public static float Clamp(float v, float mn, float mx, float d) => float.IsFinite(v) ? Math.Clamp(v, mn, mx) : d;
public static Vector4 Vec4(Vector4 v, Vector4 d) => new(Clamp(v.X, 0, 1, d.X), Clamp(v.Y, 0, 1, d.Y), Clamp(v.Z, 0, 1, d.Z), Clamp(v.W, 0, 1, d.W));
public static string Pct(int p) => P0[Math.Clamp(p, 0, 100)];
public static string PctOne(float r) => P1[Math.Clamp((int)MathF.Round(r * 1000f), 0, 1000)];
public static string Int(int v) => (uint)v < 1000u ? Ints[v] : v.ToString(CultureInfo.InvariantCulture);
public static string Tenth(float v) => v is >= 0 and <= 30 ? Tns[(int)MathF.Round(v * 10)] : v.ToString("0.0", CultureInfo.InvariantCulture);
public static string FormatRemaining(float s, float dec = 0) => !float.IsFinite(s) || s <= 0 ? Ints[0] : s >= 60 ? (s < 6000 ? Mns[(int)(s / 60)] : $"{(int)(s / 60)}m") : dec > .05f && s < dec ? Tenth(s) : Int((int)MathF.Ceiling(s));
public static string Abbrev(uint v) => v >= 1_000_000u ? $"{v / 1e6f:0.0}M" : v >= 1000u ? $"{v / 1e3f:0.0}K" : Int((int)v);
public static string AbbrevUnit(uint v) => v >= 1_000_000u ? $"{v / 1e6f:0.00}M" : v >= 10_000u ? $"{v / 1e3f:0.0}K" : v.ToString("N0", CultureInfo.InvariantCulture);
public static string CastTime(float el, float tot, float p, bool ch, CastTimeFormat f, int d)
{
if (f == CastTimeFormat.Percent) return Pct((int)MathF.Round(p * 100));
float a = ch ? el : Math.Clamp(el, 0, tot), r = ch ? el : MathF.Max(0, tot - el);
string N(float x) => d == 1 ? Tenth(x) : x.ToString(d == 0 ? "0" : "0.00", CultureInfo.InvariantCulture);
return f switch
{
CastTimeFormat.Remaining => N(r), CastTimeFormat.RemainingSlashTotal => $"{N(r)} / {N(tot)}", CastTimeFormat.Elapsed => N(a), _ => $"{N(a)} / {N(tot)}"
};
}
public static float EstimateTextWidth(string? t, uint fs, float pad, float mn, float mx)
{
if (string.IsNullOrEmpty(t)) return 0;
float u = 0;
foreach (char c in t) u += c >= 0x2E80 || c is >= '\uE071' and <= '\uE08A' ? 1.18f : c is '.' or ',' or ':' or ' ' or '|' or '/' or '(' or ')' or '[' or ']' or '\'' ? .4f : .66f;
return Math.Clamp(MathF.Ceiling(u * fs + pad), MathF.Min(mn, mx), MathF.Max(mn, mx));
}
}
internal sealed unsafe class EntityNameCache
{
private struct S
{
public uint E, T;
public ulong W0, W1;
public int L;
public string? N;
}
private readonly S[] _s = new S[512];
private uint _seq;
public string Span(uint eid, ReadOnlySpan<byte> sp)
{
fixed (byte* p = sp) return GetFromUtf8(eid, (nint)p, sp.Length);
}
public string GetFromUtf8(uint eid, nint ptr, int max = 64)
{
if (ptr == 0 || max <= 0) return "";
byte* p = (byte*)ptr;
int l = 0;
while (l < max && p[l] != 0) l++;
if (l == 0) return "";
ulong w0 = 0, w1 = 0;
for (int i = 0; i < Math.Min(8, l); i++) w0 |= (ulong)p[i] << (i * 8);
for (int i = 8; i < Math.Min(16, l); i++) w1 |= (ulong)p[i] << ((i - 8) * 8);
if (l > 16)
{
ulong h = 14695981039346656037UL;
for (int i = 16; i < l; i++) h = (h ^ p[i]) * 1099511628211UL;
w1 ^= h;
}
int st = (int)((eid * 2654435761u) >> 23), victim = st, empty = -1;
uint oldAge = 0;
for (int i = 0; i < 16; i++)
{
int ix = (st + i) & 511;
ref var s = ref _s[ix];
if (s.E == eid && s.L == l && s.W0 == w0 && s.W1 == w1 && s.N != null) return s.N;
if (s.N == null && empty == -1) empty = ix;
uint age = unchecked(_seq - s.T);
if (age >= oldAge)
{
oldAge = age;
victim = ix;
}
}
if (empty >= 0) victim = empty;
string str = Encoding.UTF8.GetString(p, l);
unchecked { _seq++; }
_s[victim] = new() { E = eid, T = _seq, W0 = w0, W1 = w1, L = l, N = str };
return str;
}
}
internal readonly unsafe struct UiFrameContext(float dt, Character* lp, GameObject* tgt, GameObject* foc, bool li, bool cb, bool hide, byte job, float lat, bool hLat, bool edit, bool en, FrameCache? c, bool tr = false)
{
public readonly float Dt = dt, Lat = lat, Pulse = c?.Pulse ?? 0, VpW = c?.VpW ?? 1920, VpH = c?.VpH ?? 1080, UiSc = c?.UiSc ?? 1;
public readonly Character* Lp = lp;
public readonly GameObject* Tgt = tgt, Foc = foc;
public readonly uint LpE = lp != null ? lp->EntityId : 0, TgtE = tgt != null ? tgt->EntityId : 0;
public readonly uint FocE = foc != null ? foc->EntityId : 0, Tick = c?.Tick ?? 0, Ep = ConfigSanitizer.Epoch;
public readonly byte Job = job;
public readonly bool Li = li, Cb = cb, Hide = hide, HLat = hLat, Edit = edit, En = en, Tr = tr;
public readonly bool Tank = job is 1 or 3 or 19 or 21 or 32 or 37;
public readonly ReplayState Rep = c?.Rep ?? default;
public readonly FrameCache? Cache = c;
}
internal sealed class TrailBank
{
private struct S
{
public uint E, T;
public float P;
}
private readonly S[] _s = new S[256];
public float Update(uint eid, float hp, float spd, float dt, uint tk)
{
hp = Fmt.Clamp(hp, 0, 1, 0);
if (eid == 0) return hp;
int st = (int)((eid * 2654435761u) >> 24), fb = st;
uint old = 0;
for (int i = 0; i < 8; i++)
{
int ix = (st + i) & 255;
ref var s = ref _s[ix];
if (s.E == eid)
{
s.T = tk;
return s.P = s.P <= hp ? hp : MathF.Max(hp, s.P - (s.P - hp) * MathF.Min(1, dt * Fmt.Clamp(spd, .5f, 15, 4.5f)) - dt * .03f);
}
uint age = unchecked(tk - s.T);
if (s.E == 0 || age > 600u)
{
s = new()
{
E = eid, T = tk, P = hp
};
return hp;
}
if (age > old)
{
old = age;
fb = ix;
}
}
_s[fb] = new()
{
E = eid, T = tk, P = hp
};
return hp;
}
public void Clear() => Array.Clear(_s);
}
internal sealed unsafe class FrameCache
{
public struct HateE
{
public uint E;
public byte R;
public float P;
}
public struct HaterE
{
public uint E;
public byte P;
}
public struct PartyE
{
public uint E;
public ulong C;
public BattleChara* O;
public nint Np;
}
private struct LS
{
public uint E, T;
public byte L;
}
public readonly HateE[] Hate = new HateE[32];
public readonly HaterE[] Haters = new HaterE[32];
public readonly PartyE[] Party = new PartyE[8];
public readonly EntityNameCache Names = new();
public readonly TrailBank Trails = new();
public readonly CastStaleGuard CG = new();
private readonly LS[] _lt = new LS[512], _st = new LS[512];
public int HateC, HaterC, PartyC;
public bool AnyCb;
public uint Tick;
public float Cl, Pulse, VpW = 1920, VpH = 1080, UiSc = 1;
public ReplayState Rep;
private ushort _terr;
public static bool IsLiveObject(GameObject* o)
{
if (o == null) return false;
var g = GameObjectManager.Instance();
if (g == null) return false;
int idx = o->ObjectIndex;
var arr = g->Objects.IndexSorted;
return (uint)idx < (uint)arr.Length && arr[idx].Value == o;
}
public static GameObject* ResE(uint e)
{
if (e is 0 or 0xE0000000u) return null;
var g = GameObjectManager.Instance();
return g != null ? g->Objects.GetObjectByEntityId(e) : null;
}
public static GameObject* ResO(GameObjectId id)
{
if (id.ObjectId is 0 or 0xE0000000u) return null;
var g = GameObjectManager.Instance();
if (g == null) return null;
var o = g->Objects.GetObjectByGameObjectId(id);
return o != null ? o : g->Objects.GetObjectByEntityId((uint)id.ObjectId);
}
public void BeginFrame(float dt, ushort terr, bool np, bool ne, bool npl)
{
unchecked
{
Tick++;
}
Cl += dt;
Pulse = .5f + .5f * MathF.Sin(Cl * 8.2f);
VanillaHudAnchor.Vp(out VpW, out VpH);
UiSc = VanillaHudAnchor.UiScale();
Rep = CastStaleGuard.GetRep();
CG.Begin(in Rep, dt);
if (terr != _terr)
{
_terr = terr;
Array.Clear(_st);
}
HateC = HaterC = PartyC = 0;
AnyCb = false;
var ui = UIState.Instance();
if (ui != null && (np || ne || npl))
{
if (np)
{
int l = Math.Clamp(ui->Hate.HateArrayLength, 0, Math.Min(32, ui->Hate.HateInfo.Length)), mx = 1;
for (int i = 0; i < l; i++) if (ui->Hate.HateInfo[i].Enmity > mx) mx = ui->Hate.HateInfo[i].Enmity;
for (int i = 0; i < l; i++) if (ui->Hate.HateInfo[i].EntityId != 0) Hate[HateC++] = new()
{
E = ui->Hate.HateInfo[i].EntityId, R = (byte)(i + 1), P = Math.Clamp((float)ui->Hate.HateInfo[i].Enmity / mx, 0, 1)
};
}
if (ne || npl) for (int i = 0; i < Math.Clamp(ui->Hater.HaterCount, 0, Math.Min(32, ui->Hater.Haters.Length)); i++) if (ui->Hater.Haters[i].EntityId != 0) Haters[HaterC++] = new()
{
E = ui->Hater.Haters[i].EntityId, P = (byte)Math.Clamp(ui->Hater.Haters[i].Enmity, 0, 100)
};
}
var hud = AgentHUD.Instance();
if (hud != null && (np || npl)) for (int i = 0; i < Math.Clamp((int)hud->PartyMemberCount, 0, Math.Min(8, hud->PartyMembers.Length)); i++)
{
ref var m = ref hud->PartyMembers[i];
uint eid = m.EntityId;
GameObject* liveObj = eid != 0 ? ResE(eid) : null;
if (liveObj == null && m.Object != null && IsLiveObject((GameObject*)m.Object))
{
liveObj = (GameObject*)m.Object;
if (eid == 0) eid = liveObj->EntityId;
}
BattleChara* bc = liveObj != null && liveObj->IsCharacter() ? (BattleChara*)liveObj : null;
if (bc != null && ((Character*)bc)->InCombat) AnyCb = true;
Party[PartyC++] = new()
{
E = eid, C = m.ContentId, O = bc, Np = m.Name.HasValue ? (nint)m.Name.Value : 0
};
}
if (ne || npl)
{
var nN = NamePlateNumberArray.Instance();
var nS = NamePlateStringArray.Instance();
if (nN != null && nS != null) for (int i = 0; i < Math.Clamp(nN->ActiveNamePlateCount, 0, Math.Min(nN->ObjectData.Length, nS->Target.Length)); i++)
{
uint e = nN->ObjectData[i].EntityId;
if (e == 0) continue;
byte l = nS->Target[i].HasValue ? NativeTargetLetterHelper.ExtractBoxedLetterByte(nS->Target[i].Value, true) : (byte)0;
if (l == 0 && (uint)i < (uint)nS->Name.Length && nS->Name[i].HasValue) l = NativeTargetLetterHelper.ExtractBoxedLetterByte(nS->Name[i].Value, false);
if (l != 0) Store(e, l);
}
var eN = EnemyListNumberArray.Instance();
var eS = EnemyListStringArray.Instance();
if (eN != null && eS != null) for (int i = 0; i < Math.Clamp(eN->EnemyCount, 0, Math.Min(eN->Enemies.Length, eS->Members.Length)); i++) if (eN->Enemies[i].ActiveInList && eS->Members[i].EnemyName.HasValue && eN->Enemies[i].EntityId != 0) Store(unchecked((uint)eN->Enemies[i].EntityId), NativeTargetLetterHelper.ExtractBoxedLetterByte(eS->Members[i].EnemyName.Value, false));
}
}
public bool HateOf(uint e, out byte r, out float p)
{
for (int i = 0; i < HateC; i++) if (Hate[i].E == e)
{
r = Hate[i].R;
p = Hate[i].P;
return true;
}
r = 0;
p = 0;
return false;
}
public bool HaterOf(uint e, out int p)
{
for (int i = 0; i < HaterC; i++) if (Haters[i].E == e)
{
p = Haters[i].P;
return true;
}
p = 0;
return false;
}
public bool InParty(uint e)
{
for (int i = 0; i < PartyC; i++) if (Party[i].E == e) return true;
var gm = GroupManager.Instance();
var g = gm != null ? gm->GetGroup() : null;
if (g != null) for (int i = 0; i < Math.Clamp((int)g->MemberCount, 0, g->PartyMembers.Length); i++) if (g->PartyMembers[i].EntityId == e) return true;
return false;
}
public byte GetLtr(uint e)
{
if (e == 0) return 0;
int st = (int)((e * 2654435761u) >> 23);
for (int i = 0; i < 16; i++)
{
int ix = (st + i) & 511;
if (_lt[ix].E == e && _lt[ix].T == Tick) return _lt[ix].L;
}
for (int i = 0; i < 16; i++)
{
int ix = (st + i) & 511;
if (_st[ix].E == e) return _st[ix].L;
}
return 0;
}
public void Store(uint e, byte l)
{
if (e == 0 || l is 0 or > 26) return;
int st = (int)((e * 2654435761u) >> 23), victim = st, empty = -1;
uint oldAge = 0;
for (int i = 0; i < 16; i++)
{
int ix = (st + i) & 511;
ref var s = ref _st[ix];
if (s.E == e)
{
victim = ix;
empty = -2;
break;
}
if (s.E == 0 && empty == -1) empty = ix;
uint age = unchecked(Tick - s.T);
if (age >= oldAge)
{
oldAge = age;
victim = ix;
}
}
if (empty >= 0) victim = empty;
_lt[victim] = _st[victim] = new() { E = e, L = l, T = Tick };
}
public void Reset()
{
Trails.Clear();
CG.Reset();
Array.Clear(_lt);
Array.Clear(_st);
}
}
internal enum CastK
{
Norm, Heal, Raise, LB
}
internal readonly record struct ActMeta(string Name, uint Icon, CastK Kind = CastK.Norm);
internal readonly record struct StDetail(string Name, uint Icon, byte MaxS, bool Disp, byte Cat, byte Prio, byte[] Tt);
internal sealed unsafe class ActionMetadataResolver(IDataManager dm)
{
private readonly ExcelSheet<ActS>? _a = dm.GetExcelSheet<ActS>();
private readonly ExcelSheet<Item>? _it = dm.GetExcelSheet<Item>();
private readonly ExcelSheet<EventItem>? _ei = dm.GetExcelSheet<EventItem>();
private readonly ExcelSheet<GeneralAction>? _ga = dm.GetExcelSheet<GeneralAction>();
private readonly ExcelSheet<Mount>? _mt = dm.GetExcelSheet<Mount>();
private readonly ExcelSheet<CmpS>? _cp = dm.GetExcelSheet<CmpS>();
private readonly ExcelSheet<OrnS>? _or = dm.GetExcelSheet<OrnS>();
private readonly ExcelSheet<CraftAction>? _cr = dm.GetExcelSheet<CraftAction>();
private readonly ExcelSheet<StS>? _st = dm.GetExcelSheet<StS>();
private readonly (ulong K, ActMeta V)[] _ac = new (ulong, ActMeta)[2048];
private readonly (uint K, StDetail V)[] _sc = new (uint, StDetail)[1024];
public static bool KeyPMit(uint i) => i is 1191 or 1193 or 74 or 1175 or 89 or 1176 or 189 or 1178 or 1834 or 1839 or 1218 or 1873 or 297 or 743 or 299 or 849 or 2613 or 160 or 1203 or 1195;
public static bool KeyRMit(uint i) => i is 1193 or 1203 or 1195 or 1221 or 1878 or 3849 or 860 or 2887 or 2685 or 1177;
public ActMeta Act(ActionType t, uint id)
{
ulong k = ((ulong)t << 32) | id;
ref var s = ref _ac[(int)(((k * 11400714819323198485UL) >> 53) & 2047)];
if (s.K == k && s.V.Name != null) return s.V;
var m = Lookup(t, id);
s = (k, m);
return m;
}
public StDetail ResolveStatus(uint id) => St(id);
public StDetail St(uint id)
{
ref var s = ref _sc[(int)(((id * 2654435761u) >> 22) & 1023)];
if (s.K == id && s.V.Tt != null) return s.V;
StDetail d = _st != null && _st.TryGetRow(id, out var r) ? new(r.Name.ToString(), r.Icon, r.MaxStacks, r.CanDispel, r.StatusCategory, r.PartyListPriority, Tt(r.Name.ToString(), r.Description.ToString(), r.CanDispel)) : new("", 0, 0, false, 0, 255, []);
s = (id, d);
return d;
}
public static uint Stacked(in StDetail d, ushort p) => d.Icon == 0 || d.MaxS <= 1 ? d.Icon : d.Icon + (uint)(Math.Clamp(p & 255, 1, d.MaxS) - 1);
public static byte[] Tt(string n, string ds, bool dp)
{
if (n.Length == 0 && ds.Length == 0) return [];
var sb = new SeStringBuilder();
if (n.Length > 0) sb.PushColorRgba(248, 224, 130, 255).Append(n).PopColor();
if (dp) sb.PushColorRgba(56, 232, 255, 255).Append(" [可驱散]").PopColor();
if (ds.Length > 0)
{
if (n.Length > 0) sb.AppendNewLine();
sb.Append(ds);
}
var sp = sb.GetViewAsSpan();
var buf = new byte[sp.Length + 1];
sp.CopyTo(buf);
return buf;
}
private ActMeta Lookup(ActionType t, uint id) => t switch
{
ActionType.Action or ActionType.PvPAction when _a != null && _a.TryGetRow(id, out var a) => new(a.Name.ToString(), a.Icon, Kind(id, in a)), ActionType.Item when _it != null && _it.TryGetRow(id >= 1_000_000 ? id - 1_000_000 : id, out var it) => new(it.Name.ToString(), it.Icon), ActionType.EventItem when _ei != null && _ei.TryGetRow(id, out var e) => new(e.Name.ToString(), e.Icon), ActionType.GeneralAction when _ga != null && _ga.TryGetRow(id, out var g) => new(g.Name.ToString(), g.Icon > 0 ? (uint)g.Icon : 0), ActionType.Mount when _mt != null && _mt.TryGetRow(id, out var m) => new(m.Singular.ToString(), m.Icon), ActionType.Companion when _cp != null && _cp.TryGetRow(id, out var c) => new(c.Singular.ToString(), c.Icon), ActionType.Ornament when _or != null && _or.TryGetRow(id, out var o) => new(o.Singular.ToString(), o.Icon), ActionType.CraftAction when _cr != null && _cr.TryGetRow(id, out var cr) => new(cr.Name.ToString(), cr.Icon), _ => _a != null && _a.TryGetRow(id, out var fb) ? new(fb.Name.ToString(), fb.Icon, Kind(id, in fb)) : new("", 0)
};
private static CastK Kind(uint id, in ActS a) => a.ActionCategory.RowId == 9 ? CastK.LB : a.DeadTargetBehaviour == 1 || id is 125 or 173 or 3603 or 7523 or 24287 or 18317 ? CastK.Raise : !a.CanTargetHostile && (a.CanTargetParty || a.CanTargetSelf || a.CanTargetAlly) ? CastK.Heal : CastK.Norm;
public static string VanillaCastName()
{
var m = RaptureAtkUnitManager.Instance();
var a = m != null ? (AddonCastBar*)m->GetAddonByName("_CastBar") : null;
return a != null && !a->CastName.IsEmpty ? a->CastName.ToString() : "";
}
}
internal sealed unsafe class NativeTooltip : IDisposable
{
private byte* _b = (byte*)NativeMemory.AllocZeroed(2048);
private ushort _id;
private bool _d;
public void Show(AtkResNode* n, byte[]? b)
{
if (_d || _b == null || n == null || b is not { Length: > 1 }) return;
var m = RaptureAtkUnitManager.Instance();
var a = m != null ? m->GetAddonByNode(n) : null;
var s = AtkStage.Instance();
if (a == null || s == null) return;
WritePayloadForTest(b);
_id = a->Id;
s->TooltipManager.ShowTooltip(a->Id, n, _b);
}
public void Hide()
{
if (_id == 0) return;
var s = AtkStage.Instance();
if (s != null) s->TooltipManager.HideTooltip(_id, false);
_id = 0;
}
internal void WritePayloadForTest(byte[] b)
{
if (_b == null) return;
int n = Math.Min(b.Length, 2047);
Marshal.Copy(b, 0, (nint)_b, n);
_b[n] = 0;
}
internal nint ReadPayloadPtrForTest() => (nint)_b;
public void Dispose()
{
if (_d) return;
_d = true;
Hide();
if (_b != null)
{
NativeMemory.Free(_b);
_b = null;
}
}
}
internal sealed class ModuleCircuitBreaker
{
private static readonly int[] W = [60, 300, 1800];
private int _sk, _i;
public bool ShouldRun()
{
if (_sk > 0)
{
_sk--;
return false;
}
return true;
}
public void RecordFailure(Exception ex, string id, System.Action? onTrip)
{
_sk = W[Math.Min(_i, 2)];
_i = Math.Min(_i + 1, 2);
Plugin.Log?.Error(ex, $"[FElvUI] {id} faulted; skip {_sk}f.");
onTrip?.Invoke();
}
public void RecordSuccess() => _i = 0;
}
internal sealed unsafe class LatencyTracker
{
private bool _i, _p;
private ushort _l, _q;
private long _ts;
public float MeasuredLatencyMs { get; private set; } public bool HasSample { get; private set; } public void Update()
{
var am = ActionManager.Instance();
if (am == null) return;
ushort u = am->LastUsedActionSequence, h = am->LastHandledActionSequence;
if (!_i)
{
_i = true;
_l = u;
return;
}
if (u != _l)
{
_l = u;
_q = u;
_ts = Stopwatch.GetTimestamp();
_p = true;
}
if (!_p) return;
double el = (Stopwatch.GetTimestamp() - _ts) * 1000.0 / Stopwatch.Frequency;
if ((ushort)(h - _q) < 0x8000)
{
_p = false;
if (el is >= 10 and <= 600)
{
MeasuredLatencyMs = HasSample ? MeasuredLatencyMs + ((float)el - MeasuredLatencyMs) * .3f : (float)el;
HasSample = true;
}
}
else if (el > 2000) _p = false;
}
public void Reset()
{
_i = _p = HasSample = false;
MeasuredLatencyMs = 0;
}
}
internal readonly record struct ReplayState(bool In, bool Paused, float Spd, float Pos);
internal sealed unsafe class CastStaleGuard
{
private struct T
{
public uint E, K, Ltk;
public float C, Tot, F;
public bool St, A;
}
private readonly T[] _t = new T[512];
private float _p, _s;
private bool _hp;
private uint _tk;
public static ReplayState GetRep()
{
var u = UIModule.Instance();
if (u == null || !u->InContentsReplay()) return default;
var c = ContentsReplayManager.Instance();
return new(true, c != null && c->PlaybackControls.HasFlag(ContentsReplayPlaybackControl.Paused), c != null && c->PlaybackSpeed > .01f ? Math.Clamp(c->PlaybackSpeed, .1f, 8) : 1, c != null ? c->PositionMs : 0);
}
public void Begin(in ReplayState r, float dt)
{
unchecked { _tk++; }
if (!r.In)
{
_hp = false;
_s = 0;
}
else if (!_hp || MathF.Abs(r.Pos - _p) > 1e-4f)
{
_hp = true;
_p = r.Pos;
_s = 0;
}
else _s += dt;
}
public bool Paused(in ReplayState r) => r.In && (r.Paused || _s >= .15f);
private ref T Slot(uint e, out bool found)
{
int st = (int)((e * 2654435761u) >> 23), victim = st, empty = -1;
uint oldAge = 0;
for (int i = 0; i < 16; i++)
{
int ix = (st + i) & 511;
ref var s = ref _t[ix];
if (s.E == e) { found = true; return ref s; }
uint age = unchecked(_tk - s.Ltk);
if (empty == -1 && (s.E == 0 || age > 1800u)) empty = ix;
if (age >= oldAge)
{
oldAge = age;
victim = ix;
}
}
if (empty >= 0) victim = empty;
found = false;
return ref _t[victim];
}
public bool Active(uint e, Character* ch, CastInfo* ci, in ReplayState r, float dt)
{
ref var t = ref Slot(e, out bool found);
if (ch == null || ci == null || ch->IsDead() || ch->CharacterData.Health == 0 || !ci->IsCasting || ci->ActionId == 0 || ci->TotalCastTime <= .01f)
{
if (found) t = default;
return false;
}
float cu = ci->CurrentCastTime, tot = ci->TotalCastTime;
if (!float.IsFinite(cu) || !float.IsFinite(tot) || cu < -.05f)
{
if (found) t = default;
return false;
}
uint k = ((uint)ci->ActionType << 24) ^ ci->ActionId;
if (!found || t.K != k || MathF.Abs(t.Tot - tot) > .05f || (t.St && cu > .02f && MathF.Abs(cu - t.C) > .01f))
{
t = new() { E = e, K = k, Ltk = _tk, C = cu, Tot = tot, A = cu > .02f && cu < tot - .01f };
return true;
}
t.Ltk = _tk;
if (t.St) return false;
if (MathF.Abs(cu - t.C) > 5e-4f)
{
if (cu > t.C) t.A = true;
t.C = cu;
t.F = 0;
return true;
}
if (Paused(in r)) return t.A || cu > .02f;
if ((t.F += dt) >= (cu <= .001f ? .22f : cu >= tot - .01f ? .2f : .45f))
{
t.St = true;
return false;
}
return true;
}
public void Reset()
{
Array.Clear(_t);
_hp = false;
_s = 0;
}
}
internal static unsafe class NativeTargetLetterHelper
{
public static byte ExtractBoxedLetterByte(byte* p, bool ascii)
{
if (p == null) return 0;
int cd = -1, vs = 0;
for (int i = 0; i < 192 && p[i] != 0; i++)
{
byte b = p[i];
if (b == 2)
{
i = Skip(p, i);
continue;
}
if (b is 0xEE or 0xEF && i + 2 < 192 && p[i + 1] != 0 && p[i + 2] != 0)
{
int cp = ((b & 15) << 12) | ((p[i + 1] & 63) << 6) | (p[i + 2] & 63);
if (b == 0xEE && cp is >= 0xE071 and <= 0xE08A) return (byte)(cp - 0xE070);
if (ascii && b == 0xEF && cp is >= 0xFF21 and <= 0xFF3A) return (byte)(cp - 0xFF20);
vs++;
i += 2;
continue;
}
if (b <= 32 || b == 3) continue;
if (ascii && (b is >= 65 and <= 90 or >= 97 and <= 122) && vs == 0) cd = b >= 97 ? b - 32 : b;
vs++;
}
return ascii && vs == 1 && cd is >= 65 and <= 90 ? (byte)(cd - 64) : (byte)0;
}
private static int Skip(byte* p, int i)
{
int q = i + 2;
if (q >= 192 || p[i + 1] == 0 || p[q] == 0) return i;
byte m = p[q++];
int len = m is >= 1 and < 0xF0 ? m - 1 : -1;
if (m is >= 0xF0 and <= 0xFE)
{
int v = 0;
bool ok = true;
for (int b = 8; b > 0 && ok; b >>= 1) if ((m & b) != 0)
{
if (q >= 192) ok = false;
else v = (v << 8) | p[q++];
}
if (ok) len = v;
}
else if (len < 0) len = 0;
if (len >= 0 && q + len <= 192)
{
int e = q + len;
return e < 192 && p[e] == 3 ? e : e - 1;
}
int sc = i + 1;
while (sc < 192 && p[sc] != 0 && p[sc] != 3) sc++;
return sc;
}
public static byte EnemyBtn(int r)
{
if ((uint)r >= 8) return 0;
var m = RaptureAtkUnitManager.Instance();
var a = m != null ? (AddonEnemyList*)m->GetAddonByName("_EnemyList", 1) : null;
var btn = a != null && a->EnemyOneComponent != null ? a->EnemyOneComponent[r] : null;
return btn != null && btn->ButtonTextNode != null ? ExtractBoxedLetterByte(btn->ButtonTextNode->NodeText.StringPtr.Value, false) : (byte)0;
}
}
internal sealed unsafe class VanillaAddonHider(IAddonLifecycle lc, IPluginLog log) : IDisposable
{
private static readonly AddonEvent[] Ev = [AddonEvent.PostSetup, AddonEvent.PostShow, AddonEvent.PostRefresh, AddonEvent.PostRequestedUpdate, AddonEvent.PostUpdate, AddonEvent.PreDraw];
private sealed class E
{
public required string N;
public bool H, W, R;
}
private readonly Dictionary<string, E> _m = new(StringComparer.Ordinal);
private float _wt;
private bool _d;
public void SetHidden(string n, bool h)
{
if (_d) return;
if (!_m.TryGetValue(n, out var e))
{
e = new()
{
N = n
};
_m[n] = e;
try
{
foreach (var ev in Ev) lc.RegisterListener(ev, n, OnEv);
e.R = true;
}
catch (Exception ex)
{
log.Warning($"[FElvUI] Reg {n}: {ex.Message}");
}
}
if (e.H != h)
{
e.H = h;
Apply(e, !h);
}
}
public void ForceRefresh() => _wt = 1f;
public void Update(float dt)
{
if (_d || (_wt += dt) < .1f) return;
_wt = 0;
foreach (var e in _m.Values) if (e.H || e.W) Apply(e, !e.H);
}
private void OnEv(AddonEvent _, AddonArgs a)
{
try
{
if (_d || !_m.TryGetValue(a.AddonName, out var e) || !e.H) return;
var u = (AtkUnitBase*)a.Addon.Address;
if (u != null && u->RootNode != null)
{
Hide(u);
e.W = true;
}
}
catch (Exception ex)
{
log.Warning($"[FElvUI] Hider OnEv ({a.AddonName}): {ex.Message}");
}
}
private static void Hide(AtkUnitBase* a)
{
if (a->Alpha != 0) a->SetAlpha(0);
if (a->RootNode->Alpha_2 != 0) a->RootNode->SetAlpha(0);
if (a->RootNode->IsVisible()) a->RootNode->ToggleVisibility(false);
}
private static void Apply(E e, bool v)
{
var m = RaptureAtkUnitManager.Instance();
var a = m != null ? m->GetAddonByName(e.N) : null;
if (a == null || a->RootNode == null) return;
if (!v)
{
Hide(a);
e.W = true;
}
else
{
a->SetAlpha(255);
a->RootNode->SetAlpha(255);
a->RootNode->ToggleVisibility(true);
e.W = false;
}
}
public void Dispose()
{
if (_d) return;
_d = true;
foreach (var e in _m.Values)
{
if (e.R) try
{
foreach (var ev in Ev) lc.UnregisterListener(ev, e.N, OnEv);
}
catch (Exception ex)
{
log.Warning($"[FElvUI] Unreg {e.N}: {ex.Message}");
}
if (e.W) Apply(e, true);
}
_m.Clear();
}
}
internal static unsafe class VanillaHudAnchor
{
public static void Vp(out float w, out float h)
{
var d = Device.Instance();
w = d != null && d->Width > 0 ? d->Width : 1920;
h = d != null && d->Height > 0 ? d->Height : 1080;
}
public static float UiScale()
{
float s = AtkUnitBase.GetGlobalUIScale();
return float.IsFinite(s) && s > .01f ? Math.Clamp(s, .5f, 3) : 1;
}
public static void SetVis(OverlayNode? n, bool v)
{
if (n == null) return;
n.IsVisible = v;
AtkResNode* r = n;
if (r != null && r->IsVisible() != v) r->ToggleVisibility(v);
}
public static bool Loaded(string n)
{
var m = RaptureAtkUnitManager.Instance();
return m != null && m->GetAddonByName(n) != null;
}
public static void SyncCol(OverlayNode? n, ref bool sy, bool ch)
{
if (n == null || (sy && !ch)) return;
sy = true;
var m = RaptureAtkUnitManager.Instance();
var a = m != null ? m->GetAddonByNode(n) : null;
if (a != null) a->UpdateCollisionNodeList(false);
}
public static void SyncMerged(bool hi, ref bool hid)
{
var m = RaptureAtkUnitManager.Instance();
var ti = m != null ? m->GetAddonByName("_TargetInfo", 1) : null;
if (ti == null || ti->RootNode == null)
{
if (!hi) hid = false;
return;
}
if (hi && !ti->RootNode->IsVisible()) return;
var cn = ti->GetNodeById(10);
if (cn == null) return;
if (hi)
{
if (cn->Alpha_2 != 0) cn->SetAlpha(0);
if (cn->IsVisible()) cn->ToggleVisibility(false);
hid = true;
}
else if (hid)
{
cn->SetAlpha(255);
if (!cn->IsVisible()) cn->ToggleVisibility(true);
hid = false;
}
}
public static bool TryReadVanillaNormalizedPosition(string nm, bool useCenter, out float nx, out float ny) => ReadPos(nm, useCenter, out nx, out ny);
public static bool ReadPos(string nm, bool ctr, out float nx, out float ny)
{
nx = ny = .5f;
Vp(out float vw, out float vh);
var m = RaptureAtkUnitManager.Instance();
var a = m != null ? m->GetAddonByName(nm) : null;
if (a != null && a->IsVisible)
{
Bounds b = default;
a->GetRootBounds(&b);
if (b.Width > 4 && b.Height > 4)
{
float x = (ctr ? b.Center.X : b.Pos1.X) / MathF.Max(1, vw), y = (ctr ? b.Center.Y : b.Pos1.Y) / MathF.Max(1, vh);
if (x is >= .01f and <= .99f && y is >= .01f and <= .99f)
{
nx = Math.Clamp(x, .02f, .98f);
ny = Math.Clamp(y, .02f, .98f);
return true;
}
}
}
var ac = AddonConfig.Instance();
if (ac != null && ac->IsLoaded && ac->ActiveDataSet != null)
{
var e = Find(ac, nm, ac->ActiveDataSet->CurrentHudLayout);
if (e != null && e->HasValue && e->X is >= 1 and <= 99 && e->Y is >= 1 and <= 99)
{
nx = Math.Clamp(e->X * .01f, .02f, .98f);
ny = Math.Clamp(e->Y * .01f, .02f, .98f);
return true;
}
}
return false;
}
public static bool Rect(OverlayNode? n, out Vector2 tl, out Vector2 sz)
{
tl = sz = Vector2.Zero;
if (n == null) return false;
AtkResNode* r = n;
if (r == null || !r->IsVisible()) return false;
float ps = Ps(r), w = r->Width * (r->ScaleX > .01f ? r->ScaleX : 1) * ps, h = r->Height * (r->ScaleY > .01f ? r->ScaleY : 1) * ps;
if (w < 8 || h < 6) return false;
tl = new(r->X * ps, r->Y * ps);
sz = new(w, h);
return true;
}
public static float Ps(AtkResNode* r)
{
float s = 1;
int g = 0;
for (var p = r != null ? r->ParentNode : null; p != null && g++ < 16; p = p->ParentNode) if (p->ScaleX > .01f) s *= p->ScaleX;
return s > .01f ? s : 1;
}
internal static AddonConfigEntry* Find(AddonConfig* ac, string nm, int l)
{
if (ac == null || !ac->IsLoaded) return null;
if (ac->ActiveDataSet != null && (uint)l < 4u)
{
uint crc = ~0u;
foreach (byte b in Encoding.UTF8.GetBytes($"{nm}_a"))
{
crc ^= b;
for (int j = 0; j < 8; j++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
}
var arr = ac->ActiveDataSet->HudLayoutConfigEntries;
int st = l * 112;
for (int i = st; i < Math.Min(st + 112, arr.Length); i++) if (arr[i].AddonNameHash == ~crc) return (AddonConfigEntry*)Unsafe.AsPointer(ref arr[i]);
}
return ac->GetConfigEntryByAddonName(nm);
}
}
internal static unsafe class VanillaHudLayoutSync
{
public static void Rescue(IPluginLog log)
{
var ac = AddonConfig.Instance();
if (ac == null || !ac->IsLoaded || ac->ActiveDataSet == null) return;
(string N, float X, float Y)[] a = [("_CastBar",50,71.5f),("_ParameterWidget",44.844f,78.287f),("_TargetInfo",50,22), ("_TargetInfoMainTarget",56.38f,83.657f),("_TargetInfoCastBar",50,28),("_FocusTargetInfo",74,44),("_PartyList",12,32),("_EnemyList",12,60)];
int n = 0, l = ac->ActiveDataSet->CurrentHudLayout;
foreach (var (nm, x, y) in a)
{
var e = VanillaHudAnchor.Find(ac, nm, l);
if (e != null && e->HasValue && (e->X is < 0 or > 100 || e->Y is < 0 or > 100))
{
e->X = e->X is < 0 or > 100 ? x : e->X;
e->Y = e->Y is < 0 or > 100 ? y : e->Y;
n++;
}
}
if (n > 0) try
{
ac->HasChanges = true;
ac->ApplyHudLayout();
ac->SaveFile(true);
}
catch (Exception ex)
{
log.Error(ex, "[FElvUI] Rescue failed.");
}
}
}
internal static unsafe class SafeNodeTeardown
{
private static readonly string[] Ovs = ["KTK_Overlay_Back", "KTK_Overlay_Middle", "KTK_Overlay_Higher", "KTK_Overlay_Front"];
public static void DisposePlugin(List<IUiRedrawModule> mods, OverlayController? oc, UiTextureLibrary tex, VanillaAddonHider h, bool init, IPluginLog log)
{
var tr = new HashSet<nint>();
var aff = new HashSet<nint>();
var mgr = RaptureAtkUnitManager.Instance();
if (init)
{
var fw = Framework.Instance();
bool dst = fw != null && fw->IsDestroying;
foreach (var m in mods)
{
if (m.RootOverlayNode is not { } ov) continue;
AtkResNode* rt = ov;
if (rt == null) continue;
var ow = mgr != null ? mgr->GetAddonByNode(rt) : null;
if (ow != null) aff.Add((nint)ow);
Walk((nint)rt, (nint)rt, tr, aff, null, tex, dst, true);
try
{
ov.IsVisible = false;
ov.DetachNode();
}
catch (Exception ex)
{
log.Warning($"[FElvUI] Detach {m.Id}: {ex.Message}");
}
if (rt->ParentNode != null || rt->PrevSiblingNode != null || rt->NextSiblingNode != null) Unlink(rt);
}
Scrub(mgr, tr, aff, false, log);
}
foreach (var m in mods) try
{
m.Dispose();
}
catch (Exception ex)
{
log.Warning($"[FElvUI] Dispose {m.Id}: {ex.Message}");
}
mods.Clear();
if (init) oc?.Dispose();
h.Dispose();
if (init)
{
tex.Dispose();
KamiToolKitLibrary.Dispose();
if (mgr != null) Scrub(mgr, tr, new(), true, log);
}
}
private static void Scrub(RaptureAtkUnitManager* mgr, HashSet<nint> tr, HashSet<nint> aff, bool surv, IPluginLog log)
{
if (mgr == null) return;
foreach (var nm in Ovs) for (int ix = 1; ix <= 2; ix++)
{
var a = mgr->GetAddonByName(nm, ix);
if (a == null) continue;
if (surv && a->RootNode != null) Walk((nint)a->RootNode, 0, tr, aff, a, null, false, false);
var u = &a->UldManager;
if (u->Objects != null) for (int o = 0; o < Math.Min((int)u->ObjectCount, 64); o++)
{
var ob = &u->Objects[o];
if (ob->NodeList == null || ob->NodeCount > 2048) continue;
int w = 0;
for (int k = 0; k < ob->NodeCount; k++) if (!tr.Contains((nint)ob->NodeList[k])) ob->NodeList[w++] = ob->NodeList[k];
for (int k = w; k < ob->NodeCount; k++) ob->NodeList[k] = null;
if (w != ob->NodeCount)
{
ob->NodeCount = (ushort)w;
aff.Add((nint)a);
}
}
if (surv && a->VirtualTable != AtkUnitBase.StaticVirtualTablePointer) a->VirtualTable = AtkUnitBase.StaticVirtualTablePointer;
}
foreach (var ap in aff)
{
var a = (AtkUnitBase*)ap;
try
{
a->UldManager.UpdateDrawNodeList();
if (a->RootNode != null) a->UpdateCollisionNodeList(false);
}
catch (Exception ex)
{
log.Warning($"[FElvUI] Rebuild: {ex.Message}");
}
}
}
private static void Walk(nint start, nint root, HashSet<nint> tr, HashSet<nint> aff, AtkUnitBase* ow, UiTextureLibrary? tx, bool dst, bool nxt)
{
var st = new Stack<nint>(256);
var seen = new HashSet<nint>(256);
var surv = tx == null ? new List<nint>(64) : null;
st.Push(start);
if (ow != null) Seed(&ow->UldManager, st, seen);
while (st.Count > 0 && seen.Count < 16384)
{
nint p = st.Pop();
if (p == 0 || !seen.Add(p)) continue;
var n = (AtkResNode*)p;
if (tx != null)
{
tr.Add(p);
if (n->Type == NodeType.Image) Unbind((AtkImageNode*)n, tx);
}
else if (tr.Contains(p))
{
surv!.Add(p);
if (ow != null) aff.Add((nint)ow);
}
int g = 0;
for (var c = n->ChildNode; c != null && g++ < 512; c = c->PrevSiblingNode) if (!seen.Contains((nint)c)) st.Push((nint)c);
if (nxt && p != root && n->NextSiblingNode != null && !seen.Contains((nint)n->NextSiblingNode)) st.Push((nint)n->NextSiblingNode);
if ((uint)n->Type >= (uint)NodeType.Component)
{
var cp = ((AtkComponentNode*)n)->Component;
if (cp != null) Seed(&cp->UldManager, st, seen);
}
if (tx != null && dst) RestoreVt(n);
}
if (surv != null)
{
foreach (nint p in surv)
{
var n = (AtkResNode*)p;
Unlink(n);
RestoreVt(n);
}
}
}
private static void Seed(AtkUldManager* u, Stack<nint> st, HashSet<nint> seen)
{
if (u->RootNode != null && !seen.Contains((nint)u->RootNode)) st.Push((nint)u->RootNode);
if (u->NodeList != null) for (int i = 0; i < Math.Min((int)u->NodeListCount, 2048); i++) if (u->NodeList[i] != null && !seen.Contains((nint)u->NodeList[i])) st.Push((nint)u->NodeList[i]);
if (u->Objects != null) for (int o = 0; o < Math.Min((int)u->ObjectCount, 64); o++)
{
var ob = &u->Objects[o];
if (ob->NodeList != null) for (int k = 0; k < Math.Min((int)ob->NodeCount, 2048); k++) if (ob->NodeList[k] != null && !seen.Contains((nint)ob->NodeList[k])) st.Push((nint)ob->NodeList[k]);
}
}
private static void Unbind(AtkImageNode* i, UiTextureLibrary tx)
{
if (i->PartsList == null || i->PartsList->Parts == null) return;
for (uint k = 0; k < Math.Min(i->PartsList->PartCount, 64u); k++)
{
var a = i->PartsList->Parts[k].UldAsset;
if (a == null) continue;
if (a->AtkTexture.TextureType == TextureType.KernelTexture && tx.ContainsTexture(a->AtkTexture.KernelTexture))
{
a->AtkTexture.KernelTexture = null;
a->AtkTexture.TextureType = 0;
}
if (a->AtkTexture.Resource != null && tx.ContainsTexture(a->AtkTexture.Resource->KernelTextureObject)) a->AtkTexture.Resource->KernelTextureObject = null;
}
}
private static void Unlink(AtkResNode* n)
{
if (n->PrevSiblingNode != null) n->PrevSiblingNode->NextSiblingNode = n->NextSiblingNode;
if (n->NextSiblingNode != null) n->NextSiblingNode->PrevSiblingNode = n->PrevSiblingNode;
if (n->ParentNode != null)
{
if (n->ParentNode->ChildNode == n) n->ParentNode->ChildNode = n->PrevSiblingNode != null ? n->PrevSiblingNode : n->NextSiblingNode;
if (n->ParentNode->ChildCount > 0) n->ParentNode->ChildCount--;
}
n->ParentNode = n->PrevSiblingNode = n->NextSiblingNode = null;
}
private static void RestoreVt(AtkResNode* n) => n->VirtualTable = (uint)n->Type >= (uint)NodeType.Component ? (AtkResNode.AtkResNodeVirtualTable*)AtkComponentNode.StaticVirtualTablePointer : n->Type switch
{
NodeType.Image => (AtkResNode.AtkResNodeVirtualTable*)AtkImageNode.StaticVirtualTablePointer, NodeType.Text => (AtkResNode.AtkResNodeVirtualTable*)AtkTextNode.StaticVirtualTablePointer, NodeType.NineGrid => (AtkResNode.AtkResNodeVirtualTable*)AtkNineGridNode.StaticVirtualTablePointer, NodeType.Counter => (AtkResNode.AtkResNodeVirtualTable*)AtkCounterNode.StaticVirtualTablePointer, NodeType.Collision => (AtkResNode.AtkResNodeVirtualTable*)AtkCollisionNode.StaticVirtualTablePointer, _ => AtkResNode.StaticVirtualTablePointer
};
}
