using System;
using FElvUI.Modules.EnemyList;
using FElvUI.Modules.NamePlates;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using FElvUI.Modules.TargetCastBar;
using FElvUI.Modules.UnitFrames;
using Newtonsoft.Json;

namespace FElvUI.Core;

internal static class PresetManager
{
    public const string DefaultPresetName = "默认预设";

    private static readonly JsonSerializerSettings ReplaceSettings = new()
    {
        ObjectCreationHandling = ObjectCreationHandling.Replace,
        MissingMemberHandling = MissingMemberHandling.Ignore,
        NullValueHandling = NullValueHandling.Ignore,
    };

    private static readonly JsonSerializerSettings CloneSettings = new()
    {
        ObjectCreationHandling = ObjectCreationHandling.Replace,
        NullValueHandling = NullValueHandling.Include,
    };

    public static T DeepClone<T>(T source) where T : class
    {
        string json = JsonConvert.SerializeObject(source, CloneSettings);
        return JsonConvert.DeserializeObject<T>(json, CloneSettings)!;
    }

    public static void PopulateInPlace<T>(T target, T source) where T : class
    {
        string json = JsonConvert.SerializeObject(source, ReplaceSettings);
        JsonConvert.PopulateObject(json, target, ReplaceSettings);
    }

    public static PresetPayload CapturePayload(Configuration cfg, PresetScopeMask scope)
    {
        return new PresetPayload
        {
            Theme = scope.HasFlag(PresetScopeMask.Theme) ? DeepClone(cfg.Theme) : null,
            PlayerCastBar = scope.HasFlag(PresetScopeMask.PlayerCastBar) ? DeepClone(cfg.PlayerCastBar) : null,
            TargetCastBar = scope.HasFlag(PresetScopeMask.TargetCastBar) ? DeepClone(cfg.TargetCastBar) : null,
            PlayerFrame = scope.HasFlag(PresetScopeMask.PlayerFrame) ? DeepClone(cfg.PlayerFrame) : null,
            TargetFrame = scope.HasFlag(PresetScopeMask.TargetFrame) ? DeepClone(cfg.TargetFrame) : null,
            FocusFrame = scope.HasFlag(PresetScopeMask.FocusFrame) ? DeepClone(cfg.FocusFrame) : null,
            PartyList = scope.HasFlag(PresetScopeMask.PartyList) ? DeepClone(cfg.PartyList) : null,
            EnemyList = scope.HasFlag(PresetScopeMask.EnemyList) ? DeepClone(cfg.EnemyList) : null,
            NamePlates = scope.HasFlag(PresetScopeMask.NamePlates) ? DeepClone(cfg.NamePlates) : null,
        };
    }

