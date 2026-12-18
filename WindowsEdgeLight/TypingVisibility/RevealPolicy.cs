using System.Windows;
using Point = System.Windows.Point;

namespace WindowsEdgeLight;

internal static class RevealPolicy
{
    internal const long HoldMilliseconds = 2500;
    internal const long FadeMilliseconds = 500;
    internal const long MaximumSampleAge = 250;

    /// <summary>
    /// Calculates the strength of the typing reveal effect based on the time since the last typing activity.
    /// </summary>
    /// <param name="now">The current time in milliseconds.</param>
    /// <param name="lastActivity">The time of the last typing activity in milliseconds.</param>
    /// <returns>The strength of the typing reveal effect, ranging from 0 to 1.</returns>
    internal static double Strength(long now, long lastActivity) =>
        Math.Clamp(1.0 - (double)(now - lastActivity - HoldMilliseconds) / FadeMilliseconds, 0, 1);

    /// <summary>
    /// Determines whether a given key press should be classified as typing input, excluding navigation and shortcut keys.
    /// </summary>
    /// <param name="key">The virtual key code of the key press.</param>
    /// <param name="control">Indicates whether the Control key is pressed.</param>
    /// <param name="alt">Indicates whether the Alt key is pressed.</param>
    /// <param name="windows">Indicates whether the Windows key is pressed.</param>
    /// <param name="rightAlt">Indicates whether the Right Alt (AltGr) key is pressed.</param>
    /// <returns>True if the key press is classified as typing input; otherwise, false.</returns>
    internal static bool IsTypingKey(uint key, bool control, bool alt, bool windows, bool rightAlt)
    {
        // Ignore shortcuts, but allow Ctrl+Right Alt (AltGr) for text entry.
        if (windows || ((control || alt) && !(control && rightAlt)))
            return false;

        // Match Windows virtual keys for text entry, editing, numpad, punctuation, and IME input.
        return key is 0x08 or 0x0D or 0x20 or 0x2E or 0xE5 or 0xE7
            || key is >= 0x30 and <= 0x39
            || key is >= 0x41 and <= 0x5A
            || key is >= 0x60 and <= 0x6F
            || key is >= 0xBA and <= 0xC0
            || key is >= 0xDB and <= 0xDF
            || key == 0xE2;
    }

    /// <summary>
    /// Converts a physical screen position to a local position relative to a specific monitor, taking into account the monitor's origin and DPI scaling.
    /// </summary>
    /// <param name="physical">The physical screen position.</param>
    /// <param name="originX">The X coordinate of the monitor's origin.</param>
    /// <param name="originY">The Y coordinate of the monitor's origin.</param>
    /// <param name="dpiX">The horizontal DPI scaling factor.</param>
    /// <param name="dpiY">The vertical DPI scaling factor.</param>
    /// <returns>The local position relative to the monitor.</returns>
    internal static Point ToLocal(Point physical, double originX, double originY, double dpiX, double dpiY) =>
        new((physical.X - originX) / dpiX, (physical.Y - originY) / dpiY);

    /// <summary>
    /// Determines whether a caret sample is still considered current based on its generation and age relative to the request time.
    /// </summary>
    /// <param name="now">The current time.</param>
    /// <param name="requestedAt">The time the caret sample was requested.</param>
    /// <param name="resultGeneration">The generation of the result.</param>
    /// <param name="generation">The generation of the caret sample.</param>
    /// <returns>True if the caret sample is still considered current; otherwise, false.</returns>
    internal static bool IsCurrent(long now, long requestedAt, long resultGeneration, long generation) =>
        generation == resultGeneration && now >= requestedAt && now - requestedAt <= MaximumSampleAge;

    /// <summary>
    /// Determines whether the focus should be invalidated based on native focus changes and previous focus events.
    /// </summary>
    /// <param name="nativeFocusChanged">Indicates whether the native focus has changed.</param>
    /// <param name="previous">The previous focus event.</param>
    /// <param name="current">The current focus event.</param>
    /// <returns>True if the focus should be invalidated; otherwise, false.</returns>
    internal static bool ShouldInvalidateFocus(bool nativeFocusChanged,
        (nint Window, int Object, int Child)? previous, (nint Window, int Object, int Child) current) =>
        nativeFocusChanged || (previous.HasValue && previous.Value != current);
}

internal sealed record CaretSample(Point Center, long CapturedAt, long LastActivity, long Generation);
