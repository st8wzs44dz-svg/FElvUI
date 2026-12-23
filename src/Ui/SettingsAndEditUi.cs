using System.Diagnostics; using Dalamud.Bindings.ImGui; using Dalamud.Interface.Windowing; using Dalamud.Plugin.Services; using FElvUI.Modules.EnemyList; using
FElvUI.Modules.NamePlates; using FElvUI.Modules.PartyList; using FElvUI.Modules.PlayerCastBar; using FElvUI.Modules.TargetCastBar; using
FElvUI.Modules.UnitFrames; using static FElvUI.Ui.UiWidgets;
namespace FElvUI.Ui;
internal static class UiWidgets {
    private static uint _fid; private static int _lf = -100; public static bool YieldArrows => ImGui.GetFrameCount() - _lf <= 1; public static void ClearFocus()
    => _fid = 0; public static bool Chk(string l, ref bool v) { bool c = ImGui.Checkbox(l, ref v); if (c) ConfigSanitizer.Bump(); return c; } public static bool
    Col(string l, ref Vector4 v, bool a = false) { bool c = a ? ImGui.ColorEdit4(l, ref v, ImGuiColorEditFlags.AlphaBar) : ImGui.ColorEdit4(l, ref v); if (c)
    ConfigSanitizer.Bump(); return c; } public static bool Cmb<T>(string l, ref T v, string[] it, float w = 215) where T : struct, Enum { int i =
    Convert.ToInt32(v); ImGui.SetNextItemWidth(w); if (!ImGui.Combo(l, ref i, it, it.Length)) return false; v = (T)Enum.ToObject(typeof(T), Math.Clamp(i, 0,
    it.Length - 1)); ConfigSanitizer.Bump(); return true; } public static bool S0(string l, ref float v, float mn, float mx) => Num(l, ref v, mn, mx, "%.0f",
    false, 0, false, 210); public static bool Sld(string l, ref float v, float mn, float mx, string f = "%.2f") => Num(l, ref v, mn, mx, f, false, 0, false,
    210); public static bool Drg(string l, ref float v, float sp, float mn, float mx, string f = "%.1f") => Num(l, ref v, mn, mx, f, true, sp, false, 210);
    public static bool SldI(string l, ref int v, int mn, int mx) { float fv = v; bool c = Num(l, ref fv, mn, mx, "%.0f", false, 0, true, 200); if (c) v =
    (int)fv; return c; } private static bool Num(string l, ref float v, float mn, float mx, string fmt, bool drg, float spd, bool isI, float tw) { int dec = isI
    || fmt.Contains("%.0f") ? 0 : fmt.Contains("%.1f") ? 1 : 2; string ifmt = dec == 0 ? "%.0f" : dec == 1 ? "%.1f" : "%.2f"; float st = (dec == 0 ? 1 : dec ==
    1 ? .1f : .01f) * (ImGui.GetIO().KeyShift ? (isI && mx - mn >= 50 ? 10 : 5) : 1); float fh = ImGui.GetFrameHeight(), iw = MathF.Max(52,
    ImGui.CalcTextSize("999.9").X + ImGui.GetStyle().FramePadding.X * 2); float sw = MathF.Max(88, tw - fh * 2 - iw - 9); ImGui.PushID(l); uint id =
    ImGui.GetID("##w"); bool ch = false, hov = false; ImGui.PushButtonRepeat(true); if (ImGui.Button("-", new(fh, fh))) { ch |= Apply(ref v, v - st, mn, mx,
    dec); _fid = id; } hov |= ImGui.IsItemHovered(); ImGui.SameLine(0, 3); ImGui.SetNextItemWidth(sw); if (isI) { int iv = (int)v; if (ImGui.SliderInt("##s",
    ref iv, (int)mn, (int)mx, "%d")) { v = iv; ch = true; } } else if (drg ? ImGui.DragFloat("##s", ref v, spd, mn, mx, fmt) : ImGui.SliderFloat("##s", ref v,
    mn, mx, fmt)) ch = true; if (ImGui.IsItemActivated()) _fid = id; hov |= ImGui.IsItemHovered() || ImGui.IsItemActive(); ImGui.SameLine(0, 3); if
    (ImGui.Button("+", new(fh, fh))) { ch |= Apply(ref v, v + st, mn, mx, dec); _fid = id; } hov |= ImGui.IsItemHovered(); ImGui.PopButtonRepeat();
    ImGui.SameLine(0, 3); float ev = v; ImGui.SetNextItemWidth(iw); bool ed = ImGui.InputFloat("##i", ref ev, 0, 0, ifmt, ImGuiInputTextFlags.EnterReturnsTrue |
    ImGuiInputTextFlags.AutoSelectAll) || ImGui.IsItemDeactivatedAfterEdit(); bool ia = ImGui.IsItemActive(); if (ia) _fid = 0; if (ed) ch |= Apply(ref v, ev,
    mn, mx, dec); int hi = l.IndexOf("##", StringComparison.Ordinal); string s = hi >= 0 ? l[..hi] : l; if (s.Length > 0) { ImGui.SameLine(0,
    ImGui.GetStyle().ItemInnerSpacing.X); ImGui.TextUnformatted(s); } if (!ia && !ImGui.GetIO().WantTextInput && (hov || _fid == id)) { _lf =
    ImGui.GetFrameCount(); if (ImGui.IsKeyPressed(ImGuiKey.LeftArrow, true)) { ch |= Apply(ref v, v - st, mn, mx, dec); _fid = id; } else if
    (ImGui.IsKeyPressed(ImGuiKey.RightArrow, true)) { ch |= Apply(ref v, v + st, mn, mx, dec); _fid = id; } } ImGui.PopID(); if (ch) ConfigSanitizer.Bump();
    return ch; } private static bool Apply(ref float v, float nv, float mn, float mx, int dec) { float r = float.IsFinite(nv) ? MathF.Round(Math.Clamp(nv, mn,
    mx), dec, MidpointRounding.AwayFromZero) : mn; if (MathF.Abs(r - v) <= 1e-5f) return false; v = r; return true; } }
