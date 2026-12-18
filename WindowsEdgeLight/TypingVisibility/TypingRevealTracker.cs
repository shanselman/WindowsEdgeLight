using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace WindowsEdgeLight;

internal sealed class TypingRevealTracker : IDisposable
{
    private const int KeyboardHook = 13;
    private const uint ForegroundEvent = 0x0003;
    private const uint FocusEvent = 0x8005;
    private const uint SkipOwnProcess = 0x0002;
    private readonly Thread thread;
    private readonly Action<string> reportFailure;
    private readonly TaskCompletionSource<Dispatcher> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CaretNative.KeyboardProc keyboardCallback;
    private readonly CaretNative.WinEventProc eventCallback;
    private readonly List<nint> eventHooks = new();
    private readonly HashSet<uint> modifiers = new();
    private AutomationCaretWorker? automation;
    private DispatcherTimer? timer;
    private nint keyboardHook, foreground, focus;
    private (nint Window, int Object, int Child)? lastFocusEvent;
    private long generation, lastActivity, lastQuery;
    private bool enabled;
    private long requestedRevision;
    private long activeRevision;
    private volatile CaretSample? sample;

    internal TypingRevealTracker(Action<string> reportFailure)
    {
        this.reportFailure = reportFailure;
        keyboardCallback = OnKeyboard;
        eventCallback = OnWinEvent;
        thread = new Thread(Run) { IsBackground = true, Name = "Typing reveal input" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    internal event Action? SampleChanged;

    internal CaretSample? Sample => Volatile.Read(ref activeRevision) == Volatile.Read(ref requestedRevision) ? sample : null;

    /// <summary>
    /// Publishes a new caret sample, updating the current sample and notifying subscribers if the sample has changed.
    /// </summary>
    /// <param name="value">The new caret sample to publish.</param>
    private void Publish(CaretSample? value)
    {
        var previous = sample;
        sample = value;
        if (previous?.Center != value?.Center || previous?.LastActivity != value?.LastActivity)
            SampleChanged?.Invoke();
    }

    /// <summary>
    /// Runs the main loop for the typing reveal tracker, initializing the dispatcher and timer, and handling keyboard and focus events to track typing activity and caret position.
    /// </summary>
    private void Run()
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Background, (_, _) => Refresh(), dispatcher);
        timer.Stop();
        ready.SetResult(dispatcher);
        Dispatcher.Run();
        RemoveHooks();
        automation?.Dispose();
    }

    /// <summary>
    /// Sets the enabled state of the typing reveal tracker, adding or removing hooks for keyboard and focus events as necessary, and reporting any failures to monitor typing activity.
    /// </summary>
    /// <param name="value">The new enabled state.</param>
    internal void SetEnabled(bool value)
    {
        long revision = Interlocked.Increment(ref requestedRevision);
        var dispatcher = ready.Task.GetAwaiter().GetResult();
        dispatcher.BeginInvoke(() =>
        {
            Invalidate();
            Volatile.Write(ref activeRevision, revision);
            if (enabled == value)
                return;
            enabled = value;
            if (!value)
            {
                RemoveHooks();
                return;
            }

            keyboardHook = CaretNative.SetWindowsHookEx(KeyboardHook, keyboardCallback, CaretNative.GetModuleHandle(null), 0);
            if (keyboardHook == 0)
            {
                CaretNative.LogLastError("Typing reveal keyboard hook");
                reportFailure("Typing activity could not be monitored. Mouse reveal is still available.");
                enabled = false;
                return;
            }

            foreach (uint eventId in new uint[] { ForegroundEvent, FocusEvent })
            {
                var hook = CaretNative.SetWinEventHook(eventId, eventId, 0, eventCallback, 0, 0, SkipOwnProcess);
                if (hook == 0)
                {
                    CaretNative.LogLastError("Typing reveal accessibility event hook");
                    reportFailure("Caret changes could not be monitored. Mouse reveal is still available.");
                    enabled = false;
                    RemoveHooks();
                    return;
                }
                eventHooks.Add(hook);
            }
            modifiers.Clear();
            foreach (uint key in new uint[] { 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C })
                if (CaretNative.GetAsyncKeyState((int)key) < 0)
                    modifiers.Add(key);
        });
    }

    /// <summary>
    /// Handles keyboard events to track typing activity, updating the last activity timestamp and starting the refresh timer when a typing key is pressed, while also managing modifier key states.
    /// </summary>
    /// <param name="code">The hook code.</param>
    /// <param name="message">The keyboard message.</param>
    /// <param name="data">A pointer to a KeyboardInput structure.</param>
    /// <returns>The result of CallNextHookEx.</returns>
    private nint OnKeyboard(int code, nint message, nint data)
    {
        if (code >= 0 && enabled)
        {
            var input = Marshal.PtrToStructure<CaretNative.KeyboardInput>(data);
            bool down = message == 0x0100 || message == 0x0104;
            bool up = message == 0x0101 || message == 0x0105;
            bool modifier = input.Key is >= 0xA0 and <= 0xA5 or 0x5B or 0x5C;
            if (modifier)
            {
                if (down) modifiers.Add(input.Key);
                if (up) modifiers.Remove(input.Key);
            }
            else if (down && RevealPolicy.IsTypingKey(input.Key,
                modifiers.Contains(0xA2) || modifiers.Contains(0xA3),
                modifiers.Contains(0xA4) || modifiers.Contains(0xA5),
                modifiers.Contains(0x5B) || modifiers.Contains(0x5C), modifiers.Contains(0xA5)))
            {
                lastActivity = Environment.TickCount64;
                timer!.Start();
            }
        }
        return CaretNative.CallNextHookEx(keyboardHook, code, message, data);
    }

