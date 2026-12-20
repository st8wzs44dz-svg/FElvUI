using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Group;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Arrays;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace FElvUI.Modules.NamePlates;

internal struct NamePlateStatusEntry
{
    public uint StatusId;
    public uint IconId;
    public float RemainingTime;
    public bool IsOwnDebuff;
    public bool IsRaidMit;
    public int PriorityScore;
}

internal sealed class NamePlateEntrySnapshot
{
    public const int MaxStatuses = 4;

    public int VanillaSlotIndex;
    public uint EntityId;
    public float ScreenX;
    public float ScreenY;
    public float NativeScale = 1f;
    public float Depth;

    public bool IsHostile;
    public bool IsFriendlyParty;
    public bool IsBoss;
    public bool IsTarget;
    public bool IsFocus;
    public bool IsClampedTop;

    public string Name = string.Empty;
    public string TargetLetter = string.Empty;
    public byte Level;
    public byte JobId;

    public uint Hp;
    public uint MaxHp;
    public float HpPct;
    public float TrailPct;

    public bool InEnmityList;
    public int EnmityPct;
    public bool IsTankRole;
    public bool IsTankLostAggro;

    public bool IsCasting;
    public bool CastInterruptible;
    public float CastProgress;
    public float CastRemaining;
    public string CastName = string.Empty;
    public uint CastIconId;

    public readonly NamePlateStatusEntry[] Statuses = new NamePlateStatusEntry[MaxStatuses];
    public int StatusCount;

    public void Clear()
    {
        VanillaSlotIndex = -1;
        EntityId = 0;
        ScreenX = 0f;
        ScreenY = 0f;
        NativeScale = 1f;
        Depth = 0f;
        IsHostile = false;
        IsFriendlyParty = false;
        IsBoss = false;
        IsTarget = false;
        IsFocus = false;
        IsClampedTop = false;
        Name = string.Empty;
        TargetLetter = string.Empty;
        Level = 0;
        JobId = 0;
        Hp = 0;
        MaxHp = 1;
        HpPct = 0f;
        TrailPct = 0f;
        InEnmityList = false;
        EnmityPct = 0;
        IsTankRole = false;
        IsTankLostAggro = false;
        IsCasting = false;
        CastInterruptible = false;
        CastProgress = 0f;
        CastRemaining = 0f;
        CastName = string.Empty;
        CastIconId = 0;
        StatusCount = 0;
    }
}

internal sealed class NamePlateFrameSnapshot
{
    public const int MaxPlates = 24;

    public bool Visible;
    public int Count;
    public float PulsePhase;
    public readonly NamePlateEntrySnapshot[] Plates = new NamePlateEntrySnapshot[MaxPlates];

    public NamePlateFrameSnapshot()
    {
        for (int i = 0; i < MaxPlates; i++)
            Plates[i] = new NamePlateEntrySnapshot();
    }
}

/// <summary>
/// Collects live FFXIV overhead nameplates directly from AddonNamePlate + NamePlateNumberArray
/// so 3D bone anchoring stays 100% native while keeping vanilla NameplateCollision intact.
/// </summary>
internal sealed unsafe class NamePlateState
{
    private const int VanillaSlotCount = 50;

    private static readonly HashSet<uint> KeyRaidMitigationIds =
    [
        1193, // 雪仇 (Reprisal)
        1203, // 昏乱 (Addle)
        1195, // 牵制 (Feint)
        1221, // 连环计 (Chain Stratagem)
        1878, // 攻其不备 (Mug)
        3849, // 毒盛 (Dokumori)
        860,  // 武装解除 (Dismantle)
        2887, // 武装解除 (Dismantle 6.x+)
        2685, // 减伤类
        1177, // 易伤类
    ];

