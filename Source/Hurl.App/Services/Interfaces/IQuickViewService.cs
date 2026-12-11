using System;

namespace Hurl.App.Services.Interfaces;

public interface IQuickViewService
{
    bool IsQuickViewEnabled { get; }
    bool HasOpenWindows { get; }

    event EventHandler? WindowClosed;

    bool TryOpen(string? url);

    bool TryOpenIfModifierKeyActivated(string? url);
}
