using System.Runtime.InteropServices;
using ePostIt.Alarms;

namespace ePostIt.Notes;

/// <summary>
/// The template form. One instance is created for each JSON file in the Data folder.
/// </summary>
public partial class NoteForm : Form
{
    /// <summary>
    /// The note's default size as designed (before any DPI scaling). It is also the
    /// smallest a note can be resized to; see MinimumSize and MaximumSize in the designer.
    /// </summary>
    public static readonly Size DesignSize = new(210, 140);

    private Size _savedSize;

    /// <summary>One copy of the application icon, shared by all notes (shown in Alt+Tab).</summary>
    private static readonly Icon WindowIcon = AppIcon.Load();

    private readonly string _filePath;
    private string _savedMessage;
    private Point _savedLocation;

    /// <summary>
    /// Where the note was placed when it loaded. It differs from <see cref="_savedLocation"/>
    /// when the saved position wasn't fully on a screen and the note was moved onto one.
    /// The location is only saved once the user moves the note away from here.
    /// </summary>
    private Point _shownLocation;

    /// <summary>Set once the note's file is gone, so closing doesn't try to save to it.</summary>
    private bool _deleted;

    /// <summary>The JSON file this note is loaded from and saved to.</summary>
    public string FilePath => _filePath;

    public NoteForm(string filePath, NoteData data)
    {
        InitializeComponent();
        Icon = WindowIcon;

        _filePath = filePath;
        _savedMessage = data.Message;
        _savedLocation = new Point(data.Location.Left, data.Location.Top);
        _alarm = data.Alarm;

        Location = _shownLocation = _savedLocation;
        // A saved size outside the limits is clamped to them by the form itself.
        if (data.Size is { } size) Size = new Size(size.Width, size.Height);
        _savedSize = Size;
        // Fitted on Load, once the form has its final (DPI-scaled) size. See docs/adr/0001.
        Load += (_, _) => Location = _shownLocation = FitOnScreen(Bounds);
        Text = $"{Path.GetFileNameWithoutExtension(filePath)} - Loaded at {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
        messageTextBox.Text = data.Message;
        // The textbox gets focus on show, which selects all its text; clear that.
        Shown += (_, _) => messageTextBox.Select(0, 0);

        // Leaving the note (another window becomes active) or closing it saves the text.
        Deactivate += (_, _) => SaveMessageIfChanged();
        FormClosing += (_, _) =>
        {
            SaveMessageIfChanged();
            SaveLocationIfChanged();
            SaveSizeIfChanged();
        };

        // ResizeEnd fires when a drag-move of the window finishes.
        ResizeEnd += (_, _) => SaveLocationIfChanged();

        SetUpDeleteIcon();
        SetUpAlarmIcon();
        SetUpAcknowledgeIcon();
        SetUpColorDots();
        SetUpResizeGrip();
        ApplyColor(data.Color);
        UpdateAlarmIcon();
    }

    private NoteAlarm? _alarm;
    private Label _alarmLabel = null!;
    private Label _acknowledgeLabel = null!;

    /// <summary>Raised after the user acknowledged the ringing note with its red bell (and it was saved).</summary>
    public event EventHandler? Acknowledged;

    /// <summary>Raised after the user set, changed or removed the alarm (and it was saved).</summary>
    public event EventHandler? AlarmChanged;

    /// <summary>Whether the note is ringing: on top of all windows, with its red acknowledge bell showing.</summary>
    public bool IsRinging { get; private set; }

    /// <summary>
    /// Set before the note is first shown to show it without taking the keyboard from
    /// the window the user is working in (a note that goes off while the notes are hidden).
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool ShowQuietly { get; set; }

    protected override bool ShowWithoutActivation => ShowQuietly;

    /// <summary>Starts or ends ringing.</summary>
    public void SetRinging(bool ringing)
    {
        if (ringing == IsRinging) return;
        IsRinging = ringing;
        TopMost = ringing;
        _acknowledgeLabel.Visible = ringing;
        // Clicking the bell hides it under the cursor, so its MouseLeave may never come to undo the hover colour.
        _acknowledgeLabel.ForeColor = Color.Firebrick;
        UpdateAlarmIcon();
    }