    private readonly NamePlateFrameSnapshot _snapshot = new();
    private readonly bool[] _hiddenSlots = new bool[VanillaSlotCount];
    private readonly bool[] _replacedThisFrame = new bool[VanillaSlotCount];
    private readonly Dictionary<uint, float> _trailPcts = new();
    private readonly Dictionary<uint, int> _enmityMap = new();
    private readonly HashSet<uint> _partyIds = new();
    private readonly int[] _sortOrder = new int[NamePlateFrameSnapshot.MaxPlates];
    private readonly byte[] _letterBuf = new byte[16];

    private float _clock;
    private bool _loggedFirstDiag;

    public NamePlateFrameSnapshot Update(
        NamePlateConfig cfg,
        in UiFrameContext ctx,
        IObjectTable objectTable,
        ActionMetadataResolver resolver,
        NamePlatePreviewMode previewMode,
        IPluginLog log)
    {
        float dt = ctx.DeltaTime;
        _clock += dt;
        _snapshot.PulsePhase = 0.5f + 0.5f * MathF.Sin(_clock * 8.5f);

        bool isTank = ctx.JobId is 1 or 3 or 19 or 21 or 32 or 37;

        if (previewMode != NamePlatePreviewMode.Off)
        {
            RestoreAllVanillaSlots();
            return BuildPreview(cfg, isTank);
        }

        var mgr = RaptureAtkUnitManager.Instance();
        var npAddon = mgr != null ? (AddonNamePlate*)mgr->GetAddonByName("NamePlate", 1) : null;
        var npArray = NamePlateNumberArray.Instance();

        if (npAddon == null || npArray == null || !npAddon->IsVisible || npAddon->NamePlateObjectArray == null)
        {
            _snapshot.Visible = false;
            _snapshot.Count = 0;
            return _snapshot;
        }

        if (_trailPcts.Count > 192)
            _trailPcts.Clear();

        // Populate enmity lookup from UIState.Hater
        _enmityMap.Clear();
        var uiState = UIState.Instance();
        if (uiState != null)
        {
            int haterCount = Math.Clamp(uiState->Hater.HaterCount, 0, uiState->Hater.Haters.Length);
            for (int i = 0; i < haterCount; i++)
            {
                ref var h = ref uiState->Hater.Haters[i];
                if (h.EntityId != 0)
                    _enmityMap[h.EntityId] = Math.Clamp(h.Enmity, 0, 100);
            }
        }

        // Populate friendly party lookup when enabled
        _partyIds.Clear();
        if (cfg.EnableFriendlyPartyPlates)
        {
            var gm = GroupManager.Instance();
            if (gm != null)
            {
                var members = gm->MainGroup.PartyMembers;
                int memberCount = Math.Clamp(gm->MainGroup.MemberCount, 0, members.Length);
                for (int i = 0; i < memberCount; i++)
                {
                    uint eid = members[i].EntityId;
                    if (eid != 0)
                        _partyIds.Add(eid);
                }
            }
        }

        Array.Clear(_replacedThisFrame, 0, VanillaSlotCount);

        var objData = npArray->ObjectData;
        var strArray = NamePlateStringArray.Instance();
        int activeCount = Math.Clamp(npArray->ActiveNamePlateCount, 0, Math.Min(VanillaSlotCount, objData.Length));
        int maxPlates = Math.Clamp(cfg.MaxPlates, 1, NamePlateFrameSnapshot.MaxPlates);
        float maxDistSq = MathF.Max(10f, cfg.MaxDistance);
        maxDistSq *= maxDistSq;

        uint localEntityId = ctx.LocalPlayer != null ? ctx.LocalPlayer->EntityId : 0;
        uint targetEntityId = ctx.Target != null ? ctx.Target->EntityId : 0;
        uint focusEntityId = ctx.FocusTarget != null ? ctx.FocusTarget->EntityId : 0;
        Vector3 localPos = ctx.LocalPlayer != null ? ctx.LocalPlayer->GameObject.Position : Vector3.Zero;

        var device = Device.Instance();
        float vpW = device != null && device->Width > 0 ? device->Width : 1920f;
        float vpH = device != null && device->Height > 0 ? device->Height : 1080f;
        float npScale = npAddon->Scale > 0.01f ? npAddon->Scale : 1f;

        bool inPvp = npAddon->IsInPvPArea || npArray->IsInPvPArea;

        int outCount = 0;

        for (int i = 0; i < activeCount; i++)
        {
            ref readonly var data = ref objData[i];
            int objIdx = data.NamePlateObjectIndex;
            if ((uint)objIdx >= VanillaSlotCount) continue;

            uint entityId = data.EntityId;
            if (entityId == 0) continue;

            var npObj = &npAddon->NamePlateObjectArray[objIdx];
            if (!npObj->IsVisible || npObj->RootComponentNode == null) continue;
            if (npObj->IsLocalPlayer || (localEntityId != 0 && entityId == localEntityId)) continue;

            bool isEnemy = (data.NamePlateKind == UIObjectKind.BattleNpcEnemy && cfg.EnableEnemyPlates)
                        || (inPvp && npObj->IsPvpEnemy && cfg.EnablePvpEnemyPlates);
            bool isFriendly = !isEnemy
                           && cfg.EnableFriendlyPartyPlates
                           && data.NamePlateKind == UIObjectKind.PlayerCharacter
                           && _partyIds.Contains(entityId);

            if (!isEnemy && !isFriendly) continue;

            var gameObj = objectTable.SearchByEntityId(entityId);
            if (gameObj == null || gameObj.Address == 0) continue;

            BattleChara* bc = (BattleChara*)gameObj.Address;
            Character* ch = (Character*)bc;

            uint hp = ch->CharacterData.Health;
            if (hp == 0) continue;

            bool isTarget = targetEntityId != 0 && entityId == targetEntityId;
            bool isFocus = focusEntityId != 0 && entityId == focusEntityId;

            if (!isTarget && !isFocus && ctx.LocalPlayer != null)
            {
                float dSq = Vector3.DistanceSquared(localPos, ch->GameObject.Position);
                if (dSq > maxDistSq) continue;
            }

            uint maxHp = Math.Max(1u, ch->CharacterData.MaxHealth);
            if (isFriendly && cfg.FriendlyOnlyWhenInjured && hp >= maxHp) continue;

            // Mark slot as replaced so vanilla visuals stay hidden if requested
            _replacedThisFrame[objIdx] = true;
            if (cfg.HideVanillaReplacedVisuals)
                ApplyVanillaSlotVisibility(npObj, hidden: true, hideMarker: !cfg.KeepVanillaHeadMarkers, objIdx);
            else if (_hiddenSlots[objIdx])
                ApplyVanillaSlotVisibility(npObj, hidden: false, hideMarker: false, objIdx);

            if (outCount >= maxPlates) continue;

            // Native bone-tracked screen anchor from NamePlateNumberArray (data.X/Y == exact bottom-center in addon coords)
            AtkResNode* root = &npObj->RootComponentNode->AtkResNode;
            float npNodeScale = root->ScaleX > 0.01f ? Math.Clamp(root->ScaleX, 0.70f, 2.20f) : 1f;
            float screenX;
            float screenY;
            if (data.X != 0 || data.Y != 0)
            {
                screenX = data.X * npScale + npAddon->X;
                screenY = (data.Y - 8f * npNodeScale) * npScale + npAddon->Y;
            }
            else
            {
                float localCenterX = root->X + root->Width * 0.5f;
                float localBarY = root->Y + root->Height - 8f * npNodeScale;
                screenX = npAddon->X + localCenterX * npScale;
                screenY = npAddon->Y + localBarY * npScale;
            }

            if (!_loggedFirstDiag)
            {
                _loggedFirstDiag = true;
                float gY = npObj->GaugeContainer != null ? npObj->GaugeContainer->Y : -1f;
                float gH = npObj->GaugeContainer != null ? npObj->GaugeContainer->Height : -1f;
                log.Information(
                    $"[FElvUI] NamePlate first anchor: slot={objIdx} entity={entityId:X} kind={data.NamePlateKind} pvp={inPvp} " +
                    $"addonPos=({npAddon->X},{npAddon->Y}) scale={npScale:F3} nodeScale={npNodeScale:F2} dataXY=({data.X},{data.Y}) depth={data.Depth:F2} " +
                    $"root=({root->X:F1},{root->Y:F1},{root->Width}x{root->Height}) " +
                    $"gaugeYH=({gY:F1},{gH:F1}) -> screen=({screenX:F1},{screenY:F1}) vp=({vpW:F0}x{vpH:F0})");
            }

            // Skip completely off-screen non-target/non-focus plates
            bool isClampedTop = false;
            if ((isTarget || isFocus) && cfg.ClampTargetToScreenTop)
            {
                float topLimit = MathF.Max(20f, cfg.TopClampMargin);
                if (screenY < topLimit)
                {
                    screenY = topLimit;
                    isClampedTop = true;
                }
                screenX = Math.Clamp(screenX, 80f, MathF.Max(160f, vpW - 80f));
            }
            else if (screenX < -220f || screenX > vpW + 220f || screenY < -140f || screenY > vpH + 140f)
            {
                continue;
            }

            var slot = _snapshot.Plates[outCount];
            slot.Clear();
            slot.VanillaSlotIndex = objIdx;
            slot.EntityId = entityId;
            slot.ScreenX = screenX;
            slot.ScreenY = screenY;
            slot.NativeScale = npNodeScale * npScale;
            slot.Depth = data.Depth;
            slot.IsHostile = isEnemy;
            slot.IsFriendlyParty = isFriendly;
            slot.IsTarget = isTarget;
            slot.IsFocus = isFocus;
            slot.IsClampedTop = isClampedTop;
            slot.IsBoss = isEnemy && (maxHp >= 500_000u || data.NameIconId != 0 || ch->CharacterData.ModelScale >= 1.35f);
            slot.Level = ch->CharacterData.Level;
            slot.JobId = ch->CharacterData.ClassJob;

            string liveName = bc->NameString;
            slot.Name = string.IsNullOrWhiteSpace(liveName) ? (isEnemy ? "敌人" : "队员") : liveName;

            if (cfg.ShowTargetLetter && isEnemy && strArray != null)
            {
                var letters = strArray->Letter;
                if ((uint)i < (uint)letters.Length && letters[i].HasValue)
                    slot.TargetLetter = ReadSimpleAsciiLetter(letters[i].Value);
            }

            slot.Hp = hp;
            slot.MaxHp = maxHp;
            slot.HpPct = Math.Clamp((float)hp / maxHp, 0f, 1f);

            // Smooth delayed damage trail keyed by EntityId (stable across slot reordering)
            if (!_trailPcts.TryGetValue(entityId, out float prevTrail) || prevTrail < slot.HpPct)
            {
                prevTrail = slot.HpPct;
            }
            else if (prevTrail > slot.HpPct)
            {
                float speed = Math.Clamp(cfg.DamageTrailSpeed, 0.5f, 15f);
                prevTrail = MathF.Max(slot.HpPct, prevTrail - (prevTrail - slot.HpPct) * MathF.Min(1f, dt * speed) - dt * 0.03f);
            }
            _trailPcts[entityId] = prevTrail;
            slot.TrailPct = prevTrail;

            // Enmity state
            slot.IsTankRole = isTank;
            if (isEnemy && _enmityMap.TryGetValue(entityId, out int enm))
            {
                slot.InEnmityList = true;
                slot.EnmityPct = enm;
                slot.IsTankLostAggro = isTank && cfg.InvertEnmityForTank && enm < 100;
            }

            // Per-mob independent castbar (no target switching needed)
            if (isEnemy && cfg.ShowCastBar)
            {
                CastInfo* ci = bc->GetCastInfo();
                if (ci != null && ci->IsCasting && ci->TotalCastTime > 0.01f)
                {
                    slot.IsCasting = true;
                    slot.CastInterruptible = ci->Interruptible;
                    slot.CastProgress = Math.Clamp(ci->CurrentCastTime / ci->TotalCastTime, 0f, 1f);
                    slot.CastRemaining = MathF.Max(0f, ci->TotalCastTime - ci->CurrentCastTime);
                    var actMeta = resolver.ResolveAction((ActionType)ci->ActionType, ci->ActionId);
                    slot.CastName = string.IsNullOrEmpty(actMeta.Name) ? "咏唱中" : actMeta.Name;
                    slot.CastIconId = actMeta.IconId;
                }
            }

            // Own DoTs & key raid mitigations (native stacked icons)
            if (isEnemy && cfg.ShowStatusIcons && cfg.MaxStatusIcons > 0)
                ExtractStatuses(cfg, slot, ch->GetStatusManager(), localEntityId, resolver);

            outCount++;
        }

        // Restore any vanilla slot that is no longer replaced this frame
        bool anyRestored = false;
        for (int s = 0; s < VanillaSlotCount; s++)
        {
            if (_hiddenSlots[s] && (!_replacedThisFrame[s] || !cfg.HideVanillaReplacedVisuals))
            {
                ApplyVanillaSlotVisibility(&npAddon->NamePlateObjectArray[s], hidden: false, hideMarker: false, s);
                anyRestored = true;
            }
        }
        if (anyRestored)
        {
            npArray->ForceNamePlateRebake = true;
            npAddon->UpdateAllNamePlates();
        }

        if (outCount > 1 && cfg.EnableAntiOverlap)
            ApplyAntiOverlap(cfg, outCount);

        if (outCount > 1)
            SortForPainterOrder(outCount);

        _snapshot.Visible = outCount > 0;
        _snapshot.Count = outCount;
        return _snapshot;
    }

