using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using Point = System.Windows.Point;

namespace WindowsEdgeLight;

internal static class CaretNative
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct NativePoint { internal int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { internal int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        internal uint Size, Flags;
        internal nint Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        internal NativeRect CaretRect;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct KeyboardInput
    {
        internal uint Key, ScanCode, Flags, Time;
        internal nuint ExtraInfo;
    }

    internal delegate nint KeyboardProc(int code, nint message, nint data);
    internal delegate void WinEventProc(nint hook, uint eventId, nint window, int objectId, int childId, uint threadId, uint time);

    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", SetLastError = true)] internal static extern nint SetWindowsHookEx(int type, KeyboardProc callback, nint module, uint threadId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] internal static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll", SetLastError = true)] internal static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] internal static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);
    [DllImport("user32.dll", SetLastError = true)] internal static extern nint SetWinEventHook(uint first, uint last, nint module, WinEventProc callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll", SetLastError = true)] internal static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool ClientToScreen(nint window, ref NativePoint point);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool LogicalToPhysicalPointForPerMonitorDPI(nint window, ref NativePoint point);
    [DllImport("user32.dll")] private static extern nint GetWindowDpiAwarenessContext(nint window);
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetThreadDpiAwarenessContext(nint context);

    internal static bool TryGetFocus(nint foreground, out nint focus)
    {
        var info = new GuiThreadInfo { Size = (uint)Marshal.SizeOf<GuiThreadInfo>() };
        bool success = foreground != 0 && GetGUIThreadInfo(GetWindowThreadProcessId(foreground, out _), ref info);
        focus = success ? info.Focus : 0;
        return focus != 0 && GetAncestor(focus, 2) == foreground;
    }

    internal static Point? GetCaret(nint foreground, nint focus)
    {
        var info = new GuiThreadInfo { Size = (uint)Marshal.SizeOf<GuiThreadInfo>() };
        if (!GetGUIThreadInfo(GetWindowThreadProcessId(foreground, out _), ref info))
        {
            LogLastError("GetGUIThreadInfo");
            return null;
        }
        if (info.Focus != focus || info.Caret == 0 || GetAncestor(info.Caret, 2) != foreground
            || info.CaretRect.Bottom <= info.CaretRect.Top || info.CaretRect.Right < info.CaretRect.Left)
            return null;

        var start = new NativePoint { X = info.CaretRect.Left, Y = info.CaretRect.Top };
        var end = new NativePoint { X = info.CaretRect.Right, Y = info.CaretRect.Bottom };
        // rcCaret is expressed in the target window's logical coordinate system.
        nint previous = SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(info.Caret));
        if (previous == 0)
        {
            LogLastError("SetThreadDpiAwarenessContext");
            return null;
        }
        try
        {
            if (!ClientToScreen(info.Caret, ref start) || !ClientToScreen(info.Caret, ref end)
                || !LogicalToPhysicalPointForPerMonitorDPI(info.Caret, ref start)
                || !LogicalToPhysicalPointForPerMonitorDPI(info.Caret, ref end))
            {
                LogLastError("Caret coordinate conversion");
                return null;
            }
        }
        finally
        {
            if (SetThreadDpiAwarenessContext(previous) == 0)
                LogLastError("Restore thread DPI context");
        }
        return new Point(((double)start.X + end.X) / 2, ((double)start.Y + end.Y) / 2);
    }

    internal static void LogLastError(string operation) =>
        Debug.WriteLine($"{operation} failed: {new Win32Exception(Marshal.GetLastWin32Error()).Message}");
}
