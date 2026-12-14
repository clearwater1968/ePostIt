using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ePostIt.Alarms;

namespace ePostIt.Notes;

/// <summary>The contents of one JSON file in the Data folder.</summary>
/// <param name="Color">The background colour's name ("yellow", "green", "blue" or "pink"), in any case; null in files without one, which show as yellow. Any save writes a palette name back in lowercase.</param>
/// <param name="Size">The note's size; null in files without one, which show at the default (smallest) size.</param>
/// <param name="Alarm">The note's alarm; null when it has none.</param>
public sealed record NoteData(
    string Message,
    NoteLocation Location,
    string? Color = null,
    NoteSize? Size = null,
    [property: JsonConverter(typeof(NoteAlarmJson.Converter))] NoteAlarm? Alarm = null)
{
    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };
    /// <summary>
    /// Saves text as readable as JSON allows: only " \ and control characters (new lines,
    /// tabs) are escaped, so HTML, code and accented letters stay as typed. The default
    /// encoder also escapes &lt; &gt; &amp; ' + and all non-ASCII as \uXXXX, which is
    /// meant for JSON embedded in web pages; notes are only read by this app.
    /// </summary>
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static NoteData? Load(string path) =>
        JsonSerializer.Deserialize<NoteData>(File.ReadAllText(path), ReadOptions);

    /// <summary>Writes a new note file. Fails if the file already exists.</summary>
    public static void Create(string path, NoteData data)
    {
        var json = new JsonObject
        {
            ["message"] = data.Message,
            ["location"] = new JsonObject { ["left"] = data.Location.Left, ["top"] = data.Location.Top },
            ["color"] = NoteColors.Normalize(data.Color),
        };
        // Left out when not given, so the note opens at the default size.
        if (data.Size is { } size)
        {
            json["size"] = new JsonObject { ["width"] = size.Width, ["height"] = size.Height };
        }
        if (data.Alarm is { } alarm)
        {
            json["alarm"] = NoteAlarmJson.ToJson(alarm);
        }
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        using var writer = new StreamWriter(stream);
        writer.Write(json.ToJsonString(WriteOptions));
    }

    /// <summary>
    /// Replaces the message in a note file, leaving every other property as it is.
    /// </summary>
    public static void SaveMessage(string path, string message) =>
        Update(path, json => json["message"] = message);

    /// <summary>
    /// Replaces the location in a note file, leaving every other property as it is.
    /// </summary>
    public static void SaveLocation(string path, NoteLocation location) =>
        Update(path, json => json["location"] = new JsonObject
        {
            ["left"] = location.Left,
            ["top"] = location.Top,
        });

    /// <summary>
    /// Sets the background colour name in a note file, leaving every other property as it is.
    /// </summary>
    public static void SaveColor(string path, string color) =>
        Update(path, json => json["color"] = color);

    /// <summary>
    /// Replaces the size in a note file, leaving every other property as it is.
    /// </summary>
    public static void SaveSize(string path, NoteSize size) =>
        Update(path, json => json["size"] = new JsonObject
        {
            ["width"] = size.Width,
            ["height"] = size.Height,
        });

    /// <summary>
    /// Sets or (with null) removes the alarm in a note file, leaving every other property as it is.
    /// </summary>
    public static void SaveAlarm(string path, NoteAlarm? alarm) =>
        Update(path, json =>
        {
            if (alarm is null) json.Remove("alarm");
            else json["alarm"] = NoteAlarmJson.ToJson(alarm);
        });

    private static void Update(string path, Action<JsonObject> change)
    {
        var json = JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? new JsonObject();
        change(json);
        // A palette colour written in another case ("Pink") is saved back by its own name.
        // An unknown one is left as it is, though it shows as yellow.
        if (json["color"] is JsonValue value && value.TryGetValue(out string? color)
            && NoteColors.Normalize(color) is var name
            && string.Equals(name, color, StringComparison.OrdinalIgnoreCase))
        {
            json["color"] = name;
        }
        File.WriteAllText(path, json.ToJsonString(WriteOptions));
    }
}

public sealed record NoteLocation(int Left, int Top);

public sealed record NoteSize(int Width, int Height);
