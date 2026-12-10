using System.Globalization;

namespace ePostIt.Alarms;

/// <summary>
/// The alarm settings dialog, opened from a note's bell. After OK, <see cref="Alarm"/>
/// holds the chosen alarm, or null for "No alarm".
/// </summary>
internal sealed class AlarmDialog : Form
{
    private enum Kind { None, OneTime, Repeating, Startup }
    private enum Pattern { Daily, Weekly, Monthly }

    private readonly ComboBox _kind = DropDown("No alarm", "One time", "Repeating", "When ePostIt starts");

    private readonly DateTimePicker _date = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly DateTimePicker _oneTimeTime = TimePicker();

    private readonly ComboBox _pattern = DropDown("Every day", "Every week", "Every month");
    private readonly DateTimePicker _repeatingTime = TimePicker();
    private readonly CheckBox[] _days;
    private readonly NumericUpDown _dayOfMonth = new() { Minimum = 1, Maximum = 31, Value = 1, Width = 50 };

    private readonly TableLayoutPanel _oneTimeRows;
    private readonly TableLayoutPanel _repeatingRows;
    private readonly FlowLayoutPanel _daysRow;
    private readonly FlowLayoutPanel _dayOfMonthRow;
    private readonly Label _hint = new() { AutoSize = true, ForeColor = Color.Firebrick, Margin = new Padding(3, 6, 3, 0) };
    private readonly Button _ok = new() { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };

    /// <summary>The alarm chosen with OK; null for no alarm.</summary>
    public Alarm? Alarm { get; private set; }

    public AlarmDialog(Alarm? current)
    {
        Text = "Alarm";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        // A ringing note is topmost and would cover the dialog, even the one opened from another note.
        TopMost = true;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(8);

        // Monday first, named in the user's language.
        var names = CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames;
        _days = Enumerable.Range(1, 7)
            .Select(i => new CheckBox { Text = names[i % 7], Tag = (DayOfWeek)(i % 7), AutoSize = true })
            .ToArray();

        _oneTimeRows = Rows(("Date", _date), ("Time", _oneTimeTime));
        _daysRow = Flow(_days);
        _dayOfMonthRow = Flow(_dayOfMonth);
        _repeatingRows = Rows(("Repeat", _pattern), ("Time", _repeatingTime), ("On", _daysRow), ("Day", _dayOfMonthRow));

        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        buttons.Controls.AddRange([cancel, _ok]);
        AcceptButton = _ok;
        CancelButton = cancel;

        var layout = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Fill };
        layout.Controls.AddRange([Rows(("Alarm", _kind)), _oneTimeRows, _repeatingRows, _hint, buttons]);
        Controls.Add(layout);

        Fill(current);

        _kind.SelectedIndexChanged += (_, _) => UpdateView();
        _pattern.SelectedIndexChanged += (_, _) => UpdateView();
        _date.ValueChanged += (_, _) => UpdateView();
        _oneTimeTime.ValueChanged += (_, _) => UpdateView();
        foreach (var day in _days) day.CheckedChanged += (_, _) => UpdateView();
        UpdateView();