    /// <summary>The alarm went off (again): ring, and come to the front of all windows without taking the keyboard.</summary>
    public void GoOff()
    {
        SetRinging(true);
        if (IsHandleCreated)
        {
            SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
    }

    /// <summary>The note's alarm as its file has it now (it may have changed on another computer).</summary>
    public void UpdateAlarm(NoteAlarm? alarm)
    {
        _alarm = alarm;
        UpdateAlarmIcon();
    }

    /// <summary>A bell left of the bin: grey without an alarm, dark with one. Clicking it opens the alarm settings.</summary>
    private void SetUpAlarmIcon()
    {
        _alarmLabel = new Label
        {
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            Bounds = new Rectangle(deleteLabel.Left - deleteLabel.Width - 2, deleteLabel.Top, deleteLabel.Width, deleteLabel.Height),
            Cursor = Cursors.Hand,
            Name = "alarmLabel",
            TextAlign = ContentAlignment.MiddleCenter,
        };
        // The "Ringer" (bell) glyph (EA8F; E7ED is the crossed-out "RingerSilent") from the Windows icon font, like the bin.
        if (deleteLabel.Font.Name is "Segoe Fluent Icons" or "Segoe MDL2 Assets")
        {
            _alarmLabel.Font = deleteLabel.Font;
            _alarmLabel.Text = "\uEA8F";
        }
        else
        {
            _alarmLabel.Text = "🔔";
        }

        _alarmLabel.MouseEnter += (_, _) => _alarmLabel.ForeColor = SystemColors.HotTrack;
        _alarmLabel.MouseLeave += (_, _) => UpdateAlarmIcon();
        _alarmLabel.Click += (_, _) => EditAlarm();
        Controls.Add(_alarmLabel);
        _alarmLabel.BringToFront();
    }

    private void UpdateAlarmIcon()
    {
        _alarmLabel.ForeColor = _alarm is null ? SystemColors.GrayText
            : SystemColors.ControlText;
        toolTip.SetToolTip(_alarmLabel, AlarmDescription());
    }

    private string AlarmDescription()
    {
        if (_alarm is null) return "Set an alarm";
        if (_alarm.Alarm is StartupAlarm) return "Alarm: when ePostIt starts";

        var now = DateTimeOffset.Now;
        var next = AlarmSchedule.Next(_alarm.Alarm, _alarm.Since > now ? _alarm.Since : now, TimeZoneInfo.Local);
        var ringing = IsRinging ? "Ringing. " : "";
        return next is { } n
            ? $"{ringing}Next alarm: {n.LocalDateTime:ddd d MMM, t}"
            : $"{ringing}No more alarm times";
    }

    /// <summary>
    /// The filled red bell left of the alarm bell that acknowledges a ringing note; hidden otherwise.
    /// Its fill and colour tell it apart from the outline alarm bell, which still opens the alarm settings.
    /// </summary>
    private void SetUpAcknowledgeIcon()
    {
        _acknowledgeLabel = new Label
        {
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            Bounds = new Rectangle(_alarmLabel.Left - _alarmLabel.Width - 2, _alarmLabel.Top, _alarmLabel.Width, _alarmLabel.Height),
            Cursor = Cursors.Hand,
            ForeColor = Color.Firebrick,
            Name = "acknowledgeLabel",
            TextAlign = ContentAlignment.MiddleCenter,
            Visible = false,
        };
        // "MobNotificationBellFilled" (F2A5) exists only in Segoe Fluent Icons; MDL2 has no filled
        // bell, so there it is the outline "Ringer" (EA8F), still red.
        switch (deleteLabel.Font.Name)
        {
            case "Segoe Fluent Icons":
                _acknowledgeLabel.Font = deleteLabel.Font;
                _acknowledgeLabel.Text = "\uF2A5";
                break;
            case "Segoe MDL2 Assets":
                _acknowledgeLabel.Font = deleteLabel.Font;
                _acknowledgeLabel.Text = "\uEA8F";
                break;
            default:
                _acknowledgeLabel.Text = "🔔";
                break;
        }

        toolTip.SetToolTip(_acknowledgeLabel, "Acknowledge the alarm");
        _acknowledgeLabel.MouseEnter += (_, _) => _acknowledgeLabel.ForeColor = SystemColors.HotTrack;
        _acknowledgeLabel.MouseLeave += (_, _) => _acknowledgeLabel.ForeColor = Color.Firebrick;
        _acknowledgeLabel.Click += (_, _) => Acknowledge();
        Controls.Add(_acknowledgeLabel);
        _acknowledgeLabel.BringToFront();
    }

    private void Acknowledge()
    {
        if (_deleted || !IsRinging) return;

        // One-time: done, the note has no alarm. Repeating: count from now. Startup: its
        // ringing isn't saved, so there is nothing to write.
        var acknowledged = _alarm?.Alarm switch
        {
            OneTimeAlarm => null,
            StartupAlarm => _alarm,
            { } => _alarm! with { Since = DateTimeOffset.Now },
            null => null,
        };
        if (acknowledged != _alarm && !TrySave(() => NoteData.SaveAlarm(_filePath, acknowledged))) return;

        _alarm = acknowledged;
        SetRinging(false);
        Acknowledged?.Invoke(this, EventArgs.Empty);
    }

    private void EditAlarm()
    {
        if (_deleted) return;

        using var dialog = new AlarmDialog(_alarm?.Alarm);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        // A new alarm only counts times after now; saving it also acknowledges a ringing note.
        var alarm = dialog.Alarm is { } a ? new NoteAlarm(a, DateTimeOffset.Now) : null;
        if (!TrySave(() => NoteData.SaveAlarm(_filePath, alarm))) return;

        _alarm = alarm;
        SetRinging(false);
        AlarmChanged?.Invoke(this, EventArgs.Empty);
    }

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    private ResizeGrip? _resizeGrip;

    /// <summary>The grip in the bottom-right corner; the new size is saved when a drag ends.</summary>
    private void SetUpResizeGrip()
    {
        const int gripSize = 12;
        _resizeGrip = new ResizeGrip
        {
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            Bounds = new Rectangle(ClientSize.Width - gripSize, ClientSize.Height - gripSize, gripSize, gripSize),
            Name = "resizeGrip",
        };
        toolTip.SetToolTip(_resizeGrip, "Drag to resize");
        _resizeGrip.ResizeFinished += (_, _) => SaveSizeIfChanged();
        Controls.Add(_resizeGrip);
        _resizeGrip.BringToFront();
    }

    private void SaveSizeIfChanged()
    {
        if (_deleted) return;
        var size = Size;
        if (size == _savedSize) return;

        if (TrySave(() => NoteData.SaveSize(_filePath, new NoteSize(size.Width, size.Height))))
        {
            _savedSize = size;
        }
    }

    private readonly List<ColorDot> _colorDots = [];

    /// <summary>
    /// One colour dot per palette colour in the bottom-left corner, opposite the bin. Clicking one sets
    /// the note's background and saves the choice to the JSON file.
    /// </summary>
    private void SetUpColorDots()
    {
        const int dotSize = 14, gap = 4, left = 6;
        // Vertically centred on the bin icon.
        var top = deleteLabel.Top + (deleteLabel.Height - dotSize) / 2;

        for (var i = 0; i < NoteColors.All.Count; i++)
        {
            var (name, color) = NoteColors.All[i];
            var dot = new ColorDot(name, color)
            {
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
                Bounds = new Rectangle(left + i * (dotSize + gap), top, dotSize, dotSize),
                Name = $"{name}Dot",
            };
            toolTip.SetToolTip(dot, $"{char.ToUpper(name[0])}{name[1..]} background");
            dot.Click += (_, _) => ChooseColor(dot.ColorName);
            _colorDots.Add(dot);
            Controls.Add(dot);
            dot.BringToFront();
        }
    }

    private string? _savedColor;

    private void ChooseColor(string colorName)
    {
        if (_deleted || colorName == _savedColor) return;

        if (TrySave(() => NoteData.SaveColor(_filePath, colorName)))
        {
            ApplyColor(colorName);
        }
    }

    /// <summary>Paints the note in a colour and marks its dot as selected.</summary>
    private void ApplyColor(string? colorName)
    {
        // A note with no (or an unknown) colour saved is shown in the default yellow.
        colorName = NoteColors.Normalize(colorName);
        _savedColor = colorName;
        var color = NoteColors.FromName(colorName);

        // The icons sit on top of the textbox, so they take its colour too.
        messageTextBox.BackColor = color;
        deleteLabel.BackColor = color;
        _alarmLabel.BackColor = color;
        _acknowledgeLabel.BackColor = color;
        foreach (var dot in _colorDots)
        {
            dot.BackColor = color;
            dot.Selected = dot.ColorName == colorName;
        }
    }

    private void SetUpDeleteIcon()
    {
        // The "Delete" glyph from the Windows icon font (Fluent on Windows 11, MDL2 on 10),
        // with an emoji bin as a last resort.
        if ((IconFont("Segoe Fluent Icons") ?? IconFont("Segoe MDL2 Assets")) is Font iconFont)
        {
            deleteLabel.Font = iconFont;
            deleteLabel.Text = "";
        }
        else
        {
            deleteLabel.Text = "🗑";
        }

        deleteLabel.MouseEnter += (_, _) => deleteLabel.ForeColor = Color.Firebrick;
        deleteLabel.MouseLeave += (_, _) => deleteLabel.ForeColor = SystemColors.GrayText;
        deleteLabel.Click += (_, _) => DeleteNote();
    }

    private static Font? IconFont(string family)
    {
        var font = new Font(family, 10F);
        if (font.Name == family) return font;   // Font silently falls back when a family isn't installed.
        font.Dispose();
        return null;
    }

    /// <summary>
    /// Moves the note's JSON file to the Recycle Bin and closes the note.
    /// </summary>
    private void DeleteNote()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(_filePath,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            MessageBox.Show($"Could not delete {Path.GetFileName(_filePath)}:\n{ex.Message}",
                "ePostIt", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _deleted = true;
        Close();
    }

    private void SaveMessageIfChanged()
    {
        if (_deleted) return;
        var message = messageTextBox.Text;
        if (message == _savedMessage) return;

        if (TrySave(() => NoteData.SaveMessage(_filePath, message)))
        {
            _savedMessage = message;
        }
    }

    private void SaveLocationIfChanged()
    {
        if (_deleted) return;
        var location = Location;
        // Not moved by the user since loading: keep the saved position, even if the note
        // had to be shown elsewhere because that position is off-screen right now.
        if (location == _shownLocation || location == _savedLocation) return;

        if (TrySave(() => NoteData.SaveLocation(_filePath, new NoteLocation(location.X, location.Y))))
        {
            _savedLocation = _shownLocation = location;
        }
    }

    /// <summary>
    /// The top-left corner that puts a note with these bounds fully inside the working
    /// area of the screen it is mostly on, or of the nearest screen if it is on none.
    /// A note that already fits keeps its position.
    /// </summary>
    internal static Point FitOnScreen(Rectangle bounds) =>
        FitInto(bounds, Screen.FromRectangle(bounds).WorkingArea);

    /// <summary>Moves <paramref name="bounds"/> the least distance needed to fit inside <paramref name="area"/>.</summary>
    internal static Point FitInto(Rectangle bounds, Rectangle area)
    {
        // A note larger than the area is aligned to its top-left corner.
        var x = Math.Max(area.Left, Math.Min(bounds.Left, area.Right - bounds.Width));
        var y = Math.Max(area.Top, Math.Min(bounds.Top, area.Bottom - bounds.Height));
        return new Point(x, y);
    }

    private bool TrySave(Action save)
    {
        try
        {
            save();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            MessageBox.Show($"Could not save {Path.GetFileName(_filePath)}:\n{ex.Message}",
                "ePostIt", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }
}
