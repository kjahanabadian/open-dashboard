using System.Runtime.InteropServices;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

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
    private TextBlock? _cpuValue;
    private TextBlock? _ramValue;
    private TextBlock? _diskValue;

    public MainWindow()
    {
        InitializeComponent();
        AddPerformanceWidget();
        _performanceTimer.Tick += (_, _) => UpdatePerformance();
        _performanceTimer.Start();
        UpdatePerformance();
        Loaded += (_, _) => EnterFullscreen();
        Activated += (_, _) => EnterFullscreen();
        Closed += (_, _) =>
        {
            _performanceTimer.Stop();
            _cpuCounter.Dispose();
        };
    }

    private void AddPerformanceWidget()
    {
        _cpuValue = PerformanceValue("--");
        _ramValue = PerformanceValue("--");
        _diskValue = PerformanceValue("--");

        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition());
        content.ColumnDefinitions.Add(new ColumnDefinition());
        content.ColumnDefinitions.Add(new ColumnDefinition());

        content.Children.Add(PerformanceMetric("CPU", _cpuValue, 0));
        content.Children.Add(PerformanceMetric("RAM", _ramValue, 1));
        content.Children.Add(PerformanceMetric("دیسک", _diskValue, 2));

        DashboardWidgetHost.AddWidget(new WidgetBase
        {
            Title = "عملکرد سیستم",
            WidgetContent = content
        });
    }

    private static TextBlock PerformanceValue(string value) =>
        new()
        {
            Text = value,
            FontSize = 24,
            FontWeight = FontWeights.SemiBold,
            Foreground = System.Windows.Media.Brushes.White
        };

    private static StackPanel PerformanceMetric(string title, TextBlock value, int column)
    {
        var panel = new StackPanel
        {
            Margin = new Thickness(8),
            VerticalAlignment = VerticalAlignment.Center
        };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13,
            Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(170, 178, 192)),
            Margin = new Thickness(0, 0, 0, 8)
        });
        panel.Children.Add(value);

        Grid.SetColumn(panel, column);
        return panel;
    }

    private void UpdatePerformance()
    {
        try
        {
            var cpu = _cpuCounter.NextValue();
            if (_cpuValue is not null)
                _cpuValue.Text = $"{cpu:0.0}%";
        }
        catch
        {
            if (_cpuValue is not null)
                _cpuValue.Text = "نامشخص";
        }

        if (GetMemoryStatus(out var memory))
        {
            var usedPercent = 100.0 - (memory.AvailableBytes * 100.0 / memory.TotalBytes);
            var usedGb = (memory.TotalBytes - memory.AvailableBytes) / 1024d / 1024d / 1024d;
            var totalGb = memory.TotalBytes / 1024d / 1024d / 1024d;
            if (_ramValue is not null)
                _ramValue.Text = $"{usedGb:0.0}/{totalGb:0.0} GB";
            _ramValue?.SetValue(ToolTipProperty, $"{usedPercent:0.0}% در حال استفاده");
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
                if (_diskValue is not null)
                    _diskValue.Text = $"{usedGb:0.0}/{totalGb:0.0} GB";
                _diskValue?.SetValue(ToolTipProperty, $"{usedPercent:0.0}% در حال استفاده");
            }
        }
        catch
        {
            if (_diskValue is not null)
                _diskValue.Text = "نامشخص";
        }
    }

    private void HideButton_Click(object sender, RoutedEventArgs e) => Hide();

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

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
}
