using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace Stats.App.Resources;

public static class AppIconGenerator
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Icon CreateAppIcon(int size = 32)
    {
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            var rect = new RectangleF(1, 1, size - 2, size - 2);
            using var bgPath = RoundedRect(rect, size * 0.24f);
            using var bgBrush = new LinearGradientBrush(rect, Color.FromArgb(255, 22, 128, 255), Color.FromArgb(255, 76, 86, 232), 45f);
            g.FillPath(bgBrush, bgPath);

            // Signature 3-bar chart glyph (matching Stats icon)
            using var white = new SolidBrush(Color.White);
            float barW = size * 0.16f;
            float gap = size * 0.08f;
            float startX = (size - (barW * 3 + gap * 2)) / 2f;
            float baseY = size * 0.78f;

            DrawBar(g, white, startX, baseY, barW, size * 0.30f);
            DrawBar(g, white, startX + barW + gap, baseY, barW, size * 0.54f);
            DrawBar(g, white, startX + (barW + gap) * 2, baseY, barW, size * 0.42f);
        }

        return IconFromBitmap(bmp);
    }

    public static Icon CreateMetricTrayIcon(string topLabel, int percent, Color accentColor)
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.Transparent);

            var rect = new RectangleF(1, 1, size - 2, size - 2);
            using var path = RoundedRect(rect, 6f);
            using var bg = new SolidBrush(Color.FromArgb(235, 24, 25, 30));
            using var border = new Pen(Color.FromArgb(140, accentColor), 1.5f);
            g.FillPath(bg, path);
            g.DrawPath(border, path);

            using var labelFont = new Font("Segoe UI", 7.2f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var valueFont = new Font("Segoe UI", 13.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var labelBrush = new SolidBrush(Color.FromArgb(190, 220, 225, 235));
            using var valueBrush = new SolidBrush(accentColor);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

            g.DrawString(topLabel, labelFont, labelBrush, new RectangleF(0, 2, size, 10), sf);
            g.DrawString(Math.Clamp(percent, 0, 99).ToString(), valueFont, valueBrush, new RectangleF(0, 11, size, 19), sf);
        }

        return IconFromBitmap(bmp);
    }

    private static Icon IconFromBitmap(Bitmap bmp)
    {
        var hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static void DrawBar(Graphics g, Brush brush, float x, float baseY, float w, float h)
    {
        using var path = RoundedRect(new RectangleF(x, baseY - h, w, h), w * 0.35f);
        g.FillPath(brush, path);
    }

    private static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
