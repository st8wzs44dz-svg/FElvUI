using System;
using System.Globalization;
using System.Numerics;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Nodes;
using KamiToolKit.Overlay.UiOverlay;
using KamiToolKit.Premade.Node;
using KamiToolKit.Premade.Node.Simple;

namespace FElvUI.Modules.PlayerCastBar;

/// <summary>
/// Native FFXIV UI layer ElvUI / Forever Simple Castbar node built with KamiToolKit.
/// Uses procedural kernel textures for smooth bar shading and soft Gaussian spark glow,
/// and native Atk TextNodes using the game's built-in fonts.
/// </summary>
internal sealed unsafe class PlayerCastBarNode : OverlayNode
{
    private readonly PlayerCastBarConfig _cfg;
    private readonly UiTextureLibrary _textures;
    private readonly Action _saveConfig;

    private OverlayLayer _overlayLayer;
    public override OverlayLayer OverlayLayer => _overlayLayer;
    public override bool HideWithNativeUi => true;

    public void SetOverlayLayer(OverlayLayer layer) => _overlayLayer = layer;

    // Visual hierarchy (strict Z-order bottom -> top)
    private readonly BackgroundImageNode _outerBorder;
    private readonly BackgroundImageNode _iconBorder;
    private readonly BackgroundImageNode _iconBackdrop;
    private readonly SimpleImageNode     _iconNode;
    private readonly BackgroundImageNode _barBackdrop;
    private readonly TextureImageNode    _fillBar;
    private readonly BackgroundImageNode _latencyZone;
    private readonly BackgroundImageNode _slidecastTick;
    private readonly TextureImageNode    _sparkNode;
    private readonly TextNode            _spellNameText;
    private readonly TextNode            _castTimeText;
    private readonly TextNode            _latencyLabelText;

    // Dirty tracking caches
    private Texture* _boundFillTexture;
    private Texture* _boundSparkTexture;
    private uint _loadedIconId;
    private uint _croppedIconId;
    private float _lastIconCrop = -1f;
    private bool _lastUnlockDragging;
    private bool _loggedFirstAnchor;
    private bool _lastLoggedHudLayoutOpen;

    private uint _lastNameFontSize;
    private FontType _lastNameFontType;
    private string _lastNameString = string.Empty;

    private uint _lastTimeFontSize;
    private FontType _lastTimeFontType;
    private string _lastTimeString = string.Empty;

    private uint _lastLatFontSize;
    private FontType _lastLatFontType;
    private string _lastLatString = string.Empty;

