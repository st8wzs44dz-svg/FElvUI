using System;
using System.Globalization;
using System.Numerics;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.PartyList;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Extensions;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node;
using KamiToolKit.Premade.Node.Simple;
using KtkResNode = KamiToolKit.Nodes.ResNode;

namespace FElvUI.Modules.EnemyList;

/// <summary>
/// Redesigned native enemy list row node:
/// compact threat indicator (4px minimal strip / native FFXIV square-triangle-circle icon / letter-badge tint / percent badge),
/// native system A~G letter badge or inline prefix, crisp HP bar + damage trail + focus/selected markers,
/// high-readability enemy castbar with spell icon (below or outside left/right with zero row jump),
/// up to 3 own-DoT / raid-mitigation status icons with native SeString tooltips, and native left/right click + &lt;mo&gt; hover.
/// </summary>
internal sealed unsafe class EnemyListRowNode : KtkResNode
{
    private const string NativeEnemyListTexPath = "ui/uld/EnemyList.tex";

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
        public uint ActiveStatusId;
        public byte[]? TooltipBytes;
        public bool LastCollision = true;
    }

    private readonly EnemyListConfig _cfg;
    private readonly UiTextureLibrary _textures;
    private readonly IPluginLog _log;

    private readonly BackgroundImageNode _outerBorder;
    private readonly BackgroundImageNode _threatStrip;
    private readonly BackgroundImageNode _enmitySlotBg;
    private readonly SimpleImageNode     _nativeThreatIcon;
    private readonly TextNode            _enmityText;
    private readonly BackgroundImageNode _enmityDivider;

    private readonly BackgroundImageNode _letterSlotBg;
    private readonly TextNode            _letterText;
    private readonly BackgroundImageNode _letterDivider;

    private readonly BackgroundImageNode _hpBg;
    private readonly BackgroundImageNode _damageTrail;
    private readonly TextureImageNode    _hpFill;
    private readonly BackgroundImageNode _selectedStrip;
    private readonly TextNode            _nameText;
    private readonly TextNode            _hpText;

    private readonly BackgroundImageNode _castOuterBorder;
    private readonly BackgroundImageNode _castDivider;
    private readonly BackgroundImageNode _castBg;
    private readonly TextureImageNode    _castFill;
    private readonly SimpleImageNode     _castIcon;
    private readonly TextNode            _castNameText;
    private readonly TextNode            _castTimeText;

    private readonly StatusSlot[] _statusSlots = new StatusSlot[EnemyEntrySnapshot.MaxStatuses];

    private GameObject* _currentObject;
    private bool _isHovering;
    private bool _rightPressed;
    private Vector2 _rightDownPos;
    private bool _lastRowCollision;
    private int _hoveredStatusIndex = -1;
    private ushort _activeTooltipAddonId;

    private Texture* _boundHpTex;
    private Texture* _boundCastTex;
    private uint _loadedCastIconId;
    private bool _nativeThreatTexLoaded;
    private int _lastThreatPartIdx = -1;
    private Vector2 _lastThreatTexSize;

    private uint _lastNameFs;
    private FontType _lastNameFt;
    private string _lastNameStr = string.Empty;

    private uint _lastHpFs;
    private FontType _lastHpFt;
    private string _lastHpStr = string.Empty;

    private uint _lastEnmFs;
    private string _lastEnmStr = string.Empty;

    private uint _lastLetterFs;
    private string _lastLetterStr = string.Empty;

    private uint _lastCastFs;
    private string _lastCastNameStr = string.Empty;
    private string _lastCastTimeStr = string.Empty;

    public EnemyListRowNode(EnemyListConfig cfg, UiTextureLibrary textures, IPluginLog log)
    {
        _cfg = cfg;
        _textures = textures;
        _log = log;
        IsVisible = false;

        _outerBorder = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = true };
        AttachVisual(_outerBorder);

        _threatStrip = new BackgroundImageNode { Color = cfg.ThreatTopColor, IsVisible = false };
        AttachVisual(_threatStrip);

        _enmitySlotBg = new BackgroundImageNode { Color = cfg.ThreatTopColor, IsVisible = false };
        AttachVisual(_enmitySlotBg);

        _nativeThreatIcon = new SimpleImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false };
        AttachVisual(_nativeThreatIcon);

        _lastEnmFs = 9;
        _enmityText = new TextNode
        {
            FontType = FontType.MiedingerMed,
            FontSize = _lastEnmFs,
            AlignmentType = AlignmentType.Center,
            TextFlags = TextFlags.Edge,
            TextColor = Vector4.One,
            TextOutlineColor = new Vector4(0f, 0f, 0f, 0.96f),
            IsVisible = false,
        };
        AttachVisual(_enmityText);

        _enmityDivider = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
        AttachVisual(_enmityDivider);

        // Native system A~G letter badge slot
        _letterSlotBg = new BackgroundImageNode { Color = cfg.LetterBadgeBgColor, IsVisible = false };
        AttachVisual(_letterSlotBg);

        _lastLetterFs = 12;
        _letterText = new TextNode
        {
            FontType = FontType.Axis,
            FontSize = _lastLetterFs,
            AlignmentType = AlignmentType.Center,
            TextFlags = TextFlags.Edge,
            TextColor = cfg.LetterBadgeTextColor,
            TextOutlineColor = new Vector4(0f, 0f, 0f, 0.96f),
            IsVisible = false,
        };
        AttachVisual(_letterText);

        _letterDivider = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
        AttachVisual(_letterDivider);

        _hpBg = new BackgroundImageNode { Color = cfg.BackgroundColor, IsVisible = true };
        AttachVisual(_hpBg);

        _damageTrail = new BackgroundImageNode { Color = cfg.DamageTrailColor, IsVisible = false };
        AttachVisual(_damageTrail);

        _hpFill = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, IsVisible = false };
        AttachVisual(_hpFill);

        _selectedStrip = new BackgroundImageNode { Color = cfg.SelectedIndicatorColor, IsVisible = false };
        AttachVisual(_selectedStrip);

        _lastNameFt = EnemyListConfig.ToFontType(cfg.NameFont);
        _lastNameFs = (uint)Math.Clamp(cfg.NameFontSize, 8, 24);
        _nameText = new TextNode
        {
            FontType = _lastNameFt,
            FontSize = _lastNameFs,
            AlignmentType = AlignmentType.Left,
            TextFlags = TextFlags.Edge | TextFlags.Ellipsis,
            TextColor = cfg.NameColor,
            TextOutlineColor = cfg.TextOutlineColor,
            IsVisible = true,
        };
        AttachVisual(_nameText);

        _lastHpFt = EnemyListConfig.ToFontType(cfg.HpFont);
        _lastHpFs = (uint)Math.Clamp(cfg.HpFontSize, 8, 24);
        _hpText = new TextNode
        {
            FontType = _lastHpFt,
            FontSize = _lastHpFs,
            AlignmentType = AlignmentType.Right,
            TextFlags = TextFlags.Edge,
            TextColor = cfg.HpColor,
            TextOutlineColor = cfg.TextOutlineColor,
            IsVisible = true,
        };
        AttachVisual(_hpText);

        // Clear enemy castbar nodes (supports BelowBar, OutsideRight, OutsideLeft)
        _castOuterBorder = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
        AttachVisual(_castOuterBorder);

        _castDivider = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
        AttachVisual(_castDivider);

        _castBg = new BackgroundImageNode { Color = cfg.BackgroundColor, IsVisible = false };
        AttachVisual(_castBg);

        _castFill = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, IsVisible = false };
        AttachVisual(_castFill);

        _castIcon = new SimpleImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false };
        AttachVisual(_castIcon);

        _lastCastFs = (uint)Math.Clamp(cfg.CastFontSize, 8, 18);
        _castNameText = new TextNode
        {
            FontType = FontType.Axis,
            FontSize = _lastCastFs,
            AlignmentType = AlignmentType.Left,
            TextFlags = TextFlags.Edge | TextFlags.Ellipsis,
            TextColor = Vector4.One,
            TextOutlineColor = new Vector4(0f, 0f, 0f, 0.96f),
            IsVisible = false,
        };
        AttachVisual(_castNameText);

        _castTimeText = new TextNode
        {
            FontType = FontType.MiedingerMed,
            FontSize = _lastCastFs,
            AlignmentType = AlignmentType.Right,
            TextFlags = TextFlags.Edge,
            TextColor = Vector4.One,
            TextOutlineColor = new Vector4(0f, 0f, 0f, 0.96f),
            IsVisible = false,
        };
        AttachVisual(_castTimeText);

        // Status icon slots (up to 3 own DoTs / key raid mitigations)
        for (int i = 0; i < EnemyEntrySnapshot.MaxStatuses; i++)
        {
            var glowNode = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false };
            AttachVisual(glowNode);

            var borderNode = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
            AttachVisual(borderNode);

            var iconNode = new SimpleImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false };
            iconNode.AttachNode(this, NodePosition.AsLastChild);

            var timerNode = new TextNode
            {
                FontType = FontType.MiedingerMed,
                FontSize = 9,
                AlignmentType = AlignmentType.Center,
                TextFlags = TextFlags.Edge,
                TextColor = Vector4.One,
                TextOutlineColor = new Vector4(0f, 0f, 0f, 0.98f),
                IsVisible = false,
            };
            AttachVisual(timerNode);

            int slotIndex = i;
            iconNode.AddEvent(AtkEventType.MouseOver, (_, _, _, _, _) => OnStatusMouseOver(slotIndex));
            iconNode.AddEvent(AtkEventType.MouseOut,  (_, _, _, _, _) => OnStatusMouseOut(slotIndex));
            iconNode.AddEvent(AtkEventType.MouseDown, OnMouseDownEvent);
            iconNode.AddEvent(AtkEventType.MouseUp,   OnMouseUpEvent);

            _statusSlots[i] = new StatusSlot
            {
                Glow = glowNode,
                Border = borderNode,
                Icon = iconNode,
                TimerText = timerNode,
            };
        }

        RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        AddEvent(AtkEventType.MouseDown, OnMouseDownEvent);
        AddEvent(AtkEventType.MouseUp, OnMouseUpEvent);
        AddEvent(AtkEventType.MouseOver, OnMouseOverEvent);
        AddEvent(AtkEventType.MouseOut, OnMouseOutEvent);
    }

    public bool UpdateRow(
        EnemyEntrySnapshot e,
        Vector2 pos,
        float scale,
        float pulsePhase,
        bool disableCollision,
        out float actualHeight)
    {
        bool collisionChanged = false;
        Position = pos;
        IsVisible = true;

        _currentObject = e.ObjectPtr;

        bool wantRowCol = !disableCollision && _cfg.EnableInteraction && e.ObjectPtr != null;
        if (wantRowCol != _lastRowCollision)
        {
            _lastRowCollision = wantRowCol;
            collisionChanged = true;
            if (wantRowCol)
                AddNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
            else
                RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        }

        EnsureTexturesBound();

        float border = MathF.Round(Math.Clamp(_cfg.BorderThickness, 0f, 3f) * scale);
        float rowW = MathF.Max(110f, MathF.Round(_cfg.RowWidth * scale));
        float baseRowH = MathF.Max(18f, MathF.Round(_cfg.RowHeight * scale));

        bool showCast = _cfg.ShowCastBar && e.IsCasting;
        bool belowCast = showCast && _cfg.CastBarPlacement == EnemyCastBarPlacement.BelowBar;
        bool outsideCast = showCast && (_cfg.CastBarPlacement == EnemyCastBarPlacement.OutsideLeft || _cfg.CastBarPlacement == EnemyCastBarPlacement.OutsideRight);

        float castH = showCast ? MathF.Max(10f, MathF.Round(Math.Clamp(_cfg.CastBarHeight, 10f, 26f) * scale)) : 0f;
        float castDivH = belowCast ? MathF.Max(1f, border) : 0f;
        float rowH = baseRowH + castDivH + (belowCast ? castH : 0f);
        actualHeight = rowH;
        Size = new Vector2(rowW, rowH);

        Vector4 threatColor = ResolveThreatColor(e);

        // Border alert priority: Interruptible cast pulse > Tank lost aggro > Selected > Default
        Vector4 borderColor = _cfg.BorderColor;
        if (showCast && e.CastInterruptible && _cfg.InterruptibleBorderAlert)
            borderColor = Vector4.Lerp(_cfg.InterruptibleCastColor, Vector4.One, pulsePhase * 0.45f);
        else if (e.IsTankLostAggro && _cfg.TankLostAggroBorderAlert)
            borderColor = Vector4.Lerp(_cfg.TankLostColor, Vector4.One, pulsePhase * 0.25f);
        else if (_cfg.ShowSelectedIndicator && e.IsSelectedTarget)
            borderColor = _cfg.SelectedIndicatorColor;

        _outerBorder.Position = Vector2.Zero;
        _outerBorder.Size = new Vector2(rowW, rowH);
        _outerBorder.Color = borderColor;

        float hpAreaH = MathF.Max(10f, baseRowH - border * 2f);
        float fullInnerH = MathF.Max(hpAreaH, rowH - border * 2f);
        float barX = border;
        float barW = MathF.Max(40f, rowW - border * 2f);
        float leftStripOffset = 0f;

        // 1) Compact threat indicator
        switch (_cfg.ThreatIndicatorStyle)
        {
            case EnemyThreatIndicatorStyle.MinimalStrip:
            {
                float stripW = MathF.Max(3f, MathF.Round(4f * scale));
                _threatStrip.IsVisible = true;
                _threatStrip.Position = new Vector2(border, border);
                _threatStrip.Size = new Vector2(stripW, fullInnerH);
                _threatStrip.Color = e.IsTankLostAggro
                    ? Vector4.Lerp(_cfg.TankLostColor, Vector4.One, pulsePhase * 0.30f)
                    : threatColor;

                _enmitySlotBg.IsVisible = false;
                _nativeThreatIcon.IsVisible = false;
                _enmityText.IsVisible = false;
                _enmityDivider.IsVisible = border > 0f;
                _enmityDivider.Position = new Vector2(border + stripW, border);
                _enmityDivider.Size = new Vector2(border, fullInnerH);
                _enmityDivider.Color = borderColor;

                leftStripOffset = stripW + border;
                barX += leftStripOffset;
                barW = MathF.Max(40f, barW - leftStripOffset);
                break;
            }
            case EnemyThreatIndicatorStyle.NativeShapeIcon:
            {
                EnsureNativeThreatIcon(e.EnmityPct);
                float slotW = MathF.Max(16f, MathF.Round(20f * scale));
                float iconSz = MathF.Max(12f, MathF.Min(slotW - 2f, hpAreaH - 2f));

                _threatStrip.IsVisible = false;
                _enmitySlotBg.IsVisible = true;
                _enmitySlotBg.Position = new Vector2(border, border);
                _enmitySlotBg.Size = new Vector2(slotW, hpAreaH);
                _enmitySlotBg.Color = _cfg.BackgroundColor;

                _nativeThreatIcon.IsVisible = true;
                _nativeThreatIcon.Position = new Vector2(
                    MathF.Round(border + (slotW - iconSz) * 0.5f),
                    MathF.Round(border + (hpAreaH - iconSz) * 0.5f));
                _nativeThreatIcon.Size = new Vector2(iconSz, iconSz);
                _nativeThreatIcon.Color = e.IsTankLostAggro
                    ? Vector4.Lerp(Vector4.One, _cfg.TankLostColor, pulsePhase * 0.60f)
                    : Vector4.One;

                _enmityText.IsVisible = false;
                _enmityDivider.IsVisible = border > 0f;
                _enmityDivider.Position = new Vector2(border + slotW, border);
                _enmityDivider.Size = new Vector2(border, hpAreaH);
                _enmityDivider.Color = borderColor;

                barX += slotW + border;
                barW = MathF.Max(40f, barW - slotW - border);
                break;
            }
            case EnemyThreatIndicatorStyle.PercentBadge:
            {
                float slotW = MathF.Max(18f, MathF.Round(24f * scale));
                _threatStrip.IsVisible = false;
                _nativeThreatIcon.IsVisible = false;

                _enmitySlotBg.IsVisible = true;
                _enmitySlotBg.Position = new Vector2(border, border);
                _enmitySlotBg.Size = new Vector2(slotW, hpAreaH);
                _enmitySlotBg.Color = threatColor;

                uint eFs = (uint)Math.Clamp(MathF.Round(9f * scale), 7f, 16f);
                if (eFs != _lastEnmFs) { _lastEnmFs = eFs; _enmityText.FontSize = eFs; }
                string eStr = e.IsTankLostAggro ? "!" : e.EnmityPct.ToString(CultureInfo.InvariantCulture);
                _enmityText.IsVisible = true;
                _enmityText.Position = new Vector2(border, MathF.Round(border + (hpAreaH - (eFs + 2f)) * 0.5f));
                _enmityText.Size = new Vector2(slotW, eFs + 2f);
                if (!string.Equals(_lastEnmStr, eStr, StringComparison.Ordinal))
                {
                    _lastEnmStr = eStr;
                    _enmityText.String = eStr;
                }

                _enmityDivider.IsVisible = border > 0f;
                _enmityDivider.Position = new Vector2(border + slotW, border);
                _enmityDivider.Size = new Vector2(border, hpAreaH);
                _enmityDivider.Color = borderColor;

                barX += slotW + border;
                barW = MathF.Max(40f, barW - slotW - border);
                break;
            }
            default: // LetterBadgeColor or Hidden
                _threatStrip.IsVisible = false;
                _enmitySlotBg.IsVisible = false;
                _nativeThreatIcon.IsVisible = false;
                _enmityText.IsVisible = false;
                _enmityDivider.IsVisible = false;
                break;
        }

        // 2) Native system A~G letter badge slot (keeps all HP bars cleanly aligned)
        bool showLetterBadge = _cfg.LetterStyle == EnemyLetterStyle.BadgeSlot;
        if (showLetterBadge)
        {
            float letterW = MathF.Max(16f, MathF.Round(18f * scale));
            bool tintByThreat = _cfg.ThreatIndicatorStyle == EnemyThreatIndicatorStyle.LetterBadgeColor;

            _letterSlotBg.IsVisible = true;
            _letterSlotBg.Position = new Vector2(barX, border);
            _letterSlotBg.Size = new Vector2(letterW, hpAreaH);
            _letterSlotBg.Color = tintByThreat ? threatColor : _cfg.LetterBadgeBgColor;

            uint lFs = (uint)Math.Clamp(MathF.Round(12f * scale), 9f, 18f);
            if (lFs != _lastLetterFs) { _lastLetterFs = lFs; _letterText.FontSize = lFs; }
            string lStr = string.IsNullOrEmpty(e.TargetLetter) ? "-" : ActionMetadataResolver.ToBoxedLetterGlyph(e.TargetLetter);
            _letterText.IsVisible = true;
            _letterText.TextColor = tintByThreat ? Vector4.One : _cfg.LetterBadgeTextColor;
            _letterText.Position = new Vector2(barX, MathF.Round(border + (hpAreaH - (lFs + 2f)) * 0.5f));
            _letterText.Size = new Vector2(letterW, lFs + 2f);
            if (!string.Equals(_lastLetterStr, lStr, StringComparison.Ordinal))
            {
                _lastLetterStr = lStr;
                _letterText.String = lStr;
            }

            _letterDivider.IsVisible = border > 0f;
            _letterDivider.Position = new Vector2(barX + letterW, border);
            _letterDivider.Size = new Vector2(border, hpAreaH);
            _letterDivider.Color = borderColor;

            barX += letterW + border;
            barW = MathF.Max(40f, barW - letterW - border);
        }
        else
        {
            _letterSlotBg.IsVisible = false;
            _letterText.IsVisible = false;
            _letterDivider.IsVisible = false;
        }

        // 3) HP bar + damage trail
        _hpBg.Position = new Vector2(barX, border);
        _hpBg.Size = new Vector2(barW, hpAreaH);
        _hpBg.Color = _cfg.BackgroundColor;

        bool showTrail = _cfg.ShowDamageTrail && e.TrailPct > e.HpPct + 0.004f;
        _damageTrail.IsVisible = showTrail;
        if (showTrail)
        {
            _damageTrail.Position = new Vector2(barX, border);
            _damageTrail.Size = new Vector2(MathF.Round(barW * Math.Clamp(e.TrailPct, 0f, 1f)), hpAreaH);
            _damageTrail.Color = _cfg.DamageTrailColor;
        }

        Vector4 fillColor = _cfg.DarkModeHealth
            ? _cfg.DarkHealthFillColor
            : (_cfg.BarColorMode == EnemyBarColorMode.ThreatColor ? threatColor : _cfg.HostileColor);

        float hpW = MathF.Round(barW * Math.Clamp(e.HpPct, 0f, 1f));
        _hpFill.IsVisible = hpW >= 1f;
        _hpFill.Position = new Vector2(barX, border);
        _hpFill.Size = new Vector2(hpW, hpAreaH);
        _hpFill.Color = fillColor;

        if (_cfg.ShowSelectedIndicator && e.IsSelectedTarget)
        {
            float sw = MathF.Max(2f, MathF.Round(2f * scale));
            _selectedStrip.IsVisible = true;
            _selectedStrip.Position = new Vector2(barX, border);
            _selectedStrip.Size = new Vector2(sw, hpAreaH);
            _selectedStrip.Color = _cfg.SelectedIndicatorColor;
        }
        else
        {
            _selectedStrip.IsVisible = false;
        }

        // 4) Name & HP text
        float padX = MathF.Round(5f * scale);
        uint nFs = (uint)Math.Clamp(MathF.Round(_cfg.NameFontSize * scale), 6f, 56f);
        uint hFs = (uint)Math.Clamp(MathF.Round(_cfg.HpFontSize * scale), 6f, 56f);
        FontType nFt = EnemyListConfig.ToFontType(_cfg.NameFont);
        FontType hFt = EnemyListConfig.ToFontType(_cfg.HpFont);

        if (nFt != _lastNameFt) { _lastNameFt = nFt; _nameText.FontType = nFt; }
        if (nFs != _lastNameFs) { _lastNameFs = nFs; _nameText.FontSize = nFs; }
        if (hFt != _lastHpFt) { _lastHpFt = hFt; _hpText.FontType = hFt; }
        if (hFs != _lastHpFs) { _lastHpFs = hFs; _hpText.FontSize = hFs; }

        string rawName = _cfg.MaxNameChars > 0 && e.Name.Length > _cfg.MaxNameChars
            ? e.Name[.._cfg.MaxNameChars]
            : e.Name;
        string prefix = string.Empty;
        if (_cfg.LetterStyle == EnemyLetterStyle.InlinePrefix && !string.IsNullOrEmpty(e.TargetLetter))
            prefix += $"{ActionMetadataResolver.ToBoxedLetterGlyph(e.TargetLetter)} ";
        if (_cfg.ShowFocusTag && e.IsFocusTarget)
            prefix += "[F] ";
        string dispName = prefix + rawName;

        string hpStr = FormatHpText(e);
        bool showHp = !string.IsNullOrEmpty(hpStr);
        float hpBoxW = showHp
            ? UiTextLayoutHelper.EstimateTextWidth(hpStr, hFs, 6f * scale, 26f * scale, barW * 0.52f)
            : 0f;
        float nameBoxW = MathF.Max(24f, barW - padX * 2f - (showHp ? hpBoxW + 2f : 0f));
        float textBoxH = MathF.Max(hpAreaH, MathF.Max(nFs, hFs) + 4f);
        float textY = MathF.Round(border + (hpAreaH - textBoxH) * 0.5f);

        Vector4 nameCol = (_cfg.ShowFocusTag && e.IsFocusTarget)
            ? _cfg.FocusTagColor
            : (_cfg.DarkModeHealth
                ? JobPalette.LiftForDarkBackground(_cfg.BarColorMode == EnemyBarColorMode.ThreatColor ? threatColor : _cfg.HostileColor, 0.24f)
                : _cfg.NameColor);

        _nameText.IsVisible = true;
        _nameText.TextColor = nameCol;
        _nameText.TextOutlineColor = _cfg.TextOutlineColor;
        _nameText.Position = new Vector2(barX + padX, textY);
        _nameText.Size = new Vector2(nameBoxW, textBoxH);
        if (!string.Equals(_lastNameStr, dispName, StringComparison.Ordinal))
        {
            _lastNameStr = dispName;
            _nameText.String = dispName;
        }

        if (showHp)
        {
            _hpText.IsVisible = true;
            _hpText.TextColor = _cfg.HpColor;
            _hpText.TextOutlineColor = _cfg.TextOutlineColor;
            _hpText.Position = new Vector2(barX + barW - hpBoxW - padX, textY);
            _hpText.Size = new Vector2(hpBoxW, textBoxH);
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

        // 5) High-readability enemy castbar (BelowBar or OutsideRight/OutsideLeft)
        float outsideCastShiftW = 0f;
        if (belowCast)
        {
            float cX = border + leftStripOffset;
            float inW = MathF.Max(40f, rowW - border * 2f - leftStripOffset);
            float divY = baseRowH - border;
            float castY = divY + castDivH;

            _castOuterBorder.IsVisible = false;

            _castDivider.IsVisible = true;
            _castDivider.Position = new Vector2(cX, divY);
            _castDivider.Size = new Vector2(inW, castDivH);
            _castDivider.Color = borderColor;

            RenderCastBarBody(e, cX, castY, inW, castH, scale, pulsePhase);
        }
        else if (outsideCast)
        {
            float cGap = MathF.Round(Math.Clamp(_cfg.CastBarOutsideGap, 0f, 20f) * scale);
            float cW = MathF.Max(80f, MathF.Round(Math.Clamp(_cfg.CastBarOutsideWidth, 80f, 280f) * scale));
            float cH = MathF.Max(14f, castH + border * 2f);
            float cX = _cfg.CastBarPlacement == EnemyCastBarPlacement.OutsideLeft ? (-cW - cGap) : (rowW + cGap);
            float cY = MathF.Round((baseRowH - cH) * 0.5f);
            outsideCastShiftW = cW + cGap;

            _castDivider.IsVisible = false;
            _castOuterBorder.IsVisible = true;
            _castOuterBorder.Position = new Vector2(cX, cY);
            _castOuterBorder.Size = new Vector2(cW, cH);
            _castOuterBorder.Color = e.CastInterruptible && _cfg.InterruptibleBorderAlert
                ? Vector4.Lerp(_cfg.InterruptibleCastColor, Vector4.One, pulsePhase * 0.45f)
                : _cfg.BorderColor;

            float inW = MathF.Max(40f, cW - border * 2f);
            float inH = MathF.Max(10f, cH - border * 2f);
            RenderCastBarBody(e, cX + border, cY + border, inW, inH, scale, pulsePhase);
        }
        else
        {
            _castOuterBorder.IsVisible = false;
            _castDivider.IsVisible = false;
            _castBg.IsVisible = false;
            _castFill.IsVisible = false;
            _castIcon.IsVisible = false;
            _castNameText.IsVisible = false;
            _castTimeText.IsVisible = false;
        }

        // 6) Status icons (own DoTs & key raid mitigations; shift outward when outside castbar shares the same side)
        float statusShift = outsideCast &&
            ((_cfg.CastBarPlacement == EnemyCastBarPlacement.OutsideRight && _cfg.StatusPosition == EnemyStatusPosition.RightOfBar) ||
             (_cfg.CastBarPlacement == EnemyCastBarPlacement.OutsideLeft && _cfg.StatusPosition == EnemyStatusPosition.LeftOfBar))
            ? outsideCastShiftW
            : 0f;
        collisionChanged |= UpdateStatusIcons(e, rowW, baseRowH, scale, disableCollision, statusShift);
        return collisionChanged;
    }

    private void RenderCastBarBody(
        EnemyEntrySnapshot e,
        float x,
        float y,
        float w,
        float h,
        float scale,
        float pulsePhase)
    {
        _castBg.IsVisible = true;
        _castBg.Position = new Vector2(x, y);
        _castBg.Size = new Vector2(w, h);
        _castBg.Color = _cfg.BackgroundColor;

        float fillX = x;
        float fillMaxW = w;
        if (_cfg.ShowCastIcon && e.CastIconId != 0 && h >= 10f)
        {
            if (_loadedCastIconId != e.CastIconId)
            {
                _loadedCastIconId = e.CastIconId;
                _castIcon.LoadIcon(e.CastIconId);
            }
            _castIcon.IsVisible = true;
            _castIcon.Position = new Vector2(x, y);
            _castIcon.Size = new Vector2(h, h);
            fillX = x + h + 1f;
            fillMaxW = MathF.Max(20f, w - h - 1f);
        }
        else
        {
            _castIcon.IsVisible = false;
        }

        Vector4 castCol = e.CastInterruptible
            ? Vector4.Lerp(_cfg.InterruptibleCastColor, Vector4.One, pulsePhase * 0.25f)
            : _cfg.CastBarColor;

        float cw = MathF.Round(fillMaxW * Math.Clamp(e.CastProgress, 0f, 1f));
        _castFill.IsVisible = cw >= 1f;
        _castFill.Position = new Vector2(fillX, y);
        _castFill.Size = new Vector2(cw, h);
        _castFill.Color = castCol;

        uint cFs = (uint)Math.Clamp(MathF.Round(_cfg.CastFontSize * scale), 6f, 44f);
        if (cFs != _lastCastFs)
        {
            _lastCastFs = cFs;
            _castNameText.FontSize = cFs;
            _castTimeText.FontSize = cFs;
        }

        float cTextH = MathF.Max(h, cFs + 2f);
        float cTextY = MathF.Round(y + (h - cTextH) * 0.5f);
        string cTime = e.CastRemaining.ToString("0.0", CultureInfo.InvariantCulture);
        float cTimeW = UiTextLayoutHelper.EstimateTextWidth(cTime, cFs, 4f * scale, 20f * scale, fillMaxW * 0.36f);
        float cNameW = MathF.Max(20f, fillMaxW - cTimeW - MathF.Round(8f * scale));

        string cName = e.CastInterruptible ? $"! {e.CastName}" : e.CastName;
        _castNameText.IsVisible = true;
        _castNameText.Position = new Vector2(fillX + MathF.Round(4f * scale), cTextY);
        _castNameText.Size = new Vector2(cNameW, cTextH);
        if (!string.Equals(_lastCastNameStr, cName, StringComparison.Ordinal))
        {
            _lastCastNameStr = cName;
            _castNameText.String = cName;
        }

        _castTimeText.IsVisible = true;
        _castTimeText.Position = new Vector2(fillX + fillMaxW - cTimeW - MathF.Round(4f * scale), cTextY);
        _castTimeText.Size = new Vector2(cTimeW, cTextH);
        if (!string.Equals(_lastCastTimeStr, cTime, StringComparison.Ordinal))
        {
            _lastCastTimeStr = cTime;
            _castTimeText.String = cTime;
        }
    }

    private void EnsureNativeThreatIcon(int enmityPct)
    {
        if (!_nativeThreatTexLoaded)
        {
            _nativeThreatTexLoaded = true;
            _lastThreatPartIdx = -1;
            _nativeThreatIcon.LoadTexture(NativeEnemyListTexPath, resolveTheme: false);
        }

        // Verified from ui/uld/enemylist.uld + enemylist_hr1.tex:
        // [0] (0,80) green circle (<50%)
        // [1] (24,80) yellow triangle (50..74%)
        // [2] (48,80) orange inverted triangle (75..99%)
        // [3] (72,80) red square (100% / aggro)
        int partIdx = enmityPct >= 100 ? 3 : (enmityPct >= 75 ? 2 : (enmityPct >= 50 ? 1 : 0));
        var actual = _nativeThreatIcon.ActualTextureSize;
        if (actual.X < 64f || actual.Y < 64f) return;

        if (partIdx == _lastThreatPartIdx && actual == _lastThreatTexSize)
            return;

        float sx = actual.X / 128f;
        float sy = actual.Y / 168f;
        _nativeThreatIcon.TextureCoordinates = new Vector2(MathF.Round(partIdx * 24f * sx), MathF.Round(80f * sy));
        _nativeThreatIcon.TextureSize = new Vector2(MathF.Round(24f * sx), MathF.Round(24f * sy));
        _lastThreatPartIdx = partIdx;
        _lastThreatTexSize = actual;
    }

    private Vector4 ResolveThreatColor(EnemyEntrySnapshot e)
    {
        if (e.IsTankRole && _cfg.InvertEnmityForTank)
            return e.EnmityPct >= 100 ? _cfg.TankSecureColor : _cfg.TankLostColor;

        if (e.EnmityPct >= 100) return _cfg.ThreatTopColor;
        if (e.EnmityPct >= 75) return _cfg.ThreatHighColor;
        if (e.EnmityPct >= 50) return _cfg.ThreatMidColor;
        return _cfg.ThreatLowColor;
    }

    private bool UpdateStatusIcons(
        EnemyEntrySnapshot e,
        float rowW,
        float baseRowH,
        float scale,
        bool disableCollision,
        float sideShift)
    {
        bool collisionChanged = false;
        float iconH = MathF.Max(14f, MathF.Round(_cfg.StatusIconSize * scale));
        float gap = MathF.Round(Math.Clamp(_cfg.StatusIconGap, 0f, 8f) * scale);
        float ib = MathF.Max(1f, MathF.Round(scale));
        int showCount = _cfg.ShowStatusIcons ? Math.Min(e.StatusCount, EnemyEntrySnapshot.MaxStatuses) : 0;

        bool wantIconCol = !disableCollision && _cfg.ShowStatusTooltips;
        bool isSquare = _cfg.StatusIconStyle == PartyStatusIconStyle.ElvSquareZoomCrop;

        for (int i = 0; i < EnemyEntrySnapshot.MaxStatuses; i++)
        {
            var slot = _statusSlots[i];
            if (wantIconCol != slot.LastCollision)
            {
                slot.LastCollision = wantIconCol;
                collisionChanged = true;
                if (wantIconCol)
                    slot.Icon.AddNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
                else
                    slot.Icon.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
            }

            if (i >= showCount)
            {
                if (_hoveredStatusIndex == i) HideStatusTooltip();
                slot.Glow.IsVisible = false;
                slot.Border.IsVisible = false;
                slot.Icon.IsVisible = false;
                slot.TimerText.IsVisible = false;
                slot.ActiveStatusId = 0;
                slot.TooltipBytes = null;
                continue;
            }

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

            float boxW = iconW + ib * 2f;
            float boxH = iconH + ib * 2f;
            float sx = _cfg.StatusPosition == EnemyStatusPosition.LeftOfBar
                ? MathF.Round(-sideShift - (i + 1) * (boxW + gap) - 2f * scale)
                : MathF.Round(rowW + sideShift + 3f * scale + i * (boxW + gap));
            float sy = MathF.Round((baseRowH - boxH) * 0.5f);

            bool showBorder = isSquare;
            slot.Border.IsVisible = showBorder;
            if (showBorder)
            {
                slot.Border.Position = new Vector2(sx, sy);
                slot.Border.Size = new Vector2(boxW, boxH);
                slot.Border.Color = _cfg.BorderColor;
            }

            if (st.IsRaidMit)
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
                    slot.Glow.Position = new Vector2(sx + ib - gpx, sy + ib - gpy);
                    slot.Glow.Size = new Vector2(iconW + gpx * 2f, iconH + gpy * 2f);
                    slot.Glow.Color = new Vector4(0.32f, 0.86f, 1.00f, 0.95f);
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
            slot.Icon.Position = new Vector2(sx + ib, sy + ib);
            slot.Icon.Size = new Vector2(iconW, iconH);

            bool changedTooltip = slot.ActiveStatusId != st.StatusId || !ReferenceEquals(slot.TooltipBytes, st.TooltipBytes);
            slot.ActiveStatusId = st.StatusId;
            slot.TooltipBytes = st.TooltipBytes;
            if (_hoveredStatusIndex == i)
            {
                if (!wantIconCol || slot.TooltipBytes == null || slot.TooltipBytes.Length <= 1)
                    HideStatusTooltip();
                else if (changedTooltip)
                    ShowStatusTooltip(slot);
            }

            if (_cfg.ShowStatusTimers && st.RemainingTime > 0.05f && st.RemainingTime < 3600f)
            {
                uint tFs = (uint)Math.Clamp(MathF.Round(9f * scale), 7f, 16f);
                if (tFs != slot.LastFs) { slot.LastFs = tFs; slot.TimerText.FontSize = tFs; }
                string tStr = FormatRemaining(st.RemainingTime);
                float timerW = MathF.Max(boxW + MathF.Round(6f * scale), tFs * 2.6f);
                slot.TimerText.IsVisible = true;
                slot.TimerText.Position = new Vector2(MathF.Round(sx + (boxW - timerW) * 0.5f), MathF.Round(sy + boxH - tFs - 1f));
                slot.TimerText.Size = new Vector2(timerW, tFs + 2f);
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
        }

        return collisionChanged;
    }

    public int CountStatusIconsInCollisionList(AtkUnitBase* addon)
    {
        if (addon == null || addon->CollisionNodeList == null || addon->CollisionNodeListCount == 0)
            return 0;

        int matched = 0;
        uint count = addon->CollisionNodeListCount;
        var list = addon->CollisionNodeList;
        for (int i = 0; i < EnemyEntrySnapshot.MaxStatuses; i++)
        {
            AtkResNode* iconRes = _statusSlots[i].Icon;
            if (iconRes == null) continue;
            for (uint j = 0; j < count; j++)
            {
                if (list[j] == iconRes)
                {
                    matched++;
                    break;
                }
            }
        }
        return matched;
    }

    private string FormatHpText(EnemyEntrySnapshot e)
    {
        if (_cfg.HpTextMode == EnemyHpTextMode.Hidden || e.MaxHp <= 1)
            return string.Empty;

        int pct = (int)MathF.Round(e.HpPct * 100f);
        return _cfg.HpTextMode switch
        {
            EnemyHpTextMode.AbbreviatedAndPercent => $"{Abbreviate(e.Hp)} | {pct}%",
            EnemyHpTextMode.CurrentOnly => Abbreviate(e.Hp),
            _ => $"{pct}%",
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

    private void AttachVisual(KamiToolKit.NodeBase node)
    {
        node.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        node.AttachNode(this, NodePosition.AsLastChild);
    }

    public void HideRow()
    {
        if (_hoveredStatusIndex >= 0) HideStatusTooltip();
        if (_isHovering) ClearMouseOver();
        _currentObject = null;
        IsVisible = false;
    }

    private void OnStatusMouseOver(int index)
    {
        if ((uint)index >= EnemyEntrySnapshot.MaxStatuses) return;
        _hoveredStatusIndex = index;

        if (_cfg.EnableMouseOverTarget && _currentObject != null)
        {
            var ts = TargetSystem.Instance();
            if (ts != null) ts->MouseOverTarget = _currentObject;
        }

        if (_cfg.ShowStatusTooltips)
            ShowStatusTooltip(_statusSlots[index]);
    }

    private void OnStatusMouseOut(int index)
    {
        if (_hoveredStatusIndex == index)
            HideStatusTooltip();
        if (!_isHovering)
            ClearMouseOver();
    }

    private void ShowStatusTooltip(StatusSlot slot)
    {
        if (slot.TooltipBytes == null || slot.TooltipBytes.Length <= 1) return;
        AtkResNode* iconRes = slot.Icon;
        if (iconRes == null) return;

        var mgr = RaptureAtkUnitManager.Instance();
        var addon = mgr != null ? mgr->GetAddonByNode(iconRes) : null;
        if (addon == null) return;

        var stage = AtkStage.Instance();
        if (stage == null) return;

        _activeTooltipAddonId = addon->Id;
        stage->TooltipManager.ShowTooltip(addon->Id, iconRes, slot.TooltipBytes);
    }

    private void HideStatusTooltip()
    {
        if (_activeTooltipAddonId != 0)
        {
            var stage = AtkStage.Instance();
            if (stage != null)
                stage->TooltipManager.HideTooltip(_activeTooltipAddonId, false);
            _activeTooltipAddonId = 0;
        }
        _hoveredStatusIndex = -1;
    }

    private void OnMouseDownEvent(AtkEventListener* thisPtr, AtkEventType eventType, int eventParam, AtkEvent* atkEvent, AtkEventData* atkEventData)
    {
        if (!_lastRowCollision || !_cfg.EnableInteraction || atkEventData == null) return;
        ref var data = ref *atkEventData;
        if (data.IsLeftClick)
        {
            TargetObject(_currentObject);
        }
        else if (data.IsRightClick)
        {
            _rightPressed = true;
            _rightDownPos = data.MousePosition;
        }
    }

    private void OnMouseUpEvent(AtkEventListener* thisPtr, AtkEventType eventType, int eventParam, AtkEvent* atkEvent, AtkEventData* atkEventData)
    {
        if (!_rightPressed) return;
        _rightPressed = false;
        if (!_lastRowCollision || !_cfg.EnableNativeContextMenu || atkEventData == null) return;
        ref var data = ref *atkEventData;
        if (Vector2.Distance(data.MousePosition, _rightDownPos) > 6f) return;

        var obj = _currentObject;
        if (obj == null) return;
        try
        {
            var hud = AgentHUD.Instance();
            if (hud != null) hud->OpenContextMenuFromTarget(obj);
        }
        catch (Exception ex)
        {
            _log.Warning($"[FElvUI] Enemy row context menu warning: {ex.Message}");
        }
    }

    private void OnMouseOverEvent(AtkEventListener* thisPtr, AtkEventType eventType, int eventParam, AtkEvent* atkEvent, AtkEventData* atkEventData)
    {
        _isHovering = true;
        if (!_cfg.EnableMouseOverTarget || _currentObject == null) return;
        var ts = TargetSystem.Instance();
        if (ts != null) ts->MouseOverTarget = _currentObject;
    }

    private void OnMouseOutEvent(AtkEventListener* thisPtr, AtkEventType eventType, int eventParam, AtkEvent* atkEvent, AtkEventData* atkEventData)
    {
        ClearMouseOver();
    }

    private void ClearMouseOver()
    {
        _isHovering = false;
        var ts = TargetSystem.Instance();
        if (ts != null && _currentObject != null && ts->MouseOverTarget == _currentObject)
            ts->MouseOverTarget = null;
    }

    private void TargetObject(GameObject* obj)
    {
        if (obj == null) return;
        try
        {
            var ts = TargetSystem.Instance();
            if (ts != null) ts->SetHardTarget(obj, false, false, 0);
        }
        catch (Exception ex)
        {
            _log.Warning($"[FElvUI] Enemy row SetHardTarget warning: {ex.Message}");
        }
    }

    protected override void Dispose(bool disposing, bool isNativeDestructor)
    {
        HideStatusTooltip();
        ClearMouseOver();
        base.Dispose(disposing, isNativeDestructor);
    }
}
