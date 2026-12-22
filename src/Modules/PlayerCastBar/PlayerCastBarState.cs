using System;
using FElvUI.Core;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Arrays;

namespace FElvUI.Modules.PlayerCastBar;

internal enum CastVisualState
{
    Idle = 0,
    Casting = 1,
    Channeling = 2,
    Interrupted = 3,
    Completed = 4,
}

internal readonly struct CastRenderSnapshot
{
    public readonly bool Visible;
    public readonly CastVisualState State;
    public readonly string SpellName;
    public readonly uint IconId;
    public readonly float Elapsed;
    public readonly float Total;
    public readonly float Progress; // 0..1 visual fill fraction (1->0 for channeling)
    public readonly float Alpha;    // 0..1 fade alpha
    public readonly float LatencyMs;
    public readonly bool InSlidecastWindow;

    public CastRenderSnapshot(
        bool visible,
        CastVisualState state,
        string spellName,
        uint iconId,
        float elapsed,
        float total,
        float progress,
        float alpha,
        float latencyMs,
        bool inSlidecastWindow)
    {
        Visible = visible;
        State = state;
        SpellName = spellName;
        IconId = iconId;
        Elapsed = elapsed;
        Total = total;
        Progress = progress;
        Alpha = alpha;
        LatencyMs = latencyMs;
        InSlidecastWindow = inSlidecastWindow;
    }

    public static CastRenderSnapshot Hidden => default;
}

/// <summary>
/// Finite state machine driving the Player Castbar with high-refresh interpolation,
/// interrupt/completion fade transitions, channeling status tracking, and live preview modes.
/// </summary>
internal sealed unsafe class PlayerCastBarState
{
    private const float InterruptMinTotalSec     = 0.25f;
    private const float InterruptRemainingMargin = 0.15f;
    private const float HardSyncThresholdSec     = 0.06f;

    private readonly CastStaleGuard _castGuard = new();
    private CastVisualState _state = CastVisualState.Idle;
    private bool _wasCasting;
    private uint _lastActionKey;
    private string _spellName = string.Empty;
    private uint _iconId;
    private float _displayElapsed;
    private float _lastRawElapsed;
    private float _lastTotal;
    private float _fadeTimer;
    private bool _loggedReplayCastDiag;

    // Channeling tracking
    private uint _activeChannelStatusId;
    private float _channelTotalDuration;
    private float _channelDisplayRemaining;

    // Preview animation clock
    private float _previewClock;
    private CastPreviewMode _lastPreviewMode = CastPreviewMode.Off;

