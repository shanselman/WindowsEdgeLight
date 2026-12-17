using System.Windows;
using Point = System.Windows.Point;

namespace WindowsEdgeLight;

internal static class RevealPolicy
{
    internal const long HoldMilliseconds = 2500;
    internal const long FadeMilliseconds = 500;
    internal const long MaximumSampleAge = 250;

    internal static double Strength(long now, long lastActivity) =>
        Math.Clamp(1.0 - (double)(now - lastActivity - HoldMilliseconds) / FadeMilliseconds, 0, 1);

    internal static bool IsTypingKey(uint key, bool control, bool alt, bool windows, bool rightAlt)
    {
        if (windows || ((control || alt) && !(control && rightAlt)))
            return false;

        return key is 0x08 or 0x0D or 0x20 or 0x2E or 0xE5 or 0xE7
            || key is >= 0x30 and <= 0x39
            || key is >= 0x41 and <= 0x5A
            || key is >= 0x60 and <= 0x6F
            || key is >= 0xBA and <= 0xC0
            || key is >= 0xDB and <= 0xDF
            || key == 0xE2;
    }

    internal static Point ToLocal(Point physical, double originX, double originY, double dpiX, double dpiY) =>
        new((physical.X - originX) / dpiX, (physical.Y - originY) / dpiY);

    internal static bool IsCurrent(long now, long requestedAt, long resultGeneration, long generation) =>
        generation == resultGeneration && now >= requestedAt && now - requestedAt <= MaximumSampleAge;

    internal static bool ShouldInvalidateFocus(bool nativeFocusChanged,
        (nint Window, int Object, int Child)? previous, (nint Window, int Object, int Child) current) =>
        nativeFocusChanged || (previous.HasValue && previous.Value != current);
}

internal sealed record CaretSample(Point Center, long CapturedAt, long LastActivity, long Generation);
