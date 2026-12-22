using System;
using System.Numerics;
using KamiToolKit.Overlay.UiOverlay;

namespace FElvUI.Core;

internal interface IUiRedrawModule : IDisposable
{
    string Id { get; }
    string DisplayName { get; }
    string Category { get; }
    bool IsEnabled { get; set; }
    OverlayNode? RootOverlayNode { get; }

    string[] PreviewModeLabels { get; }
    int PreviewModeIndex { get; set; }
    int DefaultEditPreviewIndex { get; }

    bool SupportsHudPositionEdit { get; }
    string? PositionEditHint { get; }

    bool TryGetEditScreenRect(out Vector2 topLeftScreen, out Vector2 sizeScreen);
    void ApplyEditDragDelta(Vector2 deltaScreen);
    void ResetDefaults();

    void Initialize(OverlayController overlayController);
    void Update(in UiFrameContext ctx);
    void DrawSettings();
}
