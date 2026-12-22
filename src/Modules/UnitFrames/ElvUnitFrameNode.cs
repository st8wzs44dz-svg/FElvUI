using System;
using System.Globalization;
using System.Numerics;
using Dalamud.Plugin.Services;
using FElvUI.Core;
using FElvUI.Modules.PlayerCastBar;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Extensions;
using KamiToolKit.Nodes;
using KamiToolKit.Overlay.UiOverlay;
using KamiToolKit.Premade.Node;
using KamiToolKit.Premade.Node.Simple;
using KtkContextMenu = KamiToolKit.ContextMenu.ContextMenu;

namespace FElvUI.Modules.UnitFrames;

/// <summary>
/// Modern ElvUI Floating Minimalist Native Unit Frame (方案 B) built on KamiToolKit OverlayNode.
/// Supports Overshield+EHP, delayed damage trail, adaptive MP/GP/CP, tank invuln & low-HP alerts,
/// target threshold ticks, hitbox distance, clickable ToT mini-bar, focus embedded mini-castbar,
/// native left-click targeting, right-click context menus, &lt;mo&gt; hover, and native HUD Layout anchoring.
/// </summary>
internal sealed unsafe class ElvUnitFrameNode : OverlayNode
{
    private const int MaxThresholdTicks = 5;

    private readonly UnitFrameKind _kind;
    private readonly UnitFrameConfig _cfg;
    private readonly UiTextureLibrary _textures;
    private readonly Action _saveConfig;
    private readonly Action _openSettings;
    private readonly IPluginLog _log;

    private OverlayLayer _overlayLayer;
    public override OverlayLayer OverlayLayer => _overlayLayer;
    public override bool HideWithNativeUi => true;

    public void SetOverlayLayer(OverlayLayer layer) => _overlayLayer = layer;

    // Core visual nodes (strict Z-order bottom -> top)
    private readonly BackgroundImageNode _outerBorder;
    private readonly BackgroundImageNode _hpBg;
    private readonly BackgroundImageNode _damageTrail;
    private readonly TextureImageNode    _hpFill;
    private readonly BackgroundImageNode _shieldFill;
    private readonly BackgroundImageNode _shieldEdge;
    private readonly BackgroundImageNode[] _thresholdTicks = new BackgroundImageNode[MaxThresholdTicks];
    private readonly BackgroundImageNode _resDivider;
    private readonly BackgroundImageNode _resBg;
    private readonly TextureImageNode    _resFill;
    private readonly SimpleImageNode     _enemyIcon;
    private readonly TextNode            _nameText;
    private readonly TextNode            _hpText;
    private readonly TextNode            _rightMetaText;
    private readonly TextNode            _resText;

    // Target-only ToT mini-bar nodes
    private readonly BackgroundImageNode? _totBorder;
    private readonly BackgroundImageNode? _totBg;
    private readonly TextureImageNode?    _totFill;
    private readonly TextNode?            _totNameText;

    // Focus-only embedded mini-castbar nodes
    private readonly BackgroundImageNode? _castBorder;
    private readonly BackgroundImageNode? _castBg;
    private readonly TextureImageNode?    _castFill;
    private readonly TextNode?            _castText;

    private readonly KtkContextMenu? _playerContextMenu;

    // Interaction & dirty caches
    private GameObject* _currentObject;
    private GameObject* _currentTotObject;
    private Vector2 _totLocalPos;
    private Vector2 _totLocalSize;
    private bool _totActive;
    private float _currentScale = 1f;
    private Vector2 _rightDownPos;
    private bool _rightPressed;
    private bool _isHovering;
    private bool _lastCollisionEnabled;
    private bool _lastAllowPluginDrag;
    private bool _lastGlobalEditMode;
    private bool _loggedFirstAnchor;
    private bool _lastLoggedHudOpen;

    private Texture* _boundFillTex;
    private Texture* _boundResTex;
    private Texture* _boundTotTex;
    private Texture* _boundCastTex;
    private uint _loadedEnemyIconId;

    private uint _lastNameFs;
    private FontType _lastNameFt;
    private string _lastNameStr = string.Empty;

    private uint _lastHpFs;
    private FontType _lastHpFt;
    private string _lastHpStr = string.Empty;

    private uint _lastMetaFs;
    private string _lastMetaStr = string.Empty;

    private uint _lastResFs;
    private string _lastResStr = string.Empty;

    private uint _lastTotFs;
    private string _lastTotStr = string.Empty;

    private uint _lastCastFs;
    private string _lastCastStr = string.Empty;

    public ElvUnitFrameNode(
        UnitFrameKind kind,
        UnitFrameConfig cfg,
        UiTextureLibrary textures,
        Action saveConfig,
        Action openSettings,
        IPluginLog log)
    {
        _kind = kind;
        _cfg = cfg;
        _textures = textures;
        _saveConfig = saveConfig;
        _openSettings = openSettings;
        _log = log;
        _overlayLayer = PlayerCastBarNode.ToOverlayLayer(cfg.OverlayLayer);

        Position = new Vector2(MathF.Round(cfg.X), MathF.Round(cfg.Y));
        Size = new Vector2(MathF.Round(cfg.Width), MathF.Round(cfg.Height));
        VanillaHudAnchor.SetOverlayVisible(this, false);

        _outerBorder = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = true };
        _outerBorder.AttachNode(this, NodePosition.AsLastChild);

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

