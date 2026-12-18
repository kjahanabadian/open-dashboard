using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Text.Json;

namespace Dashboard;

public sealed record LauncherEntry(string Name, string ShortcutPath);

public sealed record LauncherScanResult(
    IReadOnlyList<LauncherEntry> Entries,
    IReadOnlyList<string> Warnings);

public sealed class AppLauncherService
{
    private readonly string _favoriteAppsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PersonalDashboard",
        "favorite-apps.json");

    public LauncherScanResult GetStartMenuApps()
    {
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)
        };
        var entries = new Dictionary<string, LauncherEntry>(StringComparer.OrdinalIgnoreCase);
        var warnings = new List<string>();

        foreach (var root in roots.Where(Directory.Exists))
        {
            try
            {
                foreach (var shortcutPath in Directory.EnumerateFiles(
                             root,
                             "*.lnk",
                             SearchOption.AllDirectories))
                {
                    var name = Path.GetFileNameWithoutExtension(shortcutPath);
                    entries.TryAdd(shortcutPath, new LauncherEntry(name, shortcutPath));
                }
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException)
            {
                warnings.Add($"خواندن میان‌برهای «{root}» کامل نشد: {exception.Message}");
            }
        }

        return new LauncherScanResult(
            entries.Values.OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase).ToArray(),
            warnings);
    }

    public Process? Launch(LauncherEntry entry)
    {
        if (!string.Equals(Path.GetExtension(entry.ShortcutPath), ".lnk", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("فقط میان‌برهای برنامه از منوی Start قابل اجرا هستند.");

        return Process.Start(new ProcessStartInfo
        {
            FileName = entry.ShortcutPath,
            UseShellExecute = true
        });
    }

    public ImageSource? GetIcon(LauncherEntry entry)
    {
        using var icon = Icon.ExtractAssociatedIcon(entry.ShortcutPath);
        if (icon is null)
            return null;

        var image = Imaging.CreateBitmapSourceFromHIcon(
            icon.Handle,
            Int32Rect.Empty,
            BitmapSizeOptions.FromWidthAndHeight(48, 48));
        image.Freeze();
        return image;
    }

    public IReadOnlyList<string> LoadFavoriteApps()
    {
        if (!File.Exists(_favoriteAppsPath))
            return Array.Empty<string>();

        var shortcutPaths = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(_favoriteAppsPath));
        return shortcutPaths is null
            ? Array.Empty<string>()
            : shortcutPaths
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
    }

    public void SaveFavoriteApps(IEnumerable<string> shortcutPaths)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_favoriteAppsPath)!);
        File.WriteAllText(
            _favoriteAppsPath,
            JsonSerializer.Serialize(
                shortcutPaths
                    .Where(path => !string.IsNullOrWhiteSpace(path))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)));
    }
}