    public CastRenderSnapshot Update(
        PlayerCastBarConfig cfg,
        in UiFrameContext ctx,
        ActionMetadataResolver resolver,
        CastPreviewMode previewMode)
    {
        float dt = ctx.DeltaTime;
        float activeLatencyMs = ResolveLatencyMs(cfg, ctx);

        // Live preview mode takes priority (also show a gentle normal bar when UnlockDragging & Idle)
        if (previewMode != CastPreviewMode.Off)
            return BuildPreviewSnapshot(cfg, previewMode, dt, activeLatencyMs);

        if (ctx.LocalPlayer != null)
        {
            var replay = NativeCastInfoHelper.GetReplayState();
            _castGuard.BeginFrame(in replay, dt);
            bool inReplay = replay.InReplay;
            var castInfo = ctx.LocalPlayer->GetCastInfo();
            bool isCastingNow = _castGuard.IsCastActive(ctx.LocalPlayer->EntityId, ctx.LocalPlayer, castInfo, in replay, dt, Plugin.Log);

            if (isCastingNow && castInfo != null)
            {
                _activeChannelStatusId = 0;
                _channelTotalDuration = 0f;

                var actionType = (ActionType)castInfo->ActionType;
                uint actionId = castInfo->ActionId;
                uint actionKey = ((uint)actionType << 24) ^ actionId;
                float rawElapsed = Math.Clamp(castInfo->CurrentCastTime, 0f, castInfo->TotalCastTime);
                float total = castInfo->TotalCastTime;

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
                    _spellName = meta.Name;
                    _iconId = meta.IconId;
                }
                else
                {
                    // In Duty Recorder replay, scale advance by playbackSpeed and don't drift when paused.
                    bool replayPaused = _castGuard.IsReplayEffectivelyPaused(in replay);
                    _lastRawElapsed = rawElapsed;
                    float advDt = replayPaused ? 0f : (inReplay ? dt * replay.PlaybackSpeed : dt);

                    // Smooth high-refresh advance with soft correction toward game memory
                    _displayElapsed += advDt;
                    float drift = rawElapsed - _displayElapsed;
                    if (MathF.Abs(drift) > HardSyncThresholdSec)
                        _displayElapsed = rawElapsed;
                    else
                        _displayElapsed += drift * Math.Clamp(dt * 12f, 0f, 1f);

                    _displayElapsed = Math.Clamp(_displayElapsed, 0f, total);
                    _lastTotal = total;
                }

                // Fallback to vanilla AddonCastBar.CastName for teleport / chest / event casts
                if (string.IsNullOrEmpty(_spellName))
                {
                    string fallbackName = ActionMetadataResolver.TryReadVanillaCastBarName();
                    if (!string.IsNullOrEmpty(fallbackName))
                        _spellName = fallbackName;
                }

                float progress = total > 0.001f ? Math.Clamp(_displayElapsed / total, 0f, 1f) : 0f;
                float remaining = MathF.Max(0f, total - _displayElapsed);
                bool inSlidecast = remaining <= (cfg.SlidecastWindowMs * 0.001f);

                return new CastRenderSnapshot(
                    visible: true,
                    state: CastVisualState.Casting,
                    spellName: string.IsNullOrEmpty(_spellName) ? "咏唱中..." : _spellName,
                    iconId: _iconId,
                    elapsed: _displayElapsed,
                    total: total,
                    progress: progress,
                    alpha: 1f,
                    latencyMs: activeLatencyMs,
                    inSlidecastWindow: inSlidecast);
            }

            // Cast just ended -> decide Interrupted vs Completed
            if (_wasCasting)
            {
                _wasCasting = false;
                float remaining = MathF.Max(0f, _lastTotal - _displayElapsed);

                var castBarArr = CastBarNumberArray.Instance();
                bool nativeInterrupted = castBarArr != null && castBarArr->Interupted;
                bool hasActionResponse = castInfo != null && (
                    castInfo->ResponseActionId != 0 ||
                    castInfo->ResponseSpellId != 0 ||
                    castInfo->ResponseTargetCount > 0 ||
                    (castInfo->SourceSequence != 0 && castInfo->ResponseSourceSequence == castInfo->SourceSequence));

                bool staleSuppressed = castInfo != null && castInfo->IsCasting;
                bool isInterrupted;
                if (staleSuppressed || !cfg.ShowInterruptedState || _lastTotal <= InterruptMinTotalSec)
                {
                    isInterrupted = false;
                }
                else if (nativeInterrupted)
                {
                    isInterrupted = true;
                }
                else if (hasActionResponse)
                {
                    isInterrupted = false;
                }
                else if (inReplay)
                {
                    // Duty Recorder replays end ActorCast upon ActionEffect at the slidecast point (~0.35-0.55s early).
                    float replayMargin = MathF.Max(cfg.SlidecastWindowMs * 0.001f + 0.20f, 0.70f);
                    isInterrupted = remaining > replayMargin;
                }
                else
                {
                    isInterrupted = remaining > InterruptRemainingMargin;
                }

                if (inReplay && !_loggedReplayCastDiag)
                {
                    _loggedReplayCastDiag = true;
                    Plugin.Log.Information(
                        $"[FElvUI] Replay cast end: spell='{_spellName}' rem={remaining:F2}s/{_lastTotal:F2}s " +
                        $"nativeInterrupted={nativeInterrupted} hasResp={hasActionResponse} -> " +
                        $"{(isInterrupted ? "Interrupted" : "Completed")}");
                }

                if (staleSuppressed)
                {
                    _state = CastVisualState.Idle;
                }
                else if (isInterrupted)
                {
                    _state = CastVisualState.Interrupted;
                    _fadeTimer = 0f;
                }
                else if (cfg.CompletedFadeSec > 0.01f)
                {
                    _state = CastVisualState.Completed;
                    _displayElapsed = _lastTotal;
                    _fadeTimer = 0f;
                }
                else
                {
                    _state = CastVisualState.Idle;
                }
            }

            // Channeling status check (only when not currently hard-casting)
            if (cfg.EnableChannelingSupport && _state != CastVisualState.Interrupted)
            {
                var chSnap = TryUpdateChanneling(cfg, ctx.LocalPlayer, dt, resolver, activeLatencyMs);
                if (chSnap.Visible)
                    return chSnap;
            }
        }
        else
        {
            _wasCasting = false;
            _activeChannelStatusId = 0;
        }

