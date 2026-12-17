using System.Drawing;
using System.Windows.Forms;

namespace AstralControl;

internal sealed class Connector : Control
{
    private Reading reading;
    private static readonly Color Edge = Color.FromArgb(54, 66, 79);

    public Connector() => DoubleBuffered = true;

    public void UpdateReadings(Reading next)
    {
        reading = next;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int cell = Width / 6, row = Height / 4, padding = row / 5;
        using var edge = new SolidBrush(Edge);
        g.FillRectangle(edge, 2 * cell, 0, 2 * cell, row);
        g.FillRectangle(edge, 0, row, Width, 2 * row + padding * 2);
        int bottom = 3 * row + padding * 2;
        g.FillRectangle(edge, 2 * cell, bottom, 2 * cell, row / 2);
        for (int i = 0; i < 4; i++)
            g.FillRectangle(Brushes.White, 2 * cell + (2 * i + 1) * cell / 4 - padding / 2,
                bottom + padding / 2, padding, padding);

        void Center(string text, int x, int y, int width, Color color) =>
            TextRenderer.DrawText(g, text, Font, new Rectangle(x, y, width, row), color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        Center("LATCH", 2 * cell, 0, 2 * cell, Color.White);
        for (int i = 0; i < 6; i++)
        {
            int pitch = (Width - 2 * padding) / 6;
            int x = padding + pitch * i, width = pitch - padding / 2;
            int y = row + padding;
            g.FillRectangle(Brushes.WhiteSmoke, x, y, width, row - padding / 2);
            Center("GND", x, y, width, Edge);
            var current = reading?.Amps?[i];
            int warning = reading?.Warnings[i] ?? 0;
            Brush fill = current == null ? Brushes.WhiteSmoke : warning > 0 ? Brushes.Firebrick :
                warning < 0 ? Brushes.DarkOrange : Brushes.Honeydew;
            g.FillRectangle(fill, x, y + row, width, row);
            Center(current.HasValue ? $"{current:0.00} A" : "—", x, y + row, width,
                warning > 0 ? Color.White : warning < 0 ? Color.Black : current == null ? Edge : Color.DarkGreen);
        }
    }
}
