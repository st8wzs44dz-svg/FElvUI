using System;
using System.Globalization;
using System.Numerics;
using FElvUI.Core;
using FElvUI.Modules.PartyList;
using FElvUI.Modules.UnitFrames;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node;
using KamiToolKit.Premade.Node.Simple;
using KtkResNode = KamiToolKit.Nodes.ResNode;

namespace FElvUI.Modules.NamePlates;

/// <summary>
/// Single Plater/ElvUI-style overhead nameplate card rendered natively on KTK_Overlay_Back (DepthLayer 1).
/// Strictly collision-free so all clicks pass through to the native NamePlateObject collision node.
/// </summary>
internal sealed unsafe class NamePlateCardNode : KtkResNode
{
    private sealed class StatusSlot
    {
        public required TextureImageNode Glow;
        public required BackgroundImageNode Border;
        public required SimpleImageNode Icon;
        public required TextNode TimerText;

        public Texture* BoundGlowTex;
        public uint LoadedIconId;
        public uint CroppedIconId;
        public PartyStatusIconStyle LastStyle;
        public uint LastFs;
        public string LastTimer = string.Empty;
    }

    private readonly NamePlateConfig _cfg;
    private readonly UiTextureLibrary _textures;

    private readonly BackgroundImageNode _targetGlowBorder;
    private readonly BackgroundImageNode _outerBorder;
    private readonly BackgroundImageNode _hpBg;
    private readonly BackgroundImageNode _damageTrail;
    private readonly TextureImageNode    _hpFill;
    private readonly BackgroundImageNode _shieldFill;
    private readonly BackgroundImageNode _executeTick;
    private readonly BackgroundImageNode _leftTargetOuter;
    private readonly BackgroundImageNode _leftTargetInner;
    private readonly BackgroundImageNode _rightTargetOuter;
    private readonly BackgroundImageNode _rightTargetInner;
    private readonly SimpleImageNode     _nameIcon;
    private readonly TextNode            _nameText;
    private readonly TextNode            _hpText;

    private readonly BackgroundImageNode _castBorder;
    private readonly BackgroundImageNode _castBg;
    private readonly TextureImageNode    _castFill;
    private readonly BackgroundImageNode _castIconBorder;
    private readonly SimpleImageNode     _castIcon;
    private readonly TextNode            _castNameText;
    private readonly TextNode            _castTimeText;

    private readonly StatusSlot[] _statusSlots = new StatusSlot[NamePlateEntrySnapshot.MaxStatuses];

    private Texture* _boundHpTex;
    private Texture* _boundCastTex;
    private uint _loadedCastIconId;
    private uint _loadedNameIconId;
    private uint _croppedNameIconId;

    private uint _lastNameFs;
    private FontType _lastNameFt;
    private bool _lastNameEllipsis = true;
    private string _lastNameStr = string.Empty;

    private uint _lastHpFs;
    private FontType _lastHpFt;
    private string _lastHpStr = string.Empty;

    private uint _lastCastFs;
    private string _lastCastNameStr = string.Empty;
    private string _lastCastTimeStr = string.Empty;

    public NamePlateCardNode(NamePlateConfig cfg, UiTextureLibrary textures)
    {
        _cfg = cfg;
        _textures = textures;
        IsVisible = false;

        _targetGlowBorder = MakeBg(new Vector4(0.32f, 0.72f, 1.0f, 0.75f), visible: false);
        _outerBorder = MakeBg(cfg.BorderColor);
        _hpBg = MakeBg(cfg.BackgroundColor);
        _damageTrail = MakeBg(cfg.DamageTrailColor, visible: false);

        _hpFill = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, IsVisible = false };
        AttachClickThrough(_hpFill);

        _shieldFill = new BackgroundImageNode { Color = cfg.FriendlyShieldColor, IsVisible = false };
        AttachClickThrough(_shieldFill);

        _executeTick = MakeBg(cfg.ExecuteMarkerColor, visible: false);

        _leftTargetOuter = MakeBg(cfg.BorderColor, visible: false);
        _leftTargetInner = MakeBg(cfg.TargetBorderColor, visible: false);
        _rightTargetOuter = MakeBg(cfg.BorderColor, visible: false);
        _rightTargetInner = MakeBg(cfg.TargetBorderColor, visible: false);

