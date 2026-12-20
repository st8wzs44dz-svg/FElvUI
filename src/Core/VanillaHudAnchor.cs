using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Common.Math;
using Vector2 = System.Numerics.Vector2;

namespace FElvUI.Core;

internal readonly struct VanillaHudRect
{
    public readonly bool Valid;
    public readonly Vector2 TopLeftScreen;
    public readonly Vector2 CenterScreen;
    public readonly Vector2 SizeScreen;
    public readonly float AddonScale;
    public readonly bool IsHudLayoutOpen;
    public readonly bool IsSelectedInHudLayout;

    public VanillaHudRect(
        bool valid,
        Vector2 topLeftScreen,
        Vector2 centerScreen,
        Vector2 sizeScreen,
        float addonScale,
        bool isHudLayoutOpen,
        bool isSelectedInHudLayout)
    {
        Valid = valid;
        TopLeftScreen = topLeftScreen;
        CenterScreen = centerScreen;
        SizeScreen = sizeScreen;
        AddonScale = addonScale;
        IsHudLayoutOpen = isHudLayoutOpen;
        IsSelectedInHudLayout = isSelectedInHudLayout;
    }
}

/// <summary>
/// Resolves a vanilla HUD addon's live screen-space bounding box and scale,
/// tracking live drags inside FFXIV's native HUD Layout editor (_HudLayoutScreen).
/// </summary>
internal static unsafe class VanillaHudAnchor
{
    public static bool IsHudLayoutOpen()
    {
        var mgr = RaptureAtkUnitManager.Instance();
        if (mgr == null) return false;
        var hudScreen = (AddonHudLayoutScreen*)mgr->GetAddonByName("_HudLayoutScreen");
        return hudScreen != null && hudScreen->IsVisible;
    }

    public static bool IsAddonLoaded(string addonName)
    {
        var mgr = RaptureAtkUnitManager.Instance();
        if (mgr == null) return false;
        return mgr->GetAddonByName(addonName) != null;
    }

    public static VanillaHudRect Resolve(string addonName)
    {
        var mgr = RaptureAtkUnitManager.Instance();
        if (mgr == null) return default;

        var addon = mgr->GetAddonByName(addonName);
        if (addon == null) return default;

        float addonScale = addon->Scale > 0.01f ? addon->Scale : 1f;
        var hudScreen = (AddonHudLayoutScreen*)mgr->GetAddonByName("_HudLayoutScreen");
        bool hudOpen = hudScreen != null && hudScreen->IsVisible;

        if (hudOpen &&
            hudScreen->SelectedAddon != null &&
            hudScreen->SelectedAddon->SelectedAtkUnit == addon &&
            hudScreen->SelectedOverlayNode != null)
        {
            float hs = hudScreen->Scale > 0.01f ? hudScreen->Scale : 1f;
            ref var rn = ref hudScreen->SelectedOverlayNode->AtkResNode;
            float w = rn.Width * rn.ScaleX * hs;
            float h = rn.Height * rn.ScaleY * hs;
            if (w > 4f && h > 4f)
            {
                float left = hudScreen->X + rn.X * hs;
                float top = hudScreen->Y + rn.Y * hs;
                return new VanillaHudRect(
                    valid: true,
                    topLeftScreen: new Vector2(left, top),
                    centerScreen: new Vector2(left + w * 0.5f, top + h * 0.5f),
                    sizeScreen: new Vector2(w, h),
                    addonScale: addonScale,
                    isHudLayoutOpen: true,
                    isSelectedInHudLayout: true);
            }
        }

        Bounds bounds = default;
        addon->GetRootBounds(&bounds);
        if (bounds.Width > 4 && bounds.Height > 4)
        {
            return new VanillaHudRect(
                valid: true,
                topLeftScreen: new Vector2(bounds.Pos1.X, bounds.Pos1.Y),
                centerScreen: new Vector2(bounds.Center.X, bounds.Center.Y),
                sizeScreen: new Vector2(bounds.Width, bounds.Height),
                addonScale: addonScale,
                isHudLayoutOpen: hudOpen,
                isSelectedInHudLayout: false);
        }

        float fw = addon->GetScaledWidth(true);
        float fh = addon->GetScaledHeight(true);
        if ((fw <= 0f || fh <= 0f) && addon->RootNode != null)
        {
            fw = addon->RootNode->Width * addonScale;
            fh = addon->RootNode->Height * addonScale;
        }

        bool valid = fw > 1f || addon->X != 0 || addon->Y != 0;
        return new VanillaHudRect(
            valid: valid,
            topLeftScreen: new Vector2(addon->X, addon->Y),
            centerScreen: new Vector2(addon->X + fw * 0.5f, addon->Y + fh * 0.5f),
            sizeScreen: new Vector2(fw, fh),
            addonScale: addonScale,
            isHudLayoutOpen: hudOpen,
            isSelectedInHudLayout: false);
    }
}