    public static void ApplyPayloadInPlace(Configuration target, PresetPayload source, PresetScopeMask mask)
    {
        bool applyPos = mask.HasFlag(PresetScopeMask.ModulePositions);

        if (mask.HasFlag(PresetScopeMask.Theme) && source.Theme != null)
            PopulateInPlace(target.Theme, source.Theme);

        if (mask.HasFlag(PresetScopeMask.PlayerCastBar) && source.PlayerCastBar != null)
        {
            var saved = (target.PlayerCastBar.NormX, target.PlayerCastBar.NormY, target.PlayerCastBar.HasNormalizedPosition, target.PlayerCastBar.OffsetX, target.PlayerCastBar.OffsetY);
            PopulateInPlace(target.PlayerCastBar, source.PlayerCastBar);
            target.PlayerCastBar.AnchorToVanillaHud = false;
            if (!applyPos)
            {
                target.PlayerCastBar.NormX = saved.NormX;
                target.PlayerCastBar.NormY = saved.NormY;
                target.PlayerCastBar.HasNormalizedPosition = saved.HasNormalizedPosition;
                target.PlayerCastBar.OffsetX = saved.OffsetX;
                target.PlayerCastBar.OffsetY = saved.OffsetY;
            }
        }

        if (mask.HasFlag(PresetScopeMask.TargetCastBar) && source.TargetCastBar != null)
        {
            var saved = (target.TargetCastBar.NormX, target.TargetCastBar.NormY, target.TargetCastBar.HasNormalizedPosition, target.TargetCastBar.OffsetX, target.TargetCastBar.OffsetY);
            PopulateInPlace(target.TargetCastBar, source.TargetCastBar);
            target.TargetCastBar.AnchorToVanillaHud = false;
            if (!applyPos)
            {
                target.TargetCastBar.NormX = saved.NormX;
                target.TargetCastBar.NormY = saved.NormY;
                target.TargetCastBar.HasNormalizedPosition = saved.HasNormalizedPosition;
                target.TargetCastBar.OffsetX = saved.OffsetX;
                target.TargetCastBar.OffsetY = saved.OffsetY;
            }
        }

        if (mask.HasFlag(PresetScopeMask.PlayerFrame) && source.PlayerFrame != null)
            ApplyUnitFrame(target.PlayerFrame, source.PlayerFrame, applyPos);

        if (mask.HasFlag(PresetScopeMask.TargetFrame) && source.TargetFrame != null)
            ApplyUnitFrame(target.TargetFrame, source.TargetFrame, applyPos);

        if (mask.HasFlag(PresetScopeMask.FocusFrame) && source.FocusFrame != null)
            ApplyUnitFrame(target.FocusFrame, source.FocusFrame, applyPos);

        if (mask.HasFlag(PresetScopeMask.PartyList) && source.PartyList != null)
        {
            var saved = (target.PartyList.NormX, target.PartyList.NormY, target.PartyList.HasNormalizedPosition, target.PartyList.OffsetX, target.PartyList.OffsetY);
            PopulateInPlace(target.PartyList, source.PartyList);
            target.PartyList.AnchorToVanillaHud = false;
            if (!applyPos)
            {
                target.PartyList.NormX = saved.NormX;
                target.PartyList.NormY = saved.NormY;
                target.PartyList.HasNormalizedPosition = saved.HasNormalizedPosition;
                target.PartyList.OffsetX = saved.OffsetX;
                target.PartyList.OffsetY = saved.OffsetY;
            }
        }

        if (mask.HasFlag(PresetScopeMask.EnemyList) && source.EnemyList != null)
        {
            var saved = (target.EnemyList.NormX, target.EnemyList.NormY, target.EnemyList.HasNormalizedPosition, target.EnemyList.OffsetX, target.EnemyList.OffsetY);
            PopulateInPlace(target.EnemyList, source.EnemyList);
            target.EnemyList.AnchorToVanillaHud = false;
            if (!applyPos)
            {
                target.EnemyList.NormX = saved.NormX;
                target.EnemyList.NormY = saved.NormY;
                target.EnemyList.HasNormalizedPosition = saved.HasNormalizedPosition;
                target.EnemyList.OffsetX = saved.OffsetX;
                target.EnemyList.OffsetY = saved.OffsetY;
            }
        }

        if (mask.HasFlag(PresetScopeMask.NamePlates) && source.NamePlates != null)
            PopulateInPlace(target.NamePlates, source.NamePlates);

        JobPalette.ActiveScheme = target.Theme.JobColorScheme;
    }

    private static void ApplyUnitFrame(UnitFrameConfig target, UnitFrameConfig source, bool applyPos)
    {
        var saved = (target.NormX, target.NormY, target.HasNormalizedPosition, target.OffsetX, target.OffsetY);
        PopulateInPlace(target, source);
        target.AnchorToVanillaHud = false;
        if (!applyPos)
        {
            target.NormX = saved.NormX;
            target.NormY = saved.NormY;
            target.HasNormalizedPosition = saved.HasNormalizedPosition;
            target.OffsetX = saved.OffsetX;
            target.OffsetY = saved.OffsetY;
        }
    }

    public static PresetPayload BuildDefaultPayload()
    {
        return new PresetPayload
        {
            Theme = new GlobalThemeConfig(),
            PlayerCastBar = PlayerCastBarConfig.CreateDefault(),
            TargetCastBar = TargetCastBarConfig.CreateDefault(),
            PlayerFrame = UnitFrameConfig.CreatePlayerDefault(),
            TargetFrame = UnitFrameConfig.CreateTargetDefault(),
            FocusFrame = UnitFrameConfig.CreateFocusDefault(),
            PartyList = PartyListConfig.CreateDefault(),
            EnemyList = EnemyListConfig.CreateDefault(),
            NamePlates = NamePlateConfig.CreateDefault(),
        };
    }

    public static void EnsureInitialized(Configuration cfg)
    {
        cfg.Presets ??= [];
        if (cfg.Presets.Count == 0)
        {
            string name = string.IsNullOrWhiteSpace(cfg.ActivePresetName) ? DefaultPresetName : cfg.ActivePresetName.Trim();
            cfg.Presets.Add(new UserPresetEntry
            {
                Name = name,
                Description = "当前配置初始备份",
                UpdatedAtUtc = DateTime.UtcNow,
                Data = CapturePayload(cfg, PresetScopeMask.All),
            });
            cfg.ActivePresetName = name;
            return;
        }

        if (FindPreset(cfg, cfg.ActivePresetName) == null)
            cfg.ActivePresetName = cfg.Presets[0].Name;
    }

