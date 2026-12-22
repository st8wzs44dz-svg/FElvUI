using System.Numerics;
using FElvUI.Modules.EnemyList;
using FElvUI.Modules.NamePlates;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.PlayerCastBar;
using FElvUI.Modules.TargetCastBar;
using FElvUI.Modules.UnitFrames;

namespace FElvUI.Core;

public enum GlobalThemePreset
{
    ObsidianRaid = 0, // 暗曜高难
    FrostedGlass = 1, // 现代毛玻璃
    EorzeaGold = 2,   // 艾欧泽亚暗金
    NeonTactical = 3, // 赛博战术
    NordicMatte = 4,  // 北欧莫兰迪
    ClassicElvUi = 5, // 经典 ElvUI
}

internal sealed class ThemePresetDefinition
{
    public required GlobalThemePreset Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Subtitle { get; init; }
    public required Vector4[] Swatches { get; init; }
    public required BarTextureStyle BarTexture { get; init; }
    public required bool DarkModeHealth { get; init; }
    public required JobColorScheme JobColorScheme { get; init; }
    public required float BorderThickness { get; init; }

    public required Vector4 Background { get; init; }
    public required Vector4 Border { get; init; }
    public required Vector4 DarkHealthFill { get; init; }
    public required Vector4 CustomHp { get; init; }

    public required Vector4 CastNormal { get; init; }
    public required Vector4 CastChannel { get; init; }
    public required Vector4 CastSlidecast { get; init; }
    public required Vector4 CastInterrupted { get; init; }
    public required Vector4 CastCompleted { get; init; }
    public required Vector4 LatencyZone { get; init; }
    public required Vector4 LatencyText { get; init; }
    public required Vector4 Spark { get; init; }

    public required Vector4 Shield { get; init; }
    public required Vector4 ShieldEdge { get; init; }
    public required Vector4 DamageTrail { get; init; }
    public required Vector4 Mp { get; init; }
    public required Vector4 Gp { get; init; }
    public required Vector4 Cp { get; init; }

    public required Vector4 Hostile { get; init; }
    public required Vector4 Neutral { get; init; }
    public required Vector4 FriendlyNpc { get; init; }
    public required Vector4 Dead { get; init; }
    public required Vector4 Raised { get; init; }

    public required Vector4 NameText { get; init; }
    public required Vector4 HpText { get; init; }
    public required Vector4 TextOutline { get; init; }
    public required Vector4 SelectedStrip { get; init; }

    public required Vector4 Dispellable { get; init; }
    public required Vector4 Invuln { get; init; }
    public required Vector4 WalkingDead { get; init; }
    public required Vector4 LowHp { get; init; }
    public required Vector4 EnmityTop { get; init; }
    public required Vector4 EnmitySecond { get; init; }
}

