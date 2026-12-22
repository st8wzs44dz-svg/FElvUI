using System;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.UI.Arrays;

namespace FElvUI.Modules.UnitFrames;

internal enum ResourceKind
{
    None = 0,
    Mp = 1,
    Gp = 2,
    Cp = 3,
}

internal enum InvulnAlertKind
{
    None = 0,
    Invuln = 1,
    WalkingDead = 2,
}

internal readonly unsafe struct UnitFrameSnapshot
{
    public readonly bool Visible;
    public readonly GameObject* ObjectPtr;

    public readonly string Name;
    public readonly byte Level;
    public readonly byte JobId;
    public readonly bool IsPlayerObj;
    public readonly bool IsHostile;
    public readonly bool IsNeutral;
    public readonly bool IsDead;
    public readonly uint EnemyIconId;

    public readonly uint Hp;
    public readonly uint MaxHp;
    public readonly float HpPct;
    public readonly float TrailPct;
    public readonly float ShieldPct;

    public readonly ResourceKind ResourceKind;
    public readonly uint Resource;
    public readonly uint MaxResource;
    public readonly float ResourcePct;

    public readonly InvulnAlertKind InvulnKind;
    public readonly string InvulnLabel;

    public readonly bool HasDistance;
    public readonly float DistanceYalms;

    public readonly bool HasTot;
    public readonly string TotName;
    public readonly float TotHpPct;
    public readonly byte TotJobId;
    public readonly bool TotIsHostile;
    public readonly GameObject* TotObjectPtr;

    public readonly bool HasCast;
    public readonly string CastName;
    public readonly float CastProgress;
    public readonly float CastRemaining;
    public readonly bool CastInterruptible;

    public UnitFrameSnapshot(
        bool visible,
        GameObject* objectPtr,
        string name,
        byte level,
        byte jobId,
        bool isPlayerObj,
        bool isHostile,
        bool isNeutral,
        bool isDead,
        uint hp,
        uint maxHp,
        float hpPct,
        float trailPct,
        float shieldPct,
        ResourceKind resourceKind,
        uint resource,
        uint maxResource,
        float resourcePct,
        InvulnAlertKind invulnKind,
        string invulnLabel,
        bool hasDistance,
        float distanceYalms,
        bool hasTot,
        string totName,
        float totHpPct,
        byte totJobId,
        bool totIsHostile,
        GameObject* totObjectPtr,
        bool hasCast,
        string castName,
        float castProgress,
        float castRemaining,
        bool castInterruptible,
        uint enemyIconId = 0)
    {
        Visible = visible;
        ObjectPtr = objectPtr;
        Name = name;
        Level = level;
        JobId = jobId;
        IsPlayerObj = isPlayerObj;
        IsHostile = isHostile;
        IsNeutral = isNeutral;
        IsDead = isDead;
        Hp = hp;
        MaxHp = maxHp;
        HpPct = hpPct;
        TrailPct = trailPct;
        ShieldPct = shieldPct;
        ResourceKind = resourceKind;
        Resource = resource;
        MaxResource = maxResource;
        ResourcePct = resourcePct;
        InvulnKind = invulnKind;
        InvulnLabel = invulnLabel;
        HasDistance = hasDistance;
        DistanceYalms = distanceYalms;
        HasTot = hasTot;
        TotName = totName;
        TotHpPct = totHpPct;
        TotJobId = totJobId;
        TotIsHostile = totIsHostile;
        TotObjectPtr = totObjectPtr;
        HasCast = hasCast;
        CastName = castName;
        CastProgress = castProgress;
        CastRemaining = castRemaining;
        CastInterruptible = castInterruptible;
        EnemyIconId = enemyIconId;
    }

    public static UnitFrameSnapshot Hidden => default;
}

/// <summary>
/// Extracts live FFXIV unit data (HP/Shield/Trail/MP·GP·CP/Invuln/Distance/ToT/FocusCast)
/// and provides smooth preview snapshots for settings & native HUD Layout alignment.
/// </summary>
internal sealed unsafe class UnitFrameState
{
    private readonly CastStaleGuard _castGuard = new();
    private readonly UnitFrameKind _kind;
    private uint _lastEntityId;
    private float _trailPct = 1f;
    private float _previewClock;
    private UnitFramePreviewMode _lastPreviewMode = UnitFramePreviewMode.Off;

