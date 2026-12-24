using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using FElvUI.Core;

namespace FElvUI.Ui;

internal sealed class GlobalEditOverlayWindow : Window
{
    private const float SnapThreshold = 7f;
    private const float GridStep = 32f;

    private readonly IReadOnlyList<IUiRedrawModule> _modules;
    private readonly GlobalEditSession _session;

    private string? _draggingModuleId;
    private Vector2 _dragStartMousePos;
    private Vector2 _dragStartModuleMin;
    private Vector2 _dragAppliedDelta;
    private bool _snapLineX;
    private float _snapX;
    private bool _snapLineY;
    private float _snapY;

    public GlobalEditOverlayWindow(
        IReadOnlyList<IUiRedrawModule> modules,
        GlobalEditSession session)
        : base("##FElvUIGlobalEditOverlay",
            ImGuiWindowFlags.NoTitleBar |
            ImGuiWindowFlags.NoResize |
            ImGuiWindowFlags.NoMove |
            ImGuiWindowFlags.NoScrollbar |
            ImGuiWindowFlags.NoScrollWithMouse |
            ImGuiWindowFlags.NoCollapse |
            ImGuiWindowFlags.NoBackground |
            ImGuiWindowFlags.NoSavedSettings |
            ImGuiWindowFlags.NoBringToFrontOnFocus |
            ImGuiWindowFlags.NoNav)
    {
        _modules = modules;
        _session = session;
        RespectCloseHotkey = false;
    }