internal static class ThemePresetCatalog
{
    public static readonly ThemePresetDefinition[] Presets =
    [
        new ThemePresetDefinition
        {
            Id = GlobalThemePreset.ObsidianRaid,
            DisplayName = "暗曜高难",
            Subtitle = "深黑底板 + 暗黑血条 + 职业色名字",
            Swatches = [Rgb(0x10, 0x12, 0x16), Rgb(0x2A, 0x2E, 0x37), Rgb(0x4A, 0x8F, 0xE7), Rgb(0x34, 0xD3, 0x99)],
            BarTexture = BarTextureStyle.Minimalist,
            DarkModeHealth = true,
            JobColorScheme = JobColorScheme.Standard,
            BorderThickness = 1f,
            Background = Rgb(0x10, 0x12, 0x16, 0.92f),
            Border = Rgb(0x04, 0x05, 0x07, 0.98f),
            DarkHealthFill = Rgb(0x2A, 0x2E, 0x37, 1.0f),
            CustomHp = Rgb(0x3A, 0x7E, 0x62, 1.0f),
            CastNormal = Rgb(0x4A, 0x8F, 0xE7, 1.0f),
            CastChannel = Rgb(0x63, 0x66, 0xF1, 1.0f),
            CastSlidecast = Rgb(0x34, 0xD3, 0x99, 1.0f),
            CastInterrupted = Rgb(0xDC, 0x26, 0x26, 1.0f),
            CastCompleted = Rgb(0x10, 0xB9, 0x81, 1.0f),
            LatencyZone = Rgb(0xEF, 0x44, 0x44, 0.60f),
            LatencyText = Rgb(0xF8, 0x71, 0x71, 1.0f),
            Spark = new Vector4(0.95f, 0.98f, 1.0f, 0.92f),
            Shield = Rgb(0x60, 0xC8, 0xFA, 0.72f),
            ShieldEdge = Rgb(0xE0, 0xF2, 0xFE, 0.96f),
            DamageTrail = Rgb(0xF5, 0x9E, 0x0B, 0.76f),
            Mp = Rgb(0x3B, 0x82, 0xF6, 1.0f),
            Gp = Rgb(0x10, 0xB9, 0x81, 1.0f),
            Cp = Rgb(0xA8, 0x55, 0xF7, 1.0f),
            Hostile = Rgb(0xD1, 0x43, 0x43, 1.0f),
            Neutral = Rgb(0xD6, 0xA6, 0x42, 1.0f),
            FriendlyNpc = Rgb(0x3A, 0x9E, 0x6F, 1.0f),
            Dead = Rgb(0x2F, 0x33, 0x3B, 1.0f),
            Raised = Rgb(0x26, 0xB8, 0x84, 1.0f),
            NameText = Rgb(0xF3, 0xF4, 0xF6, 1.0f),
            HpText = Rgb(0xE5, 0xE7, 0xEB, 1.0f),
            TextOutline = new Vector4(0f, 0f, 0f, 0.96f),
            SelectedStrip = Rgb(0x60, 0xA5, 0xFA, 1.0f),
            Dispellable = Rgb(0x22, 0xD3, 0xEE, 1.0f),
            Invuln = Rgb(0xFA, 0xCC, 0x15, 1.0f),
            WalkingDead = Rgb(0xF4, 0x3F, 0x5E, 1.0f),
            LowHp = Rgb(0xEF, 0x44, 0x44, 1.0f),
            EnmityTop = Rgb(0xEF, 0x44, 0x44, 1.0f),
            EnmitySecond = Rgb(0xF5, 0x9E, 0x0B, 1.0f),
        },
        new ThemePresetDefinition
        {
            Id = GlobalThemePreset.FrostedGlass,
            DisplayName = "现代毛玻璃",
            Subtitle = "半透明蓝灰底板 + 微光细边框",
            Swatches = [Rgb(0x16, 0x1D, 0x2B, 0.85f), Rgb(0x9A, 0xB8, 0xD8, 0.70f), Rgb(0x56, 0xB4, 0xE9), Rgb(0x7D, 0xD3, 0xFC)],
            BarTexture = BarTextureStyle.GlassFrost,
            DarkModeHealth = false,
            JobColorScheme = JobColorScheme.Standard,
            BorderThickness = 1f,
            Background = Rgb(0x0E, 0x12, 0x1C, 0.58f),
            Border = new Vector4(1f, 1f, 1f, 0.18f),
            DarkHealthFill = Rgb(0x22, 0x2A, 0x3B, 0.82f),
            CustomHp = Rgb(0x38, 0xA3, 0x92, 0.90f),
            CastNormal = Rgb(0x56, 0xB4, 0xE9, 0.94f),
            CastChannel = Rgb(0x72, 0x89, 0xDA, 0.94f),
            CastSlidecast = Rgb(0x5E, 0xEA, 0xD4, 0.95f),
            CastInterrupted = Rgb(0xF8, 0x71, 0x71, 0.95f),
            CastCompleted = Rgb(0x4A, 0xDE, 0x80, 0.95f),
            LatencyZone = Rgb(0xFB, 0x71, 0x85, 0.55f),
            LatencyText = Rgb(0xFD, 0xA4, 0xAF, 1.0f),
            Spark = new Vector4(1f, 1f, 1f, 0.96f),
            Shield = Rgb(0x7D, 0xD3, 0xFC, 0.65f),
            ShieldEdge = new Vector4(1f, 1f, 1f, 0.92f),
            DamageTrail = Rgb(0xFD, 0xBA, 0x74, 0.72f),
            Mp = Rgb(0x38, 0xBD, 0xF8, 0.95f),
            Gp = Rgb(0x34, 0xD3, 0x99, 0.95f),
            Cp = Rgb(0xC0, 0x84, 0xFC, 0.95f),
            Hostile = Rgb(0xE0, 0x56, 0x62, 0.92f),
            Neutral = Rgb(0xE5, 0xBE, 0x5B, 0.92f),
            FriendlyNpc = Rgb(0x4E, 0xBA, 0x88, 0.92f),
            Dead = Rgb(0x40, 0x48, 0x59, 0.78f),
            Raised = Rgb(0x2D, 0xD4, 0xBF, 0.92f),
            NameText = Rgb(0xF8, 0xFA, 0xFC, 1.0f),
            HpText = Rgb(0xF1, 0xF5, 0xF9, 1.0f),
            TextOutline = new Vector4(0.03f, 0.05f, 0.09f, 0.90f),
            SelectedStrip = new Vector4(0.92f, 0.97f, 1.0f, 0.95f),
            Dispellable = Rgb(0x38, 0xE8, 0xFF, 1.0f),
            Invuln = Rgb(0xFD, 0xE0, 0x47, 1.0f),
            WalkingDead = Rgb(0xFB, 0x71, 0x85, 1.0f),
            LowHp = Rgb(0xF8, 0x71, 0x71, 1.0f),
            EnmityTop = Rgb(0xFB, 0x71, 0x85, 1.0f),
            EnmitySecond = Rgb(0xFB, 0xBF, 0x24, 1.0f),
        },
        new ThemePresetDefinition
        {
            Id = GlobalThemePreset.EorzeaGold,
            DisplayName = "艾欧泽亚暗金",
            Subtitle = "深海蓝炭底 + 暗金边框 + 丝绸光泽",
            Swatches = [Rgb(0x0D, 0x10, 0x18), Rgb(0xA6, 0x8C, 0x58), Rgb(0xD8, 0xA2, 0x4A), Rgb(0xF2, 0xD2, 0x8B)],
            BarTexture = BarTextureStyle.SilkBevel,
            DarkModeHealth = false,
            JobColorScheme = JobColorScheme.Standard,
            BorderThickness = 1f,
            Background = Rgb(0x0D, 0x10, 0x18, 0.92f),
            Border = Rgb(0xA6, 0x8C, 0x58, 0.92f),
            DarkHealthFill = Rgb(0x23, 0x26, 0x30, 1.0f),
            CustomHp = Rgb(0x46, 0x8C, 0x6E, 1.0f),
            CastNormal = Rgb(0xD8, 0xA2, 0x4A, 1.0f),
            CastChannel = Rgb(0x5B, 0x73, 0xB8, 1.0f),
            CastSlidecast = Rgb(0xF2, 0xD2, 0x8B, 1.0f),
            CastInterrupted = Rgb(0xB8, 0x32, 0x32, 1.0f),
            CastCompleted = Rgb(0x4E, 0xA8, 0x74, 1.0f),
            LatencyZone = Rgb(0xB8, 0x32, 0x32, 0.62f),
            LatencyText = Rgb(0xE8, 0x7A, 0x6E, 1.0f),
            Spark = Rgb(0xFF, 0xF3, 0xD1, 0.95f),
            Shield = Rgb(0xE6, 0xC8, 0x7A, 0.68f),
            ShieldEdge = Rgb(0xFF, 0xF2, 0xC6, 0.96f),
            DamageTrail = Rgb(0xD9, 0x9B, 0x4A, 0.78f),
            Mp = Rgb(0x3D, 0x74, 0xB8, 1.0f),
            Gp = Rgb(0x4E, 0xA3, 0x72, 1.0f),
            Cp = Rgb(0x9E, 0x72, 0xBF, 1.0f),
            Hostile = Rgb(0xB8, 0x3C, 0x3C, 1.0f),
            Neutral = Rgb(0xC9, 0xA2, 0x4B, 1.0f),
            FriendlyNpc = Rgb(0x46, 0x96, 0x6D, 1.0f),
            Dead = Rgb(0x38, 0x3A, 0x42, 1.0f),
            Raised = Rgb(0x3A, 0xB0, 0x8C, 1.0f),
            NameText = Rgb(0xF7, 0xF2, 0xE7, 1.0f),
            HpText = Rgb(0xF3, 0xEC, 0xDD, 1.0f),
            TextOutline = new Vector4(0.02f, 0.02f, 0.03f, 0.96f),
            SelectedStrip = Rgb(0xF2, 0xD2, 0x8B, 1.0f),
            Dispellable = Rgb(0x4A, 0xE0, 0xF2, 1.0f),
            Invuln = Rgb(0xF5, 0xCA, 0x5A, 1.0f),
            WalkingDead = Rgb(0xE0, 0x4E, 0x7E, 1.0f),
            LowHp = Rgb(0xDC, 0x38, 0x38, 1.0f),
            EnmityTop = Rgb(0xDC, 0x38, 0x38, 1.0f),
            EnmitySecond = Rgb(0xE6, 0xA8, 0x42, 1.0f),
        },
        new ThemePresetDefinition
        {
            Id = GlobalThemePreset.NeonTactical,
            DisplayName = "赛博战术",
            Subtitle = "深靛黑底 + 霓虹青边框 + 微斜纹材质",
            Swatches = [Rgb(0x08, 0x0B, 0x12), Rgb(0x00, 0xD4, 0xFF), Rgb(0xFF, 0x2E, 0x93), Rgb(0x1A, 0x22, 0x33)],
            BarTexture = BarTextureStyle.TechStripe,
            DarkModeHealth = true,
            JobColorScheme = JobColorScheme.Standard,
            BorderThickness = 1f,
            Background = Rgb(0x08, 0x0B, 0x12, 0.94f),
            Border = Rgb(0x1F, 0xD8, 0xE8, 0.80f),
            DarkHealthFill = Rgb(0x1A, 0x22, 0x33, 1.0f),
            CustomHp = Rgb(0x00, 0xB8, 0xA9, 1.0f),
            CastNormal = Rgb(0x00, 0xD4, 0xFF, 1.0f),
            CastChannel = Rgb(0x7C, 0x3A, 0xED, 1.0f),
            CastSlidecast = Rgb(0x2D, 0xF5, 0xB8, 1.0f),
            CastInterrupted = Rgb(0xFF, 0x2E, 0x93, 1.0f),
            CastCompleted = Rgb(0x00, 0xF5, 0xA0, 1.0f),
            LatencyZone = Rgb(0xFF, 0x2E, 0x93, 0.60f),
            LatencyText = Rgb(0xFF, 0x6B, 0xB3, 1.0f),
            Spark = Rgb(0xE0, 0xFF, 0xFF, 1.0f),
            Shield = Rgb(0x00, 0xE5, 0xFF, 0.66f),
            ShieldEdge = Rgb(0xB8, 0xFF, 0xFF, 0.98f),
            DamageTrail = Rgb(0xFF, 0x9E, 0x00, 0.78f),
            Mp = Rgb(0x00, 0x96, 0xFF, 1.0f),
            Gp = Rgb(0x00, 0xE6, 0x99, 1.0f),
            Cp = Rgb(0xD9, 0x46, 0xEF, 1.0f),
            Hostile = Rgb(0xFF, 0x33, 0x66, 1.0f),
            Neutral = Rgb(0xFF, 0xBE, 0x0B, 1.0f),
            FriendlyNpc = Rgb(0x06, 0xD6, 0xA0, 1.0f),
            Dead = Rgb(0x1E, 0x24, 0x30, 1.0f),
            Raised = Rgb(0x00, 0xF5, 0xD4, 1.0f),
            NameText = Rgb(0xEC, 0xFE, 0xFF, 1.0f),
            HpText = Rgb(0xD5, 0xF5, 0xFF, 1.0f),
            TextOutline = new Vector4(0f, 0.02f, 0.05f, 0.96f),
            SelectedStrip = Rgb(0x00, 0xF5, 0xFF, 1.0f),
            Dispellable = Rgb(0x00, 0xF5, 0xFF, 1.0f),
            Invuln = Rgb(0xFF, 0xE6, 0x00, 1.0f),
            WalkingDead = Rgb(0xFF, 0x2E, 0x93, 1.0f),
            LowHp = Rgb(0xFF, 0x2E, 0x63, 1.0f),
            EnmityTop = Rgb(0xFF, 0x2E, 0x63, 1.0f),
            EnmitySecond = Rgb(0xFF, 0x9E, 0x00, 1.0f),
        },
        new ThemePresetDefinition
        {
            Id = GlobalThemePreset.NordicMatte,
            DisplayName = "北欧莫兰迪",
            Subtitle = "极夜蓝灰 + 低饱和职业色 + 极简哑光",
            Swatches = [Rgb(0x1E, 0x22, 0x2E), Rgb(0x81, 0xA1, 0xC1), Rgb(0x88, 0xC0, 0xD0), Rgb(0xEB, 0xCB, 0x8B)],
            BarTexture = BarTextureStyle.Minimalist,
            DarkModeHealth = false,
            JobColorScheme = JobColorScheme.NordicSoft,
            BorderThickness = 1f,
            Background = Rgb(0x1E, 0x22, 0x2E, 0.92f),
            Border = Rgb(0x35, 0x3D, 0x50, 0.96f),
            DarkHealthFill = Rgb(0x2E, 0x34, 0x40, 1.0f),
            CustomHp = Rgb(0x7A, 0xA8, 0x8F, 1.0f),
            CastNormal = Rgb(0x81, 0xA1, 0xC1, 1.0f),
            CastChannel = Rgb(0xB4, 0x8E, 0xAD, 1.0f),
            CastSlidecast = Rgb(0xA3, 0xBE, 0x8C, 1.0f),
            CastInterrupted = Rgb(0xBF, 0x61, 0x6A, 1.0f),
            CastCompleted = Rgb(0xA3, 0xBE, 0x8C, 1.0f),
            LatencyZone = Rgb(0xBF, 0x61, 0x6A, 0.62f),
            LatencyText = Rgb(0xD8, 0x8C, 0x94, 1.0f),
            Spark = Rgb(0xEC, 0xEF, 0xF4, 0.92f),
            Shield = Rgb(0x88, 0xC0, 0xD0, 0.70f),
            ShieldEdge = Rgb(0xD8, 0xDE, 0xE9, 0.95f),
            DamageTrail = Rgb(0xEB, 0xCB, 0x8B, 0.74f),
            Mp = Rgb(0x5E, 0x81, 0xAC, 1.0f),
            Gp = Rgb(0x8F, 0xBC, 0x8F, 1.0f),
            Cp = Rgb(0xB4, 0x8E, 0xAD, 1.0f),
            Hostile = Rgb(0xBF, 0x61, 0x6A, 1.0f),
            Neutral = Rgb(0xEB, 0xCB, 0x8B, 1.0f),
            FriendlyNpc = Rgb(0x88, 0xB8, 0x9A, 1.0f),
            Dead = Rgb(0x3B, 0x42, 0x52, 1.0f),
            Raised = Rgb(0x8F, 0xBC, 0xBB, 1.0f),
            NameText = Rgb(0xEC, 0xEF, 0xF4, 1.0f),
            HpText = Rgb(0xE5, 0xE9, 0xF0, 1.0f),
            TextOutline = new Vector4(0.08f, 0.10f, 0.14f, 0.94f),
            SelectedStrip = Rgb(0xEB, 0xCB, 0x8B, 1.0f),
            Dispellable = Rgb(0x88, 0xC0, 0xD0, 1.0f),
            Invuln = Rgb(0xEB, 0xCB, 0x8B, 1.0f),
            WalkingDead = Rgb(0xC9, 0x7A, 0x9E, 1.0f),
            LowHp = Rgb(0xBF, 0x61, 0x6A, 1.0f),
            EnmityTop = Rgb(0xBF, 0x61, 0x6A, 1.0f),
            EnmitySecond = Rgb(0xD0, 0x87, 0x70, 1.0f),
        },
        new ThemePresetDefinition
        {
            Id = GlobalThemePreset.ClassicElvUi,
            DisplayName = "经典 ElvUI",
            Subtitle = "柔和光泽 + 纯黑框 + 标准职业色",
            Swatches = [Rgb(0x14, 0x15, 0x19), Rgb(0xD9, 0x8A, 0x2B), Rgb(0x3A, 0x82, 0x64), Rgb(0x54, 0x5C, 0xE0)],
            BarTexture = BarTextureStyle.Smooth,
            DarkModeHealth = false,
            JobColorScheme = JobColorScheme.Standard,
            BorderThickness = 1f,
            Background = new Vector4(0.08f, 0.085f, 0.10f, 0.88f),
            Border = new Vector4(0f, 0f, 0f, 0.96f),
            DarkHealthFill = new Vector4(0.165f, 0.178f, 0.205f, 1.0f),
            CustomHp = new Vector4(0.227f, 0.510f, 0.392f, 1.0f),
            CastNormal = new Vector4(0.851f, 0.541f, 0.169f, 1.0f),
            CastChannel = new Vector4(0.329f, 0.361f, 0.878f, 1.0f),
            CastSlidecast = new Vector4(0.922f, 0.706f, 0.231f, 1.0f),
            CastInterrupted = new Vector4(0.761f, 0.153f, 0.153f, 1.0f),
            CastCompleted = new Vector4(0.239f, 0.722f, 0.420f, 1.0f),
            LatencyZone = new Vector4(0.863f, 0.149f, 0.149f, 0.68f),
            LatencyText = new Vector4(1f, 0.353f, 0.353f, 1.0f),
            Spark = new Vector4(1f, 1f, 1f, 0.95f),
            Shield = new Vector4(0.45f, 0.88f, 1.00f, 0.72f),
            ShieldEdge = new Vector4(0.85f, 0.97f, 1.00f, 0.95f),
            DamageTrail = new Vector4(0.94f, 0.76f, 0.42f, 0.78f),
            Mp = JobPalette.MpColor,
            Gp = JobPalette.GpColor,
            Cp = JobPalette.CpColor,
            Hostile = JobPalette.HostileColor,
            Neutral = JobPalette.NeutralColor,
            FriendlyNpc = JobPalette.FriendlyColor,
            Dead = JobPalette.DeadColor,
            Raised = new Vector4(0.149f, 0.722f, 0.518f, 1.0f),
            NameText = Vector4.One,
            HpText = Vector4.One,
            TextOutline = new Vector4(0f, 0f, 0f, 0.95f),
            SelectedStrip = new Vector4(1.0f, 0.94f, 0.65f, 1.0f),
            Dispellable = new Vector4(0.220f, 0.910f, 1.00f, 1.0f),
            Invuln = new Vector4(0.98f, 0.82f, 0.28f, 1.0f),
            WalkingDead = new Vector4(0.96f, 0.25f, 0.65f, 1.0f),
            LowHp = new Vector4(0.95f, 0.22f, 0.22f, 1.0f),
            EnmityTop = new Vector4(0.898f, 0.224f, 0.208f, 1.0f),
            EnmitySecond = new Vector4(0.961f, 0.620f, 0.043f, 1.0f),
        },
    ];

