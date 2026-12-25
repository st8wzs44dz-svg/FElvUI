using Dalamud.Plugin.Services;
using FElvUI.Modules.PlayerCastBar;
using FElvUI.Modules.TargetCastBar;
using FElvUI.Modules.UnitFrames;
using FElvUI.Ui;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.UI.Arrays;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Nodes;
using KamiToolKit.Overlay.UiOverlay;
using KtkMenu = KamiToolKit.ContextMenu.ContextMenu;
namespace FElvUI.Modules;
internal abstract class HudModuleBase<TCfg>( TCfg cfg, UiTextureLibrary tx, VanillaAddonHider h, ActionMetadataResolver r, IPluginLog log, Action save) : IUiRedrawModule where TCfg : HudPosConfig
{
protected readonly TCfg Cfg = cfg;
protected readonly UiTextureLibrary Tex = tx;
protected readonly VanillaAddonHider Hider = h;
protected readonly ActionMetadataResolver Res = r;
protected readonly IPluginLog Log = log;
protected readonly Action Save = save;
protected readonly ModuleCircuitBreaker Brk = new();
protected OverlayController? Ov;
protected OverlayNode? Root;
protected CastOverlayLayerOption Lay = cfg.OverlayLayer;
protected bool Dis;
public abstract string Id
{
get;
}
public abstract string DisplayName
{
get;
}
public abstract string Category
{
get;
}
public virtual bool SupportsHudPositionEdit => true;
public virtual string? PositionEditHint => null;
public abstract string[] PreviewModeLabels
{
get;
}
public int PreviewModeIndex { get; set; } public abstract int DefaultEditPreviewIndex
{
get;
}
public OverlayNode? RootOverlayNode => Root;
protected abstract string AddonName
{
get;
}
protected virtual bool Ctr => true;
protected virtual bool WantHide => Cfg.Enabled;
public bool IsEnabled
{
get => Cfg.Enabled;
set
{
if (Cfg.Enabled == value) return;
Cfg.Enabled = value;
OnEnChg();
ConfigSanitizer.Bump();
Save();
}
}
protected virtual void OnEnChg()
{
if (AddonName.Length > 0) Hider.SetHidden(AddonName, WantHide);
}
protected abstract OverlayNode Make();
protected abstract void Tick(in UiFrameContext ctx);
protected virtual void OnTrip()
{
VanillaHudAnchor.SetVis(Root, false);
if (AddonName.Length > 0) Hider.SetHidden(AddonName, false);
}
protected virtual void OnLayerChanged() {}
public void Initialize(OverlayController oc)
{
Ov = oc;
Root = Make();
Lay = Cfg.OverlayLayer;
oc.AddNode(Root);
OnEnChg();
}
public void Update(in UiFrameContext ctx)
{
if (Dis || Root == null || !Brk.ShouldRun()) return;
try
{
if (Cfg.OverlayLayer != Lay && Ov != null && Root is HudOverlay ho)
{
Lay = Cfg.OverlayLayer;
Ov.RemoveNode(Root);
ho.Layer = ToLay(Lay);
Ov.AddNode(Root);
OnLayerChanged();
}
if (!Cfg.HasNormalizedPosition && ctx.Li && AddonName.Length > 0)
{
if (VanillaHudAnchor.ReadPos(AddonName, Ctr, out float x, out float y))
{
Cfg.NormX = x;
Cfg.NormY = y;
}
Cfg.AnchorToVanillaHud = false;
Cfg.HasNormalizedPosition = true;
Save();
}
Tick(in ctx);
Brk.RecordSuccess();
}
catch (Exception ex)
{
Brk.RecordFailure(ex, Id, OnTrip);
}
}
protected unsafe float CalcSc(in UiFrameContext ctx, out float ps, out float bw, float mxBt = 4)
{
ps = VanillaHudAnchor.Ps(Root!);
float sc = Math.Clamp((Cfg.FollowVanillaHudScale ? ctx.UiSc / ps : 1) * Fmt.Clamp(Cfg.Scale, .4f, 3, 1), .4f, 3);
bw = MathF.Round(Fmt.Clamp(Cfg.BorderThickness, 0, mxBt, 1) * sc);
return sc;
}
protected static uint Fs(int sz, float sc, float mx = 56) => (uint)Math.Clamp(MathF.Round(sz * sc), 6, mx);
public bool TryGetEditScreenRect(out Vector2 tl, out Vector2 sz) => VanillaHudAnchor.Rect(Root, out tl, out sz);
public virtual void ApplyEditDragDelta(Vector2 d)
{
VanillaHudAnchor.Vp(out float vw, out float vh);
Cfg.AnchorToVanillaHud = false;
Cfg.HasNormalizedPosition = true;
Cfg.NormX = Fmt.Clamp(Cfg.NormX + d.X / MathF.Max(1, vw), .01f, .99f, .5f);
Cfg.NormY = Fmt.Clamp(Cfg.NormY + d.Y / MathF.Max(1, vh), .01f, .99f, .5f);
ConfigSanitizer.Bump();
}
public abstract void ResetDefaults();
public abstract void DrawSettings();
public static OverlayLayer ToLay(CastOverlayLayerOption o) => o == CastOverlayLayerOption.AboveUserInterface ? OverlayLayer.AboveUserInterface : OverlayLayer.BehindUserInterface;
public virtual void Dispose()
{
if (Dis) return;
Dis = true;
if (AddonName.Length > 0) Hider.SetHidden(AddonName, false);
if (Ov != null && Root != null) try
{
Ov.RemoveNode(Root);
}
catch (Exception ex)
{
Log.Warning($"[FElvUI] Rm {Id}: {ex.Message}");
}
Root?.Dispose();
Root = null;
}
}
internal sealed class CastNodes
{
public readonly OverlayNode Root;
public SBg Glow, Out, IcB, IcBg, Bg, LatZ, Tick;
public STex Fill, Spk;
public SIcon Ic;
public SText Nm, Tm, Lat;
public CastNodes(CastOverlayLayerOption l)
{
Root = new HudOverlay(HudModuleBase<PlayerCastBarConfig>.ToLay(l));
Root.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
Glow = new(Root);
Out = new(Root);
IcB = new(Root);
IcBg = new(Root);
Ic = new(Root);
Bg = new(Root);
Fill = new(Root);
LatZ = new(Root);
Tick = new(Root);
Spk = new(Root);
Nm = new(Root, FontType.Axis, 13, AlignmentType.Left, true);
Tm = new(Root, FontType.MiedingerMed, 13, AlignmentType.Right);
Lat = new(Root, FontType.MiedingerMed, 11, AlignmentType.Right);
VanillaHudAnchor.SetVis(Root, false);
}
}
internal static unsafe class CastRenderer
{
public static void Draw(CastNodes n, CastBarConfigBase cfg, UiTextureLibrary tx, in UiFrameContext ctx, int st, string sp, uint ic, float el, float tot, float pr, float al, bool sl, bool intr, float lat, byte job)
{
VanillaHudAnchor.SetVis(n.Root, true);
n.Root.Alpha = Math.Clamp(al, 0, 1);
float ps = VanillaHudAnchor.Ps(n.Root);
float sc = Math.Clamp((cfg.FollowVanillaHudScale ? ctx.UiSc / ps : 1) * Fmt.Clamp(cfg.Scale, .4f, 3, 1), .4f, 3);
float b = MathF.Round(Fmt.Clamp(cfg.BorderThickness, 0, 4, 1) * sc);
float w = MathF.Max(80, MathF.Round(cfg.Width * sc)), h = MathF.Max(14, MathF.Round(cfg.Height * sc));
float px = MathF.Round(cfg.NormX * ctx.VpW / ps - w * .5f), py = MathF.Round(cfg.NormY * ctx.VpH / ps - h * .5f);
if (n.Root.X != px || n.Root.Y != py) n.Root.Position = new(px, py);
if (n.Root.Width != w || n.Root.Height != h) n.Root.Size = new(w, h);
var pC = cfg as PlayerCastBarConfig;
var tC = cfg as TargetCastBarConfig;
bool wI = cfg.IconPosition != CastIconPosition.Hidden && (ic > 0 || !cfg.HideIconWhenMissing);
float gp = MathF.Round(Fmt.Clamp(cfg.IconGap, 0, 24, 0) * sc), bX = 0, bW = w, bL = b;
float barW = MathF.Max(30, w - b * 2), barH = MathF.Max(8, h - b * 2);
bool pul = tC != null && st == 1 && intr && tC.InterruptiblePulseAlert;
var bCol = pul ? Vector4.Lerp(tC!.InterruptibleCastColor, Vector4.One, ctx.Pulse * .45f) : cfg.BorderColor;
if (pul)
{
float g = MathF.Max(1, MathF.Round(tC!.InterruptibleGlowSize * sc));
n.Glow.Set(-g, -g, w + g * 2, h + g * 2, new(bCol.X, bCol.Y, bCol.Z, .55f + .3f * ctx.Pulse));
}
else n.Glow.Vis(false);
if (wI)
{
bool lf = cfg.IconPosition == CastIconPosition.Left;
float iOx = MathF.Round(cfg.IconOffsetX * sc), iOy = MathF.Round(cfg.IconOffsetY * sc);
if (gp <= 0 && cfg.IconSize <= .5f && MathF.Abs(cfg.IconOffsetX) <= .1f && MathF.Abs(cfg.IconOffsetY) <= .1f && cfg.IconShowBorder)
{
float ix = lf ? b : w - b - barH;
n.IcB.Vis(false);
n.IcBg.Set(ix, b, barH, barH, cfg.BackgroundColor);
n.Ic.Set(ix, b, barH, barH, ic, cfg.IconCrop);
bL = lf ? b * 2 + barH : b;
barW = MathF.Max(30, w - barH - b * 3);
}
else
{
float iz = MathF.Max(10, cfg.IconSize > .5f ? MathF.Round(cfg.IconSize * sc) : barH);
float ib = cfg.IconShowBorder ? b : 0, bs = iz + ib * 2;
float ix = lf ? 0 : w - bs, iy = MathF.Round((h - bs) * .5f);
if (cfg.IconShowBorder) n.IcB.Set(ix + iOx, iy + iOy, bs, bs, bCol);
else n.IcB.Vis(false);
n.IcBg.Set(ix + ib + iOx, iy + ib + iOy, iz, iz, cfg.BackgroundColor);
n.Ic.Set(ix + ib + iOx, iy + ib + iOy, iz, iz, ic, cfg.IconCrop);
bX = lf ? bs + gp : 0;
bW = MathF.Max(40, w - bs - gp);
bL = bX + b;
barW = MathF.Max(30, bW - b * 2);
}
}
else
{
n.IcB.Vis(false);
n.IcBg.Vis(false);
n.Ic.Vis(false);
}
n.Out.Set(bX, 0, bW, h, bCol);
n.Bg.Set(bL, b, barW, barH, cfg.BackgroundColor);
var fCol = st == 3 ? cfg.InterruptedColor : st == 4 ? cfg.CompletedColor : pC != null ? (st == 2 ? pC.ChannelCastColor : pC.RecolorInSlidecastWindow && sl ? pC.SlidecastReadyColor : pC.UseJobColor ? JobPalette.JobColor(job) : pC.NormalCastColor) : intr ? Vector4.Lerp(tC!.InterruptibleCastColor, Vector4.One, ctx.Pulse * .22f) : st == 5 ? tC!.FriendlyCastColor : tC!.EnemyCastColor;
float fp = Math.Clamp(pr, 0, 1), fw = MathF.Round(barW * fp);
n.Fill.Set(bL, b, fw, barH, fCol, tx.GetBar(cfg.BarTexture));
bool ch = st == 2, act = st is 1 or 2 or 5;
if (pC is { ShowLatencyZone: true } && act && lat > 1 && tot > .05f)
{
float lw = MathF.Max(2, MathF.Round(barW * Math.Clamp(lat * .001f / tot, 0, Math.Clamp(pC.MaxLatencyZoneRatio, .05f, .8f))));
n.LatZ.Set(ch ? bL : bL + barW - lw, b, lw, barH, pC.LatencyZoneColor);
}
else n.LatZ.Vis(false);
if (pC is { ShowSlidecastMarker: true } && st == 1 && tot > pC.SlidecastWindowMs * .001f + .05f)
{
float tw = MathF.Max(1, MathF.Round(pC.SlidecastTickWidth * sc));
n.Tick.Set(MathF.Round(bL + barW * Math.Clamp(1 - pC.SlidecastWindowMs * .001f / tot, .02f, .98f) - tw * .5f), b, tw, barH, pC.SlidecastTickColor);
}
else n.Tick.Vis(false);
if (cfg.ShowSpark && act && fp is > .01f and < .996f)
{
float sw = MathF.Max(4, MathF.Round(cfg.SparkWidth * sc));
n.Spk.Set(MathF.Round(bL + fw - sw * .5f), b, sw, barH, cfg.SparkColor, tx.SparkTexture);
}
else n.Spk.Vis(false);
float pad = MathF.Round(cfg.TextPaddingX * sc);
uint nFs = (uint)Math.Clamp(MathF.Round(cfg.SpellNameFontSize * sc), 6, 64);
uint tFs = (uint)Math.Clamp(MathF.Round(cfg.CastTimeFontSize * sc), 6, 64);
bool shT = cfg.ShowCastTime && st != 3;
string ts = shT ? Fmt.CastTime(el, tot, fp, ch, cfg.TimeFormat, cfg.TimeDecimals) : "";
float tW = shT ? Fmt.EstimateTextWidth(ts, tFs, 8 * sc, 28 * sc, barW * .48f) : 0;
bool sameAuto = cfg.SpellNameAnchor == FrameAnchor.Auto && cfg.CastTimeAnchor == FrameAnchor.Auto;
if (cfg.ShowSpellName)
{
if (cfg.SpellNameAnchor == FrameAnchor.Auto)
{
float nh = MathF.Max(barH, nFs + 4);
n.Nm.Set(MathF.Round(bL + pad + cfg.SpellNameOffsetX * sc), MathF.Round(b + (barH - nh) * .5f + cfg.SpellNameOffsetY * sc), MathF.Max(24, barW - pad * 2 - (shT && sameAuto ? tW + 4 : 0)), nh, sp, Fmt.Ft(cfg.SpellNameFont), nFs, Fmt.Al(cfg.SpellNameAlign, AlignmentType.Left), cfg.SpellNameColor, cfg.SpellNameOutlineColor, true, cfg.SpellNameEffect);
}
else
{
float nEst = Fmt.EstimateTextWidth(sp, nFs, 8 * sc, 28 * sc, barW + 80 * sc);
TextLayout.Resolve(cfg.SpellNameAnchor, cfg.SpellNameAlign, bL, b, barW, barH, bX, 0, bW, h, pad, sc, nFs, nEst, true, cfg.SpellNameOffsetX, cfg.SpellNameOffsetY, out float nx, out float ny, out float nw, out float nh, out var nAl);
n.Nm.Set(nx, ny, nw, nh, sp, Fmt.Ft(cfg.SpellNameFont), nFs, nAl, cfg.SpellNameColor, cfg.SpellNameOutlineColor, true, cfg.SpellNameEffect);
}
}
else n.Nm.Vis(false);
if (shT)
{
if (cfg.CastTimeAnchor == FrameAnchor.Auto)
{
float th = MathF.Max(barH, tFs + 4);
n.Tm.Set(MathF.Round(bL + barW - tW - pad + cfg.CastTimeOffsetX * sc), MathF.Round(b + (barH - th) * .5f + cfg.CastTimeOffsetY * sc), tW, th, ts, Fmt.Ft(cfg.CastTimeFont), tFs, Fmt.Al(cfg.CastTimeAlign, AlignmentType.Right), cfg.CastTimeColor, cfg.CastTimeOutlineColor, false, cfg.CastTimeEffect);
}
else
{
TextLayout.Resolve(cfg.CastTimeAnchor, cfg.CastTimeAlign, bL, b, barW, barH, bX, 0, bW, h, pad, sc, tFs, tW, false, cfg.CastTimeOffsetX, cfg.CastTimeOffsetY, out float tx2, out float ty2, out float tw2, out float th2, out var tAl);
n.Tm.Set(tx2, ty2, tw2, th2, ts, Fmt.Ft(cfg.CastTimeFont), tFs, tAl, cfg.CastTimeColor, cfg.CastTimeOutlineColor, false, cfg.CastTimeEffect);
}
}
else n.Tm.Vis(false);
if (pC is { ShowLatencyText: true } && act && lat > 1)
{
uint lFs = (uint)Math.Clamp(MathF.Round(pC.LatencyFontSize * sc), 6, 48);
string ls = $"{Fmt.Int((int)MathF.Round(lat))}ms";
if (pC.LatencyTextAnchor == FrameAnchor.Auto)
{
float lw = MathF.Round(72 * sc), lh = lFs + 4;
n.Lat.Set(MathF.Round((ch ? bL + 1 : bL + barW - lw - 1) + pC.LatencyTextOffsetX * sc), MathF.Round(-lh + pC.LatencyTextOffsetY * sc), lw, lh, ls, Fmt.Ft(pC.LatencyTextFont), lFs, Fmt.Al(pC.LatencyTextAlign, ch ? AlignmentType.Left : AlignmentType.Right), pC.LatencyTextColor, pC.LatencyTextOutlineColor, false, pC.LatencyTextEffect);
}
else
{
float lEst = Fmt.EstimateTextWidth(ls, lFs, 6 * sc, 32 * sc, MathF.Max(72 * sc, barW));
TextLayout.Resolve(pC.LatencyTextAnchor, pC.LatencyTextAlign, bL, b, barW, barH, bX, 0, bW, h, pad, sc, lFs, lEst, false, pC.LatencyTextOffsetX, pC.LatencyTextOffsetY, out float lx, out float ly, out float lw, out float lh, out var lAl);
n.Lat.Set(lx, ly, lw, lh, ls, Fmt.Ft(pC.LatencyTextFont), lFs, lAl, pC.LatencyTextColor, pC.LatencyTextOutlineColor, false, pC.LatencyTextEffect);
}
}
else n.Lat.Vis(false);
}
}
internal unsafe struct CastState
{
public uint Key, Icon;
public bool Was;
public int St;
public float El, Raw, Tot, Fd;
public string Sp;
public void Reset()
{
Was = false;
St = 0;
Sp = "";
}
public bool StepActive(CastInfo* ci, ActionMetadataResolver res, in UiFrameContext ctx, float dt)
{
uint k = ((uint)ci->ActionType << 24) ^ ci->ActionId;
Raw = Math.Clamp(ci->CurrentCastTime, 0, ci->TotalCastTime);
if (!Was || k != Key || St != 1)
{
Was = true;
Key = k;
St = 1;
El = Raw;
Tot = ci->TotalCastTime;
Fd = 0;
var m = res.Act((ActionType)ci->ActionType, ci->ActionId);
Sp = m.Name;
Icon = m.Icon;
return true;
}
El += ctx.Cache!.CG.Paused(in ctx.Rep) ? 0 : ctx.Rep.In ? dt * ctx.Rep.Spd : dt;
El = Math.Clamp(MathF.Abs(Raw - El) > .06f ? Raw : El + (Raw - El) * Math.Clamp(dt * 12, 0, 1), 0, ci->TotalCastTime);
Tot = ci->TotalCastTime;
return false;
}
public bool StepFade(CastBarConfigBase cfg, float dt, out int st, out string sp, out float el, out float pr, out float al)
{
st = 0;
sp = "";
el = pr = 0;
al = 1;
if (St is not (3 or 4)) return false;
Fd += dt;
float h = St == 3 ? MathF.Max(0, cfg.InterruptedHoldSec) : 0;
float f = MathF.Max(.02f, St == 3 ? cfg.InterruptedFadeSec : cfg.CompletedFadeSec);
if (Fd >= h + f)
{
St = 0;
return false;
}
st = St;
el = St == 3 ? El : Tot;
pr = St == 3 && Tot > .001f ? Math.Clamp(El / Tot, 0, 1) : 1;
sp = St == 3 ? (string.IsNullOrWhiteSpace(cfg.InterruptedText) ? "已中断" : cfg.InterruptedText) : Sp;
al = Fd <= h ? 1 : Math.Clamp(1 - (Fd - h) / f, 0, 1);
return true;
}
}
internal sealed unsafe class PlayerCastBarModule( PlayerCastBarConfig c, UiTextureLibrary t, VanillaAddonHider h, ActionMetadataResolver r, IPluginLog l, Action s) : HudModuleBase<PlayerCastBarConfig>(c, t, h, r, l, s)
{
private CastNodes? _n;
private CastState _cs = new()
{
Sp = ""
};
private uint[] _ch = [];
private uint _chEp, _actCh;
private float _chT, _chR, _pc;
public override string Id => "player_castbar";
public override string DisplayName => "人物咏唱条";
public override string Category => "咏唱条";
protected override string AddonName => "_CastBar";
public override string[] PreviewModeLabels => ["关闭", "普通读条", "引导排空", "滑步窗口", "中断状态"];
public override int DefaultEditPreviewIndex => 3;
protected override bool WantHide => Cfg.Enabled && Cfg.HideVanillaCastBar;
protected override OverlayNode Make() => (_n = new(Cfg.OverlayLayer)).Root;
protected override void Tick(in UiFrameContext ctx)
{
Hider.SetHidden("_CastBar", ctx.En && WantHide && ctx.Li);
if (!ctx.Li || ctx.Tr)
{
_cs.Reset();
_actCh = 0;
VanillaHudAnchor.SetVis(Root, false);
return;
}
if (_n == null || !Cfg.Enabled || ctx.Hide)
{
VanillaHudAnchor.SetVis(Root, false);
return;
}
if (_chEp != ctx.Ep)
{
_chEp = ctx.Ep;
_ch = [.. Cfg.ChannelingStatusIds];
}
float dt = ctx.Dt, lat = Cfg.LatencyMode == LatencySourceMode.ManualFixed ? Fmt.Clamp(Cfg.ManualLatencyMs, 0, 1000, 60) : ctx.HLat ? ctx.Lat : Fmt.Clamp(Cfg.ManualLatencyMs, 0, 1000, 60);
bool vis = false, sl = false;
int st = 0;
string sp = "";
uint ic = 0;
float el = 0, tot = 0, pr = 0, al = 1, lO = 0;
if (PreviewModeIndex != 0)
{
_pc += dt;
vis = true;
lO = lat > 1 ? lat : 120;
if (PreviewModeIndex == 2)
{
st = 2;
tot = 8;
el = 8 - (_pc % 8);
sp = "武装戍卫";
ic = 2515;
pr = el / 8;
}
else if (PreviewModeIndex == 4)
{
float h = MathF.Max(.2f, Cfg.InterruptedHoldSec), f = MathF.Max(.2f, Cfg.InterruptedFadeSec);
float tk = _pc % (h + f + .5f);
st = 3;
ic = 453;
pr = 1;
lO = 0;
sp = string.IsNullOrWhiteSpace(Cfg.InterruptedText) ? "已中断" : Cfg.InterruptedText;
al = tk <= h ? 1 : Math.Clamp(1 - (tk - h) / f, 0, 1);
}
else
{
st = 1;
tot = 2;
sl = PreviewModeIndex == 3;
ic = 453;
sp = sl ? "滑步区预览" : "炽炎";
el = sl ? 2 - Math.Clamp(Cfg.SlidecastWindowMs * .001f, .1f, 1) * .6f : Math.Clamp(_pc % 2.35f, 0, 2);
pr = el / 2;
sl |= 2 - el <= Cfg.SlidecastWindowMs * .001f;
}
}
else if (ctx.Lp != null && ctx.Cache != null)
{
var ci = ctx.Lp->GetCastInfo();
if (ctx.Cache.CG.Active(ctx.LpE, ctx.Lp, ci, in ctx.Rep, dt) && ci != null)
{
_actCh = 0;
_cs.StepActive(ci, Res, in ctx, dt);
if (_cs.Sp.Length == 0) _cs.Sp = ActionMetadataResolver.VanillaCastName();
vis = true;
st = 1;
sp = _cs.Sp.Length > 0 ? _cs.Sp : "咏唱中...";
ic = _cs.Icon;
el = _cs.El;
tot = _cs.Tot;
pr = tot > .001f ? Math.Clamp(el / tot, 0, 1) : 0;
lO = lat;
sl = tot - el <= Cfg.SlidecastWindowMs * .001f;
}
else
{
if (_cs.Was)
{
_cs.Was = false;
var cba = CastBarNumberArray.Instance();
bool stale = ci != null && ci->IsCasting;
bool rsp = ci != null && (ci->ResponseActionId != 0 || ci->ResponseSpellId != 0 || ci->ResponseTargetCount > 0 || (ci->SourceSequence != 0 && ci->ResponseSourceSequence == ci->SourceSequence));
bool intr = !stale && Cfg.ShowInterruptedState && _cs.Tot > .25f && ((cba != null && cba->Interupted) || (!rsp && _cs.Tot - _cs.El > (ctx.Rep.In ? MathF.Max(Cfg.SlidecastWindowMs * .001f + .2f, .7f) : .15f)));
_cs.St = stale ? 0 : intr ? 3 : Cfg.CompletedFadeSec > .01f ? 4 : 0;
_cs.Fd = 0;
if (_cs.St == 4) _cs.El = _cs.Tot;
}
var sm = Cfg.EnableChannelingSupport && _cs.St != 3 && _ch.Length > 0 ? ctx.Lp->GetStatusManager() : null;
if (sm != null)
{
for (int i = 0; i < sm->Status.Length; i++)
{
uint sid = sm->Status[i].StatusId;
float rm = sm->Status[i].RemainingTime;
if (sid == 0 || !float.IsFinite(rm) || rm <= .01f || Array.IndexOf(_ch, sid) < 0) continue;
if (_actCh != sid || rm > _chT + .25f)
{
_actCh = sid;
_chT = MathF.Max(rm, 1);
_chR = rm;
var d = Res.St(sid);
_cs.Sp = d.Name.Length > 0 ? d.Name : $"引导 #{sid}";
_cs.Icon = d.Icon;
}
else _chR = Math.Clamp(MathF.Abs(rm - (_chR - dt)) > .06f ? rm : _chR - dt + (rm - _chR + dt) * Math.Clamp(dt * 12, 0, 1), 0, _chT);
_cs.St = st = 2;
vis = true;
sp = _cs.Sp;
ic = _cs.Icon;
el = _chR;
tot = _chT;
pr = el / tot;
lO = lat;
break;
}
if (!vis && _cs.St == 2)
{
_actCh = 0;
_cs.St = 0;
}
}
if (!vis && _cs.StepFade(Cfg, dt, out st, out sp, out el, out pr, out al))
{
vis = true;
ic = _cs.Icon;
tot = _cs.Tot;
}
}
}
if (!vis)
{
VanillaHudAnchor.SetVis(Root, false);
return;
}
CastRenderer.Draw(_n, Cfg, Tex, in ctx, st, sp, ic, el, tot, pr, al, sl, false, lO, ctx.Job);
}
public override void ResetDefaults()
{
PresetManager.Populate(Cfg, new PlayerCastBarConfig());
Cfg.HasNormalizedPosition = true;
_cs.Reset();
ConfigSanitizer.Bump();
Save();
}
public override void DrawSettings() => FElvUI.Ui.PlayerCastBarSettingsUi.Draw(Cfg, Res, Save);
}
internal sealed unsafe class TargetCastBarModule( TargetCastBarConfig c, UiTextureLibrary t, VanillaAddonHider h, ActionMetadataResolver r, IPluginLog l, Action s, Func<bool>? ext = null) : HudModuleBase<TargetCastBarConfig>(c, t, h, r, l, s)
{
private CastNodes? _n;
private CastState _cs = new()
{
Sp = ""
};
private uint _eid;
private bool _intr, _fr, _hidM;
private float _pc;
private string _tn = "";
public bool WantsHideVanillaHudCastBar => !Dis && Cfg.Enabled && Cfg.HideVanillaCastBar;
public override string Id => "target_cast_bar";
public override string DisplayName => "目标咏唱条";
public override string Category => "咏唱条";
protected override string AddonName => "_TargetInfoCastBar";
public override string[] PreviewModeLabels => ["关闭", "敌对读条", "可打断警示", "友方读条", "中断状态"];
public override int DefaultEditPreviewIndex => 2;
protected override bool WantHide => WantsHideVanillaHudCastBar || ext?.Invoke() == true;
protected override OverlayNode Make() => (_n = new(Cfg.OverlayLayer)).Root;
protected override void OnEnChg()
{
Hider.SetHidden(AddonName, WantHide);
VanillaHudAnchor.SyncMerged(WantHide, ref _hidM);
}
protected override void OnTrip()
{
base.OnTrip();
VanillaHudAnchor.SyncMerged(false, ref _hidM);
}
protected override void Tick(in UiFrameContext ctx)
{
bool hi = ctx.En && WantHide && ctx.Li;
Hider.SetHidden(AddonName, hi);
VanillaHudAnchor.SyncMerged(hi, ref _hidM);
if (!ctx.Li || ctx.Tr)
{
_eid = 0;
_cs.Reset();
_tn = "";
VanillaHudAnchor.SetVis(Root, false);
return;
}
if (_n == null || !Cfg.Enabled || ctx.Hide)
{
VanillaHudAnchor.SetVis(Root, false);
return;
}
float dt = ctx.Dt;
bool vis = false, intr = false;
int st = 0;
string sp = "", ct = "";
uint ic = 0;
float el = 0, tot = 0, pr = 0, al = 1;
if (PreviewModeIndex != 0)
{
_pc += dt;
tot = 3.2f;
el = _pc % tot;
pr = el / tot;
vis = true;
ic = 212103;
(st, sp, ct, intr) = PreviewModeIndex switch
{
2 => (1, "暗影震爆", "战士", true), 3 => (5, "救疗", "黑魔法师", false), 4 => (3, string.IsNullOrWhiteSpace(Cfg.InterruptedText) ? "已中断" : Cfg.InterruptedText, "", false), _ => (1, "死刑·碎裂斩", "骑士", false)
};
if (st == 3)
{
el = 1.4f;
pr = .44f;
}
}
else if (ctx.Tgt != null && ctx.Cache != null && !(Cfg.SkipSelfTarget && ctx.Tgt == (GameObject*)ctx.Lp) && ctx.Tgt->ObjectKind is ObjectKind.Pc or ObjectKind.BattleNpc && ctx.Tgt->IsCharacter())
{
uint eid = ctx.Tgt->EntityId;
if (eid != _eid)
{
_eid = eid;
_cs.Reset();
_tn = "";
}
var ch = (Character*)ctx.Tgt;
bool hos = ctx.Tgt->ObjectKind != ObjectKind.Pc && ch->BattleNpcSubKind is not BattleNpcSubKind.Buddy and not BattleNpcSubKind.Pet;
if (hos || Cfg.ShowFriendlyTargetCasts)
{
var ci = ch->GetCastInfo();
if (ctx.Cache.CG.Active(eid, ch, ci, in ctx.Rep, dt) && ci != null)
{
_intr = hos && ci->Interruptible;
_fr = !hos;
if (_cs.StepActive(ci, Res, in ctx, dt) || (Cfg.ShowCastTarget && _tn.Length == 0))
{
uint tid = (uint)ci->TargetId.ObjectId;
var to = Cfg.ShowCastTarget && tid != 0 && tid != eid ? FrameCache.ResE(tid) : null;
_tn = to != null ? ctx.Cache.Names.Span(tid, to->Name) : "";
}
vis = true;
st = _fr ? 5 : 1;
sp = _cs.Sp.Length > 0 ? _cs.Sp : "咏唱中";
ct = _tn;
ic = _cs.Icon;
el = _cs.El;
tot = _cs.Tot;
pr = tot > .001f ? Math.Clamp(el / tot, 0, 1) : 0;
intr = _intr;
}
else
{
if (_cs.Was && _cs.St == 1)
{
_cs.Was = false;
bool stale = ci != null && ci->IsCasting;
_cs.St = !stale && Cfg.ShowInterruptedState && !ch->IsDead() && ch->CharacterData.Health > 0 && _cs.Raw > .05f && _cs.Tot >= .4f && _cs.Tot - _cs.Raw > (ctx.Rep.In ? .65f : .35f) ? 3 : !stale && Cfg.CompletedFadeSec > .02f && _cs.Raw > .05f ? 4 : 0;
_cs.Fd = 0;
}
if (_cs.StepFade(Cfg, dt, out st, out sp, out el, out pr, out al))
{
vis = true;
ic = _cs.Icon;
tot = _cs.Tot;
}
}
}
}
else
{
_eid = 0;
_cs.Reset();
}
if (!vis)
{
VanillaHudAnchor.SetVis(Root, false);
return;
}
if (st is 1 or 5)
{
if (intr && Cfg.ShowInterruptibleTag && !string.IsNullOrEmpty(Cfg.InterruptibleTagText)) sp = $"{Cfg.InterruptibleTagText} {sp}";
if (Cfg.ShowCastTarget && ct.Length > 0) sp = $"{sp}{Cfg.CastTargetSeparator}{ct}";
}
CastRenderer.Draw(_n, Cfg, Tex, in ctx, st, sp, ic, el, tot, pr, al, false, intr, 0, 0);
}
public override void ResetDefaults()
{
PresetManager.Populate(Cfg, new TargetCastBarConfig());
Cfg.HasNormalizedPosition = true;
_cs.Reset();
ConfigSanitizer.Bump();
Save();
}
public override void DrawSettings() => FElvUI.Ui.TargetCastBarSettingsUi.Draw(Cfg, Save);
public override void Dispose()
{
VanillaHudAnchor.SyncMerged(false, ref _hidM);
base.Dispose();
}
}
internal sealed unsafe class UnitFrameModule( UnitFrameKind kind, UnitFrameConfig c, UiTextureLibrary t, VanillaAddonHider h, ActionMetadataResolver r, IPluginLog l, Action s, Action openSet, UnitFrameConfig? peer = null) : HudModuleBase<UnitFrameConfig>(c, t, h, r, l, s)
{
private SBg _out, _rDiv, _rBg, _totB;
private SBar _hp, _totBar;
private STex _rFill;
private SIcon _eIc;
private readonly SBg[] _ticks = new SBg[5];
private SText _nm, _hpT, _meta, _resT, _totN;
private SMiniCast? _cast;
private EntityInteract? _int;
private KtkMenu? _menu;
private string _hidAn = "";
private float _pc;
private bool _col, _cSync;
private StateSig _sig;
public override string Id => kind == UnitFrameKind.Target ? "target_frame" : kind == UnitFrameKind.TargetOfTarget ? "target_of_target_frame" : kind == UnitFrameKind.FocusTarget ? "focus_frame" : "player_frame";
public override string DisplayName => kind == UnitFrameKind.Target ? "目标血条" : kind == UnitFrameKind.TargetOfTarget ? "目标的目标" : kind == UnitFrameKind.FocusTarget ? "焦点目标" : "玩家血条";
public override string Category => "血条与框体";
public override string? PositionEditHint => kind == UnitFrameKind.TargetOfTarget && Cfg.AnchorToTargetFrame ? "跟随目标血条停靠（拖动微调相对偏移）" : null;
public override int DefaultEditPreviewIndex => kind == UnitFrameKind.Player ? 2 : 1;
public override string[] PreviewModeLabels => ["关闭", "普通状态", "护盾与残影", "低血量警示", "无敌 / 死而不僵"];
protected override string AddonName => kind == UnitFrameKind.TargetOfTarget ? "" : kind == UnitFrameKind.FocusTarget ? "_FocusTargetInfo" : kind == UnitFrameKind.Player ? "_ParameterWidget" : Cfg.TargetAnchorMode == TargetVanillaAnchorMode.SplitMainTarget ? "_TargetInfoMainTarget" : Cfg.TargetAnchorMode == TargetVanillaAnchorMode.CombinedTargetInfo ? "_TargetInfo" : VanillaHudAnchor.Loaded("_TargetInfoMainTarget") ? "_TargetInfoMainTarget" : "_TargetInfo";
protected override bool WantHide => kind != UnitFrameKind.TargetOfTarget && Cfg.Enabled && Cfg.HideVanillaHud;
public override void ApplyEditDragDelta(Vector2 d)
{
if (kind == UnitFrameKind.TargetOfTarget && Cfg.AnchorToTargetFrame && Root != null)
{
float ps = VanillaHudAnchor.Ps(Root);
float sc = Math.Clamp((Cfg.FollowVanillaHudScale ? VanillaHudAnchor.UiScale() / ps : 1) * Fmt.Clamp(Cfg.Scale, .4f, 3, 1), .4f, 3);
float inv = 1f / MathF.Max(.01f, ps * sc);
Cfg.TotOffsetX = Fmt.Clamp(Cfg.TotOffsetX + d.X * inv, -2000f, 2000f, 0f);
Cfg.TotOffsetY = Fmt.Clamp(Cfg.TotOffsetY + d.Y * inv, -2000f, 2000f, 0f);
ConfigSanitizer.Bump();
return;
}
base.ApplyEditDragDelta(d);
}
protected override void OnLayerChanged()
{
_cSync = false;
_sig = default;
}
protected override OverlayNode Make()
{
_sig = default;
_col = false;
_cSync = false;
_int?.Dispose();
_menu?.Dispose();
var rt = new HudOverlay(ToLay(Cfg.OverlayLayer));
rt.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
_out = new(rt);
_hp = new(rt);
for (int i = 0; i < 5; i++) _ticks[i] = new(rt);
_rDiv = new(rt);
_rBg = new(rt);
_rFill = new(rt);
_eIc = new(rt);
_nm = new(rt, FontType.Axis, 13, AlignmentType.Left, true);
_hpT = new(rt, FontType.MiedingerMed, 13, AlignmentType.Right);
_meta = new(rt, FontType.MiedingerMed, 11, AlignmentType.Right);
_resT = new(rt, FontType.MiedingerMed, 9, AlignmentType.Right);
if (kind == UnitFrameKind.Target)
{
_totB = new(rt);
_totBar = new(rt, false);
_totN = new(rt, FontType.Axis, 10, AlignmentType.Left, true);
}
_cast = kind is UnitFrameKind.FocusTarget or UnitFrameKind.TargetOfTarget ? new(rt) : null;
_menu = kind is UnitFrameKind.Player or UnitFrameKind.TargetOfTarget ? EntityInteract.SelfMenu(() => _int!.EntityId, openSet) : null;
_int = new(rt, _menu != null ? () => _menu.Open() : null);
VanillaHudAnchor.SetVis(rt, false);
return rt;
}
protected override void OnTrip()
{
base.OnTrip();
if (_hidAn.Length > 0) Hider.SetHidden(_hidAn, false);
}
protected override void Tick(in UiFrameContext ctx)
{
string an = AddonName;
if (_hidAn != an)
{
if (_hidAn.Length > 0) Hider.SetHidden(_hidAn, false);
_hidAn = an;
}
if (an.Length > 0) Hider.SetHidden(an, ctx.En && WantHide && ctx.Li);
if (Root == null || _int == null || !Cfg.Enabled || !ctx.Li || ctx.Hide)
{
if (_int != null)
{
_int.ClearMo();
_int.EntityId = 0;
_int.TotEid = 0;
_int.TotAct = false;
}
VanillaHudAnchor.SetVis(Root, false);
_sig = default;
return;
}
bool wc = !ctx.Edit && Cfg.EnableInteraction;
bool colChg = false;
if (wc != _col)
{
_col = wc;
colChg = true;
if (wc) Root.AddNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
else Root.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
}
_int.EnI = wc;
_int.EnM = Cfg.EnableNativeContextMenu;
_int.EnMo = Cfg.EnableMouseOverTarget;
bool pv = PreviewModeIndex != 0;
GameObject* o = null;
if (!pv)
{
if (kind == UnitFrameKind.TargetOfTarget)
{
if (ctx.Tgt != null && ctx.Tgt->IsCharacter())
{
o = FrameCache.ResO(((Character*)ctx.Tgt)->GetTargetId());
if (o != null && !FrameCache.IsLiveObject(o)) o = null;
if (o != null && Cfg.HideWhenTargetIsSelf && o == (GameObject*)ctx.Lp) o = null;
}
}
else o = kind == UnitFrameKind.Target ? ctx.Tgt : kind == UnitFrameKind.FocusTarget ? ctx.Foc : (GameObject*)ctx.Lp;
}
_int.Local = kind == UnitFrameKind.Player || (kind == UnitFrameKind.TargetOfTarget && !pv && o != null && o->EntityId != 0 && o->EntityId == ctx.LpE);
if (!pv && (o == null || (!ctx.Cb && !Cfg.ShowOutOfCombat)))
{
_int.ClearMo();
_int.EntityId = 0;
_int.TotEid = 0;
_int.TotAct = false;
VanillaHudAnchor.SetVis(Root, false);
_sig = default;
return;
}
string nm, invL = "", totN = "", cN = "";
byte job, lvl, totJ = 0;
bool isPc, hos, neu, dead, hD = false, hT = false, totH = false, hC = false, cIn = false;
uint hp, mHp, res = 0, mRes = 0, eIc = 0, eid = 0, totE = 0, cIc = 0;
float hpP, trP, shP, rP = 0, dist = 0, totP = 0, cP = 0, cR = 0;
int rK = 0, inv = 0;
if (pv)
{
_pc += ctx.Dt;
bool isTot = kind == UnitFrameKind.TargetOfTarget;
job = isTot ? (byte)19 : ctx.Job > 0 ? ctx.Job : (byte)25;
lvl = 100;
hos = kind is UnitFrameKind.Target or UnitFrameKind.FocusTarget;
isPc = !hos;
neu = dead = false;
nm = kind == UnitFrameKind.Target ? "领主·演示目标" : isTot ? "主坦克" : kind == UnitFrameKind.FocusTarget ? "焦点·演示首领" : "光之战士";
(hpP, trP, shP, inv, invL) = PreviewModeIndex switch
{
2 => (Math.Clamp(.68f + MathF.Sin(_pc * 1.4f) * .22f, .35f, 1), 0, .3f, 0, ""), 3 => (.18f, .29f, 0, 0, ""), 4 => (.08f, .22f, 0, _pc % 4 < 2 ? 1 : 2, _pc % 4 < 2 ? "神圣领域" : "死而不僵!"), _ => isTot ? (.88f, .88f, .12f, 0, "") : (hos ? .746f : 1, hos ? .746f : 1, hos ? 0 : .18f, 0, "")
};
if (PreviewModeIndex == 2) trP = Math.Clamp(hpP + .14f, 0, 1);
mHp = hos ? 65_000_000u : isTot ? 198_000u : 142_850u;
hp = (uint)MathF.Round(mHp * hpP);
if (Cfg.ShowResourceBar)
{
rK = 1;
res = 7800;
mRes = 10000;
rP = .78f;
}
hD = Cfg.ShowDistance;
dist = PreviewModeIndex == 3 ? 27.6f : 14.2f;
hT = Cfg.ShowTargetOfTarget;
totN = "主坦克";
totP = .88f;
totJ = 19;
hC = Cfg.ShowEmbeddedCastBar;
cN = "坦克死刑";
cP = (_pc * .35f) % 1;
cR = 3 * (1 - cP);
cIn = PreviewModeIndex == 3;
cIc = 212103u;
eIc = hos ? 61703u : 0;
}
else
{
eid = o->EntityId;
_int.EntityId = eid;
var ch = o->IsCharacter() ? (Character*)o : null;
hp = ch != null ? ch->CharacterData.Health : 1;
mHp = ch != null ? Math.Max(1, ch->CharacterData.MaxHealth) : 1;
job = ch != null ? ch->CharacterData.ClassJob : (byte)0;
lvl = ch != null ? ch->CharacterData.Level : (byte)0;
dead = ch != null && (ch->IsDead() || hp == 0);
isPc = o->ObjectKind == ObjectKind.Pc;
hos = !isPc && o->ObjectKind == ObjectKind.BattleNpc && ch != null && ch->BattleNpcSubKind is not BattleNpcSubKind.Buddy and not BattleNpcSubKind.Pet;
neu = !isPc && o->ObjectKind == ObjectKind.EventNpc;
nm = ctx.Cache != null ? ctx.Cache.Names.Span(eid, o->Name) : "";
if (nm.Length == 0) nm = DisplayName;
hpP = dead ? 0 : Math.Clamp((float)hp / mHp, 0, 1);
shP = dead || ch == null ? 0 : Math.Clamp(ch->CharacterData.ShieldValue / 100f, 0, 1);
trP = ctx.Cache != null ? ctx.Cache.Trails.Update(eid, hpP, Cfg.DamageTrailSpeed, ctx.Dt, ctx.Tick) : hpP;
if (Cfg.ShowResourceBar && ch != null)
{
if (kind == UnitFrameKind.Player && job is >= 16 and <= 18)
{
rK = 2;
res = ch->CharacterData.GatheringPoints;
mRes = ch->CharacterData.MaxGatheringPoints;
}
else if (kind == UnitFrameKind.Player && job is >= 8 and <= 15)
{
rK = 3;
res = ch->CharacterData.CraftingPoints;
mRes = ch->CharacterData.MaxCraftingPoints;
}
else if ((!Cfg.AutoCollapseNonMpJobs || !isPc || JobPalette.IsMp(job)) && ch->CharacterData.MaxMana > 0)
{
rK = 1;
res = ch->CharacterData.Mana;
mRes = ch->CharacterData.MaxMana;
}
if (rK != 0 && mRes > 0) rP = Math.Clamp((float)res / mRes, 0, 1);
else rK = 0;
}
var sm = Cfg.EnableInvulnHighlight && ch != null && !dead ? ch->GetStatusManager() : null;
if (sm != null) for (int i = 0; i < sm->Status.Length; i++)
{
(inv, invL) = sm->Status[i].StatusId switch
{
811 => (2, "死而不僵!"), 82 => (1, "神圣领域"), 409 => (1, "死斗"), 810 => (1, "行尸走肉"), 3255 => (1, "重生"), 1836 => (1, "超火流星"), _ => (0, "")
};
if (inv != 0) break;
}
if (Cfg.ShowDistance && ctx.Lp != null && o != (GameObject*)ctx.Lp)
{
float dx = o->Position.X - ctx.Lp->Position.X, dz = o->Position.Z - ctx.Lp->Position.Z;
if (float.IsFinite(dx) && float.IsFinite(dz))
{
dist = MathF.Max(0, MathF.Sqrt(dx * dx + dz * dz) - o->HitboxRadius - ctx.Lp->HitboxRadius);
hD = true;
}
}
var to = Cfg.ShowTargetOfTarget && ch != null && ctx.Cache != null ? FrameCache.ResO(ch->GetTargetId()) : null;
if (to != null)
{
totE = to->EntityId;
totN = ctx.Cache!.Names.Span(totE, to->Name);
hT = totN.Length > 0;
totP = 1;
if (to->IsCharacter())
{
var tc = (Character*)to;
totJ = tc->CharacterData.ClassJob;
totP = tc->IsDead() || tc->CharacterData.Health == 0 ? 0 : Math.Clamp((float)tc->CharacterData.Health / Math.Max(1, tc->CharacterData.MaxHealth), 0, 1);
totH = to->ObjectKind == ObjectKind.BattleNpc && tc->BattleNpcSubKind is not BattleNpcSubKind.Buddy and not BattleNpcSubKind.Pet;
}
}
var ci = Cfg.ShowEmbeddedCastBar && ch != null && ctx.Cache != null ? ch->GetCastInfo() : null;
if (ci != null && ctx.Cache!.CG.Active(eid, ch, ci, in ctx.Rep, ctx.Dt))
{
hC = true;
var m = Res.Act((ActionType)ci->ActionType, ci->ActionId);
cN = m.Name.Length > 0 ? m.Name : "咏唱中...";
cIc = m.Icon;
cP = Math.Clamp(ci->CurrentCastTime / ci->TotalCastTime, 0, 1);
cR = MathF.Max(0, ci->TotalCastTime - ci->CurrentCastTime);
cIn = ci->Interruptible;
}
if (hos && Cfg.ShowEnemyIcon)
{
eIc = o->NamePlateIconId;
if (eIc == 0)
{
var npN = NamePlateNumberArray.Instance();
if (npN != null)
{
int nc = Math.Clamp(npN->ActiveNamePlateCount, 0, npN->ObjectData.Length);
for (int i = 0; i < nc; i++)
{
if (npN->ObjectData[i].EntityId == eid && npN->ObjectData[i].NameIconId > 0)
{
eIc = (uint)npN->ObjectData[i].NameIconId;
break;
}
}
}
}
}
}
_int.TotEid = totE;
float sc = CalcSc(in ctx, out float ps, out float bw);
uint uFlags = (dead ? 1u : 0) | (hos ? 2u : 0) | (neu ? 4u : 0) | (isPc ? 8u : 0) | (hD ? 16u : 0) | (hT ? 32u : 0) | (totH ? 64u : 0) | (hC ? 128u : 0) | (cIn ? 256u : 0) | ((uint)inv << 9) | ((uint)rK << 12) | ((uint)PreviewModeIndex << 16);
ulong sa = StateSig.H(ctx.Ep, eid);
sa = StateSig.H(sa, hp);
sa = StateSig.H(sa, mHp);
sa = StateSig.H(sa, res);
sa = StateSig.H(sa, mRes);
sa = StateSig.H(sa, (int)MathF.Round(trP * 500));
sa = StateSig.H(sa, (int)MathF.Round(shP * 100));
sa = StateSig.H(sa, ((uint)job << 24) | ((uint)lvl << 16) | (uint)totJ);
sa = StateSig.H(sa, eIc);
sa = StateSig.H(sa, cIc);
sa = StateSig.H(sa, uFlags);
ulong sb = StateSig.H(14695981039346656037UL, nm);
sb = StateSig.H(sb, totN);
sb = StateSig.H(sb, cN);
sb = StateSig.H(sb, (int)MathF.Round(cP * 200));
sb = StateSig.H(sb, (int)MathF.Round(cR * 10));
sb = StateSig.H(sb, (int)MathF.Round(totP * 100));
sb = StateSig.H(sb, (int)MathF.Round(dist * 10));
sb = StateSig.H(sb, (int)ctx.VpW);
sb = StateSig.H(sb, (int)ctx.VpH);
sb = StateSig.H(sb, (int)(ctx.UiSc * 100));
sb = StateSig.H(sb, (int)(ps * 100));
var sig = new StateSig(sa, sb);
if (sig == _sig && !colChg && !_eIc.PendingCrop) return;
_sig = sig;
VanillaHudAnchor.SetVis(Root, true);
VanillaHudAnchor.SyncCol(Root, ref _cSync, colChg);
float w = MathF.Max(90, MathF.Round(Cfg.Width * sc)), h = MathF.Max(14, MathF.Round(Cfg.Height * sc));
if (kind == UnitFrameKind.TargetOfTarget && Cfg.AnchorToTargetFrame && peer != null)
{
float pSc = Math.Clamp((peer.FollowVanillaHudScale ? ctx.UiSc / ps : 1) * Fmt.Clamp(peer.Scale, .4f, 3, 1), .4f, 3);
float pW = MathF.Max(90, MathF.Round(peer.Width * pSc)), pH = MathF.Max(14, MathF.Round(peer.Height * pSc));
float pX = MathF.Round(peer.NormX * ctx.VpW / ps - pW * .5f), pY = MathF.Round(peer.NormY * ctx.VpH / ps - pH * .5f);
float tGap = MathF.Round(Cfg.TotGap * sc);
var (btx, bty) = Cfg.TotAnchor switch
{
SubBarAnchor.BottomLeft => (pX, pY + pH + tGap), SubBarAnchor.TopRight => (pX + pW - w, pY - h - tGap), SubBarAnchor.TopLeft => (pX, pY - h - tGap), SubBarAnchor.OutsideRight => (pX + pW + tGap, pY + (pH - h) * .5f), SubBarAnchor.OutsideLeft => (pX - w - tGap, pY + (pH - h) * .5f), _ => (pX + pW - w, pY + pH + tGap)
};
Root.Position = new(MathF.Round(btx + Cfg.TotOffsetX * sc), MathF.Round(bty + Cfg.TotOffsetY * sc));
}
else Root.Position = new(MathF.Round(Cfg.NormX * ctx.VpW / ps - w * .5f), MathF.Round(Cfg.NormY * ctx.VpH / ps - h * .5f));
Root.Size = new(w, h);
var bCol = inv == 2 && Cfg.EnableInvulnHighlight ? Cfg.WalkingDeadBorderColor : inv == 1 && Cfg.EnableInvulnHighlight ? Cfg.InvulnBorderColor : Cfg.EnableLowHpAlert && !dead && hpP * 100 <= Cfg.LowHpThresholdPct ? Cfg.LowHpBorderColor : Cfg.BorderColor;
_out.Set(0, 0, w, h, bCol);
bool hasR = Cfg.ShowResourceBar && rK != 0;
bool rSep = hasR && (Cfg.ResourceBarGap > .5f || Cfg.ResourceBarWidth > .5f || MathF.Abs(Cfg.ResourceBarOffsetX) > .1f || MathF.Abs(Cfg.ResourceBarOffsetY) > .1f);
float rH = hasR ? MathF.Max(2, MathF.Round(Fmt.Clamp(Cfg.ResourceBarHeight, 2, 24, 5) * sc)) : 0, rD = hasR && !rSep ? MathF.Max(1, bw) : 0;
float inW = MathF.Max(40, w - bw * 2), hpH = MathF.Max(8, h - bw * 2 - (rSep ? 0 : rH + rD));
float pad = MathF.Round(Cfg.TextPaddingX * sc);
var bTx = Tex.GetBar(Cfg.BarTexture);
var uCol = dead ? Cfg.DeadColor : hos ? Cfg.HostileColor : neu ? Cfg.NeutralColor : !isPc ? Cfg.FriendlyNpcColor : Cfg.UseJobColorForPlayers ? JobPalette.JobColor(job) : Cfg.CustomPlayerColor;
_hp.Set(bw, bw, inW, hpH, Cfg.BackgroundColor, hpP, !dead && Cfg.DarkModeHealth ? Cfg.DarkHealthFillColor : uCol, bTx, Cfg.ShowDamageTrail, trP, Cfg.DamageTrailColor, Cfg.ShowShieldBar && !dead, shP, Cfg.ShieldColor, Cfg.ShieldEdgeColor, MathF.Max(1, MathF.Round(sc)));
int tkC = Cfg.ShowThresholdTicks ? Math.Min(5, Cfg.ThresholdTickPercents.Count) : 0;
float tkW = MathF.Max(1, MathF.Round(MathF.Max(1f, Cfg.ThresholdTickWidth) * sc));
for (int i = 0; i < 5; i++) if (i < tkC) _ticks[i].Set(MathF.Round(bw + inW * Math.Clamp(Cfg.ThresholdTickPercents[i] * .01f, .02f, .98f) - tkW * .5f), bw, tkW, hpH, Cfg.ThresholdTickColor);
else _ticks[i].Vis(false);
if (hasR)
{
float rW = rSep && Cfg.ResourceBarWidth > .5f ? MathF.Max(20, MathF.Round(Cfg.ResourceBarWidth * sc)) : inW;
float rX = rSep ? MathF.Round(bw + (inW - rW) * .5f + Cfg.ResourceBarOffsetX * sc) : bw;
float rY = rSep ? MathF.Round(h + MathF.Round(Cfg.ResourceBarGap * sc) + bw + Cfg.ResourceBarOffsetY * sc) : bw + hpH + rD;
if (rSep) _rDiv.Set(rX - bw, rY - bw, rW + bw * 2, rH + bw * 2, bCol);
else _rDiv.Set(bw, bw + hpH, inW, rD, bCol);
_rBg.Set(rX, rY, rW, rH, Cfg.BackgroundColor);
_rFill.Set(rX, rY, MathF.Round(rW * rP), rH, rK == 2 ? Cfg.GpColor : rK == 3 ? Cfg.CpColor : Cfg.MpColor, bTx);
if (Cfg.ShowResourceText)
{
string rTxt = Cfg.ResourceTextFormat switch
{
ResourceTextFormat.Exact => $"{res:N0}", ResourceTextFormat.Percent => Fmt.Pct((int)MathF.Round(rP * 100)), ResourceTextFormat.CurrentAndMax => $"{Fmt.AbbrevUnit(res)} / {Fmt.AbbrevUnit(mRes)}", _ => Fmt.AbbrevUnit(res)
};
uint rFs = Fs(Cfg.ResourceTextFontSize, sc, 48);
float rEst = Fmt.EstimateTextWidth(rTxt, rFs, 6 * sc, 24 * sc, MathF.Max(rW, inW));
if (Cfg.ResourceTextAnchor == FrameAnchor.Auto) _resT.Set(MathF.Round(rX + rW - rEst - MathF.Round(2 * sc) + Cfg.ResourceTextOffsetX * sc), MathF.Round(rY + (rH - (rFs + 2)) * .5f + Cfg.ResourceTextOffsetY * sc), rEst, rFs + 2, rTxt, Fmt.Ft(Cfg.ResourceTextFont), rFs, Fmt.Al(Cfg.ResourceTextAlign, AlignmentType.Right), Cfg.ResourceTextColor, Cfg.ResourceTextOutlineColor, false, Cfg.ResourceTextEffect);
else
{
TextLayout.Resolve(Cfg.ResourceTextAnchor, Cfg.ResourceTextAlign, rX, rY, rW, rH, rSep ? rX - bw : rX, rSep ? rY - bw : rY, rSep ? rW + bw * 2 : rW, rSep ? rH + bw * 2 : rH, pad, sc, rFs, rEst, false, Cfg.ResourceTextOffsetX, Cfg.ResourceTextOffsetY, out float rtx, out float rty, out float rtw, out float rth, out var rtAl);
_resT.Set(rtx, rty, rtw, rth, rTxt, Fmt.Ft(Cfg.ResourceTextFont), rFs, rtAl, Cfg.ResourceTextColor, Cfg.ResourceTextOutlineColor, false, Cfg.ResourceTextEffect);
}
}
else _resT.Vis(false);
}
else
{
_rDiv.Vis(false);
_rBg.Vis(false);
_rFill.Vis(false);
_resT.Vis(false);
}
bool flt = Cfg.NamePosition == UnitNamePosition.FloatingTop;
uint nFs = Fs(Cfg.NameFontSize, sc, 64), hFs = Fs(Cfg.HpFontSize, sc, 64);
string mS = Cfg.ShowInvulnText && inv != 0 ? (hD ? $"{invL}  {Fmt.Tenth(dist)}y" : invL) : hD ? $"{Fmt.Tenth(dist)}y" : "";
float mW = 0;
if (mS.Length > 0)
{
uint mFs = Fs(Cfg.MetaFontSize, sc, 48);
mW = Fmt.EstimateTextWidth(mS, mFs, 8 * sc, 24 * sc, w * .65f);
var mCol = Cfg.ShowInvulnText && inv == 2 ? Cfg.WalkingDeadBorderColor : Cfg.ShowInvulnText && inv == 1 ? Cfg.InvulnBorderColor : dist > Cfg.DistanceAlertYalms ? Cfg.DistanceOutOfRangeColor : Cfg.DistanceNormalColor;
if (Cfg.MetaAnchor == FrameAnchor.Auto) _meta.Set(MathF.Round(w - mW - 1 + Cfg.MetaOffsetX * sc), MathF.Round(-(mFs + 4) - 1 + Cfg.MetaOffsetY * sc), mW, mFs + 4, mS, Fmt.Ft(Cfg.MetaFont), mFs, Fmt.Al(Cfg.MetaAlign, AlignmentType.Right), mCol, Cfg.MetaOutlineColor, false, Cfg.MetaEffect);
else
{
TextLayout.Resolve(Cfg.MetaAnchor, Cfg.MetaAlign, bw, bw, inW, hpH, 0, 0, w, h, pad, sc, mFs, mW, false, Cfg.MetaOffsetX, Cfg.MetaOffsetY, out float mx, out float my, out float mw, out float mh, out var mAl);
_meta.Set(mx, my, mw, mh, mS, Fmt.Ft(Cfg.MetaFont), mFs, mAl, mCol, Cfg.MetaOutlineColor, false, Cfg.MetaEffect);
}
}
else _meta.Vis(false);
string hpS = !Cfg.ShowHpText ? "" : dead ? "战斗不能" : FormatHp(hp, mHp, hpP, shP);
float hpBW = hpS.Length > 0 ? Fmt.EstimateTextWidth(hpS, hFs, 8 * sc, 30 * sc, flt ? inW - pad * 2 : inW * .6f) : 0;
if (Cfg.ShowName)
{
string nmTrim = Cfg.MaxNameChars > 0 && nm.Length > Cfg.MaxNameChars ? nm[..Cfg.MaxNameChars] : nm;
string dn = !Cfg.ShowLevelAndJob || lvl == 0 ? nmTrim : isPc && JobPalette.Abbr(job) is { Length: > 0 } ab ? $"{nmTrim} [{ab}]" : $"Lv.{lvl} {nmTrim}";
var nc = !Cfg.DarkModeHealth || dead ? Cfg.NameColor : isPc && job > 0 ? JobPalette.RdColor(job) : JobPalette.Lift(uCol, .22f);
float nx, ny, nw, nh;
AlignmentType nAl;
if (Cfg.NameAnchor == FrameAnchor.Auto)
{
nh = flt ? nFs + 4 : MathF.Max(hpH, nFs + 4);
nx = MathF.Round((flt ? 1 : bw + pad) + Cfg.NameOffsetX * sc);
ny = MathF.Round((flt ? -nh - 1 : bw + (hpH - nh) * .5f) + Cfg.NameOffsetY * sc);
nw = MathF.Max(28, flt ? w - (Cfg.MetaAnchor == FrameAnchor.Auto ? mW : 0) - 2 : inW - pad * 2 - (Cfg.HpAnchor == FrameAnchor.Auto ? hpBW + 4 : 0));
nAl = Fmt.Al(Cfg.NameAlign, AlignmentType.Left);
}
else
{
float nEst = Fmt.EstimateTextWidth(dn, nFs, 8 * sc, 28 * sc, inW + 80 * sc);
TextLayout.Resolve(Cfg.NameAnchor, Cfg.NameAlign, bw, bw, inW, hpH, 0, 0, w, h, pad, sc, nFs, nEst, true, Cfg.NameOffsetX, Cfg.NameOffsetY, out nx, out ny, out nw, out nh, out nAl);
}
if (Cfg.ShowEnemyIcon && hos && eIc > 0)
{
float iz = Cfg.EnemyIconSize > .5f ? MathF.Max(8, MathF.Round(Cfg.EnemyIconSize * sc)) : MathF.Max(12, MathF.Round(nFs * 1.32f));
float iGap = MathF.Round(MathF.Max(0, Cfg.EnemyIconGap) * sc);
_eIc.Set(MathF.Round(nx + Cfg.EnemyIconOffsetX * sc), MathF.Round(ny + (nh - iz) * .5f + Cfg.EnemyIconOffsetY * sc), iz, iz, eIc);
if (nAl == AlignmentType.Left)
{
nx += iz + iGap;
nw = MathF.Max(24, nw - iz - iGap);
}
}
else _eIc.Vis(false);
_nm.Set(nx, ny, nw, nh, dn, Fmt.Ft(Cfg.NameFont), nFs, nAl, nc, Cfg.NameOutlineColor, true, Cfg.NameEffect);
}
else
{
_eIc.Vis(false);
_nm.Vis(false);
}
if (hpS.Length > 0)
{
if (Cfg.HpAnchor == FrameAnchor.Auto) _hpT.Set(MathF.Round(bw + inW - hpBW - pad + Cfg.HpOffsetX * sc), MathF.Round(bw + (hpH - MathF.Max(hpH, hFs + 4)) * .5f + Cfg.HpOffsetY * sc), hpBW, MathF.Max(hpH, hFs + 4), hpS, Fmt.Ft(Cfg.HpFont), hFs, Fmt.Al(Cfg.HpAlign, AlignmentType.Right), Cfg.HpColor, Cfg.HpOutlineColor, false, Cfg.HpEffect);
else
{
TextLayout.Resolve(Cfg.HpAnchor, Cfg.HpAlign, bw, bw, inW, hpH, 0, 0, w, h, pad, sc, hFs, hpBW, false, Cfg.HpOffsetX, Cfg.HpOffsetY, out float hx, out float hy, out float hw, out float hh, out var hAl);
_hpT.Set(hx, hy, hw, hh, hpS, Fmt.Ft(Cfg.HpFont), hFs, hAl, Cfg.HpColor, Cfg.HpOutlineColor, false, Cfg.HpEffect);
}
}
else _hpT.Vis(false);
if (kind == UnitFrameKind.Target)
{
if (Cfg.ShowTargetOfTarget && hT)
{
float tw = MathF.Max(56, MathF.Round(Cfg.TotWidth * sc)), th = MathF.Max(10, MathF.Round(Cfg.TotHeight * sc));
float tGap = MathF.Round(Cfg.TotGap * sc);
var (btx, bty) = Cfg.TotAnchor switch
{
SubBarAnchor.BottomLeft => (0f, h + tGap), SubBarAnchor.TopRight => (w - tw, -th - tGap), SubBarAnchor.TopLeft => (0f, -th - tGap), SubBarAnchor.OutsideRight => (w + tGap, (h - th) * .5f), SubBarAnchor.OutsideLeft => (-tw - tGap, (h - th) * .5f), _ => (w - tw, h + tGap)
};
float tx = MathF.Round(btx + Cfg.TotOffsetX * sc), ty = MathF.Round(bty + Cfg.TotOffsetY * sc);
_int.TotAct = true;
_int.TotPos = new(tx, ty);
_int.TotSz = new(tw, th);
_totB.Set(tx, ty, tw, th, Cfg.BorderColor);
_totBar.Set(tx + bw, ty + bw, tw - bw * 2, th - bw * 2, Cfg.BackgroundColor, totP, totH ? Cfg.HostileColor : JobPalette.JobColor(totJ), bTx, false, 0, default);
uint tFs = Fs(Cfg.TotFontSize, sc, 40);
float tth = MathF.Max(th - bw * 2, tFs + 2);
string totDisp = Cfg.TotShowHpPercent ? $"{totN} ({Fmt.Pct((int)MathF.Round(totP * 100))})" : totN;
_totN.Set(MathF.Round(tx + bw + MathF.Round(3 * sc) + Cfg.TotTextOffsetX * sc), MathF.Round(ty + bw + (th - bw * 2 - tth) * .5f + Cfg.TotTextOffsetY * sc), MathF.Max(16, tw - bw * 2 - 6 * sc), tth, totDisp, Fmt.Ft(Cfg.TotFont), tFs, Fmt.Al(Cfg.TotTextAlign, AlignmentType.Left), Cfg.TotTextColor, Cfg.TotTextOutlineColor, true, Cfg.TotTextEffect);
}
else
{
_int.TotAct = false;
_totB.Vis(false);
_totBar.Hide();
_totN.Vis(false);
}
}
if (_cast is { } mc)
{
if (Cfg.ShowEmbeddedCastBar && hC)
{
float cw = Cfg.EmbeddedCastBarWidth > .5f ? MathF.Max(40, MathF.Round(Cfg.EmbeddedCastBarWidth * sc)) : inW;
float ch = MathF.Max(6, MathF.Round(Cfg.EmbeddedCastBarHeight * sc));
float cGap = MathF.Round(Cfg.EmbeddedCastBarGap * sc);
float cx = MathF.Round(bw + (inW - cw) * .5f + Cfg.EmbeddedCastBarOffsetX * sc);
float cy = MathF.Round(h + cGap + bw + Cfg.EmbeddedCastBarOffsetY * sc);
var mcSt = Cfg.ToEmbeddedCastStyle();
mc.Set(cx, cy, cw, ch, bw, true, Cfg.BorderColor, Cfg.BackgroundColor, cIn ? Cfg.EmbeddedCastInterruptibleColor : Cfg.EmbeddedCastBarColor, bTx, cP, Cfg.EmbeddedCastShowIcon ? cIc : 0, cN, Cfg.EmbeddedCastShowTime ? Fmt.Tenth(cR) : "", Fs(Cfg.EmbeddedCastFontSize, sc, 40), sc, true, in mcSt);
}
else mc.Hide();
}
}
private string FormatHp(uint hp, uint m, float p, float sh)
{
string pS = Cfg.PercentDecimals == 1 ? Fmt.PctOne(p) : (p * 100).ToString(Cfg.PercentDecimals == 2 ? "0.00" : "0") + "%";
string sf = Cfg.ShowShieldPercentInHpText && sh >= .01f ? $" (+{Fmt.Pct((int)MathF.Round(sh * 100))})" : "";
return Cfg.HpTextFormat switch
{
UnitHpTextFormat.AbbreviatedAndPercent => $"{Fmt.AbbrevUnit(hp)}{sf} | {pS}", UnitHpTextFormat.PercentOnly => $"{pS}{sf}", UnitHpTextFormat.CurrentAndMax => $"{hp:N0} / {m:N0}{sf}", UnitHpTextFormat.CurrentOnly => $"{hp:N0}{sf}", _ => $"{hp:N0}{sf} | {pS}"
};
}
public override void ResetDefaults()
{
PresetManager.Populate(Cfg, UnitFrameConfig.CreateDefaultForKind(kind));
Cfg.HasNormalizedPosition = true;
ConfigSanitizer.Bump();
Save();
}
public override void DrawSettings() => FElvUI.Ui.UnitFrameSettingsUi.Draw(kind, Cfg, peer, Save);
public override void Dispose()
{
_int?.Dispose();
_menu?.Dispose();
if (_hidAn.Length > 0) Hider.SetHidden(_hidAn, false);
base.Dispose();
}
}
