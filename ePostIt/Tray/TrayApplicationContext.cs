using ePostIt.Notes;

namespace ePostIt.Tray;

/// <summary>
/// Keeps the application alive through a system tray icon, independent of
/// whether any form is open. "Show notes" creates one <see cref="NoteForm"/>
/// per JSON file in the Data folder; leaving the application (clicking any other
/// app) disposes them, except ringing notes; only "Exit" ends the application.
/// The <see cref="AlarmClock"/> opens a note on its own when its alarm goes off.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private static readonly string DataFolder = FindDataFolder();

    /// <summary>
    /// Debug builds use the project's own Data folder (its path is baked in by the
    /// .csproj), so edits are saved to the source files. Other builds use the Data
    /// folder next to the exe.
    /// </summary>
    private static string FindDataFolder()
    {
        var projectDataFolder = typeof(TrayApplicationContext).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
            .OfType<System.Reflection.AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "ProjectDataFolder")?.Value;

        return !string.IsNullOrEmpty(projectDataFolder)
            ? projectDataFolder
            : Path.Combine(AppContext.BaseDirectory, "Data");
    }

    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _showItem;
    private readonly List<NoteForm> _forms = [];
    private readonly AlarmClock _alarmClock;

    /// <summary>Whether the notes are shown (as opposed to hidden, when only ringing notes are open).</summary>
    private bool _notesShown;

    public TrayApplicationContext()
    {
        _showItem = new ToolStripMenuItem("Show notes", null, (_, _) => ShowForms());

        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("New note", null, (_, _) => NewNote()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_showItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Exit", null, (_, _) => ExitThread()));

        _trayIcon = new NotifyIcon
        {
            Icon = AppIcon.Load(SystemInformation.SmallIconSize),
            Text = "ePostIt",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _trayIcon.DoubleClick += (_, _) => ShowForms();

        // Leaving the application unloads the notes; the app keeps running in the tray.
        _foregroundWatcher = new ForegroundWatcher();
        _foregroundWatcher.ApplicationLeft += (_, _) =>
        {
            if (_notesShown) HideForms();
        };

        _alarmClock = new AlarmClock(DataFolder);
        _alarmClock.Checked += (_, check) => OnAlarmsChecked(check);

        ShowForms();
        // Startup alarms and alarms missed while ePostIt wasn't running go off now.
        _alarmClock.Start();
    }

    private readonly ForegroundWatcher _foregroundWatcher;

    private void ShowForms()
    {
        _notesShown = true;

        var files = Directory.Exists(DataFolder)
            ? Directory.GetFiles(DataFolder, "*.json").Order()
            : Enumerable.Empty<string>();

        foreach (var file in files)
        {
            // A ringing note is already open.
            if (!_forms.Any(f => string.Equals(f.FilePath, file, StringComparison.OrdinalIgnoreCase))) OpenNote(file);
        }

        if (_forms.Count == 0)
        {
            _trayIcon.ShowBalloonTip(3000, "ePostIt", $"No notes found in {DataFolder}", ToolTipIcon.Info);
        }

        _forms.ForEach(f => f.Activate());
        UpdateMenu();
    }

    /// <summary>
    /// Keeps the open notes in step with the alarm clock: ringing or not, their alarm as
    /// saved, and the notes that just went off brought to the front (opened on their own if
    /// the notes are hidden).
    /// </summary>
    private void OnAlarmsChecked(AlarmCheck check)
    {
        foreach (var form in _forms.ToList())
        {
            form.UpdateAlarm(_alarmClock.AlarmOf(form.FilePath));
            form.SetRinging(_alarmClock.IsRinging(form.FilePath));
            // Acknowledged (here or on another computer) while the notes are hidden: hide it too.
            if (!form.IsRinging && !_notesShown) form.Close();
        }

        foreach (var file in check.WentOff)
        {
            var form = _forms.FirstOrDefault(f => string.Equals(f.FilePath, file, StringComparison.OrdinalIgnoreCase))
                ?? OpenNote(file, quietly: true);
            form?.GoOff();
        }

        if (check.WentOff.Count > 0) AlarmSound.Play();
        UpdateMenu();
    }

    /// <summary>The user acknowledged a note or changed its alarm: end startup ringing and check again.</summary>
    private void OnAlarmHandled(NoteForm form)
    {
        _alarmClock.Acknowledge(form.FilePath);
        _alarmClock.Check();
    }

    /// <summary>
    /// Creates an empty note file in the Data folder, centred on the screen the mouse
    /// is on, and opens it ready for typing.
    /// </summary>
    private void NewNote()
    {
        string file;
        try
        {
            Directory.CreateDirectory(DataFolder);
            file = NewNoteFilePath();

            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            var location = new NoteLocation(
                area.Left + (area.Width - NoteForm.DesignSize.Width) / 2,
                area.Top + (area.Height - NoteForm.DesignSize.Height) / 2);

            NoteData.Create(file, new NoteData("", location));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _trayIcon.ShowBalloonTip(5000, "ePostIt", $"Could not create a note: {ex.Message}", ToolTipIcon.Warning);
            return;
        }

        NoteForm? form;
        if (_notesShown)
        {
            form = OpenNote(file);
            UpdateMenu();
        }
        else
        {
            // Notes are hidden: show them all, the new one included.
            ShowForms();
            form = _forms.FirstOrDefault(f => f.FilePath == file);
        }

        form?.Activate();
    }

    /// <summary>A new file named after the current time, like the existing notes (yyyyMMddHHmmss.json).</summary>
    private static string NewNoteFilePath()
    {
        var name = DateTime.Now.ToString("yyyyMMddHHmmss");
        var path = Path.Combine(DataFolder, $"{name}.json");
        for (var i = 2; File.Exists(path); i++)
        {
            path = Path.Combine(DataFolder, $"{name}-{i}.json");
        }
        return path;
    }

    /// <summary>
    /// Loads one note file and shows its form. Returns null if the file can't be read.
    /// <paramref name="quietly"/> shows it without taking the keyboard from the current window.
    /// </summary>
    private NoteForm? OpenNote(string file, bool quietly = false)
    {
        NoteData? data;
        try
        {
            data = NoteData.Load(file);
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException)
        {
            ShowLoadError(file, ex.Message);
            return null;
        }

        if (data?.Location is null)
        {
            ShowLoadError(file, "The file has no location.");
            return null;
        }

        var form = new NoteForm(file, data) { ShowQuietly = quietly };
        form.SetRinging(_alarmClock.IsRinging(file));
        form.Acknowledged += (_, _) => OnAlarmHandled(form);
        form.AlarmChanged += (_, _) => OnAlarmHandled(form);
        // A single form closed on its own (e.g. Alt+F4) is unloaded on its own.
        form.FormClosed += (_, _) =>
        {
            _forms.Remove(form);
            UpdateMenu();
        };
        _forms.Add(form);
        form.Show();
        return form;
    }

    /// <summary>Hides the notes, except ringing ones, which stay until acknowledged.</summary>
    private void HideForms()
    {
        _notesShown = false;
        // Close() on a shown form also disposes it; FormClosed removes it from the list.
        foreach (var form in _forms.Where(f => !f.IsRinging).ToList())
        {
            form.Close();
        }

        UpdateMenu();
    }

    private void ShowLoadError(string file, string reason) =>
        _trayIcon.ShowBalloonTip(5000, "ePostIt", $"Could not load {Path.GetFileName(file)}: {reason}", ToolTipIcon.Warning);

    private void UpdateMenu()
    {
        _showItem.Enabled = !_notesShown;
    }

    protected override void ExitThreadCore()
    {
        _foregroundWatcher.Dispose();
        _alarmClock.Dispose();
        foreach (var form in _forms.ToList())
        {
            form.Close();
        }
        _trayIcon.Visible = false;
        _trayIcon.Icon?.Dispose();
        _trayIcon.Dispose();
        base.ExitThreadCore();
    }
}
