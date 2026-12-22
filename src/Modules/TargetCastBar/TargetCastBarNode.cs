using System;
using System.Globalization;
using System.Numerics;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Nodes;
using KamiToolKit.Overlay.UiOverlay;
using KamiToolKit.Premade.Node;
using KamiToolKit.Premade.Node.Simple;

namespace FElvUI.Modules.TargetCastBar;

/// <summary>
/// Native FFXIV UI layer ElvUI-style Target Castbar node built with KamiToolKit.
/// Anchors to _TargetInfoCastBar (or merged _TargetInfo Node ID 10), supports pulsing interrupt alerts,
/// cast-target labels, dynamic anti-truncation text layout, and full 6-font selection.
/// </summary>
internal sealed unsafe class TargetCastBarNode : OverlayNode
{
    private readonly TargetCastBarConfig _cfg;
    private readonly UiTextureLibrary _textures;
    private readonly Action _saveConfig;

    private OverlayLayer _overlayLayer;
    public override OverlayLayer OverlayLayer => _overlayLayer;
    public override bool HideWithNativeUi => true;

    public void SetOverlayLayer(OverlayLayer layer) => _overlayLayer = layer;

    private readonly BackgroundImageNode _interruptGlowBorder;
    private readonly BackgroundImageNode _outerBorder;
    private readonly BackgroundImageNode _iconBorder;
    private readonly BackgroundImageNode _iconBackdrop;
    private readonly SimpleImageNode     _iconNode;
    private readonly BackgroundImageNode _barBackdrop;
    private readonly TextureImageNode    _fillBar;
    private readonly TextureImageNode    _sparkNode;
    private readonly TextNode            _spellNameText;
    private readonly TextNode            _castTimeText;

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

    public TargetCastBarNode(
        TargetCastBarConfig cfg,
        UiTextureLibrary textures,
        Action saveConfig)
    {
        _cfg = cfg;
        _textures = textures;
        _saveConfig = saveConfig;
        _overlayLayer = PlayerCastBarNode.ToOverlayLayer(cfg.OverlayLayer);

        Position = new Vector2(MathF.Round(cfg.X), MathF.Round(cfg.Y));
        Size = new Vector2(MathF.Round(cfg.Width), MathF.Round(cfg.Height));
        VanillaHudAnchor.SetOverlayVisible(this, false);

        _interruptGlowBorder = new BackgroundImageNode { Color = cfg.InterruptibleCastColor, IsVisible = false };
        _interruptGlowBorder.AttachNode(this, NodePosition.AsLastChild);

        _outerBorder = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = true };
        _outerBorder.AttachNode(this, NodePosition.AsLastChild);

        _iconBorder = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
        _iconBorder.AttachNode(this, NodePosition.AsLastChild);

        _iconBackdrop = new BackgroundImageNode { Color = cfg.BackgroundColor, IsVisible = false };
        _iconBackdrop.AttachNode(this, NodePosition.AsLastChild);

        _iconNode = new SimpleImageNode
        {
            FitTexture = true,
            WrapMode = WrapMode.Stretch,
            Color = Vector4.One,
            IsVisible = false,
        };
        _iconNode.AttachNode(this, NodePosition.AsLastChild);

        _barBackdrop = new BackgroundImageNode { Color = cfg.BackgroundColor, IsVisible = true };
        _barBackdrop.AttachNode(this, NodePosition.AsLastChild);

        _fillBar = new TextureImageNode
        {
            FitTexture = true,
            WrapMode = WrapMode.Stretch,
            IsVisible = false,
        };
        _fillBar.AttachNode(this, NodePosition.AsLastChild);

        _sparkNode = new TextureImageNode
        {
            FitTexture = true,
            WrapMode = WrapMode.Stretch,
            Color = cfg.SparkColor,
            IsVisible = false,
        };
        _sparkNode.AttachNode(this, NodePosition.AsLastChild);

        _lastNameFontType = TargetCastBarConfig.ToFontType(cfg.SpellNameFont);
        _lastNameFontSize = (uint)Math.Clamp(cfg.SpellNameFontSize, 6, 64);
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

        _lastTimeFontType = TargetCastBarConfig.ToFontType(cfg.CastTimeFont);
        _lastTimeFontSize = (uint)Math.Clamp(cfg.CastTimeFontSize, 6, 64);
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