    public UnitFrameState(UnitFrameKind kind)
    {
        _kind = kind;
    }

    public UnitFrameSnapshot Update(
        UnitFrameConfig cfg,
        in UiFrameContext ctx,
        IObjectTable objectTable,
        ActionMetadataResolver resolver,
        UnitFramePreviewMode previewMode)
    {
        float dt = ctx.DeltaTime;
        var replay = NativeCastInfoHelper.GetReplayState();
        _castGuard.BeginFrame(in replay, dt);

        if (previewMode != UnitFramePreviewMode.Off)
            return BuildPreviewSnapshot(cfg, previewMode, dt, ctx.JobId);

        GameObject* obj = _kind switch
        {
            UnitFrameKind.Target => ctx.Target,
            UnitFrameKind.FocusTarget => ctx.FocusTarget,
            _ => (GameObject*)ctx.LocalPlayer,
        };

        bool hudLayoutPreview = ctx.IsHudLayoutOpen && cfg.AnchorToVanillaHud && cfg.PreviewInHudLayout;
        if (obj == null)
        {
            _lastEntityId = 0;
            if (hudLayoutPreview)
                return BuildHudLayoutPreview(cfg, ctx.JobId);
            if (ctx.UnlockDragging && !cfg.AnchorToVanillaHud)
                return BuildHudLayoutPreview(cfg, ctx.JobId);
            return UnitFrameSnapshot.Hidden;
        }

        if (!ctx.InCombat && !cfg.ShowOutOfCombat && !hudLayoutPreview && !(ctx.UnlockDragging && !cfg.AnchorToVanillaHud))
            return UnitFrameSnapshot.Hidden;

        bool isChar = obj->IsCharacter();
        Character* ch = isChar ? (Character*)obj : null;

        uint hp = ch != null ? ch->CharacterData.Health : 1u;
        uint maxHp = ch != null ? Math.Max(1u, ch->CharacterData.MaxHealth) : 1u;
        byte shieldByte = ch != null ? ch->CharacterData.ShieldValue : (byte)0;
        byte jobId = ch != null ? ch->CharacterData.ClassJob : (byte)0;
        byte level = ch != null ? ch->CharacterData.Level : (byte)0;
        bool isDead = ch != null && (ch->IsDead() || hp == 0);
        string rawName = obj->NameString;
        if (string.IsNullOrWhiteSpace(rawName))
            rawName = _kind switch { UnitFrameKind.Target => "目标", UnitFrameKind.FocusTarget => "焦点目标", _ => "玩家" };

        bool isPlayerObj = obj->ObjectKind == ObjectKind.Pc;
        bool isHostile = !isPlayerObj && obj->ObjectKind == ObjectKind.BattleNpc &&
                         (ch != null && ch->BattleNpcSubKind != BattleNpcSubKind.Buddy && ch->BattleNpcSubKind != BattleNpcSubKind.Pet);
        bool isNeutral = !isPlayerObj && obj->ObjectKind == ObjectKind.EventNpc;

        float hpPct = isDead ? 0f : Math.Clamp((float)hp / maxHp, 0f, 1f);
        float shieldPct = isDead ? 0f : Math.Clamp(shieldByte / 100f, 0f, 1f);

        // Reset damage trail instantaneously on target change
        if (obj->EntityId != _lastEntityId)
        {
            _lastEntityId = obj->EntityId;
            _trailPct = hpPct;
        }
        else if (_trailPct > hpPct)
        {
            float speed = Math.Clamp(cfg.DamageTrailSpeed, 0.5f, 15f);
            _trailPct = MathF.Max(hpPct, _trailPct - (_trailPct - hpPct) * MathF.Min(1f, dt * speed) - dt * 0.03f);
        }
        else
        {
            _trailPct = hpPct;
        }

        // Adaptive Resource (MP / GP / CP)
        ResourceKind resKind = ResourceKind.None;
        uint res = 0, maxRes = 0;
        float resPct = 0f;
        if (cfg.ShowResourceBar && ch != null)
        {
            if (_kind == UnitFrameKind.Player && JobPalette.IsGatherer(jobId))
            {
                resKind = ResourceKind.Gp;
                res = ch->CharacterData.GatheringPoints;
                maxRes = ch->CharacterData.MaxGatheringPoints;
            }
            else if (_kind == UnitFrameKind.Player && JobPalette.IsCrafter(jobId))
            {
                resKind = ResourceKind.Cp;
                res = ch->CharacterData.CraftingPoints;
                maxRes = ch->CharacterData.MaxCraftingPoints;
            }
            else
            {
                bool shouldShowMp = !cfg.AutoCollapseNonMpJobs || !isPlayerObj || JobPalette.IsMpRelevantJob(jobId);
                if (shouldShowMp && ch->CharacterData.MaxMana > 0)
                {
                    resKind = ResourceKind.Mp;
                    res = ch->CharacterData.Mana;
                    maxRes = ch->CharacterData.MaxMana;
                }
            }

            if (resKind != ResourceKind.None && maxRes > 0)
                resPct = Math.Clamp((float)res / maxRes, 0f, 1f);
            else
                resKind = ResourceKind.None;
        }

        // Tank Invuln / Walking Dead status scan
        InvulnAlertKind invulnKind = InvulnAlertKind.None;
        string invulnLabel = string.Empty;
        if (cfg.EnableInvulnHighlight && ch != null && !isDead)
            ScanInvulnStatuses(ch, out invulnKind, out invulnLabel);

        // Hitbox-corrected distance in yalms (Target / optional)
        bool hasDist = false;
        float distYalms = 0f;
        if (cfg.ShowDistance && ctx.LocalPlayer != null && obj != (GameObject*)ctx.LocalPlayer)
        {
            float dx = obj->Position.X - ctx.LocalPlayer->Position.X;
            float dz = obj->Position.Z - ctx.LocalPlayer->Position.Z;
            float distXZ = MathF.Sqrt(dx * dx + dz * dz);
            distYalms = MathF.Max(0f, distXZ - obj->HitboxRadius - ctx.LocalPlayer->HitboxRadius);
            hasDist = true;
        }

        // Target of Target (ToT)
        bool hasTot = false;
        string totName = string.Empty;
        float totHpPct = 0f;
        byte totJobId = 0;
        bool totHostile = false;
        GameObject* totPtr = null;
        if (cfg.ShowTargetOfTarget && ch != null)
        {
            var totId = ch->GetTargetId();
            if (totId.ObjectId != 0 && totId.ObjectId != 0xE0000000UL)
            {
                var foundTot = objectTable.SearchById(totId.ObjectId);
                if (foundTot != null && foundTot.Address != 0)
                {
                    totPtr = (GameObject*)foundTot.Address;
                    totName = totPtr->NameString;
                    if (totPtr->IsCharacter())
                    {
                        var totCh = (Character*)totPtr;
                        uint tHp = totCh->CharacterData.Health;
                        uint tMax = Math.Max(1u, totCh->CharacterData.MaxHealth);
                        totHpPct = totCh->IsDead() || tHp == 0 ? 0f : Math.Clamp((float)tHp / tMax, 0f, 1f);
                        totJobId = totCh->CharacterData.ClassJob;
                        totHostile = totPtr->ObjectKind == ObjectKind.BattleNpc &&
                                     totCh->BattleNpcSubKind != BattleNpcSubKind.Buddy &&
                                     totCh->BattleNpcSubKind != BattleNpcSubKind.Pet;
                    }
                    else
                    {
                        totHpPct = 1f;
                    }
                    hasTot = !string.IsNullOrEmpty(totName);
                }
            }
        }

        // Embedded mini-castbar (Focus Target default ON)
        bool hasCast = false;
        string castName = string.Empty;
        float castProgress = 0f;
        float castRemaining = 0f;
        bool castInterruptible = false;
        if (cfg.ShowEmbeddedCastBar && ch != null)
        {
            var ci = ch->GetCastInfo();
            if (_castGuard.IsCastActive(obj->EntityId, ch, ci, in replay, dt))
            {
                hasCast = true;
                var meta = resolver.ResolveAction((ActionType)ci->ActionType, ci->ActionId);
                castName = string.IsNullOrEmpty(meta.Name) ? "咏唱中..." : meta.Name;
                castProgress = Math.Clamp(ci->CurrentCastTime / ci->TotalCastTime, 0f, 1f);
                castRemaining = MathF.Max(0f, ci->TotalCastTime - ci->CurrentCastTime);
                castInterruptible = ci->Interruptible;
            }
        }

        uint enemyIconId = 0;
        if (isHostile && cfg.ShowEnemyIcon)
        {
            enemyIconId = obj->NamePlateIconId;
            if (enemyIconId == 0)
            {
                var npNum = NamePlateNumberArray.Instance();
                if (npNum != null)
                {
                    var objData = npNum->ObjectData;
                    int npCount = Math.Clamp(npNum->ActiveNamePlateCount, 0, objData.Length);
                    for (int i = 0; i < npCount; i++)
                    {
                        if (objData[i].EntityId != obj->EntityId) continue;
                        if (objData[i].NameIconId > 0)
                            enemyIconId = (uint)objData[i].NameIconId;
                        break;
                    }
                }
            }
        }

        return new UnitFrameSnapshot(
            visible: true,
            objectPtr: obj,
            name: rawName,
            level: level,
            jobId: jobId,
            isPlayerObj: isPlayerObj,
            isHostile: isHostile,
            isNeutral: isNeutral,
            isDead: isDead,
            hp: hp,
            maxHp: maxHp,
            hpPct: hpPct,
            trailPct: _trailPct,
            shieldPct: shieldPct,
            resourceKind: resKind,
            resource: res,
            maxResource: maxRes,
            resourcePct: resPct,
            invulnKind: invulnKind,
            invulnLabel: invulnLabel,
            hasDistance: hasDist,
            distanceYalms: distYalms,
            hasTot: hasTot,
            totName: totName,
            totHpPct: totHpPct,
            totJobId: totJobId,
            totIsHostile: totHostile,
            totObjectPtr: totPtr,
            hasCast: hasCast,
            castName: castName,
            castProgress: castProgress,
            castRemaining: castRemaining,
            castInterruptible: castInterruptible,
            enemyIconId: enemyIconId);
    }