        _nameIcon = new SimpleImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false };
        AttachClickThrough(_nameIcon);

        _lastNameFt = NamePlateConfig.ToFontType(cfg.NameFont);
        _lastNameFs = (uint)Math.Clamp(cfg.NameFontSize, 8, 24);
        _nameText = MakeText(_lastNameFt, _lastNameFs, AlignmentType.Center, cfg.NameColor, cfg.TextOutlineColor, visible: true, ellipsis: true);

        _lastHpFt = NamePlateConfig.ToFontType(cfg.HpFont);
        _lastHpFs = (uint)Math.Clamp(cfg.HpFontSize, 7, 22);
        _hpText = MakeText(_lastHpFt, _lastHpFs, AlignmentType.Right, cfg.HpColor, cfg.TextOutlineColor, visible: true);

        // Overhead per-mob castbar
        _castBorder = MakeBg(cfg.BorderColor, visible: false);
        _castBg = MakeBg(cfg.BackgroundColor, visible: false);
        _castFill = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, IsVisible = false };
        AttachClickThrough(_castFill);

        _castIconBorder = MakeBg(cfg.BorderColor, visible: false);
        _castIcon = new SimpleImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false };
        AttachClickThrough(_castIcon);

        _lastCastFs = (uint)Math.Clamp(cfg.CastFontSize, 7, 18);
        _castNameText = MakeText(FontType.Axis, _lastCastFs, AlignmentType.Left, Vector4.One, cfg.TextOutlineColor, visible: false, ellipsis: true);
        _castTimeText = MakeText(FontType.MiedingerMed, _lastCastFs, AlignmentType.Right, Vector4.One, cfg.TextOutlineColor, visible: false);

        // Status icon slots (up to 4)
        for (int i = 0; i < NamePlateEntrySnapshot.MaxStatuses; i++)
        {
            var glow = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false };
            AttachClickThrough(glow);
            var border = MakeBg(cfg.BorderColor, visible: false);
            var icon = new SimpleImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false };
            AttachClickThrough(icon);
            var timer = MakeText(FontType.MiedingerMed, 9, AlignmentType.Center, Vector4.One, new Vector4(0f, 0f, 0f, 0.98f), visible: false);

            _statusSlots[i] = new StatusSlot
            {
                Glow = glow,
                Border = border,
                Icon = icon,
                TimerText = timer,
            };
        }

        RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
    }

    public void UpdateCard(
        NamePlateEntrySnapshot e,
        float localCenterX,
        float localBarCenterY,
        float parentScale,
        float pulsePhase)
    {
        IsVisible = true;
        EnsureTexturesBound();

        if (e.IsFriendlyParty)
        {
            UpdateFriendlyCard(e, localCenterX, localBarCenterY, parentScale, pulsePhase);
            return;
        }

        _shieldFill.IsVisible = false;

        float nativeMult = _cfg.FollowVanillaScale ? Math.Clamp(e.NativeScale, 0.70f, 2.20f) : 1f;
        float baseScale = (Math.Clamp(_cfg.Scale <= 0.01f ? 1f : _cfg.Scale, 0.50f, 2.50f) * nativeMult) / MathF.Max(0.01f, parentScale);
        float mult = 1f;
        if (e.IsBoss) mult *= Math.Clamp(_cfg.BossScaleMultiplier, 0.8f, 1.6f);
        if (e.IsTarget) mult *= Math.Clamp(_cfg.TargetScaleMultiplier, 0.8f, 1.6f);
        float scale = Math.Clamp(baseScale * mult, 0.45f, 3.0f);

        bool showCast = e.IsHostile && _cfg.ShowCastBar && e.IsCasting;
        float alpha = (e.IsTarget || e.IsFocus || (showCast && e.CastInterruptible))
            ? 1f
            : Math.Clamp(_cfg.NonTargetAlpha, 0.25f, 1f);
        Alpha = alpha;

        float border = MathF.Round(Math.Clamp(_cfg.BorderThickness, 0f, 3f) * scale);
        float barW = MathF.Max(60f, MathF.Round(_cfg.Width * scale));
        float barH = MathF.Max(6f, MathF.Round((e.IsFriendlyParty ? MathF.Max(6f, _cfg.Height * 0.65f) : _cfg.Height) * scale));

        Position = new Vector2(MathF.Round(localCenterX - barW * 0.5f), MathF.Round(localBarCenterY - barH * 0.5f));
        Size = new Vector2(barW, barH);

        // Border color priority: Interruptible cast pulse > Tank lost aggro > Focus > Target > Default
        bool isFloating = _cfg.LayoutStyle == NamePlateLayoutStyle.FloatingHeader;
        bool hasAlertGlow = false;
        Vector4 glowColor = _cfg.TargetBorderColor;
        Vector4 borderColor = _cfg.BorderColor;
        if (showCast && e.CastInterruptible && _cfg.InterruptiblePulseAlert)
        {
            hasAlertGlow = true;
            glowColor = Vector4.Lerp(_cfg.InterruptibleCastColor, Vector4.One, pulsePhase * 0.45f);
            if (!isFloating) borderColor = glowColor;
        }
        else if (e.IsTankLostAggro)
        {
            hasAlertGlow = true;
            glowColor = Vector4.Lerp(_cfg.TankLostColor, Vector4.One, pulsePhase * 0.25f);
            if (!isFloating) borderColor = glowColor;
        }
        else if (e.IsFocus && !e.IsTarget)
        {
            hasAlertGlow = true;
            glowColor = _cfg.FocusBorderColor;
            if (!isFloating) borderColor = glowColor;
        }
        else if (e.IsTarget)
        {
            hasAlertGlow = true;
            glowColor = _cfg.TargetBorderColor;
            if (!isFloating) borderColor = glowColor;
        }

        // FloatingHeader keeps a razor-sharp black border inside a soft glowing outer halo on target/focus/alerts
        if (isFloating && hasAlertGlow)
        {
            float glowPad = MathF.Max(1f, MathF.Round(2f * scale));
            _targetGlowBorder.IsVisible = true;
            _targetGlowBorder.Position = new Vector2(-glowPad, -glowPad);
            _targetGlowBorder.Size = new Vector2(barW + glowPad * 2f, barH + glowPad * 2f);
            _targetGlowBorder.Color = new Vector4(glowColor.X, glowColor.Y, glowColor.Z, Math.Clamp(glowColor.W * 0.72f, 0.35f, 0.90f));
        }
        else
        {
            _targetGlowBorder.IsVisible = false;
        }

        _outerBorder.IsVisible = true;
        _outerBorder.Position = Vector2.Zero;
        _outerBorder.Size = new Vector2(barW, barH);
        _outerBorder.Color = borderColor;

        float innerX = border;
        float innerY = border;
        float innerW = MathF.Max(20f, barW - border * 2f);
        float innerH = MathF.Max(4f, barH - border * 2f);

        _hpBg.IsVisible = true;
        _hpBg.Position = new Vector2(innerX, innerY);
        _hpBg.Size = new Vector2(innerW, innerH);
        _hpBg.Color = _cfg.BackgroundColor;

        bool showTrail = _cfg.ShowDamageTrail && e.TrailPct > e.HpPct + 0.004f;
        _damageTrail.IsVisible = showTrail;
        if (showTrail)
        {
            _damageTrail.Position = new Vector2(innerX, innerY);
            _damageTrail.Size = new Vector2(MathF.Round(innerW * Math.Clamp(e.TrailPct, 0f, 1f)), innerH);
            _damageTrail.Color = _cfg.DamageTrailColor;
        }

        Vector4 unitColor = ResolveBarColor(e);
        Vector4 fillColor = _cfg.DarkModeHealth ? _cfg.DarkHealthFillColor : unitColor;

        float hpW = MathF.Round(innerW * Math.Clamp(e.HpPct, 0f, 1f));
        _hpFill.IsVisible = hpW >= 1f;
        _hpFill.Position = new Vector2(innerX, innerY);
        _hpFill.Size = new Vector2(hpW, innerH);
        _hpFill.Color = fillColor;

        // Execute threshold marker line
        if (e.IsHostile && _cfg.ShowExecuteMarker && _cfg.ExecuteThresholdPercent is > 0f and < 100f)
        {
            float exRatio = _cfg.ExecuteThresholdPercent * 0.01f;
            float tickW = MathF.Max(1f, MathF.Round(scale));
            _executeTick.IsVisible = true;
            _executeTick.Position = new Vector2(MathF.Round(innerX + innerW * exRatio - tickW * 0.5f), innerY);
            _executeTick.Size = new Vector2(tickW, innerH);
            _executeTick.Color = _cfg.ExecuteMarkerColor;
        }
        else
        {
            _executeTick.IsVisible = false;
        }

        // Current target crisp geometric side brackets (no missing font glyphs)
        if (e.IsTarget && _cfg.ShowTargetArrows)
        {
            float pad = MathF.Max(1f, MathF.Round(scale));
            float innerWBracket = MathF.Max(2f, MathF.Round(3f * scale));
            float outerWBracket = innerWBracket + pad * 2f;
            float outerHBracket = barH + pad * 2f;
            float gapBracket = MathF.Max(2f, MathF.Round(3f * scale));
            float by = -pad;

            _leftTargetOuter.IsVisible = true;
            _leftTargetOuter.Position = new Vector2(-gapBracket - outerWBracket, by);
            _leftTargetOuter.Size = new Vector2(outerWBracket, outerHBracket);
            _leftTargetOuter.Color = _cfg.BorderColor;

            _leftTargetInner.IsVisible = true;
            _leftTargetInner.Position = new Vector2(-gapBracket - outerWBracket + pad, by + pad);
            _leftTargetInner.Size = new Vector2(innerWBracket, barH);
            _leftTargetInner.Color = _cfg.TargetBorderColor;

            _rightTargetOuter.IsVisible = true;
            _rightTargetOuter.Position = new Vector2(barW + gapBracket, by);
            _rightTargetOuter.Size = new Vector2(outerWBracket, outerHBracket);
            _rightTargetOuter.Color = _cfg.BorderColor;

            _rightTargetInner.IsVisible = true;
            _rightTargetInner.Position = new Vector2(barW + gapBracket + pad, by + pad);
            _rightTargetInner.Size = new Vector2(innerWBracket, barH);
            _rightTargetInner.Color = _cfg.TargetBorderColor;
        }
        else
        {
            _leftTargetOuter.IsVisible = false;
            _leftTargetInner.IsVisible = false;
            _rightTargetOuter.IsVisible = false;
            _rightTargetInner.IsVisible = false;
        }

        // Name & HP typography
        float nameTopY = 0f;
        string hpStr = e.IsFriendlyParty ? string.Empty : FormatHpText(e);
        bool hasHpText = !string.IsNullOrEmpty(hpStr);

        if (isFloating)
        {
            FontType nFt = NamePlateConfig.ToFontType(_cfg.NameFont);
            uint nFs = (uint)Math.Clamp(MathF.Round(_cfg.NameFontSize * scale), 6f, 56f);
            FontType hFt = NamePlateConfig.ToFontType(_cfg.HpFont);
            uint hFs = (uint)Math.Clamp(MathF.Round(_cfg.HpFontSize * scale), 6f, 56f);
            if (nFt != _lastNameFt) { _lastNameFt = nFt; _nameText.FontType = nFt; }
            if (nFs != _lastNameFs) { _lastNameFs = nFs; _nameText.FontSize = nFs; }
            if (hFt != _lastHpFt) { _lastHpFt = hFt; _hpText.FontType = hFt; }
            if (hFs != _lastHpFs) { _lastHpFs = hFs; _hpText.FontSize = hFs; }

            float headerH = MathF.Max(nFs, hFs) + 4f;
            nameTopY = MathF.Round(-headerH - 1f * scale);
            float hpBoxW = hasHpText ? UiTextLayoutHelper.EstimateTextWidth(hpStr, hFs, 4f * scale, 24f * scale, barW * 0.50f) : 0f;

            bool showNameIcon = _cfg.ShowName && _cfg.ShowNameIcon && e.IsHostile && e.NameIconId > 0;
            float nameIconReserve = 0f;
            if (showNameIcon)
            {
                if (_loadedNameIconId != e.NameIconId)
                {
                    _loadedNameIconId = e.NameIconId;
                    _croppedNameIconId = 0;
                    _nameIcon.LoadIcon(e.NameIconId);
                }
                if (_croppedNameIconId != 0)
                {
                    var actual = _nameIcon.ActualTextureSize;
                    if (actual.X >= 8f && actual.Y >= 8f)
                    {
                        _nameIcon.TextureCoordinates = Vector2.Zero;
                        _nameIcon.TextureSize = actual;
                        _croppedNameIconId = 0;
                    }
                }
                float iconSz = MathF.Max(12f, MathF.Round(nFs * (e.UseLargeNameIcon ? 1.45f : 1.32f)));
                float iconGap = MathF.Round(2f * scale);
                _nameIcon.IsVisible = true;
                _nameIcon.Position = new Vector2(0f, MathF.Round(nameTopY + (headerH - iconSz) * 0.5f));
                _nameIcon.Size = new Vector2(iconSz, iconSz);
                nameIconReserve = iconSz + iconGap;
            }
            else
            {
                _nameIcon.IsVisible = false;
            }

            if (_cfg.ShowName)
            {
                string dispName = FormatDisplayName(e);
                Vector4 nameColor = _cfg.DarkModeHealth
                    ? JobPalette.LiftForDarkBackground(unitColor, 0.28f)
                    : (e.IsFriendlyParty ? JobPalette.GetReadableNameColor(e.JobId) : _cfg.NameColor);

                SetNameEllipsis(hasHpText);
                _nameText.IsVisible = true;
                _nameText.AlignmentType = AlignmentType.Left;
                _nameText.TextColor = nameColor;
                _nameText.TextOutlineColor = _cfg.TextOutlineColor;
                _nameText.Position = new Vector2(nameIconReserve, nameTopY);
                float nameW = hasHpText
                    ? MathF.Max(36f, barW - hpBoxW - nameIconReserve - 4f * scale)
                    : MathF.Max(barW - nameIconReserve, UiTextLayoutHelper.EstimateTextWidth(dispName, nFs, 16f * scale, 80f * scale, 420f * scale));
                _nameText.Size = new Vector2(nameW, headerH);
                if (!string.Equals(_lastNameStr, dispName, StringComparison.Ordinal))
                {
                    _lastNameStr = dispName;
                    _nameText.String = dispName;
                }
            }
            else
            {
                _nameText.IsVisible = false;
            }

            if (hasHpText)
            {
                _hpText.IsVisible = true;
                _hpText.AlignmentType = AlignmentType.Right;
                _hpText.TextColor = _cfg.HpColor;
                _hpText.TextOutlineColor = _cfg.TextOutlineColor;
                _hpText.Position = new Vector2(MathF.Round(barW - hpBoxW), nameTopY);
                _hpText.Size = new Vector2(hpBoxW, headerH);
                if (!string.Equals(_lastHpStr, hpStr, StringComparison.Ordinal))
                {
                    _lastHpStr = hpStr;
                    _hpText.String = hpStr;
                }
            }
            else
            {
                _hpText.IsVisible = false;
            }
        }
        else
        {
            if (_cfg.ShowName)
            {
                FontType nFt = NamePlateConfig.ToFontType(_cfg.NameFont);
                uint nFs = (uint)Math.Clamp(MathF.Round(_cfg.NameFontSize * scale), 6f, 56f);
                if (nFt != _lastNameFt) { _lastNameFt = nFt; _nameText.FontType = nFt; }
                if (nFs != _lastNameFs) { _lastNameFs = nFs; _nameText.FontSize = nFs; }

                string dispName = FormatDisplayName(e);
                float nH = nFs + 4f;
                float nW = MathF.Max(MathF.Max(barW + 80f * scale, 200f * scale), UiTextLayoutHelper.EstimateTextWidth(dispName, nFs, 24f * scale, 100f * scale, 480f * scale));
                nameTopY = MathF.Round(-nH - 1f * scale);

                Vector4 nameColor = _cfg.DarkModeHealth
                    ? JobPalette.LiftForDarkBackground(unitColor, 0.28f)
                    : (e.IsFriendlyParty ? JobPalette.GetReadableNameColor(e.JobId) : _cfg.NameColor);

                if (_cfg.ShowNameIcon && e.IsHostile && e.NameIconId > 0)
                {
                    if (_loadedNameIconId != e.NameIconId)
                    {
                        _loadedNameIconId = e.NameIconId;
                        _croppedNameIconId = 0;
                        _nameIcon.LoadIcon(e.NameIconId);
                    }
                    if (_croppedNameIconId != 0)
                    {
                        var actual = _nameIcon.ActualTextureSize;
                        if (actual.X >= 8f && actual.Y >= 8f)
                        {
                            _nameIcon.TextureCoordinates = Vector2.Zero;
                            _nameIcon.TextureSize = actual;
                            _croppedNameIconId = 0;
                        }
                    }
                    float iconSz = MathF.Max(12f, MathF.Round(nFs * (e.UseLargeNameIcon ? 1.45f : 1.32f)));
                    float iconGap = MathF.Round(2f * scale);
                    float estTextW = UiTextLayoutHelper.EstimateTextWidth(dispName, nFs, 0f, 16f, nW);
                    _nameIcon.IsVisible = true;
                    _nameIcon.Position = new Vector2(
                        MathF.Round((barW - estTextW) * 0.5f - iconSz - iconGap),
                        MathF.Round(nameTopY + (nH - iconSz) * 0.5f));
                    _nameIcon.Size = new Vector2(iconSz, iconSz);
                }
                else
                {
                    _nameIcon.IsVisible = false;
                }

                SetNameEllipsis(false);
                _nameText.IsVisible = true;
                _nameText.AlignmentType = AlignmentType.Center;
                _nameText.TextColor = nameColor;
                _nameText.TextOutlineColor = _cfg.TextOutlineColor;
                _nameText.Position = new Vector2(MathF.Round((barW - nW) * 0.5f), nameTopY);
                _nameText.Size = new Vector2(nW, nH);
                if (!string.Equals(_lastNameStr, dispName, StringComparison.Ordinal))
                {
                    _lastNameStr = dispName;
                    _nameText.String = dispName;
                }
            }
            else
            {
                _nameIcon.IsVisible = false;
                _nameText.IsVisible = false;
            }

            if (hasHpText && innerH >= 8f)
            {
                FontType hFt = NamePlateConfig.ToFontType(_cfg.HpFont);
                uint hFs = (uint)Math.Clamp(MathF.Round(_cfg.HpFontSize * scale), 6f, 56f);
                if (hFt != _lastHpFt) { _lastHpFt = hFt; _hpText.FontType = hFt; }
                if (hFs != _lastHpFs) { _lastHpFs = hFs; _hpText.FontSize = hFs; }

                float hBoxH = MathF.Max(innerH, hFs + 2f);
                float hBoxW = MathF.Max(30f, innerW - 6f * scale);
                _hpText.IsVisible = true;
                _hpText.AlignmentType = AlignmentType.Right;
                _hpText.TextColor = _cfg.HpColor;
                _hpText.TextOutlineColor = _cfg.TextOutlineColor;
                _hpText.Position = new Vector2(innerX + 2f * scale, MathF.Round(innerY + (innerH - hBoxH) * 0.5f));
                _hpText.Size = new Vector2(hBoxW, hBoxH);
                if (!string.Equals(_lastHpStr, hpStr, StringComparison.Ordinal))
                {
                    _lastHpStr = hpStr;
                    _hpText.String = hpStr;
                }
            }
            else
            {
                _hpText.IsVisible = false;
            }
        }

        // Per-mob independent castbar below HP bar
        UpdateCastBar(e, showCast, barW, barH, border, scale, pulsePhase);

        // Overhead status icons above name
        UpdateStatusIcons(e, barW, nameTopY, scale, forceCentered: false);
    }

    private void UpdateFriendlyCard(
        NamePlateEntrySnapshot e,
        float localCenterX,
        float localBarCenterY,
        float parentScale,
        float pulsePhase)
    {
        // Hide enemy-only elements immediately when card slot is reused
        _executeTick.IsVisible = false;
        _leftTargetOuter.IsVisible = false;
        _leftTargetInner.IsVisible = false;
        _rightTargetOuter.IsVisible = false;
        _rightTargetInner.IsVisible = false;
        _castBorder.IsVisible = false;
        _castBg.IsVisible = false;
        _castFill.IsVisible = false;
        _castIconBorder.IsVisible = false;
        _castIcon.IsVisible = false;
        _castNameText.IsVisible = false;
        _castTimeText.IsVisible = false;
        _hpText.IsVisible = false;

        float nativeMult = _cfg.FollowVanillaScale ? Math.Clamp(e.NativeScale, 0.70f, 2.20f) : 1f;
        float cfgScale = e.IsSelf ? _cfg.SelfScale : _cfg.FriendlyScale;
        float baseScale = (Math.Clamp(cfgScale <= 0.01f ? 1f : cfgScale, 0.40f, 2.50f) * nativeMult) / MathF.Max(0.01f, parentScale);
        float mult = e.IsTarget ? Math.Clamp(_cfg.FriendlyTargetScaleMultiplier, 0.80f, 1.80f) : 1f;
        float scale = Math.Clamp(baseScale * mult, 0.35f, 3.0f);

        bool hasAlert = (e.HasDispellable && _cfg.FriendlyShowDispellable)
                     || (e.InvulnKind != InvulnAlertKind.None && _cfg.FriendlyShowInvulnAlert);
        Alpha = (e.IsTarget || e.IsFocus || hasAlert)
            ? 1f
            : Math.Clamp(_cfg.FriendlyAlpha, 0.30f, 1f);

        bool showBar = _cfg.FriendlyStyle switch
        {
            FriendlyNamePlateStyle.AlwaysCompactBar => !e.IsDead,
            FriendlyNamePlateStyle.NameOnlySmartBar => !e.IsDead && (
                e.HpPct * 100f < _cfg.FriendlySmartBarThresholdPct
                || e.ShieldPct >= 0.01f
                || hasAlert),
            _ => false,
        };

        float border = MathF.Round(Math.Clamp(_cfg.BorderThickness, 0f, 2f) * scale);
        float barW = MathF.Max(48f, MathF.Round(_cfg.FriendlyWidth * scale));
        float barH = MathF.Max(4f, MathF.Round(_cfg.FriendlyHeight * scale));
        Position = new Vector2(MathF.Round(localCenterX - barW * 0.5f), MathF.Round(localBarCenterY - barH * 0.5f));
        Size = new Vector2(barW, barH);

        if (showBar)
        {
            Vector4 glowColor = _cfg.TargetBorderColor;
            bool showGlow = false;
            if (e.InvulnKind == InvulnAlertKind.WalkingDead && _cfg.FriendlyShowInvulnAlert)
            {
                showGlow = true;
                glowColor = Vector4.Lerp(_cfg.FriendlyWalkingDeadColor, Vector4.One, pulsePhase * 0.25f);
            }
            else if (e.HasDispellable && _cfg.FriendlyShowDispellable)
            {
                showGlow = true;
                glowColor = _cfg.FriendlyDispellableColor;
            }
            else if (e.InvulnKind == InvulnAlertKind.Invuln && _cfg.FriendlyShowInvulnAlert)
            {
                showGlow = true;
                glowColor = _cfg.FriendlyInvulnColor;
            }
            else if (e.IsFocus && !e.IsTarget)
            {
                showGlow = true;
                glowColor = _cfg.FocusBorderColor;
            }
            else if (e.IsTarget)
            {
                showGlow = true;
                glowColor = _cfg.TargetBorderColor;
            }

            if (showGlow)
            {
                float glowPad = MathF.Max(1f, MathF.Round(1.5f * scale));
                _targetGlowBorder.IsVisible = true;
                _targetGlowBorder.Position = new Vector2(-glowPad, -glowPad);
                _targetGlowBorder.Size = new Vector2(barW + glowPad * 2f, barH + glowPad * 2f);
                _targetGlowBorder.Color = new Vector4(glowColor.X, glowColor.Y, glowColor.Z, Math.Clamp(glowColor.W * 0.78f, 0.35f, 0.92f));
            }
            else
            {
                _targetGlowBorder.IsVisible = false;
            }

            _outerBorder.IsVisible = true;
            _outerBorder.Position = Vector2.Zero;
            _outerBorder.Size = new Vector2(barW, barH);
            _outerBorder.Color = _cfg.BorderColor;

            float innerX = border;
            float innerY = border;
            float innerW = MathF.Max(16f, barW - border * 2f);
            float innerH = MathF.Max(2f, barH - border * 2f);

            _hpBg.IsVisible = true;
            _hpBg.Position = new Vector2(innerX, innerY);
            _hpBg.Size = new Vector2(innerW, innerH);
            _hpBg.Color = _cfg.BackgroundColor;

            bool showTrail = _cfg.ShowDamageTrail && e.TrailPct > e.HpPct + 0.004f;
            _damageTrail.IsVisible = showTrail;
            if (showTrail)
            {
                _damageTrail.Position = new Vector2(innerX, innerY);
                _damageTrail.Size = new Vector2(MathF.Round(innerW * Math.Clamp(e.TrailPct, 0f, 1f)), innerH);
                _damageTrail.Color = _cfg.DamageTrailColor;
            }

            Vector4 fillCol = _cfg.DarkModeHealth
                ? _cfg.DarkHealthFillColor
                : (_cfg.FriendlyUseJobColor && e.JobId > 0 ? JobPalette.GetJobColor(e.JobId) : _cfg.FriendlyColor);
            float hpRatio = Math.Clamp(e.HpPct, 0f, 1f);
            float hpW = MathF.Round(innerW * hpRatio);
            _hpFill.IsVisible = hpW >= 1f;
            _hpFill.Position = new Vector2(innerX, innerY);
            _hpFill.Size = new Vector2(hpW, innerH);
            _hpFill.Color = fillCol;

            if (_cfg.FriendlyShowShieldBar && e.ShieldPct >= 0.01f)
            {
                float sW = MathF.Max(1f, MathF.Round(innerW * Math.Clamp(e.ShieldPct, 0f, 1f)));
                float sx = hpRatio + e.ShieldPct <= 1.0f
                    ? (innerX + hpW)
                    : (innerX + innerW - sW);
                float clampedW = MathF.Min(sW, innerX + innerW - sx);
                _shieldFill.IsVisible = clampedW >= 1f;
                _shieldFill.Position = new Vector2(sx, innerY);
                _shieldFill.Size = new Vector2(clampedW, innerH);
                _shieldFill.Color = _cfg.FriendlyShieldColor;
            }
            else
            {
                _shieldFill.IsVisible = false;
            }
        }
        else
        {
            _targetGlowBorder.IsVisible = false;
            _outerBorder.IsVisible = false;
            _hpBg.IsVisible = false;
            _damageTrail.IsVisible = false;
            _hpFill.IsVisible = false;
            _shieldFill.IsVisible = false;
        }

        // Icon-Only mode: large centered cropped job emblem
        if (_cfg.FriendlyStyle == FriendlyNamePlateStyle.IconOnly)
        {
            _nameText.IsVisible = false;
            if (e.JobId > 0)
            {
                uint jobIconId = JobPalette.GetJobIconId(e.JobId, _cfg.FriendlyJobIconStyle);
                LoadJobIcon(jobIconId, cropSquare: _cfg.FriendlyJobIconStyle == JobIconStyle.FramedSquare);
                float iconSz = MathF.Max(14f, MathF.Round(_cfg.FriendlyJobIconSize * 1.35f * scale));
                _nameIcon.IsVisible = true;
                _nameIcon.Position = new Vector2(MathF.Round((barW - iconSz) * 0.5f), MathF.Round((barH - iconSz) * 0.5f));
                _nameIcon.Size = new Vector2(iconSz, iconSz);
                if (_cfg.FriendlyShowDispellable && e.StatusCount > 0)
                    UpdateStatusIcons(e, barW, _nameIcon.Position.Y, scale, forceCentered: true);
                else
                    HideAllStatusSlots();
            }
            else
            {
                _nameIcon.IsVisible = false;
                HideAllStatusSlots();
            }
            return;
        }

        // Friendly Name + optional cropped job icon
        FontType nFt = NamePlateConfig.ToFontType(_cfg.NameFont);
        uint nFs = (uint)Math.Clamp(MathF.Round(_cfg.FriendlyNameFontSize * scale), 6f, 56f);
        if (nFt != _lastNameFt) { _lastNameFt = nFt; _nameText.FontType = nFt; }
        if (nFs != _lastNameFs) { _lastNameFs = nFs; _nameText.FontSize = nFs; }

        string dispName = FormatFriendlyName(e);
        Vector4 nameColor;
        if (e.IsDead)
            nameColor = e.IsRaised ? new Vector4(0.25f, 0.90f, 0.62f, 1.0f) : new Vector4(0.62f, 0.64f, 0.68f, 0.92f);
        else if (e.HasDispellable && _cfg.FriendlyShowDispellable)
            nameColor = _cfg.FriendlyDispellableColor;
        else if (e.InvulnKind == InvulnAlertKind.WalkingDead && _cfg.FriendlyShowInvulnAlert)
            nameColor = _cfg.FriendlyWalkingDeadColor;
        else if (e.InvulnKind == InvulnAlertKind.Invuln && _cfg.FriendlyShowInvulnAlert)
            nameColor = _cfg.FriendlyInvulnColor;
        else if (_cfg.FriendlyUseJobColor && e.JobId > 0)
            nameColor = JobPalette.GetReadableNameColor(e.JobId);
        else
            nameColor = _cfg.NameColor;

        SetNameEllipsis(false);
        float nH = nFs + 4f;
        float baseLineY = showBar ? MathF.Round(-nH - 1f * scale) : MathF.Round((barH - nH) * 0.5f);
        float estTextW = UiTextLayoutHelper.EstimateTextWidth(dispName, nFs, 4f * scale, 16f, 360f * scale);

        if (_cfg.FriendlyShowJobIcon && e.JobId > 0)
        {
            uint jobIconId = JobPalette.GetJobIconId(e.JobId, _cfg.FriendlyJobIconStyle);
            LoadJobIcon(jobIconId, cropSquare: _cfg.FriendlyJobIconStyle == JobIconStyle.FramedSquare);
            float iconSz = MathF.Max(10f, MathF.Round(_cfg.FriendlyJobIconSize * scale));
            float gap = MathF.Round(3f * scale);
            float totalRowW = iconSz + gap + estTextW;
            float startX = MathF.Round((barW - totalRowW) * 0.5f);

            _nameIcon.IsVisible = true;
            _nameIcon.Position = new Vector2(startX, MathF.Round(baseLineY + (nH - iconSz) * 0.5f));
            _nameIcon.Size = new Vector2(iconSz, iconSz);

            _nameText.IsVisible = true;
            _nameText.AlignmentType = AlignmentType.Left;
            _nameText.TextColor = nameColor;
            _nameText.TextOutlineColor = _cfg.TextOutlineColor;
            _nameText.Position = new Vector2(startX + iconSz + gap, baseLineY);
            _nameText.Size = new Vector2(MathF.Max(estTextW + 48f * scale, 180f * scale), nH);
        }
        else
        {
            _nameIcon.IsVisible = false;
            float nW = MathF.Max(barW + 80f * scale, estTextW + 48f * scale);
            _nameText.IsVisible = true;
            _nameText.AlignmentType = AlignmentType.Center;
            _nameText.TextColor = nameColor;
            _nameText.TextOutlineColor = _cfg.TextOutlineColor;
            _nameText.Position = new Vector2(MathF.Round((barW - nW) * 0.5f), baseLineY);
            _nameText.Size = new Vector2(nW, nH);
        }

        if (!string.Equals(_lastNameStr, dispName, StringComparison.Ordinal))
        {
            _lastNameStr = dispName;
            _nameText.String = dispName;
        }

        if (_cfg.FriendlyShowDispellable && e.StatusCount > 0)
            UpdateStatusIcons(e, barW, baseLineY, scale, forceCentered: true);
        else
            HideAllStatusSlots();
    }

    private void LoadJobIcon(uint jobIconId, bool cropSquare)
    {
        if (_loadedNameIconId != jobIconId)
        {
            _loadedNameIconId = jobIconId;
            _croppedNameIconId = 0;
            _nameIcon.LoadIcon(jobIconId);
        }
        if (_croppedNameIconId != jobIconId)
        {
            var actual = _nameIcon.ActualTextureSize;
            if (actual.X >= 8f && actual.Y >= 8f)
            {
                if (cropSquare)
                {
                    const float crop = 0.11f;
                    float u = MathF.Round(actual.X * crop);
                    float v = MathF.Round(actual.Y * crop);
                    float w = MathF.Max(1f, MathF.Round(actual.X * (1f - crop * 2f)));
                    float h = MathF.Max(1f, MathF.Round(actual.Y * (1f - crop * 2f)));
                    _nameIcon.TextureCoordinates = new Vector2(u, v);
                    _nameIcon.TextureSize = new Vector2(w, h);
                }
                else
                {
                    _nameIcon.TextureCoordinates = Vector2.Zero;
                    _nameIcon.TextureSize = actual;
                }
                _croppedNameIconId = jobIconId;
            }
        }
    }

    private string FormatFriendlyName(NamePlateEntrySnapshot e)
    {
        string core = _cfg.FriendlyNameFormat switch
        {
            FriendlyNameFormat.JobNameCn => JobPalette.GetJobChineseName(e.JobId) is { Length: > 0 } cn ? cn : e.Name,
            FriendlyNameFormat.JobAbbrev => JobPalette.GetJobAbbreviation(e.JobId) is { Length: > 0 } ab ? ab : e.Name,
            FriendlyNameFormat.PlayerAndJob => JobPalette.GetJobAbbreviation(e.JobId) is { Length: > 0 } ab2 ? $"{e.Name} [{ab2}]" : e.Name,
            _ => e.Name,
        };
        if (e.IsDead)
            core += e.IsRaised ? " [待起]" : " [阵亡]";
        return core;
    }

    private void HideAllStatusSlots()
    {
        for (int i = 0; i < NamePlateEntrySnapshot.MaxStatuses; i++)
        {
            _statusSlots[i].Glow.IsVisible = false;
            _statusSlots[i].Border.IsVisible = false;
            _statusSlots[i].Icon.IsVisible = false;
            _statusSlots[i].TimerText.IsVisible = false;
        }
    }

    private void UpdateCastBar(
        NamePlateEntrySnapshot e,
        bool showCast,
        float barW,
        float barH,
        float border,
        float scale,
        float pulsePhase)
    {
        if (!showCast)
        {
            _castBorder.IsVisible = false;
            _castBg.IsVisible = false;
            _castFill.IsVisible = false;
            _castIconBorder.IsVisible = false;
            _castIcon.IsVisible = false;
            _castNameText.IsVisible = false;
            _castTimeText.IsVisible = false;
            return;
        }

        float gap = MathF.Round(Math.Clamp(_cfg.CastBarGap, 0f, 12f) * scale);
        float cBarH = MathF.Max(8f, MathF.Round(Math.Clamp(_cfg.CastBarHeight, 7f, 24f) * scale));
        float cY = barH + gap;

        Vector4 cBorderCol = (e.CastInterruptible && _cfg.InterruptiblePulseAlert)
            ? Vector4.Lerp(_cfg.InterruptibleCastColor, Vector4.One, pulsePhase * 0.50f)
            : _cfg.BorderColor;

        _castBorder.IsVisible = true;
        _castBorder.Position = new Vector2(0f, cY);
        _castBorder.Size = new Vector2(barW, cBarH);
        _castBorder.Color = cBorderCol;

        float inW = MathF.Max(20f, barW - border * 2f);
        float inH = MathF.Max(4f, cBarH - border * 2f);
        _castBg.IsVisible = true;
        _castBg.Position = new Vector2(border, cY + border);
        _castBg.Size = new Vector2(inW, inH);
        _castBg.Color = _cfg.BackgroundColor;

        Vector4 fillCol = e.CastInterruptible
            ? Vector4.Lerp(_cfg.InterruptibleCastColor, Vector4.One, pulsePhase * 0.25f)
            : _cfg.CastBarColor;

        float cw = MathF.Round(inW * Math.Clamp(e.CastProgress, 0f, 1f));
        _castFill.IsVisible = cw >= 1f;
        _castFill.Position = new Vector2(border, cY + border);
        _castFill.Size = new Vector2(cw, inH);
        _castFill.Color = fillCol;

        // Spell icon to the left of the castbar
        if (_cfg.ShowCastIcon && e.CastIconId != 0)
        {
            if (_loadedCastIconId != e.CastIconId)
            {
                _loadedCastIconId = e.CastIconId;
                _castIcon.LoadIcon(e.CastIconId);
            }
            float iconBox = cBarH + MathF.Round(2f * scale);
            float iconX = -iconBox - MathF.Round(2f * scale);
            float iconY = cY - MathF.Round(1f * scale);
            _castIconBorder.IsVisible = true;
            _castIconBorder.Position = new Vector2(iconX, iconY);
            _castIconBorder.Size = new Vector2(iconBox, iconBox);
            _castIconBorder.Color = cBorderCol;

            _castIcon.IsVisible = true;
            _castIcon.Position = new Vector2(iconX + border, iconY + border);
            _castIcon.Size = new Vector2(MathF.Max(4f, iconBox - border * 2f), MathF.Max(4f, iconBox - border * 2f));
        }
        else
        {
            _castIconBorder.IsVisible = false;
            _castIcon.IsVisible = false;
        }

        uint cFs = (uint)Math.Clamp(MathF.Round(_cfg.CastFontSize * scale), 6f, 44f);
        if (cFs != _lastCastFs)
        {
            _lastCastFs = cFs;
            _castNameText.FontSize = cFs;
            _castTimeText.FontSize = cFs;
        }

        float textH = MathF.Max(inH, cFs + 2f);
        float textY = MathF.Round(cY + border + (inH - textH) * 0.5f);
        string cTime = e.CastRemaining.ToString("0.0", CultureInfo.InvariantCulture);
        float timeW = UiTextLayoutHelper.EstimateTextWidth(cTime, cFs, 4f * scale, 20f * scale, inW * 0.36f);
        float nameW = MathF.Max(20f, inW - timeW - MathF.Round(6f * scale));

        string cName = e.CastInterruptible ? $"! {e.CastName}" : e.CastName;
        _castNameText.IsVisible = true;
        _castNameText.Position = new Vector2(border + MathF.Round(3f * scale), textY);
        _castNameText.Size = new Vector2(nameW, textH);
        if (!string.Equals(_lastCastNameStr, cName, StringComparison.Ordinal))
        {
            _lastCastNameStr = cName;
            _castNameText.String = cName;
        }

        _castTimeText.IsVisible = true;
        _castTimeText.Position = new Vector2(border + inW - timeW - MathF.Round(3f * scale), textY);
        _castTimeText.Size = new Vector2(timeW, textH);
        if (!string.Equals(_lastCastTimeStr, cTime, StringComparison.Ordinal))
        {
            _lastCastTimeStr = cTime;
            _castTimeText.String = cTime;
        }
    }

    private void UpdateStatusIcons(NamePlateEntrySnapshot e, float barW, float nameTopY, float scale, bool forceCentered)
    {
        int showCount = (e.IsHostile && _cfg.ShowStatusIcons)
            ? Math.Min(e.StatusCount, NamePlateEntrySnapshot.MaxStatuses)
            : ((e.IsFriendlyParty && _cfg.FriendlyShowDispellable) ? Math.Min(e.StatusCount, NamePlateEntrySnapshot.MaxStatuses) : 0);

        if (showCount <= 0)
        {
            HideAllStatusSlots();
            return;
        }

        float iconH = MathF.Max(14f, MathF.Round(_cfg.StatusIconSize * scale));
        float gap = MathF.Round(Math.Clamp(_cfg.StatusIconGap, 0f, 8f) * scale);
        float ib = MathF.Max(1f, MathF.Round(scale));
        bool isSquare = _cfg.StatusIconStyle == PartyStatusIconStyle.ElvSquareZoomCrop;

        // First measure total row width so icons stay neatly centered above the nameplate.
        Span<float> widths = stackalloc float[NamePlateEntrySnapshot.MaxStatuses];
        float totalW = 0f;
        for (int i = 0; i < showCount; i++)
        {
            var slot = _statusSlots[i];
            ref var st = ref e.Statuses[i];
            if (slot.LoadedIconId != st.IconId)
            {
                slot.LoadedIconId = st.IconId;
                slot.CroppedIconId = 0;
                slot.Icon.LoadIcon(st.IconId);
            }

            var actual = slot.Icon.ActualTextureSize;
            float iconW;
            if (isSquare)
            {
                iconW = iconH;
                if ((slot.CroppedIconId != st.IconId || slot.LastStyle != _cfg.StatusIconStyle) && actual.X >= 8f && actual.Y >= 8f)
                {
                    float side = MathF.Max(1f, MathF.Round(MathF.Min(actual.X, actual.Y) * 0.88f));
                    slot.Icon.TextureCoordinates = new Vector2(MathF.Round((actual.X - side) * 0.5f), MathF.Round((actual.Y - side) * 0.5f));
                    slot.Icon.TextureSize = new Vector2(side, side);
                    slot.CroppedIconId = st.IconId;
                    slot.LastStyle = _cfg.StatusIconStyle;
                }
            }
            else
            {
                float aspect = (actual.X >= 8f && actual.Y >= 8f) ? Math.Clamp(actual.X / actual.Y, 0.55f, 1.25f) : 0.75f;
                iconW = MathF.Max(10f, MathF.Round(iconH * aspect));
                if ((slot.CroppedIconId != st.IconId || slot.LastStyle != _cfg.StatusIconStyle) && actual.X >= 8f && actual.Y >= 8f)
                {
                    slot.Icon.TextureCoordinates = Vector2.Zero;
                    slot.Icon.TextureSize = actual;
                    slot.CroppedIconId = st.IconId;
                    slot.LastStyle = _cfg.StatusIconStyle;
                }
            }
            widths[i] = iconW;
            totalW += iconW + ib * 2f + (i > 0 ? gap : 0f);
        }

        float curX = (!forceCentered && _cfg.LayoutStyle == NamePlateLayoutStyle.FloatingHeader)
            ? 0f
            : MathF.Round((barW - totalW) * 0.5f);
        float boxH = iconH + ib * 2f;
        float sy = MathF.Round(nameTopY - boxH - 2f * scale);

        for (int i = 0; i < NamePlateEntrySnapshot.MaxStatuses; i++)
        {
            var slot = _statusSlots[i];
            if (i >= showCount)
            {
                slot.Glow.IsVisible = false;
                slot.Border.IsVisible = false;
                slot.Icon.IsVisible = false;
                slot.TimerText.IsVisible = false;
                continue;
            }

            ref var st = ref e.Statuses[i];
            float iconW = widths[i];
            float boxW = iconW + ib * 2f;

            bool showBorder = isSquare;
            slot.Border.IsVisible = showBorder;
            if (showBorder)
            {
                slot.Border.Position = new Vector2(curX, sy);
                slot.Border.Size = new Vector2(boxW, boxH);
                slot.Border.Color = _cfg.BorderColor;
            }

            if (st.CanDispel || st.IsRaidMit)
            {
                Texture* targetGlow = isSquare ? _textures.SquareGlowTexture : _textures.ShieldGlowDownTexture;
                if (targetGlow != null)
                {
                    if (slot.BoundGlowTex != targetGlow)
                    {
                        slot.Glow.SetTexture(targetGlow);
                        slot.BoundGlowTex = targetGlow;
                    }
                    float gpx = MathF.Max(2f, MathF.Round(iconW * (isSquare ? UiTextureLibrary.SquareGlowPadFrac : UiTextureLibrary.ShieldGlowPadFracX)));
                    float gpy = MathF.Max(2f, MathF.Round(iconH * (isSquare ? UiTextureLibrary.SquareGlowPadFrac : UiTextureLibrary.ShieldGlowPadFracY)));
                    slot.Glow.Position = new Vector2(curX + ib - gpx, sy + ib - gpy);
                    slot.Glow.Size = new Vector2(iconW + gpx * 2f, iconH + gpy * 2f);
                    slot.Glow.Color = st.CanDispel ? _cfg.FriendlyDispellableColor : new Vector4(0.32f, 0.86f, 1.00f, 0.95f);
                    slot.Glow.IsVisible = true;
                }
                else
                {
                    slot.Glow.IsVisible = false;
                }
            }
            else
            {
                slot.Glow.IsVisible = false;
            }

            slot.Icon.IsVisible = true;
            slot.Icon.Position = new Vector2(curX + ib, sy + ib);
            slot.Icon.Size = new Vector2(iconW, iconH);

            if (_cfg.ShowStatusTimers && st.RemainingTime > 0.05f && st.RemainingTime < 3600f)
            {
                uint tFs = (uint)Math.Clamp(MathF.Round(9f * scale), 7f, 15f);
                if (tFs != slot.LastFs) { slot.LastFs = tFs; slot.TimerText.FontSize = tFs; }
                string tStr = FormatRemaining(st.RemainingTime);
                float tw = MathF.Max(boxW + 6f * scale, tFs * 2.6f);
                slot.TimerText.IsVisible = true;
                slot.TimerText.Position = new Vector2(MathF.Round(curX + (boxW - tw) * 0.5f), MathF.Round(sy + boxH - tFs - 1f));
                slot.TimerText.Size = new Vector2(tw, tFs + 2f);
                if (!string.Equals(slot.LastTimer, tStr, StringComparison.Ordinal))
                {
                    slot.LastTimer = tStr;
                    slot.TimerText.String = tStr;
                }
            }
            else
            {
                slot.TimerText.IsVisible = false;
            }

            curX += boxW + gap;
        }
    }

    private Vector4 ResolveBarColor(NamePlateEntrySnapshot e)
    {
        if (e.IsFriendlyParty)
            return JobPalette.GetJobColor(e.JobId);

        if (_cfg.ColorMode == NamePlateColorMode.HostileFlat || !e.InEnmityList)
            return _cfg.HostileColor;

        if (e.IsTankRole && _cfg.InvertEnmityForTank)
            return e.EnmityPct >= 100 ? _cfg.TankSecureColor : _cfg.TankLostColor;

        if (e.EnmityPct >= 100) return _cfg.ThreatTopColor;
        if (e.EnmityPct >= 75) return _cfg.ThreatHighColor;
        if (e.EnmityPct >= 50) return _cfg.ThreatMidColor;
        return _cfg.HostileColor;
    }

    private string FormatDisplayName(NamePlateEntrySnapshot e)
    {
        string s = e.Name;
        if (_cfg.ShowLevel && e.Level > 0)
            s = $"Lv.{e.Level} {s}";
        if (_cfg.ShowTargetLetter && !string.IsNullOrEmpty(e.TargetLetter))
            s = $"{s} {ActionMetadataResolver.ToBoxedLetterGlyph(e.TargetLetter)}";
        return s;
    }

    private string FormatHpText(NamePlateEntrySnapshot e)
    {
        if (_cfg.HpTextMode == NamePlateHpTextMode.Hidden || e.MaxHp <= 1)
            return string.Empty;

        string pct = (e.HpPct * 100f).ToString(e.IsBoss ? "0.0" : "0", CultureInfo.InvariantCulture) + "%";
        return _cfg.HpTextMode switch
        {
            NamePlateHpTextMode.ValueAndPercentParen => $"{Abbreviate(e.Hp)} ({pct})",
            NamePlateHpTextMode.ValueAndPercent => $"{Abbreviate(e.Hp)} | {pct}",
            NamePlateHpTextMode.ShortValue => Abbreviate(e.Hp),
            _ => pct,
        };
    }

    private static string Abbreviate(uint val)
    {
        if (val >= 1_000_000u) return (val / 1_000_000f).ToString("0.0", CultureInfo.InvariantCulture) + "M";
        if (val >= 1_000u) return (val / 1_000f).ToString("0.0", CultureInfo.InvariantCulture) + "K";
        return val.ToString(CultureInfo.InvariantCulture);
    }

    private static string FormatRemaining(float sec)
    {
        if (sec >= 60f) return $"{(int)MathF.Floor(sec / 60f)}m";
        return ((int)MathF.Ceiling(sec)).ToString(CultureInfo.InvariantCulture);
    }

    private void EnsureTexturesBound()
    {
        Texture* desired = _textures.GetBarTexture(_cfg.BarTexture);
        if (desired == null) return;

        if (desired != _boundHpTex)
        {
            _hpFill.SetTexture(desired);
            _hpFill.FitTexture = true;
            _hpFill.WrapMode = WrapMode.Stretch;
            _boundHpTex = desired;
        }

        if (desired != _boundCastTex)
        {
            _castFill.SetTexture(desired);
            _castFill.FitTexture = true;
            _castFill.WrapMode = WrapMode.Stretch;
            _boundCastTex = desired;
        }
    }

    public void HideCard() => IsVisible = false;

    private void SetNameEllipsis(bool ellipsis)
    {
        if (_lastNameEllipsis == ellipsis) return;
        _lastNameEllipsis = ellipsis;
        _nameText.TextFlags = ellipsis ? (TextFlags.Edge | TextFlags.Ellipsis) : TextFlags.Edge;
    }

    private BackgroundImageNode MakeBg(Vector4 color, bool visible = true)
    {
        var n = new BackgroundImageNode { Color = color, IsVisible = visible };
        AttachClickThrough(n);
        return n;
    }

    private TextNode MakeText(
        FontType ft,
        uint fs,
        AlignmentType align,
        Vector4 color,
        Vector4 outline,
        bool visible,
        bool ellipsis = false)
    {
        var t = new TextNode
        {
            FontType = ft,
            FontSize = fs,
            AlignmentType = align,
            TextFlags = ellipsis ? (TextFlags.Edge | TextFlags.Ellipsis) : TextFlags.Edge,
            TextColor = color,
            TextOutlineColor = outline,
            IsVisible = visible,
        };
        AttachClickThrough(t);
        return t;
    }

    private void AttachClickThrough(NodeBase child)
    {
        child.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        child.AttachNode(this, NodePosition.AsLastChild);
    }
}
