using System.Collections.Generic;
using System.Numerics;
using Dalamud.Configuration;
using FElvUI.Core;
using FElvUI.Modules.EnemyList;
using FElvUI.Modules.NamePlates;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using FElvUI.Modules.TargetCastBar;
using FElvUI.Modules.UnitFrames;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FElvUI;

public sealed class GlobalThemeConfig
{
    public GlobalThemePreset ActivePreset { get; set; } = GlobalThemePreset.ClassicElvUi;
    public BarTextureStyle DefaultBarTexture { get; set; } = BarTextureStyle.Smooth;
    public JobColorScheme JobColorScheme { get; set; } = JobColorScheme.Standard;
    public JobIconStyle JobIconStyle { get; set; } = JobIconStyle.FramedSquare;
    public bool DarkModeHealth { get; set; } = false;
    public Vector4 DarkHealthFillColor { get; set; } = new(0.165f, 0.178f, 0.205f, 1.0f);
    public float DefaultBorderThickness { get; set; } = 1f;
    public bool ApplyBorderThicknessOnPreset { get; set; } = true;
    public bool UseModernSettingsStyle { get; set; } = true;
    public CastFontChoice DefaultNameFont { get; set; } = CastFontChoice.Axis;
    public CastFontChoice DefaultNumberFont { get; set; } = CastFontChoice.MiedingerMed;
    public bool HideInCutscenes { get; set; } = true;
}

public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 17;

    public bool Enabled { get; set; } = true;
    public bool UnlockDragging { get; set; } = false;

    public string ActivePresetName { get; set; } = "默认预设";
    public List<UserPresetEntry> Presets { get; set; } = [];

    public GlobalThemeConfig Theme { get; set; } = new();
    public PlayerCastBarConfig PlayerCastBar { get; set; } = new();
    public TargetCastBarConfig TargetCastBar { get; set; } = TargetCastBarConfig.CreateDefault();

    public UnitFrameConfig PlayerFrame { get; set; } = UnitFrameConfig.CreatePlayerDefault();
    public UnitFrameConfig TargetFrame { get; set; } = UnitFrameConfig.CreateTargetDefault();
    public UnitFrameConfig FocusFrame { get; set; } = UnitFrameConfig.CreateFocusDefault();

    public PartyListConfig PartyList { get; set; } = PartyListConfig.CreateDefault();
    public EnemyListConfig EnemyList { get; set; } = EnemyListConfig.CreateDefault();
    public NamePlateConfig NamePlates { get; set; } = NamePlateConfig.CreateDefault();

    // Preserves forward compatibility when future redraw modules are added
    [JsonExtensionData]
    public Dictionary<string, JToken>? ExtensionData { get; set; }
}
