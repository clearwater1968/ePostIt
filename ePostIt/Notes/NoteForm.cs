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
        SetUpColorDots();
        SetUpResizeGrip();
        ApplyColor(data.Color);
    }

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
    /// Three colour dots in the bottom-left corner, opposite the bin. Clicking one sets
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
