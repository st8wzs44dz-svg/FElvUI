using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Newtonsoft.Json;

namespace FElvUI.Core;

internal static class PresetShareCodec
{
    public const string Prefix = "FELVUI1:";
    public const int CurrentFormatVersion = 1;
    private const int MaxDecompressedBytes = 512 * 1024;

    private static readonly JsonSerializerSettings CodecSettings = new()
    {
        NullValueHandling = NullValueHandling.Ignore,
        Formatting = Formatting.None,
        ObjectCreationHandling = ObjectCreationHandling.Replace,
    };

    public static string Encode(PresetShareEnvelope envelope)
    {
        var filtered = new PresetShareEnvelope
        {
            FormatVersion = CurrentFormatVersion,
            PluginVersion = string.IsNullOrWhiteSpace(envelope.PluginVersion) ? "2.0.1" : envelope.PluginVersion,
            Name = string.IsNullOrWhiteSpace(envelope.Name) ? "未命名预设" : envelope.Name.Trim(),
            Description = envelope.Description?.Trim() ?? string.Empty,
            CreatedAtUtc = envelope.CreatedAtUtc == default ? DateTime.UtcNow : envelope.CreatedAtUtc,
            Scope = envelope.Scope,
            Payload = FilterPayloadByScope(envelope.Payload, envelope.Scope),
        };

        string json = JsonConvert.SerializeObject(filtered, CodecSettings);
        byte[] utf8 = Encoding.UTF8.GetBytes(json);

        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            gz.Write(utf8, 0, utf8.Length);
        }
        return Prefix + Convert.ToBase64String(ms.ToArray());
    }

    public static bool TryDecode(string? rawInput, out PresetShareEnvelope? envelope, out string error)
    {
        envelope = null;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(rawInput))
        {
            error = "请输入或粘贴分享码。";
            return false;
        }

        string cleaned = StripWhitespace(rawInput);
        if (!cleaned.StartsWith(Prefix, StringComparison.Ordinal))
        {
            error = $"分享码格式无效，需以 {Prefix} 开头。";
            return false;
        }

        byte[] compressed;
        try
        {
            compressed = Convert.FromBase64String(cleaned[Prefix.Length..]);
        }
        catch (FormatException)
        {
            error = "分享码 Base64 内容损坏，请确认已完整复制。";
            return false;
        }

        byte[] decompressed;
        try
        {
            using var inputMs = new MemoryStream(compressed);
            using var gz = new GZipStream(inputMs, CompressionMode.Decompress);
            using var outMs = new MemoryStream();
            byte[] buf = new byte[4096];
            int total = 0;
            int read;
            while ((read = gz.Read(buf, 0, buf.Length)) > 0)
            {
                total += read;
                if (total > MaxDecompressedBytes)
                {
                    error = "分享码解压后超出安全大小限制。";
                    return false;
                }
                outMs.Write(buf, 0, read);
            }
            decompressed = outMs.ToArray();
        }
        catch (Exception)
        {
            error = "分享码压缩数据损坏或已截断。";
            return false;
        }

        PresetShareEnvelope? parsed;
        try
        {
            string json = Encoding.UTF8.GetString(decompressed);
            parsed = JsonConvert.DeserializeObject<PresetShareEnvelope>(json, CodecSettings);
        }
        catch (Exception)
        {
            error = "分享码内容解析失败，请确认来源有效。";
            return false;
        }

        if (parsed == null || parsed.Payload == null)
        {
            error = "分享码内容为空。";
            return false;
        }

        if (parsed.FormatVersion != CurrentFormatVersion)
        {
            error = $"不支持的分享码版本: v{parsed.FormatVersion}。";
            return false;
        }

        PresetScopeMask actual = PresetScopeMask.None;
        if (parsed.Payload.Theme != null) actual |= PresetScopeMask.Theme;
        if (parsed.Payload.PlayerCastBar != null) actual |= PresetScopeMask.PlayerCastBar;
        if (parsed.Payload.TargetCastBar != null) actual |= PresetScopeMask.TargetCastBar;
        if (parsed.Payload.PlayerFrame != null) actual |= PresetScopeMask.PlayerFrame;
        if (parsed.Payload.TargetFrame != null) actual |= PresetScopeMask.TargetFrame;
        if (parsed.Payload.FocusFrame != null) actual |= PresetScopeMask.FocusFrame;
        if (parsed.Payload.PartyList != null) actual |= PresetScopeMask.PartyList;
        if (parsed.Payload.EnemyList != null) actual |= PresetScopeMask.EnemyList;
        if (parsed.Payload.NamePlates != null) actual |= PresetScopeMask.NamePlates;
        if (actual == PresetScopeMask.None)
        {
            error = "分享码不包含任何可导入的模块配置。";
            return false;
        }

        if (parsed.Scope.HasFlag(PresetScopeMask.ModulePositions))
            actual |= PresetScopeMask.ModulePositions;

        parsed.Scope = actual;
        envelope = parsed;
        return true;
    }

    private static PresetPayload FilterPayloadByScope(PresetPayload src, PresetScopeMask scope) => new()
    {
        Theme = scope.HasFlag(PresetScopeMask.Theme) ? src.Theme : null,
        PlayerCastBar = scope.HasFlag(PresetScopeMask.PlayerCastBar) ? src.PlayerCastBar : null,
        TargetCastBar = scope.HasFlag(PresetScopeMask.TargetCastBar) ? src.TargetCastBar : null,
        PlayerFrame = scope.HasFlag(PresetScopeMask.PlayerFrame) ? src.PlayerFrame : null,
        TargetFrame = scope.HasFlag(PresetScopeMask.TargetFrame) ? src.TargetFrame : null,
        FocusFrame = scope.HasFlag(PresetScopeMask.FocusFrame) ? src.FocusFrame : null,
        PartyList = scope.HasFlag(PresetScopeMask.PartyList) ? src.PartyList : null,
        EnemyList = scope.HasFlag(PresetScopeMask.EnemyList) ? src.EnemyList : null,
        NamePlates = scope.HasFlag(PresetScopeMask.NamePlates) ? src.NamePlates : null,
    };

    private static string StripWhitespace(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (!char.IsWhiteSpace(c))
                sb.Append(c);
        }
        return sb.ToString();
    }
}
