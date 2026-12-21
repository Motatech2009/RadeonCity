using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RadeonCity
{
    internal sealed class GraphicsSlider : Control
    {
        private readonly int minimum;
        private const int Maximum = 150;
        private int value = -1;

        internal GraphicsSlider(int minimum, int value)
        {
            this.minimum = minimum;
            AccessibleRole = AccessibleRole.Slider;
            TabStop = true;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.Selectable | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            Value = value;
        }

        internal int Value
        {
            get { return value; }
            set
            {
                int next = Math.Min(Maximum, Math.Max(minimum, value));
                if (next == this.value) return;
                this.value = next;
                AccessibleDescription = next + "%";
                if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
                Invalidate();
            }
        }

        private int TrackLeft { get { return 8; } }
        private int TrackRight { get { return Math.Max(TrackLeft + 1, Width - 53); } }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: case Keys.Home: case Keys.End: return true;
                default: return base.IsInputKey(keyData);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.Down: Value -= 5; break;
                case Keys.Right: case Keys.Up: Value += 5; break;
                case Keys.Home: Value = minimum; break;
                case Keys.End: Value = Maximum; break;
                default: base.OnKeyDown(e); return;
            }
            e.Handled = true;
        }

        private void UpdatePosition(int x)
        {
            double proportion = (double)(x - TrackLeft) / (TrackRight - TrackLeft);
            int snapped = (int)Math.Round((minimum + (Maximum - minimum) * proportion) / 5) * 5;
            Value = snapped;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || e.X > TrackRight + 8) return;
            Focus();
            Capture = true;
            UpdatePosition(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture) UpdatePosition(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) Capture = false;
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent == null ? LauncherStyle.Surface : Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int center = Height / 2;
            int thumb = TrackLeft + (TrackRight - TrackLeft) * (Value - minimum) / (Maximum - minimum);
            using (var track = new SolidBrush(LauncherStyle.ControlBorder))
                g.FillRectangle(track, TrackLeft, center - 2, TrackRight - TrackLeft, 4);
            if (thumb > TrackLeft)
            {
                var fill = new Rectangle(TrackLeft, center - 2, thumb - TrackLeft, 4);
                using (var gradient = new LinearGradientBrush(fill, LauncherStyle.NeonCoral, LauncherStyle.NeonViolet, 0F))
                    g.FillRectangle(gradient, fill);
            }
            using (var dot = new SolidBrush(LauncherStyle.Text))
            using (var rim = new Pen(LauncherStyle.NeonViolet, 2))
            {
                g.FillEllipse(dot, thumb - 6, center - 6, 12, 12);
                g.DrawEllipse(rim, thumb - 6, center - 6, 12, 12);
            }
            TextRenderer.DrawText(g, Value + "%", Font, new Rectangle(TrackRight + 12, 0, 41, Height),
                LauncherStyle.Text, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
        }
    }
}
