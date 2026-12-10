using System.Text.Json;
using ePostIt.Notes;

namespace ePostIt.Tests;

/// <summary>
/// Any text typed into a note must come back exactly as typed after it is saved to its
/// JSON file and loaded again, and the file should stay readable (see NoteData.WriteOptions).
/// </summary>
public sealed class NoteDataCharacterTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ePostIt.Tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Text people put in notes: code, markup, paths and characters JSON treats specially.</summary>
    public static TheoryData<string, string> Messages => new()
    {
        { "Windows path", @"C:\Users\me\Documents\file.txt" },
        { "Path ending in a backslash", @"C:\Temp\" },
        { "UNC path", @"\\server\share\folder\file.txt" },
        { "Unix path and URL", "/usr/local/bin and https://example.com/a/b?x=1&y=2#top" },
        { "File URL", "file:///C:/Program%20Files/app.exe" },
        { "Double and single quotes", "He said \"hi\" and 'bye'" },
        { "HTML", "<div class=\"note\" data-x='1'>Tom &amp; Jerry &lt;3<br/></div>" },
        { "Script", "<script>if (a < b && c > d) alert(\"hi\\n\");</script>" },
        { "C# verbatim string", "var path = @\"C:\\Users\\me\";" },
        { "C# escapes as typed", "var s = \"tab\\t quote\\\" back\\\\slash\\n\";" },
        { "C# interpolation and generics", "List<Dictionary<string, int>> x = new(); $\"{x.Count}\";" },
        { "Regex", @"^\d{3}-\d+\.\w*[\\/]$" },
        { "JSON inside the note", "{ \"message\": \"C:\\\\x\", \"n\": [1, 2] }" },
        { "Text that looks like an escape code", @"\u0041 \n \t \"" \\" },
        { "Every printable ASCII character", string.Concat(Enumerable.Range(32, 95).Select(c => (char)c)) },
        { "Windows line breaks and tabs", "line 1\r\nline 2\r\n\tindented\r\n" },
        { "Control characters", string.Concat(Enumerable.Range(0, 32).Select(c => (char)c)) + "\u007F" },
        { "Accented letters and symbols", "åäö ÅÄÖ é ü ß € £ © ° ± µ" },
        { "Other scripts", "日本語 中文 한국어 Ελληνικά Русский עברית العربية" },
        { "Emoji", "🙂 👍🏽 👨‍👩‍👧 🇸🇪" },
        { "Unicode separators", "a\u2028b\u2029c\u00A0d\u200Be\uFEFF" },
        { "Empty", "" },
    };

    [Theory]
    [MemberData(nameof(Messages))]
    public void Saved_message_loads_back_unchanged(string name, string message)
    {
        _ = name;   // Only there to label the case in the test results.
        var file = NewNote();

        NoteData.SaveMessage(file, message);

        Assert.Equal(message, NoteData.Load(file)!.Message);
    }

    [Theory]
    [MemberData(nameof(Messages))]
    public void New_note_with_message_loads_back_unchanged(string name, string message)
    {
        _ = name;
        var file = Path.Combine(_folder, "created.json");

        NoteData.Create(file, new NoteData(message, new NoteLocation(0, 0)));

        Assert.Equal(message, NoteData.Load(file)!.Message);
    }

    [Theory]
    [InlineData("<div>&'+</div>")]
    [InlineData("åäö € 日本")]
    [InlineData("a/b")]
    public void Characters_are_written_as_typed(string message)
    {
        var file = NewNote();

        NoteData.SaveMessage(file, message);

        Assert.Contains($"\"message\": \"{message}\"", File.ReadAllText(file));
    }

    [Theory]
    [InlineData(@"C:\Temp", @"C:\\Temp")]
    [InlineData("say \"hi\"", "say \\\"hi\\\"")]
    [InlineData("one\r\ntwo\tthree", @"one\r\ntwo\tthree")]
    public void Only_what_json_requires_is_escaped(string message, string inFile)
    {
        var file = NewNote();

        NoteData.SaveMessage(file, message);

        Assert.Contains($"\"message\": \"{inFile}\"", File.ReadAllText(file));
    }

    [Fact]
    public void File_is_saved_as_utf8_without_byte_order_mark()
    {
        var file = NewNote();

        NoteData.SaveMessage(file, "åäö");

        var bytes = File.ReadAllBytes(file);
        Assert.False(bytes is [0xEF, 0xBB, 0xBF, ..], "The file starts with a UTF-8 byte order mark.");
        Assert.Contains("åäö", System.Text.Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void Note_saved_in_the_old_escaped_format_still_loads()
    {
        var file = Path.Combine(_folder, "old.json");
        File.WriteAllText(file, """
            {
              "message": "\u003Cb\u003E\u00E5\u00E4\u00F6 C:\\x \u0026 \u0022q\u0022",
              "location": { "left": 1, "top": 2 }
            }
            """);

        Assert.Equal("<b>åäö C:\\x & \"q\"", NoteData.Load(file)!.Message);
    }

    [Fact]
    public void Saving_the_message_keeps_the_other_properties()
    {
        var file = Path.Combine(_folder, "full.json");
        NoteData.Create(file, new NoteData("old", new NoteLocation(10, 20), "blue", new NoteSize(300, 200)));

        NoteData.SaveMessage(file, @"new <text> C:\path ""quoted""");

        var loaded = NoteData.Load(file)!;
        Assert.Equal(new NoteLocation(10, 20), loaded.Location);
        Assert.Equal("blue", loaded.Color);
        Assert.Equal(new NoteSize(300, 200), loaded.Size);
    }

    /// <summary>
    /// Documents the one way to lose a note: editing its file by hand and writing a
    /// single backslash, which is not valid JSON. Typing in the note never does this.
    /// </summary>
    [Fact]
    public void Hand_written_single_backslash_is_not_valid_json()
    {
        var file = Path.Combine(_folder, "hand-edited.json");
        File.WriteAllText(file, """{ "message": "C:\Temp", "location": { "left": 0, "top": 0 } }""");

        Assert.ThrowsAny<JsonException>(() => NoteData.Load(file));
    }

    private string NewNote()
    {
        var file = Path.Combine(_folder, $"{Guid.NewGuid():N}.json");
        NoteData.Create(file, new NoteData("", new NoteLocation(0, 0)));
        return file;
    }
}
