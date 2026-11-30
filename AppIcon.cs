namespace ePostIt;

/// <summary>The application's icon (ePostIt.ico, embedded in the exe).</summary>
internal static class AppIcon
{
    /// <summary>
    /// A new copy of the icon, picking the image closest to <paramref name="size"/>
    /// from the .ico file. Without a size, Windows picks per use from all of them.
    /// </summary>
    public static Icon Load(Size? size = null)
    {
        using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream("ePostIt.ico")
            ?? throw new InvalidOperationException("ePostIt.ico is not embedded in the assembly.");
        return size is { } s ? new Icon(stream, s) : new Icon(stream);
    }
}
