using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace BattleNetSwitcher.Forms
{
    internal sealed class AccountRow : UserControl
    {
        public event EventHandler<string>? SwitchRequested;
        public event EventHandler<string>? RemoveRequested;

        public AccountRow(string email, bool isCurrent, int index)
        {
            DoubleBuffered = true;
            BackColor = Ui.Canvas;
            AccessibleName = isCurrent ? $"{email}，当前账号" : email;
            Height = 68;
            Margin = new Padding(0, 0, 0, 8);
            Cursor = Cursors.Hand;

            var name = new Label
            {
                Text = email, AutoEllipsis = true, UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent
            };
            var current = new Label
            {
                Text = "● 当前", ForeColor = Ui.Green, BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter, Visible = isCurrent
            };
            void Switch(object? sender, EventArgs e) => SwitchRequested?.Invoke(this, email);
            var change = Ui.Action("切换", 76, Switch);
            change.AccessibleName = $"切换至 {email}";
            change.BackColor = isCurrent ? Ui.Highlight : Color.White;
            var remove = new Button
            {
                Text = "×", AccessibleName = $"移除 {email}", FlatStyle = FlatStyle.Flat,
                BackColor = Color.Transparent, ForeColor = Ui.Muted
            };
            remove.FlatAppearance.BorderSize = 0;
            remove.FlatAppearance.MouseOverBackColor = Color.MistyRose;
            remove.Click += (_, _) =>
            {
                var result = MessageBox.Show(this,
                    $"从本区服移除 {email}？\r\n将删除该邮箱在所有区服的本地快照，不影响战网账号。",
                    "确认移除", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (result == DialogResult.Yes) RemoveRequested?.Invoke(this, email);
            };

            Layout += (_, _) =>
            {
                int size = LogicalToDeviceUnits(34);
                int top = (Height - size) / 2;
                remove.SetBounds(Width - size - LogicalToDeviceUnits(6), top, size, size);
                change.SetBounds(remove.Left - LogicalToDeviceUnits(76), top, LogicalToDeviceUnits(72), size);

                int left = LogicalToDeviceUnits(64);
                int badge = isCurrent ? LogicalToDeviceUnits(66) : 0;
                int available = change.Left - left - badge - LogicalToDeviceUnits(8);
                int line = Math.Min(size, Font.Height + LogicalToDeviceUnits(4));
                name.SetBounds(left, (Height - line) / 2, Math.Min(name.PreferredWidth, Math.Max(0, available)), line);
                current.SetBounds(name.Right, top, badge, size);
            };

            var initial = StringInfo.GetNextTextElement(email).ToUpperInvariant();
            var (tint, ink) = AvatarColors(index);
            Paint += (_, e) =>
            {
                Ui.RoundedBox(e.Graphics, ClientRectangle, LogicalToDeviceUnits(10),
                    isCurrent ? Ui.Highlight : Color.White, isCurrent ? Color.FromArgb(156, 194, 252) : Ui.Line);

                int side = LogicalToDeviceUnits(36);
                var circle = new Rectangle(LogicalToDeviceUnits(16), (Height - side) / 2, side, side);
                using var brush = new SolidBrush(tint);
                e.Graphics.FillEllipse(brush, circle);
                TextRenderer.DrawText(e.Graphics, initial, Font, circle, ink,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            };
            DoubleClick += Switch;
            name.DoubleClick += Switch;
            current.DoubleClick += Switch;
            Controls.AddRange([name, current, change, remove]);
        }

        private static (Color Tint, Color Ink) AvatarColors(int index) => (index % 3) switch
        {
            0 => (Color.FromArgb(207, 229, 255), Ui.Blue),
            1 => (Color.FromArgb(238, 233, 255), Color.FromArgb(98, 56, 192)),
            _ => (Color.FromArgb(255, 236, 215), Ui.Warning)
        };
    }
}