    public PlayerCastBarNode(
        PlayerCastBarConfig cfg,
        UiTextureLibrary textures,
        Action saveConfig)
    {
        _cfg = cfg;
        _textures = textures;
        _saveConfig = saveConfig;
        _overlayLayer = ToOverlayLayer(cfg.OverlayLayer);

        Position = new Vector2(MathF.Round(cfg.X), MathF.Round(cfg.Y));
        Size = new Vector2(MathF.Round(cfg.Width), MathF.Round(cfg.Height));
        VanillaHudAnchor.SetOverlayVisible(this, false);

        // 1. Main crisp black outer border
        _outerBorder = new BackgroundImageNode
        {
            Color = cfg.BorderColor,
            IsVisible = true,
        };
        _outerBorder.AttachNode(this, NodePosition.AsLastChild);

        // 2. Separate icon border (visible only when IconGap > 0)
        _iconBorder = new BackgroundImageNode
        {
            Color = cfg.BorderColor,
            IsVisible = false,
        };
        _iconBorder.AttachNode(this, NodePosition.AsLastChild);

        // 3. Icon dark backing
        _iconBackdrop = new BackgroundImageNode
        {
            Color = cfg.BackgroundColor,
            IsVisible = false,
        };
        _iconBackdrop.AttachNode(this, NodePosition.AsLastChild);

        // 4. Action Icon (with UV crop to strip vanilla bright bevel)
        _iconNode = new SimpleImageNode
        {
            FitTexture = true,
            WrapMode = WrapMode.Stretch,
            Color = Vector4.One,
            IsVisible = false,
        };
        _iconNode.AttachNode(this, NodePosition.AsLastChild);

        // 5. Progress bar matte dark backing
        _barBackdrop = new BackgroundImageNode
        {
            Color = cfg.BackgroundColor,
            IsVisible = true,
        };
        _barBackdrop.AttachNode(this, NodePosition.AsLastChild);

        // 6. Procedural fill bar texture
        _fillBar = new TextureImageNode
        {
            FitTexture = true,
            WrapMode = WrapMode.Stretch,
            Color = cfg.NormalCastColor,
            IsVisible = false,
        };
        _fillBar.AttachNode(this, NodePosition.AsLastChild);

        // 7. Latency safe zone red overlay
        _latencyZone = new BackgroundImageNode
        {
            Color = cfg.LatencyZoneColor,
            IsVisible = false,
        };
        _latencyZone.AttachNode(this, NodePosition.AsLastChild);

        // 8. Slidecast vertical white marker line
        _slidecastTick = new BackgroundImageNode
        {
            Color = cfg.SlidecastTickColor,
            IsVisible = false,
        };
        _slidecastTick.AttachNode(this, NodePosition.AsLastChild);

        // 9. Soft Gaussian Spark glow at leading edge
        _sparkNode = new TextureImageNode
        {
            FitTexture = true,
            WrapMode = WrapMode.Stretch,
            Color = cfg.SparkColor,
            IsVisible = false,
        };
        _sparkNode.AttachNode(this, NodePosition.AsLastChild);

        // 10. Spell Name (Native TextNode)
        _lastNameFontType = PlayerCastBarConfig.ToFontType(cfg.SpellNameFont);
        _lastNameFontSize = (uint)Math.Clamp(cfg.SpellNameFontSize, 8, 40);
        _spellNameText = new TextNode
        {
            FontType = _lastNameFontType,
            FontSize = _lastNameFontSize,
            AlignmentType = AlignmentType.Left,
            TextFlags = TextFlags.Edge | TextFlags.Ellipsis,
            TextColor = cfg.SpellNameColor,
            TextOutlineColor = cfg.SpellNameOutlineColor,
            IsVisible = true,
        };
        _spellNameText.AttachNode(this, NodePosition.AsLastChild);

        // 11. Cast Time (Native TextNode)
        _lastTimeFontType = PlayerCastBarConfig.ToFontType(cfg.CastTimeFont);
        _lastTimeFontSize = (uint)Math.Clamp(cfg.CastTimeFontSize, 8, 40);
        _castTimeText = new TextNode
        {
            FontType = _lastTimeFontType,
            FontSize = _lastTimeFontSize,
            AlignmentType = AlignmentType.Right,
            TextFlags = TextFlags.Edge,
            TextColor = cfg.CastTimeColor,
            TextOutlineColor = cfg.CastTimeOutlineColor,
            IsVisible = true,
        };
        _castTimeText.AttachNode(this, NodePosition.AsLastChild);

        // 12. Latency label positioned above top border (like reference 203ms / 211ms)
        _lastLatFontType = FontType.MiedingerMed;
        _lastLatFontSize = (uint)Math.Clamp(cfg.LatencyFontSize, 8, 28);
        _latencyLabelText = new TextNode
        {
            FontType = _lastLatFontType,
            FontSize = _lastLatFontSize,
            AlignmentType = AlignmentType.Right,
            TextFlags = TextFlags.Edge,
            TextColor = cfg.LatencyTextColor,
            TextOutlineColor = new Vector4(0f, 0f, 0f, 0.95f),
            IsVisible = false,
        };
        _latencyLabelText.AttachNode(this, NodePosition.AsLastChild);

        // Drag support (completely click-through when locked)
        EnableMoving = false;
        RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        OnMoveComplete = node =>
        {
            _cfg.X = MathF.Round(node.X);
            _cfg.Y = MathF.Round(node.Y);
            _saveConfig();
        };
    }

    protected override void OnUpdate()
    {
        // Driven explicitly by PlayerCastBarModule with exact frame delta & state machine snapshot.
    }

