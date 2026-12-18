using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Dashboard;

public sealed record LauncherEntry(string Name, string ShortcutPath);

public sealed record LauncherScanResult(
    IReadOnlyList<LauncherEntry> Entries,
    IReadOnlyList<string> Warnings);

public sealed class AppLauncherService
{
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
}
