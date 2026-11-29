namespace ePostIt;

/// <summary>
/// Keeps the application alive through a system tray icon, independent of
/// whether any form is open. "Show forms" creates one <see cref="NoteForm"/>
/// per JSON file in the Data folder; "Hide forms" disposes them; only "Exit"
/// ends the application.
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
    private readonly ToolStripMenuItem _hideItem;
    private readonly List<NoteForm> _forms = [];

    public TrayApplicationContext()
    {
        _showItem = new ToolStripMenuItem("Show forms", null, (_, _) => ShowForms());
        _hideItem = new ToolStripMenuItem("Hide forms", null, (_, _) => HideForms());

        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("New note", null, (_, _) => NewNote()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_showItem);
        menu.Items.Add(_hideItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Exit", null, (_, _) => ExitThread()));

        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "ePostIt",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _trayIcon.DoubleClick += (_, _) => ShowForms();

        // Leaving the application unloads the notes; the app keeps running in the tray.
        _foregroundWatcher = new ForegroundWatcher();
        _foregroundWatcher.ApplicationLeft += (_, _) =>
        {
            if (FormsLoaded) HideForms();
        };

        ShowForms();
    }

    private readonly ForegroundWatcher _foregroundWatcher;

    private bool FormsLoaded => _forms.Count > 0;

    private void ShowForms()
    {
        if (FormsLoaded)
        {
            _forms.ForEach(f => f.Activate());
            return;
        }

        var files = Directory.Exists(DataFolder)
            ? Directory.GetFiles(DataFolder, "*.json").Order()
            : Enumerable.Empty<string>();

        foreach (var file in files)
        {
            OpenNote(file);
        }

        if (!FormsLoaded)
        {
            _trayIcon.ShowBalloonTip(3000, "ePostIt", $"No notes found in {DataFolder}", ToolTipIcon.Info);
        }

        UpdateMenu();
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
        if (FormsLoaded)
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

    /// <summary>Loads one note file and shows its form. Returns null if the file can't be read.</summary>
    private NoteForm? OpenNote(string file)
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

        var form = new NoteForm(file, data);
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

    private void HideForms()
    {
        // Close() on a shown form also disposes it; FormClosed removes it from the list.
        foreach (var form in _forms.ToList())
        {
            form.Close();
        }

        UpdateMenu();
    }

    private void ShowLoadError(string file, string reason) =>
        _trayIcon.ShowBalloonTip(5000, "ePostIt", $"Could not load {Path.GetFileName(file)}: {reason}", ToolTipIcon.Warning);

    private void UpdateMenu()
    {
        _showItem.Enabled = !FormsLoaded;
        _hideItem.Enabled = FormsLoaded;
    }

    protected override void ExitThreadCore()
    {
        _foregroundWatcher.Dispose();
        HideForms();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        base.ExitThreadCore();
    }
}
