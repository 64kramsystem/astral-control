using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace AstralControl;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var instance = new Mutex(true, @"Local\AstralControl", out bool first);
        if (!first) return;

        using var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        using var tray = new NotifyIcon { Text = "Astral Control", Icon = icon, Visible = true };
        try
        {
            using var gpu = new Gpu();
            if (!gpu.Connect())
            {
                NotifyAndExit("No ASUS ROG Astral RTX 5090 found.");
                return;
            }

            var settings = Settings.Load();
            try { settings.ReadProfile(); }
            catch (Exception ex)
            {
                if (settings.Profile == Settings.DefaultProfile) throw;
                settings.Profile = Settings.DefaultProfile;
                settings.ReadProfile();
                tray.ShowBalloonTip(5000, "Using the default fan profile", ex.Message, ToolTipIcon.Warning);
            }
            using var window = new MainForm(tray, gpu, settings);
            if (Array.Exists(args, a => a == "--tray"))
            {
                window.Opacity = 0;
                window.Shown += (_, _) => { window.Hide(); window.Opacity = 1; };
            }
            Application.Run(window);
        }
        catch (DllNotFoundException)
        {
            NotifyAndExit("No Astral RTX 5090 or NVIDIA driver available.");
        }
        catch (Exception ex)
        {
            NotifyAndExit(ex.Message);
        }
    }

    private static void NotifyAndExit(string message)
    {
        using var notice = new TrayNotice("Exiting", Color.FromArgb(0, 103, 184));
        using var timer = new System.Windows.Forms.Timer { Interval = 5000 };
        timer.Tick += (_, _) => Application.ExitThread();
        notice.Display(message);
        timer.Start();
        Application.Run();
    }
}