internal abstract class StyledWindow(string title, Configuration cfg, ImGuiWindowFlags f = ImGuiWindowFlags.NoCollapse)
: Window(title, f) { protected readonly Configuration Cfg = cfg; private static readonly (ImGuiStyleVar K, float V)[] Vars = [ (ImGuiStyleVar.WindowRounding,
8), (ImGuiStyleVar.ChildRounding, 6), (ImGuiStyleVar.FrameRounding, 5), (ImGuiStyleVar.PopupRounding, 6), (ImGuiStyleVar.GrabRounding, 4),
(ImGuiStyleVar.TabRounding, 5), (ImGuiStyleVar.WindowBorderSize, 1), (ImGuiStyleVar.FrameBorderSize, 0)]; private static readonly (ImGuiCol K, uint C)[] Cols =
[ (ImGuiCol.WindowBg, 0xF51E1715u), (ImGuiCol.ChildBg, 0xEB261E1Bu), (ImGuiCol.PopupBg, 0xFA231B18u), (ImGuiCol.Border, 0xA65B473Du), (ImGuiCol.Separator,
0x8C5B473Du), (ImGuiCol.TitleBg, 0xFA1A1311u), (ImGuiCol.TitleBgActive, 0xFA231A17u), (ImGuiCol.FrameBg, 0xF2372B26u), (ImGuiCol.FrameBgHovered, 0xFA473932u),
(ImGuiCol.FrameBgActive, 0xFF55443Bu), (ImGuiCol.Button, 0xF53F312Au), (ImGuiCol.ButtonHovered, 0xFA80583Du), (ImGuiCol.ButtonActive, 0xFFA8734Au),
(ImGuiCol.Header, 0xD96E4B36u), (ImGuiCol.HeaderHovered, 0xEB8A5E41u), (ImGuiCol.HeaderActive, 0xFFA3704Au), (ImGuiCol.Tab, 0xEB2E2420u), (ImGuiCol.TabHovered,
0xFA855B3Du), (ImGuiCol.TabActive, 0xFF7C5337u), (ImGuiCol.CheckMark, 0xFFFAB85Cu), (ImGuiCol.SliderGrab, 0xEBEBA354u), (ImGuiCol.SliderGrabActive,
0xFFFFC273u)]; private bool _pushed; public override void PreDraw() { if (!Cfg.Theme.UseModernSettingsStyle) { _pushed = false; return; } _pushed = true;
foreach (var (k, v) in Vars) ImGui.PushStyleVar(k, v); foreach (var (k, c) in Cols) ImGui.PushStyleColor(k, c); } public override void PostDraw() { if
(!_pushed) return; ImGui.PopStyleColor(Cols.Length); ImGui.PopStyleVar(Vars.Length); _pushed = false; } }
internal static class SettingsUi {
    private static readonly string[] Ly = ["界面后方", "界面上方"], Ip = ["左侧", "右侧", "隐藏"]; private static readonly string[] Tf = ["已读/总计", "仅剩余", "剩余/总计", "仅已读",
    "百分比"]; private static readonly string[] Ft = PlayerCastBarConfig.FontChoiceLabels; private static int _chId; private static float _tk = 10; private static
    bool Pos(HudPosConfig c, string an, bool ctr) { bool ch = Chk("跟随界面缩放", ref c.FollowVanillaHudScale); ImGui.SameLine(); if (ImGui.SmallButton("对齐原版位置") &&
    VanillaHudAnchor.ReadPos(an, ctr, out float x, out float y)) { c.NormX = x; c.NormY = y; c.AnchorToVanillaHud = false; c.HasNormalizedPosition = true;
    ConfigSanitizer.Bump(); ch = true; } float px = c.NormX * 100, py = c.NormY * 100; if (Drg("X (%)", ref px, .1f, 1, 99, "%.1f%%")) { c.NormX = px * .01f;
    c.HasNormalizedPosition = true; ch = true; } if (Drg("Y (%)", ref py, .1f, 1, 99, "%.1f%%")) { c.NormY = py * .01f; c.HasNormalizedPosition = true; ch =
    true; } return ch | Sld("缩放", ref c.Scale, .5f, 2.5f) | Cmb("层级", ref c.OverlayLayer, Ly); } private static bool CastBase(CastBarConfigBase b, string an) {
    bool c = false; if (ImGui.BeginTabItem("布局")) { c |= Chk("隐藏原版", ref b.HideVanillaCastBar) | Pos(b, an, true) | S0("宽", ref b.Width, 120, 600) | S0("高", ref
    b.Height, 14, 64) | Cmb("图标位", ref b.IconPosition, Ip); if (b.IconPosition != CastIconPosition.Hidden) c |= S0("间距", ref b.IconGap, 0, 20) | S0("尺寸", ref
    b.IconSize, 0, 72) | Sld("裁切", ref b.IconCrop, 0, .2f) | Chk("无图标收起", ref b.HideIconWhenMissing); ImGui.EndTabItem(); } if (ImGui.BeginTabItem("外观/文字")) { c
    |= Cmb("材质", ref b.BarTexture, UiTextureLibrary.StyleLabels) | S0("边框", ref b.BorderThickness, 0, 4) | Col("边框色", ref b.BorderColor, true) | Col("底色", ref
    b.BackgroundColor, true) | Col("中断色", ref b.InterruptedColor, true) | Col("完成色", ref b.CompletedColor, true) | Chk("火花", ref b.ShowSpark) | Chk("技能名", ref
    b.ShowSpellName) | Cmb("技能字体", ref b.SpellNameFont, Ft) | SldI("技能字号", ref b.SpellNameFontSize, 6, 48) | Chk("时间", ref b.ShowCastTime) | Cmb("时间格式", ref
    b.TimeFormat, Tf) | SldI("小数位", ref b.TimeDecimals, 0, 2) | SldI("时间字号", ref b.CastTimeFontSize, 6, 48); ImGui.EndTabItem(); } return c; } public static
    void DrawPlayerCastBar(PlayerCastBarConfig cfg, ActionMetadataResolver res, Action save) { bool c = false; if (ImGui.BeginTabBar("PCB")) { c |=
    CastBase(cfg, "_CastBar"); if (ImGui.BeginTabItem("滑步/延迟/引导")) { c |= Chk("滑步线", ref cfg.ShowSlidecastMarker) | S0("窗口ms", ref cfg.SlidecastWindowMs, 100,
    800) | Chk("滑步变色", ref cfg.RecolorInSlidecastWindow) | Chk("职业色", ref cfg.UseJobColor) | Col("普通色", ref cfg.NormalCastColor, true) | Col("引导色", ref
    cfg.ChannelCastColor, true) | Chk("延迟红区", ref cfg.ShowLatencyZone) | Chk("延迟文字", ref cfg.ShowLatencyText) | Cmb("延迟源", ref cfg.LatencyMode, ["自动", "手动"]) |
    S0("固定ms", ref cfg.ManualLatencyMs, 0, 350) | Chk("中断动画", ref cfg.ShowInterruptedState) | Chk("引导排空", ref cfg.EnableChannelingSupport); if
    (cfg.ShowInterruptedState && ImGui.InputText("中断文案", ref cfg.InterruptedText, 32)) { ConfigSanitizer.Bump(); c = true; } ImGui.SetNextItemWidth(120);
    ImGui.InputInt("Status ID", ref _chId); ImGui.SameLine(); if (ImGui.Button("添加##Ch") && _chId > 0 && !cfg.ChannelingStatusIds.Contains((uint)_chId)) {
    cfg.ChannelingStatusIds.Add((uint)_chId); _chId = 0; ConfigSanitizer.Bump(); c = true; } ImGui.SameLine(); if (ImGui.Button("默认列表")) {
    cfg.ChannelingStatusIds = PlayerCastBarConfig.CreateDefaultChannelingStatuses(); ConfigSanitizer.Bump(); c = true; } for (int i =
    cfg.ChannelingStatusIds.Count - 1; i >= 0; i--) { uint id = cfg.ChannelingStatusIds[i]; ImGui.TextUnformatted($"{res.St(id).Name} [{id}]");
    ImGui.SameLine(); if (ImGui.SmallButton($"删##{id}")) { cfg.ChannelingStatusIds.RemoveAt(i); ConfigSanitizer.Bump(); c = true; } } ImGui.EndTabItem(); }
    ImGui.EndTabBar(); } if (c) save(); } public static void DrawTargetCastBar(TargetCastBarConfig cfg, Action save) { bool c = false; if
    (ImGui.BeginTabBar("TCB")) { c |= CastBase(cfg, "_TargetInfoCastBar"); if (ImGui.BeginTabItem("目标/打断")) { c |= Chk("友方读条", ref cfg.ShowFriendlyTargetCasts)
    | Chk("跳过自己", ref cfg.SkipSelfTarget) | Chk("标注目标", ref cfg.ShowCastTarget) | Chk("打断标识", ref cfg.ShowInterruptibleTag) | Chk("打断呼吸", ref
    cfg.InterruptiblePulseAlert) | Col("敌对色", ref cfg.EnemyCastColor, true) | Col("打断色", ref cfg.InterruptibleCastColor, true) | Col("友方色", ref
    cfg.FriendlyCastColor, true) | Chk("中断提示", ref cfg.ShowInterruptedState); ImGui.EndTabItem(); } ImGui.EndTabBar(); } if (c) save(); } public static void
    DrawUnitFrame(UnitFrameKind k, UnitFrameConfig cfg, UnitFrameConfig? peer, Action save) { bool c = false; if (ImGui.BeginTabBar($"UF{k}")) { if
    (ImGui.BeginTabItem("布局/外观")) { c |= Chk("隐藏原版", ref cfg.HideVanillaHud) | Chk("脱战显示", ref cfg.ShowOutOfCombat); if (k == UnitFrameKind.Target) c |=
    Cmb("原版锚点", ref cfg.TargetAnchorMode, ["自动", "分开", "合并"]); c |= Pos(cfg, k == UnitFrameKind.FocusTarget ? "_FocusTargetInfo" : k == UnitFrameKind.Target ?
    "_TargetInfoMainTarget" : "_ParameterWidget", true); if (peer != null) { ImGui.SameLine(); if (ImGui.SmallButton("同步玩家/目标")) { (k == UnitFrameKind.Target ?
    cfg : peer).CopyLayoutAndTypographyFrom(k == UnitFrameKind.Target ? peer : cfg); ConfigSanitizer.Bump(); c = true; } } c |= S0("宽", ref cfg.Width, 120, 520)
    | S0("高", ref cfg.Height, 16, 64) | Cmb("材质", ref cfg.BarTexture, UiTextureLibrary.StyleLabels) | Chk("暗黑血条", ref cfg.DarkModeHealth) | Chk("职业色", ref
    cfg.UseJobColorForPlayers) | Chk("吸收盾", ref cfg.ShowShieldBar) | Chk("残影", ref cfg.ShowDamageTrail) | Chk("低血警示", ref cfg.EnableLowHpAlert) | Chk("无敌高亮",
    ref cfg.EnableInvulnHighlight) | Chk("资源条", ref cfg.ShowResourceBar); ImGui.EndTabItem(); } if (ImGui.BeginTabItem("文字/专属")) { c |= Cmb("名位置", ref
    cfg.NamePosition, ["悬浮上方", "内置左侧"]) | Cmb("名称字体", ref cfg.NameFont, Ft) | SldI("名称字号", ref cfg.NameFontSize, 6, 48) | Cmb("血量格式", ref cfg.HpTextFormat,
    ["精确|%", "缩写|%", "仅%", "当前/最大", "仅当前"]) | SldI("血量字号", ref cfg.HpFontSize, 6, 48) | Chk("交互", ref cfg.EnableInteraction) | Chk("菜单", ref
    cfg.EnableNativeContextMenu) | Chk("悬停mo", ref cfg.EnableMouseOverTarget) | Chk("距离", ref cfg.ShowDistance); if (k == UnitFrameKind.Target) { c |=
    Chk("ToT目标", ref cfg.ShowTargetOfTarget) | Chk("阈值刻度", ref cfg.ShowThresholdTicks); ImGui.SetNextItemWidth(100); ImGui.InputFloat("刻度%", ref _tk, 5, 10,
    "%.0f"); ImGui.SameLine(); if (ImGui.Button("加##Tk") && cfg.ThresholdTickPercents.Count < 5) { float v = Math.Clamp(MathF.Round(_tk), 2, 98); if
    (!cfg.ThresholdTickPercents.Contains(v)) { cfg.ThresholdTickPercents.Add(v); cfg.ThresholdTickPercents.Sort(); ConfigSanitizer.Bump(); c = true; } } for
    (int i = cfg.ThresholdTickPercents.Count - 1; i >= 0; i--) { ImGui.TextUnformatted($"{cfg.ThresholdTickPercents[i]:0}%"); ImGui.SameLine(); if
    (ImGui.SmallButton($"删##T{i}")) { cfg.ThresholdTickPercents.RemoveAt(i); ConfigSanitizer.Bump(); c = true; } } } if (k == UnitFrameKind.FocusTarget) c |=
    Chk("内嵌咏唱", ref cfg.ShowEmbeddedCastBar); ImGui.EndTabItem(); } ImGui.EndTabBar(); } if (c) save(); } public static void DrawPartyList(PartyListConfig cfg,
    Action save) { bool c = false; if (ImGui.BeginTabBar("PL")) { if (ImGui.BeginTabItem("布局/外观")) { c |= Chk("隐藏原版", ref cfg.HideVanillaPartyList) |
    Chk("单人显示", ref cfg.ShowSolo) | Cmb("方向", ref cfg.LayoutDirection, ["向下", "向上", "网格"]) | SldI("列数", ref cfg.GridColumns, 1, 8) | S0("行宽", ref cfg.RowWidth,
    100, 320) | S0("行高", ref cfg.RowHeight, 20, 52) | S0("行距", ref cfg.RowSpacing, 0, 16) | Pos(cfg, "_PartyList", false) | Cmb("材质", ref cfg.BarTexture,
    UiTextureLibrary.StyleLabels) | Chk("暗黑血条", ref cfg.DarkModeHealth) | Chk("职业色", ref cfg.UseJobColors) | Chk("职业图标", ref cfg.ShowJobIcon) | Cmb("图标式", ref
    cfg.JobIconStyle, JobPalette.JobIconStyleLabels) | Chk("仇恨顺位", ref cfg.ShowEnmityRank) | Chk("吸收盾", ref cfg.ShowShieldBar) | Cmb("蓝条", ref cfg.MpBarMode,
    ["耗蓝职业", "全员", "隐藏"]); ImGui.EndTabItem(); } if (ImGui.BeginTabItem("状态/咏唱")) { c |= Chk("状态图标", ref cfg.ShowStatusIcons) | Cmb("位置", ref
    cfg.StatusPosition, ["右", "左", "右下"]) | Cmb("比例", ref cfg.StatusIconStyle, ["原生盾形", "等比方框"]) | SldI("数量", ref cfg.MaxStatusIcons, 1, 6) | Chk("倒计时", ref
    cfg.ShowStatusTimers) | Chk("层数", ref cfg.ShowStatusStacks) | Chk("Tooltip", ref cfg.ShowStatusTooltips) | Chk("队友咏唱", ref cfg.ShowCastBar) | Cmb("咏唱式", ref
    cfg.CastBarStyle, ["覆盖蓝条", "右外置", "左外置", "底条切换"]) | Cmb("过滤", ref cfg.CastBarFilter, ["全部", "治/复/LB", "复/LB"]) | Cmb("血量文", ref cfg.HpTextMode, ["缩写+盾",
    "%+盾", "缺口", "隐藏"]); ImGui.EndTabItem(); } ImGui.EndTabBar(); } if (c) save(); } public static void DrawEnemyList(EnemyListConfig cfg, Action save) { bool c
    = Chk("隐藏原版", ref cfg.HideVanillaEnemyList) | Pos(cfg, "_EnemyList", false) | Cmb("方向", ref cfg.LayoutDirection, ["向下", "向上"]) | SldI("最大数", ref
    cfg.MaxEnemies, 1, 8) | S0("行宽", ref cfg.RowWidth, 120, 340) | S0("行高", ref cfg.RowHeight, 18, 44) | Cmb("材质", ref cfg.BarTexture,
    UiTextureLibrary.StyleLabels) | Chk("暗黑血条", ref cfg.DarkModeHealth) | Cmb("仇恨式", ref cfg.ThreatIndicatorStyle, ["竖条", "原生图标", "徽章色", "百分比", "隐藏"]) |
    Cmb("A~G", ref cfg.LetterStyle, ["独立槽", "前缀", "隐藏"]) | Chk("坦克反色", ref cfg.InvertEnmityForTank) | Chk("咏唱条", ref cfg.ShowCastBar) | Cmb("咏唱位", ref
    cfg.CastBarPlacement, ["下方", "右侧", "左侧"]) | Chk("状态图标", ref cfg.ShowStatusIcons) | Chk("Tooltip", ref cfg.ShowStatusTooltips); if (c) save(); } public
    static void DrawNamePlates(NamePlateConfig cfg, Action save) { bool c = Chk("仅战斗接管", ref cfg.OnlyInCombat) | Chk("敌对名牌", ref cfg.EnableEnemyPlates) |
    Chk("队友名牌", ref cfg.EnableFriendlyPartyPlates) | Chk("包含自己", ref cfg.FriendlyIncludeSelf) | Chk("隐藏原版", ref cfg.HideVanillaReplacedVisuals) | Chk("顶部夹紧",
    ref cfg.ClampTargetToScreenTop) | Chk("防重叠", ref cfg.EnableAntiOverlap) | SldI("最大数", ref cfg.MaxPlates, 4, 24) | S0("宽", ref cfg.Width, 80, 260) | S0("高",
    ref cfg.Height, 6, 28) | S0("Y偏移", ref cfg.OffsetY, -60, 60) | Chk("暗黑血条", ref cfg.DarkModeHealth) | Cmb("队友风", ref cfg.FriendlyStyle, ["纯名+细条", "常驻小条",
    "纯名", "仅图标"]) | Cmb("排版", ref cfg.LayoutStyle, ["悬浮两端", "居中经典"]) | Chk("咏唱条", ref cfg.ShowCastBar) | Chk("隐藏原生头顶咏唱", ref cfg.HideVanillaTargetCastBar) |
    Chk("隐藏原生目标栏咏唱", ref cfg.HideVanillaHudTargetCastBar) | Chk("斩杀线", ref cfg.ShowExecuteMarker) | Chk("状态图标", ref cfg.ShowStatusIcons) | Cmb("血量文", ref
    cfg.HpTextMode, ["仅%", "缩写|%", "仅缩写", "隐藏", "缩写(%)"]); if (c) save(); } }