    private static void ScanInvulnStatuses(Character* ch, out InvulnAlertKind kind, out string label)
    {
        kind = InvulnAlertKind.None;
        label = string.Empty;

        var sm = ch->GetStatusManager();
        if (sm == null) return;

        var statuses = sm->Status;
        for (int i = 0; i < statuses.Length; i++)
        {
            uint id = statuses[i].StatusId;
            if (id == 0) continue;
            switch (id)
            {
                case 811:
                    kind = InvulnAlertKind.WalkingDead;
                    label = "死而不僵!";
                    return;
                case 82:
                    kind = InvulnAlertKind.Invuln;
                    label = "神圣领域";
                    return;
                case 409:
                    kind = InvulnAlertKind.Invuln;
                    label = "死斗";
                    return;
                case 810:
                    kind = InvulnAlertKind.Invuln;
                    label = "行尸走肉";
                    return;
                case 3255:
                    kind = InvulnAlertKind.Invuln;
                    label = "重生";
                    return;
                case 1836:
                    kind = InvulnAlertKind.Invuln;
                    label = "超火流星";
                    return;
            }
        }
    }

    private UnitFrameSnapshot BuildHudLayoutPreview(UnitFrameConfig cfg, byte localJobId)
    {
        byte job = localJobId > 0 ? localJobId : (byte)25; // BLM fallback
        bool isEnemy = _kind == UnitFrameKind.Target || _kind == UnitFrameKind.FocusTarget;
        string name = _kind switch
        {
            UnitFrameKind.Target => "目标血条 (界面设置对齐)",
            UnitFrameKind.FocusTarget => "焦点目标 (界面设置对齐)",
            _ => "玩家血条 (界面设置对齐)",
        };

        return new UnitFrameSnapshot(
            visible: true,
            objectPtr: null,
            name: name,
            level: 100,
            jobId: job,
            isPlayerObj: !isEnemy,
            isHostile: isEnemy,
            isNeutral: false,
            isDead: false,
            hp: isEnemy ? 48500000u : 142850u,
            maxHp: isEnemy ? 65000000u : 142850u,
            hpPct: isEnemy ? 0.746f : 1.0f,
            trailPct: isEnemy ? 0.84f : 1.0f,
            shieldPct: isEnemy ? 0f : 0.28f,
            resourceKind: cfg.ShowResourceBar ? ResourceKind.Mp : ResourceKind.None,
            resource: 8200u,
            maxResource: 10000u,
            resourcePct: 0.82f,
            invulnKind: InvulnAlertKind.None,
            invulnLabel: string.Empty,
            hasDistance: cfg.ShowDistance,
            distanceYalms: 18.4f,
            hasTot: cfg.ShowTargetOfTarget,
            totName: "主坦克",
            totHpPct: 0.92f,
            totJobId: 19, // PLD
            totIsHostile: false,
            totObjectPtr: null,
            hasCast: cfg.ShowEmbeddedCastBar,
            castName: "毁灭死刑",
            castProgress: 0.62f,
            castRemaining: 1.9f,
            castInterruptible: false,
            enemyIconId: isEnemy ? 61703u : 0u);
    }

