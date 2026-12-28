namespace SmartTimetable.Infrastructure.Storage;

/// <summary>Locations of the files the application writes on the host machine.</summary>
public sealed class DataPaths
{
    private DataPaths(string root) => Root = root;

    public string Root { get; }

    public string Database => Path.Combine(Root, "smarttimetable.db");

    public string Logs => Path.Combine(Root, "logs");

    /// <summary>Keys that protect the session cookies.</summary>
    public string Keys => Path.Combine(Root, "keys");

    /// <param name="configuredDirectory">
    /// Optional directory from configuration. A relative path starts at <paramref name="basePath"/>.
    /// When empty, the machine-wide application data folder is used.
    /// </param>
    /// <param name="basePath">Absolute path that relative directories start from.</param>
    public static DataPaths Resolve(string? configuredDirectory, string basePath)
    {
        if (string.IsNullOrWhiteSpace(configuredDirectory))
        {
            var shared = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            return new DataPaths(Path.Combine(shared, "SmartTimetable"));
        }

        return new DataPaths(Path.GetFullPath(configuredDirectory, basePath));
    }
}
