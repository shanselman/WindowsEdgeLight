using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using Point = System.Windows.Point;

namespace WindowsEdgeLight;

internal static partial class CaretNative
{
    internal delegate nint KeyboardProc(int code, nint message, nint data);
    internal delegate void WinEventProc(nint hook, uint eventId, nint window, int objectId, int childId, uint threadId, uint time);

    [LibraryImport("user32.dll")]
    internal static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    internal static partial nint GetAncestor(nint window, uint flags);

    [LibraryImport("user32.dll")]
    internal static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    [LibraryImport("user32.dll")]
    internal static partial short GetAsyncKeyState(int key);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExA", SetLastError = true)]
    internal static partial nint SetWindowsHookEx(int type, KeyboardProc callback, nint module, uint threadId);

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint GetModuleHandle(string? name);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnhookWindowsHookEx(nint hook);

    [LibraryImport("user32.dll")]
    internal static partial nint CallNextHookEx(nint hook, int code, nint message, nint data);

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial nint SetWinEventHook(uint first, uint last, nint module, WinEventProc callback, uint process, uint thread, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnhookWinEvent(nint hook);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ClientToScreen(nint window, ref NativePoint point);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool LogicalToPhysicalPointForPerMonitorDPI(nint window, ref NativePoint point);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindowDpiAwarenessContext(nint window);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint SetThreadDpiAwarenessContext(nint context);

    /// <summary>
    /// Attempts to retrieve the current focus window for a given foreground window, ensuring that the focus is valid and belongs to the same process.
    /// </summary>
    /// <param name="foreground">The handle to the foreground window.</param>
    /// <param name="focus">The handle to the focus window.</param>
    /// <returns>True if the focus window is valid and belongs to the same process; otherwise, false.</returns>
    internal static bool TryGetFocus(nint foreground, out nint focus)
    {
        var info = new GuiThreadInfo { Size = (uint)Marshal.SizeOf<GuiThreadInfo>() };
        bool success = foreground != 0 && GetGUIThreadInfo(GetWindowThreadProcessId(foreground, out _), ref info);
        focus = success ? info.Focus : 0;
        return focus != 0 && GetAncestor(focus, 2) == foreground;
    }

    /// <summary>
    /// Attempts to retrieve the caret position for a given foreground and focus window, ensuring that the caret is valid and belongs to the same process.
    /// </summary>
    /// <param name="foreground">The handle to the foreground window.</param>
    /// <param name="focus">The handle to the focus window.</param>
    /// <returns>The position of the caret as a Point if valid; otherwise, null.</returns>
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

    /// <summary>
    /// Logs the last Win32 error message for a given operation, providing diagnostic information for debugging purposes.
    /// </summary>
    /// <param name="operation">The name of the operation that failed.</param>
    internal static void LogLastError(string operation) =>
        Debug.WriteLine($"{operation} failed: {new Win32Exception(Marshal.GetLastWin32Error()).Message}");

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
}