    public static ThemePresetDefinition GetPreset(GlobalThemePreset preset)
    {
        foreach (var p in Presets)
            if (p.Id == preset) return p;
        return Presets[^1];
    }

    public static void ApplyPreset(Configuration cfg, GlobalThemePreset presetId, bool applyBorderThickness)
    {
        var p = GetPreset(presetId);

        cfg.Theme.ActivePreset = p.Id;
        cfg.Theme.DefaultBarTexture = p.BarTexture;
        cfg.Theme.JobColorScheme = p.JobColorScheme;
        cfg.Theme.DarkModeHealth = p.DarkModeHealth;
        cfg.Theme.DarkHealthFillColor = p.DarkHealthFill;
        if (applyBorderThickness)
            cfg.Theme.DefaultBorderThickness = p.BorderThickness;

        JobPalette.ActiveScheme = p.JobColorScheme;

        // Player Castbar (never touch position/size/scale/anchor/font sizes)
        var cb = cfg.PlayerCastBar;
        cb.BarTexture = p.BarTexture;
        if (applyBorderThickness) cb.BorderThickness = p.BorderThickness;
        cb.BackgroundColor = p.Background;
        cb.BorderColor = p.Border;
        cb.NormalCastColor = p.CastNormal;
        cb.ChannelCastColor = p.CastChannel;
        cb.SlidecastReadyColor = p.CastSlidecast;
        cb.InterruptedColor = p.CastInterrupted;
        cb.CompletedColor = p.CastCompleted;
        cb.LatencyZoneColor = p.LatencyZone;
        cb.LatencyTextColor = p.LatencyText;
        cb.SparkColor = p.Spark;
        cb.SpellNameColor = p.NameText;
        cb.SpellNameOutlineColor = p.TextOutline;
        cb.CastTimeColor = p.HpText;
        cb.CastTimeOutlineColor = p.TextOutline;

        // Player / Target / Focus UnitFrames
        ApplyToUnitFrame(cfg.PlayerFrame, p, applyBorderThickness);
        ApplyToUnitFrame(cfg.TargetFrame, p, applyBorderThickness);
        ApplyToUnitFrame(cfg.FocusFrame, p, applyBorderThickness);

        // PartyList
        var pl = cfg.PartyList;
        pl.BarTexture = p.BarTexture;
        if (applyBorderThickness) pl.BorderThickness = p.BorderThickness;
        pl.BackgroundColor = p.Background;
        pl.BorderColor = p.Border;
        pl.DarkModeHealth = p.DarkModeHealth;
        pl.DarkHealthFillColor = p.DarkHealthFill;
        pl.CustomHpColor = p.CustomHp;
        pl.DeadColor = p.Dead;
        pl.RaisedColor = p.Raised;
        pl.SelectedIndicatorColor = p.SelectedStrip;
        pl.ShieldColor = p.Shield;
        pl.ShieldEdgeColor = p.ShieldEdge;
        pl.DamageTrailColor = p.DamageTrail;
        pl.MpColor = p.Mp;
        pl.CastBarNormalColor = p.CastNormal;
        pl.CastBarRaiseColor = p.CastCompleted;
        pl.LowHpBorderColor = p.LowHp;
        pl.InvulnBorderColor = p.Invuln;
        pl.WalkingDeadBorderColor = p.WalkingDead;
        pl.DispellableHighlightColor = p.Dispellable;
        pl.EnmityTopColor = p.EnmityTop;
        pl.EnmitySecondColor = p.EnmitySecond;
        pl.NameColor = p.NameText;
        pl.HpColor = p.HpText;
        pl.TextOutlineColor = p.TextOutline;

        // EnemyList
        var el = cfg.EnemyList;
        el.BarTexture = p.BarTexture;
        if (applyBorderThickness) el.BorderThickness = p.BorderThickness;
        el.BackgroundColor = p.Background;
        el.BorderColor = p.Border;
        el.DarkModeHealth = p.DarkModeHealth;
        el.DarkHealthFillColor = p.DarkHealthFill;
        el.HostileColor = p.Hostile;
        el.DamageTrailColor = p.DamageTrail;
        el.SelectedIndicatorColor = p.SelectedStrip;
        el.FocusTagColor = p.Invuln;
        el.ThreatTopColor = p.EnmityTop;
        el.ThreatHighColor = p.EnmitySecond;
        el.TankLostColor = p.LowHp;
        el.CastBarColor = p.CastNormal;
        el.InterruptibleCastColor = p.CastInterrupted;
        el.NameColor = p.NameText;
        el.HpColor = p.HpText;
        el.TextOutlineColor = p.TextOutline;

        // NamePlates
        ApplyToNamePlates(cfg.NamePlates, p, applyBorderThickness);

        // TargetCastBar
        ApplyToTargetCastBar(cfg.TargetCastBar, p, applyBorderThickness);
    }

