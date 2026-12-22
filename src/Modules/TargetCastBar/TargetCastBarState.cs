using System;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace FElvUI.Modules.TargetCastBar;

internal readonly struct TargetCastRenderSnapshot
{
    public readonly bool Visible;
    public readonly CastVisualState State;
    public readonly string SpellName;
    public readonly string CastTargetName;
    public readonly uint IconId;
    public readonly float Elapsed;
    public readonly float Total;
    public readonly float Progress;
    public readonly float Alpha;
    public readonly bool Interruptible;
    public readonly bool IsFriendly;
    public readonly float PulsePhase;

    public TargetCastRenderSnapshot(
        bool visible,
        CastVisualState state,
        string spellName,
        string castTargetName,
        uint iconId,
        float elapsed,
        float total,
        float progress,
        float alpha,
        bool interruptible,
        bool isFriendly,
        float pulsePhase)
    {
        Visible = visible;
        State = state;
        SpellName = spellName;
        CastTargetName = castTargetName;
        IconId = iconId;
        Elapsed = elapsed;
        Total = total;
        Progress = progress;
        Alpha = alpha;
        Interruptible = interruptible;
        IsFriendly = isFriendly;
        PulsePhase = pulsePhase;
    }

    public static TargetCastRenderSnapshot Hidden => default;
}

/// <summary>
/// Tracks live casts for the current target with instant reset on target switch (zero false interrupts),
/// replay playback-speed synchronization, cast-target resolution, and interrupt/complete fades.
/// </summary>
internal sealed unsafe class TargetCastBarState
{
    private const float HardSyncThresholdSec = 0.06f;

    private readonly CastStaleGuard _castGuard = new();
    private uint _trackedEntityId;
    private CastVisualState _state = CastVisualState.Idle;
    private bool _wasCasting;
    private uint _lastActionKey;
    private string _spellName = string.Empty;
    private string _castTargetName = string.Empty;
    private uint _iconId;
    private bool _interruptible;
    private bool _isFriendly;
    private float _displayElapsed;
    private float _lastRawElapsed;
    private float _lastTotal;
    private float _fadeTimer;
    private float _clock;

    private float _previewClock;
    private TargetCastPreviewMode _lastPreviewMode = TargetCastPreviewMode.Off;