        // Fade animations for Interrupted / Completed
        if (_state == CastVisualState.Interrupted)
        {
            _fadeTimer += dt;
            float hold = MathF.Max(0f, cfg.InterruptedHoldSec);
            float fade = MathF.Max(0.05f, cfg.InterruptedFadeSec);
            if (_fadeTimer >= hold + fade)
            {
                _state = CastVisualState.Idle;
            }
            else
            {
                float alpha = _fadeTimer <= hold ? 1f : Math.Clamp(1f - (_fadeTimer - hold) / fade, 0f, 1f);
                return new CastRenderSnapshot(
                    visible: true,
                    state: CastVisualState.Interrupted,
                    spellName: string.IsNullOrWhiteSpace(cfg.InterruptedText) ? "已中断" : cfg.InterruptedText,
                    iconId: _iconId,
                    elapsed: _displayElapsed,
                    total: _lastTotal,
                    progress: 1f, // Full red bar like reference image "Interrupted"
                    alpha: alpha,
                    latencyMs: 0f,
                    inSlidecastWindow: false);
            }
        }
        else if (_state == CastVisualState.Completed)
        {
            _fadeTimer += dt;
            float fade = MathF.Max(0.02f, cfg.CompletedFadeSec);
            if (_fadeTimer >= fade)
            {
                _state = CastVisualState.Idle;
            }
            else
            {
                float alpha = Math.Clamp(1f - _fadeTimer / fade, 0f, 1f);
                return new CastRenderSnapshot(
                    visible: true,
                    state: CastVisualState.Completed,
                    spellName: _spellName,
                    iconId: _iconId,
                    elapsed: _lastTotal,
                    total: _lastTotal,
                    progress: 1f,
                    alpha: alpha,
                    latencyMs: 0f,
                    inSlidecastWindow: false);
            }
        }

        // Auto-show live castbar preview when FFXIV's native HUD Layout editor (_HudLayoutScreen) is open
        if (ctx.IsHudLayoutOpen && cfg.AnchorToVanillaHud && cfg.PreviewInHudLayout)
        {
            return new CastRenderSnapshot(
                visible: true,
                state: CastVisualState.Casting,
                spellName: "咏唱条 (界面设置对齐)",
                iconId: 453,
                elapsed: 1.4f,
                total: 2.0f,
                progress: 0.70f,
                alpha: 1f,
                latencyMs: activeLatencyMs,
                inSlidecastWindow: false);
        }

        // Keep bar visible as a static preview while unlocking drag so the user can position it easily
        if (ctx.UnlockDragging && !cfg.AnchorToVanillaHud)
        {
            return new CastRenderSnapshot(
                visible: true,
                state: CastVisualState.Casting,
                spellName: "拖动调整位置",
                iconId: 129, // Fire-like classic spell icon fallback
                elapsed: 1.4f,
                total: 2.0f,
                progress: 0.70f,
                alpha: 1f,
                latencyMs: activeLatencyMs,
                inSlidecastWindow: false);
        }