    /// <summary>
    /// Restores every vanilla NamePlateObject slot hidden by this plugin so zero ghost plates remain.
    /// </summary>
    public void RestoreAllVanillaSlots()
    {
        bool any = false;
        for (int s = 0; s < VanillaSlotCount; s++)
        {
            if (_hiddenSlots[s]) { any = true; break; }
        }
        if (!any) return;

        var mgr = RaptureAtkUnitManager.Instance();
        var npAddon = mgr != null ? (AddonNamePlate*)mgr->GetAddonByName("NamePlate", 1) : null;
        if (npAddon != null && npAddon->NamePlateObjectArray != null)
        {
            for (int s = 0; s < VanillaSlotCount; s++)
            {
                if (_hiddenSlots[s])
                    ApplyVanillaSlotVisibility(&npAddon->NamePlateObjectArray[s], hidden: false, hideMarker: false, s);
            }
            var npArray = NamePlateNumberArray.Instance();
            if (npArray != null)
                npArray->ForceNamePlateRebake = true;
            npAddon->UpdateAllNamePlates();
        }
        else
        {
            Array.Clear(_hiddenSlots, 0, VanillaSlotCount);
        }
    }

    private void ApplyVanillaSlotVisibility(AddonNamePlate.NamePlateObject* npObj, bool hidden, bool hideMarker, int slotIdx)
    {
        bool vis = !hidden;
        if (npObj->NameContainer != null) npObj->NameContainer->ToggleVisibility(vis);
        if (npObj->NameText != null) npObj->NameText->AtkResNode.ToggleVisibility(vis);
        if (npObj->GaugeContainer != null) npObj->GaugeContainer->AtkResNode.ToggleVisibility(vis);
        if (npObj->GaugeBackground != null) npObj->GaugeBackground->AtkResNode.ToggleVisibility(vis);
        if (npObj->GaugeFill != null) npObj->GaugeFill->AtkResNode.ToggleVisibility(vis);
        if (npObj->NameIcon != null) npObj->NameIcon->AtkResNode.ToggleVisibility(vis);

        // NEVER force MarkerIcon visible (it is an uninitialized black quad when no head marker is set!).
        // Only hide it when explicitly requested; otherwise leave native marker state untouched so UpdateAllNamePlates() manages it.
        if (hidden && hideMarker && npObj->MarkerIcon != null)
            npObj->MarkerIcon->AtkResNode.ToggleVisibility(false);

        npObj->BakeData.Alpha = hidden ? (byte)0 : (byte)255;
        _hiddenSlots[slotIdx] = hidden;
    }