    public TargetCastRenderSnapshot Update(
        TargetCastBarConfig cfg,
        in UiFrameContext ctx,
        IObjectTable objectTable,
        ActionMetadataResolver resolver,
        TargetCastPreviewMode previewMode,
        IPluginLog log)
    {
        float dt = ctx.DeltaTime;
        _clock += dt;
        float pulsePhase = 0.5f + 0.5f * MathF.Sin(_clock * 8.5f);

        var replay = NativeCastInfoHelper.GetReplayState();
        _castGuard.BeginFrame(in replay, dt);

        if (previewMode != TargetCastPreviewMode.Off)
            return BuildPreview(cfg, previewMode, dt, pulsePhase);

        GameObject* target = ctx.Target;
        bool hudLayoutPreview = ctx.IsHudLayoutOpen && cfg.AnchorToVanillaHud && cfg.PreviewInHudLayout;

        if (target == null || (cfg.SkipSelfTarget && ctx.LocalPlayer != null && target == (GameObject*)ctx.LocalPlayer))
        {
            ResetTracking();
            if (hudLayoutPreview || (ctx.UnlockDragging && !cfg.AnchorToVanillaHud))
                return BuildPreview(cfg, TargetCastPreviewMode.NormalEnemy, dt, pulsePhase);
            return TargetCastRenderSnapshot.Hidden;
        }

        bool validKind = target->ObjectKind is ObjectKind.Pc or ObjectKind.BattleNpc;
        if (!validKind || !target->IsCharacter())
        {
            ResetTracking();
            if (hudLayoutPreview || (ctx.UnlockDragging && !cfg.AnchorToVanillaHud))
                return BuildPreview(cfg, TargetCastPreviewMode.NormalEnemy, dt, pulsePhase);
            return TargetCastRenderSnapshot.Hidden;
        }

        uint entityId = target->EntityId;
        if (entityId != _trackedEntityId)
        {
            // Never carry interrupt/fade animation across different targets
            ResetTracking();
            _trackedEntityId = entityId;
        }

        Character* ch = (Character*)target;
        bool isPlayerObj = target->ObjectKind == ObjectKind.Pc;
        bool isHostile = !isPlayerObj && target->ObjectKind == ObjectKind.BattleNpc &&
                         ch->BattleNpcSubKind != BattleNpcSubKind.Buddy &&
                         ch->BattleNpcSubKind != BattleNpcSubKind.Pet;
        bool isFriendly = !isHostile;

        if (isFriendly && !cfg.ShowFriendlyTargetCasts)
        {
            ResetTracking();
            return TargetCastRenderSnapshot.Hidden;
        }

        CastInfo* ci = ch->GetCastInfo();
        bool isCastingNow = _castGuard.IsCastActive(entityId, ch, ci, in replay, dt, log);

        if (isCastingNow && ci != null)
        {
            var actionType = (ActionType)ci->ActionType;
            uint actionId = ci->ActionId;
            uint actionKey = ((uint)actionType << 24) ^ actionId;
            float rawElapsed = Math.Clamp(ci->CurrentCastTime, 0f, ci->TotalCastTime);
            float total = ci->TotalCastTime;

            _interruptible = isHostile && ci->Interruptible;
            _isFriendly = isFriendly;

            if (!_wasCasting || actionKey != _lastActionKey || _state != CastVisualState.Casting)
            {
                _wasCasting = true;
                _lastActionKey = actionKey;
                _state = CastVisualState.Casting;
                _displayElapsed = rawElapsed;
                _lastRawElapsed = rawElapsed;
                _lastTotal = total;
                _fadeTimer = 0f;

                var meta = resolver.ResolveAction(actionType, actionId);
                _spellName = string.IsNullOrEmpty(meta.Name) ? "咏唱中" : meta.Name;
                _iconId = meta.IconId;
                _castTargetName = ResolveCastTargetName(cfg, ci->TargetId, entityId, objectTable);
            }
            else
            {
                bool replayPaused = _castGuard.IsReplayEffectivelyPaused(in replay);
                _lastRawElapsed = rawElapsed;
                float advDt = replayPaused ? 0f : (replay.InReplay ? dt * replay.PlaybackSpeed : dt);

                _displayElapsed += advDt;
                float drift = rawElapsed - _displayElapsed;
                if (MathF.Abs(drift) > HardSyncThresholdSec)
                    _displayElapsed = rawElapsed;
                else
                    _displayElapsed += drift * Math.Clamp(dt * 12f, 0f, 1f);

                _displayElapsed = Math.Clamp(_displayElapsed, 0f, total);
                _lastTotal = total;

                if (cfg.ShowCastTarget && string.IsNullOrEmpty(_castTargetName))
                    _castTargetName = ResolveCastTargetName(cfg, ci->TargetId, entityId, objectTable);
            }

            float progress = total > 0.001f ? Math.Clamp(_displayElapsed / total, 0f, 1f) : 0f;
            return new TargetCastRenderSnapshot(
                visible: true,
                state: CastVisualState.Casting,
                spellName: _spellName,
                castTargetName: cfg.ShowCastTarget ? _castTargetName : string.Empty,
                iconId: _iconId,
                elapsed: _displayElapsed,
                total: total,
                progress: progress,
                alpha: 1f,
                interruptible: _interruptible,
                isFriendly: _isFriendly,
                pulsePhase: pulsePhase);
        }

        // Just stopped casting on the same target (or stale cast suppressed)
        if (_wasCasting && _state == CastVisualState.Casting)
        {
            _wasCasting = false;
            bool staleSuppressed = ci != null && ci->IsCasting;
            bool targetAlive = !ch->IsDead() && ch->CharacterData.Health > 0;
            float remaining = MathF.Max(0f, _lastTotal - _lastRawElapsed);
            float slideMargin = replay.InReplay ? 0.65f : 0.35f;

            if (staleSuppressed)
            {
                _state = CastVisualState.Idle;
            }
            else if (cfg.ShowInterruptedState && targetAlive && _lastRawElapsed > 0.05f && _lastTotal >= 0.40f && remaining > slideMargin)
            {
                _state = CastVisualState.Interrupted;
                _fadeTimer = 0f;
            }
            else if (cfg.CompletedFadeSec > 0.02f && _lastRawElapsed > 0.05f)
            {
                _state = CastVisualState.Completed;
                _fadeTimer = 0f;
            }
            else
            {
                _state = CastVisualState.Idle;
            }
        }

        if (_state == CastVisualState.Interrupted)
        {
            _fadeTimer += dt;
            float hold = Math.Max(0f, cfg.InterruptedHoldSec);
            float fade = Math.Max(0.05f, cfg.InterruptedFadeSec);
            if (_fadeTimer >= hold + fade)
            {
                _state = CastVisualState.Idle;
            }
            else
            {
                float alpha = _fadeTimer <= hold ? 1f : Math.Clamp(1f - (_fadeTimer - hold) / fade, 0f, 1f);
                return new TargetCastRenderSnapshot(
                    visible: true,
                    state: CastVisualState.Interrupted,
                    spellName: string.IsNullOrWhiteSpace(cfg.InterruptedText) ? "已中断" : cfg.InterruptedText,
                    castTargetName: string.Empty,
                    iconId: _iconId,
                    elapsed: _displayElapsed,
                    total: _lastTotal,
                    progress: _lastTotal > 0.001f ? Math.Clamp(_displayElapsed / _lastTotal, 0f, 1f) : 1f,
                    alpha: alpha,
                    interruptible: false,
                    isFriendly: _isFriendly,
                    pulsePhase: pulsePhase);
            }
        }
        else if (_state == CastVisualState.Completed)
        {
            _fadeTimer += dt;
            float fade = Math.Max(0.05f, cfg.CompletedFadeSec);
            if (_fadeTimer >= fade)
            {
                _state = CastVisualState.Idle;
            }
            else
            {
                float alpha = Math.Clamp(1f - _fadeTimer / fade, 0f, 1f);
                return new TargetCastRenderSnapshot(
                    visible: true,
                    state: CastVisualState.Completed,
                    spellName: _spellName,
                    castTargetName: cfg.ShowCastTarget ? _castTargetName : string.Empty,
                    iconId: _iconId,
                    elapsed: _lastTotal,
                    total: _lastTotal,
                    progress: 1f,
                    alpha: alpha,
                    interruptible: false,
                    isFriendly: _isFriendly,
                    pulsePhase: pulsePhase);
            }
        }

        if (hudLayoutPreview || (ctx.UnlockDragging && !cfg.AnchorToVanillaHud))
            return BuildPreview(cfg, TargetCastPreviewMode.NormalEnemy, dt, pulsePhase);

        return TargetCastRenderSnapshot.Hidden;
    }

