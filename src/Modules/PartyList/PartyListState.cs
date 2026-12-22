using System;
using System.Collections.Generic;
using FElvUI.Core;
using FElvUI.Modules.UnitFrames;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Group;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace FElvUI.Modules.PartyList;

internal struct PartyStatusEntry
{
    public uint StatusId;
    public uint IconId;
    public float RemainingTime;
    public byte Stacks;
    public bool CanDispel;
    public byte Category; // 1=Buff, 2=Debuff
    public bool IsInvulnOrRaise;
    public int PriorityScore;
    public byte[]? TooltipBytes;
}

internal sealed unsafe class PartyMemberSnapshot
{
    public const int MaxStatuses = 6;

    public GameObject* ObjectPtr;
    public uint EntityId;
    public string Name = string.Empty;
    public byte JobId;
    public byte Level;
    public bool IsLocalPlayer;
    public bool IsSelectedTarget;
    public bool IsInZone;
    public bool IsDead;
    public bool IsRaised;
    public bool HasDispellableDebuff;

    public uint Hp;
    public uint MaxHp;
    public float HpPct;
    public float TrailPct;
    public float ShieldPct;

    public uint Mp;
    public uint MaxMp;
    public float MpPct;
    public bool ShowMp;

    public int EnmityRank; // 0=none, 1='A', 2..8
    public float EnmityPct;

    public InvulnAlertKind InvulnKind;
    public string StatusOverrideLabel = string.Empty;

    public bool IsCasting;
    public PartyCastKind CastKind;
    public float CastProgress;
    public float CastRemaining;
    public string CastName = string.Empty;
    public uint CastIconId;
    public uint CastTargetEntityId;
    public string CastTargetName = string.Empty;

    public readonly PartyStatusEntry[] Statuses = new PartyStatusEntry[MaxStatuses];
    public int StatusCount;

    public void Clear()
    {
        ObjectPtr = null;
        EntityId = 0;
        Name = string.Empty;
        JobId = 0;
        Level = 0;
        IsLocalPlayer = false;
        IsSelectedTarget = false;
        IsInZone = false;
        IsDead = false;
        IsRaised = false;
        HasDispellableDebuff = false;
        Hp = 0;
        MaxHp = 1;
        HpPct = 0f;
        TrailPct = 0f;
        ShieldPct = 0f;
        Mp = 0;
        MaxMp = 0;
        MpPct = 0f;
        ShowMp = false;
        EnmityRank = 0;
        EnmityPct = 0f;
        InvulnKind = InvulnAlertKind.None;
        StatusOverrideLabel = string.Empty;
        IsCasting = false;
        CastKind = PartyCastKind.Normal;
        CastProgress = 0f;
        CastRemaining = 0f;
        CastName = string.Empty;
        CastIconId = 0;
        CastTargetEntityId = 0;
        CastTargetName = string.Empty;
        StatusCount = 0;
    }
}

internal sealed class PartyListSnapshot
{
    public const int MaxMembers = 8;
    public bool Visible;
    public int Count;
    public readonly PartyMemberSnapshot[] Members = new PartyMemberSnapshot[MaxMembers];

    public PartyListSnapshot()
    {
        for (int i = 0; i < MaxMembers; i++)
            Members[i] = new PartyMemberSnapshot();
    }
}

/// <summary>
/// Collects live FFXIV party state in exact HUD order (AgentHUD.PartyMembers, including Trust/Duty Support NPCs),
/// falls back to GroupManager for cross-zone/out-of-range members, resolves target enmity from UIState.Hate,
/// and prioritizes up to 6 status icons per member with zero-GC insertion sorting.
/// </summary>
internal sealed unsafe class PartyListState
{
    // Well-known tank invuln / raise / weakness / key raid mitigation status IDs
    private static readonly HashSet<uint> KeyMitigationIds =
    [
        // Tank role & job mitigations
        1191, // 铁壁 (Rampart)
        1193, // 雪仇 (Reprisal)
        74,   // 预警 (Sentinel)
        1175, // 武装戍卫 (Passage of Arms)
        89,   // 复仇 (Vengeance)
        1176, // 摆脱 (Shake It Off)
        189,  // 暗影墙 (Shadow Wall)
        1178, // 至黑之夜 (The Blackest Night)
        1834, // 星云 (Nebula)
        1839, // 光之心 (Heart of Light)
        // Healer raid mits & shields
        1218, // 节制 / 绿帽类
        1873, // 节制 (Temperance)
        297,  // 神圣庇护 (Divine Benison)
        743,  // 鼓舞 (Galvanize)
        299,  // 野战治疗阵 (Sacred Soil)
        849,  // 命运之轮 (Collective Unconscious)
        2613, // 全体减伤 (Holos)
        160,  // 牵制 / 昏乱类
        1203, // 昏乱 (Addle)
        1195, // 牵制 (Feint)
    ];