internal sealed class GlobalEditSession(Configuration cfg, IReadOnlyList<IUiRedrawModule> mods, IPluginLog log, Action saveDisk, Action clearDef) {
    private PresetPayload? _base; private string _bN = "默认预设", _msg = ""; private readonly Stopwatch _sw = new(); private bool _err, _rest; public bool
    IsActive, HasUnsaved, Grid = true, Snap = true; public string? SelId, InspId; public Vector2? InspPos; public bool HasMsg => _msg.Length > 0 &&
    _sw.Elapsed.TotalSeconds < 3.2; public string Msg => _msg; public bool Err => _err; public Action<bool>? SetMain, SetEdit, SetInsp; public void Enter(bool
    rest = true) { if (IsActive) { SetEdit?.Invoke(true); return; } _rest = rest; _base = PresetManager.CapturePayload(cfg, PresetScopeMask.All); _bN =
    cfg.ActivePresetName; foreach (var m in mods) m.PreviewModeIndex = m.IsEnabled ? m.DefaultEditPreviewIndex : 0; SelId = InspId = null; InspPos = null;
    HasUnsaved = false; IsActive = true; SetMain?.Invoke(false); SetEdit?.Invoke(true); log.Information("[FElvUI] Edit Mode."); } public void Save() { if
    (!IsActive) return; PresetManager.SyncActivePresetFromLive(cfg); clearDef(); saveDisk(); Exit(_rest); Toast("已保存配置"); } public void Cancel(bool sil = false)
    { if (!IsActive) return; if (_base != null) PresetManager.ApplyInPlace(cfg, _base, PresetScopeMask.All); cfg.ActivePresetName = _bN; clearDef(); Exit(!sil
    && _rest); if (!sil) Toast("已取消编辑"); } public void Toggle(IUiRedrawModule m) { m.IsEnabled = !m.IsEnabled; m.PreviewModeIndex = m.IsEnabled ?
    m.DefaultEditPreviewIndex : 0; HasUnsaved = true; if (!m.IsEnabled && InspId == m.Id) CloseInsp(); } public void OpenInsp(IUiRedrawModule m, Vector2 p) {
    bool w = string.IsNullOrEmpty(InspId); SelId = InspId = m.Id; InspPos = w ? p : null; SetInsp?.Invoke(true); } public void CloseInsp() { InspId = null;
    InspPos = null; SetInsp?.Invoke(false); } public IUiRedrawModule? Find(string? id) { foreach (var m in mods) if (m.Id == id) return m; return null; } public
    void Toast(string s, bool e = false) { _msg = s; _err = e; _sw.Restart(); } private void Exit(bool res) { foreach (var m in mods) m.PreviewModeIndex = 0;
    _base = null; SelId = InspId = null; HasUnsaved = IsActive = false; SetInsp?.Invoke(false); SetEdit?.Invoke(false); if (res) SetMain?.Invoke(true); } }