    public void ApplySnapshot(
        in CastRenderSnapshot snap,
        byte jobId,
        bool unlockDragging,
        in VanillaHudRect vanillaAnchor,
        IPluginLog log)
    {
        bool anchoredMode = _cfg.AnchorToVanillaHud && vanillaAnchor.Valid;
        bool allowPluginDrag = unlockDragging && !anchoredMode;

        if (allowPluginDrag != _lastUnlockDragging)
        {
            _lastUnlockDragging = allowPluginDrag;
            EnableMoving = allowPluginDrag;
            if (allowPluginDrag)
                AddNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
            else
                RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        }

        if (!snap.Visible)
        {
            VanillaHudAnchor.SetOverlayVisible(this, false);
            return;
        }

        VanillaHudAnchor.SetOverlayVisible(this, true);
        Alpha = Math.Clamp(snap.Alpha, 0f, 1f);

        EnsureTexturesBound();

        float parentScale = GetParentScreenScale();
        float scale;
        if (anchoredMode)
        {
            float baseScale = _cfg.FollowVanillaHudScale ? (vanillaAnchor.AddonScale / parentScale) : 1f;
            scale = Math.Clamp(baseScale * (_cfg.Scale <= 0.01f ? 1f : _cfg.Scale), 0.40f, 3.00f);
        }
        else
        {
            float baseScale = _cfg.FollowVanillaHudScale
                ? (VanillaHudAnchor.GetGlobalUiScale() / parentScale)
                : 1f;
            scale = Math.Clamp(baseScale * (_cfg.Scale <= 0.01f ? 1f : _cfg.Scale), 0.40f, 3.00f);
        }

        float border = MathF.Round(Math.Clamp(_cfg.BorderThickness, 0f, 4f) * scale);
        float totalW = MathF.Max(80f, MathF.Round(_cfg.Width * scale));
        float totalH = MathF.Max(14f, MathF.Round(_cfg.Height * scale));
        Size = new Vector2(totalW, totalH);

        if (anchoredMode)
        {
            float px = MathF.Round(vanillaAnchor.CenterScreen.X / parentScale - totalW * 0.5f + _cfg.OffsetX * scale);
            float py = MathF.Round(vanillaAnchor.CenterScreen.Y / parentScale - totalH * 0.5f + _cfg.OffsetY * scale);
            Position = new Vector2(px, py);

            if (!_loggedFirstAnchor || vanillaAnchor.IsHudLayoutOpen != _lastLoggedHudLayoutOpen)
            {
                _loggedFirstAnchor = true;
                _lastLoggedHudLayoutOpen = vanillaAnchor.IsHudLayoutOpen;
                log.Information(
                    $"[FElvUI] Anchored to _CastBar: center=({vanillaAnchor.CenterScreen.X:0.#},{vanillaAnchor.CenterScreen.Y:0.#}) " +
                    $"size=({vanillaAnchor.SizeScreen.X:0.#},{vanillaAnchor.SizeScreen.Y:0.#}) addonScale={vanillaAnchor.AddonScale:0.##} " +
                    $"parentScale={parentScale:0.##} effectiveScale={scale:0.##} hudOpen={vanillaAnchor.IsHudLayoutOpen} " +
                    $"selected={vanillaAnchor.IsSelectedInHudLayout} -> pos=({px:0},{py:0}) barSize=({totalW:0},{totalH:0})");
            }
        }
        else if (!allowPluginDrag)
        {
            VanillaHudAnchor.GetViewportSize(out float vpW, out float vpH);
            Position = new Vector2(
                MathF.Round((_cfg.NormX * vpW) / parentScale - totalW * 0.5f),
                MathF.Round((_cfg.NormY * vpH) / parentScale - totalH * 0.5f));
        }

        // Icon layout decision
        bool hasIcon = snap.IconId > 0;
        bool wantIcon = _cfg.IconPosition != CastIconPosition.Hidden && (hasIcon || !_cfg.HideIconWhenMissing);
        float iconGap = MathF.Round(Math.Clamp(_cfg.IconGap, 0f, 24f) * scale);
        float rawIconSize = _cfg.IconSize > 0.5f ? MathF.Round(_cfg.IconSize * scale) : (totalH - border * 2f);
        rawIconSize = MathF.Max(10f, rawIconSize);

        float barOuterX = 0f;
        float barOuterW = totalW;
        float barLeft = border;
        float barTop = border;
        float barW = MathF.Max(40f, totalW - border * 2f);
        float barH = MathF.Max(8f, totalH - border * 2f);

        if (wantIcon)
        {
            bool detached = iconGap > 0f;
            bool iconOnLeft = _cfg.IconPosition == CastIconPosition.Left;

            if (!detached)
            {
                // Flush layout sharing 1px vertical separator border (matches reference image)
                float iconInner = MathF.Max(8f, totalH - border * 2f);
                float iconX = iconOnLeft ? border : (totalW - border - iconInner);
                float iconY = border;

                _outerBorder.Position = Vector2.Zero;
                _outerBorder.Size = new Vector2(totalW, totalH);
                _outerBorder.Color = _cfg.BorderColor;

                _iconBorder.IsVisible = false;
                _iconBackdrop.IsVisible = true;
                _iconBackdrop.Position = new Vector2(iconX, iconY);
                _iconBackdrop.Size = new Vector2(iconInner, iconInner);
                _iconBackdrop.Color = _cfg.BackgroundColor;

                UpdateIconNode(snap.IconId, hasIcon, new Vector2(iconX, iconY), new Vector2(iconInner, iconInner));

                barLeft = iconOnLeft ? (border + iconInner + border) : border;
                barW = MathF.Max(30f, totalW - iconInner - border * 3f);
            }
            else
            {
                // Detached square icon box with its own border
                float iconBoxSize = rawIconSize + border * 2f;
                float iconBoxX = iconOnLeft ? 0f : (totalW - iconBoxSize);
                float iconBoxY = MathF.Round((totalH - iconBoxSize) * 0.5f);

                barOuterX = iconOnLeft ? (iconBoxSize + iconGap) : 0f;
                barOuterW = MathF.Max(40f, totalW - iconBoxSize - iconGap);
                barLeft = barOuterX + border;
                barW = MathF.Max(30f, barOuterW - border * 2f);

                _outerBorder.Position = new Vector2(barOuterX, 0f);
                _outerBorder.Size = new Vector2(barOuterW, totalH);
                _outerBorder.Color = _cfg.BorderColor;

                _iconBorder.IsVisible = border > 0f;
                _iconBorder.Position = new Vector2(iconBoxX, iconBoxY);
                _iconBorder.Size = new Vector2(iconBoxSize, iconBoxSize);
                _iconBorder.Color = _cfg.BorderColor;

                _iconBackdrop.IsVisible = true;
                _iconBackdrop.Position = new Vector2(iconBoxX + border, iconBoxY + border);
                _iconBackdrop.Size = new Vector2(rawIconSize, rawIconSize);
                _iconBackdrop.Color = _cfg.BackgroundColor;

                UpdateIconNode(snap.IconId, hasIcon, new Vector2(iconBoxX + border, iconBoxY + border), new Vector2(rawIconSize, rawIconSize));
            }
        }
        else
        {
            _outerBorder.Position = Vector2.Zero;
            _outerBorder.Size = new Vector2(totalW, totalH);
            _outerBorder.Color = _cfg.BorderColor;

            _iconBorder.IsVisible = false;
            _iconBackdrop.IsVisible = false;
            _iconNode.IsVisible = false;
        }

        // Bar backdrop
        _barBackdrop.Position = new Vector2(barLeft, barTop);
        _barBackdrop.Size = new Vector2(barW, barH);
        _barBackdrop.Color = _cfg.BackgroundColor;

        // Fill bar color by state
        Vector4 fillColor = ResolveFillColor(snap, jobId);
        float fillPct = Math.Clamp(snap.Progress, 0f, 1f);
        float fillW = MathF.Round(barW * fillPct);

        _fillBar.Position = new Vector2(barLeft, barTop);
        _fillBar.Size = new Vector2(fillW, barH);
        _fillBar.Color = fillColor;
        _fillBar.IsVisible = fillW >= 1f;

        // Latency Safe Zone (normal cast -> right edge; channeling -> left edge)
        bool isChanneling = snap.State == CastVisualState.Channeling;
        bool isActiveCast = snap.State == CastVisualState.Casting || isChanneling;
        float latMs = snap.LatencyMs;
        bool showLatZone = _cfg.ShowLatencyZone && isActiveCast && latMs > 1f && snap.Total > 0.05f;
        if (showLatZone)
        {
            float latRatio = Math.Clamp((latMs * 0.001f) / snap.Total, 0f, Math.Clamp(_cfg.MaxLatencyZoneRatio, 0.05f, 0.80f));
            float latW = MathF.Max(2f, MathF.Round(barW * latRatio));
            float latX = isChanneling ? barLeft : (barLeft + barW - latW);

            _latencyZone.IsVisible = true;
            _latencyZone.Position = new Vector2(latX, barTop);
            _latencyZone.Size = new Vector2(latW, barH);
            _latencyZone.Color = _cfg.LatencyZoneColor;
        }
        else
        {
            _latencyZone.IsVisible = false;
        }

        // Slidecast marker (normal cast only)
        bool showSlide = _cfg.ShowSlidecastMarker &&
                         snap.State == CastVisualState.Casting &&
                         snap.Total > (_cfg.SlidecastWindowMs * 0.001f) + 0.05f;
        if (showSlide)
        {
            float slideSec = _cfg.SlidecastWindowMs * 0.001f;
            float ratio = Math.Clamp(1f - slideSec / snap.Total, 0.02f, 0.98f);
            float tickW = MathF.Max(1f, MathF.Round(_cfg.SlidecastTickWidth * scale));
            float tickX = MathF.Round(barLeft + barW * ratio - tickW * 0.5f);

            _slidecastTick.IsVisible = true;
            _slidecastTick.Position = new Vector2(tickX, barTop);
            _slidecastTick.Size = new Vector2(tickW, barH);
            _slidecastTick.Color = _cfg.SlidecastTickColor;
        }
        else
        {
            _slidecastTick.IsVisible = false;
        }

        // Leading-edge soft Spark glow
        bool showSpark = _cfg.ShowSpark &&
                         isActiveCast &&
                         fillPct > 0.01f &&
                         fillPct < 0.996f;
        if (showSpark)
        {
            float sparkW = MathF.Max(4f, MathF.Round(_cfg.SparkWidth * scale));
            float sparkH = barH;
            float sparkX = MathF.Round(barLeft + fillW - sparkW * 0.5f);

            _sparkNode.IsVisible = true;
            _sparkNode.Position = new Vector2(sparkX, barTop);
            _sparkNode.Size = new Vector2(sparkW, sparkH);
            _sparkNode.Color = _cfg.SparkColor;
        }
        else
        {
            _sparkNode.IsVisible = false;
        }

        // Typography updates (dirty-checked for zero overhead)
        float padX = MathF.Round(6f * scale);

        uint timeFs = (uint)Math.Clamp(MathF.Round(_cfg.CastTimeFontSize * scale), 6f, 64f);
        uint nameFs = (uint)Math.Clamp(MathF.Round(_cfg.SpellNameFontSize * scale), 6f, 64f);
        FontType nameFt = PlayerCastBarConfig.ToFontType(_cfg.SpellNameFont);
        FontType timeFt = PlayerCastBarConfig.ToFontType(_cfg.CastTimeFont);

        bool showTime = _cfg.ShowCastTime && snap.State != CastVisualState.Interrupted;
        string timeStr = showTime ? FormatCastTime(snap, _cfg.TimeFormat, Math.Clamp(_cfg.TimeDecimals, 0, 2)) : string.Empty;
        float timeBoxW = showTime ? UiTextLayoutHelper.EstimateTextWidth(timeStr, timeFs, 8f * scale, 28f * scale, barW * 0.48f) : 0f;
        float nameBoxW = MathF.Max(24f, barW - padX * 2f - (showTime ? timeBoxW + 4f : 0f));

        // Spell name
        if (_cfg.ShowSpellName)
        {
            if (nameFt != _lastNameFontType) { _lastNameFontType = nameFt; _spellNameText.FontType = nameFt; }
            if (nameFs != _lastNameFontSize) { _lastNameFontSize = nameFs; _spellNameText.FontSize = nameFs; }
            _spellNameText.TextColor = _cfg.SpellNameColor;
            _spellNameText.TextOutlineColor = _cfg.SpellNameOutlineColor;

            float nameBoxH = MathF.Max(barH, nameFs + 4f);
            float nameY = MathF.Round(barTop + (barH - nameBoxH) * 0.5f + _cfg.SpellNameOffsetY * scale);
            _spellNameText.IsVisible = true;
            _spellNameText.Position = new Vector2(MathF.Round(barLeft + padX + _cfg.SpellNameOffsetX * scale), nameY);
            _spellNameText.Size = new Vector2(nameBoxW, nameBoxH);

            if (!string.Equals(_lastNameString, snap.SpellName, StringComparison.Ordinal))
            {
                _lastNameString = snap.SpellName;
                _spellNameText.String = snap.SpellName;
            }
        }
        else
        {
            _spellNameText.IsVisible = false;
        }

        // Cast time
        if (showTime)
        {
            if (timeFt != _lastTimeFontType) { _lastTimeFontType = timeFt; _castTimeText.FontType = timeFt; }
            if (timeFs != _lastTimeFontSize) { _lastTimeFontSize = timeFs; _castTimeText.FontSize = timeFs; }
            _castTimeText.TextColor = _cfg.CastTimeColor;
            _castTimeText.TextOutlineColor = _cfg.CastTimeOutlineColor;

            float timeBoxH = MathF.Max(barH, timeFs + 4f);
            float timeY = MathF.Round(barTop + (barH - timeBoxH) * 0.5f + _cfg.CastTimeOffsetY * scale);
            _castTimeText.IsVisible = true;
            _castTimeText.Position = new Vector2(MathF.Round(barLeft + barW - timeBoxW - padX + _cfg.CastTimeOffsetX * scale), timeY);
            _castTimeText.Size = new Vector2(timeBoxW, timeBoxH);

            if (!string.Equals(_lastTimeString, timeStr, StringComparison.Ordinal))
            {
                _lastTimeString = timeStr;
                _castTimeText.String = timeStr;
            }
        }
        else
        {
            _castTimeText.IsVisible = false;
        }

        // Latency label above top border (right for normal casts, left for channels)
        bool showLatText = _cfg.ShowLatencyText && isActiveCast && latMs > 1f;
        if (showLatText)
        {
            uint latFs = (uint)Math.Clamp(MathF.Round(_cfg.LatencyFontSize * scale), 6f, 48f);
            if (latFs != _lastLatFontSize) { _lastLatFontSize = latFs; _latencyLabelText.FontSize = latFs; }
            _latencyLabelText.TextColor = _cfg.LatencyTextColor;
            _latencyLabelText.AlignmentType = isChanneling ? AlignmentType.Left : AlignmentType.Right;

            float latBoxW = MathF.Round(72f * scale);
            float latBoxH = latFs + 4f;
            float latLabelX = isChanneling
                ? MathF.Round(barLeft + 1f)
                : MathF.Round(barLeft + barW - latBoxW - 1f);
            float latLabelY = MathF.Round(-latBoxH);

            _latencyLabelText.IsVisible = true;
            _latencyLabelText.Position = new Vector2(latLabelX, latLabelY);
            _latencyLabelText.Size = new Vector2(latBoxW, latBoxH);

            string latStr = $"{(int)MathF.Round(latMs)}ms";
            if (!string.Equals(_lastLatString, latStr, StringComparison.Ordinal))
            {
                _lastLatString = latStr;
                _latencyLabelText.String = latStr;
            }
        }
        else
        {
            _latencyLabelText.IsVisible = false;
        }
    }

