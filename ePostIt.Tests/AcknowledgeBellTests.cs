using System.Drawing;
using System.Windows.Forms;
using ePostIt.Alarms;
using ePostIt.Notes;

namespace ePostIt.Tests;

/// <summary>
/// A ringing note is acknowledged by clicking its filled red bell, left of its alarm bell
/// (see Acknowledge in docs/GLOSSARY.md).
/// </summary>
public sealed class AcknowledgeBellTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ePostIt.Tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_note_that_is_not_ringing_shows_no_acknowledge_bell()
    {
        var visible = OnShownNote(null, form => AcknowledgeBell(form).Visible);

        Assert.False(visible);
    }

    [Fact]
    public void A_ringing_note_shows_a_red_acknowledge_bell_left_of_its_alarm_bell()
    {
        var (visible, color, bell, alarmBell) = OnShownNote(null, form =>
        {
            form.SetRinging(true);
            var bell = AcknowledgeBell(form);
            return (bell.Visible, bell.ForeColor, bell.Bounds, AlarmBell(form).Bounds);
        });

        Assert.True(visible);
        Assert.Equal(Color.Firebrick, color);
        Assert.True(bell.Right <= alarmBell.Left, $"The acknowledge bell {bell} is not left of the alarm bell {alarmBell}.");
        Assert.Equal(alarmBell.Top, bell.Top);
    }

    [Fact]
    public void The_acknowledge_bell_is_red_again_the_next_time_the_note_rings()
    {
        var color = OnShownNote(null, form =>
        {
            form.SetRinging(true);
            // A click hides the bell while the cursor is still on it, so the hover colour may be all it has.
            AcknowledgeBell(form).ForeColor = SystemColors.HotTrack;
            form.SetRinging(false);
            form.SetRinging(true);
            return AcknowledgeBell(form).ForeColor;
        });

        Assert.Equal(Color.Firebrick, color);
    }

    [Fact]
    public void A_ringing_note_has_no_OK_button()
    {
        var buttons = OnShownNote(null, form =>
        {
            form.SetRinging(true);
            return form.Controls.OfType<Button>().Count();
        });

        Assert.Equal(0, buttons);
    }

    [Fact]
    public void The_alarm_bell_of_a_ringing_note_keeps_its_usual_color()
    {
        var alarm = new NoteAlarm(new RepeatingAlarm(new DailyPattern(), new TimeOnly(9, 0)), DateTimeOffset.Now);

        var color = OnShownNote(alarm, form =>
        {
            form.SetRinging(true);
            return AlarmBell(form).ForeColor;
        });

        Assert.Equal(SystemColors.ControlText, color);
    }

    [Fact]
    public void Clicking_the_acknowledge_bell_ends_the_ringing_and_the_one_time_alarm()
    {
        var alarm = new NoteAlarm(new OneTimeAlarm(DateTime.Now.AddMinutes(-1)), DateTimeOffset.Now.AddHours(-1));

        var (acknowledged, ringing, bellVisible) = OnShownNote(alarm, form =>
        {
            var acknowledged = false;
            form.Acknowledged += (_, _) => acknowledged = true;
            form.SetRinging(true);

            Click(AcknowledgeBell(form));

            return (acknowledged, form.IsRinging, AcknowledgeBell(form).Visible);
        });

        Assert.True(acknowledged);
        Assert.False(ringing);
        Assert.False(bellVisible);
        Assert.Null(NoteData.Load(NoteFile)!.Alarm);
    }

    private string NoteFile => Path.Combine(_folder, "note.json");

    private static Label AcknowledgeBell(NoteForm form) =>
        form.Controls.OfType<Label>().Single(l => l.Name == "acknowledgeLabel");

    private static Label AlarmBell(NoteForm form) =>
        form.Controls.OfType<Label>().Single(l => l.Name == "alarmLabel");

    /// <summary>
    /// Clicks a control through WinForms' own InvokeOnClick. A synthetic mouse press and release
    /// doesn't do: WinForms only counts it as a click when the real cursor is over the control.
    /// </summary>
    private static void Click(Control control) => Clicker.Press(control);

    private sealed class Clicker : Control
    {
        public static void Press(Control control)
        {
            using var clicker = new Clicker();
            clicker.InvokeOnClick(control, EventArgs.Empty);
        }
    }

    /// <summary>Shows a note with an alarm (WinForms wants a single-threaded apartment) and reads something from it.</summary>
    private T OnShownNote<T>(NoteAlarm? alarm, Func<NoteForm, T> read)
    {
        var data = new NoteData("hello", new NoteLocation(0, 0), Alarm: alarm);
        NoteData.Create(NoteFile, data);
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var form = new NoteForm(NoteFile, data) { ShowQuietly = true };
                form.Show();
                result = read(form);
                form.Close();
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
        return result;
    }
}