internal sealed class GlobalEditOverlayWindow : Window {
    private readonly IReadOnlyList<IUiRedrawModule> _m; private readonly GlobalEditSession _s; private readonly (IUiRedrawModule M, Vector2 Mn, Vector2 Sz)[] _r
    = new (IUiRedrawModule, Vector2, Vector2)[16]; private string? _dId; private Vector2 _dMs, _dMn, _dAp; private bool _sx, _sy; private float _snX, _snY;
    public GlobalEditOverlayWindow(IReadOnlyList<IUiRedrawModule> m, GlobalEditSession s) : base("##FEGOv", ImGuiWindowFlags.NoTitleBar |
    ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoSavedSettings |
    ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoNav) { _m = m; _s = s; RespectCloseHotkey = false; } public override void PreDraw() { var v =
    ImGui.GetMainViewport(); ImGui.SetNextWindowPos(v.Pos, ImGuiCond.Always); ImGui.SetNextWindowSize(v.Size, ImGuiCond.Always);
    ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero); ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0); } public override void PostDraw() =>
    ImGui.PopStyleVar(2); public override void Draw() { if (!_s.IsActive) return; var vp = ImGui.GetMainViewport(); Vector2 o = vp.Pos, sz = vp.Size; var dl =
    ImGui.GetWindowDrawList(); if (_s.Grid) { for (float x = o.X; x < o.X + sz.X; x += 32) dl.AddLine(new(x, o.Y), new(x, o.Y + sz.Y), 0x1F38BDF8u); for (float
    y = o.Y; y < o.Y + sz.Y; y += 32) dl.AddLine(new(o.X, y), new(o.X + sz.X, y), 0x1F38BDF8u); dl.AddLine(new(o.X + sz.X * .5f, o.Y), new(o.X + sz.X * .5f, o.Y
    + sz.Y), 0x5538BDF8u, 1.2f); dl.AddLine(new(o.X, o.Y + sz.Y * .5f), new(o.X + sz.X, o.Y + sz.Y * .5f), 0x5538BDF8u, 1.2f); } int n = 0; foreach (var m in
    _m) { if (!m.IsEnabled || n >= 16) continue; if (m.SupportsHudPositionEdit && m.TryGetEditScreenRect(out var tl, out var rs)) _r[n++] = (m, o + tl, rs);
    else if (m.Id == "name_plates") { var ts = ImGui.CalcTextSize("头顶名牌 · 点击设置"); var ns = new Vector2(ts.X + 24, ts.Y + 10); _r[n++] = (m, o + new
    Vector2((sz.X - ns.X) * .5f, sz.Y * .22f), ns); } } if (!string.IsNullOrEmpty(_s.SelId) && !ImGui.GetIO().WantTextInput && !YieldArrows && _s.Find(_s.SelId)
    is { SupportsHudPositionEdit: true, IsEnabled: true } sm) { float st = ImGui.GetIO().KeyShift ? 10 : 1; Vector2 d = Vector2.Zero; if
    (ImGui.IsKeyPressed(ImGuiKey.LeftArrow, true)) d.X -= st; if (ImGui.IsKeyPressed(ImGuiKey.RightArrow, true)) d.X += st; if
    (ImGui.IsKeyPressed(ImGuiKey.UpArrow, true)) d.Y -= st; if (ImGui.IsKeyPressed(ImGuiKey.DownArrow, true)) d.Y += st; if (d != Vector2.Zero) {
    sm.ApplyEditDragDelta(d); _s.HasUnsaved = true; } } _sx = _sy = false; for (int i = 0; i < n; i++) { var (mod, mn, rs) = _r[i]; var mx = mn + rs;
    ImGui.SetCursorScreenPos(mn); ImGui.InvisibleButton($"##e{mod.Id}", rs); bool hov = ImGui.IsItemHovered(), sel = _s.SelId == mod.Id; if (hov &&
    ImGui.IsMouseClicked(ImGuiMouseButton.Right)) _s.OpenInsp(mod, new(mx.X + 14, mn.Y)); if (ImGui.IsItemActivated()) { ClearFocus(); _s.SelId = mod.Id; if
    (mod.SupportsHudPositionEdit) { if (!string.IsNullOrEmpty(_s.InspId)) _s.OpenInsp(mod, mn); _dId = mod.Id; _dMs = ImGui.GetIO().MousePos; _dMn = mn; _dAp =
    Vector2.Zero; } else _s.OpenInsp(mod, new(mx.X + 14, mn.Y)); } if (mod.SupportsHudPositionEdit && ImGui.IsItemActive() && _dId == mod.Id &&
    ImGui.IsMouseDragging(ImGuiMouseButton.Left, 0)) { var tm = _dMn + (ImGui.GetIO().MousePos - _dMs); if (_s.Snap) tm = Snap(o, sz, n, mod.Id, tm, rs); var sd
    = (tm - _dMn) - _dAp; if (MathF.Abs(sd.X) >= .5f || MathF.Abs(sd.Y) >= .5f) { var rd = new Vector2(MathF.Round(sd.X), MathF.Round(sd.Y));
    mod.ApplyEditDragDelta(rd); _dAp += rd; _s.HasUnsaved = true; } } dl.AddRectFilled(mn - new Vector2(2), mx + new Vector2(2), sel ? 0x26F59E0Bu :
    0x1438BDF8u, 4); dl.AddRect(mn - new Vector2(2), mx + new Vector2(2), sel ? 0xFFFBBF24u : hov ? 0xFF7DD3FCu : 0xCC38BDF8u, 4, ImDrawFlags.None, sel ? 2 :
    1.2f); dl.AddText(new(mn.X + 4, mn.Y - 22 < o.Y + 4 ? mx.Y + 3 : mn.Y - 19), sel ? 0xFFFEF3C7u : 0xFFE0F2FEu, mod.SupportsHudPositionEdit ? mod.DisplayName
    : "头顶名牌 · 点击设置"); } if (_sx) dl.AddLine(new(_snX, o.Y), new(_snX, o.Y + sz.Y), 0xEEFFD422u, 1.5f); if (_sy) dl.AddLine(new(o.X, _snY), new(o.X + sz.X,
    _snY), 0xEEFFD422u, 1.5f); if (_dId != null && !ImGui.IsMouseDown(ImGuiMouseButton.Left)) _dId = null; } private Vector2 Snap(Vector2 o, Vector2 vp, int n,
    string id, Vector2 c, Vector2 sz) { float x = c.X, y = c.Y, bx = 8, by = 8, cx = o.X + vp.X * .5f, cy = o.Y + vp.Y * .5f; if (MathF.Abs(cx - (x + sz.X *
    .5f)) < bx) { bx = MathF.Abs(cx - (x + sz.X * .5f)); x = cx - sz.X * .5f; _sx = true; _snX = cx; } if (MathF.Abs(cy - (y + sz.Y * .5f)) < by) { by =
    MathF.Abs(cy - (y + sz.Y * .5f)); y = cy - sz.Y * .5f; _sy = true; _snY = cy; } for (int i = 0; i < n; i++) { var (mo, om, _) = _r[i]; if (mo.Id == id)
    continue; if (MathF.Abs(om.X - x) < bx) { bx = MathF.Abs(om.X - x); x = om.X; _sx = true; _snX = om.X; } if (MathF.Abs(om.Y - y) < by) { by = MathF.Abs(om.Y
    - y); y = om.Y; _sy = true; _snY = om.Y; } } return new(x, y); } }
