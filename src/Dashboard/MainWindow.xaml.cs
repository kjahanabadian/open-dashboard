using System.Runtime.InteropServices;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Text.Json;

namespace Dashboard;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private readonly PerformanceCounter _cpuCounter =
        new("Processor", "% Processor Time", "_Total");
    private readonly DispatcherTimer _performanceTimer =
        new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Dictionary<string, TextBlock> _cpuValues = new();
    private readonly Dictionary<string, TextBlock> _ramValues = new();
    private readonly Dictionary<string, TextBlock> _diskValues = new();
    private readonly Dictionary<string, (TextBlock Time, TextBlock Date)> _clockValues = new();
    private readonly NotificationCenterService _notificationService = new();
    private readonly AppLauncherService _appLauncherService = new();
    private IReadOnlyList<LauncherEntry> _launcherEntries = Array.Empty<LauncherEntry>();
    private readonly HashSet<string> _favoriteShortcutPaths = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _favoritePathsBeforeEditing = new(StringComparer.OrdinalIgnoreCase);
    private string? _favoriteAppsLoadError;
    private readonly DispatcherTimer _notificationTimer =
        new() { Interval = TimeSpan.FromSeconds(10) };
    private readonly string _widgetConfigPath =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PersonalDashboard",
            "widgets.json");
    private string? _widgetConfigLoadError;

    public MainWindow()
    {
        InitializeComponent();
        LoadWidgetConfig();
        LoadFavoriteApps();
        RefreshLauncherApps();
        _performanceTimer.Tick += (_, _) => UpdatePerformance();
        _notificationTimer.Tick += async (_, _) =>
            await RefreshNotificationsAsync();
        NotificationCenter.IsVisibleChanged += (_, _) =>
        {
            if (NotificationCenter.Visibility == Visibility.Visible)
            {
                _notificationTimer.Start();
                _ = RefreshNotificationsAsync();
            }
            else
            {
                _notificationTimer.Stop();
            }
        };
        IsVisibleChanged += (_, _) => UpdateBackgroundTimers();
        StateChanged += (_, _) => UpdateBackgroundTimers();
        Loaded += (_, _) => EnterFullscreen();
        Activated += (_, _) => EnterFullscreen();
        Closed += (_, _) =>
        {
            _performanceTimer.Stop();
            _notificationTimer.Stop();
            _cpuCounter.Dispose();
        };
    }

    private static TextBlock PerformanceValue(string value) =>
        new()
        {
            Text = value,
            FontSize = 24,
            FontWeight = FontWeights.SemiBold,
            Foreground = System.Windows.Media.Brushes.White
        };

    private void UpdatePerformance()
    {
        var now = DateTime.Now;
        foreach (var clock in _clockValues.Values)
        {
            clock.Time.Text = now.ToString("HH:mm:ss");
            clock.Date.Text = now.ToString("dddd، d MMMM yyyy");
        }

        if (_cpuValues.Count > 0)
        {
            try
            {
                var cpu = _cpuCounter.NextValue();
                foreach (var value in _cpuValues.Values)
                    value.Text = $"{cpu:0.0}%";
            }
            catch
            {
                foreach (var value in _cpuValues.Values)
                    value.Text = "نامشخص";
            }
        }

        if (GetMemoryStatus(out var memory) && memory.TotalBytes > 0)
        {
            var usedPercent = 100.0 - (memory.AvailableBytes * 100.0 / memory.TotalBytes);
            var usedGb = (memory.TotalBytes - memory.AvailableBytes) / 1024d / 1024d / 1024d;
            var totalGb = memory.TotalBytes / 1024d / 1024d / 1024d;
            foreach (var value in _ramValues.Values)
            {
                value.Text = $"{usedGb:0.0}/{totalGb:0.0} GB";
                value.SetValue(ToolTipProperty, $"{usedPercent:0.0}% در حال استفاده");
            }
        }
        else
        {
            foreach (var value in _ramValues.Values)
                value.Text = "نامشخص";
        }

        try
        {
            var drive = DriveInfo.GetDrives()
                .FirstOrDefault(item => item.IsReady && item.Name == Path.GetPathRoot(Environment.SystemDirectory));
            if (drive is null)
                drive = DriveInfo.GetDrives().FirstOrDefault(item => item.IsReady);

            if (drive is not null)
            {
                var usedPercent = 100.0 -
                    (drive.AvailableFreeSpace * 100.0 / drive.TotalSize);
                var usedGb = (drive.TotalSize - drive.AvailableFreeSpace) / 1024d / 1024d / 1024d;
                var totalGb = drive.TotalSize / 1024d / 1024d / 1024d;
                foreach (var value in _diskValues.Values)
                {
                    value.Text = $"{usedGb:0.0}/{totalGb:0.0} GB";
                    value.SetValue(ToolTipProperty, $"{usedPercent:0.0}% در حال استفاده");
                }
            }
            else
            {
                foreach (var value in _diskValues.Values)
                    value.Text = "نامشخص";
            }
        }
        catch
        {
            foreach (var value in _diskValues.Values)
                value.Text = "نامشخص";
        }
    }

    private void HideButton_Click(object sender, RoutedEventArgs e) => Hide();

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void UpdateBackgroundTimers()
    {
        if (IsVisible && WindowState != WindowState.Minimized)
        {
            if (!_performanceTimer.IsEnabled)
            {
                UpdatePerformance();
                _performanceTimer.Start();
            }
        }
        else
        {
            _performanceTimer.Stop();
        }
    }

    public void EnterFullscreen()
    {
        var bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds
            ?? new System.Drawing.Rectangle(0, 0, 1366, 768);

        WindowState = WindowState.Normal;
        Left = bounds.Left;
        Top = bounds.Top;
        Width = bounds.Width;
        Height = bounds.Height;

        var handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
        {
            ShowWindow(handle, ShowNormal);
            SetWindowPos(
                handle,
                HwndTopMost,
                bounds.Left,
                bounds.Top,
                bounds.Width,
                bounds.Height,
                SwpNoActivate);
            SetForegroundWindow(handle);
        }
    }

    private const int ShowNormal = 1;
    private const uint SwpNoActivate = 0x0010;
    private static readonly IntPtr HwndTopMost = new(-1);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr window,
        IntPtr insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;

        public ulong TotalBytes => TotalPhysical;
        public ulong AvailableBytes => AvailablePhysical;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    private static bool GetMemoryStatus(out MemoryStatus status)
    {
        status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref status);
    }

    private void OpenWidgetDesigner_Click(object sender, RoutedEventArgs e)
    {
        NotificationCenter.Visibility = Visibility.Collapsed;
        SettingsPanel.Visibility = Visibility.Collapsed;
        FavoriteAppsPanel.Visibility = Visibility.Collapsed;
        WidgetDesigner.Visibility = Visibility.Visible;
        DashboardWidgetHost.SetCustomizing(true);
    }

    private void CloseWidgetDesigner_Click(object sender, RoutedEventArgs e)
    {
        WidgetDesigner.Visibility = Visibility.Collapsed;
        DashboardWidgetHost.SetCustomizing(false);
    }

    private void OpenNotificationCenter_Click(object sender, RoutedEventArgs e)
    {
        WidgetDesigner.Visibility = Visibility.Collapsed;
        SettingsPanel.Visibility = Visibility.Collapsed;
        FavoriteAppsPanel.Visibility = Visibility.Collapsed;
        DashboardWidgetHost.SetCustomizing(false);
        NotificationCenter.Visibility = Visibility.Visible;
    }

    private void CloseNotificationCenter_Click(object sender, RoutedEventArgs e)
    {
        NotificationCenter.Visibility = Visibility.Collapsed;
    }

    private async void RequestNotificationAccess_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var status = await _notificationService.RequestAccessAsync();
            if (status == Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Allowed)
                await RefreshNotificationsAsync();
            else
                NotificationStatus.Text = "دسترسی اعلان‌ها داده نشد؛ می‌توانی آن را از تنظیمات اعلان‌های ویندوز تغییر دهی.";
        }
        catch (Exception exception)
        {
            NotificationStatus.Text = $"درخواست دسترسی اعلان‌ها ناموفق بود: {exception.Message}";
        }
    }

    private async Task RefreshNotificationsAsync()
    {
        if (NotificationCenter.Visibility != Visibility.Visible)
            return;

        try
        {
            var (status, items) = await _notificationService.ReadAsync();
            if (NotificationCenter.Visibility != Visibility.Visible)
                return;

            NotificationList.Children.Clear();
            NotificationPermissionButton.Visibility =
                status == Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Unspecified
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            if (status == Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Allowed)
            {
                NotificationStatus.Text = items.Count == 0
                    ? "اعلان تازه‌ای موجود نیست."
                    : $"{items.Count} اعلان";

                foreach (var item in items)
                {
                    var card = new Border
                    {
                        Margin = new Thickness(0, 0, 0, 10),
                        Padding = new Thickness(16),
                        CornerRadius = new CornerRadius(14),
                        Background = (System.Windows.Media.Brush)FindResource("DashboardSurfaceBrush"),
                        BorderBrush = (System.Windows.Media.Brush)FindResource("DashboardBorderBrush"),
                        BorderThickness = new Thickness(1)
                    };
                    var content = new StackPanel();
                    content.Children.Add(new TextBlock
                    {
                        Text = item.AppName,
                        FontSize = 12,
                        Foreground = (System.Windows.Media.Brush)FindResource("DashboardMutedTextBrush")
                    });
                    content.Children.Add(new TextBlock
                    {
                        Text = item.Title,
                        FontSize = 16,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = (System.Windows.Media.Brush)FindResource("DashboardTextBrush"),
                        Margin = new Thickness(0, 4, 0, 0),
                        TextWrapping = TextWrapping.Wrap
                    });
                    if (!string.IsNullOrWhiteSpace(item.Message))
                    {
                        content.Children.Add(new TextBlock
                        {
                            Text = item.Message,
                            FontSize = 13,
                            Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(210, 215, 225)),
                            Margin = new Thickness(0, 6, 0, 0),
                            TextWrapping = TextWrapping.Wrap
                        });
                    }
                    content.Children.Add(new TextBlock
                    {
                        Text = item.CreatedAt.LocalDateTime.ToString("yyyy/MM/dd HH:mm"),
                        FontSize = 11,
                        Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(140, 148, 160)),
                        Margin = new Thickness(0, 8, 0, 0)
                    });
                    card.Child = content;
                    NotificationList.Children.Add(card);
                }
            }
            else
            {
                NotificationStatus.Text = status switch
                {
                    Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Denied =>
                        "دسترسی اعلان‌ها رد شده است؛ آن را از تنظیمات اعلان‌های ویندوز تغییر بده.",
                    _ => "برای مشاهدهٔ اعلان‌ها، دسترسی را فعال کن."
                };
            }
        }
        catch (Exception exception)
        {
            NotificationStatus.Text = $"خواندن اعلان‌ها ناموفق بود: {exception.Message}";
        }
    }

    private void SaveAndCloseWidgetDesigner_Click(object sender, RoutedEventArgs e)
    {
        if (SaveWidgetConfig())
        {
            WidgetDesignerStatus.Text = "تنظیمات ویجت‌ها ذخیره شد.";
            CloseWidgetDesigner_Click(sender, e);
        }
    }

    private void CreateWidget_Click(object sender, RoutedEventArgs e)
    {
        var title = string.IsNullOrWhiteSpace(WidgetTitleInput.Text)
            ? "ویجت جدید"
            : WidgetTitleInput.Text.Trim();
        var selected = WidgetTypeSelector.SelectedIndex;

        WidgetBase widget = selected switch
        {
            1 => CreateMetricWidget("memory", title),
            2 => CreateMetricWidget("disk", title),
            3 => CreateClockWidget(title),
            4 => CreateNoteWidget(title),
            _ => CreateMetricWidget("cpu", title)
        };

        DashboardWidgetHost.AddWidget(widget);
        WireWidgetRemoval(widget);
        DashboardWidgetHost.SetCustomizing(true);
    }

    private void LoadWidgetConfig()
    {
        if (File.Exists(_widgetConfigPath))
        {
            try
            {
                var items = JsonSerializer.Deserialize<List<WidgetConfig>>(
                    File.ReadAllText(_widgetConfigPath));
                if (items is not null)
                {
                    foreach (var item in items)
                    {
                        if (item.Type == "performance")
                        {
                            AddLoadedWidget(CreateMetricWidget("cpu", "پردازنده"), item.IsEnabled);
                            AddLoadedWidget(CreateMetricWidget("memory", "حافظهٔ RAM"), item.IsEnabled);
                            AddLoadedWidget(CreateMetricWidget("disk", "فضای دیسک"), item.IsEnabled);
                            continue;
                        }

                        var widget = item.Type switch
                        {
                            "cpu" => CreateMetricWidget("cpu", item.Title),
                            "memory" => CreateMetricWidget("memory", item.Title),
                            "disk" => CreateMetricWidget("disk", item.Title),
                            "clock" => CreateClockWidget(item.Title),
                            "note" => CreateNoteWidget(item.Title),
                            _ => CreateNoteWidget(item.Title)
                        };
                        AddLoadedWidget(widget, item.IsEnabled);
                    }
                    return;
                }
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or JsonException)
            {
                _widgetConfigLoadError = $"تنظیمات ویجت‌ها بارگذاری نشد: {exception.Message}";
            }
        }

        AddLoadedWidget(CreateMetricWidget("cpu", "پردازنده"), true);
        AddLoadedWidget(CreateMetricWidget("memory", "حافظهٔ RAM"), true);
        AddLoadedWidget(CreateMetricWidget("disk", "فضای دیسک"), true);
    }

    private void AddLoadedWidget(WidgetBase widget, bool isEnabled)
    {
        widget.IsVisible = isEnabled;
        DashboardWidgetHost.AddWidget(widget);
        WireWidgetRemoval(widget);
    }

    private WidgetBase CreateMetricWidget(string type, string title)
    {
        var value = PerformanceValue("--");
        var detail = new TextBlock
        {
            Text = type switch
            {
                "cpu" => "مصرف پردازنده",
                "memory" => "مصرف حافظهٔ فیزیکی",
                _ => "فضای استفاده‌شده"
            },
            FontSize = 13,
            Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 178, 192)),
            Margin = new Thickness(0, 0, 0, 8)
        };
        var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        content.Children.Add(detail);
        content.Children.Add(value);

        var widget = new WidgetBase
        {
            Title = title,
            WidgetContent = content,
            WidgetTypeId = type
        };

        var values = type switch
        {
            "cpu" => _cpuValues,
            "memory" => _ramValues,
            _ => _diskValues
        };
        values[widget.Id] = value;
        return widget;
    }

    private WidgetBase CreateClockWidget(string title)
    {
        var timeValue = new TextBlock
        {
            Text = DateTime.Now.ToString("HH:mm:ss"),
            FontSize = 32,
            FontWeight = FontWeights.SemiBold,
            Foreground = System.Windows.Media.Brushes.White
        };
        var dateValue = new TextBlock
        {
            Text = DateTime.Now.ToString("dddd، d MMMM yyyy"),
            Margin = new Thickness(0, 8, 0, 0),
            Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 178, 192))
        };

        var content = new StackPanel();
        content.Children.Add(timeValue);
        content.Children.Add(dateValue);

        var widget = new WidgetBase
        {
            Title = title,
            WidgetContent = content,
            WidgetTypeId = "clock"
        };
        _clockValues[widget.Id] = (timeValue, dateValue);
        return widget;
    }

    private static WidgetBase CreateNoteWidget(string title) =>
        new()
        {
            Title = title,
            WidgetContent = new System.Windows.Controls.TextBox
            {
                Text = "",
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 90,
                Padding = new Thickness(10),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(37, 43, 54)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0)
            },
            WidgetTypeId = "note"
        };

    private void WireWidgetRemoval(WidgetBase widget)
    {
        widget.RemoveRequested += (_, _) =>
        {
            DashboardWidgetHost.RemoveWidget(widget.Id);
            _cpuValues.Remove(widget.Id);
            _ramValues.Remove(widget.Id);
            _diskValues.Remove(widget.Id);
            _clockValues.Remove(widget.Id);
            UpdatePerformance();
        };
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        WidgetDesigner.Visibility = Visibility.Collapsed;
        NotificationCenter.Visibility = Visibility.Collapsed;
        FavoriteAppsPanel.Visibility = Visibility.Collapsed;
        DashboardWidgetHost.SetCustomizing(false);
        RefreshWidgetSettings();
        SettingsPanel.Visibility = Visibility.Visible;
        SettingsStatus.Text = _widgetConfigLoadError ?? "تغییرات را ذخیره کن تا دفعهٔ بعد هم باقی بمانند.";
    }

    private void RefreshLauncherApps()
    {
        var result = _appLauncherService.GetStartMenuApps();
        _launcherEntries = result.Entries;
        AppsStatus.Text = _favoriteAppsLoadError ?? (result.Warnings.Count > 0
            ? string.Join(Environment.NewLine, result.Warnings)
            : $"{_favoriteShortcutPaths.Count} برنامهٔ منتخب از {_launcherEntries.Count} میان‌بر موجود.");
        AppsManagerStatus.Text = result.Warnings.Count > 0
            ? string.Join(Environment.NewLine, result.Warnings)
            : $"{_launcherEntries.Count} میان‌بر برنامه پیدا شد.";
        UpdateFavoriteAppTiles();
        if (FavoriteAppsPanel.Visibility == Visibility.Visible)
            UpdateAppsManagerList();
    }

    private void LoadFavoriteApps()
    {
        try
        {
            foreach (var shortcutPath in _appLauncherService.LoadFavoriteApps())
                _favoriteShortcutPaths.Add(shortcutPath);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            _favoriteAppsLoadError = $"برنامه‌های منتخب بارگذاری نشدند: {exception.Message}";
        }
    }

    private void AppsSearch_TextChanged(object sender, TextChangedEventArgs e) =>
        UpdateFavoriteAppTiles();

    private void AppsManagerSearch_TextChanged(object sender, TextChangedEventArgs e) =>
        UpdateAppsManagerList();

    private void UpdateFavoriteAppTiles()
    {
        if (FavoriteAppsList is null)
            return;

        FavoriteAppsList.Children.Clear();
        var query = AppsSearchInput.Text.Trim();
        var matches = _launcherEntries
            .Where(entry => _favoriteShortcutPaths.Contains(entry.ShortcutPath))
            .Where(entry => entry.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .ToArray();
        string? iconError = null;

        foreach (var entry in matches)
        {
            var content = new StackPanel
            {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = System.Windows.VerticalAlignment.Center
            };
            System.Windows.Media.ImageSource? icon;
            try
            {
                icon = _appLauncherService.GetIcon(entry);
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.ExternalException)
            {
                iconError = $"خواندن آیکن «{entry.Name}» ناموفق بود: {exception.Message}";
                icon = null;
            }
            if (icon is not null)
            {
                content.Children.Add(new System.Windows.Controls.Image
                {
                    Source = icon,
                    Width = 48,
                    Height = 48,
                    Margin = new Thickness(0, 0, 0, 10)
                });
            }
            content.Children.Add(new TextBlock
            {
                Text = entry.Name,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 128
            });

            var button = new System.Windows.Controls.Button
            {
                Content = content,
                Tag = entry,
                ToolTip = entry.Name,
                Style = (Style)FindResource("DashboardButtonStyle"),
                Width = 160,
                Height = 130,
                Margin = new Thickness(10)
            };
            button.Click += LaunchApp_Click;
            FavoriteAppsList.Children.Add(button);
        }

        if (matches.Length == 0)
        {
            FavoriteAppsList.Children.Add(new TextBlock
            {
                Text = _favoriteShortcutPaths.Count == 0
                    ? "هنوز برنامه‌ای انتخاب نشده؛ «انتخاب برنامه‌ها» را بزن و برنامه‌های دلخواهت را اضافه کن."
                    : "برنامه‌ای با این نام در فهرست منتخب پیدا نشد.",
                Foreground = (System.Windows.Media.Brush)FindResource("DashboardMutedTextBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(10, 4, 10, 0)
            });
        }

        if (iconError is not null)
            AppsStatus.Text = iconError;
    }

    private void OpenAppsManager_Click(object sender, RoutedEventArgs e)
    {
        _favoritePathsBeforeEditing = new HashSet<string>(
            _favoriteShortcutPaths,
            StringComparer.OrdinalIgnoreCase);
        WidgetDesigner.Visibility = Visibility.Collapsed;
        NotificationCenter.Visibility = Visibility.Collapsed;
        SettingsPanel.Visibility = Visibility.Collapsed;
        DashboardWidgetHost.SetCustomizing(false);
        UpdateAppsManagerList();
        FavoriteAppsPanel.Visibility = Visibility.Visible;
    }

    private void UpdateAppsManagerList()
    {
        if (AppsManagerList is null)
            return;

        AppsManagerList.Children.Clear();
        var query = AppsManagerSearchInput.Text.Trim();
        var matches = _launcherEntries
            .Where(entry => entry.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .ToArray();
        UpdateAppsManagerStatus(matches.Length);

        foreach (var entry in matches)
        {
            var toggle = new System.Windows.Controls.CheckBox
            {
                Content = entry.Name,
                Tag = entry.ShortcutPath,
                IsChecked = _favoriteShortcutPaths.Contains(entry.ShortcutPath),
                Style = (Style)FindResource("DashboardCheckBoxStyle"),
                FontSize = 15,
                Margin = new Thickness(0, 0, 0, 14)
            };
            toggle.Checked += FavoriteAppSelection_Changed;
            toggle.Unchecked += FavoriteAppSelection_Changed;
            AppsManagerList.Children.Add(toggle);
        }

        if (matches.Length == 0)
        {
            AppsManagerList.Children.Add(new TextBlock
            {
                Text = "برنامه‌ای با این نام پیدا نشد.",
                Foreground = (System.Windows.Media.Brush)FindResource("DashboardMutedTextBrush")
            });
        }
    }

    private void FavoriteAppSelection_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.CheckBox { Tag: string shortcutPath } toggle)
            return;

        if (toggle.IsChecked == true)
            _favoriteShortcutPaths.Add(shortcutPath);
        else
            _favoriteShortcutPaths.Remove(shortcutPath);

        UpdateAppsManagerStatus(_launcherEntries.Count(entry =>
            entry.Name.Contains(
                AppsManagerSearchInput.Text.Trim(),
                StringComparison.CurrentCultureIgnoreCase)));
        AppsStatus.Text = $"{_favoriteShortcutPaths.Count} برنامهٔ منتخب از {_launcherEntries.Count} میان‌بر موجود.";
        UpdateFavoriteAppTiles();
    }

    private void UpdateAppsManagerStatus(int matchingCount) =>
        AppsManagerStatus.Text =
            $"{matchingCount} نتیجه از {_launcherEntries.Count} میان‌بر؛ {_favoriteShortcutPaths.Count} برنامه انتخاب شده.";

    private void SaveFavoriteApps_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _appLauncherService.SaveFavoriteApps(_favoriteShortcutPaths);
            _favoritePathsBeforeEditing = new HashSet<string>(
                _favoriteShortcutPaths,
                StringComparer.OrdinalIgnoreCase);
            FavoriteAppsPanel.Visibility = Visibility.Collapsed;
            AppsStatus.Text = $"{_favoriteShortcutPaths.Count} برنامهٔ منتخب ذخیره شد.";
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            AppsManagerStatus.Text = $"ذخیرهٔ برنامه‌های منتخب ناموفق بود: {exception.Message}";
        }
    }

    private void CancelAppsManager_Click(object sender, RoutedEventArgs e)
    {
        _favoriteShortcutPaths.Clear();
        _favoriteShortcutPaths.UnionWith(_favoritePathsBeforeEditing);
        FavoriteAppsPanel.Visibility = Visibility.Collapsed;
        UpdateFavoriteAppTiles();
    }

    private void LaunchApp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: LauncherEntry entry })
            return;

        Hide();
        try
        {
            _appLauncherService.Launch(entry);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Show();
            EnterFullscreen();
            Activate();
            AppsStatus.Text = $"اجرای «{entry.Name}» ناموفق بود: {exception.Message}";
        }
    }

    private void CloseSettings_Click(object sender, RoutedEventArgs e) =>
        SettingsPanel.Visibility = Visibility.Collapsed;

    private void RefreshWidgetSettings()
    {
        WidgetSettingsList.Children.Clear();
        foreach (var widget in DashboardWidgetHost.Widgets)
        {
            var toggle = new System.Windows.Controls.CheckBox
            {
                Content = widget.Title,
                IsChecked = widget.IsVisible,
                Tag = widget,
                Style = (Style)FindResource("DashboardCheckBoxStyle"),
                FontSize = 15,
                Foreground = System.Windows.Media.Brushes.White,
                Margin = new Thickness(0, 0, 0, 14)
            };
            toggle.Checked += WidgetVisibility_Changed;
            toggle.Unchecked += WidgetVisibility_Changed;
            WidgetSettingsList.Children.Add(toggle);
        }

        if (WidgetSettingsList.Children.Count == 0)
        {
            WidgetSettingsList.Children.Add(new TextBlock
            {
                Text = "ویجتی برای تنظیم وجود ندارد. از بخش «ویجت‌ها» یکی بساز.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 178, 192))
            });
        }
    }

    private void WidgetVisibility_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.CheckBox { Tag: WidgetBase widget } toggle)
            widget.IsVisible = toggle.IsChecked == true;
    }

    private void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        if (SaveWidgetConfig())
        {
            SettingsStatus.Text = "تنظیمات ذخیره شد.";
            _widgetConfigLoadError = null;
        }
    }

    private bool SaveWidgetConfig()
    {
        try
        {
            var items = DashboardWidgetHost.Widgets
                .Select(widget => new WidgetConfig
                {
                    Type = widget.WidgetTypeId,
                    Title = widget.Title,
                    IsEnabled = widget.IsVisible
                })
                .ToList();

            Directory.CreateDirectory(Path.GetDirectoryName(_widgetConfigPath)!);
            File.WriteAllText(_widgetConfigPath, JsonSerializer.Serialize(items));
            return true;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            var message = $"ذخیرهٔ تنظیمات ناموفق بود: {exception.Message}";
            SettingsStatus.Text = message;
            WidgetDesignerStatus.Text = message;
            return false;
        }
    }

    private sealed class WidgetConfig
    {
        public string Type { get; init; } = "note";
        public string Title { get; init; } = "ویجت";
        public bool IsEnabled { get; init; } = true;
    }
}
