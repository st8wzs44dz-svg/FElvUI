using System;
using System.Collections.Generic;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace FElvUI.Core;

internal readonly struct ReplayPlaybackState
{
    public readonly bool InReplay;
    public readonly bool IsPaused;
    public readonly float PlaybackSpeed;
    public readonly float Position;

    public ReplayPlaybackState(bool inReplay, bool isPaused, float playbackSpeed, float position)
    {
        InReplay = inReplay;
        IsPaused = isPaused;
        PlaybackSpeed = playbackSpeed;
        Position = position;
    }
}

internal static unsafe class NativeCastInfoHelper
{
    public static ReplayPlaybackState GetReplayState()
    {
        var ui = UIModule.Instance();
        if (ui == null || !ui->InContentsReplay())
            return new ReplayPlaybackState(false, false, 1f, 0f);

        var crm = ContentsReplayManager.Instance();
        bool isPaused = crm != null && crm->PlaybackControls.HasFlag(ContentsReplayPlaybackControl.Paused);
        float speed = (crm != null && crm->PlaybackSpeed > 0.01f) ? Math.Clamp(crm->PlaybackSpeed, 0.1f, 8.0f) : 1f;
        float pos = crm != null ? crm->PositionMs : 0f;
        return new ReplayPlaybackState(true, isPaused, speed, pos);
    }
}

/// <summary>
/// Guards against stale/ghost CastInfo flags left behind in Duty Recorder replays
/// (e.g., IsCasting remains true with CurrentCastTime stuck at 0.0 / TotalCastTime).
/// Each state reader owns its own instance so modules never interfere with each other.
/// </summary>
internal sealed unsafe class CastStaleGuard
{
    private struct TrackEntry
    {
        public uint ActionKey;
        public float LastRawCur;
        public float LastTotal;
        public float FrozenSec;
        public bool MarkedStale;
        public bool EverAdvanced;
    }

    private readonly Dictionary<uint, TrackEntry> _tracks = new();
    private float _lastReplayPos;
    private bool _hasReplayPos;
    private float _replayPosStallSec;
    private bool _loggedStaleDiag;

    public void BeginFrame(in ReplayPlaybackState replay, float dt)
    {
        if (!replay.InReplay)
        {
            _hasReplayPos = false;
            _replayPosStallSec = 0f;
        }
        else if (!_hasReplayPos)
        {
            _hasReplayPos = true;
            _lastReplayPos = replay.Position;
            _replayPosStallSec = 0f;
        }
        else if (MathF.Abs(replay.Position - _lastReplayPos) > 0.0001f)
        {
            _lastReplayPos = replay.Position;
            _replayPosStallSec = 0f;
        }
        else
        {
            _replayPosStallSec += dt;
        }

        if (_tracks.Count > 192)
            _tracks.Clear();
    }

    public bool IsReplayEffectivelyPaused(in ReplayPlaybackState replay)
        => replay.InReplay && (replay.IsPaused || _replayPosStallSec >= 0.15f);

    public bool IsCastActive(
        uint entityId,
        Character* ch,
        CastInfo* ci,
        in ReplayPlaybackState replay,
        float dt,
        IPluginLog? log = null)
    {
        if (ch == null || ci == null || ch->IsDead() || ch->CharacterData.Health == 0)
        {
            _tracks.Remove(entityId);
            return false;
        }

        if (!ci->IsCasting || ci->ActionId == 0 || ci->TotalCastTime <= 0.01f)
        {
            _tracks.Remove(entityId);
            return false;
        }

        float rawCur = ci->CurrentCastTime;
        float total = ci->TotalCastTime;
        if (float.IsNaN(rawCur) || float.IsInfinity(rawCur) || float.IsNaN(total) || float.IsInfinity(total) || rawCur < -0.05f)
        {
            _tracks.Remove(entityId);
            return false;
        }

        uint actionKey = ((uint)ci->ActionType << 24) ^ ci->ActionId;
        bool hasTrack = _tracks.TryGetValue(entityId, out var t);
        bool isNewCast = !hasTrack
                         || t.ActionKey != actionKey
                         || MathF.Abs(t.LastTotal - total) > 0.05f
                         || (t.MarkedStale && rawCur > 0.02f && MathF.Abs(rawCur - t.LastRawCur) > 0.01f);

        if (isNewCast)
        {
            t = new TrackEntry
            {
                ActionKey = actionKey,
                LastRawCur = rawCur,
                LastTotal = total,
                FrozenSec = 0f,
                MarkedStale = false,
                EverAdvanced = rawCur > 0.02f && rawCur < total - 0.01f,
            };
            _tracks[entityId] = t;
            return true;
        }

        if (t.MarkedStale)
            return false;

        if (MathF.Abs(rawCur - t.LastRawCur) > 0.0005f)
        {
            if (rawCur > t.LastRawCur)
                t.EverAdvanced = true;
            t.LastRawCur = rawCur;
            t.FrozenSec = 0f;
            _tracks[entityId] = t;
            return true;
        }

        // rawCur did not move this frame
        if (IsReplayEffectivelyPaused(in replay))
        {
            _tracks[entityId] = t;
            return t.EverAdvanced || rawCur > 0.02f;
        }

        t.FrozenSec += dt;
        float threshold = rawCur <= 0.001f
            ? 0.22f
            : (rawCur >= total - 0.01f ? 0.20f : 0.45f);

        if (t.FrozenSec >= threshold)
        {
            t.MarkedStale = true;
            _tracks[entityId] = t;
            if (!_loggedStaleDiag && log != null)
            {
                _loggedStaleDiag = true;
                log.Information(
                    $"[FElvUI] Stale cast suppressed: entity={entityId:X} act={ci->ActionId} flags=0x{ci->Flags:X2} " +
                    $"cur={rawCur:F3}/{total:F3} frozen={t.FrozenSec:F2}s srcSeq={ci->SourceSequence} " +
                    $"respSeq={ci->ResponseSourceSequence} respAct={ci->ResponseActionId} respCnt={ci->ResponseTargetCount} " +
                    $"respFlags=0x{ci->ResponseFlags:X2} replay={replay.InReplay}(paused={replay.IsPaused},spd={replay.PlaybackSpeed:F2},pos={replay.Position:F2})");
            }
            return false;
        }

        _tracks[entityId] = t;
        return true;
    }

    public void Clear(uint entityId) => _tracks.Remove(entityId);

    public void Reset()
    {
        _tracks.Clear();
        _hasReplayPos = false;
        _replayPosStallSec = 0f;
        _loggedStaleDiag = false;
    }
}