internal sealed class GlobalEditConsoleWindow(Configuration c, IReadOnlyList<IUiRedrawModule> m, GlobalEditSession s, PresetShareModal sh)
: StyledWindow("FElvUI##EditCon", c, ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse |
ImGuiWindowFlags.NoSavedSettings) { private bool _pos; public void ResetPos() => _pos = false; public override void PreDraw() { base.PreDraw(); if (!_pos) {
_pos = true; var vp = ImGui.GetMainViewport(); ImGui.SetNextWindowPos(new(vp.Pos.X + vp.Size.X * .5f, vp.Pos.Y + vp.Size.Y - 36), ImGuiCond.Always, new(.5f,
1)); } } public override void Draw() { RespectCloseHotkey = false; ImGui.TextColored(new Vector4(.36f, .78f, 1, 1), "编辑模式"); ImGui.SameLine();
ImGui.TextDisabled($"· {Cfg.ActivePresetName}"); if (s.HasUnsaved) { ImGui.SameLine(); ImGui.TextColored(new Vector4(.98f, .75f, .22f, 1), "未保存"); }
ImGui.SameLine(0, 12); ImGui.Checkbox("网格", ref s.Grid); ImGui.SameLine(); ImGui.Checkbox("吸附", ref s.Snap); ImGui.SameLine(); if (ImGui.SmallButton("模块"))
ImGui.OpenPopup("##EMP"); if (ImGui.BeginPopup("##EMP")) { foreach (var md in m) { bool e = md.IsEnabled; if (ImGui.Checkbox(md.DisplayName, ref e))
s.Toggle(md); } ImGui.EndPopup(); } ImGui.Separator(); var sz = new Vector2(96, ImGui.GetFrameHeight() + 6); if (ImGui.Button("保存", sz)) s.Save();
ImGui.SameLine(); if (ImGui.Button("导出", sz)) sh.OpenExport(Cfg.ActivePresetName); ImGui.SameLine(); if (ImGui.Button("导入", sz)) sh.OpenImport();
ImGui.SameLine(); if (ImGui.Button("取消", sz)) s.Cancel(); if (s.HasMsg) ImGui.TextColored(s.Err ? new Vector4(.98f, .45f, .45f, 1) : new Vector4(.45f, .92f,
.66f, 1), s.Msg); } }
internal sealed class ModuleInspectorWindow : StyledWindow {
    private readonly GlobalEditSession _s; private string? _last; public ModuleInspectorWindow(Configuration c, GlobalEditSession s) : base("模块设置##ModInsp", c)
    { _s = s; Size = new(470, 540); SizeCondition = ImGuiCond.FirstUseEver; } public override void PreDraw() { base.PreDraw(); if (_s.Find(_s.InspId) is { } m
    && _last != m.Id) { _last = m.Id; if (_s.InspPos is { } p) { _s.InspPos = null; ImGui.SetNextWindowPos(p, ImGuiCond.Always); } } } public override void
    Draw() { if (_s.Find(_s.InspId) is not { } m) { IsOpen = false; return; } ImGui.TextUnformatted(m.DisplayName); ImGui.SameLine(); bool en = m.IsEnabled; if
    (ImGui.Checkbox("启用", ref en)) _s.Toggle(m); ImGui.SameLine(); if (ImGui.SmallButton("恢复默认")) { m.ResetDefaults(); _s.HasUnsaved = true; }
    ImGui.Separator(); m.DrawSettings(); } public override void OnClose() { _last = null; _s.CloseInsp(); } }
