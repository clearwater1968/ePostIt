using ePostIt.Alarms;
using ePostIt.Notes;
using Microsoft.Win32;

namespace ePostIt.Tray;

/// <summary>
/// Keeps time for the alarms of every note in the Data folder, whether the notes are
/// shown or hidden. See docs/adr/0002: it runs inside ePostIt, and works out from the
/// note files which notes are ringing; going off writes nothing.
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

    /// <summary>Ringing notes (by file) and the alarm time each one last went off for.</summary>
    private Dictionary<string, DateTimeOffset> _ringing = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Notes with a startup alarm that went off when ePostIt started on this computer and
    /// aren't acknowledged yet. Kept only in memory: their ringing belongs to this computer.
    /// </summary>
    private readonly HashSet<string> _startupRinging = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Set by <see cref="Start"/> until the first check, which makes startup alarms go off.</summary>
    private bool _starting;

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
    public void Start()
    {
        _starting = true;
        Check();
    }

    /// <summary>The note's alarm as its file had it at the last check; null if it has none.</summary>
    public NoteAlarm? AlarmOf(string file) => _alarms.GetValueOrDefault(file);

    public bool IsRinging(string file) => _ringing.ContainsKey(file) || _startupRinging.Contains(file);

    /// <summary>
    /// Ends a startup alarm's ringing on this computer. Other alarms are acknowledged in
    /// their note file; call <see cref="Check"/> after saving it.
    /// </summary>
    public void Acknowledge(string file) => _startupRinging.Remove(file);

    public void Check()
    {
        _timer.Stop();
        var now = DateTimeOffset.Now;
        var zone = TimeZoneInfo.Local;
        var ringing = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
        var wentOff = new List<string>();
        var startupFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        DateTimeOffset? next = null;

        foreach (var (file, noteAlarm) in ReadAlarms())
        {
            if (noteAlarm.Alarm is StartupAlarm)
            {
                startupFiles.Add(file);
                if (_starting && _startupRinging.Add(file)) wentOff.Add(file);
                continue;
            }

            if (AlarmSchedule.LatestDue(noteAlarm.Alarm, noteAlarm.Since, now, zone) is { } due)
            {
                ringing[file] = due;
                // New, or come due again while still ringing: it goes off (again).
                if (!_ringing.TryGetValue(file, out var wentOffFor) || wentOffFor != due) wentOff.Add(file);
            }

            var after = noteAlarm.Since > now ? noteAlarm.Since : now;
            if (AlarmSchedule.Next(noteAlarm.Alarm, after, zone) is { } n && (next is null || n < next)) next = n;
        }

        _starting = false;
        _ringing = ringing;
        // A startup alarm removed or changed to another kind stops ringing, as does a deleted note.
        _startupRinging.IntersectWith(startupFiles);

        var wait = next is { } t ? t - DateTimeOffset.Now : MaxWait;
        _timer.Interval = (int)Math.Clamp(wait.TotalMilliseconds + 50, 500, MaxWait.TotalMilliseconds);
        _timer.Start();

        Checked?.Invoke(this, new AlarmCheck(wentOff));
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