    private void ApplyAntiOverlap(NamePlateConfig cfg, int count)
    {
        for (int i = 0; i < count; i++)
            _sortOrder[i] = i;

        // Keep current target & closest mobs anchored at true 3D positions; nudge later overlapping plates upward.
        Array.Sort(_sortOrder, 0, count, Comparer<int>.Create((a, b) =>
        {
            var pa = _snapshot.Plates[a];
            var pb = _snapshot.Plates[b];
            int ta = pa.IsTarget ? 0 : 1;
            int tb = pb.IsTarget ? 0 : 1;
            if (ta != tb) return ta.CompareTo(tb);
            return pa.Depth.CompareTo(pb.Depth);
        }));

        float baseScale = Math.Clamp(cfg.Scale <= 0.01f ? 1f : cfg.Scale, 0.5f, 2.5f);
        float padY = Math.Clamp(cfg.AntiOverlapPadding, 0f, 24f);
        float minY = MathF.Max(18f, cfg.TopClampMargin);

        for (int i = 1; i < count; i++)
        {
            var cur = _snapshot.Plates[_sortOrder[i]];
            if (!cur.IsHostile || cur.IsTarget) continue;

            float origY = cur.ScreenY;
            float curScale = baseScale * (cur.IsBoss ? cfg.BossScaleMultiplier : 1f);
            float curW = cfg.Width * curScale;
            float curTopOff = EstimateAboveBarHeight(cfg, cur, curScale);
            float curBotOff = EstimateBelowBarHeight(cfg, cur, curScale);

            for (int iter = 0; iter < 3; iter++)
            {
                bool moved = false;
                for (int j = 0; j < i; j++)
                {
                    var other = _snapshot.Plates[_sortOrder[j]];
                    if (!other.IsHostile) continue;

                    float otherScale = baseScale * (other.IsTarget ? cfg.TargetScaleMultiplier : (other.IsBoss ? cfg.BossScaleMultiplier : 1f));
                    float otherW = cfg.Width * otherScale;
                    if (MathF.Abs(cur.ScreenX - other.ScreenX) >= (curW + otherW) * 0.5f + 2f)
                        continue;

                    float otherTop = other.ScreenY - EstimateAboveBarHeight(cfg, other, otherScale);
                    float otherBot = other.ScreenY + EstimateBelowBarHeight(cfg, other, otherScale);
                    float curTop = cur.ScreenY - curTopOff;
                    float curBot = cur.ScreenY + curBotOff;

                    if (curBot + padY > otherTop && curTop < otherBot + padY)
                    {
                        float targetY = otherTop - padY - curBotOff;
                        cur.ScreenY = MathF.Max(minY, MathF.Max(origY - 180f, targetY));
                        moved = true;
                    }
                }
                if (!moved) break;
            }
        }
    }

