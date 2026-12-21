using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RadeonCity
{
    internal abstract class LauncherWindow : Form
    {
        private const int UseImmersiveDarkMode = 20;
        private const int WindowCornerPreference = 33;
        private const int BorderColor = 34;
        private const int CaptionColor = 35;
        private const int TextColor = 36;
        private const int DefaultColor = -1;
        private const int RoundCorners = 2;

        private static readonly Icon AppIcon = ReadAppIcon();
        private static readonly Color ActiveOutline = Color.FromArgb(157, 84, 59);
        private static readonly Color InactiveOutline = Color.FromArgb(89, 58, 52);
        private static readonly Color Caption = Color.FromArgb(19, 15, 21);
        private bool active;
        private bool nativeCorners;

        protected LauncherWindow()
        {
            Padding = new Padding(8, 5, 8, 8);
            SetStyle(ControlStyles.ResizeRedraw, true);
            if (AppIcon != null) Icon = AppIcon;
        }

        private static Icon ReadAppIcon()
        {
            using (Stream resource = typeof(LauncherWindow).Assembly.GetManifestResourceStream("RadeonCity.App.ico"))
                return resource == null ? null : new Icon(resource);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyNativeFrame();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var area = Screen.FromControl(this).WorkingArea;
            var size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
            int left = Math.Max(area.Left, Math.Min(Left, area.Right - size.Width));
            int top = Math.Max(area.Top, Math.Min(Top, area.Bottom - size.Height));
            Bounds = new Rectangle(left, top, size.Width, size.Height);
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            ApplyActivation(true);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            ApplyActivation(false);
        }

        protected override void OnSystemColorsChanged(EventArgs e)
        {
            base.OnSystemColorsChanged(e);
            if (IsHandleCreated) ApplyNativeFrame();
            Invalidate();
        }

        private void ApplyActivation(bool focused)
        {
            active = focused;
            if (IsHandleCreated && !SystemInformation.HighContrast)
                SetAttribute(BorderColor, ColorTranslator.ToWin32(active ? ActiveOutline : InactiveOutline));
            Invalidate();
        }

        private void ApplyNativeFrame()
        {
            bool highContrast = SystemInformation.HighContrast;
            // DWM leaves its default frame in place when an attribute is unsupported.
            SetAttribute(UseImmersiveDarkMode, highContrast ? 0 : 1);
            nativeCorners = SetAttribute(WindowCornerPreference, highContrast ? 0 : RoundCorners) == 0;
            SetAttribute(BorderColor, highContrast ? DefaultColor : ColorTranslator.ToWin32(active ? ActiveOutline : InactiveOutline));
            SetAttribute(CaptionColor, highContrast ? DefaultColor : ColorTranslator.ToWin32(Caption));
            SetAttribute(TextColor, highContrast ? DefaultColor : ColorTranslator.ToWin32(LauncherStyle.Text));
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            if (WindowState == FormWindowState.Maximized || SystemInformation.HighContrast) return;
            int width = ClientSize.Width, height = ClientSize.Height;
            if (width <= Padding.Horizontal || height <= Padding.Vertical) return;

            var warm = Color.FromArgb(active ? 56 : 32, 179, 86, 56);
            PaintEdge(e.Graphics, new Rectangle(0, 0, width, Padding.Top), warm, LinearGradientMode.Vertical, false);
            PaintEdge(e.Graphics, new Rectangle(0, 0, Padding.Left, height), warm, LinearGradientMode.Horizontal, false);
            PaintEdge(e.Graphics, new Rectangle(width - Padding.Right, 0, Padding.Right, height), warm, LinearGradientMode.Horizontal, true);
            PaintEdge(e.Graphics, new Rectangle(0, height - Padding.Bottom, width, Padding.Bottom), warm, LinearGradientMode.Vertical, true);
            if (!nativeCorners)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var rim = new Pen(active ? ActiveOutline : InactiveOutline))
                using (var outline = LauncherStyle.Rounded(Rectangle.Inflate(ClientRectangle, -1, -1), LauncherStyle.Pixels(e.Graphics, 12)))
                    e.Graphics.DrawPath(rim, outline);
            }
        }

        private static void PaintEdge(Graphics canvas, Rectangle area, Color color, LinearGradientMode direction, bool reverse)
        {
            if (area.Width < 1 || area.Height < 1) return;
            Color transparent = Color.FromArgb(0, color);
            using (var fade = new LinearGradientBrush(area, reverse ? transparent : color,
                reverse ? color : transparent, direction))
                canvas.FillRectangle(fade, area);
        }

        private int SetAttribute(int attribute, int value)
        {
            return DwmSetWindowAttribute(Handle, attribute, ref value, sizeof(int));
        }

        [DllImport("dwmapi.dll", ExactSpelling = true)]
        private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);
    }
}