    internal static void ApplyToTargetCastBar(TargetCastBarConfig tcb, ThemePresetDefinition p, bool applyBorderThickness)
    {
        tcb.BarTexture = p.BarTexture;
        if (applyBorderThickness) tcb.BorderThickness = p.BorderThickness;
        tcb.BackgroundColor = p.Background;
        tcb.BorderColor = p.Border;
        tcb.EnemyCastColor = p.CastNormal;
        tcb.InterruptibleCastColor = p.CastInterrupted;
        tcb.FriendlyCastColor = p.CustomHp;
        tcb.InterruptedColor = p.CastInterrupted;
        tcb.CompletedColor = p.CastCompleted;
        tcb.SparkColor = p.Spark;
        tcb.SpellNameColor = p.NameText;
        tcb.SpellNameOutlineColor = p.TextOutline;
        tcb.CastTimeColor = p.HpText;
        tcb.CastTimeOutlineColor = p.TextOutline;
    }

    internal static void ApplyToNamePlates(NamePlateConfig np, ThemePresetDefinition p, bool applyBorderThickness)
    {
        np.BarTexture = p.BarTexture;
        if (applyBorderThickness) np.BorderThickness = p.BorderThickness;
        np.BackgroundColor = p.Background;
        np.BorderColor = p.Border;
        np.TargetBorderColor = p.SelectedStrip;
        np.FocusBorderColor = p.Invuln;
        np.DarkModeHealth = p.DarkModeHealth;
        np.DarkHealthFillColor = p.DarkHealthFill;
        np.HostileColor = p.Hostile;
        np.DamageTrailColor = p.DamageTrail;
        np.ThreatTopColor = p.EnmityTop;
        np.ThreatHighColor = p.EnmitySecond;
        np.TankLostColor = p.LowHp;
        np.CastBarColor = p.CastNormal;
        np.InterruptibleCastColor = p.CastInterrupted;
        np.NameColor = p.NameText;
        np.HpColor = p.HpText;
        np.TextOutlineColor = p.TextOutline;
    }