    private static float EstimateAboveBarHeight(NamePlateConfig cfg, NamePlateEntrySnapshot e, float scale)
    {
        float h = cfg.Height * 0.5f * scale;
        if (cfg.ShowName) h += (cfg.NameFontSize + 5f) * scale;
        if (cfg.ShowStatusIcons && e.StatusCount > 0) h += (cfg.StatusIconSize + 4f) * scale;
        return h;
    }

    private static float EstimateBelowBarHeight(NamePlateConfig cfg, NamePlateEntrySnapshot e, float scale)
    {
        float h = cfg.Height * 0.5f * scale;
        if (cfg.ShowCastBar && e.IsCasting) h += (cfg.CastBarGap + cfg.CastBarHeight + 2f) * scale;
        return h;
    }

    private void SortForPainterOrder(int count)
    {
        // Farthest draws first (index 0); closest & current target draw last (index count-1, always on top).
        Array.Sort(_snapshot.Plates, 0, count, Comparer<NamePlateEntrySnapshot>.Create((a, b) =>
        {
            int ta = a.IsTarget ? 1 : 0;
            int tb = b.IsTarget ? 1 : 0;
            if (ta != tb) return ta.CompareTo(tb);
            return b.Depth.CompareTo(a.Depth);
        }));
    }

    private static void ExtractStatuses(
        NamePlateConfig cfg,
        NamePlateEntrySnapshot slot,
        StatusManager* sm,
        uint localEntityId,
        ActionMetadataResolver resolver)
    {
        if (sm == null) return;

        int maxSlots = Math.Clamp(cfg.MaxStatusIcons, 0, NamePlateEntrySnapshot.MaxStatuses);
        if (maxSlots <= 0) return;

        var statuses = sm->Status;
        for (int i = 0; i < statuses.Length; i++)
        {
            uint id = statuses[i].StatusId;
            if (id == 0) continue;

            bool isOwn = localEntityId != 0 && statuses[i].SourceObject.ObjectId == localEntityId;
            bool isRaidMit = KeyRaidMitigationIds.Contains(id);
            if (!isOwn && !isRaidMit) continue;

            var detail = resolver.ResolveStatusDetail(id);
            if (detail.IconId == 0) continue;

            bool isOwnDebuff = isOwn && detail.StatusCategory == 2;
            bool keep = (isOwnDebuff && cfg.ShowOwnDebuffs) || (isRaidMit && cfg.ShowKeyRaidMitigations);
            if (!keep) continue;

            int score = isRaidMit ? 900 : 700 + (255 - detail.PartyListPriority) / 4;
            var entry = new NamePlateStatusEntry
            {
                StatusId = id,
                IconId = ActionMetadataResolver.ResolveStackedStatusIconId(in detail, statuses[i].Param),
                RemainingTime = MathF.Max(0f, statuses[i].RemainingTime),
                IsOwnDebuff = isOwnDebuff,
                IsRaidMit = isRaidMit,
                PriorityScore = score,
            };

            InsertSorted(slot, in entry, maxSlots);
        }
    }

