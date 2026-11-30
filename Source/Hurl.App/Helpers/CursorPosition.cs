using System;
using System.Runtime.InteropServices;

namespace Hurl.App.Helpers;

internal static class CursorPosition
{
    private const uint MonitorDefaultToNearest = 0x00000002;

    public static bool TryGetPosition(out NativeMethods.ScreenPoint cursor) =>
        NativeMethods.GetCursorPos(out cursor);

    public static NativeMethods.Rect? GetMonitorWorkArea(NativeMethods.ScreenPoint cursor)
    {
        var monitor = NativeMethods.MonitorFromPoint(cursor, MonitorDefaultToNearest);
        NativeMethods.MonitorInfo monitorInfo = new()
        {
            CbSize = Marshal.SizeOf<NativeMethods.MonitorInfo>()
        };

        return monitor != IntPtr.Zero && NativeMethods.GetMonitorInfo(monitor, ref monitorInfo)
            ? monitorInfo.RcWork
            : null;
    }
}
