using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;

namespace FElvUI.Core;

public enum BarTextureStyle
{
    Smooth = 0,       // 柔和立体光泽（复刻参考图 Immolate / Channeling 质感）
    Flat = 1,         // 纯平无渐变（经典 ElvUI Flat）
    Glossy = 2,       // 经典玻璃高光分段质感
    Minimalist = 3,   // 极简 12% 柔和上下渐变
    LeadingSheen = 4, // 立体光泽 + 向进度前沿轻度提亮
    GlassFrost = 5,   // 毛玻璃微光（顶边 1px 冰白高光 + 通透平滑衰减）
    SilkBevel = 6,    // 丝绸微倒角（上下柔和微倒角光泽）
    TechStripe = 7,   // 微斜纹科技（45° 极细低对比度斜纹肌理）
}

/// <summary>
/// Procedural native FFXIV kernel Texture* library built via Dalamud's official ITextureProvider.
/// All bar textures are pure luminance + alpha so TextureImageNode.Color tints them losslessly
/// with zero DX11 shader hot-swap conflicts.
/// </summary>
internal sealed unsafe class UiTextureLibrary : IDisposable
{
    public const float ShieldGlowPadFracX = 0.16f;
    public const float ShieldGlowPadFracY = 0.12f;
    public const float SquareGlowPadFrac = 0.16f;

    private readonly ITextureProvider _textureProvider;
    private readonly IPluginLog _log;
    private readonly Dictionary<BarTextureStyle, nint> _barTextures = new();
    private nint _sparkTexture;
    private nint _shieldGlowUpTexture;
    private nint _shieldGlowDownTexture;
    private nint _squareGlowTexture;
    private bool _disposed;

    public static readonly string[] StyleLabels =
    [
        "柔和光泽",
        "纯平极简",
        "玻璃高光",
        "极简微渐变",
        "前沿提亮",
        "毛玻璃微光",
        "丝绸微倒角",
        "微斜纹科技",
    ];

    public bool IsInitialized { get; private set; }
    public Texture* SparkTexture => (Texture*)_sparkTexture;
    public Texture* ShieldGlowUpTexture => (Texture*)_shieldGlowUpTexture;
    public Texture* ShieldGlowDownTexture => (Texture*)_shieldGlowDownTexture;
    public Texture* SquareGlowTexture => (Texture*)_squareGlowTexture;

    public UiTextureLibrary(ITextureProvider textureProvider, IPluginLog log)
    {
        _textureProvider = textureProvider;
        _log = log;
    }

    public void Initialize()
    {
        if (IsInitialized || _disposed) return;

        try
        {
            _barTextures[BarTextureStyle.Smooth]       = CreateBarTexture("FElvUI_Bar_Smooth", 64, 64, EvalSmooth);
            _barTextures[BarTextureStyle.Flat]         = CreateBarTexture("FElvUI_Bar_Flat", 8, 8, EvalFlat);
            _barTextures[BarTextureStyle.Glossy]       = CreateBarTexture("FElvUI_Bar_Glossy", 64, 64, EvalGlossy);
            _barTextures[BarTextureStyle.Minimalist]   = CreateBarTexture("FElvUI_Bar_Minimalist", 64, 64, EvalMinimalist);
            _barTextures[BarTextureStyle.LeadingSheen] = CreateBarTexture("FElvUI_Bar_LeadingSheen", 64, 64, EvalLeadingSheen);
            _barTextures[BarTextureStyle.GlassFrost]   = CreateBarTexture("FElvUI_Bar_GlassFrost", 64, 64, EvalGlassFrost);
            _barTextures[BarTextureStyle.SilkBevel]    = CreateBarTexture("FElvUI_Bar_SilkBevel", 64, 64, EvalSilkBevel);
            _barTextures[BarTextureStyle.TechStripe]   = CreateBarTexture("FElvUI_Bar_TechStripe", 64, 64, EvalTechStripe);
            _sparkTexture = CreateSparkTexture("FElvUI_SparkGlow", 32, 64);
            _shieldGlowUpTexture = CreateShieldGlowTexture("FElvUI_ShieldGlow_Up", 80, 100, upward: true);
            _shieldGlowDownTexture = CreateShieldGlowTexture("FElvUI_ShieldGlow_Down", 80, 100, upward: false);
            _squareGlowTexture = CreateSquareGlowTexture("FElvUI_SquareGlow", 80, 80);

            IsInitialized = true;
            _log.Information($"[FElvUI] UiTextureLibrary initialized ({_barTextures.Count} bar textures + SparkGlow + 3 status glow textures).");
        }
        catch (Exception ex)
        {
            _log.Error(ex, "[FElvUI] Failed to initialize procedural UiTextureLibrary.");
        }
    }

