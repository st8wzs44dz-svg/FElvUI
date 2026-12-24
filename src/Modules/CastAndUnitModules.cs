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
public void ApplyEditDragDelta(Vector2 d)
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
float g = MathF.Max(2, MathF.Round(2 * sc));
n.Glow.Set(-g, -g, w + g * 2, h + g * 2, new(bCol.X, bCol.Y, bCol.Z, .55f + .3f * ctx.Pulse));
}
else n.Glow.Vis(false);
if (wI)
{
bool lf = cfg.IconPosition == CastIconPosition.Left;
if (gp <= 0)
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
float iz = MathF.Max(10, cfg.IconSize > .5f ? MathF.Round(cfg.IconSize * sc) : barH), bs = iz + b * 2;
float ix = lf ? 0 : w - bs, iy = MathF.Round((h - bs) * .5f);
n.IcB.Set(ix, iy, bs, bs, bCol);
n.IcBg.Set(ix + b, iy + b, iz, iz, cfg.BackgroundColor);
n.Ic.Set(ix + b, iy + b, iz, iz, ic, cfg.IconCrop);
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
float pad = MathF.Round(6 * sc);
uint nFs = (uint)Math.Clamp(MathF.Round(cfg.SpellNameFontSize * sc), 6, 64);
uint tFs = (uint)Math.Clamp(MathF.Round(cfg.CastTimeFontSize * sc), 6, 64);
bool shT = cfg.ShowCastTime && st != 3;
string ts = shT ? Fmt.CastTime(el, tot, fp, ch, cfg.TimeFormat, cfg.TimeDecimals) : "";
float tW = shT ? Fmt.EstimateTextWidth(ts, tFs, 8 * sc, 28 * sc, barW * .48f) : 0;
if (cfg.ShowSpellName)
{
float nh = MathF.Max(barH, nFs + 4);
n.Nm.Set(MathF.Round(bL + pad + cfg.SpellNameOffsetX * sc), MathF.Round(b + (barH - nh) * .5f + cfg.SpellNameOffsetY * sc), MathF.Max(24, barW - pad * 2 - (shT ? tW + 4 : 0)), nh, sp, Fmt.Ft(cfg.SpellNameFont), nFs, AlignmentType.Left, cfg.SpellNameColor, cfg.SpellNameOutlineColor, true);
}
else n.Nm.Vis(false);
if (shT)
{
float th = MathF.Max(barH, tFs + 4);
n.Tm.Set(MathF.Round(bL + barW - tW - pad + cfg.CastTimeOffsetX * sc), MathF.Round(b + (barH - th) * .5f + cfg.CastTimeOffsetY * sc), tW, th, ts, Fmt.Ft(cfg.CastTimeFont), tFs, AlignmentType.Right, cfg.CastTimeColor, cfg.CastTimeOutlineColor);
}
else n.Tm.Vis(false);
if (pC is { ShowLatencyText: true } && act && lat > 1)
{
uint lFs = (uint)Math.Clamp(MathF.Round(pC.LatencyFontSize * sc), 6, 48);
float lw = MathF.Round(72 * sc), lh = lFs + 4;
n.Lat.Set(ch ? MathF.Round(bL + 1) : MathF.Round(bL + barW - lw - 1), MathF.Round(-lh), lw, lh, $"{Fmt.Int((int)MathF.Round(lat))}ms", FontType.MiedingerMed, lFs, ch ? AlignmentType.Left : AlignmentType.Right, pC.LatencyTextColor, new(0, 0, 0, .95f));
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
if (intr && Cfg.ShowInterruptibleTag) sp = $"[可打断] {sp}";
if (Cfg.ShowCastTarget && ct.Length > 0) sp = $"{sp} → {ct}";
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
public override string Id => kind == UnitFrameKind.Target ? "target_frame" : kind == UnitFrameKind.FocusTarget ? "focus_frame" : "player_frame";
public override string DisplayName => kind == UnitFrameKind.Target ? "目标血条" : kind == UnitFrameKind.FocusTarget ? "焦点目标" : "玩家血条";
public override string Category => "血条与框体";
public override int DefaultEditPreviewIndex => kind == UnitFrameKind.Player ? 2 : 1;
public override string[] PreviewModeLabels => ["关闭", "普通状态", "护盾与残影", "低血量警示", "无敌 / 死而不僵"];
protected override string AddonName => kind == UnitFrameKind.FocusTarget ? "_FocusTargetInfo" : kind == UnitFrameKind.Player ? "_ParameterWidget" : Cfg.TargetAnchorMode == TargetVanillaAnchorMode.SplitMainTarget ? "_TargetInfoMainTarget" : Cfg.TargetAnchorMode == TargetVanillaAnchorMode.CombinedTargetInfo ? "_TargetInfo" : VanillaHudAnchor.Loaded("_TargetInfoMainTarget") ? "_TargetInfoMainTarget" : "_TargetInfo";
protected override bool WantHide => Cfg.Enabled && Cfg.HideVanillaHud;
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
_cast = kind == UnitFrameKind.FocusTarget ? new(rt) : null;
_menu = kind == UnitFrameKind.Player ? EntityInteract.SelfMenu(() => _int!.EntityId, openSet) : null;
_int = new(rt, kind == UnitFrameKind.Player ? () => _menu?.Open() : null);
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
Hider.SetHidden(an, ctx.En && WantHide && ctx.Li);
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
_int.Local = kind == UnitFrameKind.Player;
bool pv = PreviewModeIndex != 0;
GameObject* o = pv ? null : kind == UnitFrameKind.Target ? ctx.Tgt : kind == UnitFrameKind.FocusTarget ? ctx.Foc : (GameObject*)ctx.Lp;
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
uint hp, mHp, res = 0, mRes = 0, eIc = 0, eid = 0, totE = 0;
float hpP, trP, shP, rP = 0, dist = 0, totP = 0, cP = 0, cR = 0;
int rK = 0, inv = 0;
if (pv)
{
_pc += ctx.Dt;
job = ctx.Job > 0 ? ctx.Job : (byte)25;
lvl = 100;
hos = kind != UnitFrameKind.Player;
isPc = !hos;
neu = dead = false;
nm = kind == UnitFrameKind.Target ? "领主·演示目标" : kind == UnitFrameKind.FocusTarget ? "焦点·演示首领" : "光之战士";
(hpP, trP, shP, inv, invL) = PreviewModeIndex switch
{
2 => (Math.Clamp(.68f + MathF.Sin(_pc * 1.4f) * .22f, .35f, 1), 0, .3f, 0, ""), 3 => (.18f, .29f, 0, 0, ""), 4 => (.08f, .22f, 0, _pc % 4 < 2 ? 1 : 2, _pc % 4 < 2 ? "神圣领域" : "死而不僵!"), _ => (hos ? .746f : 1, hos ? .746f : 1, hos ? 0 : .18f, 0, "")
};
if (PreviewModeIndex == 2) trP = Math.Clamp(hpP + .14f, 0, 1);
mHp = hos ? 65_000_000u : 142_850u;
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
Root.Position = new(MathF.Round(Cfg.NormX * ctx.VpW / ps - w * .5f), MathF.Round(Cfg.NormY * ctx.VpH / ps - h * .5f));
Root.Size = new(w, h);
var bCol = inv == 2 && Cfg.EnableInvulnHighlight ? Cfg.WalkingDeadBorderColor : inv == 1 && Cfg.EnableInvulnHighlight ? Cfg.InvulnBorderColor : Cfg.EnableLowHpAlert && !dead && hpP * 100 <= Cfg.LowHpThresholdPct ? Cfg.LowHpBorderColor : Cfg.BorderColor;
_out.Set(0, 0, w, h, bCol);
bool hasR = Cfg.ShowResourceBar && rK != 0;
float rH = hasR ? MathF.Max(2, MathF.Round(Fmt.Clamp(Cfg.ResourceBarHeight, 2, 18, 5) * sc)) : 0, rD = hasR ? MathF.Max(1, bw) : 0;
float inW = MathF.Max(40, w - bw * 2), hpH = MathF.Max(8, h - bw * 2 - rH - rD);
var bTx = Tex.GetBar(Cfg.BarTexture);
var uCol = dead ? Cfg.DeadColor : hos ? Cfg.HostileColor : neu ? Cfg.NeutralColor : !isPc ? Cfg.FriendlyNpcColor : Cfg.UseJobColorForPlayers ? JobPalette.JobColor(job) : Cfg.CustomPlayerColor;
_hp.Set(bw, bw, inW, hpH, Cfg.BackgroundColor, hpP, !dead && Cfg.DarkModeHealth ? Cfg.DarkHealthFillColor : uCol, bTx, Cfg.ShowDamageTrail, trP, Cfg.DamageTrailColor, Cfg.ShowShieldBar && !dead, shP, Cfg.ShieldColor, Cfg.ShieldEdgeColor, MathF.Max(1, MathF.Round(sc)));
int tkC = Cfg.ShowThresholdTicks ? Math.Min(5, Cfg.ThresholdTickPercents.Count) : 0;
for (int i = 0; i < 5; i++) if (i < tkC)
{
float tw = MathF.Max(1, MathF.Round(sc));
_ticks[i].Set(MathF.Round(bw + inW * Math.Clamp(Cfg.ThresholdTickPercents[i] * .01f, .02f, .98f) - tw * .5f), bw, tw, hpH, Cfg.ThresholdTickColor);
}
else _ticks[i].Vis(false);
if (hasR)
{
float dy = bw + hpH, ry = dy + rD;
_rDiv.Set(bw, dy, inW, rD, bCol);
_rBg.Set(bw, ry, inW, rH, Cfg.BackgroundColor);
_rFill.Set(bw, ry, MathF.Round(inW * rP), rH, rK == 2 ? Cfg.GpColor : rK == 3 ? Cfg.CpColor : Cfg.MpColor, bTx);
if (Cfg.ShowResourceText && rH >= 9) _resT.Set(bw + inW - MathF.Round(74 * sc), ry - 1, MathF.Round(70 * sc), rH + 2, Fmt.AbbrevUnit(res), FontType.MiedingerMed, (uint)Math.Clamp(rH - 1, 7, 16), AlignmentType.Right, Vector4.One, new(0, 0, 0, .95f));
else _resT.Vis(false);
}
else
{
_rDiv.Vis(false);
_rBg.Vis(false);
_rFill.Vis(false);
_resT.Vis(false);
}
float pad = MathF.Round(6 * sc);
bool flt = Cfg.NamePosition == UnitNamePosition.FloatingTop;
uint nFs = Fs(Cfg.NameFontSize, sc, 64), hFs = Fs(Cfg.HpFontSize, sc, 64);
string mS = inv != 0 ? (hD ? $"{invL}  {Fmt.Tenth(dist)}y" : invL) : hD ? $"{Fmt.Tenth(dist)}y" : "";
float mW = 0;
if (mS.Length > 0)
{
uint mFs = Fs(11, sc, 40);
mW = Fmt.EstimateTextWidth(mS, mFs, 8 * sc, 24 * sc, w * .48f);
_meta.Set(MathF.Round(w - mW - 1), MathF.Round(-(mFs + 4) - 1), mW, mFs + 4, mS, FontType.MiedingerMed, mFs, AlignmentType.Right, inv == 2 ? Cfg.WalkingDeadBorderColor : inv == 1 ? Cfg.InvulnBorderColor : dist > Cfg.DistanceAlertYalms ? Cfg.DistanceOutOfRangeColor : Cfg.DistanceNormalColor, new(0, 0, 0, .95f));
}
else _meta.Vis(false);
string hpS = !Cfg.ShowHpText ? "" : dead ? "战斗不能" : FormatHp(hp, mHp, hpP, shP);
float hpBW = hpS.Length > 0 ? Fmt.EstimateTextWidth(hpS, hFs, 8 * sc, 30 * sc, flt ? inW - pad * 2 : inW * .6f) : 0;
if (Cfg.ShowName)
{
string dn = !Cfg.ShowLevelAndJob || lvl == 0 ? nm : isPc && JobPalette.Abbr(job) is
{
Length: > 0
}
ab ? $"{nm} [{ab}]" : $"Lv.{lvl} {nm}";
var nc = !Cfg.DarkModeHealth || dead ? Cfg.NameColor : isPc && job > 0 ? JobPalette.RdColor(job) : JobPalette.Lift(uCol, .22f);
float nh = flt ? nFs + 4 : MathF.Max(hpH, nFs + 4), nx = flt ? 1 : bw + pad, ny = flt ? MathF.Round(-nh - 1) : MathF.Round(bw + (hpH - nh) * .5f);
float nw = MathF.Max(28, flt ? w - mW - 2 : inW - pad * 2 - hpBW - 4);
if (Cfg.ShowEnemyIcon && hos && eIc > 0)
{
float iz = MathF.Max(12, MathF.Round(nFs * 1.32f));
_eIc.Set(nx, MathF.Round(ny + (nh - iz) * .5f), iz, iz, eIc);
nx += iz + MathF.Round(2 * sc);
nw = MathF.Max(24, nw - iz - 2 * sc);
}
else _eIc.Vis(false);
_nm.Set(nx, ny, nw, nh, dn, Fmt.Ft(Cfg.NameFont), nFs, AlignmentType.Left, nc, Cfg.NameOutlineColor, true);
}
else
{
_eIc.Vis(false);
_nm.Vis(false);
}
if (hpS.Length > 0) _hpT.Set(MathF.Round(bw + inW - hpBW - pad), MathF.Round(bw + (hpH - MathF.Max(hpH, hFs + 4)) * .5f), hpBW, MathF.Max(hpH, hFs + 4), hpS, Fmt.Ft(Cfg.HpFont), hFs, AlignmentType.Right, Cfg.HpColor, Cfg.HpOutlineColor);
else _hpT.Vis(false);
if (kind == UnitFrameKind.Target)
{
if (Cfg.ShowTargetOfTarget && hT)
{
float tw = MathF.Max(56, MathF.Round(Cfg.TotWidth * sc)), th = MathF.Max(10, MathF.Round(Cfg.TotHeight * sc));
float tx = MathF.Round(w - tw), ty = MathF.Round(h + MathF.Max(2, bw + 1));
_int.TotAct = true;
_int.TotPos = new(tx, ty);
_int.TotSz = new(tw, th);
_totB.Set(tx, ty, tw, th, Cfg.BorderColor);
_totBar.Set(tx + bw, ty + bw, tw - bw * 2, th - bw * 2, Cfg.BackgroundColor, totP, totH ? Cfg.HostileColor : JobPalette.JobColor(totJ), bTx, false, 0, default);
uint tFs = Fs(10, sc, 40);
_totN.Set(tx + bw + MathF.Round(3 * sc), ty + bw, MathF.Max(16, tw - bw * 2 - 6 * sc), MathF.Max(th - bw * 2, tFs + 2), totN, FontType.Axis, tFs, AlignmentType.Left, Vector4.One, new(0, 0, 0, .95f), true);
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
if (Cfg.ShowEmbeddedCastBar && hC) mc.Set(bw, MathF.Round(h + MathF.Max(1, bw)) + bw, inW, MathF.Max(6, MathF.Round(Cfg.EmbeddedCastBarHeight * sc)), bw, true, Cfg.BorderColor, Cfg.BackgroundColor, cIn ? Cfg.EmbeddedCastInterruptibleColor : Cfg.EmbeddedCastBarColor, bTx, cP, 0, $"{cN}  {Fmt.Tenth(cR)}", "", Fs(10, sc, 40), sc);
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
