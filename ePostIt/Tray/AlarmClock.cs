using ePostIt.Alarms;
using ePostIt.Notes;
using Microsoft.Win32;

namespace ePostIt.Tray;

/// <summary>
/// Keeps time for the alarms of every note in the Data folder, whether the notes are
/// shown or hidden. See docs/adr/0002: it runs inside ePostIt, and works out from the
/// note files which notes are ringing; going off writes nothing. Which notes ring and
/// go off is decided by <see cref="RingingNotes"/>; this class gives it the note files,
/// the computer's clock and time zone, and checks again on time.
/// </summary>
/// <remarks>
/// It checks when ePostIt starts, at the next alarm time, at least once a minute (so
/// alarms changed in the files from outside are noticed), when the computer wakes and
/// when the clock or time zone changes. Create it on the UI thread.
/// </remarks>
internal sealed class AlarmClock : IDisposable
{
    /// <summary>The longest wait between checks.</summary>
    private static readonly TimeSpan MaxWait = TimeSpan.FromMinutes(1);

    private readonly string _dataFolder;
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly RingingNotes _ringing = new();

    /// <summary>After every check: which notes are ringing, and which of them just went off.</summary>
    public event EventHandler<AlarmCheck>? Checked;

    public AlarmClock(string dataFolder)
    {
        _dataFolder = dataFolder;
        _timer.Tick += (_, _) => Check();
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.TimeChanged += OnTimeChanged;
    }

    /// <summary>Starts keeping time: startup alarms and missed alarms go off now.</summary>
    public void Start() =>
        AfterCheck(_ringing.Start(ReadAlarms(), DateTimeOffset.Now, TimeZoneInfo.Local));

    /// <summary>The note's alarm as its file had it at the last check; null if it has none.</summary>
    public NoteAlarm? AlarmOf(string file) => _alarms.GetValueOrDefault(file);

    public bool IsRinging(string file) => _ringing.IsRinging(file);

    /// <summary>
    /// Ends a startup alarm's ringing on this computer. Other alarms are acknowledged in
    /// their note file; call <see cref="Check"/> after saving it.
    /// </summary>
    public void Acknowledge(string file) => _ringing.Acknowledge(file);

    public void Check() =>
        AfterCheck(_ringing.Check(ReadAlarms(), DateTimeOffset.Now, TimeZoneInfo.Local));

    /// <summary>Sets the timer for the next check and tells the tray what went off.</summary>
    private void AfterCheck(RingingCheck check)
    {
        _timer.Stop();
        var wait = check.NextAlarm is { } t ? t - DateTimeOffset.Now : MaxWait;
        _timer.Interval = (int)Math.Clamp(wait.TotalMilliseconds + 50, 500, MaxWait.TotalMilliseconds);
        _timer.Start();

        Checked?.Invoke(this, new AlarmCheck(check.WentOff));
    }

    /// <summary>The alarms last read, by file; a file that can't be read now keeps its last one.</summary>
    private Dictionary<string, NoteAlarm> _alarms = new(StringComparer.OrdinalIgnoreCase);

    private Dictionary<string, NoteAlarm> ReadAlarms()
    {
        var alarms = new Dictionary<string, NoteAlarm>(StringComparer.OrdinalIgnoreCase);
        var files = Directory.Exists(_dataFolder) ? Directory.GetFiles(_dataFolder, "*.json") : [];

        foreach (var file in files)
        {
            try
            {
                if (NoteData.Load(file)?.Alarm is { } alarm) alarms[file] = alarm;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                // Being written, or broken: keep what it had until the next check.
                if (_alarms.TryGetValue(file, out var last)) alarms[file] = last;
            }
        }
        return _alarms = alarms;
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) Check();
    }

    private void OnTimeChanged(object? sender, EventArgs e)
    {
        TimeZoneInfo.ClearCachedData();   // The time zone may be what changed.
        Check();
    }

    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.TimeChanged -= OnTimeChanged;
        _timer.Dispose();
    }
}

/// <summary>The result of one <see cref="AlarmClock.Check"/>.</summary>
/// <param name="WentOff">Notes (by file) that went off in this check, new or again.</param>
internal sealed record AlarmCheck(IReadOnlyList<string> WentOff);
