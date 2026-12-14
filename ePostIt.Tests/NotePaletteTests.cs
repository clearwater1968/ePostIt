using System.Drawing;
using System.Windows.Forms;
using ePostIt.Notes;

namespace ePostIt.Tests;

/// <summary>A note's color is read from and saved to its note file by name from the palette.</summary>
public sealed class NotePaletteTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ePostIt.Tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("pink")]
    [InlineData("Pink")]
    [InlineData("PINK")]
    public void New_pink_note_is_saved_as_pink(string color)
    {
        var file = Path.Combine(_folder, "note.json");

        NoteData.Create(file, new NoteData("hello", new NoteLocation(0, 0), color));

        Assert.Contains("\"color\": \"pink\"", File.ReadAllText(file));
    }

    [Theory]
    [InlineData("pink")]
    [InlineData("Pink")]
    [InlineData("PINK")]
    public void Pink_read_from_a_note_file_in_any_case_is_the_pink_color(string color)
    {
        var file = Path.Combine(_folder, "note.json");
        File.WriteAllText(file, $$"""{ "message": "hi", "location": { "left": 0, "top": 0 }, "color": "{{color}}" }""");

        var loaded = NoteData.Load(file)!;

        Assert.Equal("pink", NoteColors.Normalize(loaded.Color));
        Assert.Equal(Color.FromArgb(250, 205, 225), NoteColors.FromName(loaded.Color));
    }

    [Theory]
    [InlineData("Pink")]
    [InlineData("PINK")]
    public void Note_file_with_pink_in_another_case_is_saved_back_as_pink(string color)
    {
        var file = Path.Combine(_folder, "note.json");
        File.WriteAllText(file, $$"""{ "message": "hi", "location": { "left": 0, "top": 0 }, "color": "{{color}}" }""");

        NoteData.SaveLocation(file, new NoteLocation(5, 5));

        Assert.Equal("pink", NoteData.Load(file)!.Color);
    }

    [Fact]
    public void Note_file_with_an_unknown_color_keeps_it_when_saved()
    {
        var file = Path.Combine(_folder, "note.json");
        File.WriteAllText(file, """{ "message": "hi", "location": { "left": 0, "top": 0 }, "color": "Purple" }""");

        NoteData.SaveMessage(file, "bye");

        Assert.Equal("Purple", NoteData.Load(file)!.Color);
    }

    [Fact]
    public void Choosing_pink_saves_pink_and_keeps_the_other_properties()
    {
        var file = Path.Combine(_folder, "note.json");
        NoteData.Create(file, new NoteData("hello", new NoteLocation(10, 20), "blue", new NoteSize(300, 200)));

        NoteData.SaveColor(file, "pink");

        var loaded = NoteData.Load(file)!;
        Assert.Equal("pink", loaded.Color);
        Assert.Equal("hello", loaded.Message);
        Assert.Equal(new NoteLocation(10, 20), loaded.Location);
        Assert.Equal(new NoteSize(300, 200), loaded.Size);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("purple")]
    [InlineData("")]
    public void Note_with_no_color_or_an_unknown_one_is_yellow(string? color)
    {
        Assert.Equal("yellow", NoteColors.Normalize(color));
        Assert.Equal(Color.FromArgb(255, 241, 140), NoteColors.FromName(color));
    }

    [Fact]
    public void Palette_dots_are_yellow_green_blue_then_pink()
    {
        var dots = OnNoteForm(form => form.Controls.OfType<ColorDot>()
            .OrderBy(d => d.Left)
            .Select(d => d.ColorName)
            .ToList());

        Assert.Equal(["yellow", "green", "blue", "pink"], dots);
    }

    [Fact]
    public void Palette_dots_fit_on_the_smallest_note_without_overlapping_its_other_controls()
    {
        var (client, dots, others) = OnNoteForm(form => (
            form.ClientRectangle,
            form.Controls.OfType<ColorDot>().Select(d => d.Bounds).ToList(),
            // The bin, the alarm bell and the acknowledge bell (the note's labels) share the
            // bottom strip with the dots. The acknowledge bell shows only while the note is ringing.
            form.Controls.OfType<Label>()
                .Select(c => (c.Text, c.Bounds))
                .ToList()));

        Assert.Equal(4, dots.Count);
        Assert.Equal(3, others.Count);
        Assert.All(dots, dot => Assert.True(client.Contains(dot), $"Dot {dot} is outside the note {client}."));
        foreach (var dot in dots)
        {
            Assert.DoesNotContain(dots, other => other != dot && other.IntersectsWith(dot));
            Assert.DoesNotContain(others, other => other.Bounds.IntersectsWith(dot));
        }
    }

    /// <summary>Builds a note at its smallest size (WinForms wants a single-threaded apartment) and reads something from it.</summary>
    private T OnNoteForm<T>(Func<NoteForm, T> read)
    {
        var file = Path.Combine(_folder, "form.json");
        var data = new NoteData("hello", new NoteLocation(0, 0));
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var form = new NoteForm(file, data);
                form.CreateControl();
                form.PerformLayout();
                result = read(form);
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