    public Texture* GetBarTexture(BarTextureStyle style)
    {
        if (_barTextures.TryGetValue(style, out nint ptr) && ptr != 0)
            return (Texture*)ptr;
        if (_barTextures.TryGetValue(BarTextureStyle.Smooth, out nint fallback) && fallback != 0)
            return (Texture*)fallback;
        return null;
    }

    public bool ContainsTexture(Texture* tex)
    {
        if (tex == null) return false;
        nint target = (nint)tex;
        if (_sparkTexture != 0 && _sparkTexture == target) return true;
        if (_shieldGlowUpTexture != 0 && _shieldGlowUpTexture == target) return true;
        if (_shieldGlowDownTexture != 0 && _shieldGlowDownTexture == target) return true;
        if (_squareGlowTexture != 0 && _squareGlowTexture == target) return true;
        foreach (var (_, ptr) in _barTextures)
        {
            if (ptr == target) return true;
        }
        return false;
    }

    private nint CreateBarTexture(string debugName, int width, int height, Func<float, float, float> evalLuma)
    {
        byte[] rgba = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            float v = height > 1 ? (float)y / (height - 1) : 0.5f;
            for (int x = 0; x < width; x++)
            {
                float u = width > 1 ? (float)x / (width - 1) : 0.5f;
                float luma = Math.Clamp(evalLuma(u, v), 0f, 1f);
                byte b = (byte)MathF.Round(luma * 255f);
                int idx = (y * width + x) * 4;
                rgba[idx + 0] = b;
                rgba[idx + 1] = b;
                rgba[idx + 2] = b;
                rgba[idx + 3] = 255;
            }
        }

