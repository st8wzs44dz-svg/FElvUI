using System;
using System.Collections.Generic;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Game.UI;

namespace FElvUI.Modules.EnemyList;

internal struct EnemyStatusEntry
{
    public uint StatusId;
    public uint IconId;
    public float RemainingTime;
    public byte Stacks;
    public bool IsOwnDebuff;
    public bool IsRaidMit;
    public int PriorityScore;
    public byte[]? TooltipBytes;
}

internal sealed unsafe class EnemyEntrySnapshot
{
    public const int MaxStatuses = 3;

    public GameObject* ObjectPtr;
    public uint EntityId;
    public string Name = string.Empty;
    public uint Hp;
    public uint MaxHp;
    public float HpPct;
    public float TrailPct;
    public int EnmityPct;
    public bool IsTankRole;
    public bool IsTankLostAggro;
    public bool IsSelectedTarget;
    public bool IsFocusTarget;

    public bool IsCasting;
    public bool CastInterruptible;
    public float CastProgress;
    public float CastRemaining;
    public string CastName = string.Empty;

    public readonly EnemyStatusEntry[] Statuses = new EnemyStatusEntry[MaxStatuses];
    public int StatusCount;

    public void Clear()
    {
        ObjectPtr = null;
        EntityId = 0;
        Name = string.Empty;
        Hp = 0;
        MaxHp = 1;
        HpPct = 0f;
        TrailPct = 0f;
        EnmityPct = 0;
        IsTankRole = false;
        IsTankLostAggro = false;
        IsSelectedTarget = false;
        IsFocusTarget = false;
        IsCasting = false;
        CastInterruptible = false;
        CastProgress = 0f;
        CastRemaining = 0f;
        CastName = string.Empty;
        StatusCount = 0;
    }
}

internal sealed class EnemyListSnapshot
{
    public const int MaxEnemies = 8;

    public bool Visible;
    public int Count;
    public float PulsePhase;
    public readonly EnemyEntrySnapshot[] Enemies = new EnemyEntrySnapshot[MaxEnemies];

    public EnemyListSnapshot()
    {
        for (int i = 0; i < MaxEnemies; i++)
            Enemies[i] = new EnemyEntrySnapshot();
    }
}

/// <summary>
/// Collects live FFXIV enemy enmity list directly from UIState.Hater, resolves BattleChara pointers
/// via IObjectTable.SearchByEntityId for HP / CastInfo / StatusManager, and tracks per-enemy damage trails.
/// </summary>
internal sealed unsafe class EnemyListState
{
    private static readonly HashSet<uint> KeyRaidMitigationIds =
    [
        1193, // 雪仇 (Reprisal)
        1203, // 昏乱 (Addle)
        1195, // 牵制 (Feint)
        1221, // 连环计 (Chain Stratagem)
        1878, // 攻其不备 (Mug / Dokumori)
        3849, // 毒盛 (Dokumori)
        2685, // 武装/减伤类
        1177, // 突袭等易伤
    ];

    private static readonly byte[][] PreviewTooltips = new byte[2][];

    private readonly EnemyListSnapshot _snapshot = new();
    private readonly Dictionary<uint, float> _trailPcts = new();
    private float _clock;

