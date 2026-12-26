using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BattleNetSwitcher.Forms
{
    internal static class Ui
    {
        public static readonly Color Ink = Color.FromArgb(17, 39, 69);
        public static readonly Color Muted = Color.FromArgb(79, 101, 130);
        public static readonly Color Blue = Color.FromArgb(21, 99, 218);
        public static readonly Color Green = Color.FromArgb(9, 116, 81);
        public static readonly Color Warning = Color.FromArgb(156, 83, 0);
        public static readonly Color Error = Color.FromArgb(188, 44, 49);
        public static readonly Color Canvas = Color.FromArgb(245, 248, 253);
        public static readonly Color Line = Color.FromArgb(210, 223, 241);
        public static readonly Color Highlight = Color.FromArgb(232, 242, 255);

        public static Button Action(string text, int width, EventHandler click, bool primary = false)
        {
            var button = new ActionButton(primary) { Text = text, Size = new Size(width, 36) };
            button.Click += click;
            return button;
        }

        public static Label Caption(string text) => new()
        {
            Text = text, AutoSize = true, Margin = new Padding(0, 0, 0, 6)
        };

        public static TableLayoutPanel Page()
        {
            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true, ColumnCount = 1, Padding = new Padding(22, 18, 22, 16)
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return content;
        }

        public static TableLayoutPanel FieldRow(Control input, params Button[] buttons)
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 36, Margin = Padding.Empty,
                ColumnCount = buttons.Length + 1, RowCount = 1
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            input.Margin = Padding.Empty;
            row.Controls.Add(input);
            foreach (var button in buttons)
            {
                row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                button.Margin = new Padding(8, 0, 0, 0);
                row.Controls.Add(button);
            }
            return row;
        }

        public static void RoundedBox(Graphics graphics, Rectangle bounds, int radius, Color fill, Color edge)
        {
            int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height) - 1);
            if (d <= 0) return;

            using var path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
            path.AddArc(bounds.Right - d - 1, bounds.Top, d, d, 270, 90);
            path.AddArc(bounds.Right - d - 1, bounds.Bottom - d - 1, d, d, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - d - 1, d, d, 90, 90);
            path.CloseFigure();

            using var brush = new SolidBrush(fill);
            using var pen = new Pen(edge);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.FillPath(brush, path);
            graphics.DrawPath(pen, path);
        }

        private sealed class ActionButton : Button
        {
            private readonly bool _primary;

            public ActionButton(bool primary)
            {
                _primary = primary;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                Cursor = Cursors.Hand;
                BackColor = Canvas;
                ForeColor = primary ? Color.White : Blue;
                Margin = Padding.Empty;
                UseMnemonic = false;
                DoubleBuffered = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(BackColor);
                bool hover = Enabled && ClientRectangle.Contains(PointToClient(MousePosition));
                var fill = _primary ? (hover ? Color.FromArgb(12, 78, 187) : Blue)
                                    : (hover ? Highlight : Color.White);
                if (!Enabled) fill = Canvas;
                var edge = Focused && ShowFocusCues ? Ink : _primary && Enabled ? fill : Line;
                RoundedBox(e.Graphics, ClientRectangle, LogicalToDeviceUnits(7), fill, edge);
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Enabled ? ForeColor : Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }
}
