using System;
using KamiToolKit.Overlay.UiOverlay;

namespace FElvUI.Core;

internal interface IUiRedrawModule : IDisposable
{
    string Id { get; }
    string DisplayName { get; }
    string Category { get; }
    bool IsEnabled { get; set; }
    OverlayNode? RootOverlayNode { get; }

    void Initialize(OverlayController overlayController);
    void Update(in UiFrameContext ctx);
    void DrawSettings();
}
