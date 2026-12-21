using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace RadeonCity
{
    internal sealed class HeroBanner : Control
    {
        private readonly RadeonHardware hardware;
        private readonly Bitmap artwork = Load("RadeonCity.Hero.jpg");
        private readonly Bitmap logo = Load("RadeonCity.Logo.png");
        private readonly Font badgeFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        private readonly Font captionFont = new Font("Segoe UI", 9F);

        internal HeroBanner(RadeonHardware hardware)
        {
            this.hardware = hardware;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            AccessibleName = "Radeon City VI";
            AccessibleDescription = hardware == null ? "GPU Radeon não detectada" : hardware.Label;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }

        private static Bitmap Load(string name)
        {
            using (Stream stream = typeof(HeroBanner).Assembly.GetManifestResourceStream(name))
            {
                if (stream == null) return null;
                using (var image = new Bitmap(stream)) return new Bitmap(image);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (artwork != null) artwork.Dispose();
                if (logo != null) logo.Dispose();
                badgeFont.Dispose();
                captionFont.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics canvas = e.Graphics;
            canvas.Clear(LauncherStyle.Background);
            if (Width < 32 || Height < 32) return;
            canvas.SmoothingMode = SmoothingMode.AntiAlias;
            canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (artwork != null)
            {
                float scale = Math.Max((float)Width / artwork.Width, (float)Height / artwork.Height);
                float width = artwork.Width * scale, height = artwork.Height * scale;
                canvas.DrawImage(artwork, (Width - width) * 0.71F, (Height - height) * 0.50F, width, height);
            }
            var bottom = new Rectangle(0, Height * 3 / 5, Width, Height - Height * 3 / 5);
            using (var shade = new LinearGradientBrush(bottom, Color.FromArgb(0, LauncherStyle.Background),
                LauncherStyle.Background, LinearGradientMode.Vertical))
                canvas.FillRectangle(shade, bottom);

            int inset = LauncherStyle.Pixels(canvas, 24);
            int logoBottom = Height - LauncherStyle.Pixels(canvas, 35);
            if (logo != null)
            {
                float maxWidth = Math.Min(LauncherStyle.Pixels(canvas, 332), Width * 0.42F);
                float scale = Math.Min(maxWidth / logo.Width, (logoBottom - LauncherStyle.Pixels(canvas, 16)) / (float)logo.Height);
                if (scale > 0)
                    canvas.DrawImage(logo, inset, logoBottom - logo.Height * scale, logo.Width * scale, logo.Height * scale);
            }
            else
            {
                TextRenderer.DrawText(canvas, AccessibleName, badgeFont, new Point(inset, logoBottom - captionFont.Height),
                    LauncherStyle.Text, TextFormatFlags.NoPrefix);
            }

            TextRenderer.DrawText(canvas, "Launcher AMD  ·  " + Installation.Version, captionFont,
                new Point(inset + 3, Height - LauncherStyle.Pixels(canvas, 26)), LauncherStyle.Muted, TextFormatFlags.NoPrefix);
            PaintGpu(canvas, inset);
        }

        private void PaintGpu(Graphics canvas, int inset)
        {
            int top = LauncherStyle.Pixels(canvas, 18);
            int size = LauncherStyle.Pixels(canvas, 14);
            int height = LauncherStyle.Pixels(canvas, hardware == null ? 38 : 48);
            int width = Math.Min(LauncherStyle.Pixels(canvas, 310), (Width - 2 * inset) / 2);
            if (width < LauncherStyle.Pixels(canvas, 150) || Height < top + height) return;

            var badge = new Rectangle(Width - width - inset, top, width, height);
            using (var shape = LauncherStyle.Rounded(badge, LauncherStyle.Pixels(canvas, 10)))
            using (var fill = new SolidBrush(Color.FromArgb(218, LauncherStyle.Surface)))
            using (var outline = new Pen(Color.FromArgb(172, LauncherStyle.ControlBorder)))
            {
                canvas.FillPath(fill, shape);
                canvas.DrawPath(outline, shape);
            }

            int x = badge.X + LauncherStyle.Pixels(canvas, 14), y = badge.Y + (height - size) / 2;
            using (var pen = new Pen(LauncherStyle.Text))
            {
                int chipInset = size / 4;
                canvas.DrawRectangle(pen, x, y, size, size);
                canvas.DrawRectangle(pen, x + chipInset, y + chipInset, size - 2 * chipInset, size - 2 * chipInset);
                for (int i = 1; i < 4; i++)
                {
                    int pin = size * i / 4;
                    canvas.DrawLine(pen, x + pin, y - 3, x + pin, y);
                    canvas.DrawLine(pen, x + pin, y + size, x + pin, y + size + 3);
                }
            }

            int textX = x + size + LauncherStyle.Pixels(canvas, 12);
            var text = new Rectangle(textX, badge.Y, badge.Right - textX - LauncherStyle.Pixels(canvas, 9),
                hardware == null ? height : height / 2 + 2);
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(canvas, hardware == null ? "GPU Radeon não detectada" : hardware.Label,
                badgeFont, text, LauncherStyle.Text, flags);
            if (hardware == null) return;

            int dot = LauncherStyle.Pixels(canvas, 6);
            using (var status = new SolidBrush(LauncherStyle.Good))
                canvas.FillEllipse(status, textX + 2, badge.Y + height * 3 / 4 - dot / 2, dot, dot);
            TextRenderer.DrawText(canvas, "GPU detectada", captionFont,
                new Rectangle(textX + dot + 8, badge.Y + height / 2, text.Width - dot - 8, height / 2),
                LauncherStyle.Muted, flags);
        }
    }
}