    private static string ResolveCastTargetName(
        TargetCastBarConfig cfg,
        GameObjectId castTargetId,
        uint casterEntityId,
        IObjectTable objectTable)
    {
        if (!cfg.ShowCastTarget) return string.Empty;
        uint targetEid = (uint)castTargetId.ObjectId;
        if (targetEid == 0 || targetEid == 0xE0000000u || targetEid == casterEntityId)
            return string.Empty;

        var obj = objectTable.SearchByEntityId(targetEid);
        return obj != null ? obj.Name.TextValue : string.Empty;
    }

    private TargetCastRenderSnapshot BuildPreview(
        TargetCastBarConfig cfg,
        TargetCastPreviewMode mode,
        float dt,
        float pulsePhase)
    {
        if (mode != _lastPreviewMode)
        {
            _lastPreviewMode = mode;
            _previewClock = 0f;
        }
        _previewClock += dt;

        const float total = 3.2f;
        float elapsed = _previewClock % total;
        float prog = Math.Clamp(elapsed / total, 0f, 1f);

        return mode switch
        {
            TargetCastPreviewMode.Interruptible => new TargetCastRenderSnapshot(
                true, CastVisualState.Casting, "暗影震爆", "战士", 212103, elapsed, total, prog, 1f,
                interruptible: true, isFriendly: false, pulsePhase: pulsePhase),
            TargetCastPreviewMode.Friendly => new TargetCastRenderSnapshot(
                true, CastVisualState.Casting, "救疗", "黑魔法师", 212103, elapsed, total, prog, 1f,
                interruptible: false, isFriendly: true, pulsePhase: pulsePhase),
            TargetCastPreviewMode.Interrupted => new TargetCastRenderSnapshot(
                true, CastVisualState.Interrupted, string.IsNullOrWhiteSpace(cfg.InterruptedText) ? "已中断" : cfg.InterruptedText,
                string.Empty, 212103, 1.4f, total, 0.44f, 1f,
                interruptible: false, isFriendly: false, pulsePhase: pulsePhase),
            _ => new TargetCastRenderSnapshot(
                true, CastVisualState.Casting, "死刑·碎裂斩", "骑士", 212103, elapsed, total, prog, 1f,
                interruptible: false, isFriendly: false, pulsePhase: pulsePhase),
        };
    }

    private void ResetTracking()
    {
        _trackedEntityId = 0;
        _wasCasting = false;
        _lastActionKey = 0;
        _state = CastVisualState.Idle;
        _spellName = string.Empty;
        _castTargetName = string.Empty;
        _iconId = 0;
        _interruptible = false;
        _isFriendly = false;
        _displayElapsed = 0f;
        _lastRawElapsed = 0f;
        _lastTotal = 0f;
        _fadeTimer = 0f;
    }

    public void Reset()
    {
        ResetTracking();
        _castGuard.Reset();
        _previewClock = 0f;
        _lastPreviewMode = TargetCastPreviewMode.Off;
    }
}