    public static UserPresetEntry? FindPreset(Configuration cfg, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        foreach (var p in cfg.Presets)
        {
            if (string.Equals(p.Name, name, StringComparison.Ordinal))
                return p;
        }
        return null;
    }

    public static void SyncActivePresetFromLive(Configuration cfg)
    {
        EnsureInitialized(cfg);
        var active = FindPreset(cfg, cfg.ActivePresetName);
        if (active == null) return;
        active.Data = CapturePayload(cfg, PresetScopeMask.All);
        active.UpdatedAtUtc = DateTime.UtcNow;
    }

    public static bool SwitchPreset(Configuration cfg, string targetName, bool applyModulePositions)
    {
        var entry = FindPreset(cfg, targetName);
        if (entry == null) return false;

        ApplyPayloadInPlace(cfg, entry.Data, applyModulePositions ? PresetScopeMask.All : PresetScopeMask.AllStyles);
        cfg.ActivePresetName = entry.Name;
        return true;
    }

    public static UserPresetEntry CreatePreset(Configuration cfg, string rawName, string description, PresetPayload data)
    {
        string unique = MakeUniqueName(cfg, rawName);
        var entry = new UserPresetEntry
        {
            Name = unique,
            Description = description?.Trim() ?? string.Empty,
            UpdatedAtUtc = DateTime.UtcNow,
            Data = DeepClone(data),
        };
        cfg.Presets.Add(entry);
        return entry;
    }

    public static UserPresetEntry? DuplicatePreset(Configuration cfg, string sourceName)
    {
        var src = FindPreset(cfg, sourceName);
        if (src == null) return null;
        return CreatePreset(cfg, $"{src.Name} 副本", src.Description, src.Data);
    }

    public static bool RenamePreset(Configuration cfg, string oldName, string newName)
    {
        string trimmed = newName.Trim();
        if (string.IsNullOrEmpty(trimmed)) return false;
        var entry = FindPreset(cfg, oldName);
        if (entry == null) return false;
        if (string.Equals(oldName, trimmed, StringComparison.Ordinal)) return true;
        if (FindPreset(cfg, trimmed) != null) return false;

        entry.Name = trimmed;
        entry.UpdatedAtUtc = DateTime.UtcNow;
        if (string.Equals(cfg.ActivePresetName, oldName, StringComparison.Ordinal))
            cfg.ActivePresetName = trimmed;
        return true;
    }

    public static bool OverwritePresetFromLive(Configuration cfg, string name)
    {
        var entry = FindPreset(cfg, name);
        if (entry == null) return false;
        entry.Data = CapturePayload(cfg, PresetScopeMask.All);
        entry.UpdatedAtUtc = DateTime.UtcNow;
        return true;
    }

    public static bool DeletePreset(Configuration cfg, string name)
    {
        if (cfg.Presets.Count <= 1) return false;
        int idx = cfg.Presets.FindIndex(p => string.Equals(p.Name, name, StringComparison.Ordinal));
        if (idx < 0) return false;

        bool deletingActive = string.Equals(cfg.ActivePresetName, name, StringComparison.Ordinal);
        cfg.Presets.RemoveAt(idx);
        if (deletingActive && cfg.Presets.Count > 0)
            SwitchPreset(cfg, cfg.Presets[0].Name, applyModulePositions: false);
        return true;
    }

    public static void ResetActivePresetToDefaults(Configuration cfg)
    {
        var def = BuildDefaultPayload();
        ApplyPayloadInPlace(cfg, def, PresetScopeMask.All);
        var active = FindPreset(cfg, cfg.ActivePresetName);
        if (active != null)
        {
            active.Data = def;
            active.UpdatedAtUtc = DateTime.UtcNow;
        }
    }

    public static int CountEnabledModules(PresetPayload data)
    {
        int n = 0;
        if (data.PlayerCastBar?.Enabled == true) n++;
        if (data.TargetCastBar?.Enabled == true) n++;
        if (data.PlayerFrame?.Enabled == true) n++;
        if (data.TargetFrame?.Enabled == true) n++;
        if (data.FocusFrame?.Enabled == true) n++;
        if (data.PartyList?.Enabled == true) n++;
        if (data.EnemyList?.Enabled == true) n++;
        if (data.NamePlates?.Enabled == true) n++;
        return n;
    }

    public static string MakeUniqueName(Configuration cfg, string rawName)
    {
        string baseName = string.IsNullOrWhiteSpace(rawName) ? "新预设" : rawName.Trim();
        if (FindPreset(cfg, baseName) == null) return baseName;
        for (int i = 2; i < 999; i++)
        {
            string candidate = $"{baseName} {i}";
            if (FindPreset(cfg, candidate) == null) return candidate;
        }
        return $"{baseName} {DateTime.UtcNow:HHmmss}";
    }
}
