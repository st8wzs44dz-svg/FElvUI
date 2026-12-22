using System;
using System.Numerics;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Overlay.UiOverlay;
using KtkContextMenu = KamiToolKit.ContextMenu.ContextMenu;

namespace FElvUI.Modules.PartyList;

/// <summary>
/// Container OverlayNode holding 8 pre-allocated PartyListRowNodes arranged in vertical or grid layouts,
/// top-left anchored to FFXIV's native _PartyList addon so slot 1 never jumps when party size changes.
/// </summary>
internal sealed unsafe class PartyListNode : OverlayNode
{
    private readonly PartyListConfig _cfg;
    private readonly IPluginLog _log;
    private readonly PartyListRowNode[] _rows = new PartyListRowNode[PartyListSnapshot.MaxMembers];
    private readonly KtkContextMenu _playerMenu;

    private GameObject* _pendingMenuObj;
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

    public PartyListNode(
        PartyListConfig cfg,
        UiTextureLibrary textures,
        Action saveConfig,
        Action openSettings,
        IPluginLog log)
    {
        _cfg = cfg;
        _log = log;
        _overlayLayer = PlayerCastBarNode.ToOverlayLayer(cfg.OverlayLayer);

        Position = new Vector2(MathF.Round(cfg.X), MathF.Round(cfg.Y));
        Size = new Vector2(MathF.Round(cfg.RowWidth), MathF.Round(cfg.RowHeight * 4 + cfg.RowSpacing * 3));
        VanillaHudAnchor.SetOverlayVisible(this, false);

        _playerMenu = new KtkContextMenu();
        _playerMenu.AddItem("选中自己", () =>
        {
            if (_pendingMenuObj != null)
            {
                var ts = TargetSystem.Instance();
                if (ts != null) ts->SetHardTarget(_pendingMenuObj, false, false, 0);
            }
        });
        _playerMenu.AddItem("冒险者铭牌", () =>
        {
            if (_pendingMenuObj != null)
            {
                var card = AgentCharaCard.Instance();
                if (card != null) card->OpenCharaCard(_pendingMenuObj);
            }
        });
        _playerMenu.AddItem("设为焦点目标", () =>
        {
            if (_pendingMenuObj != null)
            {
                var ts = TargetSystem.Instance();
                if (ts != null) ts->SetFocusTargetByObjectId(_pendingMenuObj->GetGameObjectId());
            }
        });
        _playerMenu.AddItem("FElvUI 设置", openSettings);

        Action<nint> openSelfMenu = objPtr =>
        {
            _pendingMenuObj = (GameObject*)objPtr;
            _playerMenu.Open();
        };

        for (int i = 0; i < PartyListSnapshot.MaxMembers; i++)
        {
            var row = new PartyListRowNode(cfg, textures, openSelfMenu, log);
            row.AttachNode(this, NodePosition.AsLastChild);
            _rows[i] = row;
        }

        // Root node stays click-through unless free-drag mode is active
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
        // Driven explicitly by PartyListModule.
    }

    public void ApplySnapshot(PartyListSnapshot snap, bool unlockDragging, in VanillaHudRect vanillaAnchor, bool isGlobalEditMode = false)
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
            for (int i = 0; i < PartyListSnapshot.MaxMembers; i++)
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

        float rowW = MathF.Max(90f, MathF.Round(_cfg.RowWidth * scale));
        float rowH = MathF.Max(18f, MathF.Round(_cfg.RowHeight * scale));
        float rowGap = MathF.Round(Math.Clamp(_cfg.RowSpacing, 0f, 24f) * scale);
        float colGap = MathF.Round(Math.Clamp(_cfg.ColumnSpacing, 0f, 24f) * scale);

        int count = Math.Clamp(snap.Count, 1, PartyListSnapshot.MaxMembers);
        int cols = _cfg.LayoutDirection == PartyLayoutDirection.GridHorizontal
            ? Math.Clamp(_cfg.GridColumns, 1, 8)
            : 1;
        int rowCount = (count + cols - 1) / cols;

        float totalW = cols * rowW + (cols - 1) * colGap;
        float totalH = rowCount * rowH + (rowCount - 1) * rowGap;
        Size = new Vector2(totalW, totalH);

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
                    $"[FElvUI] PartyList anchored to _PartyList topLeft=({vanillaAnchor.TopLeftScreen.X:0.#},{vanillaAnchor.TopLeftScreen.Y:0.#}) " +
                    $"addonScale={vanillaAnchor.AddonScale:0.##} parentScale={parentScale:0.##} effectiveScale={scale:0.##} " +
                    $"hudOpen={vanillaAnchor.IsHudLayoutOpen} -> pos=({px:0},{py:0}) size=({totalW:0},{totalH:0})");
            }
        }
        else if (!allowPluginDrag)
        {
            VanillaHudAnchor.GetViewportSize(out float vpW, out float vpH);
            Position = new Vector2(
                MathF.Round((_cfg.NormX * vpW) / parentScale),
                MathF.Round((_cfg.NormY * vpH) / parentScale));
        }

        for (int i = 0; i < PartyListSnapshot.MaxMembers; i++)
        {
            if (i >= count)
            {
                _rows[i].HideRow();
                continue;
            }

            float rx, ry;
            if (_cfg.LayoutDirection == PartyLayoutDirection.GridHorizontal)
            {
                int col = i % cols;
                int row = i / cols;
                rx = col * (rowW + colGap);
                ry = row * (rowH + rowGap);
            }
            else if (_cfg.LayoutDirection == PartyLayoutDirection.VerticalUp)
            {
                rx = 0f;
                ry = (count - 1 - i) * (rowH + rowGap);
            }
            else
            {
                rx = 0f;
                ry = i * (rowH + rowGap);
            }

            anyCollisionChanged |= _rows[i].UpdateRow(snap.Members[i], new Vector2(rx, ry), scale, disableRowCollision);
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
            for (int i = 0; i < PartyListSnapshot.MaxMembers; i++)
                matched += _rows[i].CountStatusIconsInCollisionList(addon);

            int totalSlots = PartyListSnapshot.MaxMembers * PartyMemberSnapshot.MaxStatuses;
            _log.Information(
                $"[FElvUI] PartyList collision synced: addon={addon->NameString} id={addon->Id} " +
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

    protected override void Dispose(bool disposing, bool isNativeDestructor)
    {
        _playerMenu.Dispose();
        base.Dispose(disposing, isNativeDestructor);
    }
}