    private static void InsertSorted(NamePlateEntrySnapshot slot, in NamePlateStatusEntry entry, int maxSlots)
    {
        if (slot.StatusCount >= maxSlots && entry.PriorityScore <= slot.Statuses[maxSlots - 1].PriorityScore)
            return;

        int pos = Math.Min(slot.StatusCount, maxSlots - 1);
        while (pos > 0 && entry.PriorityScore > slot.Statuses[pos - 1].PriorityScore)
        {
            if (pos < maxSlots)
                slot.Statuses[pos] = slot.Statuses[pos - 1];
            pos--;
        }

        slot.Statuses[pos] = entry;
        if (slot.StatusCount < maxSlots)
            slot.StatusCount++;
    }

    private string ReadSimpleAsciiLetter(byte* ptr)
    {
        if (ptr == null) return string.Empty;
        int len = 0;
        for (int i = 0; i < 64 && ptr[i] != 0; i++)
        {
            byte b = ptr[i];
            if (b == 0x02)
            {
                // Skip SE payload block: 02 <type> <len> <data...> 03
                while (i < 64 && ptr[i] != 0 && ptr[i] != 0x03) i++;
                continue;
            }
            if ((b >= 'A' && b <= 'Z') || (b >= 'a' && b <= 'z') || (b >= '0' && b <= '9'))
            {
                if (len < _letterBuf.Length)
                    _letterBuf[len++] = b;
            }
        }
        return len > 0 ? Encoding.ASCII.GetString(_letterBuf, 0, len) : string.Empty;
    }

