using System;
using System.Collections.Generic;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace FElvUI.Core;

/// <summary>
/// Flicker-free vanilla addon hider backed by IAddonLifecycle (all refresh/draw hooks) and a per-frame safety pass.
/// Sets alpha to 0 and hides RootNode without altering X/Y/Scale/Width/Height so _HudLayoutScreen dragging
/// and internal updates (e.g., AddonCastBar.CastName) remain fully functional.
/// </summary>
internal sealed unsafe class VanillaAddonHider : IDisposable
{
    private static readonly AddonEvent[] HookedEvents =
    [
        AddonEvent.PostSetup,
        AddonEvent.PostShow,
        AddonEvent.PostRefresh,
        AddonEvent.PostRequestedUpdate,
        AddonEvent.PostUpdate,
        AddonEvent.PreDraw,
    ];

    private sealed class ManagedAddon
    {
        public required string Name;
        public bool ShouldHide;
        public bool WasHiddenByUs;
        public bool LifecycleRegistered;
    }

    private readonly IAddonLifecycle _lifecycle;
    private readonly IPluginLog _log;
    private readonly Dictionary<string, ManagedAddon> _addons = new(StringComparer.Ordinal);
    private bool _disposed;

    public VanillaAddonHider(IAddonLifecycle lifecycle, IPluginLog log)
    {
        _lifecycle = lifecycle;
        _log = log;
    }

    public void SetHidden(string addonName, bool shouldHide)
    {
        if (_disposed) return;

        if (!_addons.TryGetValue(addonName, out var entry))
        {
            entry = new ManagedAddon { Name = addonName };
            _addons[addonName] = entry;
            RegisterLifecycle(entry);
        }

        if (entry.ShouldHide == shouldHide) return;
        entry.ShouldHide = shouldHide;

        if (!shouldHide && entry.WasHiddenByUs)
            ApplyVisibility(entry, visible: true);
        else if (shouldHide)
            ApplyVisibility(entry, visible: false);
    }

    public void Update()
    {
        if (_disposed) return;

        foreach (var entry in _addons.Values)
        {
            if (entry.ShouldHide)
                ApplyVisibility(entry, visible: false);
            else if (entry.WasHiddenByUs)
                ApplyVisibility(entry, visible: true);
        }
    }

    private void RegisterLifecycle(ManagedAddon entry)
    {
        if (entry.LifecycleRegistered) return;
        try
        {
            foreach (var ev in HookedEvents)
                _lifecycle.RegisterListener(ev, entry.Name, OnAddonEvent);
            entry.LifecycleRegistered = true;
        }
        catch (Exception ex)
        {
            _log.Warning($"[FElvUI] Failed to register lifecycle listeners for {entry.Name}: {ex.Message}");
        }
    }

    private void OnAddonEvent(AddonEvent type, AddonArgs args)
    {
        if (_disposed) return;
        if (!_addons.TryGetValue(args.AddonName, out var entry) || !entry.ShouldHide) return;

        var addon = (AtkUnitBase*)args.Addon.Address;
        if (addon == null || addon->RootNode == null) return;

        HideAddon(addon);
        entry.WasHiddenByUs = true;
    }

    private static void HideAddon(AtkUnitBase* addon)
    {
        if (addon->Alpha != 0)
            addon->SetAlpha(0);
        if (addon->RootNode->Alpha_2 != 0)
            addon->RootNode->SetAlpha(0);
        if (addon->RootNode->IsVisible())
            addon->RootNode->ToggleVisibility(false);
    }

    private static void RestoreAddon(AtkUnitBase* addon)
    {
        addon->SetAlpha(255);
        addon->RootNode->SetAlpha(255);
        if (!addon->RootNode->IsVisible())
            addon->RootNode->ToggleVisibility(true);
    }

    private static void ApplyVisibility(ManagedAddon entry, bool visible)
    {
        var mgr = RaptureAtkUnitManager.Instance();
        if (mgr == null) return;

        var addon = mgr->GetAddonByName(entry.Name);
        if (addon == null || addon->RootNode == null) return;

        if (!visible)
        {
            HideAddon(addon);
            entry.WasHiddenByUs = true;
        }
        else
        {
            RestoreAddon(addon);
            entry.WasHiddenByUs = false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        foreach (var entry in _addons.Values)
        {
            if (entry.LifecycleRegistered)
            {
                try
                {
                    foreach (var ev in HookedEvents)
                        _lifecycle.UnregisterListener(ev, entry.Name, OnAddonEvent);
                }
                catch (Exception ex)
                {
                    _log.Warning($"[FElvUI] Unregister listener warning ({entry.Name}): {ex.Message}");
                }
                entry.LifecycleRegistered = false;
            }

            if (entry.WasHiddenByUs)
                ApplyVisibility(entry, visible: true);
        }

        _addons.Clear();
    }
}