    private static void ApplyToUnitFrame(UnitFrameConfig uf, ThemePresetDefinition p, bool applyBorderThickness)
    {
        uf.BarTexture = p.BarTexture;
        if (applyBorderThickness) uf.BorderThickness = p.BorderThickness;
        uf.BackgroundColor = p.Background;
        uf.BorderColor = p.Border;
        uf.DarkModeHealth = p.DarkModeHealth;
        uf.DarkHealthFillColor = p.DarkHealthFill;
        uf.CustomPlayerColor = p.CustomHp;
        uf.HostileColor = p.Hostile;
        uf.NeutralColor = p.Neutral;
        uf.FriendlyNpcColor = p.FriendlyNpc;
        uf.DeadColor = p.Dead;
        uf.ShieldColor = p.Shield;
        uf.ShieldEdgeColor = p.ShieldEdge;
        uf.DamageTrailColor = p.DamageTrail;
        uf.MpColor = p.Mp;
        uf.GpColor = p.Gp;
        uf.CpColor = p.Cp;
        uf.LowHpBorderColor = p.LowHp;
        uf.InvulnBorderColor = p.Invuln;
        uf.WalkingDeadBorderColor = p.WalkingDead;
        uf.NameColor = p.NameText;
        uf.NameOutlineColor = p.TextOutline;
        uf.HpColor = p.HpText;
        uf.HpOutlineColor = p.TextOutline;
        uf.EmbeddedCastBarColor = p.CastNormal;
        uf.EmbeddedCastInterruptibleColor = p.CastInterrupted;
    }

    private static Vector4 Rgb(byte r, byte g, byte b, float a = 1f) => JobPalette.FromRgb(r, g, b, a);
}
