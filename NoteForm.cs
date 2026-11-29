namespace ePostIt;

/// <summary>
/// The template form. One instance is created for each JSON file in the Data folder.
/// </summary>
public partial class NoteForm : Form
{
    /// <summary>The note's size as designed (before any DPI scaling).</summary>
    public static readonly Size DesignSize = new(300, 200);

    private readonly string _filePath;
    private string _savedMessage;
    private Point _savedLocation;

    /// <summary>Set once the note's file is gone, so closing doesn't try to save to it.</summary>
    private bool _deleted;

    /// <summary>The JSON file this note is loaded from and saved to.</summary>
    public string FilePath => _filePath;

    public NoteForm(string filePath, NoteData data)
    {
        InitializeComponent();

        _filePath = filePath;
        _savedMessage = data.Message;
        _savedLocation = new Point(data.Location.Left, data.Location.Top);

        Location = _savedLocation;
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
        };

        // ResizeEnd fires when a drag-move of the window finishes.
        ResizeEnd += (_, _) => SaveLocationIfChanged();

        SetUpDeleteIcon();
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
        if (location == _savedLocation) return;

        if (TrySave(() => NoteData.SaveLocation(_filePath, new NoteLocation(location.X, location.Y))))
        {
            _savedLocation = location;
        }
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