internal sealed class PresetShareModal : StyledWindow {
    private static readonly (PresetScopeMask F, string L)[] Sc = [ (PresetScopeMask.Theme, "主题"), (PresetScopeMask.PlayerFrame, "玩家"),
    (PresetScopeMask.TargetFrame, "目标"), (PresetScopeMask.FocusFrame, "焦点"), (PresetScopeMask.PlayerCastBar, "人物咏唱"), (PresetScopeMask.TargetCastBar, "目标咏唱"),
    (PresetScopeMask.PartyList, "小队"), (PresetScopeMask.EnemyList, "仇恨"), (PresetScopeMask.NamePlates, "名牌")]; private readonly GlobalEditSession _s; private
    readonly Action _save; private bool _imp, _iPos = true; private string _eN = "", _eD = "", _eC = "", _eM = "", _iR = "", _iE = "", _iN = ""; private
    PresetScopeMask _eS = PresetScopeMask.All, _iS = PresetScopeMask.All; private PresetShareEnvelope? _dec; public PresetShareModal(Configuration c,
    GlobalEditSession s, Action sv) : base("预设分享码##PSh", c) { _s = s; _save = sv; Size = new(560, 460); SizeCondition = ImGuiCond.FirstUseEver; } public void
    OpenExport(string? n = null) { _imp = false; _eN = n ?? Cfg.ActivePresetName; _eD = _eC = _eM = ""; _eS = PresetScopeMask.All; IsOpen = true; } public void
    OpenImport() { _imp = true; _iR = _iE = ""; _dec = null; _iPos = true; IsOpen = true; } public override void Draw() { if (ImGui.Button("导出")) _imp = false;
    ImGui.SameLine(); if (ImGui.Button("导入")) _imp = true; ImGui.Separator(); if (!_imp) { ImGui.InputText("名称", ref _eN, 64); ImGui.InputText("备注", ref _eD,
    160); foreach (var (f, l) in Sc) { bool h = _eS.HasFlag(f); if (ImGui.Checkbox(l, ref h)) _eS = h ? _eS | f : _eS & ~f; ImGui.SameLine(); } ImGui.NewLine();
    bool ip = _eS.HasFlag(PresetScopeMask.ModulePositions); if (ImGui.Checkbox("包含位置", ref ip)) _eS = ip ? _eS | PresetScopeMask.ModulePositions : _eS &
    ~PresetScopeMask.ModulePositions; if (ImGui.Button("生成并复制") && (_eS & PresetScopeMask.AllStyles) != 0) { _eC = PresetShareCodec.Encode(new() { Name = _eN,
    Description = _eD, Scope = _eS, Payload = PresetManager.CapturePayload(Cfg, _eS) }); ImGui.SetClipboardText(_eC); _eM = $"已复制 ({_eC.Length} 字)"; } if
    (_eM.Length > 0) ImGui.TextUnformatted(_eM); if (_eC.Length > 0) ImGui.InputTextMultiline("##EC", ref _eC, 131072, new(-1, 130),
    ImGuiInputTextFlags.ReadOnly); return; } if (ImGui.SmallButton("从剪贴板粘贴")) { _iR = ImGui.GetClipboardText() ?? ""; Parse(); } if
    (ImGui.InputTextMultiline("##IC", ref _iR, 131072, new(-1, 100))) Parse(); if (_iE.Length > 0) { ImGui.TextColored(new Vector4(.98f, .45f, .45f, 1), _iE);
    return; } if (_dec == null) return; ImGui.TextColored(new Vector4(.45f, .92f, .66f, 1), $"校验通过：{_dec.Name}"); if
    (_dec.Scope.HasFlag(PresetScopeMask.ModulePositions)) ImGui.Checkbox("应用位置", ref _iPos); ImGui.InputText("新预设名", ref _iN, 64); var mk = (_iS &
    ~PresetScopeMask.ModulePositions) | (_iPos && _dec.Scope.HasFlag(PresetScopeMask.ModulePositions) ? PresetScopeMask.ModulePositions : 0); if
    (ImGui.Button("新建并应用")) { var cr = PresetManager.Create(Cfg, _iN, _dec.Description, PresetManager.CapturePayload(Cfg, PresetScopeMask.All));
    PresetManager.ApplyInPlace(Cfg, _dec.Payload, mk); cr.Data = PresetManager.CapturePayload(Cfg, PresetScopeMask.All); Cfg.ActivePresetName = cr.Name; if
    (_s.IsActive) _s.HasUnsaved = true; else _save(); IsOpen = false; } ImGui.SameLine(); if (ImGui.Button("覆盖当前")) { PresetManager.ApplyInPlace(Cfg,
    _dec.Payload, mk); if (_s.IsActive) _s.HasUnsaved = true; else { PresetManager.SyncActivePresetFromLive(Cfg); _save(); } IsOpen = false; } } private void
    Parse() { _dec = null; _iE = ""; if (PresetShareCodec.TryDecode(_iR, out var e, out string er) && e != null) { _dec = e; _iS = e.Scope; _iPos =
    e.Scope.HasFlag(PresetScopeMask.ModulePositions); _iN = PresetManager.UniqueName(Cfg, e.Name); } else _iE = er; } }