        for (int i = 0; i < MaxThresholdTicks; i++)
        {
            var tick = new BackgroundImageNode { Color = cfg.ThresholdTickColor, IsVisible = false };
            tick.AttachNode(this, NodePosition.AsLastChild);
            _thresholdTicks[i] = tick;
        }

        _resDivider = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
        _resDivider.AttachNode(this, NodePosition.AsLastChild);

        _resBg = new BackgroundImageNode { Color = cfg.BackgroundColor, IsVisible = false };
        _resBg.AttachNode(this, NodePosition.AsLastChild);

        _resFill = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, IsVisible = false };
        _resFill.AttachNode(this, NodePosition.AsLastChild);

        _enemyIcon = new SimpleImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, Color = Vector4.One, IsVisible = false };
        _enemyIcon.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        _enemyIcon.AttachNode(this, NodePosition.AsLastChild);

        _lastNameFt = UnitFrameConfig.ToFontType(cfg.NameFont);
        _lastNameFs = (uint)Math.Clamp(cfg.NameFontSize, 8, 36);
        _nameText = new TextNode
        {
            FontType = _lastNameFt,
            FontSize = _lastNameFs,
            AlignmentType = AlignmentType.Left,
            TextFlags = TextFlags.Edge | TextFlags.Ellipsis,
            TextColor = cfg.NameColor,
            TextOutlineColor = cfg.NameOutlineColor,
            IsVisible = true,
        };
        _nameText.AttachNode(this, NodePosition.AsLastChild);

        _lastHpFt = UnitFrameConfig.ToFontType(cfg.HpFont);
        _lastHpFs = (uint)Math.Clamp(cfg.HpFontSize, 8, 36);
        _hpText = new TextNode
        {
            FontType = _lastHpFt,
            FontSize = _lastHpFs,
            AlignmentType = AlignmentType.Right,
            TextFlags = TextFlags.Edge,
            TextColor = cfg.HpColor,
            TextOutlineColor = cfg.HpOutlineColor,
            IsVisible = true,
        };
        _hpText.AttachNode(this, NodePosition.AsLastChild);

        _lastMetaFs = 11;
        _rightMetaText = new TextNode
        {
            FontType = FontType.MiedingerMed,
            FontSize = _lastMetaFs,
            AlignmentType = AlignmentType.Right,
            TextFlags = TextFlags.Edge,
            TextColor = cfg.DistanceNormalColor,
            TextOutlineColor = new Vector4(0f, 0f, 0f, 0.95f),
            IsVisible = false,
        };
        _rightMetaText.AttachNode(this, NodePosition.AsLastChild);

        _lastResFs = 9;
        _resText = new TextNode
        {
            FontType = FontType.MiedingerMed,
            FontSize = _lastResFs,
            AlignmentType = AlignmentType.Right,
            TextFlags = TextFlags.Edge,
            TextColor = new Vector4(0.95f, 0.98f, 1f, 0.95f),
            TextOutlineColor = new Vector4(0f, 0f, 0f, 0.95f),
            IsVisible = false,
        };
        _resText.AttachNode(this, NodePosition.AsLastChild);

        if (_kind == UnitFrameKind.Target)
        {
            _totBorder = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
            _totBorder.AttachNode(this, NodePosition.AsLastChild);

            _totBg = new BackgroundImageNode { Color = cfg.BackgroundColor, IsVisible = false };
            _totBg.AttachNode(this, NodePosition.AsLastChild);

            _totFill = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, IsVisible = false };
            _totFill.AttachNode(this, NodePosition.AsLastChild);

            _lastTotFs = 10;
            _totNameText = new TextNode
            {
                FontType = FontType.Axis,
                FontSize = _lastTotFs,
                AlignmentType = AlignmentType.Left,
                TextFlags = TextFlags.Edge | TextFlags.Ellipsis,
                TextColor = Vector4.One,
                TextOutlineColor = new Vector4(0f, 0f, 0f, 0.95f),
                IsVisible = false,
            };
            _totNameText.AttachNode(this, NodePosition.AsLastChild);
        }

        if (_kind == UnitFrameKind.FocusTarget)
        {
            _castBorder = new BackgroundImageNode { Color = cfg.BorderColor, IsVisible = false };
            _castBorder.AttachNode(this, NodePosition.AsLastChild);

            _castBg = new BackgroundImageNode { Color = cfg.BackgroundColor, IsVisible = false };
            _castBg.AttachNode(this, NodePosition.AsLastChild);

            _castFill = new TextureImageNode { FitTexture = true, WrapMode = WrapMode.Stretch, IsVisible = false };
            _castFill.AttachNode(this, NodePosition.AsLastChild);

            _lastCastFs = 10;
            _castText = new TextNode
            {
                FontType = FontType.Axis,
                FontSize = _lastCastFs,
                AlignmentType = AlignmentType.Left,
                TextFlags = TextFlags.Edge | TextFlags.Ellipsis,
                TextColor = Vector4.One,
                TextOutlineColor = new Vector4(0f, 0f, 0f, 0.95f),
                IsVisible = false,
            };
            _castText.AttachNode(this, NodePosition.AsLastChild);
        }

        if (_kind == UnitFrameKind.Player)
        {
            _playerContextMenu = new KtkContextMenu();
            _playerContextMenu.AddItem("选中自己", () => TargetObject(_currentObject));
            _playerContextMenu.AddItem("冒险者铭牌", () =>
            {
                var obj = _currentObject;
                if (obj != null)
                {
                    var card = AgentCharaCard.Instance();
                    if (card != null) card->OpenCharaCard(obj);
                }
            });
            _playerContextMenu.AddItem("设为焦点目标", () =>
            {
                var obj = _currentObject;
                if (obj != null)
                {
                    var ts = TargetSystem.Instance();
                    if (ts != null) ts->SetFocusTargetByObjectId(obj->GetGameObjectId());
                }
            });
            _playerContextMenu.AddItem("FElvUI 设置", () => _openSettings());
        }

        EnableMoving = false;
        RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        OnMoveComplete = node =>
        {
            _cfg.X = MathF.Round(node.X);
            _cfg.Y = MathF.Round(node.Y);
            _saveConfig();
        };

        AddEvent(AtkEventType.MouseDown, OnMouseDownEvent);
        AddEvent(AtkEventType.MouseUp, OnMouseUpEvent);
        AddEvent(AtkEventType.MouseOver, OnMouseOverEvent);
        AddEvent(AtkEventType.MouseOut, OnMouseOutEvent);
    }

    protected override void OnUpdate()
    {
        // Driven explicitly by UnitFrameModule with frame context.
    }

    public void ApplySnapshot(
        in UnitFrameSnapshot snap,
        bool unlockDragging,
        in VanillaHudRect vanillaAnchor,
        string resolvedAnchorName,
        bool isGlobalEditMode = false)
    {
        bool anchoredMode = _cfg.AnchorToVanillaHud && vanillaAnchor.Valid;
        bool allowPluginDrag = unlockDragging && !anchoredMode && !isGlobalEditMode;
        _lastGlobalEditMode = isGlobalEditMode;
        bool wantCollision = !isGlobalEditMode && (allowPluginDrag || (_cfg.EnableInteraction && !(vanillaAnchor.IsHudLayoutOpen && anchoredMode)));

        if (allowPluginDrag != _lastAllowPluginDrag)
        {
            _lastAllowPluginDrag = allowPluginDrag;
            EnableMoving = allowPluginDrag;
        }

        if (wantCollision != _lastCollisionEnabled)
        {
            _lastCollisionEnabled = wantCollision;
            if (wantCollision)
                AddNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
            else
                RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
        }

        if (!snap.Visible)
        {
            if (_isHovering) ClearMouseOver();
            _currentObject = null;
            _currentTotObject = null;
            _totActive = false;
            VanillaHudAnchor.SetOverlayVisible(this, false);
            return;
        }

        _currentObject = snap.ObjectPtr;
        _currentTotObject = snap.TotObjectPtr;
        VanillaHudAnchor.SetOverlayVisible(this, true);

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
        _currentScale = scale;

        float border = MathF.Round(Math.Clamp(_cfg.BorderThickness, 0f, 4f) * scale);
        float totalW = MathF.Max(90f, MathF.Round(_cfg.Width * scale));
        float totalH = MathF.Max(14f, MathF.Round(_cfg.Height * scale));
        Size = new Vector2(totalW, totalH);

        if (anchoredMode)
        {
            float px = MathF.Round(vanillaAnchor.CenterScreen.X / parentScale - totalW * 0.5f + _cfg.OffsetX * scale);
            float py = MathF.Round(vanillaAnchor.CenterScreen.Y / parentScale - totalH * 0.5f + _cfg.OffsetY * scale);
            Position = new Vector2(px, py);

            if (!_loggedFirstAnchor || vanillaAnchor.IsHudLayoutOpen != _lastLoggedHudOpen)
            {
                _loggedFirstAnchor = true;
                _lastLoggedHudOpen = vanillaAnchor.IsHudLayoutOpen;
                _log.Information(
                    $"[FElvUI] {_kind} anchored to {resolvedAnchorName}: center=({vanillaAnchor.CenterScreen.X:0.#},{vanillaAnchor.CenterScreen.Y:0.#}) " +
                    $"addonScale={vanillaAnchor.AddonScale:0.##} parentScale={parentScale:0.##} effectiveScale={scale:0.##} " +
                    $"hudOpen={vanillaAnchor.IsHudLayoutOpen} -> pos=({px:0},{py:0}) size=({totalW:0},{totalH:0})");
            }
        }
        else if (!allowPluginDrag)
        {
            VanillaHudAnchor.GetViewportSize(out float vpW, out float vpH);
            Position = new Vector2(
                MathF.Round((_cfg.NormX * vpW) / parentScale - totalW * 0.5f),
                MathF.Round((_cfg.NormY * vpH) / parentScale - totalH * 0.5f));
        }

        // Border alert color priority: WalkingDead > Invuln > Low-HP > Default Border
        Vector4 activeBorderColor = _cfg.BorderColor;
        if (snap.InvulnKind == InvulnAlertKind.WalkingDead && _cfg.EnableInvulnHighlight)
            activeBorderColor = _cfg.WalkingDeadBorderColor;
        else if (snap.InvulnKind == InvulnAlertKind.Invuln && _cfg.EnableInvulnHighlight)
            activeBorderColor = _cfg.InvulnBorderColor;
        else if (_cfg.EnableLowHpAlert && !snap.IsDead && snap.HpPct * 100f <= _cfg.LowHpThresholdPct)
            activeBorderColor = _cfg.LowHpBorderColor;

        _outerBorder.Position = Vector2.Zero;
        _outerBorder.Size = new Vector2(totalW, totalH);
        _outerBorder.Color = activeBorderColor;

        bool hasRes = _cfg.ShowResourceBar && snap.ResourceKind != ResourceKind.None;
        float resH = hasRes ? MathF.Max(2f, MathF.Round(Math.Clamp(_cfg.ResourceBarHeight, 2f, 18f) * scale)) : 0f;
        float resDivH = hasRes ? MathF.Max(1f, border) : 0f;

        float innerX = border;
        float innerY = border;
        float innerW = MathF.Max(40f, totalW - border * 2f);
        float hpH = MathF.Max(8f, totalH - border * 2f - resH - resDivH);

        _hpBg.Position = new Vector2(innerX, innerY);
        _hpBg.Size = new Vector2(innerW, hpH);
        _hpBg.Color = _cfg.BackgroundColor;

        // Delayed damage trail
        bool showTrail = _cfg.ShowDamageTrail && snap.TrailPct > snap.HpPct + 0.004f;
        _damageTrail.IsVisible = showTrail;
        if (showTrail)
        {
            _damageTrail.Position = new Vector2(innerX, innerY);
            _damageTrail.Size = new Vector2(MathF.Round(innerW * Math.Clamp(snap.TrailPct, 0f, 1f)), hpH);
            _damageTrail.Color = _cfg.DamageTrailColor;
        }

        // HP Fill
        Vector4 hpColor = ResolveHpColor(snap);
        float hpFillW = MathF.Round(innerW * Math.Clamp(snap.HpPct, 0f, 1f));
        _hpFill.Position = new Vector2(innerX, innerY);
        _hpFill.Size = new Vector2(hpFillW, hpH);
        _hpFill.Color = hpColor;
        _hpFill.IsVisible = hpFillW >= 1f;

        // Overshield (right->left at full/over HP) OR EHP extension (left->right when damaged)
        bool showShield = _cfg.ShowShieldBar && !snap.IsDead && snap.ShieldPct > 0.005f;
        _shieldFill.IsVisible = showShield;
        _shieldEdge.IsVisible = showShield;
        if (showShield)
        {
            float sW = MathF.Max(2f, MathF.Round(innerW * Math.Clamp(snap.ShieldPct, 0f, 1f)));
            bool isOvershield = (snap.HpPct + snap.ShieldPct) > 0.995f;
            float sX = isOvershield
                ? (innerX + innerW - sW)
                : (innerX + MathF.Min(hpFillW, innerW - sW));

            _shieldFill.Position = new Vector2(sX, innerY);
            _shieldFill.Size = new Vector2(sW, hpH);
            _shieldFill.Color = _cfg.ShieldColor;

            float edgeX = isOvershield ? sX : MathF.Min(innerX + innerW - 1f, sX + sW - 1f);
            _shieldEdge.Position = new Vector2(edgeX, innerY);
            _shieldEdge.Size = new Vector2(MathF.Max(1f, MathF.Round(scale)), hpH);
            _shieldEdge.Color = _cfg.ShieldEdgeColor;
        }

        // Threshold / Execute ticks (Target only / configurable)
        int tickCount = (_cfg.ShowThresholdTicks && _cfg.ThresholdTickPercents != null)
            ? Math.Min(MaxThresholdTicks, _cfg.ThresholdTickPercents.Count)
            : 0;
        for (int i = 0; i < MaxThresholdTicks; i++)
        {
            if (i < tickCount)
            {
                float pct = Math.Clamp(_cfg.ThresholdTickPercents![i] * 0.01f, 0.02f, 0.98f);
                float tickW = MathF.Max(1f, MathF.Round(scale));
                float tickX = MathF.Round(innerX + innerW * pct - tickW * 0.5f);
                _thresholdTicks[i].IsVisible = true;
                _thresholdTicks[i].Position = new Vector2(tickX, innerY);
                _thresholdTicks[i].Size = new Vector2(tickW, hpH);
                _thresholdTicks[i].Color = _cfg.ThresholdTickColor;
            }
            else
            {
                _thresholdTicks[i].IsVisible = false;
            }
        }

        // Adaptive slim Resource bar (MP / GP / CP)
        if (hasRes)
        {
            float divY = innerY + hpH;
            float resY = divY + resDivH;

            _resDivider.IsVisible = true;
            _resDivider.Position = new Vector2(innerX, divY);
            _resDivider.Size = new Vector2(innerW, resDivH);
            _resDivider.Color = activeBorderColor;

            _resBg.IsVisible = true;
            _resBg.Position = new Vector2(innerX, resY);
            _resBg.Size = new Vector2(innerW, resH);
            _resBg.Color = _cfg.BackgroundColor;

            float resFillW = MathF.Round(innerW * Math.Clamp(snap.ResourcePct, 0f, 1f));
            _resFill.IsVisible = resFillW >= 1f;
            _resFill.Position = new Vector2(innerX, resY);
            _resFill.Size = new Vector2(resFillW, resH);
            _resFill.Color = snap.ResourceKind switch
            {
                ResourceKind.Gp => _cfg.GpColor,
                ResourceKind.Cp => _cfg.CpColor,
                _ => _cfg.MpColor,
            };

            if (_cfg.ShowResourceText && resH >= 9f)
            {
                uint rFs = (uint)Math.Clamp(MathF.Round(MathF.Min(11f, resH - 1f) * 1f), 7f, 16f);
                if (rFs != _lastResFs) { _lastResFs = rFs; _resText.FontSize = rFs; }
                string rStr = snap.Resource.ToString("N0", CultureInfo.InvariantCulture);
                _resText.IsVisible = true;
                _resText.Position = new Vector2(innerX + innerW - MathF.Round(70f * scale) - MathF.Round(4f * scale), resY - 1f);
                _resText.Size = new Vector2(MathF.Round(70f * scale), resH + 2f);
                if (!string.Equals(_lastResStr, rStr, StringComparison.Ordinal))
                {
                    _lastResStr = rStr;
                    _resText.String = rStr;
                }
            }
            else
            {
                _resText.IsVisible = false;
            }
        }
        else
        {
            _resDivider.IsVisible = false;
            _resBg.IsVisible = false;
            _resFill.IsVisible = false;
            _resText.IsVisible = false;
        }

        // Typography (FloatingTop = 方案 B default, InsideBar = 方案 A optional)
        float padX = MathF.Round(6f * scale);
        uint nameFs = (uint)Math.Clamp(MathF.Round(_cfg.NameFontSize * scale), 6f, 64f);
        uint hpFs = (uint)Math.Clamp(MathF.Round(_cfg.HpFontSize * scale), 6f, 64f);
        FontType nameFt = UnitFrameConfig.ToFontType(_cfg.NameFont);
        FontType hpFt = UnitFrameConfig.ToFontType(_cfg.HpFont);

        bool floating = _cfg.NamePosition == UnitNamePosition.FloatingTop;

        // Right-top floating metadata (Distance + Invuln label)
        string metaStr = BuildRightMetaString(snap, out Vector4 metaColor);
        bool showMeta = !string.IsNullOrEmpty(metaStr);
        float mBoxW = 0f;
        if (showMeta)
        {
            uint mFs = (uint)Math.Clamp(MathF.Round(11f * scale), 6f, 40f);
            if (mFs != _lastMetaFs) { _lastMetaFs = mFs; _rightMetaText.FontSize = mFs; }
            _rightMetaText.TextColor = metaColor;
            mBoxW = UiTextLayoutHelper.EstimateTextWidth(metaStr, mFs, 8f * scale, 24f * scale, totalW * 0.48f);
            float mBoxH = mFs + 4f;
            _rightMetaText.IsVisible = true;
            _rightMetaText.Position = new Vector2(MathF.Round(totalW - mBoxW - 1f), MathF.Round(-mBoxH - 1f));
            _rightMetaText.Size = new Vector2(mBoxW, mBoxH);
            if (!string.Equals(_lastMetaStr, metaStr, StringComparison.Ordinal))
            {
                _lastMetaStr = metaStr;
                _rightMetaText.String = metaStr;
            }
        }
        else
        {
            _rightMetaText.IsVisible = false;
        }

        string hpStr = _cfg.ShowHpText ? FormatHpText(snap) : string.Empty;
        bool showHp = !string.IsNullOrEmpty(hpStr);
        float hpBoxW = showHp
            ? UiTextLayoutHelper.EstimateTextWidth(hpStr, hpFs, 8f * scale, 30f * scale, floating ? (innerW - padX * 2f) : (innerW * 0.60f))
            : 0f;

        // Name Text
        if (_cfg.ShowName)
        {
            if (nameFt != _lastNameFt) { _lastNameFt = nameFt; _nameText.FontType = nameFt; }
            if (nameFs != _lastNameFs) { _lastNameFs = nameFs; _nameText.FontSize = nameFs; }
            _nameText.TextColor = ResolveNameColor(snap);
            _nameText.TextOutlineColor = _cfg.NameOutlineColor;

            string displayName = FormatDisplayName(snap);
            float nameBoxH = floating ? (nameFs + 4f) : MathF.Max(hpH, nameFs + 4f);
            float metaReserve = (floating && showMeta) ? mBoxW : 0f;
            float insideHpReserve = (!floating && showHp) ? hpBoxW : 0f;
            float nameW = MathF.Max(28f, floating ? (totalW - metaReserve - 2f) : (innerW - padX * 2f - insideHpReserve - 4f));
            float nameX = floating ? 1f : (innerX + padX);
            float nameY = floating ? MathF.Round(-nameBoxH - 1f) : MathF.Round(innerY + (hpH - nameBoxH) * 0.5f);

            bool showEnemyIcon = _cfg.ShowEnemyIcon && snap.IsHostile && snap.EnemyIconId > 0;
            if (showEnemyIcon)
            {
                if (_loadedEnemyIconId != snap.EnemyIconId)
                {
                    _loadedEnemyIconId = snap.EnemyIconId;
                    _enemyIcon.LoadIcon(snap.EnemyIconId);
                }
                float iconSz = MathF.Max(12f, MathF.Round(nameFs * 1.32f));
                float iconGap = MathF.Round(2f * scale);
                _enemyIcon.IsVisible = true;
                _enemyIcon.Position = new Vector2(nameX, MathF.Round(nameY + (nameBoxH - iconSz) * 0.5f));
                _enemyIcon.Size = new Vector2(iconSz, iconSz);
                nameX += iconSz + iconGap;
                nameW = MathF.Max(24f, nameW - iconSz - iconGap);
            }
            else
            {
                _enemyIcon.IsVisible = false;
            }

            _nameText.IsVisible = true;
            _nameText.Position = new Vector2(nameX, nameY);
            _nameText.Size = new Vector2(nameW, nameBoxH);
            if (!string.Equals(_lastNameStr, displayName, StringComparison.Ordinal))
            {
                _lastNameStr = displayName;
                _nameText.String = displayName;
            }
        }
        else
        {
            _enemyIcon.IsVisible = false;
            _nameText.IsVisible = false;
        }

        // HP Text
        if (showHp)
        {
            if (hpFt != _lastHpFt) { _lastHpFt = hpFt; _hpText.FontType = hpFt; }
            if (hpFs != _lastHpFs) { _lastHpFs = hpFs; _hpText.FontSize = hpFs; }
            _hpText.TextColor = _cfg.HpColor;
            _hpText.TextOutlineColor = _cfg.HpOutlineColor;

            float hpBoxH = MathF.Max(hpH, hpFs + 4f);
            float hpY = MathF.Round(innerY + (hpH - hpBoxH) * 0.5f);

            _hpText.IsVisible = true;
            _hpText.Position = new Vector2(MathF.Round(innerX + innerW - hpBoxW - padX), hpY);
            _hpText.Size = new Vector2(hpBoxW, hpBoxH);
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

        // Target-of-Target mini-frame (docked cleanly below bottom-right)
        UpdateTotMiniFrame(snap, totalW, totalH, border, scale);

        // Focus embedded mini-castbar (docked cleanly 1px below bottom border)
        UpdateEmbeddedCastBar(snap, totalW, totalH, border, scale);
    }

    private void UpdateTotMiniFrame(in UnitFrameSnapshot snap, float totalW, float totalH, float border, float scale)
    {
        if (_totBorder == null || _totBg == null || _totFill == null || _totNameText == null)
            return;

        if (!_cfg.ShowTargetOfTarget || !snap.HasTot)
        {
            _totActive = false;
            _totBorder.IsVisible = false;
            _totBg.IsVisible = false;
            _totFill.IsVisible = false;
            _totNameText.IsVisible = false;
            return;
        }

        float tw = MathF.Max(56f, MathF.Round(_cfg.TotWidth * scale));
        float th = MathF.Max(10f, MathF.Round(_cfg.TotHeight * scale));
        float tx = MathF.Round(totalW - tw);
        float ty = MathF.Round(totalH + MathF.Max(2f, border + 1f));

        _totActive = true;
        _totLocalPos = new Vector2(tx, ty);
        _totLocalSize = new Vector2(tw, th);

        _totBorder.IsVisible = true;
        _totBorder.Position = new Vector2(tx, ty);
        _totBorder.Size = new Vector2(tw, th);
        _totBorder.Color = _cfg.BorderColor;

        float inW = MathF.Max(20f, tw - border * 2f);
        float inH = MathF.Max(6f, th - border * 2f);

        _totBg.IsVisible = true;
        _totBg.Position = new Vector2(tx + border, ty + border);
        _totBg.Size = new Vector2(inW, inH);
        _totBg.Color = _cfg.BackgroundColor;

        float fW = MathF.Round(inW * Math.Clamp(snap.TotHpPct, 0f, 1f));
        _totFill.IsVisible = fW >= 1f;
        _totFill.Position = new Vector2(tx + border, ty + border);
        _totFill.Size = new Vector2(fW, inH);
        _totFill.Color = snap.TotIsHostile ? _cfg.HostileColor : JobPalette.GetJobColor(snap.TotJobId);

        uint tFs = (uint)Math.Clamp(MathF.Round(10f * scale), 6f, 40f);
        if (tFs != _lastTotFs) { _lastTotFs = tFs; _totNameText.FontSize = tFs; }
        float tBoxH = MathF.Max(inH, tFs + 2f);
        _totNameText.IsVisible = true;
        _totNameText.Position = new Vector2(tx + border + MathF.Round(3f * scale), MathF.Round(ty + border + (inH - tBoxH) * 0.5f));
        _totNameText.Size = new Vector2(MathF.Max(16f, inW - MathF.Round(6f * scale)), tBoxH);
        if (!string.Equals(_lastTotStr, snap.TotName, StringComparison.Ordinal))
        {
            _lastTotStr = snap.TotName;
            _totNameText.String = snap.TotName;
        }
    }

    private void UpdateEmbeddedCastBar(in UnitFrameSnapshot snap, float totalW, float totalH, float border, float scale)
    {
        if (_castBorder == null || _castBg == null || _castFill == null || _castText == null)
            return;

        if (!_cfg.ShowEmbeddedCastBar || !snap.HasCast)
        {
            _castBorder.IsVisible = false;
            _castBg.IsVisible = false;
            _castFill.IsVisible = false;
            _castText.IsVisible = false;
            return;
        }

        float ch = MathF.Max(6f, MathF.Round(_cfg.EmbeddedCastBarHeight * scale));
        float cy = MathF.Round(totalH + MathF.Max(1f, border));
        float boxH = ch + border * 2f;

        _castBorder.IsVisible = true;
        _castBorder.Position = new Vector2(0f, cy);
        _castBorder.Size = new Vector2(totalW, boxH);
        _castBorder.Color = _cfg.BorderColor;

        float inW = MathF.Max(20f, totalW - border * 2f);
        _castBg.IsVisible = true;
        _castBg.Position = new Vector2(border, cy + border);
        _castBg.Size = new Vector2(inW, ch);
        _castBg.Color = _cfg.BackgroundColor;

        float fW = MathF.Round(inW * Math.Clamp(snap.CastProgress, 0f, 1f));
        _castFill.IsVisible = fW >= 1f;
        _castFill.Position = new Vector2(border, cy + border);
        _castFill.Size = new Vector2(fW, ch);
        _castFill.Color = snap.CastInterruptible ? _cfg.EmbeddedCastInterruptibleColor : _cfg.EmbeddedCastBarColor;

        uint cFs = (uint)Math.Clamp(MathF.Round(10f * scale), 6f, 40f);
        if (cFs != _lastCastFs) { _lastCastFs = cFs; _castText.FontSize = cFs; }
        string cStr = $"{snap.CastName}  {snap.CastRemaining.ToString("0.0", CultureInfo.InvariantCulture)}";
        float cBoxH = cFs + 4f;
        _castText.IsVisible = true;
        _castText.Position = new Vector2(border + MathF.Round(3f * scale), MathF.Round(cy + boxH - 1f));
        _castText.Size = new Vector2(MathF.Max(24f, inW - MathF.Round(6f * scale)), cBoxH);
        if (!string.Equals(_lastCastStr, cStr, StringComparison.Ordinal))
        {
            _lastCastStr = cStr;
            _castText.String = cStr;
        }
    }

    private Vector4 ResolveHpColor(in UnitFrameSnapshot snap)
    {
        if (snap.IsDead) return _cfg.DeadColor;
        if (_cfg.DarkModeHealth) return _cfg.DarkHealthFillColor;
        if (snap.IsHostile) return _cfg.HostileColor;
        if (snap.IsNeutral) return _cfg.NeutralColor;
        if (!snap.IsPlayerObj) return _cfg.FriendlyNpcColor;
        return _cfg.UseJobColorForPlayers ? JobPalette.GetJobColor(snap.JobId) : _cfg.CustomPlayerColor;
    }

    private Vector4 ResolveNameColor(in UnitFrameSnapshot snap)
    {
        if (!_cfg.DarkModeHealth || snap.IsDead)
            return _cfg.NameColor;
        if (snap.IsHostile)
            return JobPalette.LiftForDarkBackground(_cfg.HostileColor, 0.22f);
        if (snap.IsNeutral)
            return JobPalette.LiftForDarkBackground(_cfg.NeutralColor, 0.22f);
        if (snap.IsPlayerObj && snap.JobId > 0)
            return JobPalette.GetReadableNameColor(snap.JobId);
        return JobPalette.LiftForDarkBackground(_cfg.FriendlyNpcColor, 0.22f);
    }

    private string FormatDisplayName(in UnitFrameSnapshot snap)
    {
        if (!_cfg.ShowLevelAndJob || snap.Level == 0)
            return snap.Name;

        string abbr = snap.IsPlayerObj ? JobPalette.GetJobAbbreviation(snap.JobId) : string.Empty;
        return string.IsNullOrEmpty(abbr)
            ? $"Lv.{snap.Level} {snap.Name}"
            : $"{snap.Name} [{abbr}]";
    }

    private string FormatHpText(in UnitFrameSnapshot snap)
    {
        if (snap.IsDead) return "战斗不能";

        int dec = Math.Clamp(_cfg.PercentDecimals, 0, 2);
        string pctFmt = dec switch { 2 => "0.00", 1 => "0.0", _ => "0" };
        string pctStr = (snap.HpPct * 100f).ToString(pctFmt, CultureInfo.InvariantCulture) + "%";
        string shieldSuffix = (_cfg.ShowShieldPercentInHpText && snap.ShieldPct >= 0.01f)
            ? $" (+{(int)MathF.Round(snap.ShieldPct * 100f)}%)"
            : string.Empty;

        return _cfg.HpTextFormat switch
        {
            UnitHpTextFormat.AbbreviatedAndPercent => $"{AbbreviateNumber(snap.Hp)}{shieldSuffix} | {pctStr}",
            UnitHpTextFormat.PercentOnly           => $"{pctStr}{shieldSuffix}",
            UnitHpTextFormat.CurrentAndMax         => $"{snap.Hp:N0} / {snap.MaxHp:N0}{shieldSuffix}",
            UnitHpTextFormat.CurrentOnly           => $"{snap.Hp:N0}{shieldSuffix}",
            _                                      => $"{snap.Hp:N0}{shieldSuffix} | {pctStr}",
        };
    }

    private string BuildRightMetaString(in UnitFrameSnapshot snap, out Vector4 color)
    {
        if (snap.InvulnKind != InvulnAlertKind.None && !string.IsNullOrEmpty(snap.InvulnLabel))
        {
            color = snap.InvulnKind == InvulnAlertKind.WalkingDead
                ? _cfg.WalkingDeadBorderColor
                : _cfg.InvulnBorderColor;
            return snap.HasDistance
                ? $"{snap.InvulnLabel}  {snap.DistanceYalms.ToString("0.0", CultureInfo.InvariantCulture)}y"
                : snap.InvulnLabel;
        }

        if (snap.HasDistance)
        {
            bool outOfRange = snap.DistanceYalms > _cfg.DistanceAlertYalms;
            color = outOfRange ? _cfg.DistanceOutOfRangeColor : _cfg.DistanceNormalColor;
            return $"{snap.DistanceYalms.ToString("0.0", CultureInfo.InvariantCulture)}y";
        }

        color = _cfg.DistanceNormalColor;
        return string.Empty;
    }

    private static string AbbreviateNumber(uint val)
    {
        if (val >= 1_000_000u) return (val / 1_000_000f).ToString("0.00", CultureInfo.InvariantCulture) + "M";
        if (val >= 100_000u)   return (val / 1_000f).ToString("0.0", CultureInfo.InvariantCulture) + "K";
        if (val >= 10_000u)    return (val / 1_000f).ToString("0.0", CultureInfo.InvariantCulture) + "K";
        return val.ToString("N0", CultureInfo.InvariantCulture);
    }

    private void EnsureTexturesBound()
    {
        Texture* desiredBar = _textures.GetBarTexture(_cfg.BarTexture);
        if (desiredBar == null) return;

        if (desiredBar != _boundFillTex)
        {
            _hpFill.SetTexture(desiredBar);
            _hpFill.FitTexture = true;
            _hpFill.WrapMode = WrapMode.Stretch;
            _boundFillTex = desiredBar;
        }

        if (desiredBar != _boundResTex)
        {
            _resFill.SetTexture(desiredBar);
            _resFill.FitTexture = true;
            _resFill.WrapMode = WrapMode.Stretch;
            _boundResTex = desiredBar;
        }

        if (_totFill != null && desiredBar != _boundTotTex)
        {
            _totFill.SetTexture(desiredBar);
            _totFill.FitTexture = true;
            _totFill.WrapMode = WrapMode.Stretch;
            _boundTotTex = desiredBar;
        }

        if (_castFill != null && desiredBar != _boundCastTex)
        {
            _castFill.SetTexture(desiredBar);
            _castFill.FitTexture = true;
            _castFill.WrapMode = WrapMode.Stretch;
            _boundCastTex = desiredBar;
        }
    }

    private void OnMouseDownEvent(AtkEventListener* thisPtr, AtkEventType eventType, int eventParam, AtkEvent* atkEvent, AtkEventData* atkEventData)
    {
        if (_lastGlobalEditMode || _lastAllowPluginDrag || !_cfg.EnableInteraction || atkEventData == null) return;
        ref var data = ref *atkEventData;
        if (data.IsLeftClick)
        {
            var clicked = IsInsideTot(data.MousePosition) ? _currentTotObject : _currentObject;
            TargetObject(clicked);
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
        if (_lastGlobalEditMode || _lastAllowPluginDrag || !_cfg.EnableNativeContextMenu || atkEventData == null) return;

        ref var data = ref *atkEventData;
        if (Vector2.Distance(data.MousePosition, _rightDownPos) > 6f) return;

        OpenNativeContextMenu();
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

    private bool IsInsideTot(Vector2 mouseScreen)
    {
        if (!_totActive || _currentTotObject == null) return false;
        float parentScale = GetParentScreenScale();
        Vector2 origin = ScreenPosition;
        Vector2 min = origin + _totLocalPos * parentScale;
        Vector2 max = min + _totLocalSize * parentScale;
        return mouseScreen.X >= min.X && mouseScreen.X <= max.X && mouseScreen.Y >= min.Y && mouseScreen.Y <= max.Y;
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
            if (ts != null)
                ts->SetHardTarget(obj, false, false, 0);
        }
        catch (Exception ex)
        {
            _log.Warning($"[FElvUI] SetHardTarget warning ({_kind}): {ex.Message}");
        }
    }

    private void OpenNativeContextMenu()
    {
        var obj = _currentObject;
        if (obj == null) return;
        try
        {
            if (_kind == UnitFrameKind.Player)
            {
                _playerContextMenu?.Open();
            }
            else
            {
                var hud = AgentHUD.Instance();
                if (hud != null)
                    hud->OpenContextMenuFromTarget(obj);
            }
        }
        catch (Exception ex)
        {
            _log.Warning($"[FElvUI] OpenNativeContextMenu warning ({_kind}): {ex.Message}");
        }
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

    protected override void Dispose(bool disposing, bool isNativeDestructor)
    {
        ClearMouseOver();
        _playerContextMenu?.Dispose();
        base.Dispose(disposing, isNativeDestructor);
    }
}
