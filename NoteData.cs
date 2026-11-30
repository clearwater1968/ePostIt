using System.Text.Json;
using System.Text.Json.Nodes;

namespace ePostIt;

/// <summary>The contents of one JSON file in the Data folder.</summary>
/// <param name="Color">The background colour's name ("yellow", "green" or "blue"); null in files without one, which show as yellow.</param>
/// <param name="Size">The note's size; null in files without one, which show at the default (smallest) size.</param>
public sealed record NoteData(string Message, NoteLocation Location, string? Color = null, NoteSize? Size = null)
{
    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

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

    private static void Update(string path, Action<JsonObject> change)
    {
        var json = JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? new JsonObject();
        change(json);
        File.WriteAllText(path, json.ToJsonString(WriteOptions));
    }
}

public sealed record NoteLocation(int Left, int Top);

public sealed record NoteSize(int Width, int Height);
