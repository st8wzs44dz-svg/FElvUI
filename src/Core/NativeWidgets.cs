using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Extensions;
using KamiToolKit.Nodes;
using KamiToolKit.Overlay.UiOverlay;
using KamiToolKit.Premade.Node;
using KamiToolKit.Premade.Node.Simple;
using KtkMenu = KamiToolKit.ContextMenu.ContextMenu;
namespace FElvUI.Core;
internal sealed class HudOverlay(OverlayLayer l) : OverlayNode
{
public OverlayLayer Layer { get; set; } = l;
public override OverlayLayer OverlayLayer => Layer;
public override bool HideWithNativeUi => true;
protected override void OnUpdate() {}
}
internal readonly record struct StateSig(ulong A, ulong B)
{
public static ulong H(ulong a, ulong v) => (a ^ v) * 1099511628211UL;
public static ulong H(ulong a, int v) => H(a, (ulong)(uint)v);
public static ulong H(ulong a, uint v) => H(a, (ulong)v);
public static ulong H(ulong a, string? s) => H(a, s != null ? (ulong)StringComparer.Ordinal.GetHashCode(s) : 0UL);
}
internal static class NodeSync
{
public static void Rect(NodeBase n, ref float ox, ref float oy, ref float ow, ref float oh, float x, float y, float w, float h)
{
if (ox != x || oy != y)
{
ox = x;
oy = y;
n.Position = new(x, y);
}
if (ow != w || oh != h)
{
ow = w;
oh = h;
n.Size = new(w, h);
}
}
public static void AddNoCol(NodeBase n, NodeBase p, bool ct = true)
{
if (ct) n.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
n.AttachNode(p, NodePosition.AsLastChild);
}
}
internal unsafe struct SBg
{
public BackgroundImageNode N;
private float _x, _y, _w, _h;
private Vector4 _c;
private bool _v;
public SBg(NodeBase p, Vector4 c = default, bool v = false)
{
N = new()
{
Color = c, IsVisible = v
};
NodeSync.AddNoCol(N, p);
_c = c;
_v = v;
}
public void Vis(bool v)
{
if (_v != v)
{
_v = v;
N.IsVisible = v;
}
}
public void Set(float x, float y, float w, float h, Vector4 c)
{
Vis(true);
NodeSync.Rect(N, ref _x, ref _y, ref _w, ref _h, x, y, w, h);
if (_c != c)
{
_c = c;
N.Color = c;
}
}
}
internal unsafe struct STex
{
public TextureImageNode N;
private float _x, _y, _w, _h;
private Vector4 _c;
private bool _v;
private Texture* _t;
public STex(NodeBase p)
{
N = new()
{
FitTexture = true, WrapMode = WrapMode.Stretch, IsVisible = false
};
NodeSync.AddNoCol(N, p);
}
public void Vis(bool v)
{
if (_v != v)
{
_v = v;
N.IsVisible = v;
}
}
public void Set(float x, float y, float w, float h, Vector4 c, Texture* t)
{
if (w < 1)
{
Vis(false);
return;
}
Vis(true);
if (t != null && _t != t)
{
_t = t;
N.SetTexture(t);
N.FitTexture = true;
N.WrapMode = WrapMode.Stretch;
}
NodeSync.Rect(N, ref _x, ref _y, ref _w, ref _h, x, y, w, h);
if (_c != c)
{
_c = c;
N.Color = c;
}
}
}
internal unsafe struct SIcon
{
public SimpleImageNode N;
private float _x, _y, _w, _h, _cr = -1, _ap = -1;
private uint _id, _crId;
private bool _v, _col;
private Vector4 _c = Vector4.One;
public SIcon(NodeBase p, bool ct = true)
{
N = new()
{
ImageNodeFlags = 0, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false
};
NodeSync.AddNoCol(N, p, ct);
_col = !ct;
}
public Vector2 ActualSize => N.ActualTextureSize;
public bool PendingCrop => _v && _id != 0 && (_id == uint.MaxValue ? _crId == 0 : _crId != _id);
public void Vis(bool v)
{
if (_v != v)
{
_v = v;
N.IsVisible = v;
}
}
public void SetCol(bool on, ref bool chg)
{
if (_col == on) return;
_col = on;
chg = true;
if (on) N.AddNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
else N.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
}
public void Set(float x, float y, float w, float h, uint id, float crop = 0, bool sq = false, Vector4? tint = null)
{
if (id == 0)
{
Vis(false);
return;
}
Vis(true);
NodeSync.Rect(N, ref _x, ref _y, ref _w, ref _h, x, y, w, h);
var c = tint ?? Vector4.One;
if (_c != c)
{
_c = c;
N.Color = c;
}
if (_id != id)
{
_id = id;
_crId = 0;
N.ImageNodeFlags = 0;
N.WrapMode = WrapMode.Stretch;
N.TextureCoordinates = Vector2.Zero;
N.TextureSize = Vector2.Zero;
N.LoadIcon(id);
}
float ap = w / MathF.Max(1, h);
if (_crId == id && MathF.Abs(_cr - crop) <= .002f && (!sq || MathF.Abs(_ap - ap) <= .006f)) return;
var a = N.ActualTextureSize;
if (a.X < 8 || a.Y < 8) return;
N.ImageNodeFlags = 0;
N.WrapMode = WrapMode.Stretch;
if (crop <= .001f && !sq)
{
N.TextureCoordinates = Vector2.Zero;
N.TextureSize = a;
}
else
{
float bw = a.X * (1 - crop * 2), bh = a.Y * (1 - crop * 2), vw = bw, vh = bh;
if (sq)
{
float ta = bw / MathF.Max(1, bh);
if (ap > ta) vh = bw / ap;
else if (ap < ta) vw = bh * ap;
}
N.TextureCoordinates = new(MathF.Round((a.X - vw) * .5f), MathF.Round((a.Y - vh) * .5f));
N.TextureSize = new(MathF.Max(1, MathF.Round(vw)), MathF.Max(1, MathF.Round(vh)));
}
_crId = id;
_cr = crop;
_ap = ap;
}
public void SetTexPart(float x, float y, float w, float h, string path, float u, float v, float uw, float vh, Vector4 tint)
{
Vis(true);
NodeSync.Rect(N, ref _x, ref _y, ref _w, ref _h, x, y, w, h);
if (_c != tint)
{
_c = tint;
N.Color = tint;
}
if (_id != uint.MaxValue)
{
_id = uint.MaxValue;
_crId = 0;
N.ImageNodeFlags = 0;
N.WrapMode = WrapMode.Stretch;
N.TextureCoordinates = Vector2.Zero;
N.TextureSize = Vector2.Zero;
N.LoadTexture(path, resolveTheme: false);
}
uint key = 1u | ((uint)u << 1) | ((uint)v << 12);
if (_crId == key) return;
var a = N.ActualTextureSize;
if (a.X < 64 || a.Y < 64) return;
N.ImageNodeFlags = 0;
N.WrapMode = WrapMode.Stretch;
N.TextureCoordinates = new(MathF.Round(u * a.X / 128), MathF.Round(v * a.Y / 168));
N.TextureSize = new(MathF.Round(uw * a.X / 128), MathF.Round(vh * a.Y / 168));
_crId = key;
}
}
internal unsafe struct SText
{
public TextNode N;
private float _x, _y, _w, _h;
private uint _fs;
private FontType _ft;
private AlignmentType _al;
private bool _v;
private TextFlags _fl;
private Vector4 _c, _oc;
private string _s = "";
public SText(NodeBase p, FontType ft, uint fs, AlignmentType al, bool el = false)
{
var fl = el ? TextFlags.Edge | TextFlags.Ellipsis : TextFlags.Edge;
N = new()
{
FontType = ft, FontSize = fs, AlignmentType = al, IsVisible = false, TextColor = Vector4.One, TextFlags = fl, TextOutlineColor = new(0, 0, 0, .95f)
};
NodeSync.AddNoCol(N, p);
_ft = ft;
_fs = fs;
_al = al;
_fl = fl;
_c = Vector4.One;
_oc = new(0, 0, 0, .95f);
}
public void Vis(bool v)
{
if (_v != v)
{
_v = v;
N.IsVisible = v;
}
}
public void Set(float x, float y, float w, float h, string s, FontType ft, uint fs, AlignmentType al, Vector4 c, Vector4 oc, bool el = false, TextEffectStyle fx = TextEffectStyle.Edge)
{
Vis(true);
NodeSync.Rect(N, ref _x, ref _y, ref _w, ref _h, x, y, w, h);
if (_ft != ft)
{
_ft = ft;
N.FontType = ft;
}
if (_fs != fs)
{
_fs = fs;
N.FontSize = fs;
}
if (_al != al)
{
_al = al;
N.AlignmentType = al;
}
var fl = Fmt.Tf(fx, el);
if (_fl != fl)
{
_fl = fl;
N.TextFlags = fl;
}
if (_c != c)
{
_c = c;
N.TextColor = c;
}
if (_oc != oc)
{
_oc = oc;
N.TextOutlineColor = oc;
}
if (!string.Equals(_s, s, StringComparison.Ordinal))
{
_s = s;
N.String = s;
}
}
}
internal static class TextLayout
{
public static void Resolve(FrameAnchor anchor, TextAlignMode align, float inX, float inY, float inW, float inH, float outX, float outY, float outW, float outH, float pad, float sc, uint fs, float estW, bool ellipsis, float offX, float offY, out float x, out float y, out float w, out float h, out AlignmentType al)
{
AlignmentType defAl;
float gap = MathF.Round(sc), outGap = MathF.Round(4 * sc);
switch (anchor)
{
case FrameAnchor.InsideLeft:
h = MathF.Max(inH, fs + 4);
y = inY + (inH - h) * .5f;
w = ellipsis ? MathF.Max(20, inW - pad * 2) : MathF.Max(inW - pad * 2, estW);
x = inX + pad;
defAl = AlignmentType.Left;
break;
case FrameAnchor.InsideCenter:
h = MathF.Max(inH, fs + 4);
y = inY + (inH - h) * .5f;
w = ellipsis ? MathF.Max(20, inW - pad * 2) : MathF.Max(inW - pad * 2, estW);
x = inX + (inW - w) * .5f;
defAl = AlignmentType.Center;
break;
case FrameAnchor.InsideRight:
h = MathF.Max(inH, fs + 4);
y = inY + (inH - h) * .5f;
w = ellipsis ? MathF.Max(20, inW - pad * 2) : MathF.Max(inW - pad * 2, estW);
x = inX + inW - pad - w;
defAl = AlignmentType.Right;
break;
case FrameAnchor.TopLeft:
h = fs + 4;
y = outY - h - gap;
w = ellipsis ? MathF.Max(outW, MathF.Min(estW, outW + 80 * sc)) : MathF.Max(outW, estW);
x = outX;
defAl = AlignmentType.Left;
break;
case FrameAnchor.TopCenter:
h = fs + 4;
y = outY - h - gap;
w = ellipsis ? MathF.Max(outW, MathF.Min(estW, outW + 80 * sc)) : MathF.Max(outW, estW);
x = outX + (outW - w) * .5f;
defAl = AlignmentType.Center;
break;
case FrameAnchor.TopRight:
h = fs + 4;
y = outY - h - gap;
w = ellipsis ? MathF.Max(outW, MathF.Min(estW, outW + 80 * sc)) : MathF.Max(outW, estW);
x = outX + outW - w;
defAl = AlignmentType.Right;
break;
case FrameAnchor.BottomLeft:
h = fs + 4;
y = outY + outH + gap;
w = ellipsis ? MathF.Max(outW, MathF.Min(estW, outW + 80 * sc)) : MathF.Max(outW, estW);
x = outX;
defAl = AlignmentType.Left;
break;
case FrameAnchor.BottomCenter:
h = fs + 4;
y = outY + outH + gap;
w = ellipsis ? MathF.Max(outW, MathF.Min(estW, outW + 80 * sc)) : MathF.Max(outW, estW);
x = outX + (outW - w) * .5f;
defAl = AlignmentType.Center;
break;
case FrameAnchor.BottomRight:
h = fs + 4;
y = outY + outH + gap;
w = ellipsis ? MathF.Max(outW, MathF.Min(estW, outW + 80 * sc)) : MathF.Max(outW, estW);
x = outX + outW - w;
defAl = AlignmentType.Right;
break;
case FrameAnchor.OutsideLeft:
h = MathF.Max(outH, fs + 4);
y = outY + (outH - h) * .5f;
w = MathF.Max(estW, 48 * sc);
x = outX - outGap - w;
defAl = AlignmentType.Right;
break;
case FrameAnchor.OutsideRight:
h = MathF.Max(outH, fs + 4);
y = outY + (outH - h) * .5f;
w = MathF.Max(estW, 48 * sc);
x = outX + outW + outGap;
defAl = AlignmentType.Left;
break;
default:
h = MathF.Max(inH, fs + 4);
y = inY + (inH - h) * .5f;
w = MathF.Max(20, inW - pad * 2);
x = inX + pad;
defAl = AlignmentType.Left;
break;
}
x = MathF.Round(x + offX * sc);
y = MathF.Round(y + offY * sc);
al = Fmt.Al(align, defAl);
}
}
internal readonly struct MiniCastStyle(CastFontChoice nameFont, CastFontChoice timeFont, Vector4 nameColor, Vector4 timeColor, Vector4 outlineColor, TextEffectStyle textEffect, float nameOffsetX, float nameOffsetY, float timeOffsetX, float timeOffsetY, float textPaddingX, float iconCrop, float iconGap, bool iconOnRight, bool showTime)
{
public readonly CastFontChoice NameFont = nameFont, TimeFont = timeFont;
public readonly Vector4 NameColor = nameColor, TimeColor = timeColor, OutlineColor = outlineColor;
public readonly TextEffectStyle TextEffect = textEffect;
public readonly float NameOffsetX = nameOffsetX, NameOffsetY = nameOffsetY, TimeOffsetX = timeOffsetX, TimeOffsetY = timeOffsetY;
public readonly float TextPaddingX = textPaddingX, IconCrop = iconCrop, IconGap = iconGap;
public readonly bool IconOnRight = iconOnRight, ShowTime = showTime;
public static readonly MiniCastStyle Default = new(CastFontChoice.Axis, CastFontChoice.MiedingerMed, Vector4.One, Vector4.One, new(0, 0, 0, .96f), TextEffectStyle.Edge, 0, 0, 0, 0, 3f, 0f, 1f, false, true);
}
internal readonly struct StatusStripStyle(float offsetX, float offsetY, float iconCrop, CastFontChoice timerFont, int timerFontSize, PartyStatusTimerPosition timerPosition, float timerOffsetX, float timerOffsetY, float timerDecimalThreshold, Vector4 timerColor, Vector4 timerOutlineColor, bool timerUseLowWarning, float timerLowWarningThreshold, Vector4 timerLowWarningColor, TextEffectStyle timerEffect, bool showStacks, CastFontChoice stackFont, int stackFontSize, PartyStatusStackPosition stackPosition, float stackOffsetX, float stackOffsetY, Vector4 stackColor, Vector4 stackOutlineColor, TextEffectStyle stackEffect)
{
public readonly float OffsetX = offsetX, OffsetY = offsetY, IconCrop = iconCrop;
public readonly CastFontChoice TimerFont = timerFont, StackFont = stackFont;
public readonly int TimerFontSize = timerFontSize, StackFontSize = stackFontSize;
public readonly PartyStatusTimerPosition TimerPosition = timerPosition;
public readonly PartyStatusStackPosition StackPosition = stackPosition;
public readonly float TimerOffsetX = timerOffsetX, TimerOffsetY = timerOffsetY, TimerDecimalThreshold = timerDecimalThreshold, TimerLowWarningThreshold = timerLowWarningThreshold;
public readonly float StackOffsetX = stackOffsetX, StackOffsetY = stackOffsetY;
public readonly Vector4 TimerColor = timerColor, TimerOutlineColor = timerOutlineColor, TimerLowWarningColor = timerLowWarningColor;
public readonly Vector4 StackColor = stackColor, StackOutlineColor = stackOutlineColor;
public readonly TextEffectStyle TimerEffect = timerEffect, StackEffect = stackEffect;
public readonly bool TimerUseLowWarning = timerUseLowWarning, ShowStacks = showStacks;
public static readonly StatusStripStyle Default = new(0, 0, .06f, CastFontChoice.MiedingerMed, 9, PartyStatusTimerPosition.BottomInside, 0, 0, 0, Vector4.One, new(0, 0, 0, .98f), false, 5f, new(1, .35f, .25f, 1), TextEffectStyle.Edge, false, CastFontChoice.MiedingerMed, 8, PartyStatusStackPosition.TopRight, 0, 0, new(1, .92f, .45f, 1), new(0, 0, 0, .98f), TextEffectStyle.Edge);
}
internal unsafe struct SBar(NodeBase p, bool sh = true)
{
public SBg Bg = new(p), Tr = new(p), Sh = sh ? new(p) : default, Se = sh ? new(p) : default;
public STex Fill = new(p);
public void Hide()
{
Bg.Vis(false);
Tr.Vis(false);
Fill.Vis(false);
if (sh)
{
Sh.Vis(false);
Se.Vis(false);
}
}
public void Set(float x, float y, float w, float h, Vector4 bg, float hpP, Vector4 hc, Texture* tx, bool sT, float trP, Vector4 tc, bool sS = false, float shP = 0, Vector4 sc = default, Vector4 sec = default, float ew = 1)
{
Bg.Set(x, y, w, h, bg);
if (sT && trP > hpP + .004f) Tr.Set(x, y, MathF.Round(w * trP), h, tc);
else Tr.Vis(false);
float fw = MathF.Round(w * hpP);
Fill.Set(x, y, fw, h, hc, tx);
if (!sh) return;
if (sS && shP > .005f)
{
float sw = MathF.Max(2, MathF.Round(w * shP));
bool ov = hpP + shP > .995f;
float sx = ov ? x + w - sw : x + MathF.Min(fw, w - sw);
Sh.Set(sx, y, sw, h, sc);
if (sec.W > 0) Se.Set(ov ? sx : MathF.Min(x + w - 1, sx + sw - 1), y, ew, h, sec);
else Se.Vis(false);
}
else
{
Sh.Vis(false);
Se.Vis(false);
}
}
}
internal unsafe struct SMiniCast(NodeBase p)
{
public SBg Out = new(p), Div = new(p), Bg = new(p);
public STex Fill = new(p);
public SIcon Ic = new(p);
public SText Nm = new(p, FontType.Axis, 10, AlignmentType.Left, true), Tm = new(p, FontType.MiedingerMed, 10, AlignmentType.Right);
public void Hide()
{
Out.Vis(false);
Div.Vis(false);
Bg.Vis(false);
Fill.Vis(false);
Ic.Vis(false);
Nm.Vis(false);
Tm.Vis(false);
}
public void Set(float x, float y, float w, float h, float bw, bool useO, Vector4 bd, Vector4 bg, Vector4 fc, Texture* tx, float pr, uint ic, string nm, string tm, uint fs, float sc, bool txt, in MiniCastStyle st)
{
if (useO)
{
Out.Set(x - bw, y - bw, w + bw * 2, h + bw * 2, bd);
Div.Vis(false);
}
else
{
Out.Vis(false);
Div.Set(x, y - MathF.Max(1, bw), w, MathF.Max(1, bw), bd);
}
Bg.Set(x, y, w, h, bg);
float fx = x, fw = w;
if (txt && ic != 0 && h >= 8)
{
float ig = MathF.Round(MathF.Max(0, st.IconGap) * sc);
float ix = st.IconOnRight ? x + w - h : x;
Ic.Set(ix, y, h, h, ic, st.IconCrop);
if (!st.IconOnRight) fx += h + ig;
fw = MathF.Max(16, w - h - ig);
}
else Ic.Vis(false);
Fill.Set(fx, y, MathF.Round(fw * pr), h, fc, tx);
if (!txt)
{
Nm.Vis(false);
Tm.Vis(false);
return;
}
float th = MathF.Max(h, fs + 2), ty = MathF.Round(y + (h - th) * .5f);
float pad = MathF.Round(MathF.Max(0, st.TextPaddingX) * sc);
bool shTm = st.ShowTime && tm.Length > 0;
float tw = shTm ? Fmt.EstimateTextWidth(tm, fs, 4 * sc, 18 * sc, fw * .42f) : 0;
var o = st.OutlineColor;
Nm.Set(MathF.Round(fx + pad + st.NameOffsetX * sc), MathF.Round(ty + st.NameOffsetY * sc), MathF.Max(16, fw - tw - pad * 2 - (shTm ? MathF.Round(2 * sc) : 0)), th, nm, Fmt.Ft(st.NameFont), fs, AlignmentType.Left, st.NameColor, o, true, st.TextEffect);
if (shTm && tw > 0) Tm.Set(MathF.Round(fx + fw - tw - pad + st.TimeOffsetX * sc), MathF.Round(ty + st.TimeOffsetY * sc), tw, th, tm, Fmt.Ft(st.TimeFont), fs, AlignmentType.Right, st.TimeColor, o, false, st.TextEffect);
else Tm.Vis(false);
}
}
internal struct StatusSlotData
{
public uint StatusId, IconId;
public float Remaining;
public byte Stacks, Category;
public bool CanDispel, IsHighlight;
public byte[]? TooltipBytes;
}
internal static class StatusHelper
{
public static void InsertTop(Span<StatusSlotData> d, Span<int> sc, int mx, ref int c, int pr, in StatusSlotData it)
{
if (c >= mx && pr <= sc[mx - 1]) return;
int p = Math.Min(c, mx - 1);
while (p > 0 && pr > sc[p - 1])
{
if (p < mx)
{
d[p] = d[p - 1];
sc[p] = sc[p - 1];
}
p--;
}
d[p] = it;
sc[p] = pr;
if (c < mx) c++;
}
}
internal unsafe delegate void AtkNodeEv(AtkEventListener* t, AtkEventType et, int ep, AtkEvent* ev, AtkEventData* d);
internal sealed unsafe class StatusStripWidget : IDisposable
{
private struct Sl
{
public STex G;
public SBg B;
public SIcon I;
public SText T, K;
public uint Id;
public byte[]? Bt;
}
private readonly Sl[] _s;
private readonly UiTextureLibrary _tx;
private readonly NativeTooltip _tt = new();
private int _hov = -1;
private bool _wt;
public event AtkNodeEv? OnDown, OnUp;
public event Action? OnHoverMo;
public bool PendingCrop
{
get
{
for (int i = 0; i < _s.Length; i++) if (_s[i].I.PendingCrop || (_s[i].Id != 0 && _s[i].I.ActualSize.X < 8)) return true;
return false;
}
}
public StatusStripWidget(NodeBase p, int mx, UiTextureLibrary tx, bool ev = false)
{
_tx = tx;
_s = new Sl[mx];
for (int i = 0; i < mx; i++)
{
int ix = i;
var s = new Sl
{
G = new(p), B = new(p), I = new(p, !ev), T = new(p, FontType.MiedingerMed, 9, AlignmentType.Center), K = new(p, FontType.MiedingerMed, 8, AlignmentType.Right)
};
if (ev)
{
s.I.N.AddEvent(AtkEventType.MouseOver, (_, _, _, _, _) =>
{
try
{
_hov = ix;
OnHoverMo?.Invoke();
if (_wt) _tt.Show(_s[ix].I.N, _s[ix].Bt);
}
catch (Exception ex) { Plugin.Log?.Warning($"[FElvUI] StatusOver: {ex.Message}"); }
});
s.I.N.AddEvent(AtkEventType.MouseOut, (_, _, _, _, _) =>
{
try
{
if (_hov == ix)
{
_hov = -1;
_tt.Hide();
}
}
catch (Exception ex) { Plugin.Log?.Warning($"[FElvUI] StatusOut: {ex.Message}"); }
});
s.I.N.AddEvent(AtkEventType.MouseDown, (a, b, c, d, e) =>
{
try { OnDown?.Invoke(a, b, c, d, e); }
catch (Exception ex) { Plugin.Log?.Warning($"[FElvUI] StatusDown: {ex.Message}"); }
});
s.I.N.AddEvent(AtkEventType.MouseUp, (a, b, c, d, e) =>
{
try { OnUp?.Invoke(a, b, c, d, e); }
catch (Exception ex) { Plugin.Log?.Warning($"[FElvUI] StatusUp: {ex.Message}"); }
});
}
_s[i] = s;
}
}
public void Hide()
{
if (_hov >= 0)
{
_hov = -1;
_tt.Hide();
}
for (int i = 0; i < _s.Length; i++)
{
ref var s = ref _s[i];
s.G.Vis(false);
s.B.Vis(false);
s.I.Vis(false);
s.T.Vis(false);
s.K.Vis(false);
s.Id = 0;
s.Bt = null;
}
}
public bool Update(ReadOnlySpan<StatusSlotData> items, int cnt, float ax, float ay, float ih, float gap, float sc, PartyStatusIconStyle style, int lm, Vector4 bd, Vector4 dc, Vector4 ic, bool sTm, bool wt, bool dc0, in StatusStripStyle stStyle)
{
_wt = wt;
bool chg = false, sq = style == PartyStatusIconStyle.ElvSquareZoomCrop;
float ib = MathF.Max(1, MathF.Round(sc));
int sh = Math.Min(cnt, _s.Length);
Span<float> ws = stackalloc float[_s.Length];
float totW = 0;
for (int i = 0; i < sh; i++)
{
var a = _s[i].I.ActualSize;
ws[i] = sq ? ih : MathF.Max(10, MathF.Round(ih * (a.X >= 8 && a.Y >= 8 ? Math.Clamp(a.X / a.Y, .55f, 1.25f) : .75f)));
totW += ws[i] + ib * 2 + (i > 0 ? gap : 0);
}
float gOx = MathF.Round(stStyle.OffsetX * sc), gOy = MathF.Round(stStyle.OffsetY * sc);
float cx = lm is 3 or 6 ? ax - totW * .5f : lm == 5 ? ax - totW : ax;
for (int i = 0; i < _s.Length; i++)
{
ref var sl = ref _s[i];
sl.I.SetCol(!dc0 && wt, ref chg);
if (i >= sh)
{
if (_hov == i)
{
_hov = -1;
_tt.Hide();
}
sl.G.Vis(false);
sl.B.Vis(false);
sl.I.Vis(false);
sl.T.Vis(false);
sl.K.Vis(false);
sl.Id = 0;
sl.Bt = null;
continue;
}
ref readonly var st = ref items[i];
float iw = ws[i], bw = iw + ib * 2, bh = ih + ib * 2;
float sx = MathF.Round((lm == 1 ? ax - (i + 1) * (bw + gap) - 2 * sc : lm == 2 ? ax - (i + 1) * (bw + gap) : cx) + gOx);
float sy = MathF.Round((lm is 3 or 4 or 5 ? ay - bh - 2 * sc : lm == 6 ? ay + 2 * sc : lm == 2 ? ay - bh - 1 : ay - bh * .5f) + gOy);
if (sq) sl.B.Set(sx, sy, bw, bh, bd);
else sl.B.Vis(false);
Texture* gt = !(st.CanDispel || st.IsHighlight || st.Category == 2) ? null : sq ? _tx.SquareGlowTexture : st.Category == 2 ? _tx.ShieldGlowDownTexture : _tx.ShieldGlowUpTexture;
if (gt != null)
{
float gx = MathF.Max(2, MathF.Round(iw * (sq ? UiTextureLibrary.SqPad : UiTextureLibrary.ShPadX)));
float gy = MathF.Max(2, MathF.Round(ih * (sq ? UiTextureLibrary.SqPad : UiTextureLibrary.ShPadY)));
sl.G.Set(sx + ib - gx, sy + ib - gy, iw + gx * 2, ih + gy * 2, st.CanDispel ? dc : st.IsHighlight ? ic : new(1, .24f, .24f, .96f), gt);
}
else sl.G.Vis(false);
sl.I.Set(sx + ib, sy + ib, iw, ih, st.IconId, sq ? stStyle.IconCrop : 0, sq);
bool tc = sl.Id != st.StatusId || !ReferenceEquals(sl.Bt, st.TooltipBytes);
sl.Id = st.StatusId;
sl.Bt = st.TooltipBytes;
if (_hov == i)
{
if (!wt || dc0 || st.TooltipBytes is not { Length: > 1 })
{
_hov = -1;
_tt.Hide();
}
else if (tc) _tt.Show(sl.I.N, sl.Bt);
}
if (sTm && st.Remaining > .05f && st.Remaining < 3600)
{
uint fs = (uint)Math.Clamp(MathF.Round(Math.Max(6, stStyle.TimerFontSize) * sc), 6, 48);
float th = fs + 2, tw = MathF.Max(bw + 6 * sc, fs * 2.6f);
var tPos = stStyle.TimerPosition;
float ty = tPos == PartyStatusTimerPosition.Center ? sy + (bh - th) * .5f : tPos == PartyStatusTimerPosition.BelowIcon ? sy + bh + MathF.Round(sc) : tPos == PartyStatusTimerPosition.TopInside ? sy + ib : sy + bh - fs - 1;
var tc2 = stStyle.TimerUseLowWarning && st.Remaining <= stStyle.TimerLowWarningThreshold ? stStyle.TimerLowWarningColor : stStyle.TimerColor;
sl.T.Set(MathF.Round(sx + (bw - tw) * .5f + stStyle.TimerOffsetX * sc), MathF.Round(ty + stStyle.TimerOffsetY * sc), tw, th, Fmt.FormatRemaining(st.Remaining, stStyle.TimerDecimalThreshold), Fmt.Ft(stStyle.TimerFont), fs, AlignmentType.Center, tc2, stStyle.TimerOutlineColor, false, stStyle.TimerEffect);
}
else sl.T.Vis(false);
if (stStyle.ShowStacks && st.Stacks > 1)
{
uint fs = (uint)Math.Clamp(MathF.Round(Math.Max(6, stStyle.StackFontSize) * sc), 6, 40);
var al = stStyle.StackPosition is PartyStatusStackPosition.TopLeft or PartyStatusStackPosition.BottomLeft ? AlignmentType.Left : AlignmentType.Right;
float sy2 = stStyle.StackPosition is PartyStatusStackPosition.BottomLeft or PartyStatusStackPosition.BottomRight ? sy + ib + ih - fs - 1 : sy + ib - 1;
sl.K.Set(MathF.Round(sx + ib + (al == AlignmentType.Left ? 1 : 0) + stStyle.StackOffsetX * sc), MathF.Round(sy2 + stStyle.StackOffsetY * sc), MathF.Max(10, iw - 1), fs + 2, Fmt.Int(st.Stacks), Fmt.Ft(stStyle.StackFont), fs, al, stStyle.StackColor, stStyle.StackOutlineColor, false, stStyle.StackEffect);
}
else sl.K.Vis(false);
cx += bw + gap;
}
return chg;
}
public void Dispose()
{
_hov = -1;
_tt.Dispose();
}
}
internal sealed unsafe class EntityInteract : IDisposable
{
public uint EntityId, TotEid;
public bool Local, EnI = true, EnM = true, EnMo = true, TotAct;
public Vector2 TotPos, TotSz;
private bool _hov, _rd;
private Vector2 _rp;
private readonly NodeBase _n;
private readonly Action? _self;
public EntityInteract(NodeBase n, Action? self = null)
{
_n = n;
_self = self;
n.AddEvent(AtkEventType.MouseDown, Down);
n.AddEvent(AtkEventType.MouseUp, Up);
n.AddEvent(AtkEventType.MouseOver, Over);
n.AddEvent(AtkEventType.MouseOut, (_, _, _, _, _) => ClearMo());
}
public void Down(AtkEventListener* t, AtkEventType et, int ep, AtkEvent* ev, AtkEventData* d)
{
try
{
if (!EnI || d == null) return;
if (d->IsLeftClick)
{
uint eid = EntityId;
if (TotAct && TotEid != 0)
{
float ps = VanillaHudAnchor.Ps(_n);
var mn = _n.ScreenPosition + TotPos * ps;
var mx = mn + TotSz * ps;
var m = d->MousePosition;
if (m.X >= mn.X && m.X <= mx.X && m.Y >= mn.Y && m.Y <= mx.Y) eid = TotEid;
}
var o = FrameCache.ResE(eid);
var ts = TargetSystem.Instance();
if (o != null && ts != null) ts->SetHardTarget(o, false, false, 0);
}
else if (d->IsRightClick)
{
_rd = true;
_rp = d->MousePosition;
}
}
catch (Exception ex) { Plugin.Log?.Warning($"[FElvUI] InteractDown: {ex.Message}"); }
}
public void Up(AtkEventListener* t, AtkEventType et, int ep, AtkEvent* ev, AtkEventData* d)
{
try
{
if (!_rd) return;
_rd = false;
if (!EnM || d == null || Vector2.Distance(d->MousePosition, _rp) > 6) return;
if (Local && _self != null)
{
_self();
return;
}
var o = FrameCache.ResE(EntityId);
var h = AgentHUD.Instance();
if (o != null && o->IsCharacter() && h != null) h->OpenContextMenuFromTarget(o);
}
catch (Exception ex) { Plugin.Log?.Warning($"[FElvUI] InteractUp: {ex.Message}"); }
}
public void ApplyMo()
{
try
{
_hov = true;
if (!EnMo) return;
var o = FrameCache.ResE(EntityId);
var ts = TargetSystem.Instance();
if (o != null && ts != null) ts->MouseOverTarget = o;
}
catch (Exception ex) { Plugin.Log?.Warning($"[FElvUI] InteractMo: {ex.Message}"); }
}
private void Over(AtkEventListener* t, AtkEventType et, int ep, AtkEvent* ev, AtkEventData* d) => ApplyMo();
public void ClearMo()
{
try
{
if (!_hov) return;
_hov = false;
var ts = TargetSystem.Instance();
if (ts != null && ts->MouseOverTarget != null && FrameCache.IsLiveObject(ts->MouseOverTarget) && ts->MouseOverTarget->EntityId == EntityId) ts->MouseOverTarget = null;
}
catch (Exception ex) { Plugin.Log?.Warning($"[FElvUI] InteractClearMo: {ex.Message}"); }
}
public static KtkMenu SelfMenu(Func<uint> ge, Action open)
{
var m = new KtkMenu();
m.AddItem("选中自己", () => { try { var o = FrameCache.ResE(ge()); var ts = TargetSystem.Instance(); if (o != null && ts != null) ts->SetHardTarget(o, false, false, 0); } catch (Exception ex) { Plugin.Log?.Warning($"[FElvUI] SelfTarget: {ex.Message}"); } });
m.AddItem("冒险者铭牌", () => { try { var o = FrameCache.ResE(ge()); var c = AgentCharaCard.Instance(); if (o != null && c != null) c->OpenCharaCard(o); } catch (Exception ex) { Plugin.Log?.Warning($"[FElvUI] SelfCard: {ex.Message}"); } });
m.AddItem("设为焦点", () => { try { var o = FrameCache.ResE(ge()); var ts = TargetSystem.Instance(); if (o != null && ts != null) ts->SetFocusTargetByObjectId(o->GetGameObjectId()); } catch (Exception ex) { Plugin.Log?.Warning($"[FElvUI] SelfFocus: {ex.Message}"); } });
m.AddItem("FElvUI 设置", () => { try { open(); } catch (Exception ex) { Plugin.Log?.Warning($"[FElvUI] SelfSet: {ex.Message}"); } });
return m;
}
public void Dispose() => ClearMo();
}
