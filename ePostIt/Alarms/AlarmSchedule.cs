namespace ePostIt.Alarms;

/// <summary>
/// When alarms go off. Alarm times are local wall-clock times; these turn them into
/// moments in a given time zone, so the rules can be tested without the computer's clock.
/// </summary>
public static class AlarmSchedule
{
    /// <summary>
    /// How far a repeating alarm is looked for, back or ahead. A monthly alarm always
    /// has a time within two months; a weekly one with no days set has none.
    /// </summary>
    private const int SearchDays = 400;

    /// <summary>
    /// The first time <paramref name="alarm"/> goes off after <paramref name="after"/>,
    /// or null if it never does again (a past one-time alarm, a startup alarm, or a
    /// weekly alarm with no days).
    /// </summary>
    public static DateTimeOffset? Next(Alarm alarm, DateTimeOffset after, TimeZoneInfo zone)
    {
        switch (alarm)
        {
            case OneTimeAlarm oneTime:
                var at = ToMoment(oneTime.At, zone);
                return at > after ? at : null;

            case RepeatingAlarm repeating:
                var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(after, zone).DateTime);
                for (var i = 0; i <= SearchDays; i++, day = day.AddDays(1))
                {
                    if (OnDay(repeating, day, zone) is { } moment && moment > after) return moment;
                }
                return null;

            default:
                return null;
        }
    }

    /// <summary>
    /// The latest time <paramref name="alarm"/> was due after <paramref name="since"/>
    /// and at or before <paramref name="now"/>, or null if there is none. A note whose
    /// alarm has such a time is ringing; however many times were missed, this is one.
    /// </summary>
    public static DateTimeOffset? LatestDue(Alarm alarm, DateTimeOffset since, DateTimeOffset now, TimeZoneInfo zone)
    {
        switch (alarm)
        {
            case OneTimeAlarm oneTime:
                var at = ToMoment(oneTime.At, zone);
                return at > since && at <= now ? at : null;

            case RepeatingAlarm repeating:
                var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
                for (var i = 0; i <= SearchDays; i++, day = day.AddDays(-1))
                {
                    if (OnDay(repeating, day, zone) is not { } moment || moment > now) continue;
                    return moment > since ? moment : null;
                }
                return null;

            default:
                return null;
        }
    }

    /// <summary>The moment a repeating alarm goes off on <paramref name="day"/>, if it does.</summary>
    private static DateTimeOffset? OnDay(RepeatingAlarm alarm, DateOnly day, TimeZoneInfo zone) =>
        alarm.Pattern.Includes(day) ? ToMoment(day.ToDateTime(alarm.Time), zone) : null;

    /// <summary>
    /// The moment a local wall-clock time happens in <paramref name="zone"/>. A time the
    /// clocks skip (spring forward) becomes the first minute after the jump; a time that
    /// happens twice (fall back) is the first of the two.
    /// </summary>
    public static DateTimeOffset ToMoment(DateTime local, TimeZoneInfo zone)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        for (var i = 0; zone.IsInvalidTime(local) && i < 24 * 60; i++)
        {
            local = local.AddMinutes(1);
        }

        var offset = zone.IsAmbiguousTime(local)
            ? zone.GetAmbiguousTimeOffsets(local).Max()
            : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset);
    }
}
