using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RadeonCity
{
    internal static class LauncherStyle
    {
        internal static readonly Color Background = Color.FromArgb(13, 14, 18);
        internal static readonly Color Surface = Color.FromArgb(27, 29, 39);
        internal static readonly Color Elevated = Color.FromArgb(35, 37, 48);
        internal static readonly Color Input = Color.FromArgb(34, 36, 47);
        internal static readonly Color Text = Color.FromArgb(244, 245, 247);
        internal static readonly Color Muted = Color.FromArgb(162, 165, 179);
        internal static readonly Color Border = Color.FromArgb(48, 50, 62);
        internal static readonly Color Accent = Color.FromArgb(255, 59, 48);
        internal static readonly Color Coral = Color.FromArgb(255, 105, 64);
        internal static readonly Color NeonCoral = Color.FromArgb(255, 94, 98);
        internal static readonly Color NeonViolet = Color.FromArgb(160, 68, 255);
        internal static readonly Color ControlBorder = Color.FromArgb(88, 93, 110);
        internal static readonly Color Good = Color.FromArgb(147, 230, 187);
        internal static readonly Color Caution = Color.FromArgb(255, 212, 144);

        internal static int Pixels(Graphics canvas, int logical)
        {
            return (int)Math.Round(logical * canvas.DpiX / 96F);
        }

        internal static TableLayoutPanel Column(params float[] rowHeights)
        {
            var table = new TableLayoutPanel();
            SetRows(table, rowHeights);
            return table;
        }

        private static void SetRows(TableLayoutPanel table, float[] rowHeights)
        {
            table.ColumnCount = 1;
            table.Dock = DockStyle.Fill;
            table.Margin = Padding.Empty;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (float height in rowHeights)
                table.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
            table.RowCount = rowHeights.Length;
        }

        internal static TableLayoutPanel Split(float rightWidth, int gap = 12)
        {
            var row = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, Dock = DockStyle.Fill,
                Margin = Padding.Empty, BackColor = Color.Transparent };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, gap));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, rightWidth));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            return row;
        }

        internal static Label Label(string text, Color color, float size = 10, bool strong = false)
        {
            return new Label { Text = text, ForeColor = color, Dock = DockStyle.Fill, Margin = Padding.Empty,
                TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, AutoEllipsis = true,
                Font = new Font("Segoe UI", size, strong ? FontStyle.Bold : FontStyle.Regular) };
        }

        internal static Label Heading(string text, bool gauge)
        {
            var heading = new CardHeading(gauge) { Text = text, ForeColor = Text, Dock = DockStyle.Fill, Margin = Padding.Empty,
                TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 12F, FontStyle.Bold) };
            return heading;
        }

        internal static ComboBox Select(string name)
        {
            return new DarkComboBox { AccessibleName = name, DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 0), FlatStyle = FlatStyle.Flat,
                DrawMode = DrawMode.OwnerDrawFixed, BackColor = Input, ForeColor = Text };
        }

        internal static Panel PathInput(TextBox input)
        {
            var frame = new RoundedField { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 3),
                Padding = new Padding(11, 4, 11, 3), BackColor = Color.Transparent };
            input.Dock = DockStyle.Fill;
            input.Margin = Padding.Empty;
            input.BorderStyle = BorderStyle.None;
            frame.Controls.Add(input);
            input.GotFocus += delegate { frame.Invalidate(); };
            input.LostFocus += delegate { frame.Invalidate(); };
            return frame;
        }

        internal static Button Button(string text, bool main = false)
        {
            return new DarkButton(main) { Text = text, Dock = DockStyle.Fill, Margin = new Padding(0, 1, 0, 3),
                FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false, BackColor = Color.Transparent,
                ForeColor = main ? Background : Text, Font = new Font("Segoe UI", main ? 12F : 10F, FontStyle.Bold) };
        }

        internal static TabControl Tabs(params string[] names)
        {
            var tabs = new DarkTabs { Name = "MainTabs", AccessibleName = "Seções do Radeon City", Dock = DockStyle.Fill,
                SizeMode = TabSizeMode.Fixed, ItemSize = new Size(132, 36), Margin = Padding.Empty };
            foreach (string name in names)
                tabs.TabPages.Add(new TabPage(name) { BackColor = Background, ForeColor = Text, Padding = new Padding(4, 14, 4, 0) });
            return tabs;
        }

        internal static void PlaceScrollable(TabPage page, Control content)
        {
            page.AutoScroll = false;
            var viewport = new Panel { Name = "PageViewport", Dock = DockStyle.Fill, AutoScroll = true,
                BackColor = Background, Margin = Padding.Empty, TabStop = false };
            content.Dock = DockStyle.Top;
            content.Height = content.MinimumSize.Height;
            viewport.Controls.Add(content);
            page.Controls.Add(viewport);
        }

        internal static TableLayoutPanel Card(params float[] rows)
        {
            var card = new RoundedCard { BackColor = Color.Transparent, Padding = new Padding(20, 12, 20, 12) };
            SetRows(card, rows);
            return card;
        }

        internal static GraphicsPath Rounded(Rectangle rectangle, int radius)
        {
            var shape = new GraphicsPath();
            int diameter = Math.Min(radius * 2, Math.Min(rectangle.Width, rectangle.Height));
            if (diameter < 2) { shape.AddRectangle(rectangle); return shape; }
            shape.AddArc(rectangle.Left, rectangle.Top, diameter, diameter, 180, 90);
            shape.AddArc(rectangle.Right - diameter, rectangle.Top, diameter, diameter, 270, 90);
            shape.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90);
            shape.AddArc(rectangle.Left, rectangle.Bottom - diameter, diameter, diameter, 90, 90);
            shape.CloseFigure();
            return shape;
        }

        internal static void FillGradient(Graphics canvas, Rectangle area, GraphicsPath shape, Color start, Color end, float angle)
        {
            using (var color = new LinearGradientBrush(area, start, end, angle))
                canvas.FillPath(color, shape);
        }

        internal static void PaintControlSurface(Control control, Graphics canvas)
        {
            var position = Point.Empty;
            Color background = Background;
            for (Control layer = control; layer.Parent != null; layer = layer.Parent)
            {
                position.Offset(layer.Left, layer.Top);
                Control parent = layer.Parent;
                if (parent is RoundedCard && parent.Width > 4 && parent.Height > 6)
                {
                    // Sample the card gradient in child coordinates without asking sibling windows to draw.
                    var parentFace = new Rectangle(1 - position.X, 1 - position.Y, parent.Width - 3, parent.Height - 5);
                    using (var gradient = new LinearGradientBrush(parentFace, Elevated, Surface, 90F))
                        canvas.FillRectangle(gradient, control.ClientRectangle);
                    return;
                }
                if (parent.BackColor.A == 255) { background = parent.BackColor; break; }
            }
            using (var fill = new SolidBrush(background)) canvas.FillRectangle(fill, control.ClientRectangle);
        }

        private sealed class RoundedCard : TableLayoutPanel
        {
            internal RoundedCard()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                base.OnPaintBackground(e);
                if (Width < 5 || Height < 7) return;
                Graphics canvas = e.Graphics;
                var quality = canvas.SmoothingMode;
                canvas.SmoothingMode = SmoothingMode.AntiAlias;
                var face = new Rectangle(1, 1, Width - 3, Height - 5);
                var shade = face;
                shade.Offset(1, 3);
                int radius = Pixels(canvas, 12);
                using (var shadow = Rounded(shade, radius))
                using (var dark = new SolidBrush(Color.FromArgb(90, 0, 0, 0)))
                    canvas.FillPath(dark, shadow);
                using (var shape = Rounded(face, radius))
                using (var rim = new Pen(Border))
                {
                    FillGradient(canvas, face, shape, Elevated, Surface, 90F);
                    canvas.DrawPath(rim, shape);
                }
                canvas.SmoothingMode = quality;
            }
        }

        private sealed class RoundedField : Panel
        {
            internal RoundedField()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                Graphics canvas = e.Graphics;
                PaintControlSurface(this, canvas);
                if (Width < 8 || Height < 8) return;
                canvas.SmoothingMode = SmoothingMode.AntiAlias;
                using (var frame = Rounded(Rectangle.Inflate(ClientRectangle, -1, -1), Pixels(canvas, 8)))
                using (var fill = new SolidBrush(Input))
                using (var rim = new Pen(ContainsFocus ? NeonCoral : ControlBorder))
                {
                    canvas.FillPath(fill, frame);
                    canvas.DrawPath(rim, frame);
                }
            }
        }

        private sealed class CardHeading : Label
        {
            private readonly bool gauge;

            internal CardHeading(bool gauge)
            {
                this.gauge = gauge;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var canvas = e.Graphics;
                PaintControlSurface(this, canvas);
                var quality = canvas.SmoothingMode;
                canvas.SmoothingMode = SmoothingMode.AntiAlias;
                int dim = Pixels(canvas, 16), y = (Height - dim) / 2;
                var icon = new Rectangle(0, y, dim, dim);
                using (var pen = new Pen(Muted, Math.Max(1F, canvas.DpiX / 96F)))
                {
                    if (gauge)
                    {
                        canvas.DrawArc(pen, Rectangle.Inflate(icon, -1, -1), 190, 160);
                        canvas.DrawLine(pen, dim / 2, y + dim / 2, dim - 3, y + 3);
                        canvas.DrawEllipse(pen, dim / 2 - 1, y + dim / 2 - 1, 2, 2);
                    }
                    else
                    {
                        canvas.DrawEllipse(pen, Rectangle.Inflate(icon, -3, -3));
                        canvas.DrawEllipse(pen, Rectangle.Inflate(icon, -6, -6));
                        canvas.DrawLine(pen, dim / 2, y, dim / 2, y + 3);
                        canvas.DrawLine(pen, dim / 2, y + dim - 3, dim / 2, y + dim);
                        canvas.DrawLine(pen, 0, y + dim / 2, 3, y + dim / 2);
                        canvas.DrawLine(pen, dim - 3, y + dim / 2, dim, y + dim / 2);
                    }
                }
                canvas.SmoothingMode = quality;
                int left = dim + Pixels(canvas, 8);
                TextRenderer.DrawText(canvas, Text, Font, new Rectangle(left, 0, Math.Max(0, Width - left), Height),
                    ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }

        private sealed class DarkButton : Button
        {
            private readonly bool primary;
            private bool pressed, keyboardPressed;

            internal DarkButton(bool primary)
            {
                this.primary = primary;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed = e.Button == MouseButtons.Left; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
            protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) pressed = false; Invalidate(); }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Space) { keyboardPressed = true; Invalidate(); }
            }

            protected override void OnKeyUp(KeyEventArgs e)
            {
                base.OnKeyUp(e);
                if (e.KeyCode == Keys.Space) { keyboardPressed = false; Invalidate(); }
            }

            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); keyboardPressed = false; Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width < 9 || Height < 9) return;
                Graphics canvas = e.Graphics;
                PaintControlSurface(this, canvas);
                canvas.SmoothingMode = SmoothingMode.AntiAlias;
                var face = Rectangle.Inflate(ClientRectangle, -3, -3);
                bool hover = Enabled && ClientRectangle.Contains(PointToClient(MousePosition));
                bool down = Enabled && ((hover && pressed) || keyboardPressed);
                int radius = Pixels(canvas, 10);
                bool emphasized = primary && Enabled;
                if (emphasized)
                {
                    using (var halo = Rounded(Rectangle.Inflate(face, 2, 2), radius + 1))
                    using (var glow = new SolidBrush(Color.FromArgb(hover ? 83 : 48, Accent)))
                        canvas.FillPath(glow, halo);
                }
                using (var path = Rounded(face, radius))
                {
                    if (emphasized)
                    {
                        Color start = down ? Color.FromArgb(235, 59, 47) : hover ? Color.FromArgb(255, 77, 62) : Accent;
                        Color end = down ? Color.FromArgb(247, 94, 57) : hover ? Color.FromArgb(255, 126, 79) : Coral;
                        FillGradient(canvas, face, path, start, end, 0F);
                    }
                    else
                    {
                        Color tint = Enabled ? (down ? Surface : Elevated) : Surface;
                        using (var brush = new SolidBrush(Color.FromArgb(hover ? 255 : 214, tint)))
                        using (var outline = new Pen(Enabled ? ControlBorder : Border))
                        {
                            canvas.FillPath(brush, path);
                            canvas.DrawPath(outline, path);
                        }
                    }
                }
                Color ink = !Enabled ? Muted : emphasized ? Background : LauncherStyle.Text;
                string label = primary && String.Equals(Text, "&Jogar", StringComparison.OrdinalIgnoreCase)
                    ? Text.ToUpperInvariant() : Text;
                TextRenderer.DrawText(canvas, label, Font, face, ink, TextFormatFlags.HorizontalCenter |
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                    (ShowKeyboardCues ? TextFormatFlags.Default : TextFormatFlags.HidePrefix));
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(canvas, Rectangle.Inflate(face, -4, -4), ink, emphasized ? Accent : Surface);
            }
        }

        private sealed class DarkComboBox : ComboBox
        {
            internal DarkComboBox()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, !SystemInformation.HighContrast);
            }

            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool selected = (e.State & DrawItemState.Selected) != 0;
                bool standard = SystemInformation.HighContrast;
                var background = standard ? (selected ? SystemColors.Highlight : SystemColors.Window) : selected ? Elevated : Input;
                var ink = standard ? (selected ? SystemColors.HighlightText : SystemColors.WindowText) : Enabled ? LauncherStyle.Text : Muted;
                using (var fill = new SolidBrush(background)) e.Graphics.FillRectangle(fill, e.Bounds);
                var bounds = Rectangle.Inflate(e.Bounds, -4, 0);
                TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, bounds, ink,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                e.DrawFocusRectangle();
            }

            protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
            protected override void OnDropDownClosed(EventArgs e) { base.OnDropDownClosed(e); Invalidate(); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

            protected override void OnSystemColorsChanged(EventArgs e)
            {
                base.OnSystemColorsChanged(e);
                SetStyle(ControlStyles.UserPaint, !SystemInformation.HighContrast);
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Width < 40 || Height < 8) return;
                Graphics canvas = e.Graphics;
                PaintControlSurface(this, canvas);
                canvas.SmoothingMode = SmoothingMode.AntiAlias;
                var face = Rectangle.Inflate(ClientRectangle, -1, -1);
                using (var path = Rounded(face, Pixels(canvas, 8)))
                using (var fill = new SolidBrush(Enabled ? Input : Surface))
                using (var rim = new Pen(Focused ? NeonCoral : ControlBorder))
                {
                    canvas.FillPath(fill, path);
                    canvas.DrawPath(rim, path);
                }
                int inset = Pixels(canvas, 10), dropWidth = Pixels(canvas, 28);
                var label = new Rectangle(inset, 0, Math.Max(0, Width - inset - dropWidth), Height);
                var color = Enabled ? LauncherStyle.Text : Muted;
                TextRenderer.DrawText(canvas, GetItemText(SelectedItem), Font, label, color,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                int x = Width - dropWidth / 2, y = Height / 2, size = Pixels(canvas, 4);
                using (var arrow = new Pen(color, Math.Max(1F, canvas.DpiX / 96F)))
                    canvas.DrawLines(arrow, new[] { new Point(x - size, y - size / 2), new Point(x, y + size / 2), new Point(x + size, y - size / 2) });
            }
        }

        private sealed class DarkTabs : TabControl
        {
            internal DarkTabs()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Background);
                var page = DisplayRectangle;
                using (var divider = new Pen(Border))
                    e.Graphics.DrawLine(divider, page.Left, Math.Max(0, page.Top - 1), page.Right, Math.Max(0, page.Top - 1));
                for (int i = 0; i < TabCount; i++)
                {
                    var rect = GetTabRect(i);
                    bool active = i == SelectedIndex;
                    string label = TabPages[i].Text;
                    TextRenderer.DrawText(e.Graphics, label, Font, rect, active ? LauncherStyle.Text : Muted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    if (!active) continue;
                    int length = Math.Max(1, Math.Min(rect.Width - 8, TextRenderer.MeasureText(label, Font).Width + 10));
                    var stripe = new Rectangle(rect.X + (rect.Width - length) / 2, rect.Bottom - 3, length, 3);
                    using (var glow = new SolidBrush(Color.FromArgb(35, NeonCoral)))
                        e.Graphics.FillRectangle(glow, Rectangle.Inflate(stripe, 4, 1));
                    using (var accent = new LinearGradientBrush(stripe, NeonCoral, NeonViolet, 0F))
                        e.Graphics.FillRectangle(accent, stripe);
                    if (Focused && ShowFocusCues)
                        ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(rect, -4, -4), LauncherStyle.Text, Background);
                }
            }

            protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
        }
    }
}