    public override void PreDraw()
    {
        var vp = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(vp.Pos, ImGuiCond.Always);
        ImGui.SetNextWindowSize(vp.Size, ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
    }

    public override void PostDraw()
    {
        ImGui.PopStyleVar(2);
    }

    public override void Draw()
    {
        if (!_session.IsActive) return;

        var vp = ImGui.GetMainViewport();
        Vector2 origin = vp.Pos;
        Vector2 vpSize = vp.Size;
        var dl = ImGui.GetWindowDrawList();

        if (_session.ShowGrid)
            DrawGridAndCenter(dl, origin, vpSize);

        // Collect all enabled module rects for magnetic snapping
        var rects = new List<(IUiRedrawModule Mod, Vector2 Min, Vector2 Size)>(_modules.Count);
        foreach (var m in _modules)
        {
            if (!m.IsEnabled) continue;
            if (m.SupportsHudPositionEdit)
            {
                if (m.TryGetEditScreenRect(out var tl, out var sz))
                    rects.Add((m, origin + tl, sz));
            }
            else if (string.Equals(m.Id, "name_plates", StringComparison.Ordinal))
            {
                // Single crisp centered pill above the NamePlate preview cluster
                var tsz = ImGui.CalcTextSize("头顶名牌 · 点击设置");
                Vector2 npSz = new(tsz.X + 24f, tsz.Y + 10f);
                Vector2 npMin = origin + new Vector2(MathF.Round((vpSize.X - npSz.X) * 0.5f), MathF.Round(vpSize.Y * 0.22f));
                rects.Add((m, npMin, npSz));
            }
        }

        // Handle active drag before drawing snap guides
        HandleArrowNudge();
        _snapLineX = false;
        _snapLineY = false;

        foreach (var (mod, min, sz) in rects)
        {
            DrawModuleHandle(dl, origin, vpSize, rects, mod, min, sz);
        }

        if (_snapLineX)
            dl.AddLine(new Vector2(_snapX, origin.Y), new Vector2(_snapX, origin.Y + vpSize.Y), 0xEEFFD422u, 1.5f);
        if (_snapLineY)
            dl.AddLine(new Vector2(origin.X, _snapY), new Vector2(origin.X + vpSize.X, _snapY), 0xEEFFD422u, 1.5f);

        // Top subtle hint pill
        const string hint = "左键拖动位置 · 右键打开设置 · 方向键微调";
        var hintSz = ImGui.CalcTextSize(hint);
        float pillW = hintSz.X + 28f;
        float pillH = hintSz.Y + 10f;
        Vector2 pMin = new(origin.X + (vpSize.X - pillW) * 0.5f, origin.Y + 12f);
        Vector2 pMax = new(pMin.X + pillW, pMin.Y + pillH);
        dl.AddRectFilled(pMin, pMax, 0xD8111827u, pillH * 0.5f);
        dl.AddRect(pMin, pMax, 0x803B465Bu, pillH * 0.5f);
        dl.AddText(new Vector2(pMin.X + 14f, pMin.Y + (pillH - hintSz.Y) * 0.5f), 0xFFE2E8F0u, hint);

        // Reset dragging state if mouse released
        if (_draggingModuleId != null && !ImGui.IsMouseDown(ImGuiMouseButton.Left))
            _draggingModuleId = null;
    }

    private void DrawModuleHandle(
        ImDrawListPtr dl,
        Vector2 origin,
        Vector2 vpSize,
        List<(IUiRedrawModule Mod, Vector2 Min, Vector2 Size)> allRects,
        IUiRedrawModule mod,
        Vector2 min,
        Vector2 sz)
    {
        Vector2 max = min + sz;
        ImGui.SetCursorScreenPos(min);
        ImGui.InvisibleButton($"##edit_mod_{mod.Id}", sz);

        bool hovered = ImGui.IsItemHovered();
        bool active = ImGui.IsItemActive();
        bool selected = string.Equals(_session.SelectedModuleId, mod.Id, StringComparison.Ordinal);

        // Right-click opens module inspector
        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
        {
            _session.OpenInspector(mod, new Vector2(max.X + 14f, min.Y));
        }

        // Left-click selects; switches inspector target if open; opens inspector for non-draggable modules
        if (ImGui.IsItemActivated())
        {
            UiWidgets.ClearFocusedSlider();
            _session.SelectedModuleId = mod.Id;
            if (mod.SupportsHudPositionEdit)
            {
                if (!string.IsNullOrEmpty(_session.InspectorModuleId))
                    _session.SwitchInspectorTarget(mod);
                _draggingModuleId = mod.Id;
                _dragStartMousePos = ImGui.GetIO().MousePos;
                _dragStartModuleMin = min;
                _dragAppliedDelta = Vector2.Zero;
            }
            else
            {
                _session.OpenInspector(mod, new Vector2(max.X + 14f, min.Y));
            }
        }

        if (mod.SupportsHudPositionEdit && active && _draggingModuleId == mod.Id && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 0f))
        {
            Vector2 curMouse = ImGui.GetIO().MousePos;
            Vector2 desiredMin = _dragStartModuleMin + (curMouse - _dragStartMousePos);
            Vector2 targetMin = _session.SnapEnabled
                ? ApplyMagneticSnap(origin, vpSize, allRects, mod.Id, desiredMin, sz)
                : desiredMin;
            Vector2 desiredTotalDelta = targetMin - _dragStartModuleMin;
            Vector2 stepDelta = desiredTotalDelta - _dragAppliedDelta;

            if (MathF.Abs(stepDelta.X) >= 0.5f || MathF.Abs(stepDelta.Y) >= 0.5f)
            {
                Vector2 rounded = new(MathF.Round(stepDelta.X), MathF.Round(stepDelta.Y));
                mod.ApplyEditDragDelta(rounded);
                _dragAppliedDelta += rounded;
                _session.HasUnsavedChanges = true;
            }
        }

        if (!mod.SupportsHudPositionEdit)
        {
            const string pillText = "头顶名牌 · 点击设置";
            uint pBorder = selected ? 0xFFFBBF24u : (hovered ? 0xFF7DD3FCu : 0xCC38BDF8u);
            uint pFill = selected ? 0xEE78350Fu : (hovered ? 0xEE0C4A6Eu : 0xE60F172Au);
            dl.AddRectFilled(min, max, pFill, 6f);
            dl.AddRect(min, max, pBorder, 6f, ImDrawFlags.None, selected ? 1.8f : 1.2f);
            var tsz = ImGui.CalcTextSize(pillText);
            dl.AddText(new Vector2(min.X + (sz.X - tsz.X) * 0.5f, min.Y + (sz.Y - tsz.Y) * 0.5f), selected ? 0xFFFEF3C7u : 0xFFE0F2FEu, pillText);
            return;
        }

        uint borderCol = selected ? 0xFFFBBF24u : (hovered ? 0xFF7DD3FCu : 0xCC38BDF8u);
        uint fillCol = selected ? 0x26F59E0Bu : (hovered ? 0x1E38BDF8u : 0x1438BDF8u);
        dl.AddRectFilled(min - new Vector2(2f, 2f), max + new Vector2(2f, 2f), fillCol, 3f);
        dl.AddRect(min - new Vector2(2f, 2f), max + new Vector2(2f, 2f), borderCol, 3f, ImDrawFlags.None, selected ? 2.0f : 1.2f);

        // Compact label pill positioned above module (or below if near top edge)
        string label = selected
            ? $"{mod.DisplayName}  ({(int)(min.X - origin.X)}, {(int)(min.Y - origin.Y)})"
            : mod.DisplayName;
        var lsz = ImGui.CalcTextSize(label);
        float pillW = lsz.X + 14f;
        float pillH = lsz.Y + 6f;
        float pillY = min.Y - pillH - 3f < origin.Y + 4f ? max.Y + 3f : min.Y - pillH - 3f;
        Vector2 lpMin = new(min.X - 2f, pillY);
        Vector2 lpMax = new(lpMin.X + pillW, lpMin.Y + pillH);
        dl.AddRectFilled(lpMin, lpMax, selected ? 0xEE78350Fu : 0xE60F172Au, 4f);
        dl.AddRect(lpMin, lpMax, borderCol, 4f, ImDrawFlags.None, 1f);
        dl.AddText(new Vector2(lpMin.X + 7f, lpMin.Y + 3f), selected ? 0xFFFEF3C7u : 0xFFE0F2FEu, label);
    }

