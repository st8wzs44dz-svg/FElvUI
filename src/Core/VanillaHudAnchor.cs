using System;
using System.Numerics;
using System.Text;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Common.Math;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Overlay.UiOverlay;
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
/// Read-only helper for viewport dimensions, global UI scale, and optional one-time
/// alignment to vanilla HUD coordinates. Never writes to FFXIV's native AddonConfig.
/// </summary>
internal static unsafe class VanillaHudAnchor
{
    private const int EntriesPerHudLayout = 112;

    public static void GetViewportSize(out float vpW, out float vpH)
    {
        var device = Device.Instance();
        vpW = device != null && device->Width > 0 ? device->Width : 1920f;
        vpH = device != null && device->Height > 0 ? device->Height : 1080f;
    }

    public static float GetGlobalUiScale()
    {
        float s = AtkUnitBase.GetGlobalUIScale();
        return s > 0.01f ? Math.Clamp(s, 0.5f, 3.0f) : 1f;
    }

    public static void SetOverlayVisible(OverlayNode? node, bool visible)
    {
        if (node == null) return;
        node.IsVisible = visible;
        AtkResNode* rn = node;
        if (rn != null && rn->IsVisible() != visible)
            rn->ToggleVisibility(visible);
    }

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

        // Only trust GetRootBounds when the addon is visible; hidden addons can report (0,0) bounds.
        if (addon->IsVisible)
        {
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

    public static VanillaHudRect ResolveNode(string addonName, uint nodeId)
    {
        var mgr = RaptureAtkUnitManager.Instance();
        if (mgr == null) return default;

        var addon = mgr->GetAddonByName(addonName);
        if (addon == null || !addon->IsVisible) return default;

        var node = addon->GetNodeById(nodeId);
        if (node == null) return default;

        float scale = addon->Scale > 0.01f ? addon->Scale : 1f;
        float w = node->Width * node->ScaleX * scale;
        float h = node->Height * node->ScaleY * scale;
        if (w <= 4f || h <= 4f) return default;

        var hudScreen = (AddonHudLayoutScreen*)mgr->GetAddonByName("_HudLayoutScreen");
        bool hudOpen = hudScreen != null && hudScreen->IsVisible;
        float left = addon->X + node->X * scale;
        float top = addon->Y + node->Y * scale;

        return new VanillaHudRect(
            valid: true,
            topLeftScreen: new Vector2(left, top),
            centerScreen: new Vector2(left + w * 0.5f, top + h * 0.5f),
            sizeScreen: new Vector2(w, h),
            addonScale: scale,
            isHudLayoutOpen: hudOpen,
            isSelectedInHudLayout: false);
    }

    public static bool TryReadVanillaNormalizedPosition(string addonName, bool useCenter, out float normX, out float normY)
    {
        normX = 0.5f;
        normY = 0.5f;
        GetViewportSize(out float vpW, out float vpH);
        float safeVpW = MathF.Max(1f, vpW);
        float safeVpH = MathF.Max(1f, vpH);

        // Prefer live/resolved addon position when valid and inside viewport
        var rect = Resolve(addonName);
        if (rect.Valid)
        {
            var pt = useCenter ? rect.CenterScreen : rect.TopLeftScreen;
            float nx = pt.X / safeVpW;
            float ny = pt.Y / safeVpH;
            if (nx >= 0.01f && nx <= 0.99f && ny >= 0.01f && ny <= 0.99f)
            {
                normX = Math.Clamp(nx, 0.02f, 0.98f);
                normY = Math.Clamp(ny, 0.02f, 0.98f);
                return true;
            }
        }

        // Fallback: read-only AddonConfig percentage (0..100%)
        var ac = AddonConfig.Instance();
        if (ac != null && ac->IsLoaded && ac->ActiveDataSet != null)
        {
            int layoutIdx = ac->ActiveDataSet->CurrentHudLayout;
            var entry = FindConfigEntryReadOnly(ac, addonName, layoutIdx);
            if (entry != null && entry->HasValue && entry->X is >= 1f and <= 99f && entry->Y is >= 1f and <= 99f)
            {
                normX = Math.Clamp(entry->X / 100f, 0.02f, 0.98f);
                normY = Math.Clamp(entry->Y / 100f, 0.02f, 0.98f);
                return true;
            }
        }

        return false;
    }

    public static bool TryGetOverlayScreenRect(OverlayNode? node, out Vector2 topLeftScreen, out Vector2 sizeScreen)
    {
        topLeftScreen = Vector2.Zero;
        sizeScreen = Vector2.Zero;
        if (node == null) return false;

        AtkResNode* rn = node;
        if (rn == null || !rn->IsVisible()) return false;

        float parentScale = 1f;
        var p = rn->ParentNode;
        int guard = 0;
        while (p != null && guard++ < 16)
        {
            if (p->ScaleX > 0.01f)
                parentScale *= p->ScaleX;
            p = p->ParentNode;
        }

        float sx = rn->ScaleX > 0.01f ? rn->ScaleX : 1f;
        float sy = rn->ScaleY > 0.01f ? rn->ScaleY : 1f;
        float w = rn->Width * sx * parentScale;
        float h = rn->Height * sy * parentScale;
        if (w < 8f || h < 6f) return false;

        topLeftScreen = new Vector2(rn->X * parentScale, rn->Y * parentScale);
        sizeScreen = new Vector2(w, h);
        return true;
    }

    internal static AddonConfigEntry* FindConfigEntryReadOnly(AddonConfig* ac, string addonName, int layoutIdx)
    {
        if (ac == null || !ac->IsLoaded) return null;

        if (ac->ActiveDataSet != null && layoutIdx is >= 0 and < 4)
        {
            uint hash = ComputeAddonNameHash(addonName);
            var hudEntries = ac->ActiveDataSet->HudLayoutConfigEntries;
            int start = layoutIdx * EntriesPerHudLayout;
            int end = Math.Min(start + EntriesPerHudLayout, hudEntries.Length);
            for (int i = start; i < end; i++)
            {
                if (hudEntries[i].AddonNameHash == hash)
                    return (AddonConfigEntry*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref hudEntries[i]);
            }
        }

        return ac->GetConfigEntryByAddonName(addonName);
    }

    internal static uint ComputeAddonNameHash(string addonName)
    {
        var bytes = Encoding.UTF8.GetBytes($"{addonName}_a");
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in bytes)
        {
            crc ^= b;
            for (int j = 0; j < 8; j++)
            {
                crc = (crc & 1u) != 0 ? (crc >> 1) ^ 0xEDB88320u : (crc >> 1);
            }
        }
        return ~crc;
    }
}
