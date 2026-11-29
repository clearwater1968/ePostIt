using System.Text.Json;
using System.Text.Json.Nodes;

namespace ePostIt;

/// <summary>The contents of one JSON file in the Data folder.</summary>
public sealed record NoteData(string Message, NoteLocation Location)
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

    private static void Update(string path, Action<JsonObject> change)
    {
        var json = JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? new JsonObject();
        change(json);
        File.WriteAllText(path, json.ToJsonString(WriteOptions));
    }
}

public sealed record NoteLocation(int Left, int Top);
