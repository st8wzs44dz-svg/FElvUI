using System;
using System.Numerics;
using FElvUI.Core;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Overlay.UiOverlay;

namespace FElvUI.Modules.NamePlates;

/// <summary>
/// Full-viewport container OverlayNode pinned to OverlayLayer.Background (DepthLayer 1),
/// sitting cleanly above the 3D scene and strictly below all native HUD panels and windows.
/// Holds a pre-allocated pool of 24 collision-free NamePlateCardNodes.
/// </summary>
internal sealed unsafe class NamePlateOverlayNode : OverlayNode
{
    private readonly NamePlateConfig _cfg;
    private readonly NamePlateCardNode[] _cards = new NamePlateCardNode[NamePlateFrameSnapshot.MaxPlates];

    public override OverlayLayer OverlayLayer => OverlayLayer.Background;
    public override bool HideWithNativeUi => true;

    public NamePlateOverlayNode(NamePlateConfig cfg, UiTextureLibrary textures)
    {
        _cfg = cfg;
        Position = Vector2.Zero;
        Size = Vector2.Zero;
        VanillaHudAnchor.SetOverlayVisible(this, false);
        EnableMoving = false;
        RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);

        for (int i = 0; i < NamePlateFrameSnapshot.MaxPlates; i++)
        {
            var card = new NamePlateCardNode(cfg, textures);
            card.AttachNode(this, NodePosition.AsLastChild);
            _cards[i] = card;
        }
    }

    protected override void OnUpdate()
    {
        // Driven explicitly by NamePlateModule.
    }

    public void ApplySnapshot(NamePlateFrameSnapshot snap)
    {
        if (!snap.Visible || snap.Count <= 0)
        {
            for (int i = 0; i < NamePlateFrameSnapshot.MaxPlates; i++)
                _cards[i].HideCard();
            VanillaHudAnchor.SetOverlayVisible(this, false);
            return;
        }

        VanillaHudAnchor.SetOverlayVisible(this, true);
        float parentScale = GetParentScreenScale();
        float invScale = parentScale > 0.01f ? (1f / parentScale) : 1f;
        float offsetY = _cfg.OffsetY;
        int count = Math.Clamp(snap.Count, 0, NamePlateFrameSnapshot.MaxPlates);

        for (int i = 0; i < count; i++)
        {
            var e = snap.Plates[i];
            float localX = e.ScreenX * invScale;
            float localY = (e.ScreenY + offsetY) * invScale;
            _cards[i].UpdateCard(e, localX, localY, parentScale, snap.PulsePhase);
        }

        for (int i = count; i < NamePlateFrameSnapshot.MaxPlates; i++)
            _cards[i].HideCard();
    }

    public void HideAll()
    {
        for (int i = 0; i < NamePlateFrameSnapshot.MaxPlates; i++)
            _cards[i].HideCard();
        VanillaHudAnchor.SetOverlayVisible(this, false);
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
