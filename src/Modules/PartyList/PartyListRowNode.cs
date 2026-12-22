using System;
using System.Globalization;
using System.Numerics;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.UnitFrames;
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

namespace FElvUI.Modules.PartyList;

/// <summary>
/// Single native party member row node containing:
/// left job icon + enmity rank/mini-bar, crisp HP bar + Overshield/EHP + damage trail + slim MP bar,
/// selected indicator strip, up to 6 prioritized status icons with timers/stacks/tooltips,
/// and native left-click / right-click / &lt;mo&gt; hover interaction.
/// </summary>
internal sealed unsafe class PartyListRowNode : KtkResNode
{
    private sealed class StatusSlot
    {
        public required TextureImageNode Glow;
        public required BackgroundImageNode Border;
        public required SimpleImageNode Icon;
        public required TextNode TimerText;
        public required TextNode StackText;

        public Texture* BoundGlowTex;
        public uint LoadedIconId;
        public uint CroppedIconId;
        public PartyStatusIconStyle LastStyle;
        public FontType LastTimerFont = FontType.MiedingerMed;
        public FontType LastStackFont = FontType.MiedingerMed;
        public AlignmentType LastStackAlign = AlignmentType.Right;
        public uint LastFs;
        public uint LastStackFs;
        public string LastTimer = string.Empty;
        public string LastStack = string.Empty;
        public uint ActiveStatusId;
        public byte[]? TooltipBytes;
        public bool LastCollision = true;
    }

    private readonly PartyListConfig _cfg;
    private readonly UiTextureLibrary _textures;
    private readonly Action<nint> _openPlayerMenu;
    private readonly IPluginLog _log;

    private readonly BackgroundImageNode _outerBorder;
    private readonly BackgroundImageNode _selectedStrip;
    private readonly BackgroundImageNode _leftSlotBg;
    private readonly SimpleImageNode     _jobIcon;
    private readonly BackgroundImageNode _enmityRankBg;
    private readonly TextNode            _enmityRankText;
    private readonly BackgroundImageNode _enmityBarBg;
    private readonly BackgroundImageNode _enmityBarFill;
    private readonly BackgroundImageNode _leftDivider;

    private readonly BackgroundImageNode _hpBg;
    private readonly BackgroundImageNode _damageTrail;
    private readonly TextureImageNode    _hpFill;
    private readonly BackgroundImageNode _shieldFill;
    private readonly BackgroundImageNode _shieldEdge;
    private readonly BackgroundImageNode _mpDivider;
    private readonly BackgroundImageNode _mpBg;
    private readonly TextureImageNode    _mpFill;
    private readonly BackgroundImageNode _castOuterBorder;
    private readonly BackgroundImageNode _castDivider;
    private readonly BackgroundImageNode _castBg;
    private readonly TextureImageNode    _castFill;
    private readonly SimpleImageNode     _castIcon;
    private readonly TextNode            _castNameText;
    private readonly TextNode            _castTimeText;
    private readonly TextNode            _nameText;
    private readonly TextNode            _hpText;

    private readonly StatusSlot[] _statusSlots = new StatusSlot[PartyMemberSnapshot.MaxStatuses];

    // State & dirty caches
    private GameObject* _currentObject;
    private bool _isLocalPlayer;
    private bool _isHovering;
    private bool _rightPressed;
    private Vector2 _rightDownPos;
    private bool _lastRowCollision;
    private int _hoveredStatusIndex = -1;
    private ushort _activeTooltipAddonId;

    private Texture* _boundHpTex;
    private Texture* _boundMpTex;
    private Texture* _boundCastTex;
    private uint _loadedCastIconId;
    private uint _loadedJobIconId;
    private uint _croppedJobIconId;
    private float _lastJobCrop = -1f;
    private float _lastJobAspect = -1f;

    private uint _lastNameFs;
    private FontType _lastNameFt;
    private string _lastNameStr = string.Empty;

    private uint _lastHpFs;
    private FontType _lastHpFt;
    private string _lastHpStr = string.Empty;

    private uint _lastEnmFs;
    private string _lastEnmStr = string.Empty;

    private uint _lastCastFs;
    private string _lastCastNameStr = string.Empty;
    private string _lastCastTimeStr = string.Empty;

    public PartyListRowNode(
        PartyListConfig cfg,
        UiTextureLibrary textures,
        Action<nint> openPlayerMenu,
        IPluginLog log)
    {
        _cfg = cfg;
        _textures = textures;
        _openPlayerMenu = openPlayerMenu;
        _log = log;
        IsVisible = false;

        _outerBorder = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = true };
        _outerBorder.AttachNode(this, NodePosition.AsLastChild);

        _leftSlotBg = new BackgroundImageNode { Color = cfg.BackgroundColor, IsVisible = true };
        _leftSlotBg.AttachNode(this, NodePosition.AsLastChild);

