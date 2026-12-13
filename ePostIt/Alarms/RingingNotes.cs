namespace ePostIt.Alarms;

/// <summary>
/// The notes ringing on this computer, and which of them go off at each check.
/// Time, the time zone and the alarms all come from the caller, so the rules can be
/// tested without the computer's clock or the note files. A note is identified by a
/// key the caller chooses (compared without case); this class doesn't interpret it.
/// </summary>
public sealed class RingingNotes
{
    /// <summary>Ringing notes (by key) and the alarm time each one last went off for.</summary>
    private Dictionary<string, DateTimeOffset> _ringing = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Notes with a startup alarm that went off when ePostIt started on this computer and
    /// aren't acknowledged yet. Their ringing belongs to this computer and isn't saved.
    /// </summary>
    private readonly HashSet<string> _startupRinging = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The first check, when ePostIt starts: startup alarms and missed alarms go off.
    /// <paramref name="alarms"/> holds every note that has an alarm; a note left out has none.
    /// </summary>
    public RingingCheck Start(IReadOnlyDictionary<string, NoteAlarm> alarms, DateTimeOffset now, TimeZoneInfo zone) =>
        Check(alarms, now, zone, starting: true);

    /// <summary>Every check after <see cref="Start"/>: which notes go off now.</summary>
    public RingingCheck Check(IReadOnlyDictionary<string, NoteAlarm> alarms, DateTimeOffset now, TimeZoneInfo zone) =>
        Check(alarms, now, zone, starting: false);

    private RingingCheck Check(IReadOnlyDictionary<string, NoteAlarm> alarms, DateTimeOffset now, TimeZoneInfo zone, bool starting)
    {
        var ringing = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
        var wentOff = new List<string>();
        var startupNotes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        DateTimeOffset? next = null;

        foreach (var (note, noteAlarm) in alarms)
        {
            if (noteAlarm.Alarm is StartupAlarm)
            {
                startupNotes.Add(note);
                if (starting && _startupRinging.Add(note)) wentOff.Add(note);
                continue;
            }

            if (AlarmSchedule.LatestDue(noteAlarm.Alarm, noteAlarm.Since, now, zone) is { } due)
            {
                ringing[note] = due;
                // New, or come due again while still ringing: it goes off (again).
                if (!_ringing.TryGetValue(note, out var wentOffFor) || wentOffFor != due) wentOff.Add(note);
            }

            var after = noteAlarm.Since > now ? noteAlarm.Since : now;
            if (AlarmSchedule.Next(noteAlarm.Alarm, after, zone) is { } n && (next is null || n < next)) next = n;
        }

        _ringing = ringing;
        // A startup alarm removed or changed to another kind stops ringing, as does a deleted note.
        _startupRinging.IntersectWith(startupNotes);
        return new RingingCheck(wentOff, next);
    }

    public bool IsRinging(string note) => _ringing.ContainsKey(note) || _startupRinging.Contains(note);

    /// <summary>
    /// Ends a startup alarm's ringing on this computer. Other alarms are acknowledged in
    /// their note file: they stop ringing at the next check that gets the new "since".
    /// </summary>
    public void Acknowledge(string note) => _startupRinging.Remove(note);
}

/// <summary>The result of one check of <see cref="RingingNotes"/>.</summary>
/// <param name="WentOff">Notes (by key) that went off in this check, new or again.</param>
/// <param name="NextAlarm">The earliest time any alarm goes off next; null if none does.</param>
public sealed record RingingCheck(IReadOnlyList<string> WentOff, DateTimeOffset? NextAlarm);
