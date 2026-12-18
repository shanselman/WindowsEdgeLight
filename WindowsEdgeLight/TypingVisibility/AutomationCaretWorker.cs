using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows;
using Windows.Win32;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Accessibility;
using static Windows.Win32.UI.Accessibility.TextPatternRangeEndpoint;
using static Windows.Win32.UI.Accessibility.TextUnit;
using Point = System.Windows.Point;

namespace WindowsEdgeLight;

internal sealed class AutomationCaretWorker : IDisposable
{
    private const int UiaNotSupported = unchecked((int)0x80040204);

    private readonly BlockingCollection<Request> requests = new(1);
    private readonly Thread thread;
    private int busy;
    private volatile Result? result;

    internal AutomationCaretWorker()
    {
        thread = new Thread(Run) { IsBackground = true, Name = "Typing reveal accessibility" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }

    internal Result? Latest => result;

    /// <summary>
    /// Queues a request to retrieve the caret position for a given foreground and focus window, adding it to the blocking collection if the worker is not currently busy. The request will be processed by the background thread, which will attempt to read the caret position using UI Automation and update the latest result accordingly.
    /// </summary>
    /// <param name="request">The request containing the foreground and focus window information.</param>
    internal void Query(Request request)
    {
        if (Interlocked.CompareExchange(ref busy, 1, 0) == 0)
            requests.Add(request);
    }

    /// <summary>
    /// Runs the background thread that processes caret position requests using UI Automation, handling COM initialization and cleanup, and managing the lifecycle of the automation object. The method continuously retrieves requests from the blocking collection, attempts to read the caret position, and updates the latest result while handling exceptions and ensuring proper resource management.
    /// </summary>
    private void Run()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10))
        {
            Debug.WriteLine("Typing reveal accessibility requires Windows 10 or later.");
            return;
        }
        IUIAutomation2? automation = null;
        int? lastError = null;
        try
        {
            foreach (var request in requests.GetConsumingEnumerable())
            {
                try
                {
                    if (Environment.TickCount64 - request.RequestedAt > RevealPolicy.MaximumSampleAge)
                        continue;
                    if (automation == null)
                    {
                        PInvoke.CoCreateInstance<IUIAutomation2>(typeof(CUIAutomation8).GUID, null!,
                            CLSCTX.CLSCTX_INPROC_SERVER, out var created).ThrowOnFailure();
                        try
                        {
                            created.ConnectionTimeout = 100;
                            created.TransactionTimeout = 100;
                            automation = created;
                        }
                        finally
                        {
                            if (automation == null)
                                Marshal.ReleaseComObject(created);
                        }
                    }
                    result = new Result(request, ReadCaret(automation, request));
                }
                catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException)
                {
                    if (lastError != ex.HResult)
                    {
                        Debug.WriteLine($"Typing reveal accessibility query failed (HRESULT 0x{ex.HResult:X8}).");
                        lastError = ex.HResult;
                    }
                    result = new Result(request, null);
                }
                finally
                {
                    Volatile.Write(ref busy, 0);
                }
            }
        }
        finally
        {
            if (automation != null)
                Marshal.ReleaseComObject(automation);
            requests.Dispose();
        }
    }

    /// <summary>
    /// Attempts to read the caret position using UI Automation for a given foreground and focus window, returning the center point of the caret if available. The method handles various scenarios including degenerate ranges and adjacent glyph geometry, ensuring that the caret position is accurately determined based on the current text range and its attributes.
    /// </summary>
    /// <param name="automation">The UI Automation instance to use for retrieving the caret position.</param>
    /// <param name="request">The request containing the foreground and focus window information.</param>
    /// <returns>The center point of the caret if available; otherwise, null.</returns>
    [SupportedOSPlatform("windows8.0")]
    private static Point? ReadCaret(IUIAutomation2 automation, Request request)
    {
        var owned = new List<object>();
        T Own<T>(T value) where T : class
        {
            owned.Add(value);
            return value;
        }
        try
        {
            var focused = automation.GetFocusedElement();
            if (focused == null)
                return null;
            var element = Own(focused);
            if (!element.CurrentHasKeyboardFocus || element.CurrentIsOffscreen
                || CaretNative.GetForegroundWindow() != request.Foreground
                || !CaretNative.TryGetFocus(request.Foreground, out var focus) || focus != request.Focus)
                return null;

            var (patternObject, supportsCaretRange) = GetTextPattern(element.GetCurrentPattern);
            if (patternObject == null)
                return null;

            IUIAutomationTextRange caret;
            if (supportsCaretRange)
            {
                var pattern = (IUIAutomationTextPattern2)Own(patternObject);
                var range = pattern.GetCaretRange(out var active);
                if (range == null)
                    return null;
                caret = Own(range);
                if (!active)
                    return null;
            }
            else
            {
                var pattern = (IUIAutomationTextPattern)Own(patternObject);
                var ranges = pattern.GetSelection();
                if (ranges == null)
                    return null;
                var selections = Own(ranges);
                if (selections.Length != 1)
                    return null;
                var selected = selections.GetElement(0);
                if (selected == null)
                    return null;
                caret = Own(selected);
            }

            if (caret.CompareEndpoints(TextPatternRangeEndpoint_Start, caret, TextPatternRangeEndpoint_End) != 0
                || caret.GetAttributeValue(UIA_TEXTATTRIBUTE_ID.UIA_IsReadOnlyAttributeId) is true)
                return null;
            var rect = Bounds(caret);
            if (rect is Rect direct)
                return new Point(direct.X + direct.Width / 2, direct.Y + direct.Height / 2);

            // Degenerate ranges often have no bounds. Use adjacent glyph geometry only
            // when the provider supplies an unambiguous horizontal writing direction.
            if (caret.GetAttributeValue(UIA_TEXTATTRIBUTE_ID.UIA_TextFlowDirectionsAttributeId) is not int direction
                || direction is not (0 or 1))
                return null;
            var adjacent = Own(caret.Clone());
            bool following = adjacent.MoveEndpointByUnit(TextPatternRangeEndpoint_End, TextUnit_Character, 1) != 0;
            if (!following && adjacent.MoveEndpointByUnit(TextPatternRangeEndpoint_Start, TextUnit_Character, -1) == 0)
                return null;
            rect = Bounds(adjacent);
            if (rect is not Rect glyph)
                return null;
            var line = Own(caret.Clone());
            line.ExpandToEnclosingUnit(TextUnit_Line);
            if (Bounds(line) is not Rect lineBounds || Math.Abs(lineBounds.Top - glyph.Top) > 1)
                return null;
            bool rightEdge = !following != (direction == 1);
            return new Point(rightEdge ? glyph.Right : glyph.Left, glyph.Y + glyph.Height / 2);
        }
        finally
        {
            for (int i = owned.Count - 1; i >= 0; i--)
                Marshal.ReleaseComObject(owned[i]);
        }
    }

    internal static (object? Pattern, bool SupportsCaretRange) GetTextPattern(Func<UIA_PATTERN_ID, object?> getCurrentPattern)
    {
        var textPattern2 = TryPattern(UIA_PATTERN_ID.UIA_TextPattern2Id);
        return textPattern2 != null
            ? (textPattern2, true)
            : (TryPattern(UIA_PATTERN_ID.UIA_TextPatternId), false);

        object? TryPattern(UIA_PATTERN_ID pattern)
        {
            try
            {
                return getCurrentPattern(pattern);
            }
            catch (COMException ex) when (ex.HResult == UiaNotSupported)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Attempts to retrieve the bounding rectangle of a given text range, returning null if the range is degenerate or if the bounding rectangle cannot be determined. The method uses the IUIAutomationTextRange.GetBoundingRectangles method to obtain the rectangle coordinates and validates them for correctness.
    /// </summary>
    /// <param name="range">The text range for which to retrieve the bounding rectangle.</param>
    /// <returns>The bounding rectangle of the text range, or null if it cannot be determined.</returns>
    private static unsafe Rect? Bounds(IUIAutomationTextRange range)
    {
        SAFEARRAY* array = range.GetBoundingRectangles();
        if (array == null)
            return null;
        try
        {
            if (array->cDims != 1 || array->cbElements != sizeof(double) || array->rgsabound[0].cElements != 4 || array->pvData == null)
                return null;
            var values = new ReadOnlySpan<double>(array->pvData, 4);
            if (!double.IsFinite(values[0]) || !double.IsFinite(values[1]) || !double.IsFinite(values[2])
                || !double.IsFinite(values[3]) || values[2] < 0 || values[3] <= 0)
                return null;
            return new Rect(values[0], values[1], values[2], values[3]);
        }
        finally
        {
            PInvoke.SafeArrayDestroy(array).ThrowOnFailure();
        }
    }

    public void Dispose()
    {
        requests.CompleteAdding();
        // A provider can ignore COM timeouts. Never block the UI or create replacement workers.
        thread.Join(150);
    }

    internal sealed record Request(nint Foreground, nint Focus, long Generation, long RequestedAt);
    internal sealed record Result(Request Request, Point? Center);
}
