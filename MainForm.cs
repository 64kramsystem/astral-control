using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace AstralControl;

internal sealed class MainForm : Form
{
    private readonly NumericUpDown watts, low, high;
    private readonly Label curve, status, telemetry;
    private readonly TextBox filename = new() { ReadOnly = true, BackColor = Color.White };
    private readonly Connector connector = new();
    private readonly NotifyIcon tray;
    private TrayNotice pinWarning;
    private readonly ManualResetEvent stopping = new(false);
    private readonly Thread worker;
    private volatile Settings settings;
    private string profile;
    private int alerts;
    private bool exiting;

    public MainForm(NotifyIcon tray, Gpu gpu, Settings initial)
    {
        this.tray = tray;
        settings = initial;
        Text = "Astral Control     ·     ASUS ROG Astral RTX 5090";
        Icon = tray.Icon;
        Font = new Font("Segoe UI", 10);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(618, 480);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(249, 249, 249);

        LabelAt("Power cap", 26, 22, 126);
        watts = Number(157, 22, 400, 600, initial.Watts, "Power cap");
        LabelAt("W", 255, 22, 30);

        LabelAt("Fan profile", 26, 69, 126);
        Place(filename, 157, 69, 332, 27);
        ButtonAt("Browse…", 500, 66, (_, _) => Browse());
        curve = LabelAt("", 157, 98, 436);
        curve.ForeColor = Color.FromArgb(65, 83, 106);
        curve.Font = new Font(Font.FontFamily, 9.5f);
        curve.AutoEllipsis = true;
        Preview(initial);

        LabelAt("Pin thresholds", 26, 142, 128);
        LabelAt("Low", 157, 142, 39);
        low = Number(200, 142, 0, 9.1m, initial.Low, "Low current in amps");
        LabelAt("A     /     High", 298, 142, 107);
        high = Number(410, 142, 0.1m, 9.2m, initial.High, "High current in amps");
        LabelAt("A", 507, 142, 30);

        Place(new Panel { BackColor = Color.LightGray }, 26, 191, 566, 1);
        LabelAt("12V-2x6 connector", 26, 205, 200).Font = new Font(Font, FontStyle.Bold);
        LabelAt("Looking into the GPU socket, latch up", 258, 205, 334).TextAlign = ContentAlignment.MiddleRight;
        Place(connector, 81, 244, 456, 134);
        status = LabelAt("Reading GPU…", 16, 368, 586);
        status.Font = new Font(Font.FontFamily, 9);
        status.Height = 48;
        status.TextAlign = ContentAlignment.MiddleCenter;

        Place(new Panel { BackColor = Color.LightGray }, 0, 420, 618, 1);
        telemetry = LabelAt("", 26, 436, 440);
        telemetry.ForeColor = Color.FromArgb(65, 83, 106);
        var apply = ButtonAt("Apply", 500, 434, (_, _) => Apply());
        apply.BackColor = Color.FromArgb(0, 103, 184);
        apply.ForeColor = Color.White;
        apply.FlatStyle = FlatStyle.Flat;
        apply.FlatAppearance.BorderSize = 0;
        AcceptButton = apply;

        tray.ContextMenuStrip = new ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("Open", null, (_, _) => Open());
        tray.ContextMenuStrip.Items.Add("Exit", null, (_, _) => { exiting = true; Close(); });
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Open(); };
        tray.BalloonTipClicked += (_, _) => Open();

        // Keep regulating temperature while a file picker or dialog is open.
        worker = new Thread(() =>
        {
            do
            {
                var reading = new Reading(gpu, settings);
                BeginInvoke(new Action(() => Display(reading)));
            } while (!stopping.WaitOne(1000));
        }) { IsBackground = true };
        Load += (_, _) => worker.Start();
    }

    private void Place(Control c, int x, int y, int width, int height)
    {
        c.SetBounds(x, y, width, height);
        Controls.Add(c);
    }

    private Label LabelAt(string text, int x, int y, int width)
    {
        var label = new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft };
        Place(label, x, y, width, 27);
        return label;
    }

    private Button ButtonAt(string text, int x, int y, EventHandler click)
    {
        var button = new Button { Text = text, UseVisualStyleBackColor = true };
        Place(button, x, y, 92, 33);
        button.Click += click;
        return button;
    }

    private NumericUpDown Number(int x, int y, decimal min, decimal max, decimal value, string name)
    {
        bool amps = max < 10;
        var number = new NumericUpDown { Minimum = min, Maximum = max, Value = value,
            AccessibleName = name, DecimalPlaces = amps ? 1 : 0, Increment = amps ? 0.1m : 1 };
        Place(number, x, y, 89, 27);
        return number;
    }

    private void Preview(Settings next)
    {
        profile = next.Profile;
        filename.Text = Path.GetFileName(profile);
        curve.Text = next.Curve;
    }

    private void Browse()
    {
        using var picker = new OpenFileDialog { Filter = "Fan profiles (*.xml)|*.xml",
            InitialDirectory = AppDomain.CurrentDomain.BaseDirectory, RestoreDirectory = true };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var next = new Settings();
            string bundled = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Settings.DefaultProfile);
            if (!string.Equals(picker.FileName, bundled, StringComparison.OrdinalIgnoreCase))
                next.Profile = picker.FileName;
            next.ReadProfile();
            Preview(next);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Cannot read fan profile"); }
    }

    private void Apply()
    {
        try
        {
            var next = new Settings { Watts = (int)watts.Value, Low = low.Value, High = high.Value, Profile = profile };
            next.Save();
            Preview(next);
            settings = next;
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Cannot save settings"); }
    }

    private void Display(Reading reading)
    {
        telemetry.Text = $"Power cap {reading.Cap}     ·     {reading.Fans}";
        connector.UpdateReadings(reading);
        bool warning = reading.Alerts != 0;
        status.ForeColor = warning ? Color.Firebrick : Color.FromArgb(65, 83, 106);
        status.Text = warning ? reading.Message : reading.Loaded
            ? "All six readings are within range" : "Low-current warnings start at 25 A total";
        tray.Icon = warning ? SystemIcons.Warning : Icon;
        tray.Text = warning ? "Astral Control • Check GPU" : $"{reading.Cap}    {reading.Fans}";
        if (Array.Exists(reading.Warnings, value => value != 0))
        {
            if (pinWarning == null || pinWarning.IsDisposed)
                pinWarning = new TrayNotice("12V-2x6 warning", Color.Firebrick);
            pinWarning.Display(reading.Message);
        }
        else
        {
            pinWarning?.Hide();
            if ((reading.Alerts & ~alerts) != 0)
                tray.ShowBalloonTip(5000, "Astral Control", reading.Message, ToolTipIcon.Warning);
        }
        alerts = reading.Alerts;
    }

    private void Open()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!exiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        stopping.Set();
        worker.Join();
        stopping.Dispose();
        pinWarning?.Dispose();
        base.OnFormClosing(e);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState == FormWindowState.Minimized) Hide();
    }
}
