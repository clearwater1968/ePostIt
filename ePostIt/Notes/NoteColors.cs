namespace ePostIt.Notes;

/// <summary>The background colours a note can have, by the name saved in its JSON file.</summary>
internal static class NoteColors
{
    /// <summary>The choices, in the order their dots appear on the note.</summary>
    public static readonly IReadOnlyList<(string Name, Color Color)> All =
    [
        ("yellow", Color.FromArgb(255, 241, 140)),
        ("green", Color.FromArgb(197, 238, 180)),
        ("blue", Color.FromArgb(190, 222, 250)),
        ("pink", Color.FromArgb(250, 205, 225)),
    ];

    /// <summary>The colour of a note with no colour saved, or an unknown one.</summary>
    public const string DefaultName = "yellow";

    /// <summary>
    /// The known colour name matching <paramref name="name"/> (ignoring case), or
    /// <see cref="DefaultName"/> when it is missing or unknown.
    /// </summary>
    public static string Normalize(string? name)
    {
        foreach (var (colorName, _) in All)
        {
            if (string.Equals(colorName, name, StringComparison.OrdinalIgnoreCase)) return colorName;
        }
        return DefaultName;
    }

    public static Color FromName(string? name)
    {
        var normalized = Normalize(name);
        return All.First(c => c.Name == normalized).Color;
    }
}