    private NamePlateFrameSnapshot BuildPreview(NamePlateConfig cfg, bool isTank)
    {
        var device = Device.Instance();
        float cx = (device != null && device->Width > 0 ? device->Width : 1920f) * 0.5f;
        float cy = (device != null && device->Height > 0 ? device->Height : 1080f) * 0.36f;

        float castLoop = (_clock * 0.35f) % 1.0f;

        // Card 0 (non-target add, drawn behind)
        var add = _snapshot.Plates[0];
        add.Clear();
        add.EntityId = 0xFFFFFF01u;
        add.ScreenX = cx + 210f;
        add.ScreenY = cy + 28f;
        add.Depth = 22f;
        add.IsHostile = true;
        add.IsTarget = false;
        add.Name = "魔导先锋";
        add.TargetLetter = "B";
        add.Level = 90;
        add.Hp = 482000;
        add.MaxHp = 750000;
        add.HpPct = 0.642f;
        add.TrailPct = 0.72f;
        add.InEnmityList = true;
        add.EnmityPct = isTank ? 72 : 84;
        add.IsTankRole = isTank;
        add.IsTankLostAggro = isTank && cfg.InvertEnmityForTank;
        add.IsCasting = cfg.ShowCastBar;
        add.CastInterruptible = false;
        add.CastProgress = castLoop;
        add.CastRemaining = (1f - castLoop) * 3.0f;
        add.CastName = "魔导激光";
        add.CastIconId = 212103; // Generic magic icon fallback
        add.StatusCount = 0;

        // Card 1 (current target Boss, drawn on top)
        var boss = _snapshot.Plates[1];
        boss.Clear();
        boss.EntityId = 0xFFFFFF02u;
        boss.ScreenX = cx - 40f;
        boss.ScreenY = cy;
        boss.Depth = 10f;
        boss.IsHostile = true;
        boss.IsBoss = true;
        boss.IsTarget = true;
        boss.IsFocus = true;
        boss.Name = "阿修罗";
        boss.TargetLetter = "A";
        boss.Level = 90;
        boss.Hp = 3_840_000;
        boss.MaxHp = 10_000_000;
        boss.HpPct = 0.384f;
        boss.TrailPct = 0.46f;
        boss.InEnmityList = true;
        boss.EnmityPct = 100;
        boss.IsTankRole = isTank;
        boss.IsTankLostAggro = false;
        boss.IsCasting = cfg.ShowCastBar;
        boss.CastInterruptible = true;
        boss.CastProgress = castLoop;
        boss.CastRemaining = (1f - castLoop) * 4.0f;
        boss.CastName = "化身剑技";
        boss.CastIconId = 212103;

        if (cfg.ShowStatusIcons)
        {
            boss.Statuses[0] = new NamePlateStatusEntry { StatusId = 1193, IconId = 213901, RemainingTime = 8.4f, IsRaidMit = true, PriorityScore = 900 };
            boss.Statuses[1] = new NamePlateStatusEntry { StatusId = 1195, IconId = 213903, RemainingTime = 6.2f, IsRaidMit = true, PriorityScore = 900 };
            boss.Statuses[2] = new NamePlateStatusEntry { StatusId = 1871, IconId = 210402, RemainingTime = 14.5f, IsOwnDebuff = true, PriorityScore = 720 };
            boss.StatusCount = Math.Min(3, Math.Clamp(cfg.MaxStatusIcons, 0, NamePlateEntrySnapshot.MaxStatuses));
        }

        _snapshot.Visible = true;
        _snapshot.Count = 2;
        return _snapshot;
    }
}