        var spec = RawImageSpecification.Rgba32(width, height);
        var wrap = _textureProvider.CreateFromRaw(spec, rgba, debugName);
        return _textureProvider.ConvertToKernelTexture(wrap, leaveWrapOpen: false);
    }

    private nint CreateSparkTexture(string debugName, int width, int height)
    {
        byte[] rgba = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            float v = (float)(y + 0.5f) / height;
            // Subtle vertical edge feathering so spark sits gracefully inside bar height
            float vEdge = MathF.Min(SmoothStep(0.0f, 0.14f, v), SmoothStep(1.0f, 0.86f, v));

            for (int x = 0; x < width; x++)
            {
                float u = (float)(x + 0.5f) / width;
                float dist = MathF.Abs(u - 0.5f) * 2f; // 0 at center, 1 at left/right edge

                // Crisp core (~2px wide) + smooth Gaussian halo
                float core = MathF.Exp(-dist * dist * 46f);
                float glow = MathF.Exp(-dist * dist * 5.2f) * 0.55f;
                float edgeFade = Math.Clamp(1f - dist, 0f, 1f);
                float alpha = Math.Clamp((core + glow * edgeFade) * vEdge, 0f, 1f);

                int idx = (y * width + x) * 4;
                rgba[idx + 0] = 255;
                rgba[idx + 1] = 255;
                rgba[idx + 2] = 255;
                rgba[idx + 3] = (byte)MathF.Round(alpha * 255f);
            }
        }

        var spec = RawImageSpecification.Rgba32(width, height);
        var wrap = _textureProvider.CreateFromRaw(spec, rgba, debugName);
        return _textureProvider.ConvertToKernelTexture(wrap, leaveWrapOpen: false);
    }

    private nint CreateShieldGlowTexture(string debugName, int width, int height, bool upward)
    {
        // Exact sqpack-verified 48x64 (0.75:1) FFXIV HR1 status shield inner core pentagons (rounded by r=0.028).
        const float aspect = 0.75f;
        const float cornerRadius = 0.028f;
        ReadOnlySpan<Vector2> verts = upward
            ? [
                new Vector2(0.500f * aspect, 0.056f),
                new Vector2(0.917f * aspect, 0.228f),
                new Vector2(0.917f * aspect, 0.807f),
                new Vector2(0.083f * aspect, 0.807f),
                new Vector2(0.083f * aspect, 0.228f),
            ]
            : [
                new Vector2(0.083f * aspect, 0.193f),
                new Vector2(0.917f * aspect, 0.193f),
                new Vector2(0.917f * aspect, 0.772f),
                new Vector2(0.500f * aspect, 0.944f),
                new Vector2(0.083f * aspect, 0.772f),
            ];

        byte[] rgba = new byte[width * height * 4];
        float spanX = 1f + 2f * ShieldGlowPadFracX;
        float spanY = 1f + 2f * ShieldGlowPadFracY;

        for (int y = 0; y < height; y++)
        {
            float ty = (y + 0.5f) / height;
            float v = (ty - 0.5f) * spanY + 0.5f;
            for (int x = 0; x < width; x++)
            {
                float tx = (x + 0.5f) / width;
                float u = (tx - 0.5f) * spanX + 0.5f;
                float sd = SignedDistConvexPoly(new Vector2(u * aspect, v), verts) - cornerRadius;
                float alpha = EvaluateStatusGlowAlpha(sd, outerEnd: 0.115f, outerFadeStart: 0.082f);

                int idx = (y * width + x) * 4;
                rgba[idx + 0] = 255;
                rgba[idx + 1] = 255;
                rgba[idx + 2] = 255;
                rgba[idx + 3] = (byte)MathF.Round(alpha * 255f);
            }
        }

        var spec = RawImageSpecification.Rgba32(width, height);
        var wrap = _textureProvider.CreateFromRaw(spec, rgba, debugName);
        return _textureProvider.ConvertToKernelTexture(wrap, leaveWrapOpen: false);
    }

    private nint CreateSquareGlowTexture(string debugName, int width, int height)
    {
        const float r = 0.04f;
        const float halfExtent = 0.5f - r;
        float span = 1f + 2f * SquareGlowPadFrac;
        byte[] rgba = new byte[width * height * 4];

        for (int y = 0; y < height; y++)
        {
            float ty = (y + 0.5f) / height;
            float v = (ty - 0.5f) * span + 0.5f;
            float dy = MathF.Abs(v - 0.5f) - halfExtent;
            for (int x = 0; x < width; x++)
            {
                float tx = (x + 0.5f) / width;
                float u = (tx - 0.5f) * span + 0.5f;
                float dx = MathF.Abs(u - 0.5f) - halfExtent;

                float ox = MathF.Max(dx, 0f);
                float oy = MathF.Max(dy, 0f);
                float outside = MathF.Sqrt(ox * ox + oy * oy);
                float inside = MathF.Min(MathF.Max(dx, dy), 0f);
                float sd = outside + inside - r;

                float alpha = EvaluateStatusGlowAlpha(sd, outerEnd: 0.155f, outerFadeStart: 0.110f);

                int idx = (y * width + x) * 4;
                rgba[idx + 0] = 255;
                rgba[idx + 1] = 255;
                rgba[idx + 2] = 255;
                rgba[idx + 3] = (byte)MathF.Round(alpha * 255f);
            }
        }

        var spec = RawImageSpecification.Rgba32(width, height);
        var wrap = _textureProvider.CreateFromRaw(spec, rgba, debugName);
        return _textureProvider.ConvertToKernelTexture(wrap, leaveWrapOpen: false);
    }

    private static float EvaluateStatusGlowAlpha(float sd, float outerEnd, float outerFadeStart)
    {
        if (sd <= -0.024f) return 0f;
        if (sd < 0.0f) return SmoothStep(-0.024f, 0.0f, sd);
        if (sd <= 0.022f) return 1.0f;
        float t = (sd - 0.022f) / 0.048f;
        float halo = MathF.Exp(-t * t) * 0.90f;
        return Math.Clamp(halo * SmoothStep(outerEnd, outerFadeStart, sd), 0f, 1f);
    }

    private static float SignedDistConvexPoly(Vector2 p, ReadOnlySpan<Vector2> verts)
    {
        int n = verts.Length;
        float minDistSq = float.MaxValue;
        bool hasPos = false;
        bool hasNeg = false;

        for (int i = 0; i < n; i++)
        {
            Vector2 a = verts[i];
            Vector2 b = verts[(i + 1) % n];
            Vector2 e = b - a;
            Vector2 w = p - a;

            float eLenSq = Vector2.Dot(e, e);
            float t = eLenSq > 1e-8f ? Math.Clamp(Vector2.Dot(w, e) / eLenSq, 0f, 1f) : 0f;
            Vector2 closest = w - e * t;
            float distSq = Vector2.Dot(closest, closest);
            if (distSq < minDistSq) minDistSq = distSq;

            float cross = e.X * w.Y - e.Y * w.X;
            if (cross > 1e-7f) hasPos = true;
            else if (cross < -1e-7f) hasNeg = true;
        }

        float dist = MathF.Sqrt(minDistSq);
        bool inside = !(hasPos && hasNeg);
        return inside ? -dist : dist;
    }

    private static float EvalFlat(float u, float v) => 1.0f;

    private static float EvalSmooth(float u, float v)
    {
        // Reference-inspired soft metallic sheen:
        // crisp subtle top lip, warm upper highlight, gentle smooth curve into darker bottom.
        float lip = v < 0.06f ? Lerp(1.00f, 0.94f, v / 0.06f) : 0f;
        if (v < 0.06f) return lip;
        if (v < 0.42f) return Lerp(0.94f, 0.98f, MathF.Sin(((v - 0.06f) / 0.36f) * MathF.PI));
        return Lerp(0.92f, 0.62f, MathF.Pow((v - 0.42f) / 0.58f, 1.15f));
    }

    private static float EvalGlossy(float u, float v)
    {
        // Classic crisp glass highlight band across upper half
        if (v < 0.05f) return 1.00f;
        if (v < 0.46f) return Lerp(0.98f, 0.84f, (v - 0.05f) / 0.41f);
        if (v < 0.50f) return Lerp(0.76f, 0.66f, (v - 0.46f) / 0.04f);
        return Lerp(0.68f, 0.82f, (v - 0.50f) / 0.50f);
    }

    private static float EvalMinimalist(float u, float v)
    {
        return Lerp(1.00f, 0.88f, v);
    }

    private static float EvalLeadingSheen(float u, float v)
    {
        float baseCurve = EvalSmooth(u, v);
        float horiz = Lerp(0.84f, 1.05f, MathF.Pow(u, 1.3f));
        return Math.Clamp(baseCurve * horiz, 0f, 1f);
    }

    private static float EvalGlassFrost(float u, float v)
    {
        // Crisp ice-white top specular lip + airy smooth attenuation for translucent glass bars
        if (v < 0.04f) return 1.00f;
        if (v < 0.14f) return Lerp(0.98f, 0.88f, (v - 0.04f) / 0.10f);
        if (v < 0.55f) return Lerp(0.88f, 0.78f, (v - 0.14f) / 0.41f);
        return Lerp(0.78f, 0.68f, (v - 0.55f) / 0.45f);
    }

    private static float EvalSilkBevel(float u, float v)
    {
        // Refined satin bevel: soft warm top rim, broad velvety midtone, gentle bottom fold
        if (v < 0.08f) return Lerp(0.98f, 0.90f, v / 0.08f);
        if (v < 0.50f) return Lerp(0.90f, 0.94f, MathF.Sin(((v - 0.08f) / 0.42f) * MathF.PI));
        if (v > 0.90f) return Lerp(0.74f, 0.64f, (v - 0.90f) / 0.10f);
        return Lerp(0.90f, 0.74f, (v - 0.50f) / 0.40f);
    }

    private static float EvalTechStripe(float u, float v)
    {
        // Smooth matte base with subtle 45-degree diagonal micro-stripes (~6% contrast)
        float baseLuma = Lerp(0.96f, 0.82f, v);
        float phase = (u + v) * 8f;
        float frac = phase - MathF.Floor(phase);
        float stripe = frac < 0.5f ? 0.03f : -0.03f;
        return Math.Clamp(baseLuma + stripe, 0f, 1f);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0f, 1f);

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        if (MathF.Abs(edge1 - edge0) < 1e-6f) return 0f;
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        foreach (var (_, ptr) in _barTextures)
        {
            if (ptr != 0)
            {
                try { ((Texture*)ptr)->DecRef(); }
                catch (Exception ex) { _log.Warning($"[FElvUI] Texture DecRef warning: {ex.Message}"); }
            }
        }
        _barTextures.Clear();

        if (_sparkTexture != 0)
        {
            try { ((Texture*)_sparkTexture)->DecRef(); }
            catch (Exception ex) { _log.Warning($"[FElvUI] Spark texture DecRef warning: {ex.Message}"); }
            _sparkTexture = 0;
        }

        ReleaseTextureRef(ref _shieldGlowUpTexture, "ShieldGlowUp");
        ReleaseTextureRef(ref _shieldGlowDownTexture, "ShieldGlowDown");
        ReleaseTextureRef(ref _squareGlowTexture, "SquareGlow");
    }

    private void ReleaseTextureRef(ref nint ptr, string label)
    {
        if (ptr == 0) return;
        try { ((Texture*)ptr)->DecRef(); }
        catch (Exception ex) { _log.Warning($"[FElvUI] {label} texture DecRef warning: {ex.Message}"); }
        ptr = 0;
    }
}