    private UnitFrameSnapshot BuildPreviewSnapshot(UnitFrameConfig cfg, UnitFramePreviewMode mode, float dt, byte localJobId)
    {
        if (mode != _lastPreviewMode)
        {
            _lastPreviewMode = mode;
            _previewClock = 0f;
        }
        _previewClock += dt;

        byte job = localJobId > 0 ? localJobId : (byte)25;
        bool isEnemy = _kind == UnitFrameKind.Target || _kind == UnitFrameKind.FocusTarget;
        string name = _kind switch
        {
            UnitFrameKind.Target => "领主·演示目标",
            UnitFrameKind.FocusTarget => "焦点·演示首领",
            _ => "光之战士",
        };

        float hpPct = 0.85f;
        float trailPct = 0.85f;
        float shieldPct = 0f;
        InvulnAlertKind invKind = InvulnAlertKind.None;
        string invLabel = string.Empty;

        switch (mode)
        {
            case UnitFramePreviewMode.OvershieldAndTrail:
                hpPct = 0.68f + MathF.Sin(_previewClock * 1.4f) * 0.22f;
                hpPct = Math.Clamp(hpPct, 0.35f, 1.0f);
                trailPct = Math.Clamp(hpPct + 0.14f, 0f, 1f);
                shieldPct = 0.30f;
                break;

            case UnitFramePreviewMode.LowHpAlert:
                hpPct = 0.18f;
                trailPct = 0.29f;
                break;

            case UnitFramePreviewMode.TankInvuln:
                hpPct = 0.08f;
                trailPct = 0.22f;
                invKind = _previewClock % 4f < 2f ? InvulnAlertKind.Invuln : InvulnAlertKind.WalkingDead;
                invLabel = invKind == InvulnAlertKind.WalkingDead ? "死而不僵!" : "神圣领域";
                break;

            default:
                hpPct = isEnemy ? 0.746f : 1.0f;
                trailPct = hpPct;
                shieldPct = isEnemy ? 0f : 0.18f;
                break;
        }

        uint maxHp = isEnemy ? 65000000u : 142850u;
        uint hp = (uint)MathF.Round(maxHp * hpPct);

        return new UnitFrameSnapshot(
            visible: true,
            objectPtr: null,
            name: name,
            level: 100,
            jobId: job,
            isPlayerObj: !isEnemy,
            isHostile: isEnemy,
            isNeutral: false,
            isDead: false,
            hp: hp,
            maxHp: maxHp,
            hpPct: hpPct,
            trailPct: trailPct,
            shieldPct: shieldPct,
            resourceKind: cfg.ShowResourceBar ? ResourceKind.Mp : ResourceKind.None,
            resource: 7800u,
            maxResource: 10000u,
            resourcePct: 0.78f,
            invulnKind: invKind,
            invulnLabel: invLabel,
            hasDistance: cfg.ShowDistance,
            distanceYalms: mode == UnitFramePreviewMode.LowHpAlert ? 27.6f : 14.2f,
            hasTot: cfg.ShowTargetOfTarget,
            totName: "主坦克",
            totHpPct: 0.88f,
            totJobId: 19,
            totIsHostile: false,
            totObjectPtr: null,
            hasCast: cfg.ShowEmbeddedCastBar,
            castName: "坦克死刑",
            castProgress: (_previewClock * 0.35f) % 1f,
            castRemaining: 3.0f * (1f - ((_previewClock * 0.35f) % 1f)),
            castInterruptible: mode == UnitFramePreviewMode.LowHpAlert,
            enemyIconId: isEnemy ? 61703u : 0u);
    }

    public void Reset()
    {
        _lastEntityId = 0;
        _trailPct = 1f;
        _castGuard.Reset();
    }
}
