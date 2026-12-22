using System;
using FElvUI.Modules.EnemyList;
using FElvUI.Modules.NamePlates;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using FElvUI.Modules.TargetCastBar;
using FElvUI.Modules.UnitFrames;

namespace FElvUI.Core;

[Flags]
public enum PresetScopeMask
{
    None            = 0,
    Theme           = 1 << 0,
    PlayerCastBar   = 1 << 1,
    TargetCastBar   = 1 << 2,
    PlayerFrame     = 1 << 3,
    TargetFrame     = 1 << 4,
    FocusFrame      = 1 << 5,
    PartyList       = 1 << 6,
    EnemyList       = 1 << 7,
    NamePlates      = 1 << 8,
    ModulePositions = 1 << 9,

    AllStyles = Theme
              | PlayerCastBar
              | TargetCastBar
              | PlayerFrame
              | TargetFrame
              | FocusFrame
              | PartyList
              | EnemyList
              | NamePlates,

    All = AllStyles | ModulePositions,
}

public sealed class PresetPayload
{
    public GlobalThemeConfig? Theme { get; set; }
    public PlayerCastBarConfig? PlayerCastBar { get; set; }
    public TargetCastBarConfig? TargetCastBar { get; set; }
    public UnitFrameConfig? PlayerFrame { get; set; }
    public UnitFrameConfig? TargetFrame { get; set; }
    public UnitFrameConfig? FocusFrame { get; set; }
    public PartyListConfig? PartyList { get; set; }
    public EnemyListConfig? EnemyList { get; set; }
    public NamePlateConfig? NamePlates { get; set; }
}

public sealed class UserPresetEntry
{
    public string Name { get; set; } = "默认预设";
    public string Description { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public PresetPayload Data { get; set; } = new();
}

public sealed class PresetShareEnvelope
{
    public int FormatVersion { get; set; } = 1;
    public string PluginVersion { get; set; } = "2.0.1";
    public string Name { get; set; } = "未命名预设";
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public PresetScopeMask Scope { get; set; } = PresetScopeMask.All;
    public PresetPayload Payload { get; set; } = new();
}