    private static readonly byte[][] PreviewTooltips = new byte[PartyListSnapshot.MaxMembers][];

    private readonly CastStaleGuard _castGuard = new();
    private readonly PartyListSnapshot _snapshot = new();
    private readonly Dictionary<uint, float> _trailPcts = new();
    private readonly Dictionary<uint, (int Rank, float Pct)> _enmityMap = new();
    private readonly List<uint> _sortedEnmityIds = new(8);
    private float _previewClock;

    public PartyListSnapshot Update(
        PartyListConfig cfg,
        in UiFrameContext ctx,
        ActionMetadataResolver resolver,
        PartyPreviewMode previewMode)
    {
        float dt = ctx.DeltaTime;
        var replay = NativeCastInfoHelper.GetReplayState();
        _castGuard.BeginFrame(in replay, dt);

        if (previewMode != PartyPreviewMode.Off)
            return BuildPreview(cfg, previewMode == PartyPreviewMode.Raid8Man ? 8 : 4, dt);

        var agentHud = AgentHUD.Instance();
        int rawCount = agentHud != null ? Math.Clamp((int)agentHud->PartyMemberCount, 0, PartyListSnapshot.MaxMembers) : 0;
        bool hudPreview = ctx.IsHudLayoutOpen && cfg.AnchorToVanillaHud && cfg.PreviewInHudLayout;

        if (rawCount <= 0 || (!cfg.ShowSolo && rawCount <= 1))
        {
            if (hudPreview || (ctx.UnlockDragging && !cfg.AnchorToVanillaHud))
                return BuildPreview(cfg, 4, dt);

            _snapshot.Visible = false;
            _snapshot.Count = 0;
            return _snapshot;
        }

        BuildEnmityMap();

        if (_trailPcts.Count > 64)
            _trailPcts.Clear();

        var gm = GroupManager.Instance();
        GroupManager.Group* group = gm != null ? gm->GetGroup() : null;
        uint localEntityId = ctx.LocalPlayer != null ? ctx.LocalPlayer->EntityId : 0;
        uint targetEntityId = ctx.Target != null ? ctx.Target->EntityId : 0;

        int outCount = 0;
        var hudMembers = agentHud->PartyMembers;
        for (int i = 0; i < rawCount && outCount < PartyListSnapshot.MaxMembers; i++)
        {
            ref var hm = ref hudMembers[i];
            var slot = _snapshot.Members[outCount];
            slot.Clear();

            BattleChara* bc = hm.Object;
            uint entityId = hm.EntityId != 0 ? hm.EntityId : (bc != null ? bc->EntityId : 0);
            slot.EntityId = entityId;
            slot.ObjectPtr = bc != null ? (GameObject*)bc : null;
            slot.IsLocalPlayer = entityId != 0 && entityId == localEntityId;
            slot.IsSelectedTarget = entityId != 0 && entityId == targetEntityId;

            if (bc != null)
            {
                Character* ch = (Character*)bc;
                slot.IsInZone = true;
                slot.Name = bc->NameString;
                if (string.IsNullOrWhiteSpace(slot.Name))
                    slot.Name = hm.Name.ToString();
                slot.JobId = ch->CharacterData.ClassJob;
                slot.Level = ch->CharacterData.Level;
                slot.Hp = ch->CharacterData.Health;
                slot.MaxHp = Math.Max(1u, ch->CharacterData.MaxHealth);
                slot.Mp = ch->CharacterData.Mana;
                slot.MaxMp = ch->CharacterData.MaxMana;
                slot.ShieldPct = Math.Clamp(ch->CharacterData.ShieldValue / 100f, 0f, 1f);
                slot.IsDead = ch->IsDead() || slot.Hp == 0;

                ExtractStatuses(cfg, slot, ch->GetStatusManager(), resolver);

                // Extract teammate cast info (skip self by default)
                if (cfg.ShowCastBar && !slot.IsDead && !(cfg.CastBarSkipSelf && slot.IsLocalPlayer))
                {
                    CastInfo* ci = bc->GetCastInfo();
                    if (_castGuard.IsCastActive(entityId, ch, ci, in replay, dt))
                    {
                        var actMeta = resolver.ResolveAction((ActionType)ci->ActionType, ci->ActionId);
                        bool passFilter = cfg.CastBarFilter switch
                        {
                            PartyCastBarFilterMode.HealRaiseLbOnly => actMeta.CastKind != PartyCastKind.Normal,
                            PartyCastBarFilterMode.RaiseAndLbOnly => actMeta.CastKind is PartyCastKind.Raise or PartyCastKind.LimitBreak,
                            _ => true,
                        };
                        if (passFilter)
                        {
                            slot.IsCasting = true;
                            slot.CastKind = actMeta.CastKind;
                            slot.CastProgress = Math.Clamp(ci->CurrentCastTime / ci->TotalCastTime, 0f, 1f);
                            slot.CastRemaining = MathF.Max(0f, ci->TotalCastTime - ci->CurrentCastTime);
                            slot.CastName = string.IsNullOrEmpty(actMeta.Name) ? "咏唱中" : actMeta.Name;
                            slot.CastIconId = actMeta.IconId;
                            slot.CastTargetEntityId = ci->TargetId.ObjectId;
                        }
                    }
                }
            }
            else if (group != null)
            {
                PartyMember* pm = hm.ContentId != 0
                    ? group->GetPartyMemberByContentId(hm.ContentId)
                    : (entityId != 0 ? group->GetPartyMemberByEntityId(entityId) : null);

                if (pm != null)
                {
                    slot.IsInZone = false;
                    slot.Name = pm->NameString;
                    slot.JobId = pm->ClassJob;
                    slot.Level = pm->Level;
                    slot.Hp = pm->CurrentHP;
                    slot.MaxHp = Math.Max(1u, pm->MaxHP);
                    slot.Mp = pm->CurrentMP;
                    slot.MaxMp = pm->MaxMP;
                    slot.ShieldPct = Math.Clamp(pm->DamageShield / 100f, 0f, 1f);
                    slot.IsDead = slot.Hp == 0;
                    slot.StatusOverrideLabel = "其他区域";
                }
                else
                {
                    slot.IsInZone = false;
                    slot.Name = hm.Name.ToString();
                    slot.Hp = 0;
                    slot.MaxHp = 1;
                    slot.StatusOverrideLabel = "离线";
                }
            }
            else
            {
                slot.IsInZone = false;
                slot.Name = hm.Name.ToString();
                slot.Hp = 0;
                slot.MaxHp = 1;
            }

            if (string.IsNullOrWhiteSpace(slot.Name))
                slot.Name = $"队员 {outCount + 1}";

            slot.HpPct = slot.IsDead ? 0f : Math.Clamp((float)slot.Hp / slot.MaxHp, 0f, 1f);
            if (slot.IsDead)
            {
                slot.ShieldPct = 0f;
                slot.StatusOverrideLabel = slot.IsRaised ? "已复活" : "战斗不能";
            }

            // Smooth per-member delayed damage trail
            if (entityId != 0)
            {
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
            }
            else
            {
                slot.TrailPct = slot.HpPct;
            }

            // Slim MP bar visibility rule
            slot.ShowMp = cfg.MpBarMode switch
            {
                PartyMpBarMode.AllMembers => slot.MaxMp > 0,
                PartyMpBarMode.HealersAndMpJobsOnly => slot.MaxMp > 0 && JobPalette.IsMpRelevantJob(slot.JobId),
                _ => false,
            };
            slot.MpPct = slot.ShowMp && slot.MaxMp > 0 ? Math.Clamp((float)slot.Mp / slot.MaxMp, 0f, 1f) : 0f;

            // Enmity rank & pct from UIState.Hate
            if (entityId != 0 && _enmityMap.TryGetValue(entityId, out var enm))
            {
                slot.EnmityRank = enm.Rank;
                slot.EnmityPct = enm.Pct;
            }

            outCount++;
        }

        // Resolve raise target teammate name in O(N<=8)
        if (cfg.ShowCastBar && cfg.CastBarShowRaiseTarget)
        {
            for (int i = 0; i < outCount; i++)
            {
                var caster = _snapshot.Members[i];
                if (!caster.IsCasting || caster.CastKind != PartyCastKind.Raise || caster.CastTargetEntityId == 0)
                    continue;
                for (int j = 0; j < outCount; j++)
                {
                    var target = _snapshot.Members[j];
                    if (target.EntityId == caster.CastTargetEntityId)
                    {
                        caster.CastTargetName = target.Name.Length > 6 ? target.Name[..6] : target.Name;
                        break;
                    }
                }
            }
        }

        _snapshot.Visible = outCount > 0;
        _snapshot.Count = outCount;
        return _snapshot;
    }

