using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ePostIt.Tray;

/// <summary>
/// Raises <see cref="ApplicationLeft"/> when the user leaves the application: a window
/// of another application comes to the foreground. The taskbar and its notification
/// area (tray icons, the "show hidden icons" flyout) don't count, so clicking our tray
/// icon doesn't count as leaving.
/// </summary>
/// <remarks>
/// Uses a system-wide foreground-change hook, so it also works when none of our windows
/// was ever active. The hook calls back on the thread that created it (via its message
/// loop), so create this on the UI thread.
/// </remarks>
internal sealed class ForegroundWatcher : IDisposable
{
    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;

    /// <summary>Window classes of the taskbar and its tray/overflow areas (Windows 10 and 11).</summary>
    private static readonly HashSet<string> TaskbarClasses =
    [
        "Shell_TrayWnd",                        // main taskbar
        "Shell_SecondaryTrayWnd",               // taskbar on other monitors
        "NotifyIconOverflowWindow",             // hidden icons flyout, Windows 10
        "TopLevelWindowForOverflowXamlIsland",  // hidden icons flyout, Windows 11
    ];

    private delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module, WinEventProc callback, uint processId, uint threadId, uint flags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder className, int maxCount);

    // Kept in a field so the garbage collector doesn't free the callback while Windows still uses it.
    private readonly WinEventProc _callback;
    private readonly IntPtr _hook;
    private readonly SynchronizationContext _uiContext;
    private bool _checkPending;

    /// <summary>The user switched to a window outside this application (other than the taskbar).</summary>
    public event EventHandler? ApplicationLeft;

    public ForegroundWatcher()
    {
        _uiContext = SynchronizationContext.Current
            ?? throw new InvalidOperationException("Create the ForegroundWatcher on the UI thread.");
        _callback = OnForegroundChanged;
        _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _callback, 0, 0, WINEVENT_OUTOFCONTEXT);
    }

    private void OnForegroundChanged(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        // Foreground changes can come in quick bursts; look once things have settled,
        // and at whatever is in front by then rather than at this event's window.
        if (_checkPending) return;
        _checkPending = true;
        _uiContext.Post(_ =>
        {
            _checkPending = false;
            if (IsOutsideApplication(GetForegroundWindow()))
            {
                ApplicationLeft?.Invoke(this, EventArgs.Empty);
            }
        }, null);
    }

    private static bool IsOutsideApplication(IntPtr hwnd)
    {
        // No foreground window happens briefly during switches; don't treat it as leaving.
        if (hwnd == IntPtr.Zero) return false;

        GetWindowThreadProcessId(hwnd, out var processId);
        if (processId == Environment.ProcessId) return false;

        var className = new StringBuilder(256);
        GetClassName(hwnd, className, className.Capacity);
        return !TaskbarClasses.Contains(className.ToString());
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) UnhookWinEvent(_hook);
    }
}
