using System.Numerics;

namespace FElvUI.Core;

public enum JobColorScheme
{
    Standard = 0,
    NordicSoft = 1,
}

public enum JobIconStyle
{
    FramedSquare = 0,       // 方框底色职业图标 (62100 + JobId)
    GlowingTransparent = 1, // 透明发光职业图标 (62000 + JobId)
}

internal static class JobPalette
{
    public static readonly string[] JobIconStyleLabels =
    [
        "方框底色图标",
        "透明发光图标",
    ];

    public static uint GetJobIconId(uint classJobId, JobIconStyle style)
        => classJobId == 0 ? 0u : (style == JobIconStyle.GlowingTransparent ? 62000u + classJobId : 62100u + classJobId);

    public static JobColorScheme ActiveScheme { get; set; } = JobColorScheme.Standard;

    public static readonly Vector4 HostileColor  = FromRgb(0xC2, 0x3B, 0x3B);
    public static readonly Vector4 NeutralColor  = FromRgb(0xC9, 0x9A, 0x36);
    public static readonly Vector4 FriendlyColor = FromRgb(0x3F, 0x9A, 0x66);
    public static readonly Vector4 DeadColor     = FromRgb(0x3D, 0x3F, 0x47);
    public static readonly Vector4 MpColor       = FromRgb(0x2B, 0x6B, 0xC9);
    public static readonly Vector4 GpColor       = FromRgb(0x2F, 0xA8, 0x6E);
    public static readonly Vector4 CpColor       = FromRgb(0x9A, 0x5B, 0xD6);

    public static Vector4 GetJobColor(uint classJobId) => GetJobColor(classJobId, ActiveScheme);

    public static Vector4 GetJobColor(uint classJobId, JobColorScheme scheme) => scheme switch
    {
        JobColorScheme.NordicSoft => GetNordicJobColor(classJobId),
        _ => GetStandardJobColor(classJobId),
    };

    public static Vector4 GetReadableNameColor(uint classJobId)
    {
        var c = GetJobColor(classJobId);
        var lifted = LiftForDarkBackground(c, 0.30f);
        float luma = 0.2126f * lifted.X + 0.7152f * lifted.Y + 0.0722f * lifted.Z;
        if (luma < 0.62f)
        {
            float needed = System.Math.Clamp((0.62f - luma) / System.MathF.Max(0.05f, 1f - luma), 0f, 0.62f);
            lifted = LiftForDarkBackground(lifted, needed);
        }
        return lifted;
    }

    public static Vector4 LiftForDarkBackground(Vector4 color, float amount = 0.24f)
    {
        return new Vector4(
            color.X + (1f - color.X) * amount,
            color.Y + (1f - color.Y) * amount,
            color.Z + (1f - color.Z) * amount,
            1f);
    }

    private static Vector4 GetStandardJobColor(uint classJobId) => classJobId switch
    {
        // Tanks
        1 or 19  => FromRgb(0x3E, 0x6F, 0xB8), // GLA / PLD
        3 or 21  => FromRgb(0xB8, 0x3A, 0x3A), // MRD / WAR
        32       => FromRgb(0x74, 0x3D, 0xA8), // DRK
        37       => FromRgb(0x5E, 0x6F, 0x9A), // GNB

        // Healers
        6 or 24  => FromRgb(0x4C, 0x9A, 0x72), // CNJ / WHM
        28       => FromRgb(0x4A, 0x73, 0xB5), // SCH
        33       => FromRgb(0xC8, 0x9B, 0x45), // AST
        40       => FromRgb(0x36, 0x82, 0xB8), // SGE

        // Melee DPS
        2 or 20  => FromRgb(0xC6, 0x87, 0x34), // PGL / MNK
        4 or 22  => FromRgb(0x43, 0x5A, 0xB8), // LNC / DRG
        29 or 30 => FromRgb(0x9E, 0x38, 0x62), // ROG / NIN
        34       => FromRgb(0xBD, 0x67, 0x34), // SAM
        39       => FromRgb(0x7E, 0x3D, 0x82), // RPR
        41       => FromRgb(0x2F, 0x8B, 0x6B), // VPR

        // Physical Ranged
        5 or 23  => FromRgb(0x6E, 0x96, 0x48), // ARC / BRD
        31       => FromRgb(0x47, 0x98, 0xA6), // MCH
        38       => FromRgb(0xC4, 0x6A, 0x78), // DNC

        // Magical Ranged
        7 or 25  => FromRgb(0x6B, 0x4E, 0xA6), // THM / BLM
        26 or 27 => FromRgb(0x39, 0x8A, 0x5D), // ACN / SMN
        35       => FromRgb(0xBD, 0x3B, 0x52), // RDM
        36       => FromRgb(0x3B, 0x63, 0xB8), // BLU
        42       => FromRgb(0xC2, 0x54, 0x98), // PCT

        // Crafters / Gatherers
        8 or 9 or 10 or 11 or 12 or 13 or 14 or 15 => FromRgb(0x6B, 0x7B, 0x8C),
        16 or 17 or 18                             => FromRgb(0x52, 0x8C, 0x63),

        // Fallback (warm amber)
        _ => FromRgb(0xD9, 0x8A, 0x2B),
    };