        EnableMoving = false;
        RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        OnMoveComplete = node =>
        {
            if (_cfg.AnchorToVanillaHud) return;
            _cfg.X = MathF.Round(node.X);
            _cfg.Y = MathF.Round(node.Y);
            _saveConfig();
        };
    }

    protected override void OnUpdate()
    {
        // Driven explicitly by TargetCastBarModule
    }

    public void ApplySnapshot(
        in TargetCastRenderSnapshot snap,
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
                    $"[FElvUI] TargetCastBar anchored: center=({vanillaAnchor.CenterScreen.X:0.#},{vanillaAnchor.CenterScreen.Y:0.#}) " +
                    $"size=({vanillaAnchor.SizeScreen.X:0.#},{vanillaAnchor.SizeScreen.Y:0.#}) addonScale={vanillaAnchor.AddonScale:0.##} " +
                    $"parentScale={parentScale:0.##} effectiveScale={scale:0.##} hudOpen={vanillaAnchor.IsHudLayoutOpen} -> pos=({px:0},{py:0}) barSize=({totalW:0},{totalH:0})");
            }
        }
        else if (!allowPluginDrag)
        {
            VanillaHudAnchor.GetViewportSize(out float vpW, out float vpH);
            Position = new Vector2(
                MathF.Round((_cfg.NormX * vpW) / parentScale - totalW * 0.5f),
                MathF.Round((_cfg.NormY * vpH) / parentScale - totalH * 0.5f));
        }

        // Pulsing halo border on interruptible casts
        bool pulseAlert = snap.State == CastVisualState.Casting && snap.Interruptible && _cfg.InterruptiblePulseAlert;
        Vector4 activeBorderColor = _cfg.BorderColor;
        if (pulseAlert)
        {
            Vector4 glow = Vector4.Lerp(_cfg.InterruptibleCastColor, Vector4.One, snap.PulsePhase * 0.45f);
            float glowPad = MathF.Max(2f, MathF.Round(2f * scale));
            _interruptGlowBorder.IsVisible = true;
            _interruptGlowBorder.Position = new Vector2(-glowPad, -glowPad);
            _interruptGlowBorder.Size = new Vector2(totalW + glowPad * 2f, totalH + glowPad * 2f);
            _interruptGlowBorder.Color = new Vector4(glow.X, glow.Y, glow.Z, 0.55f + 0.30f * snap.PulsePhase);
            activeBorderColor = glow;
        }
        else
        {
            _interruptGlowBorder.IsVisible = false;
        }

        // Icon layout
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
                float innerIconSize = barH;
                barOuterX = 0f;
                barOuterW = totalW;
                barW = MathF.Max(40f, totalW - innerIconSize - border * 3f);

                _iconBorder.IsVisible = false;
                float iconX = iconOnLeft ? border : (totalW - border - innerIconSize);
                float iconY = border;

                _iconBackdrop.IsVisible = true;
                _iconBackdrop.Position = new Vector2(iconX, iconY);
                _iconBackdrop.Size = new Vector2(innerIconSize, innerIconSize);
                _iconBackdrop.Color = _cfg.BackgroundColor;

                UpdateIconTexture(snap.IconId, hasIcon, new Vector2(iconX, iconY), new Vector2(innerIconSize, innerIconSize));
                barLeft = iconOnLeft ? (border * 2f + innerIconSize) : border;
            }
            else
            {
                float iconBoxSize = rawIconSize + border * 2f;
                float iconBoxX = iconOnLeft ? 0f : (totalW - iconBoxSize);
                float iconBoxY = MathF.Round((totalH - iconBoxSize) * 0.5f);

                _iconBorder.IsVisible = true;
                _iconBorder.Position = new Vector2(iconBoxX, iconBoxY);
                _iconBorder.Size = new Vector2(iconBoxSize, iconBoxSize);
                _iconBorder.Color = activeBorderColor;

                _iconBackdrop.IsVisible = true;
                _iconBackdrop.Position = new Vector2(iconBoxX + border, iconBoxY + border);
                _iconBackdrop.Size = new Vector2(rawIconSize, rawIconSize);
                _iconBackdrop.Color = _cfg.BackgroundColor;

                UpdateIconTexture(snap.IconId, hasIcon, new Vector2(iconBoxX + border, iconBoxY + border), new Vector2(rawIconSize, rawIconSize));

                barOuterX = iconOnLeft ? (iconBoxSize + iconGap) : 0f;
                barOuterW = MathF.Max(50f, totalW - iconBoxSize - iconGap);
                barLeft = barOuterX + border;
                barW = MathF.Max(40f, barOuterW - border * 2f);
            }
        }
        else
        {
            _iconBorder.IsVisible = false;
            _iconBackdrop.IsVisible = false;
            _iconNode.IsVisible = false;
        }

        _outerBorder.Position = new Vector2(barOuterX, 0f);
        _outerBorder.Size = new Vector2(barOuterW, totalH);
        _outerBorder.Color = activeBorderColor;

        _barBackdrop.Position = new Vector2(barLeft, barTop);
        _barBackdrop.Size = new Vector2(barW, barH);
        _barBackdrop.Color = _cfg.BackgroundColor;

        float fillPct = Math.Clamp(snap.Progress, 0f, 1f);
        float fillW = MathF.Round(barW * fillPct);
        Vector4 fillColor = ResolveFillColor(snap);

        _fillBar.IsVisible = fillW >= 1f;
        _fillBar.Position = new Vector2(barLeft, barTop);
        _fillBar.Size = new Vector2(fillW, barH);
        _fillBar.Color = fillColor;

        bool isActiveCast = snap.State == CastVisualState.Casting;
        bool showSpark = _cfg.ShowSpark && isActiveCast && fillPct > 0.01f && fillPct < 0.996f;
        if (showSpark)
        {
            float sparkW = MathF.Max(4f, MathF.Round(_cfg.SparkWidth * scale));
            _sparkNode.IsVisible = true;
            _sparkNode.Position = new Vector2(MathF.Round(barLeft + fillW - sparkW * 0.5f), barTop);
            _sparkNode.Size = new Vector2(sparkW, barH);
            _sparkNode.Color = _cfg.SparkColor;
        }
        else
        {
            _sparkNode.IsVisible = false;
        }

        // Dynamic anti-truncation typography layout
        float padX = MathF.Round(6f * scale);
        uint timeFs = (uint)Math.Clamp(MathF.Round(_cfg.CastTimeFontSize * scale), 6f, 64f);
        uint nameFs = (uint)Math.Clamp(MathF.Round(_cfg.SpellNameFontSize * scale), 6f, 64f);
        FontType nameFt = TargetCastBarConfig.ToFontType(_cfg.SpellNameFont);
        FontType timeFt = TargetCastBarConfig.ToFontType(_cfg.CastTimeFont);

        bool showTime = _cfg.ShowCastTime && snap.State != CastVisualState.Interrupted;
        string timeStr = showTime ? FormatCastTime(snap, _cfg.TimeFormat, Math.Clamp(_cfg.TimeDecimals, 0, 2)) : string.Empty;
        float timeBoxW = showTime
            ? UiTextLayoutHelper.EstimateTextWidth(timeStr, timeFs, 8f * scale, 28f * scale, barW * 0.48f)
            : 0f;
        float nameBoxW = MathF.Max(24f, barW - padX * 2f - (showTime ? timeBoxW + 4f : 0f));

        if (_cfg.ShowSpellName)
        {
            if (nameFt != _lastNameFontType) { _lastNameFontType = nameFt; _spellNameText.FontType = nameFt; }
            if (nameFs != _lastNameFontSize) { _lastNameFontSize = nameFs; _spellNameText.FontSize = nameFs; }
            _spellNameText.TextColor = _cfg.SpellNameColor;
            _spellNameText.TextOutlineColor = _cfg.SpellNameOutlineColor;

            string display = snap.SpellName;
            if (snap.State == CastVisualState.Casting)
            {
                if (snap.Interruptible && _cfg.ShowInterruptibleTag)
                    display = $"[可打断] {display}";
                if (_cfg.ShowCastTarget && !string.IsNullOrEmpty(snap.CastTargetName))
                    display = $"{display} → {snap.CastTargetName}";
            }

            float nameBoxH = MathF.Max(barH, nameFs + 4f);
            float nameY = MathF.Round(barTop + (barH - nameBoxH) * 0.5f + _cfg.SpellNameOffsetY * scale);
            _spellNameText.IsVisible = true;
            _spellNameText.Position = new Vector2(MathF.Round(barLeft + padX + _cfg.SpellNameOffsetX * scale), nameY);
            _spellNameText.Size = new Vector2(nameBoxW, nameBoxH);

            if (!string.Equals(_lastNameString, display, StringComparison.Ordinal))
            {
                _lastNameString = display;
                _spellNameText.String = display;
            }
        }
        else
        {
            _spellNameText.IsVisible = false;
        }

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
    }

    private float GetParentScreenScale()
    {
        AtkResNode* parent = ((AtkResNode*)this)->ParentNode;
        float s = parent != null ? parent->ScaleX : 1f;
        return s > 0.01f ? s : 1f;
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

    private void UpdateIconTexture(uint iconId, bool hasIcon, Vector2 pos, Vector2 size)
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

    private Vector4 ResolveFillColor(in TargetCastRenderSnapshot snap) => snap.State switch
    {
        CastVisualState.Interrupted => _cfg.InterruptedColor,
        CastVisualState.Completed   => _cfg.CompletedColor,
        CastVisualState.Casting when snap.Interruptible => Vector4.Lerp(_cfg.InterruptibleCastColor, Vector4.One, snap.PulsePhase * 0.22f),
        CastVisualState.Casting when snap.IsFriendly    => _cfg.FriendlyCastColor,
        _ => _cfg.EnemyCastColor,
    };

    private static string FormatCastTime(in TargetCastRenderSnapshot snap, CastTimeFormat format, int decimals)
    {
        string fmt = decimals switch { 0 => "0", 2 => "0.00", _ => "0.0" };
        var ci = CultureInfo.InvariantCulture;
        float elapsed = Math.Clamp(snap.Elapsed, 0f, snap.Total);
        float remaining = MathF.Max(0f, snap.Total - snap.Elapsed);

        return format switch
        {
            CastTimeFormat.Remaining           => remaining.ToString(fmt, ci),
            CastTimeFormat.RemainingSlashTotal => $"{remaining.ToString(fmt, ci)} / {snap.Total.ToString(fmt, ci)}",
            CastTimeFormat.Elapsed             => elapsed.ToString(fmt, ci),
            CastTimeFormat.Percent             => $"{(int)MathF.Round(snap.Progress * 100f)}%",
            _                                  => $"{elapsed.ToString(fmt, ci)} / {snap.Total.ToString(fmt, ci)}",
        };
    }
}
