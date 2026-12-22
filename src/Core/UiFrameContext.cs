using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace FElvUI.Core;

internal readonly unsafe struct UiFrameContext
{
    public readonly float DeltaTime;
    public readonly Character* LocalPlayer;
    public readonly GameObject* Target;
    public readonly GameObject* FocusTarget;
    public readonly bool IsLoggedIn;
    public readonly bool InCombat;
    public readonly bool HideGlobalUi;
    public readonly bool UnlockDragging;
    public readonly bool IsHudLayoutOpen;
    public readonly byte JobId;
    public readonly float MeasuredLatencyMs;
    public readonly bool HasMeasuredLatency;
    public readonly ushort TerritoryType;
    public readonly bool IsGlobalEditMode;
    public readonly bool PluginEnabled;

    public UiFrameContext(
        float deltaTime,
        Character* localPlayer,
        GameObject* target,
        GameObject* focusTarget,
        bool isLoggedIn,
        bool inCombat,
        bool hideGlobalUi,
        bool unlockDragging,
        bool isHudLayoutOpen,
        byte jobId,
        float measuredLatencyMs,
        bool hasMeasuredLatency,
        ushort territoryType = 0,
        bool isGlobalEditMode = false,
        bool pluginEnabled = true)
    {
        DeltaTime = deltaTime;
        LocalPlayer = localPlayer;
        Target = target;
        FocusTarget = focusTarget;
        IsLoggedIn = isLoggedIn;
        InCombat = inCombat;
        HideGlobalUi = hideGlobalUi;
        UnlockDragging = unlockDragging;
        IsHudLayoutOpen = isHudLayoutOpen;
        JobId = jobId;
        MeasuredLatencyMs = measuredLatencyMs;
        HasMeasuredLatency = hasMeasuredLatency;
        TerritoryType = territoryType;
        IsGlobalEditMode = isGlobalEditMode;
        PluginEnabled = pluginEnabled;
    }
}