    private void BuildEnmityMap()
    {
        _enmityMap.Clear();
        _sortedEnmityIds.Clear();

        var uiState = UIState.Instance();
        if (uiState == null) return;

        int len = Math.Clamp(uiState->Hate.HateArrayLength, 0, uiState->Hate.HateInfo.Length);
        if (len <= 0) return;

        // UIState.Hate is already sorted by enmity descending (rank 1 = aggro holder 'A')
        int maxEnm = 1;
        for (int i = 0; i < len; i++)
        {
            int e = uiState->Hate.HateInfo[i].Enmity;
            if (e > maxEnm) maxEnm = e;
        }

        var span = uiState->Hate.HateInfo;
        for (int i = 0; i < len; i++)
        {
            uint eid = span[i].EntityId;
            if (eid == 0) continue;
            float pct = Math.Clamp((float)span[i].Enmity / maxEnm, 0f, 1f);
            _enmityMap[eid] = (i + 1, pct);
        }
    }

    private static void ExtractStatuses(
        PartyListConfig cfg,
        PartyMemberSnapshot slot,
        StatusManager* sm,
        ActionMetadataResolver resolver)
    {
        if (sm == null) return;

        int maxSlots = Math.Clamp(cfg.MaxStatusIcons, 0, PartyMemberSnapshot.MaxStatuses);
        var statuses = sm->Status;

        for (int i = 0; i < statuses.Length; i++)
        {
            uint id = statuses[i].StatusId;
            if (id == 0) continue;

            // Detect critical member states regardless of status icon filter
            bool isRaise = id == 148 || id == 418;
            bool isWalkingDead = id == 811;
            bool isInvuln = id is 82 or 409 or 810 or 3255 or 1836;
            bool isWeakness = id is 43 or 44;

            if (isRaise) slot.IsRaised = true;
            if (isWalkingDead) slot.InvulnKind = InvulnAlertKind.WalkingDead;
            else if (isInvuln && slot.InvulnKind == InvulnAlertKind.None) slot.InvulnKind = InvulnAlertKind.Invuln;

            var detail = resolver.ResolveStatusDetail(id);
            if (detail.CanDispel)
                slot.HasDispellableDebuff = true;

            if (!cfg.ShowStatusIcons || maxSlots <= 0 || detail.IconId == 0)
                continue;

            bool isDebuff = detail.StatusCategory == 2;
            bool isKeyMit = KeyMitigationIds.Contains(id);
            bool isCritical = detail.CanDispel || isRaise || isWalkingDead || isInvuln || isWeakness;

            bool passFilter = cfg.StatusFilter switch
            {
                PartyStatusFilterMode.DispellableAndCriticalOnly => isCritical,
                PartyStatusFilterMode.DebuffsAndKeyMitigations => isDebuff || isCritical || isKeyMit,
                _ => true,
            };
            if (!passFilter) continue;

            int score;
            if (detail.CanDispel) score = 1000;
            else if (isWalkingDead) score = 960;
            else if (isRaise) score = 940;
            else if (isInvuln) score = 920;
            else if (isWeakness) score = 800;
            else if (isDebuff) score = 700 + (255 - detail.PartyListPriority) / 4;
            else if (isKeyMit) score = 500 + (255 - detail.PartyListPriority) / 4;
            else score = 255 - detail.PartyListPriority;

            int rawStacks = statuses[i].Param & 0xFF;
            byte stacks = (detail.MaxStacks > 0 && rawStacks > 1)
                ? (byte)Math.Min(rawStacks, (int)detail.MaxStacks)
                : (byte)0;

            var entry = new PartyStatusEntry
            {
                StatusId = id,
                IconId = ActionMetadataResolver.ResolveStackedStatusIconId(in detail, statuses[i].Param),
                RemainingTime = MathF.Max(0f, statuses[i].RemainingTime),
                Stacks = stacks,
                CanDispel = detail.CanDispel,
                Category = detail.StatusCategory,
                IsInvulnOrRaise = isInvuln || isWalkingDead || isRaise,
                PriorityScore = score,
                TooltipBytes = cfg.ShowStatusTooltips ? detail.TooltipBytes : null,
            };

            InsertSorted(slot, in entry, maxSlots);
        }
    }

