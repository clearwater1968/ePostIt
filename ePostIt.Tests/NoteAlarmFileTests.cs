using ePostIt.Alarms;
using ePostIt.Notes;

namespace ePostIt.Tests;

/// <summary>An alarm saved to a note file loads back as it was set.</summary>
public sealed class NoteAlarmFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ePostIt.Tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static readonly DateTimeOffset Since = new(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(1));

    public static TheoryData<string, Alarm> Alarms => new()
    {
        { "One-time", new OneTimeAlarm(new DateTime(2026, 12, 24, 18, 0, 0)) },
        { "Daily", new RepeatingAlarm(new DailyPattern(), new TimeOnly(9, 0)) },
        { "Weekly", new RepeatingAlarm(new WeeklyPattern(WeekDays.Monday | WeekDays.Friday | WeekDays.Sunday), new TimeOnly(7, 45)) },
        { "Monthly", new RepeatingAlarm(new MonthlyPattern(31), new TimeOnly(23, 59)) },
    };

    private string NewNote()
    {
        var file = Path.Combine(_folder, "note.json");
        NoteData.Create(file, new NoteData("hello", new NoteLocation(10, 20)));
        return file;
    }

    [Theory]
    [MemberData(nameof(Alarms))]
    public void Saved_alarm_loads_back_unchanged(string name, Alarm alarm)
    {
        _ = name;
        var file = NewNote();

        NoteData.SaveAlarm(file, new NoteAlarm(alarm, Since));

        Assert.Equal(new NoteAlarm(alarm, Since), NoteData.Load(file)!.Alarm);
    }

    [Fact]
    public void Startup_alarm_loads_back_without_a_since()
    {
        var file = NewNote();

        NoteData.SaveAlarm(file, new NoteAlarm(new StartupAlarm(), Since));

        Assert.IsType<StartupAlarm>(NoteData.Load(file)!.Alarm!.Alarm);
        Assert.DoesNotContain("since", File.ReadAllText(file));
    }

    [Fact]
    public void Removing_the_alarm_keeps_the_rest_of_the_note()
    {
        var file = NewNote();
        NoteData.SaveAlarm(file, new NoteAlarm(new StartupAlarm(), Since));

        NoteData.SaveAlarm(file, null);

        var data = NoteData.Load(file)!;
        Assert.Null(data.Alarm);
        Assert.Equal("hello", data.Message);
        Assert.DoesNotContain("alarm", File.ReadAllText(file));
    }

    [Fact]
    public void Note_without_an_alarm_has_none()
    {
        Assert.Null(NoteData.Load(NewNote())!.Alarm);
    }

    [Fact]
    public void Alarm_that_cant_be_read_is_no_alarm_and_the_note_still_loads()
    {
        var file = Path.Combine(_folder, "broken.json");
        File.WriteAllText(file, """
            { "message": "hi", "location": { "left": 1, "top": 2 }, "alarm": { "kind": "daily", "time": 9 } }
            """);

        var data = NoteData.Load(file)!;

        Assert.Equal("hi", data.Message);
        Assert.Null(data.Alarm);
    }

    [Fact]
    public void Alarm_is_written_readably()
    {
        var file = NewNote();

        NoteData.SaveAlarm(file, new NoteAlarm(new RepeatingAlarm(new WeeklyPattern(WeekDays.Friday | WeekDays.Monday), new TimeOnly(9, 0)), Since));

        var text = File.ReadAllText(file);
        Assert.Contains("\"kind\": \"weekly\"", text);
        Assert.Contains("\"time\": \"09:00\"", text);
        Assert.Contains("\"since\": \"2026-12-10T10:00:00+01:00\"", text);
    }
}
