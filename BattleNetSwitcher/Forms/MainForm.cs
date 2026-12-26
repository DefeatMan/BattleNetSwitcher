using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.Versioning;
using System.Windows.Forms;
using BattleNetSwitcher.Core;

namespace BattleNetSwitcher.Forms
{
    [SupportedOSPlatform("windows")]
    internal sealed class MainForm : Form
    {
        private readonly NetworkPanel _network = new();
        private readonly Label _mode = new();
        private readonly RadioButton[] _tabs;

        public MainForm()
        {
            SuspendLayout();
            Text = "BattleNetSwitcher";
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(680, 520);
            MinimumSize = new Size(600, 480);
            Icon = LoadAppIcon();
            ForeColor = Ui.Ink;
            BackColor = Color.White;

            var nav = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, Height = 52, WrapContents = false, TabIndex = 0,
                Padding = new Padding(12, 0, 0, 0)
            };
            var pages = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Canvas, TabIndex = 1 };
            var settings = new SettingsPanel();
            settings.Saved += OnSettingsSaved;
            _tabs = [
                AddTab("账号切换", new AccountPanel()),
                AddTab("一键拔线", _network),
                AddTab("设置", settings)
            ];
            _tabs[0].Checked = true;
            Controls.Add(pages);
            Controls.Add(nav);
            Controls.Add(Footer());
            ApplyPulloutState();
            ResumeLayout(performLayout: true);

            RadioButton AddTab(string title, Control page)
            {
                page.Dock = DockStyle.Fill;
                page.Visible = false;
                pages.Controls.Add(page);
                var tab = new RadioButton
                {
                    Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat,
                    Text = title, TextAlign = ContentAlignment.MiddleCenter,
                    ForeColor = Ui.Muted, Cursor = Cursors.Hand, Margin = Padding.Empty,
                    Size = new Size(title.Length * 16 + 28, nav.Height)
                };
                tab.FlatAppearance.BorderSize = 0;
                tab.FlatAppearance.CheckedBackColor = Color.White;
                tab.FlatAppearance.MouseOverBackColor = Ui.Canvas;
                tab.FlatAppearance.MouseDownBackColor = Ui.Highlight;
                tab.CheckedChanged += (_, _) =>
                {
                    page.Visible = tab.Checked;
                    tab.ForeColor = tab.Checked ? Ui.Blue : Ui.Muted;
                };
                tab.Paint += (_, e) =>
                {
                    if (!tab.Checked) return;
                    e.Graphics.Clear(tab.Focused && ShowFocusCues ? Ui.Canvas : Color.White);
                    TextRenderer.DrawText(e.Graphics, title, tab.Font, tab.ClientRectangle, Ui.Blue,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    int inset = tab.LogicalToDeviceUnits(14);
                    using var brush = new SolidBrush(Ui.Blue);
                    e.Graphics.FillRectangle(brush, inset, tab.Height - 3, tab.Width - 2 * inset, 3);
                };
                nav.Controls.Add(tab);
                return tab;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData != (Keys.Control | Keys.Tab) && keyData != (Keys.Control | Keys.Shift | Keys.Tab))
                return base.ProcessCmdKey(ref msg, keyData);

            int index = Array.FindIndex(_tabs, t => t.Checked);
            int step = keyData.HasFlag(Keys.Shift) ? -1 : 1;
            var next = _tabs[(index + step + _tabs.Length) % _tabs.Length];
            next.Checked = true;
            next.Focus();
            return true;
        }

        private Panel Footer()
        {
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 32, Padding = new Padding(18, 0, 18, 0), TabIndex = 2 };
            var version = new LinkLabel
            {
                Dock = DockStyle.Left, TextAlign = ContentAlignment.MiddleLeft,
                Text = $"v{AppInfo.Version}", LinkColor = Ui.Muted,
                LinkBehavior = LinkBehavior.HoverUnderline, Enabled = AppInfo.ReleasesUrl.Length > 0,
                AccessibleDescription = "查看 GitHub 发布页"
            };
            version.LinkClicked += (_, _) => OpenReleasesPage();
            _mode.Dock = DockStyle.Fill;
            _mode.TextAlign = ContentAlignment.MiddleRight;
            footer.Controls.Add(_mode);
            footer.Controls.Add(version);
            return footer;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);

            if (Program.AutoDisabledPulloutDueToUacRefusal)
            {
                MessageBox.Show(this,
                    "未获得管理员权限，已禁用一键拔线。可在设置中重新启用并重启程序。",
                    "已禁用一键拔线",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void OnSettingsSaved(object? sender, bool needRestart)
        {
            ApplyPulloutState();

            if (needRestart)
            {
                var r = MessageBox.Show(this,
                    "一键拔线设置将在重启后生效。现在重启吗？",
                    "需要重启",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (r == DialogResult.Yes)
                    RestartSelf();
            }
        }

        private void ApplyPulloutState()
        {
            bool disabled = AppSettings.Current.DisablePullout;
            _network.Enabled = !disabled;
            _mode.Text = disabled ? "一键拔线已禁用" : AccountSwitcher.IsProcessElevated() ? "管理员模式" : "普通用户";
            _mode.ForeColor = Ui.Muted;
        }

        private void RestartSelf()
        {
            try
            {
                string? exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe)) return;

                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = AppContext.BaseDirectory,
                    UseShellExecute = true
                });

                Application.Exit();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "重启失败：" + ex.Message,
                    "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenReleasesPage()
        {
            string url = AppInfo.ReleasesUrl;
            if (string.IsNullOrEmpty(url)) return;

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "无法打开浏览器：" + ex.Message + Environment.NewLine + url,
                    "打开链接失败",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static Icon? LoadAppIcon()
        {
            try
            {
                string? exe = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exe) && System.IO.File.Exists(exe))
                {
                    var extracted = Icon.ExtractAssociatedIcon(exe);
                    if (extracted != null) return extracted;
                }
            }
            catch { }

            try
            {
                var icoPath = System.IO.Path.Combine(AppContext.BaseDirectory, "app.ico");
                if (System.IO.File.Exists(icoPath)) return new Icon(icoPath);
            }
            catch { }

            return SystemIcons.Application;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { _network.CleanupRules(); }
            catch { }

            base.OnFormClosed(e);
        }
    }
}
