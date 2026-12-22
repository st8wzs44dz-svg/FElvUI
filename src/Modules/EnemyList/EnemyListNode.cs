using System;
using System.Numerics;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Overlay.UiOverlay;

namespace FElvUI.Modules.EnemyList;

/// <summary>
/// Container OverlayNode holding 8 pre-allocated EnemyListRowNodes, top-left anchored to
/// FFXIV's native _EnemyList addon with dynamic row heights for expanding enemy castbars.
/// </summary>
internal sealed unsafe class EnemyListNode : OverlayNode
{
    private readonly EnemyListConfig _cfg;
    private readonly IPluginLog _log;
    private readonly EnemyListRowNode[] _rows = new EnemyListRowNode[EnemyListSnapshot.MaxEnemies];

    private OverlayLayer _overlayLayer;
    private bool _lastAllowPluginDrag;
    private bool _collisionSyncedOnce;
    private bool _loggedFirstAnchor;
    private bool _lastLoggedHudOpen;

    public override OverlayLayer OverlayLayer => _overlayLayer;
    public override bool HideWithNativeUi => true;

    public void SetOverlayLayer(OverlayLayer layer)
    {
        _overlayLayer = layer;
        _collisionSyncedOnce = false;
    }

    public EnemyListNode(
        EnemyListConfig cfg,
        UiTextureLibrary textures,
        Action saveConfig,
        IPluginLog log)
    {
        _cfg = cfg;
        _log = log;
        _overlayLayer = PlayerCastBarNode.ToOverlayLayer(cfg.OverlayLayer);

        Position = new Vector2(MathF.Round(cfg.X), MathF.Round(cfg.Y));
        Size = new Vector2(MathF.Round(cfg.RowWidth), MathF.Round(cfg.RowHeight * 4 + cfg.RowSpacing * 3));
        VanillaHudAnchor.SetOverlayVisible(this, false);

        for (int i = 0; i < EnemyListSnapshot.MaxEnemies; i++)
        {
            var row = new EnemyListRowNode(cfg, textures, log);
            row.AttachNode(this, NodePosition.AsLastChild);
            _rows[i] = row;
        }

        EnableMoving = false;
        RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        OnMoveComplete = node =>
        {
            _cfg.X = MathF.Round(node.X);
            _cfg.Y = MathF.Round(node.Y);
            saveConfig();
        };
    }

    protected override void OnUpdate()
    {
        // Driven explicitly by EnemyListModule.
    }