        return CastRenderSnapshot.Hidden;
    }

    private CastRenderSnapshot TryUpdateChanneling(
        PlayerCastBarConfig cfg,
        Character* player,
        float dt,
        ActionMetadataResolver resolver,
        float activeLatencyMs)
    {
        if (cfg.ChannelingStatusIds.Count == 0)
        {
            _activeChannelStatusId = 0;
            return CastRenderSnapshot.Hidden;
        }

        var sm = player->GetStatusManager();
        if (sm == null)
        {
            _activeChannelStatusId = 0;
            return CastRenderSnapshot.Hidden;
        }

        var statuses = sm->Status;
        for (int i = 0; i < statuses.Length; i++)
        {
            uint statusId = statuses[i].StatusId;
            if (statusId == 0) continue;
            if (!cfg.ChannelingStatusIds.Contains(statusId)) continue;

            float remaining = statuses[i].RemainingTime;
            if (remaining <= 0.01f) continue;

            if (_activeChannelStatusId != statusId || remaining > _channelTotalDuration + 0.25f)
            {
                _activeChannelStatusId = statusId;
                _channelTotalDuration = MathF.Max(remaining, 1f);
                _channelDisplayRemaining = remaining;

                var meta = resolver.ResolveStatus(statusId);
                _spellName = string.IsNullOrEmpty(meta.Name) ? $"引导 #{statusId}" : meta.Name;
                _iconId = meta.IconId;
            }
            else
            {
                _channelDisplayRemaining -= dt;
                float drift = remaining - _channelDisplayRemaining;
                if (MathF.Abs(drift) > HardSyncThresholdSec)
                    _channelDisplayRemaining = remaining;
                else
                    _channelDisplayRemaining += drift * Math.Clamp(dt * 12f, 0f, 1f);

                _channelDisplayRemaining = Math.Clamp(_channelDisplayRemaining, 0f, _channelTotalDuration);
            }

            _state = CastVisualState.Channeling;
            float progress = Math.Clamp(_channelDisplayRemaining / _channelTotalDuration, 0f, 1f);

            return new CastRenderSnapshot(
                visible: true,
                state: CastVisualState.Channeling,
                spellName: _spellName,
                iconId: _iconId,
                elapsed: _channelDisplayRemaining,
                total: _channelTotalDuration,
                progress: progress,
                alpha: 1f,
                latencyMs: activeLatencyMs,
                inSlidecastWindow: false);
        }

        if (_state == CastVisualState.Channeling)
        {
            _activeChannelStatusId = 0;
            _channelTotalDuration = 0f;
            _state = CastVisualState.Idle;
        }

        return CastRenderSnapshot.Hidden;
    }

    private CastRenderSnapshot BuildPreviewSnapshot(
        PlayerCastBarConfig cfg,
        CastPreviewMode mode,
        float dt,
        float activeLatencyMs)
    {
        if (mode != _lastPreviewMode)
        {
            _lastPreviewMode = mode;
            _previewClock = 0f;
        }

        _previewClock += dt;
        float previewLatency = activeLatencyMs > 1f ? activeLatencyMs : 120f;

        switch (mode)
        {
            case CastPreviewMode.NormalCast:
            {
                const float total = 2.0f;
                const float loopPause = 0.35f;
                float t = _previewClock % (total + loopPause);
                float elapsed = Math.Clamp(t, 0f, total);
                float remaining = total - elapsed;
                bool inSlide = remaining <= (cfg.SlidecastWindowMs * 0.001f);
                return new CastRenderSnapshot(
                    visible: true,
                    state: CastVisualState.Casting,
                    spellName: "炽炎",
                    iconId: 453,
                    elapsed: elapsed,
                    total: total,
                    progress: elapsed / total,
                    alpha: 1f,
                    latencyMs: previewLatency,
                    inSlidecastWindow: inSlide);
            }

            case CastPreviewMode.Channeling:
            {
                const float total = 8.0f;
                float elapsed = _previewClock % total;
                float remaining = total - elapsed;
                return new CastRenderSnapshot(
                    visible: true,
                    state: CastVisualState.Channeling,
                    spellName: "武装戍卫",
                    iconId: 2515,
                    elapsed: remaining,
                    total: total,
                    progress: remaining / total,
                    alpha: 1f,
                    latencyMs: previewLatency,
                    inSlidecastWindow: false);
            }

            case CastPreviewMode.SlidecastWindow:
            {
                const float total = 2.0f;
                float slideSec = Math.Clamp(cfg.SlidecastWindowMs * 0.001f, 0.1f, 1.0f);
                float elapsed = total - slideSec * 0.6f;
                return new CastRenderSnapshot(
                    visible: true,
                    state: CastVisualState.Casting,
                    spellName: "滑步区预览",
                    iconId: 453,
                    elapsed: elapsed,
                    total: total,
                    progress: Math.Clamp(elapsed / total, 0f, 1f),
                    alpha: 1f,
                    latencyMs: previewLatency,
                    inSlidecastWindow: true);
            }

            case CastPreviewMode.Interrupted:
            {
                float hold = MathF.Max(0.2f, cfg.InterruptedHoldSec);
                float fade = MathF.Max(0.2f, cfg.InterruptedFadeSec);
                float cycle = hold + fade + 0.5f;
                float t = _previewClock % cycle;
                float alpha = t <= hold ? 1f : Math.Clamp(1f - (t - hold) / fade, 0f, 1f);
                return new CastRenderSnapshot(
                    visible: true,
                    state: CastVisualState.Interrupted,
                    spellName: string.IsNullOrWhiteSpace(cfg.InterruptedText) ? "已中断" : cfg.InterruptedText,
                    iconId: 453,
                    elapsed: 1.1f,
                    total: 2.0f,
                    progress: 1f,
                    alpha: alpha,
                    latencyMs: 0f,
                    inSlidecastWindow: false);
            }

            default:
                return CastRenderSnapshot.Hidden;
        }
    }

    private static float ResolveLatencyMs(PlayerCastBarConfig cfg, in UiFrameContext ctx)
    {
        if (cfg.LatencyMode == LatencySourceMode.ManualFixed)
            return Math.Clamp(cfg.ManualLatencyMs, 0f, 1000f);

        return ctx.HasMeasuredLatency ? ctx.MeasuredLatencyMs : Math.Clamp(cfg.ManualLatencyMs, 0f, 1000f);
    }

    public void Reset()
    {
        _castGuard.Reset();
        _state = CastVisualState.Idle;
        _wasCasting = false;
        _lastActionKey = 0;
        _activeChannelStatusId = 0;
        _channelTotalDuration = 0f;
        _fadeTimer = 0f;
    }
}
