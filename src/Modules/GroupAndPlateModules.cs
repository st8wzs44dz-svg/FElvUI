using Dalamud.Plugin.Services;
using FElvUI.Modules.EnemyList;
using FElvUI.Modules.NamePlates;
using FElvUI.Modules.PartyList;
using FElvUI.Ui;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Group;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Arrays;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Nodes;
using KamiToolKit.Overlay.UiOverlay;
using KtkMenu = KamiToolKit.ContextMenu.ContextMenu;
using KtkRes = KamiToolKit.Nodes.ResNode;
namespace FElvUI.Modules;
internal static unsafe class RowUtil
{
public static bool SetCol(KtkRes n, ref bool cur, bool on)
{
if (cur == on) return false;
cur = on;
if (on) n.AddNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
else n.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
return true;
}
public static void ExtractEnemy(ActionMetadataResolver res, StatusManager* sm, uint loc, int mx, bool ownOk, bool mitOk, bool tt, Span<StatusSlotData> dst, ref int cnt)
{
Span<int> sc = stackalloc int[4];
for (int i = 0; i < sm->Status.Length && mx > 0; i++)
{
uint id = sm->Status[i].StatusId;
if (id == 0) continue;
bool own = loc != 0 && sm->Status[i].SourceObject.ObjectId == loc, mit = ActionMetadataResolver.KeyRMit(id);
if (!own && !mit) continue;
var d = res.St(id);
if (d.Icon == 0 || !((own && d.Cat == 2 && ownOk) || (mit && mitOk))) continue;
float rem = sm->Status[i].RemainingTime;
if (!float.IsFinite(rem) || rem < 0) rem = 0;
int rs = sm->Status[i].Param & 255;
byte stacks = d.MaxS > 0 && rs > 1 ? (byte)Math.Min(rs, d.MaxS) : (byte)0;
StatusHelper.InsertTop(dst, sc, mx, ref cnt, mit ? 900 : 700 + (255 - d.Prio) / 4, new() { StatusId = id, IconId = ActionMetadataResolver.Stacked(in d, sm->Status[i].Param), Remaining = rem, Stacks = stacks, IsHighlight = mit, TooltipBytes = tt ? d.Tt : null });
}
}
}
internal sealed unsafe class PartyListModule( PartyListConfig c, UiTextureLibrary tx, VanillaAddonHider h, ActionMetadataResolver r, IPluginLog l, Action s, Action openSet) : HudModuleBase<PartyListConfig>(c, tx, h, r, l, s)
{
private sealed class Row : KtkRes
{
public SBg Out, LBg, EnmB, EnmBB, EnmBF, LDiv, MpD, MpB, Sel;
public SBar HpB;
public STex MpF;
public SIcon JIc;
public SMiniCast Cast;
public SText EnmT, Nm, Hp;
public StatusStripWidget Sts;
public EntityInteract Int;
public StateSig Sig;
public bool Col;
public Row(UiTextureLibrary t, Action sm)
{
IsVisible = false;
RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
Out = new(this);
LBg = new(this);
JIc = new(this);
EnmB = new(this);
EnmT = new(this, FontType.MiedingerMed, 11, AlignmentType.Center);
EnmBB = new(this);
EnmBF = new(this);
LDiv = new(this);
HpB = new(this);
MpD = new(this);
MpB = new(this);
MpF = new(this);
Cast = new(this);
Sel = new(this);
Nm = new(this, FontType.Axis, 12, AlignmentType.Left, true);
Hp = new(this, FontType.MiedingerMed, 11, AlignmentType.Right);
Sts = new(this, 6, t, true);
Int = new(this, sm);
Sts.OnDown += Int.Down;
Sts.OnUp += Int.Up;
Sts.OnHoverMo += Int.ApplyMo;
}
public void Hide()
{
Int.ClearMo();
Int.EntityId = 0;
Sts.Hide();
IsVisible = false;
Sig = default;
}
protected override void Dispose(bool d, bool n)
{
Sts.Dispose();
Int.Dispose();
base.Dispose(d, n);
}
}
private static readonly string[] DNames = ["光之战士", "白魔法师", "黑魔法师", "武士", "暗黑骑士", "贤者", "赤魔法师", "舞者"];
private static readonly byte[] DJobs = [19, 24, 25, 34, 32, 40, 35, 38];
private static readonly byte[][] PTt = new byte[8][];
private readonly Row[] _rows = new Row[8];
private readonly StatusSlotData[] _st = new StatusSlotData[6];
private KtkMenu? _menu;
private uint _selfE;
private float _pc;
private bool _cSync;
public override string Id => "party_list";
public override string DisplayName => "小队列表";
public override string Category => "小队与团队";
protected override string AddonName => "_PartyList";
public override string[] PreviewModeLabels => ["关闭", "4 人小队", "8 人团队"];
public override int DefaultEditPreviewIndex => 1;
protected override bool Ctr => false;
protected override bool WantHide => Cfg.Enabled && Cfg.HideVanillaPartyList;
protected override void OnLayerChanged()
{
_cSync = false;
for (int i = 0; i < 8; i++) if (_rows[i] != null) _rows[i].Sig = default;
}
protected override OverlayNode Make()
{
_cSync = false;
_menu?.Dispose();
var rt = new HudOverlay(ToLay(Cfg.OverlayLayer));
rt.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
_menu = EntityInteract.SelfMenu(() => _selfE, openSet);
for (int i = 0; i < 8; i++)
{
_rows[i] = new(Tex, () => _menu.Open());
_rows[i].AttachNode(rt, NodePosition.AsLastChild);
}
VanillaHudAnchor.SetVis(rt, false);
return rt;
}
protected override void Tick(in UiFrameContext ctx)
{
Hider.SetHidden("_PartyList", ctx.En && WantHide && ctx.Li);
if (Root == null || !Cfg.Enabled || !ctx.Li || ctx.Hide || ctx.Cache == null)
{
for (int i = 0; i < 8; i++) _rows[i]?.Hide();
VanillaHudAnchor.SetVis(Root, false);
return;
}
int cnt = PreviewModeIndex == 1 ? 4 : PreviewModeIndex == 2 ? 8 : ctx.Cache.PartyC;
if (PreviewModeIndex == 0 && (cnt <= 0 || (!Cfg.ShowSolo && cnt <= 1)))
{
for (int i = 0; i < 8; i++) _rows[i].Hide();
VanillaHudAnchor.SetVis(Root, false);
return;
}
VanillaHudAnchor.SetVis(Root, true);
float sc = CalcSc(in ctx, out float ps, out float bw, 3);
float rW = MathF.Max(90, MathF.Round(Cfg.RowWidth * sc)), rH = MathF.Max(18, MathF.Round(Cfg.RowHeight * sc));
float rg = MathF.Round(Fmt.Clamp(Cfg.RowSpacing, 0, 24, 4) * sc), cg = MathF.Round(Fmt.Clamp(Cfg.ColumnSpacing, 0, 24, 6) * sc);
int cols = Cfg.LayoutDirection == PartyLayoutDirection.GridHorizontal ? Math.Clamp(Cfg.GridColumns, 1, 8) : 1, rc = (cnt + cols - 1) / cols;
Root.Position = new(MathF.Round(Cfg.NormX * ctx.VpW / ps), MathF.Round(Cfg.NormY * ctx.VpH / ps));
Root.Size = new(cols * rW + (cols - 1) * cg, rc * rH + (rc - 1) * rg);
bool dC = ctx.Edit, cChg = false;
var gm = GroupManager.Instance();
var grp = gm != null ? gm->GetGroup() : null;
var bTx = Tex.GetBar(Cfg.BarTexture);
if (PreviewModeIndex != 0) _pc += ctx.Dt;
for (int i = 0; i < 8; i++)
{
var r = _rows[i];
if (i >= cnt)
{
r.Hide();
continue;
}
float rx = Cfg.LayoutDirection == PartyLayoutDirection.GridHorizontal ? (i % cols) * (rW + cg) : 0;
float ry = Cfg.LayoutDirection == PartyLayoutDirection.GridHorizontal ? (i / cols) * (rH + rg) : Cfg.LayoutDirection == PartyLayoutDirection.VerticalUp ? (cnt - 1 - i) * (rH + rg) : i * (rH + rg);
r.Position = new(rx, ry);
r.Size = new(rW, rH);
r.IsVisible = true;
uint eid = 0, hp = 0, mHp = 1, mp = 0, mMp = 0, cIc = 0;
byte job = 0, rk = 0;
bool self = false, sel = false, inZ = true, dead = false, ra = false, di = false, cast = false;
float shP = 0, eP = 0, cP = 0, cR = 0;
int inv = 0, stC = 0;
CastK cK = 0;
string nm = "", ov = "", cN = "", cT = "";
if (PreviewModeIndex != 0)
{
eid = 0xF000u + (uint)i;
nm = DNames[i];
job = DJobs[i];
self = i == 0;
sel = i == 2;
dead = i == 3;
ra = i == 3;
di = i == 2;
inv = i == 0 ? 1 : i == 4 ? 2 : 0;
shP = i is 0 or 1 ? .25f : i is 5 or 7 ? .15f : 0;
rk = (byte)(i == 3 ? 0 : i + 1);
eP = rk == 0 ? 0 : Math.Clamp(1 - i * .12f, .2f, 1);
mHp = job is 19 or 32 ? 198_000u : 142_850u;
hp = dead ? 0 : (uint)MathF.Round(mHp * (i == 4 ? .14f : Math.Clamp(.95f - i * .08f + (i == 6 ? MathF.Sin(_pc * 1.5f) * .1f : 0), .1f, 1)));
mMp = 10000;
mp = i == 1 ? 7400u : 8800u;
if (dead) ov = "已复活";
if (Cfg.ShowCastBar && !dead && !(Cfg.CastBarSkipSelf && self) && i is 1 or 2 or 5)
{
if (i == 1)
{
cast = true;
cK = CastK.Raise;
cP = (_pc * .28f) % 1;
cR = (1 - cP) * 6;
cN = "复活";
cIc = 200405;
cT = "武士";
}
else if (i == 2 && Cfg.CastBarFilter == PartyCastBarFilterMode.All)
{
cast = true;
cP = (_pc * .42f) % 1;
cR = (1 - cP) * 2.8f;
cN = "炽炎";
cIc = 200451;
}
else if (i == 5 && Cfg.CastBarFilter != PartyCastBarFilterMode.RaiseAndLbOnly)
{
cast = true;
cK = CastK.Heal;
cP = (_pc * .5f) % 1;
cR = (1 - cP) * 2;
cN = "预后";
cIc = 203665;
}
}
if (Cfg.ShowStatusIcons && Cfg.MaxStatusIcons > 0)
{
PTt[i] ??= ActionMetadataResolver.Tt(di ? "可驱散 Debuff" : $"{nm} 状态", "悬停查看多行状态说明。", di);
_st[stC++] = new()
{
StatusId = 9000u + (uint)i, IconId = di ? 215002u : 211104u, Remaining = MathF.Max(1, 14 - i - _pc % 4), Stacks = (byte)(i == 2 ? 2 : 0), CanDispel = di, Category = (byte)(di ? 2 : 1), IsHighlight = inv != 0 || ra, TooltipBytes = Cfg.ShowStatusTooltips ? PTt[i] : null
};
}
}
else
{
ref readonly var pm = ref ctx.Cache.Party[i];
eid = pm.E;
self = eid != 0 && eid == ctx.LpE;
sel = eid != 0 && eid == ctx.TgtE;
if (pm.O != null)
{
var ch = (Character*)pm.O;
nm = ctx.Cache.Names.Span(eid, pm.O->Name);
job = ch->CharacterData.ClassJob;
hp = ch->CharacterData.Health;
mHp = Math.Max(1, ch->CharacterData.MaxHealth);
mp = ch->CharacterData.Mana;
mMp = ch->CharacterData.MaxMana;
shP = Math.Clamp(ch->CharacterData.ShieldValue / 100f, 0, 1);
dead = ch->IsDead() || hp == 0;
var sm = ch->GetStatusManager();
if (sm != null) ExtractP(sm, ref stC, ref ra, ref inv, ref di);
var ci = Cfg.ShowCastBar && !dead && !(Cfg.CastBarSkipSelf && self) ? pm.O->GetCastInfo() : null;
if (ci != null && ctx.Cache.CG.Active(eid, ch, ci, in ctx.Rep, ctx.Dt))
{
var am = Res.Act((ActionType)ci->ActionType, ci->ActionId);
if (Cfg.CastBarFilter == PartyCastBarFilterMode.All || (Cfg.CastBarFilter == PartyCastBarFilterMode.HealRaiseLbOnly ? am.Kind != 0 : am.Kind is CastK.Raise or CastK.LB))
{
cast = true;
cK = am.Kind;
cP = Math.Clamp(ci->CurrentCastTime / ci->TotalCastTime, 0, 1);
cR = MathF.Max(0, ci->TotalCastTime - ci->CurrentCastTime);
cN = am.Name.Length > 0 ? am.Name : "咏唱中";
cIc = am.Icon;
if (cK == CastK.Raise && Cfg.CastBarShowRaiseTarget)
{
uint rtId = (uint)ci->TargetId.ObjectId;
if (rtId != 0)
{
for (int pj = 0; pj < ctx.Cache.PartyC; pj++)
{
if (ctx.Cache.Party[pj].E != rtId) continue;
string tn = ctx.Cache.Party[pj].O != null ? ctx.Cache.Names.Span(rtId, ctx.Cache.Party[pj].O->Name) : ctx.Cache.Names.GetFromUtf8(rtId, ctx.Cache.Party[pj].Np);
if (tn.Length > 0) cT = tn.Length > 6 ? tn[..6] : tn;
break;
}
if (cT.Length == 0)
{
var to = FrameCache.ResO(ci->TargetId);
if (to != null)
{
string tn = ctx.Cache.Names.Span(to->EntityId, to->Name);
cT = tn.Length > 6 ? tn[..6] : tn;
}
}
}
}
}
}
}
else
{
inZ = false;
var gp = grp != null ? (pm.C != 0 ? grp->GetPartyMemberByContentId(pm.C) : grp->GetPartyMemberByEntityId(eid)) : null;
if (gp != null)
{
nm = gp->NameString;
job = gp->ClassJob;
hp = gp->CurrentHP;
mHp = Math.Max(1, gp->MaxHP);
mp = gp->CurrentMP;
mMp = gp->MaxMP;
shP = Math.Clamp(gp->DamageShield / 100f, 0, 1);
dead = hp == 0;
ov = "其他区域";
}
else
{
nm = ctx.Cache.Names.GetFromUtf8(eid, pm.Np);
ov = "离线";
}
}
if (dead)
{
shP = 0;
ov = ra ? "已复活" : "战斗不能";
}
ctx.Cache.HateOf(eid, out rk, out eP);
}
if (nm.Length == 0) nm = $"队员 {i + 1}";
float hpP = dead ? 0 : Math.Clamp((float)hp / mHp, 0, 1);
float trP = dead ? 0 : PreviewModeIndex != 0 ? (i == 6 ? Math.Clamp(hpP + .14f, 0, 1) : hpP) : ctx.Cache.Trails.Update(eid, hpP, Cfg.DamageTrailSpeed, ctx.Dt, ctx.Tick);
if (self) _selfE = eid;
bool enI = !dC && Cfg.EnableInteraction && PreviewModeIndex == 0;
r.Int.EntityId = eid;
r.Int.Local = self;
r.Int.EnI = enI;
r.Int.EnM = Cfg.EnableNativeContextMenu;
r.Int.EnMo = Cfg.EnableMouseOverTarget;
cChg |= RowUtil.SetCol(r, ref r.Col, enI);
uint pFlags = (sel ? 1u : 0) | (di ? 2u : 0) | (dead ? 4u : 0) | (ra ? 8u : 0) | (inZ ? 16u : 0) | (cast ? 32u : 0) | (self ? 64u : 0) | ((uint)inv << 7) | ((uint)cK << 10) | ((uint)rk << 14) | ((uint)job << 18) | ((uint)PreviewModeIndex << 26);
ulong psa = StateSig.H(ctx.Ep, eid);
psa = StateSig.H(psa, hp);
psa = StateSig.H(psa, mHp);
psa = StateSig.H(psa, mp);
psa = StateSig.H(psa, mMp);
psa = StateSig.H(psa, (int)MathF.Round(trP * 500));
psa = StateSig.H(psa, (int)MathF.Round(shP * 100));
psa = StateSig.H(psa, (int)MathF.Round(eP * 100));
psa = StateSig.H(psa, pFlags);
psa = StateSig.H(psa, cIc);
ulong psb = StateSig.H(14695981039346656037UL, nm);
psb = StateSig.H(psb, ov);
psb = StateSig.H(psb, cN);
psb = StateSig.H(psb, cT);
psb = StateSig.H(psb, (int)MathF.Round(cP * 200));
psb = StateSig.H(psb, (int)MathF.Round(cR * 10));
psb = StateSig.H(psb, ((int)rx << 16) | ((int)ry & 0xFFFF));
psb = StateSig.H(psb, ((int)rW << 16) | ((int)rH & 0xFFFF));
psb = StateSig.H(psb, stC);
for (int si = 0; si < stC; si++)
{
psa = StateSig.H(psa, _st[si].StatusId);
psa = StateSig.H(psa, _st[si].IconId);
psb = StateSig.H(psb, ((int)MathF.Round(_st[si].Remaining * 10) << 10) | (_st[si].Stacks << 2) | (_st[si].CanDispel ? 1 : 0) | (_st[si].IsHighlight ? 2 : 0));
}
var sig = new StateSig(psa, psb);
if (sig == r.Sig && !dC && !r.JIc.PendingCrop && !r.Cast.Ic.PendingCrop && !r.Sts.PendingCrop) continue;
r.Sig = sig;
r.Alpha = inZ ? 1 : Fmt.Clamp(Cfg.OutOfZoneAlpha, .25f, 1, .55f);
var bCol = inv == 2 && Cfg.EnableInvulnHighlight ? Cfg.WalkingDeadBorderColor : di && Cfg.EnableDispellableRowHighlight ? Cfg.DispellableHighlightColor : inv == 1 && Cfg.EnableInvulnHighlight ? Cfg.InvulnBorderColor : Cfg.EnableLowHpAlert && inZ && !dead && hpP * 100 <= Cfg.LowHpThresholdPct ? Cfg.LowHpBorderColor : Cfg.ShowSelectedIndicator && sel && Cfg.SelectedIndicatorPlacement == SelectedIndicatorPlacement.FullBorder ? Cfg.SelectedIndicatorColor : Cfg.BorderColor;
r.Out.Set(0, 0, rW, rH, bCol);
float inH = MathF.Max(10, rH - bw * 2), bX = bw, bW = MathF.Max(40, rW - bw * 2);
if (Cfg.ShowJobIcon || Cfg.ShowEnmityRank || Cfg.ShowEnmityBar)
{
float sw = Cfg.JobSlotWidth > .5f ? MathF.Max(10, MathF.Round(Cfg.JobSlotWidth * sc)) : MathF.Max(inH, MathF.Round(24 * sc));
float eH = Cfg.ShowEnmityBar ? MathF.Max(2, MathF.Round(Fmt.Clamp(Cfg.EnmityBarHeight, 1, 12, 3) * sc)) : 0, iH = MathF.Max(8, inH - eH);
r.LBg.Set(bw, bw, sw, inH, Cfg.BackgroundColor);
r.LDiv.Set(bw + sw, bw, bw, inH, bCol);
if (Cfg.ShowJobIcon && job > 0)
{
bool gl = Cfg.JobIconStyle == JobIconStyle.GlowingTransparent;
bool customSz = gl || Cfg.JobIconSize > .5f;
float sd = Cfg.JobIconSize > .5f ? MathF.Max(8, MathF.Round(Cfg.JobIconSize * sc)) : MathF.Min(sw, iH);
float jix = MathF.Round((customSz ? bw + (sw - sd) * .5f : bw) + Cfg.JobIconOffsetX * sc);
float jiy = MathF.Round((customSz ? bw + (iH - sd) * .5f : bw) + Cfg.JobIconOffsetY * sc);
r.JIc.Set(jix, jiy, customSz ? sd : sw, customSz ? sd : iH, JobPalette.JobIconId(job, Cfg.JobIconStyle), gl ? 0 : Cfg.JobIconCrop, !gl, dead ? new(.55f, .55f, .58f, .85f) : Vector4.One);
}
else r.JIc.Vis(false);
var ec = rk == 1 ? Cfg.EnmityTopColor : rk == 2 ? Cfg.EnmitySecondColor : Cfg.EnmityOtherColor;
if (Cfg.ShowEnmityRank && rk > 0)
{
uint eF = (uint)Math.Clamp(MathF.Round(Cfg.EnmityRankFontSize * sc), 6, 32);
float bs = MathF.Max(MathF.Round(eF * 1.05f), MathF.Round(11 * sc));
var (ebx, eby) = Cfg.EnmityRankAnchor switch
{
CornerAnchor.TopRight => (bw + sw - bs, bw), CornerAnchor.BottomLeft => (bw, bw + iH - bs), CornerAnchor.BottomRight => (bw + sw - bs, bw + iH - bs), CornerAnchor.Center => (bw + (sw - bs) * .5f, bw + (iH - bs) * .5f), _ => (bw, bw)
};
ebx = MathF.Round(ebx + Cfg.EnmityRankOffsetX * sc);
eby = MathF.Round(eby + Cfg.EnmityRankOffsetY * sc);
r.EnmB.Set(ebx, eby, bs, bs, Cfg.EnmityRankBgColor);
r.EnmT.Set(ebx, eby - MathF.Round(sc), bs, bs + MathF.Round(2 * sc), rk == 1 ? "A" : Fmt.Int(rk), Fmt.Ft(Cfg.EnmityRankFont), eF, AlignmentType.Center, ec, new(0, 0, 0, 1));
}
else
{
r.EnmB.Vis(false);
r.EnmT.Vis(false);
}
if (eH > 0 && rk > 0)
{
r.EnmBB.Set(bw, bw + inH - eH, sw, eH, new(.05f, .05f, .07f, .95f));
r.EnmBF.Set(bw, bw + inH - eH, MathF.Round(sw * eP), eH, ec);
}
else
{
r.EnmBB.Vis(false);
r.EnmBF.Vis(false);
}
bX = bw + sw + bw;
bW = MathF.Max(40, rW - sw - bw * 3);
}
else
{
r.LBg.Vis(false);
r.LDiv.Vis(false);
r.JIc.Vis(false);
r.EnmB.Vis(false);
r.EnmT.Vis(false);
r.EnmBB.Vis(false);
r.EnmBF.Vis(false);
}
bool shMp = Cfg.MpBarMode == PartyMpBarMode.AllMembers ? mMp > 0 : Cfg.MpBarMode == PartyMpBarMode.HealersAndMpJobsOnly && mMp > 0 && JobPalette.IsMp(job);
bool shC = Cfg.ShowCastBar && cast, rep = shC && Cfg.CastBarStyle == PartyCastBarStyle.ReplaceMpBarBottom;
bool mOv = shC && Cfg.CastBarStyle == PartyCastBarStyle.MinimalOverlay, outC = shC && Cfg.CastBarStyle is PartyCastBarStyle.OutsideLeft or PartyCastBarStyle.OutsideRight;
float botH = rep ? MathF.Min(MathF.Max(8, MathF.Round(Cfg.CastBarHeight * sc)), MathF.Max(8, MathF.Floor((inH - MathF.Max(1, bw)) * .48f))) : mOv ? MathF.Max(3, MathF.Round(Math.Clamp(Cfg.MpBarHeight + 1, 3, 6) * sc)) : shMp ? MathF.Max(2, MathF.Round(Cfg.MpBarHeight * sc)) : 0;
float botD = rep || mOv || shMp ? MathF.Max(1, bw) : 0, hpH = MathF.Max(8, inH - botH - botD);
var hCol = dead ? (ra ? Cfg.RaisedColor : Cfg.DeadColor) : Cfg.DarkModeHealth ? Cfg.DarkHealthFillColor : Cfg.UseJobColors ? JobPalette.JobColor(job) : Cfg.CustomHpColor;
r.HpB.Set(bX, bw, bW, hpH, Cfg.BackgroundColor, dead && ra ? 1 : hpP, hCol, bTx, Cfg.ShowDamageTrail && !dead, trP, Cfg.DamageTrailColor, Cfg.ShowShieldBar && !dead, shP, Cfg.ShieldColor, Cfg.ShieldEdgeColor, MathF.Max(1, MathF.Round(sc)));
var cCol = cK == CastK.Raise ? Cfg.CastBarRaiseColor : cK == CastK.LB ? Cfg.CastBarLimitBreakColor : cK == CastK.Heal ? Cfg.CastBarHealColor : Cfg.CastBarNormalColor;
string cD = cK == CastK.Raise && Cfg.CastBarShowRaiseTarget && cT.Length > 0 ? $"{cN} → {cT}" : cN;
if (shMp && !rep && !mOv)
{
r.MpD.Set(bX, bw + hpH, bW, botD, bCol);
r.MpB.Set(bX, bw + hpH + botD, bW, botH, Cfg.BackgroundColor);
r.MpF.Set(bX, bw + hpH + botD, MathF.Round(bW * mp / Math.Max(1, mMp)), botH, Cfg.MpColor, bTx);
}
else
{
r.MpD.Vis(false);
r.MpB.Vis(false);
r.MpF.Vis(false);
}
float shW = 0;
if (rep || mOv || outC)
{
float ow = MathF.Round(Cfg.CastBarOutsideWidth * sc), gp = MathF.Round(Cfg.CastBarOutsideGap * sc);
float oh = MathF.Min(rH, MathF.Max(12, MathF.Round((Cfg.CastBarHeight + 4) * sc) + bw * 2));
if (outC) shW = ow + gp;
var mcSt = Cfg.ToMiniCastStyle();
float cOx = MathF.Round(Cfg.CastBarOffsetX * sc), cOy = MathF.Round(Cfg.CastBarOffsetY * sc);
r.Cast.Set((outC ? (Cfg.CastBarStyle == PartyCastBarStyle.OutsideLeft ? -ow - gp : rW + gp) + bw : bX) + cOx, (outC ? MathF.Round((rH - oh) * .5f) + bw : bw + hpH + botD) + cOy, outC ? ow - bw * 2 : bW, outC ? oh - bw * 2 : botH, bw, outC, bCol, Cfg.BackgroundColor, cCol, bTx, cP, Cfg.CastBarShowIcon ? cIc : 0, cD, Cfg.CastBarShowTime ? Fmt.Tenth(cR) : "", Fs(Cfg.CastBarFontSize, sc, 44), sc, !mOv, in mcSt);
}
else r.Cast.Hide();
if (Cfg.ShowSelectedIndicator && sel && Cfg.SelectedIndicatorPlacement != SelectedIndicatorPlacement.FullBorder)
{
float slW = MathF.Max(1, MathF.Round(MathF.Max(1f, Cfg.SelectedIndicatorWidth) * sc));
r.Sel.Set(Cfg.SelectedIndicatorPlacement == SelectedIndicatorPlacement.RightInside ? bX + bW - slW : bX, bw, slW, inH, Cfg.SelectedIndicatorColor);
}
else r.Sel.Vis(false);
uint nFs = Fs(Cfg.NameFontSize, sc), hFs = Fs(Cfg.HpFontSize, sc);
string dn = mOv ? (Cfg.CastBarShowTime ? $"{cD} ({Fmt.Tenth(cR)})" : cD) : Cfg.MaxNameChars > 0 && nm.Length > Cfg.MaxNameChars ? nm[..Cfg.MaxNameChars] : nm;
string sfx = Cfg.ShowShieldPercentInHpText && shP >= .01f ? $" (+{Fmt.Pct((int)MathF.Round(shP * 100))})" : "";
string hpS = ov.Length > 0 ? ov : Cfg.HpTextMode switch
{
PartyHpTextMode.Hidden => "", PartyHpTextMode.PercentAndShield => $"{Fmt.Pct((int)MathF.Round(hpP * 100))}{sfx}", PartyHpTextMode.DeficitOrPercent => hp >= mHp ? $"100%{sfx}" : $"-{Fmt.Abbrev(mHp - hp)}{sfx}", _ => $"{Fmt.Abbrev(hp)}{sfx}"
};
float pad = MathF.Round(Cfg.TextPaddingX * sc), hw = hpS.Length > 0 ? Fmt.EstimateTextWidth(hpS, hFs, 8 * sc, 30 * sc, bW * .58f) : 0;
float tH = MathF.Max(hpH, MathF.Max(nFs, hFs) + 4), tY = MathF.Round(bw + (hpH - tH) * .5f);
var nmCol = mOv ? JobPalette.Lift(cCol, .25f) : Cfg.DarkModeHealth && !dead && job > 0 ? JobPalette.RdColor(job) : Cfg.NameColor;
if (Cfg.NameAnchor == FrameAnchor.Auto) r.Nm.Set(MathF.Round(bX + pad + Cfg.NameOffsetX * sc), MathF.Round(tY + Cfg.NameOffsetY * sc), MathF.Max(24, bW - pad * 2 - (hw > 0 && Cfg.HpAnchor == FrameAnchor.Auto ? hw + 2 : 0)), tH, dn, Fmt.Ft(Cfg.NameFont), nFs, Fmt.Al(Cfg.NameAlign, AlignmentType.Left), nmCol, Cfg.NameOutlineColor, true, Cfg.NameEffect);
else
{
TextLayout.Resolve(Cfg.NameAnchor, Cfg.NameAlign, bX, bw, bW, hpH, 0, 0, rW, rH, pad, sc, nFs, Fmt.EstimateTextWidth(dn, nFs, 6 * sc, 24 * sc, bW + 80 * sc), true, Cfg.NameOffsetX, Cfg.NameOffsetY, out float nx, out float ny, out float nw, out float nh, out var nAl);
r.Nm.Set(nx, ny, nw, nh, dn, Fmt.Ft(Cfg.NameFont), nFs, nAl, nmCol, Cfg.NameOutlineColor, true, Cfg.NameEffect);
}
if (hpS.Length > 0)
{
if (Cfg.HpAnchor == FrameAnchor.Auto) r.Hp.Set(MathF.Round(bX + bW - hw - pad + Cfg.HpOffsetX * sc), MathF.Round(tY + Cfg.HpOffsetY * sc), hw, tH, hpS, Fmt.Ft(Cfg.HpFont), hFs, Fmt.Al(Cfg.HpAlign, AlignmentType.Right), Cfg.HpColor, Cfg.HpOutlineColor, false, Cfg.HpEffect);
else
{
TextLayout.Resolve(Cfg.HpAnchor, Cfg.HpAlign, bX, bw, bW, hpH, 0, 0, rW, rH, pad, sc, hFs, hw, false, Cfg.HpOffsetX, Cfg.HpOffsetY, out float hx, out float hy, out float hw2, out float hh2, out var hAl);
r.Hp.Set(hx, hy, hw2, hh2, hpS, Fmt.Ft(Cfg.HpFont), hFs, hAl, Cfg.HpColor, Cfg.HpOutlineColor, false, Cfg.HpEffect);
}
}
else r.Hp.Vis(false);
float ss = outC && ((Cfg.CastBarStyle == PartyCastBarStyle.OutsideRight && Cfg.StatusPosition == PartyStatusPosition.RightOfBar) || (Cfg.CastBarStyle == PartyCastBarStyle.OutsideLeft && Cfg.StatusPosition == PartyStatusPosition.LeftOfBar)) ? shW : 0;
int lm = Cfg.StatusPosition == PartyStatusPosition.LeftOfBar ? 1 : Cfg.StatusPosition == PartyStatusPosition.InsideBottomRight ? 2 : 0;
var stSt = Cfg.ToStatusStyle();
cChg |= r.Sts.Update(_st, Cfg.ShowStatusIcons ? stC : 0, lm == 1 ? -ss : lm == 2 ? rW - bw : rW + ss + 3 * sc, lm == 2 ? rH : rH * .5f, MathF.Max(14, MathF.Round(Cfg.StatusIconSize * sc)), MathF.Round(Cfg.StatusIconGap * sc), sc, Cfg.StatusIconStyle, lm, Cfg.BorderColor, Cfg.DispellableHighlightColor, Cfg.InvulnBorderColor, Cfg.ShowStatusTimers, Cfg.ShowStatusTooltips, dC, in stSt);
}
VanillaHudAnchor.SyncCol(Root, ref _cSync, cChg);
}
private void ExtractP(StatusManager* sm, ref int c, ref bool ra, ref int inv, ref bool di)
{
int mx = Math.Clamp(Cfg.MaxStatusIcons, 0, 6);
Span<int> sc = stackalloc int[6];
for (int i = 0; i < sm->Status.Length; i++)
{
uint id = sm->Status[i].StatusId;
if (id == 0) continue;
bool iR = id is 148 or 418, iW = id == 811, iI = id is 82 or 409 or 810 or 3255 or 1836, iK = id is 43 or 44;
if (iR) ra = true;
if (iW) inv = 2;
else if (iI && inv == 0) inv = 1;
var d = Res.St(id);
if (d.Disp) di = true;
if (!Cfg.ShowStatusIcons || mx <= 0 || d.Icon == 0) continue;
bool deb = d.Cat == 2, mit = ActionMetadataResolver.KeyPMit(id), crit = d.Disp || iR || iW || iI || iK;
if (Cfg.StatusFilter == PartyStatusFilterMode.DispellableAndCriticalOnly ? !crit : Cfg.StatusFilter == PartyStatusFilterMode.DebuffsAndKeyMitigations && !(deb || crit || mit)) continue;
int rs = sm->Status[i].Param & 255;
float sRem = sm->Status[i].RemainingTime;
if (!float.IsFinite(sRem) || sRem < 0) sRem = 0;
StatusHelper.InsertTop(_st, sc, mx, ref c, d.Disp ? 1000 : iW ? 960 : iR ? 940 : iI ? 920 : iK ? 800 : deb ? 700 + (255 - d.Prio) / 4 : mit ? 500 + (255 - d.Prio) / 4 : 255 - d.Prio, new() { StatusId = id, IconId = ActionMetadataResolver.Stacked(in d, sm->Status[i].Param), Remaining = sRem, Stacks = d.MaxS > 0 && rs > 1 ? (byte)Math.Min(rs, d.MaxS) : (byte)0, CanDispel = d.Disp, Category = d.Cat, IsHighlight = iI || iW || iR, TooltipBytes = Cfg.ShowStatusTooltips ? d.Tt : null });
}
}
public override void ResetDefaults()
{
PresetManager.Populate(Cfg, new PartyListConfig());
Cfg.HasNormalizedPosition = true;
ConfigSanitizer.Bump();
Save();
}
public override void DrawSettings() => FElvUI.Ui.PartyListSettingsUi.Draw(Cfg, Save);
public override void Dispose()
{
_menu?.Dispose();
base.Dispose();
}
}
internal sealed unsafe class EnemyListModule( EnemyListConfig c, UiTextureLibrary tx, VanillaAddonHider h, ActionMetadataResolver r, IPluginLog l, Action s) : HudModuleBase<EnemyListConfig>(c, tx, h, r, l, s)
{
private sealed class Row : KtkRes
{
public SBg Out, St, EB, ED, LB, LD, Sel;
public SBar HpB;
public SIcon ThI;
public SMiniCast Cast;
public SText ET, LT, Nm, Hp;
public StatusStripWidget Sts;
public EntityInteract Int;
public StateSig Sig;
public bool Col;
public Row(UiTextureLibrary t)
{
IsVisible = false;
RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
Out = new(this);
St = new(this);
EB = new(this);
ThI = new(this);
ET = new(this, FontType.MiedingerMed, 9, AlignmentType.Center);
ED = new(this);
LB = new(this);
LT = new(this, FontType.Axis, 12, AlignmentType.Center);
LD = new(this);
HpB = new(this, false);
Sel = new(this);
Nm = new(this, FontType.Axis, 11, AlignmentType.Left, true);
Hp = new(this, FontType.MiedingerMed, 10, AlignmentType.Right);
Cast = new(this);
Sts = new(this, 3, t, true);
Int = new(this);
Sts.OnDown += Int.Down;
Sts.OnUp += Int.Up;
Sts.OnHoverMo += Int.ApplyMo;
}
public void Hide()
{
Int.ClearMo();
Int.EntityId = 0;
Sts.Hide();
IsVisible = false;
Sig = default;
}
protected override void Dispose(bool d, bool n)
{
Sts.Dispose();
Int.Dispose();
base.Dispose(d, n);
}
}
private static readonly string[] DNames = ["深渊守卫", "荒野魔导", "苍白骑士", "腐化魔花", "铁甲巡逻", "虚空吟游", "晶岩巨像", "霜翼飞龙"];
private static readonly byte[][] PTt = new byte[2][];
private readonly Row[] _rows = new Row[8];
private readonly StatusSlotData[] _st = new StatusSlotData[3];
private float _pc;
private bool _cSync;
public override string Id => "enemy_list";
public override string DisplayName => "仇恨列表";
public override string Category => "战斗信息";
protected override string AddonName => "_EnemyList";
public override string[] PreviewModeLabels => ["关闭", "4 个目标", "8 个目标"];
public override int DefaultEditPreviewIndex => 1;
protected override bool Ctr => false;
protected override bool WantHide => Cfg.Enabled && Cfg.HideVanillaEnemyList;
protected override void OnLayerChanged()
{
_cSync = false;
for (int i = 0; i < 8; i++) if (_rows[i] != null) _rows[i].Sig = default;
}
protected override OverlayNode Make()
{
_cSync = false;
var rt = new HudOverlay(ToLay(Cfg.OverlayLayer));
rt.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
for (int i = 0; i < 8; i++)
{
_rows[i] = new(Tex);
_rows[i].AttachNode(rt, NodePosition.AsLastChild);
}
VanillaHudAnchor.SetVis(rt, false);
return rt;
}
protected override void Tick(in UiFrameContext ctx)
{
Hider.SetHidden("_EnemyList", ctx.En && WantHide && ctx.Li);
if (Root == null || !Cfg.Enabled || !ctx.Li || ctx.Hide || ctx.Cache == null)
{
for (int i = 0; i < 8; i++) _rows[i]?.Hide();
VanillaHudAnchor.SetVis(Root, false);
return;
}
var elN = EnemyListNumberArray.Instance();
int natC = elN != null ? Math.Clamp(elN->EnemyCount, 0, 8) : 0;
int cnt = Math.Min(PreviewModeIndex == 1 ? 4 : PreviewModeIndex == 2 ? 8 : natC > 0 ? natC : ctx.Cache.HaterC, Math.Clamp(Cfg.MaxEnemies, 1, 8));
if (cnt <= 0)
{
for (int i = 0; i < 8; i++) _rows[i].Hide();
VanillaHudAnchor.SetVis(Root, false);
return;
}
VanillaHudAnchor.SetVis(Root, true);
float sc = CalcSc(in ctx, out float ps, out float bw, 3);
float rW = MathF.Max(110, MathF.Round(Cfg.RowWidth * sc)), bH = MathF.Max(18, MathF.Round(Cfg.RowHeight * sc));
float rg = MathF.Round(Fmt.Clamp(Cfg.RowSpacing, 0, 24, 4) * sc), cH = MathF.Max(10, MathF.Round(Fmt.Clamp(Cfg.CastBarHeight, 10, 26, 17) * sc));
bool blwM = Cfg.CastBarPlacement == EnemyCastBarPlacement.BelowBar, dC = ctx.Edit, cChg = false;
var bTx = Tex.GetBar(Cfg.BarTexture);
if (PreviewModeIndex != 0) _pc += ctx.Dt;
float curY = 0, totH = 0;
for (int i = 0; i < 8; i++)
{
var r = _rows[i];
if (i >= cnt)
{
r.Hide();
continue;
}
uint eid = 0, hp = 0, mHp = 1, cIc = 0;
int enm = 0, stC = 0;
byte ltr = 0;
bool sel = false, foc = false, cast = false, intr = false, lost = false;
float hpP = 1, trP = 1, cP = 0, cR = 0;
string nm = "", cN = "";
if (PreviewModeIndex != 0)
{
eid = 0xE000u + (uint)i;
ltr = (byte)(i + 1);
nm = DNames[i];
mHp = 1_850_000;
hpP = Math.Clamp(.95f - i * .09f + (i == 3 ? MathF.Sin(_pc * 1.4f) * .06f : 0), .1f, 1);
hp = (uint)MathF.Round(mHp * hpP);
trP = i == 3 ? Math.Clamp(hpP + .14f, 0, 1) : hpP;
enm = i == 1 ? 64 : i == 5 ? 38 : 100;
sel = foc = i == 0;
lost = i == 1;
if (Cfg.ShowCastBar && i is 0 or 1 or 4)
{
cast = true;
intr = i == 0;
float d = i == 1 ? 4 : 3;
cP = ((_pc + i * .9f) % d) / d;
cR = d * (1 - cP);
cN = i == 0 ? "暗影震爆" : "魔导激光";
cIc = 212103;
}
if (Cfg.ShowStatusIcons && Cfg.MaxStatusIcons > 0)
{
PTt[0] ??= ActionMetadataResolver.Tt("持续伤害", "自身施加的 DoT。", false);
PTt[1] ??= ActionMetadataResolver.Tt("雪仇", "降低目标伤害 10%。", false);
if (Cfg.ShowOwnDebuffs) _st[stC++] = new()
{
StatusId = 8000u + (uint)i, IconId = 215002, Remaining = MathF.Max(1, 18 - _pc % 12), Category = 2, TooltipBytes = Cfg.ShowStatusTooltips ? PTt[0] : null
};
if (Cfg.ShowKeyRaidMitigations && i <= 1 && stC < Cfg.MaxStatusIcons) _st[stC++] = new()
{
StatusId = 8100u + (uint)i, IconId = 213911, Remaining = MathF.Max(1, 10 - _pc % 8), IsHighlight = true, TooltipBytes = Cfg.ShowStatusTooltips ? PTt[1] : null
};
}
}
else
{
if (natC > 0 && elN != null && (uint)i < (uint)elN->Enemies.Length)
{
if (!elN->Enemies[i].ActiveInList)
{
r.Hide();
continue;
}
eid = unchecked((uint)elN->Enemies[i].EntityId);
}
else if (i < ctx.Cache.HaterC) eid = ctx.Cache.Haters[i].E;
if (eid == 0)
{
r.Hide();
continue;
}
ctx.Cache.HaterOf(eid, out enm);
ltr = ctx.Cache.GetLtr(eid);
if (ltr == 0 && natC > 0)
{
ltr = NativeTargetLetterHelper.EnemyBtn(i);
if (ltr != 0) ctx.Cache.Store(eid, ltr);
}
sel = eid == ctx.TgtE;
foc = eid == ctx.FocE;
lost = ctx.Tank && Cfg.InvertEnmityForTank && enm < 100;
var o = FrameCache.ResE(eid);
if (o != null && o->IsCharacter())
{
var ch = (Character*)o;
nm = ctx.Cache.Names.Span(eid, o->Name);
hp = ch->CharacterData.Health;
mHp = Math.Max(1, ch->CharacterData.MaxHealth);
hpP = Math.Clamp((float)hp / mHp, 0, 1);
var ci = Cfg.ShowCastBar ? ch->GetCastInfo() : null;
if (ci != null && ctx.Cache.CG.Active(eid, ch, ci, in ctx.Rep, ctx.Dt))
{
cast = true;
intr = ci->Interruptible;
cP = Math.Clamp(ci->CurrentCastTime / ci->TotalCastTime, 0, 1);
cR = MathF.Max(0, ci->TotalCastTime - ci->CurrentCastTime);
var am = Res.Act((ActionType)ci->ActionType, ci->ActionId);
cN = am.Name.Length > 0 ? am.Name : "咏唱中";
cIc = am.Icon;
}
var sm = Cfg.ShowStatusIcons ? ch->GetStatusManager() : null;
if (sm != null) RowUtil.ExtractEnemy(Res, sm, ctx.LpE, Math.Clamp(Cfg.MaxStatusIcons, 0, 3), Cfg.ShowOwnDebuffs, Cfg.ShowKeyRaidMitigations, Cfg.ShowStatusTooltips, _st, ref stC);
}
trP = ctx.Cache.Trails.Update(eid, hpP, Cfg.DamageTrailSpeed, ctx.Dt, ctx.Tick);
}
if (nm.Length == 0)
{
var elS = EnemyListStringArray.Instance();
if (elS != null && (uint)i < (uint)elS->Members.Length && elS->Members[i].EnemyName.HasValue) nm = ctx.Cache.Names.GetFromUtf8(eid, (nint)elS->Members[i].EnemyName.Value);
if (nm.Length == 0) nm = $"敌人 {i + 1}";
}
bool shC = Cfg.ShowCastBar && cast, blw = shC && blwM, outC = shC && !blwM;
float rH = bH + (blw ? cH + MathF.Max(1, bw) : 0), ry;
if (Cfg.LayoutDirection == EnemyLayoutDirection.VerticalUp)
{
// Dynamic upward offset accounting for below-bar castbars in higher-index rows
float offUp = 0;
for (int k = i + 1; k < cnt; k++) offUp += bH + rg;
ry = offUp;
if (i == 0) curY = 0;
totH = MathF.Max(totH, ry + rH);
}
else
{
ry = curY;
curY += rH + (i < cnt - 1 ? rg : 0);
totH = MathF.Max(totH, curY);
}
r.Position = new(0, ry);
r.Size = new(rW, rH);
r.IsVisible = true;
bool enI = !dC && Cfg.EnableInteraction && PreviewModeIndex == 0;
r.Int.EntityId = eid;
r.Int.EnI = enI;
r.Int.EnM = Cfg.EnableNativeContextMenu;
r.Int.EnMo = Cfg.EnableMouseOverTarget;
cChg |= RowUtil.SetCol(r, ref r.Col, enI);
bool pulsing = (shC && intr && Cfg.InterruptibleBorderAlert) || (lost && Cfg.TankLostAggroBorderAlert);
uint eFlags = (sel ? 1u : 0) | (foc ? 2u : 0) | (lost ? 4u : 0) | (cast ? 8u : 0) | (intr ? 16u : 0) | (ctx.Tank ? 32u : 0) | ((uint)PreviewModeIndex << 16);
ulong esa = StateSig.H(ctx.Ep, eid);
esa = StateSig.H(esa, hp);
esa = StateSig.H(esa, mHp);
esa = StateSig.H(esa, (int)MathF.Round(trP * 500));
esa = StateSig.H(esa, (enm << 8) | ltr);
esa = StateSig.H(esa, eFlags);
esa = StateSig.H(esa, cIc);
ulong esb = StateSig.H(14695981039346656037UL, nm);
esb = StateSig.H(esb, cN);
esb = StateSig.H(esb, (int)MathF.Round(cP * 200));
esb = StateSig.H(esb, (int)MathF.Round(cR * 10));
esb = StateSig.H(esb, pulsing ? (int)(ctx.Pulse * 20) : 0);
esb = StateSig.H(esb, ((int)ry << 16) | ((int)rW & 0xFFFF));
esb = StateSig.H(esb, ((int)rH << 16) | (stC & 0xFF));
for (int si = 0; si < stC; si++)
{
esa = StateSig.H(esa, _st[si].StatusId);
esa = StateSig.H(esa, _st[si].IconId);
esb = StateSig.H(esb, ((int)MathF.Round(_st[si].Remaining * 10) << 10) | (_st[si].Stacks << 2) | (_st[si].IsHighlight ? 1 : 0));
}
var eSig = new StateSig(esa, esb);
if (eSig == r.Sig && !dC && !r.ThI.PendingCrop && !r.Cast.Ic.PendingCrop && !r.Sts.PendingCrop) continue;
r.Sig = eSig;
var thC = ctx.Tank && Cfg.InvertEnmityForTank ? (enm >= 100 ? Cfg.TankSecureColor : Cfg.TankLostColor) : enm >= 100 ? Cfg.ThreatTopColor : enm >= 75 ? Cfg.ThreatHighColor : enm >= 50 ? Cfg.ThreatMidColor : Cfg.ThreatLowColor;
var bCol = shC && intr && Cfg.InterruptibleBorderAlert ? Vector4.Lerp(Cfg.InterruptibleCastColor, Vector4.One, ctx.Pulse * .45f) : lost && Cfg.TankLostAggroBorderAlert ? Vector4.Lerp(Cfg.TankLostColor, Vector4.One, ctx.Pulse * .25f) : Cfg.ShowSelectedIndicator && sel ? Cfg.SelectedIndicatorColor : Cfg.BorderColor;
r.Out.Set(0, 0, rW, rH, bCol);
float hpAH = MathF.Max(10, bH - bw * 2), fH = MathF.Max(hpAH, rH - bw * 2), bX = bw, bW = MathF.Max(40, rW - bw * 2), stO = 0;
if (Cfg.ThreatIndicatorStyle == EnemyThreatIndicatorStyle.MinimalStrip)
{
float sw = MathF.Max(2, MathF.Round(MathF.Max(1f, Cfg.ThreatStripWidth) * sc));
r.St.Set(bw, bw, sw, fH, lost ? Vector4.Lerp(Cfg.TankLostColor, Vector4.One, ctx.Pulse * .3f) : thC);
r.ED.Set(bw + sw, bw, bw, fH, bCol);
r.EB.Vis(false);
r.ThI.Vis(false);
r.ET.Vis(false);
stO = sw + bw;
bX += stO;
bW -= stO;
}
else if (Cfg.ThreatIndicatorStyle == EnemyThreatIndicatorStyle.NativeShapeIcon)
{
float sw = Cfg.ThreatSlotWidth > .5f ? MathF.Max(10, MathF.Round(Cfg.ThreatSlotWidth * sc)) : MathF.Max(16, MathF.Round(20 * sc));
float iz = Cfg.ThreatIconSize > .5f ? MathF.Max(8, MathF.Round(Cfg.ThreatIconSize * sc)) : MathF.Max(12, MathF.Min(sw - 2, hpAH - 2));
r.St.Vis(false);
r.ET.Vis(false);
r.EB.Set(bw, bw, sw, hpAH, Cfg.BackgroundColor);
r.ED.Set(bw + sw, bw, bw, hpAH, bCol);
r.ThI.SetTexPart(MathF.Round(bw + (sw - iz) * .5f + Cfg.ThreatIconOffsetX * sc), MathF.Round(bw + (hpAH - iz) * .5f + Cfg.ThreatIconOffsetY * sc), iz, iz, "ui/uld/EnemyList.tex", (enm >= 100 ? 3 : enm >= 75 ? 2 : enm >= 50 ? 1 : 0) * 24, 80, 24, 24, lost ? Vector4.Lerp(Vector4.One, Cfg.TankLostColor, ctx.Pulse * .6f) : Vector4.One);
bX += sw + bw;
bW -= sw + bw;
}
else if (Cfg.ThreatIndicatorStyle == EnemyThreatIndicatorStyle.PercentBadge)
{
float sw = Cfg.ThreatSlotWidth > .5f ? MathF.Max(10, MathF.Round(Cfg.ThreatSlotWidth * sc)) : MathF.Max(18, MathF.Round(24 * sc));
uint eF = Fs(Cfg.ThreatTextFontSize, sc, 32);
r.St.Vis(false);
r.ThI.Vis(false);
r.EB.Set(bw, bw, sw, hpAH, thC);
r.ED.Set(bw + sw, bw, bw, hpAH, bCol);
r.ET.Set(MathF.Round(bw + Cfg.ThreatTextOffsetX * sc), MathF.Round(bw + (hpAH - eF - 2) * .5f + Cfg.ThreatTextOffsetY * sc), sw, eF + 2, lost ? "!" : Fmt.Int(enm), Fmt.Ft(Cfg.ThreatTextFont), eF, AlignmentType.Center, Vector4.One, new(0, 0, 0, .96f));
bX += sw + bw;
bW -= sw + bw;
}
else
{
r.St.Vis(false);
r.EB.Vis(false);
r.ThI.Vis(false);
r.ET.Vis(false);
r.ED.Vis(false);
}
if (Cfg.LetterStyle == EnemyLetterStyle.BadgeSlot)
{
float lw = Cfg.LetterSlotWidth > .5f ? MathF.Max(10, MathF.Round(Cfg.LetterSlotWidth * sc)) : MathF.Max(16, MathF.Round(18 * sc));
bool tn = Cfg.ThreatIndicatorStyle == EnemyThreatIndicatorStyle.LetterBadgeColor;
uint lF = Fs(Cfg.LetterFontSize, sc, 32);
r.LB.Set(bX, bw, lw, hpAH, tn ? thC : Cfg.LetterBadgeBgColor);
r.LD.Set(bX + lw, bw, bw, hpAH, bCol);
r.LT.Set(MathF.Round(bX + Cfg.LetterOffsetX * sc), MathF.Round(bw + (hpAH - lF - 2) * .5f + Cfg.LetterOffsetY * sc), lw, lF + 2, ltr == 0 ? "-" : Fmt.Box[ltr], Fmt.Ft(Cfg.LetterFont), lF, AlignmentType.Center, tn ? Vector4.One : Cfg.LetterBadgeTextColor, new(0, 0, 0, .96f));
bX += lw + bw;
bW -= lw + bw;
}
else
{
r.LB.Vis(false);
r.LT.Vis(false);
r.LD.Vis(false);
}
r.HpB.Set(bX, bw, bW, hpAH, Cfg.BackgroundColor, hpP, Cfg.DarkModeHealth ? Cfg.DarkHealthFillColor : Cfg.BarColorMode == EnemyBarColorMode.ThreatColor ? thC : Cfg.HostileColor, bTx, Cfg.ShowDamageTrail, trP, Cfg.DamageTrailColor);
if (Cfg.ShowSelectedIndicator && sel && Cfg.SelectedIndicatorPlacement != SelectedIndicatorPlacement.FullBorder)
{
float slW = MathF.Max(1, MathF.Round(MathF.Max(1f, Cfg.SelectedIndicatorWidth) * sc));
r.Sel.Set(Cfg.SelectedIndicatorPlacement == SelectedIndicatorPlacement.RightInside ? bX + bW - slW : bX, bw, slW, hpAH, Cfg.SelectedIndicatorColor);
}
else r.Sel.Vis(false);
uint nFs = Fs(Cfg.NameFontSize, sc), hFs = Fs(Cfg.HpFontSize, sc);
string dn = (Cfg.LetterStyle == EnemyLetterStyle.InlinePrefix && ltr != 0 ? $"{Fmt.Box[ltr]} " : "") + (Cfg.ShowFocusTag && foc ? "[F] " : "") + (Cfg.MaxNameChars > 0 && nm.Length > Cfg.MaxNameChars ? nm[..Cfg.MaxNameChars] : nm);
string hpS = Cfg.HpTextMode == EnemyHpTextMode.Hidden || mHp <= 1 ? "" : Cfg.HpTextMode == EnemyHpTextMode.AbbreviatedAndPercent ? $"{Fmt.Abbrev(hp)} | {Fmt.Pct((int)MathF.Round(hpP * 100))}" : Cfg.HpTextMode == EnemyHpTextMode.CurrentOnly ? Fmt.Abbrev(hp) : Fmt.Pct((int)MathF.Round(hpP * 100));
float pad = MathF.Round(Cfg.TextPaddingX * sc), hw = hpS.Length > 0 ? Fmt.EstimateTextWidth(hpS, hFs, 6 * sc, 26 * sc, bW * .52f) : 0;
float tH = MathF.Max(hpAH, MathF.Max(nFs, hFs) + 4), tY = MathF.Round(bw + (hpAH - tH) * .5f);
var nmCol = Cfg.ShowFocusTag && foc ? Cfg.FocusTagColor : Cfg.DarkModeHealth ? JobPalette.Lift(Cfg.HostileColor) : Cfg.NameColor;
if (Cfg.NameAnchor == FrameAnchor.Auto) r.Nm.Set(MathF.Round(bX + pad + Cfg.NameOffsetX * sc), MathF.Round(tY + Cfg.NameOffsetY * sc), MathF.Max(24, bW - pad * 2 - (hw > 0 && Cfg.HpAnchor == FrameAnchor.Auto ? hw + 2 : 0)), tH, dn, Fmt.Ft(Cfg.NameFont), nFs, Fmt.Al(Cfg.NameAlign, AlignmentType.Left), nmCol, Cfg.NameOutlineColor, true, Cfg.NameEffect);
else
{
TextLayout.Resolve(Cfg.NameAnchor, Cfg.NameAlign, bX, bw, bW, hpAH, 0, 0, rW, rH, pad, sc, nFs, Fmt.EstimateTextWidth(dn, nFs, 6 * sc, 24 * sc, bW + 80 * sc), true, Cfg.NameOffsetX, Cfg.NameOffsetY, out float nx, out float ny, out float nw, out float nh, out var nAl);
r.Nm.Set(nx, ny, nw, nh, dn, Fmt.Ft(Cfg.NameFont), nFs, nAl, nmCol, Cfg.NameOutlineColor, true, Cfg.NameEffect);
}
if (hpS.Length > 0)
{
if (Cfg.HpAnchor == FrameAnchor.Auto) r.Hp.Set(MathF.Round(bX + bW - hw - pad + Cfg.HpOffsetX * sc), MathF.Round(tY + Cfg.HpOffsetY * sc), hw, tH, hpS, Fmt.Ft(Cfg.HpFont), hFs, Fmt.Al(Cfg.HpAlign, AlignmentType.Right), Cfg.HpColor, Cfg.HpOutlineColor, false, Cfg.HpEffect);
else
{
TextLayout.Resolve(Cfg.HpAnchor, Cfg.HpAlign, bX, bw, bW, hpAH, 0, 0, rW, rH, pad, sc, hFs, hw, false, Cfg.HpOffsetX, Cfg.HpOffsetY, out float hx, out float hy, out float hw2, out float hh2, out var hAl);
r.Hp.Set(hx, hy, hw2, hh2, hpS, Fmt.Ft(Cfg.HpFont), hFs, hAl, Cfg.HpColor, Cfg.HpOutlineColor, false, Cfg.HpEffect);
}
}
else r.Hp.Vis(false);
float shW = 0;
if (blw || outC)
{
float ow = MathF.Round(Cfg.CastBarOutsideWidth * sc), gp = MathF.Round(Cfg.CastBarOutsideGap * sc);
if (outC) shW = ow + gp;
var mcSt = Cfg.ToMiniCastStyle(Cfg.ShowCastTime);
float cOx = MathF.Round(Cfg.CastBarOffsetX * sc), cOy = MathF.Round(Cfg.CastBarOffsetY * sc);
r.Cast.Set((blw ? bw + stO : (Cfg.CastBarPlacement == EnemyCastBarPlacement.OutsideLeft ? -ow - gp : rW + gp) + bw) + cOx, (blw ? bH : MathF.Round((bH - cH - bw * 2) * .5f) + bw) + cOy, blw ? MathF.Max(40, rW - bw * 2 - stO) : ow - bw * 2, cH, bw, outC, intr && Cfg.InterruptibleBorderAlert ? Vector4.Lerp(Cfg.InterruptibleCastColor, Vector4.One, ctx.Pulse * .45f) : Cfg.BorderColor, Cfg.BackgroundColor, intr ? Vector4.Lerp(Cfg.InterruptibleCastColor, Vector4.One, ctx.Pulse * .25f) : Cfg.CastBarColor, bTx, cP, Cfg.ShowCastIcon ? cIc : 0, intr ? $"! {cN}" : cN, Cfg.ShowCastTime ? Fmt.Tenth(cR) : "", Fs(Cfg.CastFontSize, sc, 44), sc, true, in mcSt);
}
else r.Cast.Hide();
float ss = outC && ((Cfg.CastBarPlacement == EnemyCastBarPlacement.OutsideRight && Cfg.StatusPosition == EnemyStatusPosition.RightOfBar) || (Cfg.CastBarPlacement == EnemyCastBarPlacement.OutsideLeft && Cfg.StatusPosition == EnemyStatusPosition.LeftOfBar)) ? shW : 0;
int lm = Cfg.StatusPosition == EnemyStatusPosition.LeftOfBar ? 1 : 0;
var stSt = Cfg.ToStatusStyle();
cChg |= r.Sts.Update(_st, Cfg.ShowStatusIcons ? stC : 0, lm == 1 ? -ss : rW + ss + 3 * sc, bH * .5f, MathF.Max(14, MathF.Round(Cfg.StatusIconSize * sc)), MathF.Round(Cfg.StatusIconGap * sc), sc, Cfg.StatusIconStyle, lm, Cfg.BorderColor, new(.32f, .86f, 1, .95f), new(.32f, .86f, 1, .95f), Cfg.ShowStatusTimers, Cfg.ShowStatusTooltips, dC, in stSt);
}
Root.Position = new(MathF.Round(Cfg.NormX * ctx.VpW / ps), MathF.Round(Cfg.NormY * ctx.VpH / ps));
Root.Size = new(rW, MathF.Max(16, totH));
VanillaHudAnchor.SyncCol(Root, ref _cSync, cChg);
}
public override void ResetDefaults()
{
PresetManager.Populate(Cfg, new EnemyListConfig());
Cfg.HasNormalizedPosition = true;
ConfigSanitizer.Bump();
Save();
}
public override void DrawSettings() => FElvUI.Ui.EnemyListSettingsUi.Draw(Cfg, Hider, Save);
}
internal sealed unsafe class NamePlateModule( NamePlateConfig c, UiTextureLibrary tx, VanillaAddonHider h, ActionMetadataResolver r, IPluginLog l, Action s, Func<bool>? ext = null) : HudModuleBase<NamePlateConfig>(c, tx, h, r, l, s)
{
private sealed class Card : KtkRes
{
public SBg Glow, Out, Tick, CIcB, LBo, LBi, RBo, RBi;
public SBar HpB;
public SMiniCast Cast;
public SIcon NIc, CIc;
public SText Nm, Hp;
public StatusStripWidget Sts;
public StateSig Sig;
public float LX, LY, W, H;
public Card(UiTextureLibrary t)
{
IsVisible = false;
RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
Glow = new(this);
Out = new(this);
HpB = new(this);
Tick = new(this);
LBo = new(this);
LBi = new(this);
RBo = new(this);
RBi = new(this);
NIc = new(this);
Nm = new(this, FontType.Axis, 14, AlignmentType.Center, true);
Hp = new(this, FontType.MiedingerMed, 10, AlignmentType.Right);
Cast = new(this);
CIcB = new(this);
CIc = new(this);
Sts = new(this, 4, t, false);
}
public void Hide()
{
Sts.Hide();
IsVisible = false;
Sig = default;
}
protected override void Dispose(bool d, bool n)
{
Sts.Dispose();
base.Dispose(d, n);
}
}
private struct Rec
{
public uint Eid, Hp, MHp, Ic, CIc;
public byte Job, Ltr, StC, Inv, Lvl;
public float X, Y, NSc, Dep, HpP, TrP, ShP, CP, CR;
public int Enm;
public bool Hos, Fr, Self, Dead, Ra, Di, Boss, Tgt, Foc, InE, Lost, Cast, Intr;
public string Nm, CN;
}
private readonly Card[] _cards = new Card[24];
private readonly bool[] _hid = new bool[50], _rep = new bool[50];
private readonly Rec[] _recs = new Rec[24];
private readonly StatusSlotData[] _st = new StatusSlotData[96];
private nint _lastNp;
private float _pc;
private bool _san, _hidM;
public bool WantsHideVanillaHudCastBar => !Dis && Cfg.Enabled && Cfg.ShowCastBar && Cfg.HideVanillaHudTargetCastBar;
public override string Id => "name_plates";
public override string DisplayName => "头顶名牌";
public override string Category => "战斗信息";
public override string[] PreviewModeLabels => ["关闭", "敌怪与队友"];
public override int DefaultEditPreviewIndex => 1;
public override bool SupportsHudPositionEdit => false;
public override string? PositionEditHint => "跟随目标头顶位置";
protected override string AddonName => "";
protected override OverlayNode Make()
{
var rt = new HudOverlay(OverlayLayer.Background);
rt.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
for (int i = 0; i < 24; i++)
{
_cards[i] = new(Tex);
_cards[i].AttachNode(rt, NodePosition.AsLastChild);
}
VanillaHudAnchor.SetVis(rt, false);
return rt;
}
protected override void OnEnChg()
{
if (!Cfg.Enabled)
{
Restore();
Hider.SetHidden("CastBarEnemy", false);
if (ext?.Invoke() != true)
{
Hider.SetHidden("_TargetInfoCastBar", false);
VanillaHudAnchor.SyncMerged(false, ref _hidM);
}
}
}
protected override void OnTrip()
{
base.OnTrip();
Restore();
Hider.SetHidden("CastBarEnemy", false);
}
protected override void Tick(in UiFrameContext ctx)
{
bool hO = ctx.En && Cfg.Enabled && Cfg.ShowCastBar && Cfg.HideVanillaTargetCastBar && ctx.Li;
bool hH = ctx.En && (WantsHideVanillaHudCastBar || ext?.Invoke() == true) && ctx.Li;
Hider.SetHidden("CastBarEnemy", hO);
Hider.SetHidden("_TargetInfoCastBar", hH);
VanillaHudAnchor.SyncMerged(hH, ref _hidM);
if (!ctx.Li || ctx.Tr)
{
Array.Clear(_hid);
_lastNp = 0;
_san = false;
HideAll();
return;
}
if (Root == null || !Cfg.Enabled || ctx.Hide || ctx.Cache == null)
{
Restore();
HideAll();
return;
}
if (PreviewModeIndex != 0)
{
Restore();
RenderPrev(in ctx);
return;
}
var mgr = RaptureAtkUnitManager.Instance();
var np = mgr != null ? (AddonNamePlate*)mgr->GetAddonByName("NamePlate", 1) : null;
var arr = NamePlateNumberArray.Instance();
if (np == null || arr == null || !np->IsVisible || np->NamePlateObjectArray == null)
{
_lastNp = 0;
HideAll();
return;
}
if ((nint)np != _lastNp)
{
_lastNp = (nint)np;
Array.Clear(_hid);
_san = false;
}
if (!_san)
{
_san = true;
int cleaned = 0;
for (int i = 0; i < Math.Clamp(arr->ActiveNamePlateCount, 0, Math.Min(50, arr->ObjectData.Length)); i++)
{
ref var d = ref arr->ObjectData[i];
int si = d.NamePlateObjectIndex;
if ((uint)si >= 50 || _hid[si]) continue;
var o = &np->NamePlateObjectArray[si];
if (o->IsVisible && (d.VisibilityFlags & 2) == 0 && o->GaugeContainer != null && o->GaugeContainer->AtkResNode.IsVisible())
{
o->GaugeContainer->AtkResNode.ToggleVisibility(false);
if (o->GaugeBackground != null) o->GaugeBackground->AtkResNode.ToggleVisibility(false);
if (o->GaugeFill != null) o->GaugeFill->AtkResNode.ToggleVisibility(false);
d.UpdateFlags |= 3;
d.VisibilityFlags &= ~4;
cleaned++;
}
}
if (cleaned > 0)
{
arr->ForceNamePlateRebake = true;
try { np->UpdateAllNamePlates(); }
catch (Exception ex) { Log.Warning($"[FElvUI] NamePlate sanitize rebake: {ex.Message}"); }
}
}
if (Cfg.OnlyInCombat && !(ctx.Cb || (ctx.Lp != null && ctx.Lp->InCombat) || ctx.Cache.HaterC > 0 || ctx.Cache.AnyCb))
{
Restore();
HideAll();
return;
}
Array.Clear(_rep);
int act = Math.Clamp(arr->ActiveNamePlateCount, 0, Math.Min(50, arr->ObjectData.Length));
int mxP = Math.Clamp(Cfg.MaxPlates, 1, 24), cnt = 0;
float npSc = np->Scale > .01f ? np->Scale : 1, mdSq = Cfg.MaxDistance * Cfg.MaxDistance;
Vector3 lPos = ctx.Lp != null ? (Vector3)ctx.Lp->GameObject.Position : Vector3.Zero;
bool pvp = np->IsInPvPArea || arr->IsInPvPArea;
for (int i = 0; i < act; i++)
{
ref readonly var d = ref arr->ObjectData[i];
int si = d.NamePlateObjectIndex;
uint eid = d.EntityId;
if ((uint)si >= 50 || eid == 0) continue;
var o = &np->NamePlateObjectArray[si];
if (!o->IsVisible || o->RootComponentNode == null) continue;
bool self = o->IsLocalPlayer || eid == ctx.LpE;
bool en = !self && ((d.NamePlateKind == UIObjectKind.BattleNpcEnemy && Cfg.EnableEnemyPlates) || (pvp && o->IsPvpEnemy && Cfg.EnablePvpEnemyPlates));
bool fr = !en && Cfg.EnableFriendlyPartyPlates && ((self && Cfg.FriendlyIncludeSelf) || (!self && ctx.Cache.InParty(eid)));
if (!en && !fr) continue;
var obj = FrameCache.ResE(eid);
if (obj == null || !obj->IsCharacter()) continue;
var ch = (Character*)obj;
uint hp = ch->CharacterData.Health;
bool dead = ch->IsDead() || hp == 0;
if ((en && dead) || (fr && dead && !Cfg.FriendlyShowDead)) continue;
bool tgt = eid == ctx.TgtE, foc = eid == ctx.FocE;
if (!tgt && !foc && ctx.Lp != null && Vector3.DistanceSquared(lPos, obj->Position) > mdSq) continue;
uint mHp = Math.Max(1, ch->CharacterData.MaxHealth);
float hpP = dead ? 0 : Math.Clamp((float)hp / mHp, 0, 1);
float shPV = fr && !dead ? Math.Clamp(ch->CharacterData.ShieldValue / 100f, 0, 1) : 0;
byte inv = 0;
bool ra = false, di = false;
var sm = ch->GetStatusManager();
if (sm != null && !en)
{
for (int k = 0; k < sm->Status.Length; k++)
{
uint id = sm->Status[k].StatusId;
if (id == 148) ra = true;
else if (id == 811) inv = 2;
else if (id is 82 or 409 or 810 or 3255 or 1836 && inv == 0) inv = 1;
if (id == 0 || !Cfg.FriendlyShowDispellable) continue;
if (Res.St(id).Disp) di = true;
}
}
bool fAlert = fr && ((di && Cfg.FriendlyShowDispellable) || (inv != 0 && Cfg.FriendlyShowInvulnAlert));
if (fr && !tgt && !foc && Cfg.FriendlyOnlyWhenInjured && !dead && hp >= mHp && shPV < 0.01f && !fAlert) continue;
if (cnt >= mxP) continue;
var rt = &o->RootComponentNode->AtkResNode;
float nSc = rt->ScaleX > .01f ? Math.Clamp(rt->ScaleX, .7f, 2.2f) : 1;
float sx = d.X != 0 || d.Y != 0 ? d.X * npSc + np->X : np->X + (rt->X + rt->Width * .5f) * npSc;
float sy = d.X != 0 || d.Y != 0 ? (d.Y - 8 * nSc) * npSc + np->Y : np->Y + (rt->Y + rt->Height - 8 * nSc) * npSc;
if ((tgt || foc) && Cfg.ClampTargetToScreenTop)
{
sy = MathF.Max(MathF.Max(20, Cfg.TopClampMargin), sy);
sx = Math.Clamp(sx, 80, MathF.Max(160, ctx.VpW - 80));
}
else if (!float.IsFinite(sx) || !float.IsFinite(sy) || sx < -220 || sx > ctx.VpW + 220 || sy < -140 || sy > ctx.VpH + 140) continue;
_rep[si] = true;
if (Cfg.HideVanillaReplacedVisuals) ApplySlot(o, arr, true, !Cfg.KeepVanillaHeadMarkers, si);
else if (_hid[si]) ApplySlot(o, arr, false, false, si);
int stC = 0;
if (sm != null && !en && Cfg.FriendlyShowDispellable)
{
for (int k = 0; k < sm->Status.Length && stC < 2; k++)
{
uint id = sm->Status[k].StatusId;
if (id == 0) continue;
var fd = Res.St(id);
if (!fd.Disp || fd.Icon == 0) continue;
float rem = sm->Status[k].RemainingTime;
if (!float.IsFinite(rem) || rem < 0) rem = 0;
int slotIdx = cnt * 4 + stC;
if ((uint)slotIdx < (uint)_st.Length) _st[slotIdx] = new() { StatusId = id, IconId = ActionMetadataResolver.Stacked(in fd, sm->Status[k].Param), Remaining = rem, CanDispel = true, Category = 2 };
stC++;
}
}
int enm = 0;
bool inE = en && ctx.Cache.HaterOf(eid, out enm);
if (!inE) enm = 0;
bool cast = false, intr = false;
float cP = 0, cR = 0;
string cN = "";
uint cIc = 0;
var ci = en && Cfg.ShowCastBar ? ch->GetCastInfo() : null;
if (ci != null && ctx.Cache.CG.Active(eid, ch, ci, in ctx.Rep, ctx.Dt))
{
cast = true;
intr = ci->Interruptible;
cP = Math.Clamp(ci->CurrentCastTime / ci->TotalCastTime, 0, 1);
cR = MathF.Max(0, ci->TotalCastTime - ci->CurrentCastTime);
var am = Res.Act((ActionType)ci->ActionType, ci->ActionId);
cN = am.Name.Length > 0 ? am.Name : "咏唱中";
cIc = am.Icon;
}
if (sm != null && en && Cfg.ShowStatusIcons && (uint)(cnt * 4 + 4) <= (uint)_st.Length) RowUtil.ExtractEnemy(Res, sm, ctx.LpE, Math.Clamp(Cfg.MaxStatusIcons, 0, 4), Cfg.ShowOwnDebuffs, Cfg.ShowKeyRaidMitigations, false, _st.AsSpan(cnt * 4, 4), ref stC);
_recs[cnt++] = new()
{
Eid = eid, X = sx, Y = sy, NSc = nSc * npSc, Dep = d.Depth, Hos = en, Fr = fr, Self = self, Dead = dead, Ra = ra, Di = di, Inv = inv, Lvl = ch->CharacterData.Level, Boss = en && (mHp >= 500_000 || d.UseLargeNameIcon || ch->CharacterData.ModelScale >= 1.35f), Tgt = tgt, Foc = foc, Nm = ctx.Cache.Names.Span(eid, obj->Name), Ltr = en && Cfg.ShowTargetLetter ? ctx.Cache.GetLtr(eid) : (byte)0, Ic = en ? (d.NameIconId > 0 ? (uint)d.NameIconId : obj->NamePlateIconId) : 0, Job = ch->CharacterData.ClassJob, Hp = dead ? 0 : hp, MHp = mHp, HpP = hpP, TrP = ctx.Cache.Trails.Update(eid, hpP, Cfg.DamageTrailSpeed, ctx.Dt, ctx.Tick), ShP = shPV, InE = inE, Enm = enm, Lost = inE && ctx.Tank && Cfg.InvertEnmityForTank && enm < 100, Cast = cast, Intr = intr, CP = cP, CR = cR, CN = cN, CIc = cIc, StC = (byte)stC
};
}
bool anyR = false;
for (int s = 0; s < 50; s++) if (_hid[s] && (!_rep[s] || !Cfg.HideVanillaReplacedVisuals))
{
ApplySlot(&np->NamePlateObjectArray[s], arr, false, false, s);
anyR = true;
}
if (anyR)
{
arr->ForceNamePlateRebake = true;
np->UpdateAllNamePlates();
}
if (cnt <= 0)
{
HideAll();
return;
}
Span<int> ord = stackalloc int[24];
for (int i = 0; i < cnt; i++) ord[i] = i;
if (cnt > 1 && Cfg.EnableAntiOverlap) AntiOverlap(ord[..cnt]);
SortOrd(ord[..cnt], true);
VanillaHudAnchor.SetVis(Root, true);
float ps = VanillaHudAnchor.Ps(Root), ip = 1 / MathF.Max(.01f, ps);
for (int i = 0; i < cnt; i++) RenderCard(_cards[i], in _recs[ord[i]], _st.AsSpan(ord[i] * 4, _recs[ord[i]].StC), ps, ip, in ctx);
for (int i = cnt; i < 24; i++) _cards[i].Hide();
}
private void SortOrd(Span<int> ord, bool pt)
{
for (int i = 1; i < ord.Length; i++)
{
int k = ord[i], tk = _recs[k].Tgt ? (pt ? 1 : 0) : (pt ? 0 : 1);
float dk = _recs[k].Dep;
int j = i - 1;
while (j >= 0)
{
int tj = _recs[ord[j]].Tgt ? (pt ? 1 : 0) : (pt ? 0 : 1);
if (tj < tk || (tj == tk && (pt ? _recs[ord[j]].Dep >= dk : _recs[ord[j]].Dep <= dk))) break;
ord[j + 1] = ord[j];
j--;
}
ord[j + 1] = k;
}
}
private void AntiOverlap(Span<int> ord)
{
SortOrd(ord, false);
float bs = Fmt.Clamp(Cfg.Scale, .5f, 2.5f, 1), pY = Fmt.Clamp(Cfg.AntiOverlapPadding, 0, 24, 4), mY = MathF.Max(18, Cfg.TopClampMargin);
for (int i = 1; i < ord.Length; i++)
{
ref var c = ref _recs[ord[i]];
if (!c.Hos || c.Tgt) continue;
float oy = c.Y, cs = bs * (c.Boss ? Cfg.BossScaleMultiplier : 1);
float cT = c.Y - (Cfg.Height * .5f + (Cfg.ShowName ? Cfg.NameFontSize + 5 : 0) + (Cfg.ShowStatusIcons && c.StC > 0 ? Cfg.StatusIconSize + 4 : 0)) * cs;
float cB = c.Y + (Cfg.Height * .5f + (Cfg.ShowCastBar && c.Cast ? Cfg.CastBarGap + Cfg.CastBarHeight + 2 : 0)) * cs;
for (int it = 0; it < 3; it++)
{
bool mv = false;
for (int j = 0; j < i; j++)
{
ref readonly var o = ref _recs[ord[j]];
if (!o.Hos) continue;
float os = bs * (o.Tgt ? Cfg.TargetScaleMultiplier : o.Boss ? Cfg.BossScaleMultiplier : 1);
if (MathF.Abs(c.X - o.X) >= (Cfg.Width * cs + Cfg.Width * os) * .5f + 2) continue;
float oT = o.Y - (Cfg.Height * .5f + (Cfg.ShowName ? Cfg.NameFontSize + 5 : 0)) * os;
float oB = o.Y + (Cfg.Height * .5f + (Cfg.ShowCastBar && o.Cast ? Cfg.CastBarGap + Cfg.CastBarHeight + 2 : 0)) * os;
if (cB + pY > oT && cT < oB + pY)
{
float ny = MathF.Max(mY, MathF.Max(oy - 180, oT - pY - (cB - c.Y)));
cT += ny - c.Y;
cB += ny - c.Y;
c.Y = ny;
mv = true;
}
}
if (!mv) break;
}
}
}
private void RenderCard(Card c, in Rec e, ReadOnlySpan<StatusSlotData> sts, float ps, float ip, in UiFrameContext ctx)
{
c.IsVisible = true;
uint nFlags = (e.Tgt ? 1u : 0) | (e.Foc ? 2u : 0) | (e.Di ? 4u : 0) | (e.Intr ? 8u : 0) | (e.Lost ? 16u : 0) | (e.InE ? 32u : 0) | (e.Cast ? 64u : 0) | (e.Dead ? 128u : 0) | (e.Ra ? 256u : 0) | (e.Boss ? 512u : 0) | (e.Fr ? 1024u : 0) | (e.Self ? 2048u : 0) | (ctx.Tank ? 4096u : 0) | ((uint)e.Inv << 13) | ((uint)PreviewModeIndex << 16);
bool nPulse = e.Intr || e.Lost || (e.Fr && e.Inv == 2 && Cfg.FriendlyShowInvulnAlert);
ulong nsa = StateSig.H(ctx.Ep, e.Eid);
nsa = StateSig.H(nsa, e.Hp);
nsa = StateSig.H(nsa, e.MHp);
nsa = StateSig.H(nsa, (int)MathF.Round(e.TrP * 500));
nsa = StateSig.H(nsa, (int)MathF.Round(e.ShP * 100));
nsa = StateSig.H(nsa, (e.Enm << 16) | (e.Job << 8) | e.Lvl);
nsa = StateSig.H(nsa, ((uint)e.Ltr << 24) | (nFlags & 0xFFFFFFu));
nsa = StateSig.H(nsa, e.Ic);
nsa = StateSig.H(nsa, e.CIc);
ulong nsb = StateSig.H(14695981039346656037UL, e.Nm);
nsb = StateSig.H(nsb, e.CN);
nsb = StateSig.H(nsb, (int)MathF.Round(e.CP * 200));
nsb = StateSig.H(nsb, (int)MathF.Round(e.CR * 10));
nsb = StateSig.H(nsb, nPulse ? (int)(ctx.Pulse * 20) : 0);
nsb = StateSig.H(nsb, ((int)MathF.Round(e.NSc * 100) << 16) | ((int)MathF.Round(ps * 100) & 0xFFFF));
nsb = StateSig.H(nsb, sts.Length);
for (int si = 0; si < sts.Length; si++)
{
nsa = StateSig.H(nsa, sts[si].StatusId);
nsa = StateSig.H(nsa, sts[si].IconId);
nsb = StateSig.H(nsb, ((int)MathF.Round(sts[si].Remaining * 10) << 8) | (sts[si].CanDispel ? 1 : 0) | (sts[si].IsHighlight ? 2 : 0));
}
var sig = new StateSig(nsa, nsb);
float ox = e.Fr ? Cfg.OffsetX + Cfg.FriendlyOffsetX : Cfg.OffsetX;
float oy = e.Fr ? Cfg.OffsetY + Cfg.FriendlyOffsetY : Cfg.OffsetY;
float px = MathF.Round((e.X + ox) * ip - c.W * .5f), py = MathF.Round((e.Y + oy) * ip - c.H * .5f);
if (sig == c.Sig && !c.NIc.PendingCrop && !c.CIc.PendingCrop && !c.Sts.PendingCrop)
{
if (px != c.LX || py != c.LY)
{
c.LX = px;
c.LY = py;
c.Position = new(px, py);
}
return;
}
c.Sig = sig;
float nm = Cfg.FollowVanillaScale ? Math.Clamp(e.NSc, .7f, 2.2f) : 1;
float rawCfgSc = e.Fr ? (e.Self ? Cfg.SelfScale : Cfg.FriendlyScale) : Cfg.Scale;
float baseSc = (Math.Clamp(rawCfgSc <= .01f ? 1f : rawCfgSc, e.Fr ? .4f : .5f, 2.5f) * nm) / MathF.Max(.01f, ps);
float mult = e.Fr ? (e.Tgt ? Math.Clamp(Cfg.FriendlyTargetScaleMultiplier, .8f, 1.8f) : 1f) : (e.Boss ? Math.Clamp(Cfg.BossScaleMultiplier, .8f, 1.6f) : 1f) * (e.Tgt ? Math.Clamp(Cfg.TargetScaleMultiplier, .8f, 1.6f) : 1f);
float sc = Math.Clamp(baseSc * mult, e.Fr ? .35f : .45f, 3f);
float bw = MathF.Round(Fmt.Clamp(Cfg.BorderThickness, 0, 3, 1) * sc);
float w = MathF.Max(e.Fr ? 48 : 60, MathF.Round((e.Fr ? Cfg.FriendlyWidth : Cfg.Width) * sc));
float h = MathF.Max(e.Fr ? 4 : 6, MathF.Round((e.Fr ? Cfg.FriendlyHeight : Cfg.Height) * sc));
c.W = w;
c.H = h;
c.LX = MathF.Round((e.X + ox) * ip - w * .5f);
c.LY = MathF.Round((e.Y + oy) * ip - h * .5f);
c.Position = new(c.LX, c.LY);
c.Size = new(w, h);
var bTx = Tex.GetBar(Cfg.BarTexture);
bool fInv = e.Fr && e.Inv != 0 && Cfg.FriendlyShowInvulnAlert;
bool fDi = e.Fr && e.Di && Cfg.FriendlyShowDispellable;
bool fAlert = fInv || fDi;
c.Alpha = e.Tgt || e.Foc || (e.Cast && e.Intr) || fAlert ? 1 : e.Fr ? Cfg.FriendlyAlpha : Cfg.NonTargetAlpha;
bool shB = !e.Fr || (Cfg.FriendlyStyle == FriendlyNamePlateStyle.AlwaysCompactBar && !e.Dead) || (Cfg.FriendlyStyle == FriendlyNamePlateStyle.NameOnlySmartBar && !e.Dead && (e.HpP * 100 < Cfg.FriendlySmartBarThresholdPct || e.ShP >= .01f || fAlert));
if (shB)
{
var gC = e.Fr ? (e.Inv == 2 && Cfg.FriendlyShowInvulnAlert ? Cfg.FriendlyWalkingDeadColor : fDi ? Cfg.FriendlyDispellableColor : e.Inv == 1 && Cfg.FriendlyShowInvulnAlert ? Cfg.FriendlyInvulnColor : e.Foc ? Cfg.FocusBorderColor : Cfg.TargetBorderColor) : e.Cast && e.Intr && Cfg.InterruptiblePulseAlert ? Vector4.Lerp(Cfg.InterruptibleCastColor, Vector4.One, ctx.Pulse * .45f) : e.Lost ? Vector4.Lerp(Cfg.TankLostColor, Vector4.One, ctx.Pulse * .25f) : e.Foc && !e.Tgt ? Cfg.FocusBorderColor : Cfg.TargetBorderColor;
if (e.Tgt || e.Foc || e.Lost || (e.Cast && e.Intr) || fAlert)
{
float gp = MathF.Max(1, MathF.Round(2 * sc));
c.Glow.Set(-gp, -gp, w + gp * 2, h + gp * 2, new(gC.X, gC.Y, gC.Z, .72f));
}
else c.Glow.Vis(false);
c.Out.Set(0, 0, w, h, Cfg.BorderColor);
var fc = e.Fr ? (Cfg.DarkModeHealth ? Cfg.DarkHealthFillColor : Cfg.FriendlyUseJobColor && e.Job > 0 ? JobPalette.JobColor(e.Job) : Cfg.FriendlyColor) : Cfg.DarkModeHealth ? Cfg.DarkHealthFillColor : Cfg.ColorMode == NamePlateColorMode.HostileFlat || !e.InE ? Cfg.HostileColor : ctx.Tank && Cfg.InvertEnmityForTank ? (e.Enm >= 100 ? Cfg.TankSecureColor : Cfg.TankLostColor) : e.Enm >= 100 ? Cfg.ThreatTopColor : e.Enm >= 75 ? Cfg.ThreatHighColor : e.Enm >= 50 ? Cfg.ThreatMidColor : Cfg.HostileColor;
c.HpB.Set(bw, bw, w - bw * 2, h - bw * 2, Cfg.BackgroundColor, e.HpP, fc, bTx, Cfg.ShowDamageTrail, e.TrP, Cfg.DamageTrailColor, e.Fr && Cfg.FriendlyShowShieldBar, e.ShP, Cfg.FriendlyShieldColor);
if (!e.Fr && Cfg.ShowExecuteMarker && Cfg.ExecuteThresholdPercent is > 0 and < 100) c.Tick.Set(MathF.Round(bw + (w - bw * 2) * Cfg.ExecuteThresholdPercent * .01f), bw, MathF.Max(1, MathF.Round(MathF.Max(1f, Cfg.ExecuteMarkerWidth) * sc)), h - bw * 2, Cfg.ExecuteMarkerColor);
else c.Tick.Vis(false);
if (!e.Fr && e.Tgt && Cfg.ShowTargetArrows)
{
float bPad = MathF.Max(1, MathF.Round(sc)), bIw = MathF.Max(1, MathF.Round(MathF.Max(1f, Cfg.TargetArrowWidth) * sc)), bOw = bIw + bPad * 2, bOh = h + bPad * 2, bGap = MathF.Max(0, MathF.Round(Cfg.TargetArrowGap * sc));
c.LBo.Set(-bGap - bOw, -bPad, bOw, bOh, Cfg.BorderColor);
c.LBi.Set(-bGap - bOw + bPad, 0, bIw, h, Cfg.TargetBorderColor);
c.RBo.Set(w + bGap, -bPad, bOw, bOh, Cfg.BorderColor);
c.RBi.Set(w + bGap + bPad, 0, bIw, h, Cfg.TargetBorderColor);
}
else
{
c.LBo.Vis(false);
c.LBi.Vis(false);
c.RBo.Vis(false);
c.RBi.Vis(false);
}
}
else
{
c.Glow.Vis(false);
c.Out.Vis(false);
c.HpB.Hide();
c.Tick.Vis(false);
c.LBo.Vis(false);
c.LBi.Vis(false);
c.RBo.Vis(false);
c.RBi.Vis(false);
}
uint nFs = Fs(e.Fr ? Cfg.FriendlyNameFontSize : Cfg.NameFontSize, sc), hFs = Fs(Cfg.HpFontSize, sc);
float nh = nFs + 4, nT = shB ? MathF.Round(-nh - sc) : MathF.Round((h - nh) * .5f);
string dn = e.Fr ? (Cfg.FriendlyNameFormat switch { FriendlyNameFormat.JobNameCn => JobPalette.CnName(e.Job) is { Length: > 0 } cn ? cn : e.Nm, FriendlyNameFormat.JobAbbrev => JobPalette.Abbr(e.Job) is { Length: > 0 } ab ? ab : e.Nm, FriendlyNameFormat.PlayerAndJob => JobPalette.Abbr(e.Job) is { Length: > 0 } a2 ? $"{e.Nm} [{a2}]" : e.Nm, _ => e.Nm }) + (e.Dead ? (e.Ra ? " [待起]" : " [阵亡]") : "") : (Cfg.ShowLevel && e.Lvl > 0 ? $"Lv.{Fmt.Int(e.Lvl)} " : "") + e.Nm + (Cfg.ShowTargetLetter && e.Ltr != 0 ? $" {Fmt.Box[e.Ltr]}" : "");
string hpS = e.Fr || Cfg.HpTextMode == NamePlateHpTextMode.Hidden || e.MHp <= 1 ? "" : Cfg.HpTextMode switch
{
NamePlateHpTextMode.ValueAndPercentParen => $"{Fmt.Abbrev(e.Hp)} ({(e.Boss ? Fmt.PctOne(e.HpP) : Fmt.Pct((int)MathF.Round(e.HpP * 100)))})", NamePlateHpTextMode.ValueAndPercent => $"{Fmt.Abbrev(e.Hp)} | {Fmt.Pct((int)MathF.Round(e.HpP * 100))}", NamePlateHpTextMode.ShortValue => Fmt.Abbrev(e.Hp), _ => Fmt.Pct((int)MathF.Round(e.HpP * 100))
};
float hw = hpS.Length > 0 ? Fmt.EstimateTextWidth(hpS, hFs, 4 * sc, 24 * sc, w * .55f) : 0;
float ePad = MathF.Round(Cfg.TextPaddingX * sc);
if (e.Fr && Cfg.FriendlyStyle == FriendlyNamePlateStyle.IconOnly && e.Job > 0)
{
float iz = MathF.Max(14, MathF.Round(Cfg.FriendlyJobIconSize * 1.35f * sc));
c.Nm.Vis(false);
c.Hp.Vis(false);
c.NIc.Set(MathF.Round((w - iz) * .5f + Cfg.FriendlyJobIconOffsetX * sc), MathF.Round((h - iz) * .5f + Cfg.FriendlyJobIconOffsetY * sc), iz, iz, JobPalette.JobIconId(e.Job, Cfg.FriendlyJobIconStyle), Cfg.FriendlyJobIconStyle == JobIconStyle.FramedSquare ? Cfg.FriendlyJobIconCrop : 0);
}
else if (e.Fr)
{
float cw = MathF.Max(w + 80 * sc, 200 * sc), fnx, fny, fnw, fnh;
AlignmentType fnAl;
float fEst = Fmt.EstimateTextWidth(dn, nFs, 0, 16, cw);
var fFont = Cfg.FriendlyUseCustomFont ? Fmt.Ft(Cfg.FriendlyNameFont) : Fmt.Ft(Cfg.NameFont);
if (Cfg.FriendlyNameAnchor == FrameAnchor.Auto)
{
fnx = MathF.Round((w - cw) * .5f + Cfg.FriendlyNameOffsetX * sc);
fny = MathF.Round(nT + Cfg.FriendlyNameOffsetY * sc);
fnw = cw;
fnh = nh;
fnAl = Fmt.Al(Cfg.FriendlyNameAlign, AlignmentType.Center);
}
else TextLayout.Resolve(Cfg.FriendlyNameAnchor, Cfg.FriendlyNameAlign, bw, bw, MathF.Max(16, w - bw * 2), MathF.Max(4, h - bw * 2), 0, 0, w, h, ePad, sc, nFs, fEst, false, Cfg.FriendlyNameOffsetX, Cfg.FriendlyNameOffsetY, out fnx, out fny, out fnw, out fnh, out fnAl);
var nc = e.Dead ? (e.Ra ? new(.25f, .9f, .62f, 1) : new(.62f, .64f, .68f, .92f)) : fDi ? Cfg.FriendlyDispellableColor : e.Inv == 2 && Cfg.FriendlyShowInvulnAlert ? Cfg.FriendlyWalkingDeadColor : e.Inv == 1 && Cfg.FriendlyShowInvulnAlert ? Cfg.FriendlyInvulnColor : Cfg.FriendlyUseJobColor && e.Job > 0 ? JobPalette.RdColor(e.Job) : Cfg.FriendlyNameColor;
c.Nm.Set(fnx, fny, fnw, fnh, dn, fFont, nFs, fnAl, nc, Cfg.FriendlyNameOutlineColor, false, Cfg.FriendlyNameEffect);
c.Hp.Vis(false);
if (Cfg.FriendlyShowJobIcon && e.Job > 0)
{
float iz = MathF.Max(10, MathF.Round(Cfg.FriendlyJobIconSize * sc)), iGap = MathF.Round(MathF.Max(0, Cfg.FriendlyJobIconGap) * sc);
float nmW = MathF.Min(fEst, fnw), nmCtr = fnAl == AlignmentType.Left ? fnx + nmW * .5f : fnAl == AlignmentType.Right ? fnx + fnw - nmW * .5f : fnx + fnw * .5f;
var (ix, iy) = Cfg.FriendlyJobIconPlacement switch
{
FriendlyIconPlacement.RightOfName => (nmCtr + nmW * .5f + iGap, fny + (fnh - iz) * .5f), FriendlyIconPlacement.AboveName => (nmCtr - iz * .5f, fny - iz - iGap), FriendlyIconPlacement.BelowName => (nmCtr - iz * .5f, fny + fnh + iGap), _ => (nmCtr - nmW * .5f - iz - iGap, fny + (fnh - iz) * .5f)
};
c.NIc.Set(MathF.Round(ix + Cfg.FriendlyJobIconOffsetX * sc), MathF.Round(iy + Cfg.FriendlyJobIconOffsetY * sc), iz, iz, JobPalette.JobIconId(e.Job, Cfg.FriendlyJobIconStyle), Cfg.FriendlyJobIconStyle == JobIconStyle.FramedSquare ? Cfg.FriendlyJobIconCrop : 0);
}
else c.NIc.Vis(false);
}
else if (Cfg.ShowName)
{
bool fh = Cfg.LayoutStyle == NamePlateLayoutStyle.FloatingHeader;
bool hpInHdr = hpS.Length > 0 && Cfg.HpAnchor == FrameAnchor.Auto;
float cw = MathF.Max(w + 80 * sc, 200 * sc), ir = 0, enx, eny, enw, enh;
AlignmentType enAl;
if (Cfg.NameAnchor == FrameAnchor.Auto)
{
enx = fh ? 0 : MathF.Round((w - cw) * .5f);
eny = nT;
enw = fh ? MathF.Max(36, w - (hpInHdr ? hw : 0) - 4 * sc) : cw;
enh = nh;
enAl = Fmt.Al(Cfg.NameAlign, fh ? AlignmentType.Left : AlignmentType.Center);
if (Cfg.ShowNameIcon && e.Ic != 0)
{
float iz = Cfg.NameIconSize > .5f ? MathF.Max(8, MathF.Round(Cfg.NameIconSize * sc)) : MathF.Max(12, MathF.Round(nFs * (e.Boss ? 1.45f : 1.32f)));
float iGap = MathF.Round(MathF.Max(0, Cfg.NameIconGap) * sc);
float ix = fh ? 0 : MathF.Round((w - Fmt.EstimateTextWidth(dn, nFs, 0, 16, cw)) * .5f - iz - iGap);
c.NIc.Set(MathF.Round(ix + Cfg.NameIconOffsetX * sc), MathF.Round(eny + (enh - iz) * .5f + Cfg.NameOffsetY * sc + Cfg.NameIconOffsetY * sc), iz, iz, e.Ic);
if (fh) ir = iz + iGap;
}
else c.NIc.Vis(false);
enx = MathF.Round(enx + (fh ? ir : 0) + Cfg.NameOffsetX * sc);
eny = MathF.Round(eny + Cfg.NameOffsetY * sc);
}
else
{
float nEst = Fmt.EstimateTextWidth(dn, nFs, 4 * sc, 24 * sc, cw);
TextLayout.Resolve(Cfg.NameAnchor, Cfg.NameAlign, bw, bw, MathF.Max(16, w - bw * 2), MathF.Max(4, h - bw * 2), 0, 0, w, h, ePad, sc, nFs, nEst, true, Cfg.NameOffsetX, Cfg.NameOffsetY, out enx, out eny, out enw, out enh, out enAl);
if (Cfg.ShowNameIcon && e.Ic != 0)
{
float iz = Cfg.NameIconSize > .5f ? MathF.Max(8, MathF.Round(Cfg.NameIconSize * sc)) : MathF.Max(12, MathF.Round(nFs * (e.Boss ? 1.45f : 1.32f)));
float iGap = MathF.Round(MathF.Max(0, Cfg.NameIconGap) * sc);
float nmW = MathF.Min(nEst, enw), ix = enAl == AlignmentType.Left ? enx : enAl == AlignmentType.Right ? enx + enw - nmW - iz - iGap : enx + (enw - nmW) * .5f - iz - iGap;
c.NIc.Set(MathF.Round(ix + Cfg.NameIconOffsetX * sc), MathF.Round(eny + (enh - iz) * .5f + Cfg.NameIconOffsetY * sc), iz, iz, e.Ic);
if (enAl == AlignmentType.Left)
{
enx += iz + iGap;
enw = MathF.Max(24, enw - iz - iGap);
}
}
else c.NIc.Vis(false);
}
var nc = Cfg.DarkModeHealth ? JobPalette.Lift(Cfg.HostileColor, .28f) : Cfg.NameColor;
c.Nm.Set(enx, eny, enw, enh, dn, Fmt.Ft(Cfg.NameFont), nFs, enAl, nc, Cfg.NameOutlineColor, fh && hpInHdr, Cfg.NameEffect);
if (hpS.Length > 0)
{
if (Cfg.HpAnchor == FrameAnchor.Auto) c.Hp.Set(MathF.Round(w - hw + Cfg.HpOffsetX * sc), MathF.Round(nT + Cfg.HpOffsetY * sc), hw, nh, hpS, Fmt.Ft(Cfg.HpFont), hFs, Fmt.Al(Cfg.HpAlign, AlignmentType.Right), Cfg.HpColor, Cfg.HpOutlineColor, false, Cfg.HpEffect);
else
{
TextLayout.Resolve(Cfg.HpAnchor, Cfg.HpAlign, bw, bw, MathF.Max(16, w - bw * 2), MathF.Max(4, h - bw * 2), 0, 0, w, h, ePad, sc, hFs, hw, false, Cfg.HpOffsetX, Cfg.HpOffsetY, out float hx, out float hy, out float hw2, out float hh2, out var hAl);
c.Hp.Set(hx, hy, hw2, hh2, hpS, Fmt.Ft(Cfg.HpFont), hFs, hAl, Cfg.HpColor, Cfg.HpOutlineColor, false, Cfg.HpEffect);
}
}
else c.Hp.Vis(false);
}
else
{
c.NIc.Vis(false);
c.Nm.Vis(false);
if (!e.Fr && hpS.Length > 0)
{
if (Cfg.HpAnchor == FrameAnchor.Auto) c.Hp.Set(MathF.Round(w - hw + Cfg.HpOffsetX * sc), MathF.Round(nT + Cfg.HpOffsetY * sc), hw, nh, hpS, Fmt.Ft(Cfg.HpFont), hFs, Fmt.Al(Cfg.HpAlign, AlignmentType.Right), Cfg.HpColor, Cfg.HpOutlineColor, false, Cfg.HpEffect);
else
{
TextLayout.Resolve(Cfg.HpAnchor, Cfg.HpAlign, bw, bw, MathF.Max(16, w - bw * 2), MathF.Max(4, h - bw * 2), 0, 0, w, h, ePad, sc, hFs, hw, false, Cfg.HpOffsetX, Cfg.HpOffsetY, out float hx, out float hy, out float hw2, out float hh2, out var hAl);
c.Hp.Set(hx, hy, hw2, hh2, hpS, Fmt.Ft(Cfg.HpFont), hFs, hAl, Cfg.HpColor, Cfg.HpOutlineColor, false, Cfg.HpEffect);
}
}
else c.Hp.Vis(false);
}
if (!e.Fr && Cfg.ShowCastBar && e.Cast)
{
float cW = Cfg.CastBarWidth > .5f ? MathF.Max(40, MathF.Round(Cfg.CastBarWidth * sc)) : w;
float cX = MathF.Round((w - cW) * .5f + Cfg.CastBarOffsetX * sc);
float cY = MathF.Round(h + MathF.Round(Cfg.CastBarGap * sc) + Cfg.CastBarOffsetY * sc), cH = MathF.Max(8, MathF.Round(Cfg.CastBarHeight * sc));
var cb = e.Intr && Cfg.InterruptiblePulseAlert ? Vector4.Lerp(Cfg.InterruptibleCastColor, Vector4.One, ctx.Pulse * .5f) : Cfg.BorderColor;
var mcSt = Cfg.ToMiniCastStyle(Cfg.ShowCastTime);
c.Cast.Set(cX + bw, cY + bw, cW - bw * 2, cH - bw * 2, bw, true, cb, Cfg.BackgroundColor, e.Intr ? Vector4.Lerp(Cfg.InterruptibleCastColor, Vector4.One, ctx.Pulse * .25f) : Cfg.CastBarColor, bTx, e.CP, 0, e.Intr ? $"! {e.CN}" : e.CN, Cfg.ShowCastTime ? Fmt.Tenth(e.CR) : "", Fs(Cfg.CastFontSize, sc, 44), sc, true, in mcSt);
if (Cfg.ShowCastIcon && e.CIc != 0)
{
float bs = Cfg.CastIconSize > .5f ? MathF.Max(8, MathF.Round(Cfg.CastIconSize * sc)) : cH + MathF.Round(2 * sc);
float iGap = MathF.Round(MathF.Max(0, Cfg.CastIconGap) * sc);
float cix = MathF.Round((Cfg.CastIconOnRight ? cX + cW + iGap : cX - bs - iGap) + Cfg.CastIconOffsetX * sc);
float ciy = MathF.Round(cY + (cH - bs) * .5f + Cfg.CastIconOffsetY * sc);
c.CIcB.Set(cix, ciy, bs, bs, cb);
c.CIc.Set(cix + bw, ciy + bw, bs - bw * 2, bs - bw * 2, e.CIc, Cfg.CastIconCrop);
}
else
{
c.CIcB.Vis(false);
c.CIc.Vis(false);
}
}
else
{
c.Cast.Hide();
c.CIcB.Vis(false);
c.CIc.Vis(false);
}
var (sAx, sAy, sLm) = Cfg.StatusAnchor switch
{
NamePlateStatusAnchor.AboveBar => (w * .5f, 0f, 3), NamePlateStatusAnchor.BelowBar => (w * .5f, h + (!e.Fr && e.Cast && Cfg.ShowCastBar ? (Cfg.CastBarGap + Cfg.CastBarHeight) * sc : 0), 6), NamePlateStatusAnchor.LeftOfBar => (0f, h * .5f, 1), NamePlateStatusAnchor.RightOfBar => (w + 3 * sc, h * .5f, 0), _ => (w * .5f, nT, 3)
};
var stSt = Cfg.ToStatusStyle();
c.Sts.Update(sts, sts.Length, sAx, sAy, MathF.Max(14, MathF.Round(Cfg.StatusIconSize * sc)), MathF.Round(Cfg.StatusIconGap * sc), sc, Cfg.StatusIconStyle, sLm, Cfg.BorderColor, Cfg.FriendlyDispellableColor, new(.32f, .86f, 1, .95f), Cfg.ShowStatusTimers, false, true, in stSt);
}
private static float ResolvePreviewNativeScale()
{
var mgr = RaptureAtkUnitManager.Instance();
var np = mgr != null ? (AddonNamePlate*)mgr->GetAddonByName("NamePlate", 1) : null;
if (np != null)
{
float npSc = np->Scale > .01f ? np->Scale : 1f;
if (np->NamePlateObjectArray != null)
{
for (int pass = 0; pass < 2; pass++)
{
for (int s = 0; s < 50; s++)
{
var o = &np->NamePlateObjectArray[s];
if (pass == 0 && !o->IsVisible) continue;
if (o->RootComponentNode == null) continue;
float sx = o->RootComponentNode->AtkResNode.ScaleX;
if (sx > .01f) return Math.Clamp(Math.Clamp(sx, .7f, 2.2f) * npSc, .7f, 2.2f);
}
}
}
}
return Math.Clamp(VanillaHudAnchor.UiScale(), .7f, 2.2f);
}
private void RenderPrev(in UiFrameContext ctx)
{
if (Root == null) return;
_pc += ctx.Dt;
float cx = ctx.VpW * .5f, cy = ctx.VpH * .36f, lp = (_pc * .35f) % 1;
float pns = ResolvePreviewNativeScale(), effN = Cfg.FollowVanillaScale ? pns : 1f;
float enemyBase = Math.Clamp(Cfg.Scale <= .01f ? 1f : Cfg.Scale, .5f, 2.5f) * effN;
float bossScale = enemyBase * Math.Clamp(Cfg.BossScaleMultiplier, .8f, 1.6f) * Math.Clamp(Cfg.TargetScaleMultiplier, .8f, 1.6f);
float addScale = enemyBase;
float bossW = Cfg.Width * bossScale, addW = Cfg.Width * addScale;
float enemyGap = MathF.Max(28f, 36f * effN);
float bossBottom = (Cfg.Height * .5f + (Cfg.ShowCastBar ? Cfg.CastBarGap + Cfg.CastBarHeight + 10f : 0f)) * bossScale;
float friendlyRowY = cy + bossBottom + MathF.Max(48f, 42f * effN);
float selfRowY = friendlyRowY + MathF.Max(44f, 40f * effN);
float friendlyHalfSpan = MathF.Max(95f * effN, Cfg.FriendlyWidth * effN + 24f * effN);
float ps = VanillaHudAnchor.Ps(Root), ip = 1 / MathF.Max(.01f, ps);
VanillaHudAnchor.SetVis(Root, true);
RenderCard(_cards[0], new() { Eid = 0xFFFFFF01u, X = cx + addW * .5f + enemyGap * .5f, Y = cy + MathF.Round(18f * effN), NSc = pns, Hos = true, Nm = "魔导先锋", Ltr = 2, Lvl = 90, Ic = 61703, Hp = 482_000, MHp = 750_000, HpP = .642f, TrP = .72f, InE = true, Enm = ctx.Tank ? 72 : 84, Lost = ctx.Tank && Cfg.InvertEnmityForTank, Cast = Cfg.ShowCastBar, CP = lp, CR = (1 - lp) * 3, CN = "魔导激光", CIc = 212103 }, default, ps, ip, in ctx);
_st[0] = new() { StatusId = 1193, IconId = 213901, Remaining = 8.4f, IsHighlight = true };
_st[1] = new() { StatusId = 1195, IconId = 213903, Remaining = 6.2f, IsHighlight = true };
_st[2] = new() { StatusId = 1871, IconId = 210402, Remaining = 14.5f };
RenderCard(_cards[1], new() { Eid = 0xFFFFFF02u, X = cx - bossW * .5f - enemyGap * .5f, Y = cy, NSc = pns, Hos = true, Boss = true, Tgt = true, Foc = true, Nm = "阿修罗", Ltr = 1, Lvl = 90, Ic = 61703, Hp = 3_840_000, MHp = 10_000_000, HpP = .384f, TrP = .46f, InE = true, Enm = 100, Cast = Cfg.ShowCastBar, Intr = true, CP = lp, CR = (1 - lp) * 4, CN = "化身剑技", CIc = 212103 }, Cfg.ShowStatusIcons ? _st.AsSpan(0, Math.Min(3, Math.Clamp(Cfg.MaxStatusIcons, 0, 4))) : default, ps, ip, in ctx);
int idx = 2;
if (Cfg.EnableFriendlyPartyPlates)
{
RenderCard(_cards[idx++], new() { Eid = 0xFFFFFF03u, X = cx - friendlyHalfSpan, Y = friendlyRowY, NSc = pns, Fr = true, Nm = "光之战士", Job = 21, Hp = 145_000, MHp = 145_000, HpP = 1, TrP = 1 }, default, ps, ip, in ctx);
_st[4] = new() { StatusId = 9999, IconId = 215002, Remaining = 12, CanDispel = true, Category = 2 };
RenderCard(_cards[idx++], new() { Eid = 0xFFFFFF04u, X = cx + friendlyHalfSpan, Y = friendlyRowY, NSc = pns, Fr = true, Nm = "阿尔菲诺", Job = 40, Hp = 52_800, MHp = 85_000, HpP = .621f, TrP = .72f, ShP = .18f, Di = Cfg.FriendlyShowDispellable }, Cfg.FriendlyShowDispellable ? _st.AsSpan(4, 1) : default, ps, ip, in ctx);
if (Cfg.FriendlyIncludeSelf) RenderCard(_cards[idx++], new() { Eid = 0xFFFFFF05u, X = cx, Y = selfRowY, NSc = pns, Fr = true, Self = true, Nm = "自己", Job = ctx.Job > 0 ? ctx.Job : (byte)25, Hp = 90_000, MHp = 90_000, HpP = 1, TrP = 1 }, default, ps, ip, in ctx);
}
for (int i = idx; i < 24; i++) _cards[i].Hide();
}
private static void Tog(AtkResNode* n, bool v)
{
if (n != null) n->ToggleVisibility(v);
}
private void ApplySlot(AddonNamePlate.NamePlateObject* o, NamePlateNumberArray* arr, bool hi, bool mk, int si)
{
if (o == null || o->RootComponentNode == null)
{
_hid[si] = false;
return;
}
bool wn = false, wg = false, wi = false;
if (!hi && arr != null) for (int i = 0; i < Math.Clamp(arr->ActiveNamePlateCount, 0, Math.Min(50, arr->ObjectData.Length)); i++) if (arr->ObjectData[i].NamePlateObjectIndex == si)
{
wn = (arr->ObjectData[i].VisibilityFlags & 1) != 0;
wg = (arr->ObjectData[i].VisibilityFlags & 2) != 0;
wi = wn && arr->ObjectData[i].NameIconId > 0;
arr->ObjectData[i].UpdateFlags |= 3;
arr->ObjectData[i].VisibilityFlags &= ~4;
break;
}
Tog(o->NameContainer, wn);
Tog(o->NameText != null ? &o->NameText->AtkResNode : null, wn);
Tog(o->GaugeContainer != null ? &o->GaugeContainer->AtkResNode : null, wg);
Tog(o->GaugeBackground != null ? &o->GaugeBackground->AtkResNode : null, wg);
Tog(o->GaugeFill != null ? &o->GaugeFill->AtkResNode : null, wg);
Tog(o->NameIcon != null ? &o->NameIcon->AtkResNode : null, wi);
if (hi && mk) Tog(o->MarkerIcon != null ? &o->MarkerIcon->AtkResNode : null, false);
o->BakeData.Alpha = (byte)(hi ? 0 : 255);
_hid[si] = hi;
}
private void Restore()
{
bool any = false;
for (int s = 0; s < 50; s++) if (_hid[s])
{
any = true;
break;
}
if (!any) return;
var m = RaptureAtkUnitManager.Instance();
var np = m != null ? (AddonNamePlate*)m->GetAddonByName("NamePlate", 1) : null;
var arr = NamePlateNumberArray.Instance();
if (np != null && np->IsVisible && np->RootNode != null && np->NamePlateObjectArray != null)
{
for (int s = 0; s < 50; s++) if (_hid[s]) ApplySlot(&np->NamePlateObjectArray[s], arr, false, false, s);
if (arr != null) arr->ForceNamePlateRebake = true;
try { np->UpdateAllNamePlates(); }
catch (Exception ex) { Log.Warning($"[FElvUI] NamePlate restore rebake: {ex.Message}"); }
}
else Array.Clear(_hid);
}
private void HideAll()
{
for (int i = 0; i < 24; i++) _cards[i]?.Hide();
VanillaHudAnchor.SetVis(Root, false);
}
public override void ResetDefaults()
{
PresetManager.Populate(Cfg, new NamePlateConfig());
ConfigSanitizer.Bump();
Save();
}
public override void DrawSettings() => FElvUI.Ui.NamePlateSettingsUi.Draw(Cfg, Save);
public override void Dispose()
{
Restore();
Hider.SetHidden("CastBarEnemy", false);
Hider.SetHidden("_TargetInfoCastBar", false);
VanillaHudAnchor.SyncMerged(false, ref _hidM);
base.Dispose();
}
}
