using System.Drawing;
using System.Windows.Forms;

namespace AstralControl;

// Windows can suppress tray notifications while a game is running.
internal sealed class PinWarning : Form
{
    private readonly Label message = new() { AutoSize = true, Padding = new Padding(16) };
    protected override bool ShowWithoutActivation => true;

    public PinWarning()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.Firebrick;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 11, FontStyle.Bold);
        message.MaximumSize = new Size(420, 0);
        Controls.Add(message);
    }

    public void Display(string text)
    {
        message.Text = "Astral Control  ·  12V-2x6 warning\n" + text;
        ClientSize = message.PreferredSize;
        var area = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(area.Right - Width - 16, area.Bottom - Height - 16);
        if (!Visible) Show();
    }
}
