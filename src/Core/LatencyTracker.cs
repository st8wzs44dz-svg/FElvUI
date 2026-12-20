using System;
using System.Diagnostics;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace FElvUI.Core;

/// <summary>
/// Zero-hook FFXIV server round-trip latency estimator using ActionManager sequence counters.
/// </summary>
internal sealed unsafe class LatencyTracker
{
    private const float MinValidMs = 10f;
    private const float MaxValidMs = 600f;
    private const float EmaAlpha   = 0.30f;

    private bool _initialized;
    private ushort _lastObservedUsed;
    private ushort _pendingSeq;
    private long _pendingTimestamp;
    private bool _hasPending;

    public float MeasuredLatencyMs { get; private set; }
    public float LastSampleMs { get; private set; }
    public bool HasSample { get; private set; }
    public int SampleCount { get; private set; }

    public void Update()
    {
        var am = ActionManager.Instance();
        if (am == null) return;

        ushort used    = am->LastUsedActionSequence;
        ushort handled = am->LastHandledActionSequence;

        if (!_initialized)
        {
            _initialized = true;
            _lastObservedUsed = used;
            return;
        }

        if (used != _lastObservedUsed)
        {
            _lastObservedUsed = used;
            _pendingSeq = used;
            _pendingTimestamp = Stopwatch.GetTimestamp();
            _hasPending = true;
        }

        if (_hasPending)
        {
            // Wrap-safe ushort comparison: handled >= pendingSeq
            ushort diff = (ushort)(handled - _pendingSeq);
            if (diff < 0x8000)
            {
                long now = Stopwatch.GetTimestamp();
                float elapsedMs = (float)((now - _pendingTimestamp) * 1000.0 / Stopwatch.Frequency);
                _hasPending = false;

                if (elapsedMs >= MinValidMs && elapsedMs <= MaxValidMs)
                {
                    LastSampleMs = elapsedMs;
                    MeasuredLatencyMs = HasSample
                        ? MeasuredLatencyMs + (elapsedMs - MeasuredLatencyMs) * EmaAlpha
                        : elapsedMs;
                    HasSample = true;
                    SampleCount++;
                }
            }
            else
            {
                // Drop stale pending sequence after 2s without response (e.g., zone transition)
                float waitMs = (float)((Stopwatch.GetTimestamp() - _pendingTimestamp) * 1000.0 / Stopwatch.Frequency);
                if (waitMs > 2000f)
                    _hasPending = false;
            }
        }
    }

    public void Reset()
    {
        _initialized = false;
        _hasPending = false;
        MeasuredLatencyMs = 0f;
        LastSampleMs = 0f;
        HasSample = false;
        SampleCount = 0;
    }
}
