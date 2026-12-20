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
        public required BackgroundImageNode Border;
        public required SimpleImageNode Icon;
        public required TextNode TimerText;
        public required TextNode StackText;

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
    private uint _loadedJobIconId;
    private uint _croppedJobIconId;
    private float _lastJobCrop = -1f;

    private uint _lastNameFs;
    private FontType _lastNameFt;
    private string _lastNameStr = string.Empty;

    private uint _lastHpFs;
    private FontType _lastHpFt;
    private string _lastHpStr = string.Empty;

    private uint _lastEnmFs;
    private string _lastEnmStr = string.Empty;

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

        _lastEnmFs = 10;
        _enmityRankText = new TextNode
        {
            FontType = FontType.MiedingerMed,
            FontSize = _lastEnmFs,
            AlignmentType = AlignmentType.Center,
            TextFlags = TextFlags.Edge,
            TextColor = Vector4.One,
            TextOutlineColor = new Vector4(0f, 0f, 0f, 0.95f),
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
                uint iconId = 62100u + m.JobId;
                float iconSz = MathF.Max(8f, MathF.Min(slotW - 2f, iconAreaH - 1f));
                _jobIcon.IsVisible = true;
                _jobIcon.Position = new Vector2(
                    MathF.Round(border + (slotW - iconSz) * 0.5f),
                    MathF.Round(border + (iconAreaH - iconSz) * 0.5f));
                _jobIcon.Size = new Vector2(iconSz, iconSz);
                _jobIcon.Color = m.IsDead ? new Vector4(0.55f, 0.55f, 0.58f, 0.85f) : Vector4.One;

                if (_loadedJobIconId != iconId)
                {
                    _loadedJobIconId = iconId;
                    _croppedJobIconId = 0;
                    _jobIcon.LoadIcon(iconId);
                }

                float crop = Math.Clamp(_cfg.JobIconCrop, 0f, 0.16f);
                if (_croppedJobIconId != iconId || MathF.Abs(crop - _lastJobCrop) > 0.001f)
                {
                    var actual = _jobIcon.ActualTextureSize;
                    if (actual.X >= 8f && actual.Y >= 8f)
                    {
                        float u = MathF.Round(actual.X * crop);
                        float v = MathF.Round(actual.Y * crop);
                        float w = MathF.Max(1f, MathF.Round(actual.X * (1f - crop * 2f)));
                        float h = MathF.Max(1f, MathF.Round(actual.Y * (1f - crop * 2f)));
                        _jobIcon.TextureCoordinates = new Vector2(u, v);
                        _jobIcon.TextureSize = new Vector2(w, h);
                        _croppedJobIconId = iconId;
                        _lastJobCrop = crop;
                    }
                }
            }
            else
            {
                _jobIcon.IsVisible = false;
            }

            if (_cfg.ShowEnmityRank && m.EnmityRank > 0)
            {
                uint eFs = (uint)Math.Clamp(MathF.Round(9f * scale), 7f, 16f);
                if (eFs != _lastEnmFs) { _lastEnmFs = eFs; _enmityRankText.FontSize = eFs; }
                string rankStr = m.EnmityRank == 1 ? "A" : m.EnmityRank.ToString(CultureInfo.InvariantCulture);
                _enmityRankText.IsVisible = true;
                _enmityRankText.TextColor = m.EnmityRank == 1
                    ? _cfg.EnmityTopColor
                    : (m.EnmityRank == 2 ? _cfg.EnmitySecondColor : _cfg.EnmityOtherColor);
                _enmityRankText.Position = new Vector2(border, border - 1f);
                _enmityRankText.Size = new Vector2(slotW, eFs + 2f);
                if (!string.Equals(_lastEnmStr, rankStr, StringComparison.Ordinal))
                {
                    _lastEnmStr = rankStr;
                    _enmityRankText.String = rankStr;
                }
            }
            else
            {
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
            _enmityRankText.IsVisible = false;
            _enmityBarBg.IsVisible = false;
            _enmityBarFill.IsVisible = false;
        }

        // HP bar + slim MP bar
        float mpH = m.ShowMp ? MathF.Max(2f, MathF.Round(Math.Clamp(_cfg.MpBarHeight, 2f, 8f) * scale)) : 0f;
        float mpDivH = m.ShowMp ? MathF.Max(1f, border) : 0f;
        float hpH = MathF.Max(8f, innerH - mpH - mpDivH);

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

        // Slim MP bar
        if (m.ShowMp)
        {
            float divY = border + hpH;
            float mpY = divY + mpDivH;
            _mpDivider.IsVisible = true;
            _mpDivider.Position = new Vector2(barX, divY);
            _mpDivider.Size = new Vector2(barW, mpDivH);
            _mpDivider.Color = borderColor;

            _mpBg.IsVisible = true;
            _mpBg.Position = new Vector2(barX, mpY);
            _mpBg.Size = new Vector2(barW, mpH);
            _mpBg.Color = _cfg.BackgroundColor;

            float mpW = MathF.Round(barW * Math.Clamp(m.MpPct, 0f, 1f));
            _mpFill.IsVisible = mpW >= 1f;
            _mpFill.Position = new Vector2(barX, mpY);
            _mpFill.Size = new Vector2(mpW, mpH);
            _mpFill.Color = _cfg.MpColor;
        }
        else
        {
            _mpDivider.IsVisible = false;
            _mpBg.IsVisible = false;
            _mpFill.IsVisible = false;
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
        uint nFs = (uint)Math.Clamp(MathF.Round(_cfg.NameFontSize * scale), 8f, 28f);
        uint hFs = (uint)Math.Clamp(MathF.Round(_cfg.HpFontSize * scale), 8f, 28f);
        FontType nFt = PartyListConfig.ToFontType(_cfg.NameFont);
        FontType hFt = PartyListConfig.ToFontType(_cfg.HpFont);

        if (nFt != _lastNameFt) { _lastNameFt = nFt; _nameText.FontType = nFt; }
        if (nFs != _lastNameFs) { _lastNameFs = nFs; _nameText.FontSize = nFs; }

        if (hFt != _lastHpFt) { _lastHpFt = hFt; _hpText.FontType = hFt; }
        if (hFs != _lastHpFs) { _lastHpFs = hFs; _hpText.FontSize = hFs; }

        string dispName = _cfg.MaxNameChars > 0 && m.Name.Length > _cfg.MaxNameChars
            ? m.Name[.._cfg.MaxNameChars]
            : m.Name;

        string hpStr = FormatHpText(m);
        bool showHp = !string.IsNullOrEmpty(hpStr);
        float hpBoxW = showHp ? MathF.Min(barW * 0.56f, MathF.Round(86f * scale)) : 0f;
        float nameBoxW = MathF.Max(24f, barW - padX * 2f - (showHp ? hpBoxW + 2f : 0f));
        float textBoxH = MathF.Max(hpH, MathF.Max(nFs, hFs) + 4f);
        float textY = MathF.Round(border + (hpH - textBoxH) * 0.5f);

        _nameText.IsVisible = true;
        _nameText.TextColor = (_cfg.DarkModeHealth && !m.IsDead && m.JobId > 0)
            ? JobPalette.GetReadableNameColor(m.JobId)
            : _cfg.NameColor;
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

        // Status icons (up to 6 prioritized slots)
        collisionChanged |= UpdateStatusIcons(m, rowW, rowH, border, scale, disableCollision);
        return collisionChanged;
    }

    private bool UpdateStatusIcons(
        PartyMemberSnapshot m,
        float rowW,
        float rowH,
        float border,
        float scale,
        bool disableCollision)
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
                    sx = MathF.Round(-(i + 1) * (boxW + gap) - 2f * scale);
                    sy = MathF.Round((rowH - boxH) * 0.5f);
                    break;
                case PartyStatusPosition.InsideBottomRight:
                    sx = MathF.Round(rowW - border - (i + 1) * (boxW + gap));
                    sy = MathF.Round(rowH - boxH - 1f);
                    break;
                default: // RightOfBar
                    sx = MathF.Round(rowW + 3f * scale + i * (boxW + gap));
                    sy = MathF.Round((rowH - boxH) * 0.5f);
                    break;
            }

            bool showBorder = isSquare || st.CanDispel || st.IsInvulnOrRaise || st.Category == 2;
            slot.Border.IsVisible = showBorder;
            if (showBorder)
            {
                Vector4 stBorderCol = st.CanDispel
                    ? _cfg.DispellableHighlightColor
                    : (st.IsInvulnOrRaise
                        ? _cfg.InvulnBorderColor
                        : (st.Category == 2 ? new Vector4(0.86f, 0.22f, 0.22f, 1f) : _cfg.BorderColor));
                slot.Border.Position = new Vector2(sx, sy);
                slot.Border.Size = new Vector2(boxW, boxH);
                slot.Border.Color = stBorderCol;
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
                uint tFs = (uint)Math.Clamp(MathF.Round(baseTimerSize * scale), 6f, 28f);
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
                uint sFs = (uint)Math.Clamp(MathF.Round(baseStackSize * scale), 6f, 24f);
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
