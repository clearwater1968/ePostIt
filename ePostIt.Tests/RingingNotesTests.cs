using ePostIt.Alarms;

namespace ePostIt.Tests;

/// <summary>
/// Which notes go off and which are ringing on this computer (see Going off, Ringing,
/// Startup alarm and Missed alarm in docs/GLOSSARY.md). Times are in Budapest time.
/// </summary>
public sealed class RingingNotesTests
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Budapest");

    private const string Note = "note-a";
    private const string OtherNote = "note-b";

    /// <summary>A local Budapest time as a moment.</summary>
    private static DateTimeOffset At(int month, int day, int hour, int minute) =>
        AlarmSchedule.ToMoment(new DateTime(2026, month, day, hour, minute, 0), Zone);

    private static NoteAlarm Daily(int hour, int minute, DateTimeOffset since) =>
        new(new RepeatingAlarm(new DailyPattern(), new TimeOnly(hour, minute)), since);

    private static Dictionary<string, NoteAlarm> Alarms(params (string Note, NoteAlarm Alarm)[] alarms) =>
        alarms.ToDictionary(a => a.Note, a => a.Alarm);

    [Fact]
    public void A_due_alarm_goes_off_once_and_keeps_ringing()
    {
        var ringing = new RingingNotes();
        var alarms = Alarms((Note, Daily(9, 0, since: At(12, 9, 12, 0))));

        var first = ringing.Check(alarms, At(12, 10, 9, 0), Zone);
        var second = ringing.Check(alarms, At(12, 10, 9, 1), Zone);

        Assert.Equal([Note], first.WentOff);
        Assert.Empty(second.WentOff);
        Assert.True(ringing.IsRinging(Note));
    }

    [Fact]
    public void A_ringing_note_goes_off_again_when_its_alarm_comes_due_again()
    {
        var ringing = new RingingNotes();
        var alarms = Alarms((Note, Daily(9, 0, since: At(12, 9, 12, 0))));
        ringing.Check(alarms, At(12, 10, 9, 0), Zone);

        var nextDay = ringing.Check(alarms, At(12, 11, 9, 0), Zone);

        Assert.Equal([Note], nextDay.WentOff);
        Assert.True(ringing.IsRinging(Note));
    }

    [Fact]
    public void A_later_since_ends_the_ringing()
    {
        // Acknowledged here or on another computer: the note file has a new "since".
        var ringing = new RingingNotes();
        ringing.Check(Alarms((Note, Daily(9, 0, since: At(12, 9, 12, 0)))), At(12, 10, 9, 0), Zone);

        var check = ringing.Check(Alarms((Note, Daily(9, 0, since: At(12, 10, 9, 30)))), At(12, 10, 9, 31), Zone);

        Assert.Empty(check.WentOff);
        Assert.False(ringing.IsRinging(Note));
    }

    private static NoteAlarm Startup() => new(new StartupAlarm(), DateTimeOffset.MinValue);

    [Fact]
    public void A_startup_alarm_goes_off_when_ePostIt_starts()
    {
        var ringing = new RingingNotes();

        var start = ringing.Start(Alarms((Note, Startup())), At(12, 10, 8, 0), Zone);

        Assert.Equal([Note], start.WentOff);
        Assert.True(ringing.IsRinging(Note));
    }

    [Fact]
    public void A_startup_alarm_does_not_go_off_at_a_later_check()
    {
        // E.g. a startup alarm set while ePostIt is running.
        var ringing = new RingingNotes();
        ringing.Start(Alarms(), At(12, 10, 8, 0), Zone);

        var check = ringing.Check(Alarms((Note, Startup())), At(12, 10, 8, 5), Zone);

        Assert.Empty(check.WentOff);
        Assert.False(ringing.IsRinging(Note));
    }

    [Fact]
    public void A_startup_alarm_keeps_ringing_after_later_checks()
    {
        var ringing = new RingingNotes();
        var alarms = Alarms((Note, Startup()));
        ringing.Start(alarms, At(12, 10, 8, 0), Zone);

        var check = ringing.Check(alarms, At(12, 10, 8, 5), Zone);

        Assert.Empty(check.WentOff);
        Assert.True(ringing.IsRinging(Note));
    }

    [Fact]
    public void Acknowledge_ends_a_startup_alarms_ringing()
    {
        var ringing = new RingingNotes();
        var alarms = Alarms((Note, Startup()), (OtherNote, Startup()));
        ringing.Start(alarms, At(12, 10, 8, 0), Zone);

        ringing.Acknowledge(Note);
        var check = ringing.Check(alarms, At(12, 10, 8, 5), Zone);

        Assert.Empty(check.WentOff);
        Assert.False(ringing.IsRinging(Note));
        Assert.True(ringing.IsRinging(OtherNote));
    }

    [Fact]
    public void A_startup_alarm_changed_to_another_kind_stops_ringing()
    {
        var ringing = new RingingNotes();
        ringing.Start(Alarms((Note, Startup())), At(12, 10, 8, 0), Zone);

        ringing.Check(Alarms((Note, Daily(9, 0, since: At(12, 10, 8, 4)))), At(12, 10, 8, 5), Zone);

        Assert.False(ringing.IsRinging(Note));
    }

    [Fact]
    public void A_startup_alarm_removed_stops_ringing()
    {
        var ringing = new RingingNotes();
        ringing.Start(Alarms((Note, Startup())), At(12, 10, 8, 0), Zone);

        ringing.Check(Alarms(), At(12, 10, 8, 5), Zone);

        Assert.False(ringing.IsRinging(Note));
    }

    [Fact]
    public void A_missed_alarm_goes_off_once_when_ePostIt_starts()
    {
        // Due at 9:00 on three days while ePostIt wasn't running.
        var ringing = new RingingNotes();

        var start = ringing.Start(Alarms((Note, Daily(9, 0, since: At(12, 7, 12, 0)))), At(12, 10, 14, 0), Zone);

        Assert.Equal([Note], start.WentOff);
        Assert.True(ringing.IsRinging(Note));
    }

    [Fact]
    public void Next_alarm_is_the_earliest_of_all_notes()
    {
        var ringing = new RingingNotes();
        var alarms = Alarms(
            (Note, Daily(11, 0, since: At(12, 9, 12, 0))),
            (OtherNote, Daily(10, 0, since: At(12, 9, 12, 0))));

        var check = ringing.Check(alarms, At(12, 10, 8, 0), Zone);

        Assert.Equal(At(12, 10, 10, 0), check.NextAlarm);
    }

    [Fact]
    public void Next_alarm_counts_only_times_after_since()
    {
        // Set at 9:30 on a computer whose clock is ahead of this one (8:00).
        var ringing = new RingingNotes();

        var check = ringing.Check(Alarms((Note, Daily(9, 0, since: At(12, 10, 9, 30)))), At(12, 10, 8, 0), Zone);

        Assert.Equal(At(12, 11, 9, 0), check.NextAlarm);
    }

    [Fact]
    public void There_is_no_next_alarm_with_only_startup_alarms()
    {
        var ringing = new RingingNotes();

        var check = ringing.Start(Alarms((Note, Startup())), At(12, 10, 8, 0), Zone);

        Assert.Null(check.NextAlarm);
    }

    [Fact]
    public void A_note_no_longer_given_stops_ringing()
    {
        // Deleted, or its alarm removed.
        var ringing = new RingingNotes();
        ringing.Check(Alarms((Note, Daily(9, 0, since: At(12, 9, 12, 0)))), At(12, 10, 9, 0), Zone);

        ringing.Check(Alarms(), At(12, 10, 9, 1), Zone);

        Assert.False(ringing.IsRinging(Note));
    }
}
