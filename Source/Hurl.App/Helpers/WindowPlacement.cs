using Microsoft.UI.Windowing;
using System;
using Windows.Graphics;

namespace Hurl.App.Helpers;

internal static class WindowPlacement
{
    public static void CenterInWorkArea(AppWindow window, NativeMethods.Rect workArea) =>
        MoveCentered(window, workArea, size => new PointInt32(
            workArea.Left + (workArea.Right - workArea.Left - size.Width) / 2,
            workArea.Top + (workArea.Bottom - workArea.Top - size.Height) / 2));

    public static void CenterOnPoint(
        AppWindow window, NativeMethods.ScreenPoint point, NativeMethods.Rect? workArea) =>
        MoveCentered(window, workArea, size => new PointInt32(
            point.X - size.Width / 2,
            point.Y - size.Height / 2));

    private static void MoveCentered(
        AppWindow window, NativeMethods.Rect? workArea, Func<SizeInt32, PointInt32> getPosition)
    {
        var size = window.Size;
        window.Move(GetConstrainedPosition(size));

        // Moving between monitors can change the window's pixel size.
        var movedSize = window.Size;
        if (size.Width != movedSize.Width || size.Height != movedSize.Height)
        {
            window.Move(GetConstrainedPosition(movedSize));
        }

        PointInt32 GetConstrainedPosition(SizeInt32 windowSize)
        {
            var position = getPosition(windowSize);
            return workArea is { } bounds
                ? new PointInt32(
                    Math.Clamp(position.X, bounds.Left, Math.Max(bounds.Left, bounds.Right - windowSize.Width)),
                    Math.Clamp(position.Y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - windowSize.Height)))
                : position;
        }
    }
}
