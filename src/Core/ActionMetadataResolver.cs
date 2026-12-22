using System;
using System.Collections.Generic;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using Lumina.Text;
using ActionSheet = Lumina.Excel.Sheets.Action;
using StatusSheet = Lumina.Excel.Sheets.Status;

namespace FElvUI.Core;

internal enum PartyCastKind
{
    Normal = 0,
    HealOrSupport = 1,
    Raise = 2,
    LimitBreak = 3,
}

internal readonly record struct ActionMetadata(
    string Name,
    uint IconId,
    PartyCastKind CastKind = PartyCastKind.Normal);

internal readonly record struct StatusDetail(
    string Name,
    string Description,
    uint IconId,
    byte MaxStacks,
    bool CanDispel,
    byte StatusCategory,
    byte PartyListPriority,
    byte[] TooltipBytes);

/// <summary>
/// Cached Lumina metadata resolver for actions, items, mounts, minions, ornaments, craft actions, and statuses.
/// Falls back to reading vanilla AddonCastBar.CastName for event/chest/teleport/quest interactions.
/// </summary>
internal sealed unsafe class ActionMetadataResolver
{
    private readonly ExcelSheet<ActionSheet>? _actionSheet;
    private readonly ExcelSheet<Item>? _itemSheet;
    private readonly ExcelSheet<EventItem>? _eventItemSheet;
    private readonly ExcelSheet<GeneralAction>? _generalActionSheet;
    private readonly ExcelSheet<Mount>? _mountSheet;
    private readonly ExcelSheet<Companion>? _companionSheet;
    private readonly ExcelSheet<Ornament>? _ornamentSheet;
    private readonly ExcelSheet<CraftAction>? _craftActionSheet;
    private readonly ExcelSheet<StatusSheet>? _statusSheet;

    private readonly Dictionary<(ActionType, uint), ActionMetadata> _actionCache = new();
    private readonly Dictionary<uint, StatusDetail> _statusDetailCache = new();

    public ActionMetadataResolver(IDataManager dataManager)
    {
        _actionSheet        = dataManager.GetExcelSheet<ActionSheet>();
        _itemSheet          = dataManager.GetExcelSheet<Item>();
        _eventItemSheet     = dataManager.GetExcelSheet<EventItem>();
        _generalActionSheet = dataManager.GetExcelSheet<GeneralAction>();
        _mountSheet         = dataManager.GetExcelSheet<Mount>();
        _companionSheet     = dataManager.GetExcelSheet<Companion>();
        _ornamentSheet      = dataManager.GetExcelSheet<Ornament>();
        _craftActionSheet   = dataManager.GetExcelSheet<CraftAction>();
        _statusSheet        = dataManager.GetExcelSheet<StatusSheet>();
    }

    public ActionMetadata ResolveAction(ActionType actionType, uint actionId)
    {
        var key = (actionType, actionId);
        if (_actionCache.TryGetValue(key, out var cached))
            return cached;

        var meta = LookupAction(actionType, actionId);
        if (_actionCache.Count > 2048)
            _actionCache.Clear();
        _actionCache[key] = meta;
        return meta;
    }

    public ActionMetadata ResolveStatus(uint statusId)
    {
        var detail = ResolveStatusDetail(statusId);
        return new ActionMetadata(detail.Name, detail.IconId);
    }

    public StatusDetail ResolveStatusDetail(uint statusId)
    {
        if (_statusDetailCache.TryGetValue(statusId, out var cached))
            return cached;

        StatusDetail detail;
        if (_statusSheet != null && _statusSheet.TryGetRow(statusId, out var row))
        {
            string name = row.Name.ExtractText();
            string desc = row.Description.ExtractText();
            bool canDispel = row.CanDispel;
            detail = new StatusDetail(
                Name: name,
                Description: desc,
                IconId: row.Icon,
                MaxStacks: row.MaxStacks,
                CanDispel: canDispel,
                StatusCategory: row.StatusCategory,
                PartyListPriority: row.PartyListPriority,
                TooltipBytes: BuildStatusTooltipBytes(name, desc, canDispel));
        }
        else
        {
            detail = new StatusDetail(string.Empty, string.Empty, 0, 0, false, 0, 255, Array.Empty<byte>());
        }

        if (_statusDetailCache.Count > 1024)
            _statusDetailCache.Clear();
        _statusDetailCache[statusId] = detail;
        return detail;
    }

    public static uint ResolveStackedStatusIconId(in StatusDetail detail, ushort param)
    {
        if (detail.IconId == 0) return 0;
        if (detail.MaxStacks <= 1) return detail.IconId;
        int stacks = Math.Clamp(param & 0xFF, 1, detail.MaxStacks);
        return detail.IconId + (uint)(stacks - 1);
    }

