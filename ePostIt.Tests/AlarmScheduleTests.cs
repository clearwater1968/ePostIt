using ePostIt.Alarms;

namespace ePostIt.Tests;

/// <summary>
/// When alarms go off (see the Alarms section of docs/GLOSSARY.md). Times are in
/// Budapest time, which has daylight-saving changes to test against: in 2026 clocks
/// spring forward on 29 March (02:00 → 03:00) and fall back on 25 October (03:00 → 02:00).
/// </summary>
public sealed class AlarmScheduleTests
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Budapest");

    /// <summary>A local Budapest time as a moment.</summary>
    private static DateTimeOffset At(int month, int day, int hour, int minute, int year = 2026) =>
        AlarmSchedule.ToMoment(new DateTime(year, month, day, hour, minute, 0), Zone);

    private static RepeatingAlarm Daily(int hour, int minute) => new(new DailyPattern(), new TimeOnly(hour, minute));

    [Fact]
    public void Daily_alarm_next_goes_off_later_the_same_day()
    {
        var next = AlarmSchedule.Next(Daily(9, 0), At(12, 10, 8, 0), Zone);

        Assert.Equal(At(12, 10, 9, 0), next);
    }

    [Fact]
    public void Daily_alarm_next_goes_off_tomorrow_once_today_has_passed()
    {
        var next = AlarmSchedule.Next(Daily(9, 0), At(12, 10, 9, 0), Zone);

        Assert.Equal(At(12, 11, 9, 0), next);
    }

    [Fact]
    public void Weekly_alarm_goes_off_on_its_next_ticked_day()
    {
        // 10 Dec 2026 is a Thursday.
        var alarm = new RepeatingAlarm(new WeeklyPattern(WeekDays.Monday | WeekDays.Thursday), new TimeOnly(9, 0));

        Assert.Equal(At(12, 10, 9, 0), AlarmSchedule.Next(alarm, At(12, 10, 8, 0), Zone));
        Assert.Equal(At(12, 14, 9, 0), AlarmSchedule.Next(alarm, At(12, 10, 10, 0), Zone));
    }

    [Fact]
    public void Weekly_alarm_with_no_days_never_goes_off()
    {
        var alarm = new RepeatingAlarm(new WeeklyPattern(WeekDays.None), new TimeOnly(9, 0));

        Assert.Null(AlarmSchedule.Next(alarm, At(12, 10, 8, 0), Zone));
    }

    [Fact]
    public void Monthly_alarm_on_a_day_the_month_lacks_goes_off_on_its_last_day()
    {
        var alarm = new RepeatingAlarm(new MonthlyPattern(31), new TimeOnly(9, 0));

        Assert.Equal(At(2, 28, 9, 0, 2027), AlarmSchedule.Next(alarm, At(1, 31, 10, 0, 2027), Zone));
        Assert.Equal(At(2, 29, 9, 0, 2028), AlarmSchedule.Next(alarm, At(1, 31, 10, 0, 2028), Zone));
        Assert.Equal(At(4, 30, 9, 0), AlarmSchedule.Next(alarm, At(4, 1, 0, 0), Zone));
    }

    [Fact]
    public void One_time_alarm_goes_off_once()
    {
        var alarm = new OneTimeAlarm(new DateTime(2026, 12, 24, 18, 0, 0));

        Assert.Equal(At(12, 24, 18, 0), AlarmSchedule.Next(alarm, At(12, 10, 10, 0), Zone));
        Assert.Null(AlarmSchedule.Next(alarm, At(12, 24, 18, 0), Zone));
    }

    [Fact]
    public void Startup_alarm_has_no_time()
    {
        Assert.Null(AlarmSchedule.Next(new StartupAlarm(), At(12, 10, 10, 0), Zone));
        Assert.Null(AlarmSchedule.LatestDue(new StartupAlarm(), At(1, 1, 0, 0), At(12, 10, 10, 0), Zone));
    }

    [Fact]
    public void Note_is_not_ringing_before_its_time()
    {
        Assert.Null(AlarmSchedule.LatestDue(Daily(9, 0), since: At(12, 10, 8, 0), now: At(12, 10, 8, 59), Zone));
    }

    [Fact]
    public void Note_is_ringing_once_its_time_has_passed()
    {
        Assert.Equal(At(12, 10, 9, 0), AlarmSchedule.LatestDue(Daily(9, 0), since: At(12, 10, 8, 0), now: At(12, 10, 9, 0), Zone));
    }

    [Fact]
    public void New_alarm_only_counts_times_after_it_was_set()
    {
        // Set at 10:00 for 09:00 daily: today's 09:00 doesn't count, so it isn't ringing.
        var since = At(12, 10, 10, 0);

        Assert.Null(AlarmSchedule.LatestDue(Daily(9, 0), since, now: At(12, 10, 10, 1), Zone));
        Assert.Equal(At(12, 11, 9, 0), AlarmSchedule.Next(Daily(9, 0), since, Zone));
    }

    [Fact]
    public void Acknowledging_late_keeps_the_pattern()
    {
        // Went off at 09:00, acknowledged at 11:30: the next time is still 09:00 tomorrow.
        var acknowledged = At(12, 10, 11, 30);

        Assert.Null(AlarmSchedule.LatestDue(Daily(9, 0), acknowledged, now: At(12, 10, 11, 31), Zone));
        Assert.Equal(At(12, 11, 9, 0), AlarmSchedule.Next(Daily(9, 0), acknowledged, Zone));
    }

    [Fact]
    public void Missed_times_go_off_once_as_the_latest()
    {
        // Off from Monday to Thursday: one ringing, for Thursday's 09:00.
        var due = AlarmSchedule.LatestDue(Daily(9, 0), since: At(12, 7, 8, 0), now: At(12, 10, 14, 0), Zone);

        Assert.Equal(At(12, 10, 9, 0), due);
    }

    [Fact]
    public void Still_ringing_note_comes_due_again()
    {
        // Not acknowledged since Monday 09:00; on Tuesday at 09:00 the latest time moves on,
        // which is what makes it go off again.
        var since = At(12, 7, 8, 0);

        Assert.Equal(At(12, 7, 9, 0), AlarmSchedule.LatestDue(Daily(9, 0), since, now: At(12, 8, 8, 59), Zone));
        Assert.Equal(At(12, 8, 9, 0), AlarmSchedule.LatestDue(Daily(9, 0), since, now: At(12, 8, 9, 0), Zone));
    }

    [Fact]
    public void One_time_alarm_is_ringing_after_its_time_until_acknowledged()
    {
        var alarm = new OneTimeAlarm(new DateTime(2026, 12, 24, 18, 0, 0));
        var since = At(12, 10, 10, 0);

        Assert.Null(AlarmSchedule.LatestDue(alarm, since, now: At(12, 24, 17, 59), Zone));
        Assert.Equal(At(12, 24, 18, 0), AlarmSchedule.LatestDue(alarm, since, now: At(12, 26, 8, 0), Zone));
    }

    [Fact]
    public void Time_skipped_by_spring_forward_goes_off_when_the_clocks_jump()
    {
        var moment = AlarmSchedule.Next(Daily(2, 30), At(3, 28, 12, 0), Zone);

        // 02:30 doesn't exist on 29 March; it goes off at 03:00, the first minute after the jump.
        Assert.Equal(new DateTimeOffset(2026, 3, 29, 3, 0, 0, TimeSpan.FromHours(2)), moment);
    }

    [Fact]
    public void Time_repeated_by_fall_back_goes_off_only_the_first_time()
    {
        var first = AlarmSchedule.Next(Daily(2, 30), At(10, 24, 12, 0), Zone);

        // 02:30 happens twice on 25 October: first at +02:00 (summer time).
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 2, 30, 0, TimeSpan.FromHours(2)), first);
        // After it, the next is the following day, not the second 02:30.
        Assert.Equal(At(10, 26, 2, 30), AlarmSchedule.Next(Daily(2, 30), first!.Value, Zone));
    }

    [Fact]
    public void Alarm_set_long_ago_still_finds_its_latest_time()
    {
        var due = AlarmSchedule.LatestDue(Daily(9, 0), since: At(1, 1, 0, 0, 2020), now: At(12, 10, 10, 0), Zone);

        Assert.Equal(At(12, 10, 9, 0), due);
    }
}
