using ePostIt.Alarms;

namespace ePostIt.Tests;

/// <summary>The alarm dialog opens for every kind of alarm a note can have.</summary>
public sealed class AlarmDialogTests
{
    public static TheoryData<string, Alarm?> Alarms => new()
    {
        { "No alarm", null },
        { "One-time", new OneTimeAlarm(DateTime.Today.AddDays(2).AddHours(9)) },
        { "Daily", new RepeatingAlarm(new DailyPattern(), new TimeOnly(9, 0)) },
        { "Weekly", new RepeatingAlarm(new WeeklyPattern(WeekDays.Monday | WeekDays.Friday), new TimeOnly(9, 0)) },
        { "Monthly", new RepeatingAlarm(new MonthlyPattern(31), new TimeOnly(9, 0)) },
        { "Startup", new StartupAlarm() },
    };

    [Theory]
    [MemberData(nameof(Alarms))]
    public void Dialog_opens_with_the_notes_alarm(string name, Alarm? alarm)
    {
        _ = name;
        Exception? error = null;

        // WinForms wants a single-threaded apartment.
        var thread = new Thread(() =>
        {
            try
            {
                using var dialog = new AlarmDialog(alarm);
                dialog.CreateControl();
                dialog.PerformLayout();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(error);
    }

    [Fact]
    public void Dialog_shows_above_a_ringing_topmost_note()
    {
        bool topMost = false;
        var thread = new Thread(() =>
        {
            using var dialog = new AlarmDialog(null);
            topMost = dialog.TopMost;
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.True(topMost);
    }
}
