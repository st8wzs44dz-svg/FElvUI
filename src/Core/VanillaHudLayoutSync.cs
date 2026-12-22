using System;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace FElvUI.Core;

/// <summary>
/// One-time safety rescue helper ONLY. FElvUI does NOT modify FFXIV's native AddonConfig during
/// normal editing, saving, preset switching, or share-code imports.
/// </summary>
internal static unsafe class VanillaHudLayoutSync
{
    private static readonly (string Name, float SafePctX, float SafePctY)[] ManagedAddons =
    [
        ("_CastBar",              50.0f, 71.5f),
        ("_ParameterWidget",      44.844f, 78.287f),
        ("_TargetInfo",           50.0f, 22.0f),
        ("_TargetInfoMainTarget", 56.380f, 83.657f),
        ("_TargetInfoCastBar",    50.0f, 28.0f),
        ("_FocusTargetInfo",      74.0f, 44.0f),
        ("_PartyList",            12.0f, 32.0f),
        ("_EnemyList",            12.0f, 60.0f),
    ];

    /// <summary>
    /// Restores any native HUD entry that was pushed strictly outside [0%, 100%]
    /// (for example by an earlier buggy pixel-vs-percent write). Leaves healthy entries untouched.
    /// </summary>
    public static int RescueOutOfBoundsVanillaEntries(IPluginLog log)
    {
        var ac = AddonConfig.Instance();
        if (ac == null || !ac->IsLoaded || ac->ActiveDataSet == null)
            return 0;

        int layoutIdx = ac->ActiveDataSet->CurrentHudLayout;
        int rescued = 0;

        foreach (var (name, safeX, safeY) in ManagedAddons)
        {
            var entry = VanillaHudAnchor.FindConfigEntryReadOnly(ac, name, layoutIdx);
            if (entry == null || !entry->HasValue) continue;

            if (entry->X < 0f || entry->X > 100f || entry->Y < 0f || entry->Y > 100f)
            {
                float oldX = entry->X;
                float oldY = entry->Y;
                entry->X = (entry->X < 0f || entry->X > 100f) ? safeX : entry->X;
                entry->Y = (entry->Y < 0f || entry->Y > 100f) ? safeY : entry->Y;
                rescued++;
                log.Information($"[FElvUI] Rescued out-of-bounds vanilla HUD entry {name}: ({oldX:F3},{oldY:F3})% -> ({entry->X:F3},{entry->Y:F3})%.");
            }
        }

        if (rescued > 0)
        {
            try
            {
                ac->HasChanges = true;
                ac->ApplyHudLayout();
                ac->SaveFile(true);
                log.Information($"[FElvUI] Saved rescued vanilla HUD entries ({rescued}) to ADDON.DAT.");
            }
            catch (Exception ex)
            {
                log.Error(ex, "[FElvUI] Failed to save rescued vanilla HUD entries.");
            }
        }

        return rescued;
    }
}