    private Vector2 ApplyMagneticSnap(
        Vector2 origin,
        Vector2 vpSize,
        List<(IUiRedrawModule Mod, Vector2 Min, Vector2 Size)> allRects,
        string movingId,
        Vector2 candidateMin,
        Vector2 sz)
    {
        float x = candidateMin.X;
        float y = candidateMin.Y;
        float bestDx = SnapThreshold + 1f;
        float bestDy = SnapThreshold + 1f;

        float centerX = origin.X + vpSize.X * 0.5f;
        float centerY = origin.Y + vpSize.Y * 0.5f;

        float dcx = centerX - (x + sz.X * 0.5f);
        if (MathF.Abs(dcx) < bestDx)
        {
            bestDx = MathF.Abs(dcx);
            x = centerX - sz.X * 0.5f;
            _snapLineX = true;
            _snapX = centerX;
        }

        float dcy = centerY - (y + sz.Y * 0.5f);
        if (MathF.Abs(dcy) < bestDy)
        {
            bestDy = MathF.Abs(dcy);
            y = centerY - sz.Y * 0.5f;
            _snapLineY = true;
            _snapY = centerY;
        }

        foreach (var (other, oMin, oSz) in allRects)
        {
            if (other.Id == movingId) continue;

            float dLeft = oMin.X - x;
            if (MathF.Abs(dLeft) < bestDx) { bestDx = MathF.Abs(dLeft); x = oMin.X; _snapLineX = true; _snapX = oMin.X; }
            float dRight = (oMin.X + oSz.X) - (x + sz.X);
            if (MathF.Abs(dRight) < bestDx) { bestDx = MathF.Abs(dRight); x = oMin.X + oSz.X - sz.X; _snapLineX = true; _snapX = oMin.X + oSz.X; }

            float dTop = oMin.Y - y;
            if (MathF.Abs(dTop) < bestDy) { bestDy = MathF.Abs(dTop); y = oMin.Y; _snapLineY = true; _snapY = oMin.Y; }
            float dBot = (oMin.Y + oSz.Y) - (y + sz.Y);
            if (MathF.Abs(dBot) < bestDy) { bestDy = MathF.Abs(dBot); y = oMin.Y + oSz.Y - sz.Y; _snapLineY = true; _snapY = oMin.Y + oSz.Y; }
        }

        return new Vector2(x, y);
    }

    private void HandleArrowNudge()
    {
        if (string.IsNullOrEmpty(_session.SelectedModuleId) || ImGui.GetIO().WantTextInput || UiWidgets.ShouldYieldArrowKeysToSlider)
            return;

        var mod = _session.FindModule(_session.SelectedModuleId);
        if (mod == null || !mod.SupportsHudPositionEdit || !mod.IsEnabled)
            return;

        float step = ImGui.GetIO().KeyShift ? 10f : 1f;
        Vector2 delta = Vector2.Zero;
        if (ImGui.IsKeyPressed(ImGuiKey.LeftArrow, true)) delta.X -= step;
        if (ImGui.IsKeyPressed(ImGuiKey.RightArrow, true)) delta.X += step;
        if (ImGui.IsKeyPressed(ImGuiKey.UpArrow, true)) delta.Y -= step;
        if (ImGui.IsKeyPressed(ImGuiKey.DownArrow, true)) delta.Y += step;

        if (delta != Vector2.Zero)
        {
            mod.ApplyEditDragDelta(delta);
            _session.HasUnsavedChanges = true;
        }
    }

    private static void DrawGridAndCenter(ImDrawListPtr dl, Vector2 origin, Vector2 size)
    {
        uint gridCol = 0x1F38BDF8u;
        for (float x = origin.X; x < origin.X + size.X; x += GridStep)
            dl.AddLine(new Vector2(x, origin.Y), new Vector2(x, origin.Y + size.Y), gridCol, 1f);
        for (float y = origin.Y; y < origin.Y + size.Y; y += GridStep)
            dl.AddLine(new Vector2(origin.X, y), new Vector2(origin.X + size.X, y), gridCol, 1f);

        float cx = origin.X + size.X * 0.5f;
        float cy = origin.Y + size.Y * 0.5f;
        dl.AddLine(new Vector2(cx, origin.Y), new Vector2(cx, origin.Y + size.Y), 0x5538BDF8u, 1.2f);
        dl.AddLine(new Vector2(origin.X, cy), new Vector2(origin.X + size.X, cy), 0x5538BDF8u, 1.2f);
    }
}
