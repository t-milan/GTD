using System.IO;
using GTD.Data;

namespace GTD.Services;

/// <summary>User-tunable settings, persisted as a small INI file in the data directory.</summary>
public sealed class AppSettings
{
    /// <summary>Time of day the daily overdue reminder toast is shown.</summary>
    public TimeOnly NotificationTime { get; set; } = new(10, 0);

    /// <summary>Due dates within this many days are emphasised (bold) on cards.</summary>
    public int DueSoonDays { get; set; } = 7;

    private static string FilePath => Path.Combine(AppPaths.DataDirectory, "config.ini");

    /// <summary>Loads settings from the INI file, writing a default file if none exists.</summary>
    public static AppSettings LoadOrCreate()
    {
        var settings = new AppSettings();

        if (!File.Exists(FilePath))
        {
            settings.WriteDefaultFile();
            return settings;
        }

        foreach (var raw in File.ReadAllLines(FilePath))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] is '#' or ';' or '[')
            {
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim().ToLowerInvariant();
            var value = line[(separator + 1)..].Trim();

            switch (key)
            {
                case "dailytime" when TimeOnly.TryParse(value, out var time):
                    settings.NotificationTime = time;
                    break;
                case "soondays" when int.TryParse(value, out var days) && days >= 0:
                    settings.DueSoonDays = days;
                    break;
            }
        }

        return settings;
    }

    private void WriteDefaultFile()
    {
        var contents =
            "# GTD configuration\r\n" +
            "\r\n" +
            "[Notifications]\r\n" +
            "# Time of day (24-hour HH:mm) to show the daily overdue reminder toast\r\n" +
            $"DailyTime={NotificationTime:HH\\:mm}\r\n" +
            "\r\n" +
            "[DueDates]\r\n" +
            "# Due dates within this many days are shown in bold\r\n" +
            $"SoonDays={DueSoonDays}\r\n";

        File.WriteAllText(FilePath, contents);
    }
}