    /// <summary>
    /// Converts ASCII "A".."Z" into FFXIV's native boxed special-font glyph (SeIconChar.BoxedLetterA..Z, U+E071..U+E08A).
    /// </summary>
    public static string ToBoxedLetterGlyph(string letter)
    {
        if (string.IsNullOrEmpty(letter)) return string.Empty;
        char c = letter[0];
        if (c is >= 'A' and <= 'Z')
            return ((char)(0xE071 + (c - 'A'))).ToString();
        if (c is >= 'a' and <= 'z')
            return ((char)(0xE071 + (c - 'a'))).ToString();
        return letter;
    }

    public static byte[] BuildStatusTooltipBytes(string name, string description, bool canDispel)
    {
        if (string.IsNullOrEmpty(name) && string.IsNullOrEmpty(description))
            return Array.Empty<byte>();

        var sb = new SeStringBuilder();
        if (!string.IsNullOrEmpty(name))
            sb.PushColorRgba(248, 224, 130, 255).Append(name).PopColor();
        if (canDispel)
            sb.PushColorRgba(56, 232, 255, 255).Append(" [可驱散]").PopColor();
        if (!string.IsNullOrEmpty(description))
        {
            if (!string.IsNullOrEmpty(name))
                sb.AppendNewLine();
            sb.Append(description);
        }

        var span = sb.GetViewAsSpan();
        var buf = new byte[span.Length + 1];
        span.CopyTo(buf);
        buf[span.Length] = 0;
        return buf;
    }

    private ActionMetadata LookupAction(ActionType actionType, uint actionId)
    {
        switch (actionType)
        {
            case ActionType.Action:
            case ActionType.PvPAction:
                if (_actionSheet != null && _actionSheet.TryGetRow(actionId, out var act))
                    return new ActionMetadata(act.Name.ExtractText(), act.Icon, ClassifyAction(actionId, act));
                break;

            case ActionType.Item:
                // High-quality items encode +1,000,000 offset in FFXIV
                uint normalizedItemId = actionId >= 1_000_000 ? actionId - 1_000_000 : actionId;
                if (_itemSheet != null && _itemSheet.TryGetRow(normalizedItemId, out var item))
                    return new ActionMetadata(item.Name.ExtractText(), item.Icon);
                break;

            case ActionType.EventItem:
                if (_eventItemSheet != null && _eventItemSheet.TryGetRow(actionId, out var eItem))
                    return new ActionMetadata(eItem.Name.ExtractText(), eItem.Icon);
                break;

            case ActionType.GeneralAction:
                if (_generalActionSheet != null && _generalActionSheet.TryGetRow(actionId, out var gen))
                    return new ActionMetadata(gen.Name.ExtractText(), gen.Icon > 0 ? (uint)gen.Icon : 0u);
                break;

            case ActionType.Mount:
                if (_mountSheet != null && _mountSheet.TryGetRow(actionId, out var mount))
                    return new ActionMetadata(mount.Singular.ExtractText(), mount.Icon);
                break;

            case ActionType.Companion:
                if (_companionSheet != null && _companionSheet.TryGetRow(actionId, out var comp))
                    return new ActionMetadata(comp.Singular.ExtractText(), comp.Icon);
                break;

            case ActionType.Ornament:
                if (_ornamentSheet != null && _ornamentSheet.TryGetRow(actionId, out var orn))
                    return new ActionMetadata(orn.Singular.ExtractText(), orn.Icon);
                break;

            case ActionType.CraftAction:
                if (_craftActionSheet != null && _craftActionSheet.TryGetRow(actionId, out var craft))
                    return new ActionMetadata(craft.Name.ExtractText(), craft.Icon);
                break;
        }

        // Secondary fallback: some EventAction/GeneralAction casts map into Action sheet directly
        if (_actionSheet != null && _actionSheet.TryGetRow(actionId, out var fallbackAct))
        {
            string n = fallbackAct.Name.ExtractText();
            if (!string.IsNullOrEmpty(n))
                return new ActionMetadata(n, fallbackAct.Icon, ClassifyAction(actionId, fallbackAct));
        }

        return new ActionMetadata(string.Empty, 0);
    }

    private static PartyCastKind ClassifyAction(uint actionId, in ActionSheet act)
    {
        if (act.ActionCategory.RowId == 9)
            return PartyCastKind.LimitBreak;

        if (act.DeadTargetBehaviour == 1 || actionId is 125 or 173 or 3603 or 7523 or 24287 or 18317)
            return PartyCastKind.Raise;

        if (!act.CanTargetHostile && (act.CanTargetParty || act.CanTargetSelf || act.CanTargetAlly))
            return PartyCastKind.HealOrSupport;

        return PartyCastKind.Normal;
    }

    public static string TryReadVanillaCastBarName()
    {
        var mgr = RaptureAtkUnitManager.Instance();
        if (mgr == null) return string.Empty;

        var addon = (AddonCastBar*)mgr->GetAddonByName("_CastBar");
        if (addon == null) return string.Empty;

        if (!addon->CastName.IsEmpty)
        {
            string name = addon->CastName.ToString();
            if (!string.IsNullOrWhiteSpace(name))
                return name;
        }

        return string.Empty;
    }
}