    private static Vector4 GetNordicJobColor(uint classJobId) => classJobId switch
    {
        // Tanks (Nordic muted steel/rose/plum)
        1 or 19  => FromRgb(0x6E, 0x95, 0xC4), // PLD
        3 or 21  => FromRgb(0xBF, 0x61, 0x6A), // WAR
        32       => FromRgb(0x9A, 0x7A, 0xB8), // DRK
        37       => FromRgb(0x7B, 0x8F, 0xB2), // GNB

        // Healers (Nordic sage/mist/amber/frost)
        6 or 24  => FromRgb(0x88, 0xB8, 0x9A), // WHM
        28       => FromRgb(0x7A, 0x9D, 0xC4), // SCH
        33       => FromRgb(0xD4, 0xB4, 0x78), // AST
        40       => FromRgb(0x71, 0xA8, 0xBE), // SGE

        // Melee DPS
        2 or 20  => FromRgb(0xD0, 0x9A, 0x66), // MNK
        4 or 22  => FromRgb(0x78, 0x88, 0xC2), // DRG
        29 or 30 => FromRgb(0xB4, 0x6E, 0x88), // NIN
        34       => FromRgb(0xC9, 0x84, 0x64), // SAM
        39       => FromRgb(0x9F, 0x72, 0xA6), // RPR
        41       => FromRgb(0x6A, 0xAD, 0x95), // VPR

        // Physical Ranged
        5 or 23  => FromRgb(0x98, 0xB5, 0x7A), // BRD
        31       => FromRgb(0x75, 0xB2, 0xBD), // MCH
        38       => FromRgb(0xCE, 0x8D, 0x98), // DNC

        // Magical Ranged
        7 or 25  => FromRgb(0x8E, 0x78, 0xBD), // BLM
        26 or 27 => FromRgb(0x72, 0xAC, 0x8B), // SMN
        35       => FromRgb(0xC6, 0x6E, 0x7F), // RDM
        36       => FromRgb(0x6F, 0x8E, 0xC6), // BLU
        42       => FromRgb(0xC9, 0x81, 0xAB), // PCT

        // Crafters / Gatherers
        8 or 9 or 10 or 11 or 12 or 13 or 14 or 15 => FromRgb(0x84, 0x92, 0xA6),
        16 or 17 or 18                             => FromRgb(0x7C, 0xAB, 0x8C),

        _ => FromRgb(0xD4, 0xA4, 0x6A),
    };

    public static string GetJobAbbreviation(uint classJobId) => classJobId switch
    {
        1 => "GLA", 2 => "PGL", 3 => "MRD", 4 => "LNC", 5 => "ARC", 6 => "CNJ", 7 => "THM",
        19 => "PLD", 20 => "MNK", 21 => "WAR", 22 => "DRG", 23 => "BRD", 24 => "WHM", 25 => "BLM",
        26 => "ACN", 27 => "SMN", 28 => "SCH", 29 => "ROG", 30 => "NIN", 31 => "MCH", 32 => "DRK",
        33 => "AST", 34 => "SAM", 35 => "RDM", 36 => "BLU", 37 => "GNB", 38 => "DNC", 39 => "RPR",
        40 => "SGE", 41 => "VPR", 42 => "PCT",
        8 => "CRP", 9 => "BSM", 10 => "ARM", 11 => "GSM", 12 => "LTW", 13 => "WVR", 14 => "ALC", 15 => "CUL",
        16 => "MIN", 17 => "BTN", 18 => "FSH",
        _ => string.Empty,
    };

    public static string GetJobChineseName(uint classJobId) => classJobId switch
    {
        1 => "剑术", 19 => "骑士", 3 => "斧术", 21 => "战士", 32 => "暗骑", 37 => "绝枪",
        6 => "幻术", 24 => "白魔", 28 => "学者", 33 => "占星", 40 => "贤者",
        2 => "格斗", 20 => "武僧", 4 => "枪术", 22 => "龙骑", 29 => "双剑", 30 => "忍者",
        34 => "武士", 39 => "钐镰", 41 => "蝰蛇",
        5 => "弓箭", 23 => "诗人", 31 => "机工", 38 => "舞者",
        7 => "咒术", 25 => "黑魔", 26 => "秘术", 27 => "召唤", 35 => "赤魔", 36 => "青魔", 42 => "绘灵",
        8 => "刻木", 9 => "锻铁", 10 => "铸甲", 11 => "雕金", 12 => "制革", 13 => "裁衣", 14 => "炼金", 15 => "烹调",
        16 => "采矿", 17 => "园艺", 18 => "捕鱼",
        _ => string.Empty,
    };

    public static bool IsMpRelevantJob(uint classJobId) => classJobId switch
    {
        1 or 19 or 32 => true,                          // PLD, DRK
        6 or 24 or 28 or 33 or 40 => true,              // WHM, SCH, AST, SGE
        7 or 25 or 26 or 27 or 35 or 36 or 42 => true,  // BLM, ACN/SMN, RDM, BLU, PCT
        _ => false,
    };

    public static bool IsGatherer(uint classJobId) => classJobId is 16 or 17 or 18;
    public static bool IsCrafter(uint classJobId) => classJobId is >= 8 and <= 15;

    public static Vector4 FromRgb(byte r, byte g, byte b, float a = 1f)
        => new(r / 255f, g / 255f, b / 255f, a);
}