        _ok.Click += (_, _) => Alarm = Chosen();
    }

    /// <summary>Fills the dialog from the note's current alarm, with sensible defaults for the rest.</summary>
    private void Fill(Alarm? alarm)
    {
        // One time: the next full hour, unless the note already has a time.
        var nextHour = DateTime.Today.AddHours(DateTime.Now.Hour + 1);
        _date.Value = nextHour.Date;
        _oneTimeTime.Value = nextHour;
        _repeatingTime.Value = DateTime.Today.AddHours(9);
        _pattern.SelectedIndex = (int)Pattern.Daily;
        _dayOfMonth.Value = DateTime.Today.Day;
        _days.First(d => (DayOfWeek)d.Tag! == DateTime.Today.DayOfWeek).Checked = true;

        switch (alarm)
        {
            case OneTimeAlarm a:
                _kind.SelectedIndex = (int)Kind.OneTime;
                _date.Value = a.At.Date;
                _oneTimeTime.Value = a.At;
                break;

            case RepeatingAlarm a:
                _kind.SelectedIndex = (int)Kind.Repeating;
                _repeatingTime.Value = DateTime.Today.Add(a.Time.ToTimeSpan());
                switch (a.Pattern)
                {
                    case WeeklyPattern w:
                        _pattern.SelectedIndex = (int)Pattern.Weekly;
                        foreach (var day in _days) day.Checked = w.Days.Contains((DayOfWeek)day.Tag!);
                        break;
                    case MonthlyPattern m:
                        _pattern.SelectedIndex = (int)Pattern.Monthly;
                        _dayOfMonth.Value = m.Day;
                        break;
                }
                break;

            case StartupAlarm:
                _kind.SelectedIndex = (int)Kind.Startup;
                break;

            default:
                _kind.SelectedIndex = (int)Kind.None;
                break;
        }
    }

    private void UpdateView()
    {
        var kind = (Kind)_kind.SelectedIndex;
        var pattern = (Pattern)_pattern.SelectedIndex;
        _oneTimeRows.Visible = kind == Kind.OneTime;
        _repeatingRows.Visible = kind == Kind.Repeating;
        SetRowVisible(_daysRow, pattern == Pattern.Weekly);
        SetRowVisible(_dayOfMonthRow, pattern == Pattern.Monthly);

        _hint.Text = Problem() ?? "";
        _hint.Visible = _hint.Text.Length > 0;
        _ok.Enabled = !_hint.Visible;
    }

    /// <summary>Why the chosen alarm can't be set, or null if it can.</summary>
    private string? Problem() => (Kind)_kind.SelectedIndex switch
    {
        Kind.OneTime when OneTimeAt() <= DateTime.Now => "This time has already passed.",
        Kind.Repeating when (Pattern)_pattern.SelectedIndex == Pattern.Weekly && !_days.Any(d => d.Checked) => "Choose at least one day.",
        _ => null,
    };

    private DateTime OneTimeAt() => _date.Value.Date + new TimeSpan(_oneTimeTime.Value.Hour, _oneTimeTime.Value.Minute, 0);

    private Alarm? Chosen()
    {
        var time = new TimeOnly(_repeatingTime.Value.Hour, _repeatingTime.Value.Minute);
        return (Kind)_kind.SelectedIndex switch
        {
            Kind.OneTime => new OneTimeAlarm(OneTimeAt()),
            Kind.Repeating => (Pattern)_pattern.SelectedIndex switch
            {
                Pattern.Weekly => new RepeatingAlarm(new WeeklyPattern(_days
                    .Where(d => d.Checked)
                    .Aggregate(WeekDays.None, (days, d) => days | ((DayOfWeek)d.Tag!).ToWeekDays())), time),
                Pattern.Monthly => new RepeatingAlarm(new MonthlyPattern((int)_dayOfMonth.Value), time),
                _ => new RepeatingAlarm(new DailyPattern(), time),
            },
            Kind.Startup => new StartupAlarm(),
            _ => null,
        };
    }

    private static ComboBox DropDown(params string[] items)
    {
        var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        box.Items.AddRange(items);
        return box;
    }

    private static DateTimePicker TimePicker() => new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern,
        ShowUpDown = true,
        Width = 90,
    };

    /// <summary>The label of each row's control, so a row can be hidden as a whole.</summary>
    private readonly Dictionary<Control, Label> _rowLabels = [];

    /// <summary>Label + control rows, labels in the first column.</summary>
    private TableLayoutPanel Rows(params (string Label, Control Control)[] rows)
    {
        var table = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = Padding.Empty };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        foreach (var (text, control) in rows)
        {
            var label = new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };
            _rowLabels[control] = label;
            table.Controls.Add(label);
            table.Controls.Add(control);
        }
        return table;
    }

    private static FlowLayoutPanel Flow(params Control[] controls)
    {
        var flow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        flow.Controls.AddRange(controls);
        return flow;
    }

    /// <summary>Shows or hides a row of <see cref="Rows"/>: its label and its control.</summary>
    /// <remarks>
    /// Looked up by control: the table only gives its controls row numbers once it lays
    /// them out, which hasn't happened yet while the dialog is being built.
    /// </remarks>
    private void SetRowVisible(Control control, bool visible)
    {
        control.Visible = visible;
        _rowLabels[control].Visible = visible;
    }
}