    public EnemyListSnapshot Update(
        EnemyListConfig cfg,
        in UiFrameContext ctx,
        IObjectTable objectTable,
        ActionMetadataResolver resolver,
        EnemyPreviewMode previewMode)
    {
        float dt = ctx.DeltaTime;
        _clock += dt;
        _snapshot.PulsePhase = 0.5f + 0.5f * MathF.Sin(_clock * 8.0f);

        bool isTank = ctx.JobId is 1 or 3 or 19 or 21 or 32 or 37;

        if (previewMode != EnemyPreviewMode.Off)
            return BuildPreview(cfg, previewMode == EnemyPreviewMode.Raid8 ? 8 : 4, isTank);

        var uiState = UIState.Instance();
        int rawCount = uiState != null ? Math.Clamp(uiState->Hater.HaterCount, 0, EnemyListSnapshot.MaxEnemies) : 0;
        int maxAllowed = Math.Clamp(cfg.MaxEnemies, 1, EnemyListSnapshot.MaxEnemies);
        bool hudPreview = ctx.IsHudLayoutOpen && cfg.AnchorToVanillaHud && cfg.PreviewInHudLayout;

        if (rawCount <= 0)
        {
            if (hudPreview || (ctx.UnlockDragging && !cfg.AnchorToVanillaHud))
                return BuildPreview(cfg, 4, isTank);

            _snapshot.Visible = false;
            _snapshot.Count = 0;
            return _snapshot;
        }

        if (_trailPcts.Count > 96)
            _trailPcts.Clear();

        uint localEntityId = ctx.LocalPlayer != null ? ctx.LocalPlayer->EntityId : 0;
        uint targetEntityId = ctx.Target != null ? ctx.Target->EntityId : 0;
        uint focusEntityId = ctx.FocusTarget != null ? ctx.FocusTarget->EntityId : 0;

        var haters = uiState->Hater.Haters;
        int outCount = 0;
        int limit = Math.Min(rawCount, maxAllowed);

        for (int i = 0; i < limit; i++)
        {
            ref var h = ref haters[i];
            uint entityId = h.EntityId;
            if (entityId == 0) continue;

            var slot = _snapshot.Enemies[outCount];
            slot.Clear();
            slot.EntityId = entityId;
            slot.EnmityPct = Math.Clamp(h.Enmity, 0, 100);
            slot.IsTankRole = isTank;
            slot.IsTankLostAggro = isTank && cfg.InvertEnmityForTank && slot.EnmityPct < 100;
            slot.IsSelectedTarget = targetEntityId != 0 && entityId == targetEntityId;
            slot.IsFocusTarget = focusEntityId != 0 && entityId == focusEntityId;
            slot.Name = h.NameString;

            var gameObj = objectTable.SearchByEntityId(entityId);
            if (gameObj != null && gameObj.Address != 0)
            {
                BattleChara* bc = (BattleChara*)gameObj.Address;
                Character* ch = (Character*)bc;
                slot.ObjectPtr = (GameObject*)bc;

                string liveName = bc->NameString;
                if (!string.IsNullOrWhiteSpace(liveName))
                    slot.Name = liveName;

                slot.Hp = ch->CharacterData.Health;
                slot.MaxHp = Math.Max(1u, ch->CharacterData.MaxHealth);
                slot.HpPct = Math.Clamp((float)slot.Hp / slot.MaxHp, 0f, 1f);

                // Embedded castbar extraction (per enemy, no target switching needed)
                if (cfg.ShowCastBar)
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
                    }
                }

                // Own DoTs & key raid mitigations
                if (cfg.ShowStatusIcons && cfg.MaxStatusIcons > 0)
                    ExtractStatuses(cfg, slot, ch->GetStatusManager(), localEntityId, resolver);
            }
            else
            {
                slot.Hp = 0;
                slot.MaxHp = 1;
                slot.HpPct = 1f;
            }

            if (string.IsNullOrWhiteSpace(slot.Name))
                slot.Name = $"敌人 {outCount + 1}";

            // Smooth delayed damage trail per enemy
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