    private void EnsureTexturesBound()
    {
        Texture* desiredFill = _textures.GetBarTexture(_cfg.BarTexture);
        if (desiredFill != null && desiredFill != _boundFillTexture)
        {
            _fillBar.SetTexture(desiredFill);
            _fillBar.FitTexture = true;
            _fillBar.WrapMode = WrapMode.Stretch;
            _boundFillTexture = desiredFill;
        }

        Texture* desiredSpark = _textures.SparkTexture;
        if (desiredSpark != null && desiredSpark != _boundSparkTexture)
        {
            _sparkNode.SetTexture(desiredSpark);
            _sparkNode.FitTexture = true;
            _sparkNode.WrapMode = WrapMode.Stretch;
            _boundSparkTexture = desiredSpark;
        }
    }

    private void UpdateIconNode(uint iconId, bool hasIcon, Vector2 pos, Vector2 size)
    {
        if (!hasIcon)
        {
            _iconNode.IsVisible = false;
            return;
        }

        _iconNode.Position = pos;
        _iconNode.Size = size;
        _iconNode.IsVisible = true;

        if (_loadedIconId != iconId)
        {
            _loadedIconId = iconId;
            _croppedIconId = 0;
            _iconNode.LoadIcon(iconId);
        }

        float crop = Math.Clamp(_cfg.IconCrop, 0f, 0.20f);
        if (_croppedIconId != iconId || MathF.Abs(crop - _lastIconCrop) > 0.001f)
        {
            var actual = _iconNode.ActualTextureSize;
            if (actual.X >= 8f && actual.Y >= 8f)
            {
                float u = MathF.Round(actual.X * crop);
                float v = MathF.Round(actual.Y * crop);
                float w = MathF.Max(1f, MathF.Round(actual.X * (1f - crop * 2f)));
                float h = MathF.Max(1f, MathF.Round(actual.Y * (1f - crop * 2f)));
                _iconNode.TextureCoordinates = new Vector2(u, v);
                _iconNode.TextureSize = new Vector2(w, h);
                _croppedIconId = iconId;
                _lastIconCrop = crop;
            }
        }
    }