        _jobIcon = new SimpleImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false };
        _jobIcon.AttachNode(this, NodePosition.AsLastChild);

        _enmityRankBg = new BackgroundImageNode { Color = new Vector4(0.04f, 0.05f, 0.08f, 0.88f), IsVisible = false };
        _enmityRankBg.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        _enmityRankBg.AttachNode(this, NodePosition.AsLastChild);

        _lastEnmFs = 11;
        _enmityRankText = new TextNode
        {
            FontType = FontType.MiedingerMed,
            FontSize = _lastEnmFs,
            AlignmentType = AlignmentType.Center,
            TextFlags = TextFlags.Edge,
            TextColor = Vector4.One,
            TextOutlineColor = new Vector4(0f, 0f, 0f, 1.0f),
            IsVisible = false,
        };
        _enmityRankText.AttachNode(this, NodePosition.AsLastChild);

        _enmityBarBg = new BackgroundImageNode { Color = new Vector4(0.05f, 0.05f, 0.07f, 0.95f), IsVisible = false };
        _enmityBarBg.AttachNode(this, NodePosition.AsLastChild);

        _enmityBarFill = new BackgroundImageNode { Color = cfg.EnmityTopColor, IsVisible = false };
        _enmityBarFill.AttachNode(this, NodePosition.AsLastChild);

        _leftDivider = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
        _leftDivider.AttachNode(this, NodePosition.AsLastChild);

        _hpBg = new BackgroundImageNode { Color = cfg.BackgroundColor, IsVisible = true };
        _hpBg.AttachNode(this, NodePosition.AsLastChild);

        _damageTrail = new BackgroundImageNode { Color = cfg.DamageTrailColor, IsVisible = false };
        _damageTrail.AttachNode(this, NodePosition.AsLastChild);

        _hpFill = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, IsVisible = false };
        _hpFill.AttachNode(this, NodePosition.AsLastChild);

        _shieldFill = new BackgroundImageNode { Color = cfg.ShieldColor, IsVisible = false };
        _shieldFill.AttachNode(this, NodePosition.AsLastChild);

        _shieldEdge = new BackgroundImageNode { Color = cfg.ShieldEdgeColor, IsVisible = false };
        _shieldEdge.AttachNode(this, NodePosition.AsLastChild);

        _mpDivider = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
        _mpDivider.AttachNode(this, NodePosition.AsLastChild);

        _mpBg = new BackgroundImageNode { Color = cfg.BackgroundColor, IsVisible = false };
        _mpBg.AttachNode(this, NodePosition.AsLastChild);

        _mpFill = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, IsVisible = false };
        _mpFill.AttachNode(this, NodePosition.AsLastChild);

        // Collision-free teammate castbar nodes (shares bottom MP slot by default)
        _castOuterBorder = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
        _castOuterBorder.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        _castOuterBorder.AttachNode(this, NodePosition.AsLastChild);

        _castDivider = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
        _castDivider.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        _castDivider.AttachNode(this, NodePosition.AsLastChild);

        _castBg = new BackgroundImageNode { Color = cfg.BackgroundColor, IsVisible = false };
        _castBg.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        _castBg.AttachNode(this, NodePosition.AsLastChild);

        _castFill = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, IsVisible = false };
        _castFill.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        _castFill.AttachNode(this, NodePosition.AsLastChild);

        _castIcon = new SimpleImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false };
        _castIcon.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        _castIcon.AttachNode(this, NodePosition.AsLastChild);

        _lastCastFs = (uint)Math.Clamp(cfg.CastBarFontSize, 7, 16);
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
        _castNameText.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        _castNameText.AttachNode(this, NodePosition.AsLastChild);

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
        _castTimeText.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        _castTimeText.AttachNode(this, NodePosition.AsLastChild);

        _selectedStrip = new BackgroundImageNode { Color = cfg.SelectedIndicatorColor, IsVisible = false };
        _selectedStrip.AttachNode(this, NodePosition.AsLastChild);

        _lastNameFt = PartyListConfig.ToFontType(cfg.NameFont);
        _lastNameFs = (uint)Math.Clamp(cfg.NameFontSize, 8, 28);
        _nameText = new TextNode
        {
            FontType = _lastNameFt,
            FontSize = _lastNameFs,
            AlignmentType = AlignmentType.Left,
            TextFlags = TextFlags.Edge | TextFlags.Ellipsis,
            TextColor = Vector4.One,
            TextOutlineColor = new Vector4(0f, 0f, 0f, 0.95f),
            IsVisible = true,
        };
        _nameText.AttachNode(this, NodePosition.AsLastChild);

        _lastHpFt = PartyListConfig.ToFontType(cfg.HpFont);
        _lastHpFs = (uint)Math.Clamp(cfg.HpFontSize, 8, 28);
        _hpText = new TextNode
        {
            FontType = _lastHpFt,
            FontSize = _lastHpFs,
            AlignmentType = AlignmentType.Right,
            TextFlags = TextFlags.Edge,
            TextColor = Vector4.One,
            TextOutlineColor = new Vector4(0f, 0f, 0f, 0.95f),
            IsVisible = true,
        };
        _hpText.AttachNode(this, NodePosition.AsLastChild);

        for (int i = 0; i < PartyMemberSnapshot.MaxStatuses; i++)
        {
            var glowNode = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false };
            glowNode.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
            glowNode.AttachNode(this, NodePosition.AsLastChild);

            var borderNode = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
            borderNode.AttachNode(this, NodePosition.AsLastChild);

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
            timerNode.AttachNode(this, NodePosition.AsLastChild);

            var stackNode = new TextNode
            {
                FontType = FontType.MiedingerMed,
                FontSize = 8,
                AlignmentType = AlignmentType.Right,
                TextFlags = TextFlags.Edge,
                TextColor = new Vector4(1f, 0.92f, 0.45f, 1f),
                TextOutlineColor = new Vector4(0f, 0f, 0f, 0.98f),
                IsVisible = false,
            };
            stackNode.AttachNode(this, NodePosition.AsLastChild);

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
                StackText = stackNode,
            };
        }

        RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        AddEvent(AtkEventType.MouseDown, OnMouseDownEvent);
        AddEvent(AtkEventType.MouseUp, OnMouseUpEvent);
        AddEvent(AtkEventType.MouseOver, OnMouseOverEvent);
        AddEvent(AtkEventType.MouseOut, OnMouseOutEvent);
    }

    public bool UpdateRow(PartyMemberSnapshot m, Vector2 pos, float scale, bool disableCollision)
    {
        bool collisionChanged = false;
        Position = pos;
        IsVisible = true;

        _currentObject = m.ObjectPtr;
        _isLocalPlayer = m.IsLocalPlayer;

        bool wantRowCol = !disableCollision && _cfg.EnableInteraction && m.ObjectPtr != null;
        if (wantRowCol != _lastRowCollision)
        {
            _lastRowCollision = wantRowCol;
            collisionChanged = true;
            if (wantRowCol)
                AddNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
            else
                RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        }

        Alpha = m.IsInZone ? 1f : Math.Clamp(_cfg.OutOfZoneAlpha, 0.25f, 1f);

        EnsureTexturesBound();

        float border = MathF.Round(Math.Clamp(_cfg.BorderThickness, 0f, 3f) * scale);
        float rowW = MathF.Max(90f, MathF.Round(_cfg.RowWidth * scale));
        float rowH = MathF.Max(18f, MathF.Round(_cfg.RowHeight * scale));
        Size = new Vector2(rowW, rowH);

        // Border alert priority: Dispellable (if enabled) > WalkingDead > Invuln > Low HP > Default
        Vector4 borderColor = _cfg.BorderColor;
        if (m.InvulnKind == InvulnAlertKind.WalkingDead && _cfg.EnableInvulnHighlight)
            borderColor = _cfg.WalkingDeadBorderColor;
        else if (m.HasDispellableDebuff && _cfg.EnableDispellableRowHighlight)
            borderColor = _cfg.DispellableHighlightColor;
        else if (m.InvulnKind == InvulnAlertKind.Invuln && _cfg.EnableInvulnHighlight)
            borderColor = _cfg.InvulnBorderColor;
        else if (_cfg.EnableLowHpAlert && m.IsInZone && !m.IsDead && m.HpPct * 100f <= _cfg.LowHpThresholdPct)
            borderColor = _cfg.LowHpBorderColor;

        _outerBorder.Position = Vector2.Zero;
        _outerBorder.Size = new Vector2(rowW, rowH);
        _outerBorder.Color = borderColor;

        float innerH = MathF.Max(10f, rowH - border * 2f);
        float barX = border;
        float barW = MathF.Max(40f, rowW - border * 2f);

        // Left compact slot: Job icon + Enmity rank + mini enmity bar
        bool hasLeftSlot = _cfg.ShowJobIcon || _cfg.ShowEnmityRank || _cfg.ShowEnmityBar;
        if (hasLeftSlot)
        {
            float slotW = MathF.Max(innerH, MathF.Round(24f * scale));
            _leftSlotBg.IsVisible = true;
            _leftSlotBg.Position = new Vector2(border, border);
            _leftSlotBg.Size = new Vector2(slotW, innerH);
            _leftSlotBg.Color = _cfg.BackgroundColor;

            _leftDivider.IsVisible = border > 0f;
            _leftDivider.Position = new Vector2(border + slotW, border);
            _leftDivider.Size = new Vector2(border, innerH);
            _leftDivider.Color = borderColor;

            float enmBarH = _cfg.ShowEnmityBar ? MathF.Max(2f, MathF.Round(3f * scale)) : 0f;
            float iconAreaH = MathF.Max(8f, innerH - enmBarH);

            if (_cfg.ShowJobIcon && m.JobId > 0)
            {
                bool isGlowing = _cfg.JobIconStyle == JobIconStyle.GlowingTransparent;
                uint iconId = JobPalette.GetJobIconId(m.JobId, _cfg.JobIconStyle);
                _jobIcon.IsVisible = true;
                if (isGlowing)
                {
                    float side = MathF.Min(slotW, iconAreaH);
                    _jobIcon.Position = new Vector2(MathF.Round(border + (slotW - side) * 0.5f), MathF.Round(border + (iconAreaH - side) * 0.5f));
                    _jobIcon.Size = new Vector2(side, side);
                }
                else
                {
                    _jobIcon.Position = new Vector2(border, border);
                    _jobIcon.Size = new Vector2(slotW, iconAreaH);
                }
                _jobIcon.Color = m.IsDead ? new Vector4(0.55f, 0.55f, 0.58f, 0.85f) : Vector4.One;

                if (_loadedJobIconId != iconId)
                {
                    _loadedJobIconId = iconId;
                    _croppedJobIconId = 0;
                    _jobIcon.LoadIcon(iconId);
                }

                if (isGlowing)
                {
                    if (_croppedJobIconId != iconId || _lastJobCrop != 0f)
                    {
                        var actual = _jobIcon.ActualTextureSize;
                        if (actual.X >= 8f && actual.Y >= 8f)
                        {
                            _jobIcon.TextureCoordinates = Vector2.Zero;
                            _jobIcon.TextureSize = actual;
                            _croppedJobIconId = iconId;
                            _lastJobCrop = 0f;
                            _lastJobAspect = 1f;
                        }
                    }
                }
                else
                {
                    float crop = Math.Clamp(_cfg.JobIconCrop, 0f, 0.18f);
                    float boxAspect = slotW / MathF.Max(1f, iconAreaH);
                    if (_croppedJobIconId != iconId || MathF.Abs(crop - _lastJobCrop) > 0.001f || MathF.Abs(boxAspect - _lastJobAspect) > 0.005f)
                    {
                        var actual = _jobIcon.ActualTextureSize;
                        if (actual.X >= 8f && actual.Y >= 8f)
                        {
                            float baseW = actual.X * (1f - crop * 2f);
                            float baseH = actual.Y * (1f - crop * 2f);
                            float visW = baseW;
                            float visH = baseH;
                            float texAspect = baseW / MathF.Max(1f, baseH);
                            if (boxAspect > texAspect)
                                visH = baseW / boxAspect;
                            else if (boxAspect < texAspect)
                                visW = baseH * boxAspect;

                            float u = MathF.Round((actual.X - visW) * 0.5f);
                            float v = MathF.Round((actual.Y - visH) * 0.5f);
                            _jobIcon.TextureCoordinates = new Vector2(u, v);
                            _jobIcon.TextureSize = new Vector2(MathF.Max(1f, MathF.Round(visW)), MathF.Max(1f, MathF.Round(visH)));
                            _croppedJobIconId = iconId;
                            _lastJobCrop = crop;
                            _lastJobAspect = boxAspect;
                        }
                    }
                }
            }
            else
            {
                _jobIcon.IsVisible = false;
            }

            if (_cfg.ShowEnmityRank && m.EnmityRank > 0)
            {
                uint eFs = (uint)Math.Clamp(MathF.Round(11f * scale), 9f, 18f);
                if (eFs != _lastEnmFs) { _lastEnmFs = eFs; _enmityRankText.FontSize = eFs; }
                string rankStr = m.EnmityRank == 1 ? "A" : m.EnmityRank.ToString(CultureInfo.InvariantCulture);

                float badgeW = MathF.Max(MathF.Round(eFs * 1.05f), MathF.Round(11f * scale));
                float badgeH = MathF.Max(MathF.Round(eFs * 1.05f), MathF.Round(11f * scale));
                _enmityRankBg.IsVisible = true;
                _enmityRankBg.Position = new Vector2(border, border);
                _enmityRankBg.Size = new Vector2(badgeW, badgeH);
                _enmityRankBg.Color = new Vector4(0.04f, 0.05f, 0.08f, 0.88f);

                _enmityRankText.IsVisible = true;
                _enmityRankText.TextColor = m.EnmityRank == 1
                    ? _cfg.EnmityTopColor
                    : (m.EnmityRank == 2 ? _cfg.EnmitySecondColor : _cfg.EnmityOtherColor);
                _enmityRankText.Position = new Vector2(border, border - MathF.Round(1f * scale));
                _enmityRankText.Size = new Vector2(badgeW, badgeH + MathF.Round(2f * scale));
                if (!string.Equals(_lastEnmStr, rankStr, StringComparison.Ordinal))
                {
                    _lastEnmStr = rankStr;
                    _enmityRankText.String = rankStr;
                }
            }
            else
            {
                _enmityRankBg.IsVisible = false;
                _enmityRankText.IsVisible = false;
            }

            if (_cfg.ShowEnmityBar && m.EnmityRank > 0 && enmBarH > 0f)
            {
                float ebY = border + innerH - enmBarH;
                _enmityBarBg.IsVisible = true;
                _enmityBarBg.Position = new Vector2(border, ebY);
                _enmityBarBg.Size = new Vector2(slotW, enmBarH);

                float ebW = MathF.Round(slotW * Math.Clamp(m.EnmityPct, 0f, 1f));
                _enmityBarFill.IsVisible = ebW >= 1f;
                _enmityBarFill.Position = new Vector2(border, ebY);
                _enmityBarFill.Size = new Vector2(ebW, enmBarH);
                _enmityBarFill.Color = m.EnmityRank == 1
                    ? _cfg.EnmityTopColor
                    : (m.EnmityRank == 2 ? _cfg.EnmitySecondColor : _cfg.EnmityOtherColor);
            }
            else
            {
                _enmityBarBg.IsVisible = false;
                _enmityBarFill.IsVisible = false;
            }

            barX = border + slotW + border;
            barW = MathF.Max(40f, rowW - slotW - border * 3f);
        }
        else
        {
            _leftSlotBg.IsVisible = false;
            _leftDivider.IsVisible = false;
            _jobIcon.IsVisible = false;
            _enmityRankBg.IsVisible = false;
            _enmityRankText.IsVisible = false;
            _enmityBarBg.IsVisible = false;
            _enmityBarFill.IsVisible = false;
        }

        // HP bar + slim MP bar / shared bottom castbar (zero row height jumping)
        bool showCast = _cfg.ShowCastBar && m.IsCasting;
        bool replaceMpSlot = showCast && _cfg.CastBarStyle == PartyCastBarStyle.ReplaceMpBarBottom;
        bool minimalOverlay = showCast && _cfg.CastBarStyle == PartyCastBarStyle.MinimalOverlay;
        bool outsideCast = showCast && (_cfg.CastBarStyle == PartyCastBarStyle.OutsideLeft || _cfg.CastBarStyle == PartyCastBarStyle.OutsideRight);

        float bottomH;
        float bottomDivH;
        if (replaceMpSlot)
        {
            bottomDivH = MathF.Max(1f, border);
            float desiredCastH = MathF.Max(8f, MathF.Round(Math.Clamp(_cfg.CastBarHeight, 6f, 18f) * scale));
            bottomH = MathF.Min(desiredCastH, MathF.Max(8f, MathF.Floor((innerH - bottomDivH) * 0.48f)));
        }
        else if (minimalOverlay)
        {
            bottomDivH = MathF.Max(1f, border);
            bottomH = MathF.Max(3f, MathF.Round(Math.Clamp(_cfg.MpBarHeight + 1f, 3f, 6f) * scale));
        }
        else
        {
            bottomH = m.ShowMp ? MathF.Max(2f, MathF.Round(Math.Clamp(_cfg.MpBarHeight, 2f, 8f) * scale)) : 0f;
            bottomDivH = m.ShowMp ? MathF.Max(1f, border) : 0f;
        }
        float hpH = MathF.Max(8f, innerH - bottomH - bottomDivH);

        _hpBg.Position = new Vector2(barX, border);
        _hpBg.Size = new Vector2(barW, hpH);
        _hpBg.Color = _cfg.BackgroundColor;

        // Delayed damage trail
        bool showTrail = _cfg.ShowDamageTrail && !m.IsDead && m.TrailPct > m.HpPct + 0.004f;
        _damageTrail.IsVisible = showTrail;
        if (showTrail)
        {
            _damageTrail.Position = new Vector2(barX, border);
            _damageTrail.Size = new Vector2(MathF.Round(barW * Math.Clamp(m.TrailPct, 0f, 1f)), hpH);
            _damageTrail.Color = _cfg.DamageTrailColor;
        }

        // HP Fill (Raised = teal highlight, Dead = muted gray, DarkMode = charcoal, else JobColor/Custom)
        Vector4 fillColor;
        if (m.IsDead)
            fillColor = m.IsRaised ? _cfg.RaisedColor : _cfg.DeadColor;
        else if (_cfg.DarkModeHealth)
            fillColor = _cfg.DarkHealthFillColor;
        else
            fillColor = _cfg.UseJobColors ? JobPalette.GetJobColor(m.JobId) : _cfg.CustomHpColor;

        float hpW = m.IsDead && m.IsRaised ? barW : MathF.Round(barW * Math.Clamp(m.HpPct, 0f, 1f));
        _hpFill.IsVisible = hpW >= 1f;
        _hpFill.Position = new Vector2(barX, border);
        _hpFill.Size = new Vector2(hpW, hpH);
        _hpFill.Color = fillColor;

        // Overshield + EHP shield
        bool showShield = _cfg.ShowShieldBar && !m.IsDead && m.ShieldPct > 0.005f;
        _shieldFill.IsVisible = showShield;
        _shieldEdge.IsVisible = showShield;
        if (showShield)
        {
            float sW = MathF.Max(2f, MathF.Round(barW * Math.Clamp(m.ShieldPct, 0f, 1f)));
            bool isOvershield = (m.HpPct + m.ShieldPct) > 0.995f;
            float sX = isOvershield ? (barX + barW - sW) : (barX + MathF.Min(hpW, barW - sW));

            _shieldFill.Position = new Vector2(sX, border);
            _shieldFill.Size = new Vector2(sW, hpH);
            _shieldFill.Color = _cfg.ShieldColor;

            float edgeX = isOvershield ? sX : MathF.Min(barX + barW - 1f, sX + sW - 1f);
            _shieldEdge.Position = new Vector2(edgeX, border);
            _shieldEdge.Size = new Vector2(MathF.Max(1f, MathF.Round(scale)), hpH);
            _shieldEdge.Color = _cfg.ShieldEdgeColor;
        }

        // Slim MP bar OR teammate castbar sharing the bottom slot
        Vector4 castColor = ResolveCastColor(m.CastKind);
        string castDisplay = (m.CastKind == PartyCastKind.Raise && _cfg.CastBarShowRaiseTarget && !string.IsNullOrEmpty(m.CastTargetName))
            ? $"{m.CastName} → {m.CastTargetName}"
            : m.CastName;

        float outsideShiftW = 0f;
        if (replaceMpSlot || minimalOverlay)
        {
            // Cover/replace the MP bar whenever casting (regardless of ShowMp)
            _mpDivider.IsVisible = false;
            _mpBg.IsVisible = false;
            _mpFill.IsVisible = false;
            _castOuterBorder.IsVisible = false;

            float divY = border + hpH;
            float cY = divY + bottomDivH;

            _castDivider.IsVisible = true;
            _castDivider.Position = new Vector2(barX, divY);
            _castDivider.Size = new Vector2(barW, bottomDivH);
            _castDivider.Color = borderColor;

            _castBg.IsVisible = true;
            _castBg.Position = new Vector2(barX, cY);
            _castBg.Size = new Vector2(barW, bottomH);
            _castBg.Color = _cfg.BackgroundColor;

            float cFillX = barX;
            float cFillMaxW = barW;
            if (replaceMpSlot && _cfg.CastBarShowIcon && m.CastIconId != 0 && bottomH >= 8f)
            {
                if (_loadedCastIconId != m.CastIconId)
                {
                    _loadedCastIconId = m.CastIconId;
                    _castIcon.LoadIcon(m.CastIconId);
                }
                _castIcon.IsVisible = true;
                _castIcon.Position = new Vector2(barX, cY);
                _castIcon.Size = new Vector2(bottomH, bottomH);
                cFillX = barX + bottomH + 1f;
                cFillMaxW = MathF.Max(16f, barW - bottomH - 1f);
            }
            else
            {
                _castIcon.IsVisible = false;
            }

            float cW = MathF.Round(cFillMaxW * Math.Clamp(m.CastProgress, 0f, 1f));
            _castFill.IsVisible = cW >= 1f;
            _castFill.Position = new Vector2(cFillX, cY);
            _castFill.Size = new Vector2(cW, bottomH);
            _castFill.Color = castColor;

            if (replaceMpSlot)
            {
                uint cFs = (uint)Math.Clamp(MathF.Round(_cfg.CastBarFontSize * scale), 6f, 44f);
                if (cFs != _lastCastFs)
                {
                    _lastCastFs = cFs;
                    _castNameText.FontSize = cFs;
                    _castTimeText.FontSize = cFs;
                }
                float cTextH = MathF.Max(bottomH, cFs + 2f);
                float cTextY = MathF.Round(cY + (bottomH - cTextH) * 0.5f);
                string tStr = _cfg.CastBarShowTime ? m.CastRemaining.ToString("0.0", CultureInfo.InvariantCulture) : string.Empty;
                float cTimeW = _cfg.CastBarShowTime ? UiTextLayoutHelper.EstimateTextWidth(tStr, cFs, 4f * scale, 18f * scale, cFillMaxW * 0.36f) : 0f;
                float cNameW = MathF.Max(16f, cFillMaxW - cTimeW - MathF.Round(6f * scale));

                _castNameText.IsVisible = true;
                _castNameText.Position = new Vector2(cFillX + MathF.Round(3f * scale), cTextY);
                _castNameText.Size = new Vector2(cNameW, cTextH);
                if (!string.Equals(_lastCastNameStr, castDisplay, StringComparison.Ordinal))
                {
                    _lastCastNameStr = castDisplay;
                    _castNameText.String = castDisplay;
                }

                if (_cfg.CastBarShowTime)
                {
                    _castTimeText.IsVisible = true;
                    _castTimeText.Position = new Vector2(cFillX + cFillMaxW - cTimeW - MathF.Round(2f * scale), cTextY);
                    _castTimeText.Size = new Vector2(cTimeW, cTextH);
                    if (!string.Equals(_lastCastTimeStr, tStr, StringComparison.Ordinal))
                    {
                        _lastCastTimeStr = tStr;
                        _castTimeText.String = tStr;
                    }
                }
                else
                {
                    _castTimeText.IsVisible = false;
                }
            }
            else
            {
                _castNameText.IsVisible = false;
                _castTimeText.IsVisible = false;
            }
        }
        else
        {
            // Normal slim MP bar
            if (m.ShowMp)
            {
                float divY = border + hpH;
                float mpY = divY + bottomDivH;
                _mpDivider.IsVisible = true;
                _mpDivider.Position = new Vector2(barX, divY);
                _mpDivider.Size = new Vector2(barW, bottomDivH);
                _mpDivider.Color = borderColor;

                _mpBg.IsVisible = true;
                _mpBg.Position = new Vector2(barX, mpY);
                _mpBg.Size = new Vector2(barW, bottomH);
                _mpBg.Color = _cfg.BackgroundColor;

                float mpW = MathF.Round(barW * Math.Clamp(m.MpPct, 0f, 1f));
                _mpFill.IsVisible = mpW >= 1f;
                _mpFill.Position = new Vector2(barX, mpY);
                _mpFill.Size = new Vector2(mpW, bottomH);
                _mpFill.Color = _cfg.MpColor;
            }
            else
            {
                _mpDivider.IsVisible = false;
                _mpBg.IsVisible = false;
                _mpFill.IsVisible = false;
            }

            if (outsideCast)
            {
                float cGap = MathF.Round(Math.Clamp(_cfg.CastBarOutsideGap, 0f, 20f) * scale);
                float cW = MathF.Max(60f, MathF.Round(Math.Clamp(_cfg.CastBarOutsideWidth, 60f, 240f) * scale));
                float cH = MathF.Min(rowH, MathF.Max(12f, MathF.Round((_cfg.CastBarHeight + 4f) * scale) + border * 2f));
                float cX = _cfg.CastBarStyle == PartyCastBarStyle.OutsideLeft ? (-cW - cGap) : (rowW + cGap);
                float cY = MathF.Round((rowH - cH) * 0.5f);
                outsideShiftW = cW + cGap;

                _castOuterBorder.IsVisible = true;
                _castOuterBorder.Position = new Vector2(cX, cY);
                _castOuterBorder.Size = new Vector2(cW, cH);
                _castOuterBorder.Color = borderColor;

                _castDivider.IsVisible = false;

                float inX = cX + border;
                float inY = cY + border;
                float inW = MathF.Max(20f, cW - border * 2f);
                float inH = MathF.Max(6f, cH - border * 2f);

                _castBg.IsVisible = true;
                _castBg.Position = new Vector2(inX, inY);
                _castBg.Size = new Vector2(inW, inH);
                _castBg.Color = _cfg.BackgroundColor;

                float fillX = inX;
                float fillMaxW = inW;
                if (_cfg.CastBarShowIcon && m.CastIconId != 0)
                {
                    if (_loadedCastIconId != m.CastIconId)
                    {
                        _loadedCastIconId = m.CastIconId;
                        _castIcon.LoadIcon(m.CastIconId);
                    }
                    _castIcon.IsVisible = true;
                    _castIcon.Position = new Vector2(inX, inY);
                    _castIcon.Size = new Vector2(inH, inH);
                    fillX = inX + inH + 1f;
                    fillMaxW = MathF.Max(16f, inW - inH - 1f);
                }
                else
                {
                    _castIcon.IsVisible = false;
                }

                float fillW = MathF.Round(fillMaxW * Math.Clamp(m.CastProgress, 0f, 1f));
                _castFill.IsVisible = fillW >= 1f;
                _castFill.Position = new Vector2(fillX, inY);
                _castFill.Size = new Vector2(fillW, inH);
                _castFill.Color = castColor;

                uint cFs = (uint)Math.Clamp(MathF.Round(_cfg.CastBarFontSize * scale), 6f, 44f);
                if (cFs != _lastCastFs)
                {
                    _lastCastFs = cFs;
                    _castNameText.FontSize = cFs;
                    _castTimeText.FontSize = cFs;
                }
                float cTextH = MathF.Max(inH, cFs + 2f);
                float cTextY = MathF.Round(inY + (inH - cTextH) * 0.5f);
                string tStr = _cfg.CastBarShowTime ? m.CastRemaining.ToString("0.0", CultureInfo.InvariantCulture) : string.Empty;
                float cTimeW = _cfg.CastBarShowTime ? UiTextLayoutHelper.EstimateTextWidth(tStr, cFs, 4f * scale, 18f * scale, fillMaxW * 0.36f) : 0f;
                float cNameW = MathF.Max(16f, fillMaxW - cTimeW - MathF.Round(6f * scale));

                _castNameText.IsVisible = true;
                _castNameText.Position = new Vector2(fillX + MathF.Round(3f * scale), cTextY);
                _castNameText.Size = new Vector2(cNameW, cTextH);
                if (!string.Equals(_lastCastNameStr, castDisplay, StringComparison.Ordinal))
                {
                    _lastCastNameStr = castDisplay;
                    _castNameText.String = castDisplay;
                }

                if (_cfg.CastBarShowTime)
                {
                    _castTimeText.IsVisible = true;
                    _castTimeText.Position = new Vector2(fillX + fillMaxW - cTimeW - MathF.Round(2f * scale), cTextY);
                    _castTimeText.Size = new Vector2(cTimeW, cTextH);
                    if (!string.Equals(_lastCastTimeStr, tStr, StringComparison.Ordinal))
                    {
                        _lastCastTimeStr = tStr;
                        _castTimeText.String = tStr;
                    }
                }
                else
                {
                    _castTimeText.IsVisible = false;
                }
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
        }

        // Selected target left accent strip
        if (_cfg.ShowSelectedIndicator && m.IsSelectedTarget)
        {
            float sw = MathF.Max(2f, MathF.Round(2f * scale));
            _selectedStrip.IsVisible = true;
            _selectedStrip.Position = new Vector2(barX, border);
            _selectedStrip.Size = new Vector2(sw, innerH);
            _selectedStrip.Color = _cfg.SelectedIndicatorColor;
        }
        else
        {
            _selectedStrip.IsVisible = false;
        }

        // Name & HP Text
        float padX = MathF.Round(5f * scale);
        uint nFs = (uint)Math.Clamp(MathF.Round(_cfg.NameFontSize * scale), 6f, 56f);
        uint hFs = (uint)Math.Clamp(MathF.Round(_cfg.HpFontSize * scale), 6f, 56f);
        FontType nFt = PartyListConfig.ToFontType(_cfg.NameFont);
        FontType hFt = PartyListConfig.ToFontType(_cfg.HpFont);

        if (nFt != _lastNameFt) { _lastNameFt = nFt; _nameText.FontType = nFt; }
        if (nFs != _lastNameFs) { _lastNameFs = nFs; _nameText.FontSize = nFs; }

        if (hFt != _lastHpFt) { _lastHpFt = hFt; _hpText.FontType = hFt; }
        if (hFs != _lastHpFs) { _lastHpFs = hFs; _hpText.FontSize = hFs; }

        string dispName = minimalOverlay
            ? (_cfg.CastBarShowTime ? $"{castDisplay} ({m.CastRemaining:0.0})" : castDisplay)
            : (_cfg.MaxNameChars > 0 && m.Name.Length > _cfg.MaxNameChars ? m.Name[.._cfg.MaxNameChars] : m.Name);

        string hpStr = FormatHpText(m);
        bool showHp = !string.IsNullOrEmpty(hpStr);
        float hpBoxW = showHp
            ? UiTextLayoutHelper.EstimateTextWidth(hpStr, hFs, 8f * scale, 30f * scale, barW * 0.58f)
            : 0f;
        float nameBoxW = MathF.Max(24f, barW - padX * 2f - (showHp ? hpBoxW + 2f : 0f));
        float textBoxH = MathF.Max(hpH, MathF.Max(nFs, hFs) + 4f);
        float textY = MathF.Round(border + (hpH - textBoxH) * 0.5f);

        _nameText.IsVisible = true;
        _nameText.TextColor = minimalOverlay
            ? JobPalette.LiftForDarkBackground(castColor, 0.25f)
            : ((_cfg.DarkModeHealth && !m.IsDead && m.JobId > 0)
                ? JobPalette.GetReadableNameColor(m.JobId)
                : _cfg.NameColor);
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

        // Status icons (up to 6 prioritized slots; shift outward if outside castbar shares the same side)
        float statusSideShift = outsideCast &&
            ((_cfg.CastBarStyle == PartyCastBarStyle.OutsideRight && _cfg.StatusPosition == PartyStatusPosition.RightOfBar) ||
             (_cfg.CastBarStyle == PartyCastBarStyle.OutsideLeft && _cfg.StatusPosition == PartyStatusPosition.LeftOfBar))
            ? outsideShiftW
            : 0f;
        collisionChanged |= UpdateStatusIcons(m, rowW, rowH, border, scale, disableCollision, statusSideShift);
        return collisionChanged;
    }

    private Vector4 ResolveCastColor(PartyCastKind kind) => kind switch
    {
        PartyCastKind.Raise => _cfg.CastBarRaiseColor,
        PartyCastKind.LimitBreak => _cfg.CastBarLimitBreakColor,
        PartyCastKind.HealOrSupport => _cfg.CastBarHealColor,
        _ => _cfg.CastBarNormalColor,
    };

    private bool UpdateStatusIcons(
        PartyMemberSnapshot m,
        float rowW,
        float rowH,
        float border,
        float scale,
        bool disableCollision,
        float sideShift)
    {
        bool collisionChanged = false;
        float iconH = MathF.Max(14f, MathF.Round(_cfg.StatusIconSize * scale));
        float gap = MathF.Round(Math.Clamp(_cfg.StatusIconGap, 0f, 8f) * scale);
        float ib = MathF.Max(1f, MathF.Round(scale));
        int showCount = _cfg.ShowStatusIcons ? Math.Min(m.StatusCount, PartyMemberSnapshot.MaxStatuses) : 0;

        bool wantIconCol = !disableCollision && _cfg.ShowStatusTooltips;
        bool isSquare = _cfg.StatusIconStyle == PartyStatusIconStyle.ElvSquareZoomCrop;

        for (int i = 0; i < PartyMemberSnapshot.MaxStatuses; i++)
        {
            var slot = _statusSlots[i];

            // Keep HasCollision consistent even while hidden so FFXIV CollisionNodeList never drops slots.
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
                if (_hoveredStatusIndex == i)
                    HideStatusTooltip();
                slot.Glow.IsVisible = false;
                slot.Border.IsVisible = false;
                slot.Icon.IsVisible = false;
                slot.TimerText.IsVisible = false;
                slot.StackText.IsVisible = false;
                slot.ActiveStatusId = 0;
                slot.TooltipBytes = null;
                continue;
            }

            ref var st = ref m.Statuses[i];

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
                    float u = MathF.Round((actual.X - side) * 0.5f);
                    float v = MathF.Round((actual.Y - side) * 0.5f);
                    slot.Icon.TextureCoordinates = new Vector2(u, v);
                    slot.Icon.TextureSize = new Vector2(side, side);
                    slot.CroppedIconId = st.IconId;
                    slot.LastStyle = _cfg.StatusIconStyle;
                }
            }
            else
            {
                float aspect = (actual.X >= 8f && actual.Y >= 8f)
                    ? Math.Clamp(actual.X / actual.Y, 0.55f, 1.25f)
                    : 0.75f;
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
            float sx, sy;

            switch (_cfg.StatusPosition)
            {
                case PartyStatusPosition.LeftOfBar:
                    sx = MathF.Round(-sideShift - (i + 1) * (boxW + gap) - 2f * scale);
                    sy = MathF.Round((rowH - boxH) * 0.5f);
                    break;
                case PartyStatusPosition.InsideBottomRight:
                    sx = MathF.Round(rowW - border - (i + 1) * (boxW + gap));
                    sy = MathF.Round(rowH - boxH - 1f);
                    break;
                default: // RightOfBar
                    sx = MathF.Round(rowW + sideShift + 3f * scale + i * (boxW + gap));
                    sy = MathF.Round((rowH - boxH) * 0.5f);
                    break;
            }

            // Never show a solid rectangular backing behind 3:4 shield icons.
            // Render exact shield-contour (or rounded-square) glowing outlines for special statuses instead.
            slot.Border.IsVisible = isSquare;
            if (isSquare)
            {
                slot.Border.Position = new Vector2(sx, sy);
                slot.Border.Size = new Vector2(boxW, boxH);
                slot.Border.Color = _cfg.BorderColor;
            }

            bool isSpecial = st.CanDispel || st.IsInvulnOrRaise || st.Category == 2;
            if (isSpecial)
            {
                Texture* targetGlow = isSquare
                    ? _textures.SquareGlowTexture
                    : (st.Category == 2 ? _textures.ShieldGlowDownTexture : _textures.ShieldGlowUpTexture);
                if (targetGlow != null)
                {
                    if (slot.BoundGlowTex != targetGlow)
                    {
                        slot.Glow.SetTexture(targetGlow);
                        slot.BoundGlowTex = targetGlow;
                    }
                    Vector4 glowCol = st.CanDispel
                        ? _cfg.DispellableHighlightColor
                        : (st.IsInvulnOrRaise
                            ? _cfg.InvulnBorderColor
                            : new Vector4(1.00f, 0.24f, 0.24f, 0.96f));
                    float gpx = MathF.Max(2f, MathF.Round(iconW * (isSquare ? UiTextureLibrary.SquareGlowPadFrac : UiTextureLibrary.ShieldGlowPadFracX)));
                    float gpy = MathF.Max(2f, MathF.Round(iconH * (isSquare ? UiTextureLibrary.SquareGlowPadFrac : UiTextureLibrary.ShieldGlowPadFracY)));
                    slot.Glow.Position = new Vector2(sx + ib - gpx, sy + ib - gpy);
                    slot.Glow.Size = new Vector2(iconW + gpx * 2f, iconH + gpy * 2f);
                    slot.Glow.Color = glowCol;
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
                FontType tFt = PartyListConfig.ToFontType(_cfg.StatusTimerFont);
                if (tFt != slot.LastTimerFont) { slot.LastTimerFont = tFt; slot.TimerText.FontType = tFt; }

                int baseTimerSize = _cfg.StatusTimerFontSize > 0 ? _cfg.StatusTimerFontSize : 9;
                uint tFs = (uint)Math.Clamp(MathF.Round(baseTimerSize * scale), 6f, 48f);
                if (tFs != slot.LastFs) { slot.LastFs = tFs; slot.TimerText.FontSize = tFs; }

                slot.TimerText.TextColor = (_cfg.StatusTimerUseLowWarningColor && st.RemainingTime <= _cfg.StatusTimerLowWarningThreshold)
                    ? _cfg.StatusTimerLowWarningColor
                    : _cfg.StatusTimerColor;
                slot.TimerText.TextOutlineColor = _cfg.StatusTimerOutlineColor;

                string tStr = FormatRemaining(st.RemainingTime, _cfg.StatusTimerDecimalThreshold);
                float timerH = tFs + 2f;
                float timerW = MathF.Max(boxW + MathF.Round(6f * scale), tFs * 2.6f);
                float ty = _cfg.StatusTimerPosition switch
                {
                    PartyStatusTimerPosition.Center => sy + (boxH - timerH) * 0.5f,
                    PartyStatusTimerPosition.BelowIcon => sy + boxH + MathF.Round(1f * scale),
                    PartyStatusTimerPosition.TopInside => sy + ib,
                    _ => sy + boxH - tFs - 1f,
                };

                slot.TimerText.IsVisible = true;
                slot.TimerText.Position = new Vector2(
                    MathF.Round(sx + (boxW - timerW) * 0.5f + _cfg.StatusTimerOffsetX * scale),
                    MathF.Round(ty + _cfg.StatusTimerOffsetY * scale));
                slot.TimerText.Size = new Vector2(timerW, timerH);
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

            if (_cfg.ShowStatusStacks && st.Stacks > 1)
            {
                FontType sFt = PartyListConfig.ToFontType(_cfg.StatusStackFont);
                if (sFt != slot.LastStackFont) { slot.LastStackFont = sFt; slot.StackText.FontType = sFt; }

                int baseStackSize = _cfg.StatusStackFontSize > 0 ? _cfg.StatusStackFontSize : 8;
                uint sFs = (uint)Math.Clamp(MathF.Round(baseStackSize * scale), 6f, 40f);
                if (sFs != slot.LastStackFs) { slot.LastStackFs = sFs; slot.StackText.FontSize = sFs; }

                AlignmentType sAlign = (_cfg.StatusStackPosition is PartyStatusStackPosition.TopLeft or PartyStatusStackPosition.BottomLeft)
                    ? AlignmentType.Left
                    : AlignmentType.Right;
                if (sAlign != slot.LastStackAlign) { slot.LastStackAlign = sAlign; slot.StackText.AlignmentType = sAlign; }

                slot.StackText.TextColor = _cfg.StatusStackColor;
                slot.StackText.TextOutlineColor = _cfg.StatusStackOutlineColor;

                float stX = sAlign == AlignmentType.Left ? (sx + ib + 1f) : (sx + ib);
                float stY = (_cfg.StatusStackPosition is PartyStatusStackPosition.BottomLeft or PartyStatusStackPosition.BottomRight)
                    ? (sy + ib + iconH - sFs - 1f)
                    : (sy + ib - 1f);

                string stStr = st.Stacks.ToString(CultureInfo.InvariantCulture);
                slot.StackText.IsVisible = true;
                slot.StackText.Position = new Vector2(
                    MathF.Round(stX + _cfg.StatusStackOffsetX * scale),
                    MathF.Round(stY + _cfg.StatusStackOffsetY * scale));
                slot.StackText.Size = new Vector2(MathF.Max(10f, iconW - 1f), sFs + 2f);
                if (!string.Equals(slot.LastStack, stStr, StringComparison.Ordinal))
                {
                    slot.LastStack = stStr;
                    slot.StackText.String = stStr;
                }
            }
            else
            {
                slot.StackText.IsVisible = false;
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
        for (int i = 0; i < PartyMemberSnapshot.MaxStatuses; i++)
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

    private string FormatHpText(PartyMemberSnapshot m)
    {
        if (!string.IsNullOrEmpty(m.StatusOverrideLabel))
            return m.StatusOverrideLabel;
        if (_cfg.HpTextMode == PartyHpTextMode.Hidden)
            return string.Empty;

        string shield = (_cfg.ShowShieldPercentInHpText && m.ShieldPct >= 0.01f)
            ? $" (+{(int)MathF.Round(m.ShieldPct * 100f)}%)"
            : string.Empty;

        switch (_cfg.HpTextMode)
        {
            case PartyHpTextMode.PercentAndShield:
                return $"{(int)MathF.Round(m.HpPct * 100f)}%{shield}";
            case PartyHpTextMode.DeficitOrPercent:
                if (m.Hp >= m.MaxHp)
                    return $"100%{shield}";
                uint deficit = m.MaxHp - m.Hp;
                return $"-{Abbreviate(deficit)}{shield}";
            default:
                return $"{Abbreviate(m.Hp)}{shield}";
        }
    }

    private static string Abbreviate(uint val)
    {
        if (val >= 1_000_000u) return (val / 1_000_000f).ToString("0.0", CultureInfo.InvariantCulture) + "M";
        if (val >= 1_000u) return (val / 1_000f).ToString("0.0", CultureInfo.InvariantCulture) + "K";
        return val.ToString(CultureInfo.InvariantCulture);
    }

    private static string FormatRemaining(float sec, float decimalThreshold)
    {
        if (sec >= 60f) return $"{(int)MathF.Floor(sec / 60f)}m";
        if (decimalThreshold > 0.05f && sec < decimalThreshold) return sec.ToString("0.0", CultureInfo.InvariantCulture);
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

        if (desired != _boundMpTex)
        {
            _mpFill.SetTexture(desired);
            _mpFill.FitTexture = true;
            _mpFill.WrapMode = WrapMode.Stretch;
            _boundMpTex = desired;
        }

        if (desired != _boundCastTex)
        {
            _castFill.SetTexture(desired);
            _castFill.FitTexture = true;
            _castFill.WrapMode = WrapMode.Stretch;
            _boundCastTex = desired;
        }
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
        if ((uint)index >= PartyMemberSnapshot.MaxStatuses) return;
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
            if (_isLocalPlayer)
            {
                _openPlayerMenu((nint)obj);
            }
            else
            {
                var hud = AgentHUD.Instance();
                if (hud != null) hud->OpenContextMenuFromTarget(obj);
            }
        }
        catch (Exception ex)
        {
            _log.Warning($"[FElvUI] Party row context menu warning: {ex.Message}");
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
            _log.Warning($"[FElvUI] Party row SetHardTarget warning: {ex.Message}");
        }
    }

    protected override void Dispose(bool disposing, bool isNativeDestructor)
    {
        HideStatusTooltip();
        ClearMouseOver();
        base.Dispose(disposing, isNativeDestructor);
    }
}
