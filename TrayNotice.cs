using System.Drawing;
using System.Windows.Forms;

namespace AstralControl;

// Windows can suppress native tray notifications.
internal sealed class TrayNotice : Form
{
    private readonly string title;
    private readonly Label message = new() { AutoSize = true, Padding = new Padding(16) };
    protected override bool ShowWithoutActivation => true;

    public TrayNotice(string title, Color background)
    {
        this.title = title;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = background;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 11, FontStyle.Bold);
        message.MaximumSize = new Size(420, 0);
        Controls.Add(message);
    }

    public void Display(string text)
    {
        message.Text = $"Astral Control  ·  {title}\n{text}";
        ClientSize = message.PreferredSize;
        var area = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(area.Right - Width - 16, area.Bottom - Height - 16);
        if (!Visible) Show();
    }
}