            outCount++;
        }

        _snapshot.Visible = outCount > 0;
        _snapshot.Count = outCount;
        return _snapshot;
    }

    private static void ExtractStatuses(
        EnemyListConfig cfg,
        EnemyEntrySnapshot slot,
        StatusManager* sm,
        uint localEntityId,
        ActionMetadataResolver resolver)
    {
        if (sm == null) return;

        int maxSlots = Math.Clamp(cfg.MaxStatusIcons, 0, EnemyEntrySnapshot.MaxStatuses);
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
            int rawStacks = statuses[i].Param & 0xFF;
            byte stacks = (detail.MaxStacks > 0 && rawStacks > 1)
                ? (byte)Math.Min(rawStacks, (int)detail.MaxStacks)
                : (byte)0;

            var entry = new EnemyStatusEntry
            {
                StatusId = id,
                IconId = ActionMetadataResolver.ResolveStackedStatusIconId(in detail, statuses[i].Param),
                RemainingTime = MathF.Max(0f, statuses[i].RemainingTime),
                Stacks = stacks,
                IsOwnDebuff = isOwnDebuff,
                IsRaidMit = isRaidMit,
                PriorityScore = score,
                TooltipBytes = cfg.ShowStatusTooltips ? detail.TooltipBytes : null,
            };

            InsertSorted(slot, in entry, maxSlots);
        }
    }

    private static void InsertSorted(EnemyEntrySnapshot slot, in EnemyStatusEntry entry, int maxSlots)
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

    private EnemyListSnapshot BuildPreview(EnemyListConfig cfg, int count, bool isTank)
    {
        EnsurePreviewTooltips();
        count = Math.Clamp(count, 1, Math.Min(EnemyListSnapshot.MaxEnemies, Math.Clamp(cfg.MaxEnemies, 1, 8)));

        (string Name, float HpPct, int Enm, bool Sel, bool Focus, bool Cast, bool Intr, string Spell, float Dur)[] demo =
        [
            ("深渊守卫者",   0.82f, 100, true,  true,  true,  true,  "暗影震爆", 3.2f),
            ("荒野魔导兵",   0.64f, 64,  false, false, true,  false, "魔导激光", 4.0f),
            ("苍白骑士",     0.95f, 100, false, false, false, false, "",         0f),
            ("腐化魔花",     0.42f, 88,  false, false, false, false, "",         0f),
            ("铁甲巡逻机",   0.73f, 100, false, false, true,  false, "过载冲击", 2.8f),
            ("虚空吟游者",   0.51f, 38,  false, false, false, false, "",         0f),
            ("晶岩巨像",     0.26f, 100, false, false, false, false, "",         0f),
            ("霜翼双足飞龙", 0.90f, 76,  false, false, false, false, "",         0f),
        ];

        for (int i = 0; i < count; i++)
        {
            var d = demo[i];
            var slot = _snapshot.Enemies[i];
            slot.Clear();

            float wobble = i == 3 ? MathF.Sin(_clock * 1.4f) * 0.06f : 0f;
            float hpPct = Math.Clamp(d.HpPct + wobble, 0.08f, 1f);

            slot.ObjectPtr = null;
            slot.EntityId = (uint)(0xE000 + i);
            slot.Name = d.Name;
            slot.MaxHp = 1850000u;
            slot.Hp = (uint)MathF.Round(slot.MaxHp * hpPct);
            slot.HpPct = hpPct;
            slot.TrailPct = i == 3 ? Math.Clamp(hpPct + 0.14f, 0f, 1f) : hpPct;
            slot.EnmityPct = d.Enm;
            slot.IsTankRole = isTank || i == 1; // Always demo lost-aggro alert on row 2 when previewing
            slot.IsTankLostAggro = (isTank ? cfg.InvertEnmityForTank : true) && d.Enm < 100 && i == 1;
            slot.IsSelectedTarget = d.Sel;
            slot.IsFocusTarget = d.Focus;

            if (cfg.ShowCastBar && d.Cast && d.Dur > 0.1f)
            {
                float progress = ((_clock + i * 0.9f) % d.Dur) / d.Dur;
                slot.IsCasting = true;
                slot.CastInterruptible = d.Intr;
                slot.CastProgress = Math.Clamp(progress, 0f, 1f);
                slot.CastRemaining = MathF.Max(0f, d.Dur * (1f - progress));
                slot.CastName = d.Spell;
            }

            if (cfg.ShowStatusIcons && cfg.MaxStatusIcons > 0)
            {
                int sc = 0;
                if (cfg.ShowOwnDebuffs && sc < cfg.MaxStatusIcons)
                {
                    slot.Statuses[sc++] = new EnemyStatusEntry
                    {
                        StatusId = (uint)(8000 + i),
                        IconId = 215002,
                        RemainingTime = MathF.Max(1f, 18f - (_clock % 12f)),
                        Stacks = 0,
                        IsOwnDebuff = true,
                        PriorityScore = 750,
                        TooltipBytes = cfg.ShowStatusTooltips ? PreviewTooltips[0] : null,
                    };
                }
                if (cfg.ShowKeyRaidMitigations && i <= 1 && sc < cfg.MaxStatusIcons)
                {
                    slot.Statuses[sc++] = new EnemyStatusEntry
                    {
                        StatusId = (uint)(8100 + i),
                        IconId = 213911,
                        RemainingTime = MathF.Max(1f, 10f - (_clock % 8f)),
                        Stacks = 0,
                        IsRaidMit = true,
                        PriorityScore = 900,
                        TooltipBytes = cfg.ShowStatusTooltips ? PreviewTooltips[1] : null,
                    };
                }
                slot.StatusCount = sc;
            }
        }

        _snapshot.Visible = true;
        _snapshot.Count = count;
        return _snapshot;
    }

    private static void EnsurePreviewTooltips()
    {
        if (PreviewTooltips[0] != null) return;
        PreviewTooltips[0] = ActionMetadataResolver.BuildStatusTooltipBytes("持续伤害 (自身 DoT 演示)", "由你本人施加的持续伤害效果，无需切换目标即可监控剩余时间。", false);
        PreviewTooltips[1] = ActionMetadataResolver.BuildStatusTooltipBytes("雪仇 (团队减伤演示)", "使目标造成的物理与魔法伤害降低 10%。", false);
    }

    public void Reset()
    {
        _trailPcts.Clear();
    }
}