    private static void InsertSorted(PartyMemberSnapshot slot, in PartyStatusEntry entry, int maxSlots)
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

    private PartyListSnapshot BuildPreview(PartyListConfig cfg, int count, float dt)
    {
        _previewClock += dt;
        count = Math.Clamp(count, 1, PartyListSnapshot.MaxMembers);

        (string Name, byte Job, float HpPct, float ShieldPct, bool Dispel, InvulnAlertKind Inv, bool Dead, bool Raised, int EnmRank, float EnmPct, uint StatusIcon, float Rem, byte Stacks)[] demo =
        [
            ("光之战士", 19, 0.88f, 0.24f, false, InvulnAlertKind.Invuln,      false, false, 1, 1.00f, 11104, 6.4f, 0),  // PLD A + 神圣领域
            ("白魔法师", 24, 1.00f, 0.30f, false, InvulnAlertKind.None,        false, false, 4, 0.42f, 12611, 14.0f, 0), // WHM Overshield
            ("黑魔法师", 25, 0.62f, 0.00f, true,  InvulnAlertKind.None,        false, false, 3, 0.68f, 15002, 8.2f, 2),  // BLM 可驱散青框
            ("武士",     34, 0.00f, 0.00f, false, InvulnAlertKind.None,        true,  true,  0, 0.00f, 15009, 52.0f, 0), // SAM 已复活
            ("暗黑骑士", 32, 0.14f, 0.00f, false, InvulnAlertKind.WalkingDead, false, false, 2, 0.86f, 13108, 4.1f, 0),  // DRK 死而不僵!
            ("贤者",     40, 0.94f, 0.18f, false, InvulnAlertKind.None,        false, false, 5, 0.35f, 12951, 12.0f, 0), // SGE
            ("赤魔法师", 35, 0.72f, 0.00f, false, InvulnAlertKind.None,        false, false, 6, 0.31f, 13406, 9.5f, 0),  // RDM 残影
            ("舞者",     38, 0.81f, 0.12f, false, InvulnAlertKind.None,        false, false, 7, 0.24f, 15011, 78.0f, 0), // DNC 衰弱
        ];

        for (int i = 0; i < count; i++)
        {
            var d = demo[i];
            var slot = _snapshot.Members[i];
            slot.Clear();

            float wobble = i == 6 ? MathF.Sin(_previewClock * 1.5f) * 0.10f : 0f;
            float hpPct = d.Dead ? 0f : Math.Clamp(d.HpPct + wobble, 0.05f, 1f);

            slot.ObjectPtr = null;
            slot.EntityId = (uint)(0xF000 + i);
            slot.Name = d.Name;
            slot.JobId = d.Job;
            slot.Level = 100;
            slot.IsLocalPlayer = i == 0;
            slot.IsSelectedTarget = i == 2;
            slot.IsInZone = true;
            slot.IsDead = d.Dead;
            slot.IsRaised = d.Raised;
            slot.HasDispellableDebuff = d.Dispel;
            slot.MaxHp = d.Job is 19 or 32 ? 198000u : 142850u;
            slot.Hp = (uint)MathF.Round(slot.MaxHp * hpPct);
            slot.HpPct = hpPct;
            slot.TrailPct = i == 6 ? Math.Clamp(hpPct + 0.14f, 0f, 1f) : hpPct;
            slot.ShieldPct = d.ShieldPct;
            slot.MaxMp = 10000u;
            slot.Mp = i == 1 ? 7400u : 8800u;
            slot.ShowMp = cfg.MpBarMode switch
            {
                PartyMpBarMode.AllMembers => true,
                PartyMpBarMode.HealersAndMpJobsOnly => JobPalette.IsMpRelevantJob(d.Job),
                _ => false,
            };
            slot.MpPct = slot.ShowMp ? (float)slot.Mp / slot.MaxMp : 0f;
            slot.EnmityRank = d.EnmRank;
            slot.EnmityPct = d.EnmPct;
            slot.InvulnKind = d.Inv;
            if (d.Dead) slot.StatusOverrideLabel = d.Raised ? "已复活" : "战斗不能";

            if (cfg.ShowCastBar && !d.Dead && !(cfg.CastBarSkipSelf && slot.IsLocalPlayer))
            {
                float castLoop = (_previewClock * 0.28f) % 1f;
                if (i == 1)
                {
                    slot.IsCasting = true;
                    slot.CastKind = PartyCastKind.Raise;
                    slot.CastProgress = castLoop;
                    slot.CastRemaining = (1f - castLoop) * 6.0f;
                    slot.CastName = "复活";
                    slot.CastIconId = 200405;
                    slot.CastTargetName = "武士";
                }
                else if (i == 2 && cfg.CastBarFilter == PartyCastBarFilterMode.All)
                {
                    slot.IsCasting = true;
                    slot.CastKind = PartyCastKind.Normal;
                    slot.CastProgress = (_previewClock * 0.42f) % 1f;
                    slot.CastRemaining = (1f - slot.CastProgress) * 2.8f;
                    slot.CastName = "炽炎";
                    slot.CastIconId = 200451;
                }
                else if (i == 5 && cfg.CastBarFilter != PartyCastBarFilterMode.RaiseAndLbOnly)
                {
                    slot.IsCasting = true;
                    slot.CastKind = PartyCastKind.HealOrSupport;
                    slot.CastProgress = (_previewClock * 0.5f) % 1f;
                    slot.CastRemaining = (1f - slot.CastProgress) * 2.0f;
                    slot.CastName = "预后";
                    slot.CastIconId = 203665;
                }
            }

            if (cfg.ShowStatusIcons && cfg.MaxStatusIcons > 0)
            {
                var previewBytes = PreviewTooltips[i];
                if (previewBytes == null)
                {
                    previewBytes = d.Dispel
                        ? ActionMetadataResolver.BuildStatusTooltipBytes("演示可驱散 Debuff", "可使用康复驱散该异常状态。", true)
                        : ActionMetadataResolver.BuildStatusTooltipBytes($"{d.Name} 状态演示", "悬停可查看原生样式的多行状态说明。", false);
                    PreviewTooltips[i] = previewBytes;
                }

                slot.Statuses[0] = new PartyStatusEntry
                {
                    StatusId = (uint)(9000 + i),
                    IconId = d.StatusIcon,
                    RemainingTime = MathF.Max(1f, d.Rem - (_previewClock % 4f)),
                    Stacks = d.Stacks,
                    CanDispel = d.Dispel,
                    Category = (byte)(d.Dispel ? 2 : 1),
                    IsInvulnOrRaise = d.Inv != InvulnAlertKind.None || d.Raised,
                    PriorityScore = 900,
                    TooltipBytes = cfg.ShowStatusTooltips ? previewBytes : null,
                };
                slot.StatusCount = 1;
            }
        }

        _snapshot.Visible = true;
        _snapshot.Count = count;
        return _snapshot;
    }

    public void Reset()
    {
        _trailPcts.Clear();
        _castGuard.Reset();
    }
}