internal sealed class MainConfigWindow : StyledWindow {
    private static readonly (string T, string[] Ids)[] Grp = [("单位血条", ["player_frame", "target_frame", "focus_frame"]), ("咏唱条", ["player_castbar",
    "target_cast_bar"]), ("团队与战斗", ["party_list", "enemy_list", "name_plates"])]; private readonly IReadOnlyList<IUiRedrawModule> _m; private readonly
    GlobalEditSession _s; private readonly PresetShareModal _sh; private readonly LatencyTracker _lat; private readonly Action _save, _saveN; private string
    _sel = "theme", _nP = "", _rB = ""; private string? _rT, _dT; private bool _aPos = true; public MainConfigWindow(Configuration c,
    IReadOnlyList<IUiRedrawModule> m, GlobalEditSession s, PresetShareModal sh, LatencyTracker lat, Action sv, Action svN) : base("FElvUI 设置##Main", c) { _m =
    m; _s = s; _sh = sh; _lat = lat; _save = sv; _saveN = svN; Size = new(860, 600); SizeCondition = ImGuiCond.FirstUseEver; } private IUiRedrawModule?
    Find(string id) { foreach (var m in _m) if (m.Id == id) return m; return null; } public override void Draw() { if (Chk("启用 FElvUI", ref Cfg.Enabled))
    _save(); ImGui.SameLine(); ImGui.SetNextItemWidth(150); if (ImGui.BeginCombo("##TP", Cfg.ActivePresetName)) { foreach (var p in Cfg.Presets) if
    (ImGui.Selectable(p.Name, p.Name == Cfg.ActivePresetName) && p.Name != Cfg.ActivePresetName) { PresetManager.Switch(Cfg, p.Name, _aPos); _saveN(); }
    ImGui.EndCombo(); } ImGui.SameLine(); if (ImGui.Button("编辑模式")) _s.Enter(true); ImGui.SameLine(); if (ImGui.Button("导入/分享")) _sh.OpenImport();
    ImGui.SameLine(); ImGui.TextDisabled(_lat.HasSample ? $"RTT {(int)_lat.MeasuredLatencyMs}ms" : "RTT --"); ImGui.Separator(); if (ImGui.BeginChild("SB",
    new(176, 0), true)) { if (ImGui.Selectable("全局主题", _sel == "theme")) _sel = "theme"; if (ImGui.Selectable("预设管理", _sel == "presets")) _sel = "presets";
    foreach (var (t, ids) in Grp) { ImGui.Separator(); ImGui.TextDisabled(t); foreach (var id in ids) if (Find(id) is { } m &&
    ImGui.Selectable($"{(m.IsEnabled ? "● " : "○ ")}{m.DisplayName}##{id}", _sel == id)) _sel = id; } } ImGui.EndChild(); ImGui.SameLine(); if
    (ImGui.BeginChild("CT", Vector2.Zero, false)) { if (_sel == "theme") DrawTheme(); else if (_sel == "presets") DrawPresets(); else if (Find(_sel) is { } m) {
    ImGui.TextUnformatted(m.DisplayName); ImGui.SameLine(); bool en = m.IsEnabled; if (ImGui.Checkbox("启用##ME", ref en)) m.IsEnabled = en; if
    (m.PreviewModeLabels.Length > 1) { int p = m.PreviewModeIndex; ImGui.SameLine(); ImGui.SetNextItemWidth(120); if (ImGui.Combo("##MP", ref p,
    m.PreviewModeLabels, m.PreviewModeLabels.Length)) m.PreviewModeIndex = p; } ImGui.SameLine(); if (ImGui.Button("恢复默认")) m.ResetDefaults();
    ImGui.Separator(); m.DrawSettings(); } } ImGui.EndChild(); } private void DrawTheme() { bool c = Chk("过场隐藏", ref Cfg.Theme.HideInCutscenes) | Chk("现代深色界面",
    ref Cfg.Theme.UseModernSettingsStyle); if (Chk("暗黑血条", ref Cfg.Theme.DarkModeHealth)) { bool d = Cfg.Theme.DarkModeHealth; Cfg.PlayerFrame.DarkModeHealth =
    Cfg.TargetFrame.DarkModeHealth = Cfg.FocusFrame.DarkModeHealth = Cfg.PartyList.DarkModeHealth = Cfg.EnemyList.DarkModeHealth = Cfg.NamePlates.DarkModeHealth
    = d; c = true; } if (Cmb("职业色系", ref Cfg.Theme.JobColorScheme, ["标准", "莫兰迪"])) { JobPalette.ActiveScheme = Cfg.Theme.JobColorScheme; c = true; } if
    (Cmb("职业图标", ref Cfg.Theme.JobIconStyle, JobPalette.JobIconStyleLabels)) { Cfg.PartyList.JobIconStyle = Cfg.NamePlates.FriendlyJobIconStyle =
    Cfg.Theme.JobIconStyle; c = true; } if (ImGui.BeginTable("TPG", 2, ImGuiTableFlags.SizingStretchSame)) { foreach (var p in ThemePresetCatalog.Presets) {
    ImGui.TableNextColumn(); ImGui.PushID((int)p.Id); if (ImGui.BeginChild("PC", new(0, 86), true, ImGuiWindowFlags.NoScrollbar)) {
    ImGui.TextUnformatted(p.DisplayName + (Cfg.Theme.ActivePreset == p.Id ? " [当前]" : "")); ImGui.TextDisabled(p.Subtitle); if (ImGui.Button("应用")) {
    ThemePresetCatalog.ApplyPreset(Cfg, p.Id, Cfg.Theme.ApplyBorderThicknessOnPreset); c = true; } } ImGui.EndChild(); ImGui.PopID(); } ImGui.EndTable(); } c |=
    Cmb("统一材质", ref Cfg.Theme.DefaultBarTexture, UiTextureLibrary.StyleLabels); ImGui.SameLine(); if (ImGui.Button("应用到全部")) { var t =
    Cfg.Theme.DefaultBarTexture; Cfg.PlayerCastBar.BarTexture = Cfg.TargetCastBar.BarTexture = Cfg.PlayerFrame.BarTexture = Cfg.TargetFrame.BarTexture =
    Cfg.FocusFrame.BarTexture = Cfg.PartyList.BarTexture = Cfg.EnemyList.BarTexture = Cfg.NamePlates.BarTexture = t; c = true; } if (c) _save(); } private void
    DrawPresets() { if (ImGui.Button("另存为新预设")) { _nP = PresetManager.UniqueName(Cfg, $"{Cfg.ActivePresetName} 副本"); ImGui.OpenPopup("##NP"); }
    ImGui.SameLine(); if (ImGui.Button("导出")) _sh.OpenExport(Cfg.ActivePresetName); ImGui.SameLine(); if (ImGui.Button("导入")) _sh.OpenImport();
    ImGui.Checkbox("切换同步位置", ref _aPos); if (ImGui.BeginPopup("##NP")) { ImGui.InputText("名称", ref _nP, 64); if (ImGui.Button("创建")) { Cfg.ActivePresetName =
    PresetManager.Create(Cfg, _nP, "", PresetManager.CapturePayload(Cfg, PresetScopeMask.All)).Name; _saveN(); ImGui.CloseCurrentPopup(); } ImGui.EndPopup(); }
    for (int i = 0; i < Cfg.Presets.Count; i++) { var p = Cfg.Presets[i]; ImGui.PushID(i); ImGui.Separator(); if (_rT == p.Name) { ImGui.InputText("##R", ref
    _rB, 64); ImGui.SameLine(); if (ImGui.SmallButton("确定")) { PresetManager.Rename(Cfg, p.Name, _rB); _rT = null; _saveN(); } } else
    ImGui.TextUnformatted($"{p.Name}{(p.Name == Cfg.ActivePresetName ? " [当前]" : "")} · {PresetManager.CountEnabled(p.Data)}/{_m.Count}"); if (p.Name !=
    Cfg.ActivePresetName && ImGui.SmallButton("切换")) { PresetManager.Switch(Cfg, p.Name, _aPos); _saveN(); ImGui.PopID(); return; } ImGui.SameLine(); if
    (ImGui.SmallButton("覆盖")) { p.Data = PresetManager.CapturePayload(Cfg, PresetScopeMask.All); p.UpdatedAtUtc = DateTime.UtcNow; _saveN(); } ImGui.SameLine();
    if (ImGui.SmallButton("复制")) { PresetManager.Create(Cfg, $"{p.Name} 副本", p.Description, p.Data); _saveN(); ImGui.PopID(); return; } ImGui.SameLine(); if
    (ImGui.SmallButton("改名")) { _rT = p.Name; _rB = p.Name; } if (Cfg.Presets.Count > 1) { ImGui.SameLine(); if (_dT == p.Name && ImGui.SmallButton("确认删")) {
    PresetManager.Delete(Cfg, p.Name); _dT = null; _saveN(); ImGui.PopID(); return; } else if (_dT != p.Name && ImGui.SmallButton("删除")) _dT = p.Name; }
    ImGui.PopID(); } ImGui.Separator(); if (ImGui.Button("重置当前预设")) { PresetManager.ResetActive(Cfg); _saveN(); } } }
