using System.IO;

namespace GTD.Data;

/// <summary>Centralises on-disk locations used by the app.</summary>
public static class AppPaths
{
    /// <summary>%AppData%\GTD, created on first access.</summary>
    public static string DataDirectory
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "GTD");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    /// <summary>Full path to the SQLite database file.</summary>
    public static string DatabaseFile => Path.Combine(DataDirectory, "gtd.db");

    public static string ConnectionString => $"Data Source={DatabaseFile}";
}