    private Vector4 ResolveFillColor(in CastRenderSnapshot snap, byte jobId) => snap.State switch
    {
        CastVisualState.Interrupted => _cfg.InterruptedColor,
        CastVisualState.Completed   => _cfg.CompletedColor,
        CastVisualState.Channeling  => _cfg.ChannelCastColor,
        CastVisualState.Casting when _cfg.RecolorInSlidecastWindow && snap.InSlidecastWindow => _cfg.SlidecastReadyColor,
        CastVisualState.Casting when _cfg.UseJobColor => JobPalette.GetJobColor(jobId),
        _ => _cfg.NormalCastColor,
    };

    private static string FormatCastTime(in CastRenderSnapshot snap, CastTimeFormat format, int decimals)
    {
        string fmt = decimals switch
        {
            0 => "0",
            2 => "0.00",
            _ => "0.0",
        };
        var ci = CultureInfo.InvariantCulture;

        // For channeling, snap.Elapsed holds remaining seconds directly
        float elapsed = snap.State == CastVisualState.Channeling
            ? snap.Elapsed
            : Math.Clamp(snap.Elapsed, 0f, snap.Total);
        float remaining = snap.State == CastVisualState.Channeling
            ? snap.Elapsed
            : MathF.Max(0f, snap.Total - snap.Elapsed);

        return format switch
        {
            CastTimeFormat.Remaining           => remaining.ToString(fmt, ci),
            CastTimeFormat.RemainingSlashTotal => $"{remaining.ToString(fmt, ci)} / {snap.Total.ToString(fmt, ci)}",
            CastTimeFormat.Elapsed             => elapsed.ToString(fmt, ci),
            CastTimeFormat.Percent             => $"{(int)MathF.Round(snap.Progress * 100f)}%",
            _                                  => $"{elapsed.ToString(fmt, ci)} / {snap.Total.ToString(fmt, ci)}",
        };
    }

    private float GetParentScreenScale()
    {
        float s = 1f;
        AtkResNode* rn = this;
        if (rn == null) return 1f;
        var p = rn->ParentNode;
        int guard = 0;
        while (p != null && guard++ < 16)
        {
            if (p->ScaleX > 0.01f)
                s *= p->ScaleX;
            p = p->ParentNode;
        }
        return s > 0.01f ? s : 1f;
    }

    public static OverlayLayer ToOverlayLayer(CastOverlayLayerOption option) => option switch
    {
        CastOverlayLayerOption.AboveUserInterface => OverlayLayer.AboveUserInterface,
        _ => OverlayLayer.BehindUserInterface,
    };
}