    public void ApplySnapshot(EnemyListSnapshot snap, bool unlockDragging, in VanillaHudRect vanillaAnchor, bool isGlobalEditMode = false)
    {
        bool anchoredMode = _cfg.AnchorToVanillaHud && vanillaAnchor.Valid;
        bool allowPluginDrag = unlockDragging && !anchoredMode && !isGlobalEditMode;
        bool disableRowCollision = isGlobalEditMode || allowPluginDrag || (vanillaAnchor.IsHudLayoutOpen && anchoredMode);

        bool anyCollisionChanged = false;
        if (allowPluginDrag != _lastAllowPluginDrag)
        {
            _lastAllowPluginDrag = allowPluginDrag;
            anyCollisionChanged = true;
            EnableMoving = allowPluginDrag;
            if (allowPluginDrag)
                AddNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
            else
                RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        }

        if (!snap.Visible || snap.Count <= 0)
        {
            for (int i = 0; i < EnemyListSnapshot.MaxEnemies; i++)
                _rows[i].HideRow();
            VanillaHudAnchor.SetOverlayVisible(this, false);
            return;
        }

        VanillaHudAnchor.SetOverlayVisible(this, true);

        float parentScale = GetParentScreenScale();
        float scale;
        if (anchoredMode)
        {
            float baseScale = _cfg.FollowVanillaHudScale ? (vanillaAnchor.AddonScale / parentScale) : 1f;
            scale = Math.Clamp(baseScale * (_cfg.Scale <= 0.01f ? 1f : _cfg.Scale), 0.40f, 3.00f);
        }
        else
        {
            float baseScale = _cfg.FollowVanillaHudScale
                ? (VanillaHudAnchor.GetGlobalUiScale() / parentScale)
                : 1f;
            scale = Math.Clamp(baseScale * (_cfg.Scale <= 0.01f ? 1f : _cfg.Scale), 0.40f, 3.00f);
        }

        float rowW = MathF.Max(100f, MathF.Round(_cfg.RowWidth * scale));
        float rowGap = MathF.Round(Math.Clamp(_cfg.RowSpacing, 0f, 24f) * scale);
        int count = Math.Clamp(snap.Count, 1, EnemyListSnapshot.MaxEnemies);

        // First pass: lay out rows with dynamic castbar heights so no row overlaps.
        float cursorY = 0f;
        float totalH = 0f;
        if (_cfg.LayoutDirection == EnemyLayoutDirection.VerticalUp)
        {
            float baseRowH = MathF.Max(18f, MathF.Round(_cfg.RowHeight * scale));
            float border = MathF.Round(Math.Clamp(_cfg.BorderThickness, 0f, 3f) * scale);
            float castH = MathF.Max(10f, MathF.Round(Math.Clamp(_cfg.CastBarHeight, 10f, 26f) * scale));
            bool belowMode = _cfg.CastBarPlacement == EnemyCastBarPlacement.BelowBar;
            for (int i = 0; i < count; i++)
            {
                bool hasCast = belowMode && _cfg.ShowCastBar && snap.Enemies[i].IsCasting;
                totalH += baseRowH + (hasCast ? castH + MathF.Max(1f, border) : 0f);
                if (i < count - 1) totalH += rowGap;
            }
            cursorY = totalH;
        }

        for (int i = 0; i < EnemyListSnapshot.MaxEnemies; i++)
        {
            if (i >= count)
            {
                _rows[i].HideRow();
                continue;
            }

            if (_cfg.LayoutDirection == EnemyLayoutDirection.VerticalUp)
            {
                bool hasCast = _cfg.CastBarPlacement == EnemyCastBarPlacement.BelowBar && _cfg.ShowCastBar && snap.Enemies[i].IsCasting;
                float baseRowH = MathF.Max(18f, MathF.Round(_cfg.RowHeight * scale));
                float border = MathF.Round(Math.Clamp(_cfg.BorderThickness, 0f, 3f) * scale);
                float castH = MathF.Max(10f, MathF.Round(Math.Clamp(_cfg.CastBarHeight, 10f, 26f) * scale));
                float estH = baseRowH + (hasCast ? castH + MathF.Max(1f, border) : 0f);
                cursorY -= estH;
                anyCollisionChanged |= _rows[i].UpdateRow(snap.Enemies[i], new Vector2(0f, cursorY), scale, snap.PulsePhase, disableRowCollision, out _);
                cursorY -= rowGap;
            }
            else
            {
                anyCollisionChanged |= _rows[i].UpdateRow(snap.Enemies[i], new Vector2(0f, cursorY), scale, snap.PulsePhase, disableRowCollision, out float actualH);
                cursorY += actualH + (i < count - 1 ? rowGap : 0f);
                totalH = cursorY;
            }
        }

        Size = new Vector2(rowW, MathF.Max(16f, totalH));

        if (anchoredMode)
        {
            float px = MathF.Round(vanillaAnchor.TopLeftScreen.X / parentScale + _cfg.OffsetX * scale);
            float py = MathF.Round(vanillaAnchor.TopLeftScreen.Y / parentScale + _cfg.OffsetY * scale);
            Position = new Vector2(px, py);

            if (!_loggedFirstAnchor || vanillaAnchor.IsHudLayoutOpen != _lastLoggedHudOpen)
            {
                _loggedFirstAnchor = true;
                _lastLoggedHudOpen = vanillaAnchor.IsHudLayoutOpen;
                _log.Information(
                    $"[FElvUI] EnemyList anchored to _EnemyList topLeft=({vanillaAnchor.TopLeftScreen.X:0.#},{vanillaAnchor.TopLeftScreen.Y:0.#}) " +
                    $"addonScale={vanillaAnchor.AddonScale:0.##} parentScale={parentScale:0.##} effectiveScale={scale:0.##} " +
                    $"hudOpen={vanillaAnchor.IsHudLayoutOpen} -> pos=({px:0},{py:0}) size=({rowW:0},{totalH:0})");
            }
        }
        else if (!allowPluginDrag)
        {
            VanillaHudAnchor.GetViewportSize(out float vpW, out float vpH);
            Position = new Vector2(
                MathF.Round((_cfg.NormX * vpW) / parentScale),
                MathF.Round((_cfg.NormY * vpH) / parentScale));
        }

        SyncCollisionNodeListIfNeeded(anyCollisionChanged);
    }

    private void SyncCollisionNodeListIfNeeded(bool forceRebuild)
    {
        if (_collisionSyncedOnce && !forceRebuild) return;

        AtkResNode* rootRes = this;
        if (rootRes == null) return;

        var mgr = RaptureAtkUnitManager.Instance();
        var addon = mgr != null ? mgr->GetAddonByNode(rootRes) : null;
        if (addon == null) return;

        addon->UpdateCollisionNodeList(false);

        if (!_collisionSyncedOnce)
        {
            _collisionSyncedOnce = true;
            int matched = 0;
            for (int i = 0; i < EnemyListSnapshot.MaxEnemies; i++)
                matched += _rows[i].CountStatusIconsInCollisionList(addon);

            int totalSlots = EnemyListSnapshot.MaxEnemies * EnemyEntrySnapshot.MaxStatuses;
            _log.Information(
                $"[FElvUI] EnemyList collision synced: addon={addon->NameString} id={addon->Id} " +
                $"totalCollision={addon->CollisionNodeListCount} statusIconsInList={matched}/{totalSlots}");
        }
    }

    private float GetParentScreenScale()
    {
        float s = 1f;
        AtkResNode* rn = this;
        if (rn == null) return 1f;
        var p = rn->ParentNode;
        int guard = 0;
        while (p != null && guard++ < 16)
        {
            if (p->ScaleX > 0.01f)
                s *= p->ScaleX;
            p = p->ParentNode;
        }
        return s > 0.01f ? s : 1f;
    }
}