    /// <summary>
    /// Handles WinEvent callbacks for foreground and focus changes, invalidating the current caret sample when necessary based on native focus changes and previous focus events, and updating the last focus event state.
    /// </summary>
    /// <param name="hook">The handle to the event hook.</param>
    /// <param name="eventId">The identifier of the event.</param>
    /// <param name="window">The handle to the window that generated the event.</param>
    /// <param name="objectId">The identifier of the object that generated the event.</param>
    /// <param name="childId">The identifier of the child object that generated the event.</param>
    /// <param name="threadId">The identifier of the thread that generated the event.</param>
    /// <param name="time">The timestamp of the event.</param>
    private void OnWinEvent(nint hook, uint eventId, nint window, int objectId, int childId, uint threadId, uint time)
    {
        if (eventId == ForegroundEvent)
        {
            if (window != foreground)
                Invalidate();
        }
        else if (eventId == FocusEvent && CaretNative.GetAncestor(window, 2) == CaretNative.GetForegroundWindow())
        {
            var target = (window, objectId, childId);
            bool nativeChanged = foreground != 0 && (CaretNative.GetForegroundWindow() != foreground
                || !CaretNative.TryGetFocus(foreground, out var currentFocus) || currentFocus != focus);
            // Activating a lazy accessibility provider can announce the existing focus.
            // Establish its first identity without canceling the keystroke that activated it.
            if (RevealPolicy.ShouldInvalidateFocus(nativeChanged, lastFocusEvent, target))
                Invalidate();
            lastFocusEvent = target;
        }
    }

    /// <summary>
    /// Invalidates the current caret sample, clearing the foreground and focus windows, resetting the last focus event and last activity timestamp, stopping the refresh timer, and incrementing the generation counter to indicate that the sample is no longer valid.
    /// </summary>
    private void Invalidate()
    {
        generation++;
        Publish(null);
        foreground = focus = 0;
        lastFocusEvent = null;
        lastActivity = 0;
        timer?.Stop();
    }

    /// <summary>
    /// Refreshes the current caret sample by checking the current foreground and focus windows, retrieving the caret position if available, and publishing a new caret sample or invalidating the sample if necessary. This method also queries the automation worker for the latest caret information when appropriate.
    /// </summary>
    private void Refresh()
    {
        long now = Environment.TickCount64;
        if (!enabled || RevealPolicy.Strength(now, lastActivity) <= 0)
        {
            Publish(null);
            timer!.Stop();
            return;
        }
        nint current = CaretNative.GetForegroundWindow();
        if (!CaretNative.TryGetFocus(current, out nint currentFocus))
        {
            Invalidate();
            return;
        }
        if (foreground != current || focus != currentFocus)
        {
            generation++;
            Publish(null);
            // The first sample after typing adopts the focus; subsequent focus changes clear activity.
            if (foreground != 0)
            {
                Invalidate();
                return;
            }
            foreground = current;
            focus = currentFocus;
        }
        var center = CaretNative.GetCaret(foreground, focus);
        if (center != null)
        {
            Publish(new CaretSample(center.Value, now, lastActivity, generation));
            return;
        }

        automation ??= new AutomationCaretWorker();
        var result = automation.Latest;
        if (result != null && result.Request.Foreground == foreground && result.Request.Focus == focus
            && RevealPolicy.IsCurrent(now, result.Request.RequestedAt, result.Request.Generation, generation))
        {
            Publish(result.Center is { } point ? new CaretSample(point, result.Request.RequestedAt, lastActivity, generation) : null);
        }
        else
        {
            Publish(null);
        }
        if (now - lastQuery >= 100)
        {
            lastQuery = now;
            automation.Query(new(foreground, focus, generation, now));
        }
    }

    /// <summary>
    /// Removes all event hooks and clears the list of hooks.
    /// </summary>
    private void RemoveHooks()
    {
        foreach (nint hook in eventHooks)
            if (!CaretNative.UnhookWinEvent(hook))
                CaretNative.LogLastError("Remove typing reveal event hook");
        eventHooks.Clear();
        if (keyboardHook != 0)
        {
            if (!CaretNative.UnhookWindowsHookEx(keyboardHook))
                CaretNative.LogLastError("Remove typing reveal keyboard hook");
            keyboardHook = 0;
        }
        Invalidate();
    }

    public void Dispose()
    {
        ready.Task.GetAwaiter().GetResult().BeginInvokeShutdown(DispatcherPriority.Send);
        thread.Join(500);
    }
}
