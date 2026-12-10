namespace ePostIt.Alarms;

/// <summary>
/// A moment set on a note at which it goes off. One of three kinds:
/// <see cref="OneTimeAlarm"/>, <see cref="RepeatingAlarm"/> or <see cref="StartupAlarm"/>.
/// Times are wall-clock times in the local time zone of the computer the note is on.
/// </summary>
public abstract record Alarm;

/// <summary>An alarm at a single date and time (to the minute, local time).</summary>
public sealed record OneTimeAlarm(DateTime At) : Alarm;

/// <summary>An alarm that goes off at <paramref name="Time"/> on the days its pattern picks.</summary>
public sealed record RepeatingAlarm(RepeatPattern Pattern, TimeOnly Time) : Alarm;

/// <summary>An alarm that goes off whenever ePostIt starts, on that computer only.</summary>
public sealed record StartupAlarm : Alarm;

/// <summary>Which days a <see cref="RepeatingAlarm"/> goes off on.</summary>
public abstract record RepeatPattern
{
    /// <summary>Whether the alarm goes off on <paramref name="date"/>.</summary>
    public abstract bool Includes(DateOnly date);
}

public sealed record DailyPattern : RepeatPattern
{
    public override bool Includes(DateOnly date) => true;
}

/// <summary>Every week on one or more weekdays.</summary>
public sealed record WeeklyPattern(WeekDays Days) : RepeatPattern
{
    public override bool Includes(DateOnly date) => Days.Contains(date.DayOfWeek);
}

/// <summary>
/// Every month on <paramref name="Day"/> (1–31). In a month without that day, the
/// month's last day.
/// </summary>
public sealed record MonthlyPattern(int Day) : RepeatPattern
{
    public override bool Includes(DateOnly date) =>
        date.Day == Math.Min(Day, DateTime.DaysInMonth(date.Year, date.Month));
}

[Flags]
public enum WeekDays
{
    None = 0,
    Monday = 1 << 0,
    Tuesday = 1 << 1,
    Wednesday = 1 << 2,
    Thursday = 1 << 3,
    Friday = 1 << 4,
    Saturday = 1 << 5,
    Sunday = 1 << 6,
}

public static class WeekDaysExtensions
{
    /// <summary>The flag for one day of the week.</summary>
    public static WeekDays ToWeekDays(this DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => WeekDays.Monday,
        DayOfWeek.Tuesday => WeekDays.Tuesday,
        DayOfWeek.Wednesday => WeekDays.Wednesday,
        DayOfWeek.Thursday => WeekDays.Thursday,
        DayOfWeek.Friday => WeekDays.Friday,
        DayOfWeek.Saturday => WeekDays.Saturday,
        _ => WeekDays.Sunday,
    };

    public static bool Contains(this WeekDays days, DayOfWeek day) => (days & day.ToWeekDays()) != 0;
}

/// <summary>
/// The alarm saved in a note file.
/// </summary>
/// <param name="Since">
/// Alarm times at or before this moment don't go off: it is when the alarm was set,
/// or when it was last acknowledged. A note is ringing while an alarm time after it
/// has passed. Not used by startup alarms, whose ringing isn't saved.
/// </param>
public sealed record NoteAlarm(Alarm Alarm, DateTimeOffset Since);
