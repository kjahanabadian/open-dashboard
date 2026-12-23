using System.Configuration;
using System.Data;
using System.Windows;
using System.IO;
using Microsoft.Win32;

namespace Dashboard;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
    private System.Windows.Forms.NotifyIcon? trayIcon;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var window = new MainWindow();
        MainWindow = window;
        window.Closing += (_, args) =>
        {
            if (!isExiting)
            {
                args.Cancel = true;
                window.Hide();
            }
        };

        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("نمایش داشبورد", null, (_, _) => ShowDashboard());
        menu.Items.Add("خروج", null, (_, _) => { isExiting = true; Shutdown(); });

        trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "داشبورد شخصی",
            ContextMenuStrip = menu,
            Visible = true
        };
        trayIcon.MouseClick += (_, args) =>
        {
            if (args.Button == System.Windows.Forms.MouseButtons.Left)
                ToggleDashboard();
        };

        window.WindowState = System.Windows.WindowState.Normal;
        window.Show();
        window.EnterFullscreen();
        window.Activate();
        RegisterStartupShortcut();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (trayIcon is not null)
        {
            trayIcon.Visible = false;
            trayIcon.Dispose();
        }
        base.OnExit(e);
    }

    private void ToggleDashboard()
    {
        if (MainWindow?.IsVisible == true && MainWindow.WindowState != WindowState.Minimized)
            MainWindow.Hide();
        else ShowDashboard();
    }

    private bool isExiting;

    private void RegisterStartupShortcut()
    {
        try
        {
            var executable = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(executable)) return;
            using var runKey = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            runKey?.SetValue("PersonalDashboard", $"\"{executable}\"");
        }
        catch
        {
            // Startup registration is best-effort; the dashboard remains usable from its executable.
        }
    }

    private void ShowDashboard()
    {
        if (MainWindow is null) return;
        if (MainWindow is MainWindow dashboard)
            dashboard.EnterFullscreen();
        MainWindow.Show();
        MainWindow.Activate();
    }
}



