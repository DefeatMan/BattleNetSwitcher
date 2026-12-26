using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using BattleNetSwitcher.Core;

namespace BattleNetSwitcher.Forms
{
    internal sealed class AddAccountDialog : Form
    {
        private readonly ComboBox _region = new()
        {
            AccessibleName = "区服", DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat, Location = new Point(22, 44), Width = 416
        };
        private readonly TextBox _email = new()
        {
            AccessibleName = "邮箱", PlaceholderText = "战网已保存的邮箱",
            Location = new Point(22, 111), Width = 416
        };
        private readonly Label _status = new()
        {
            Location = new Point(22, 231), Size = new Size(416, 48), AutoEllipsis = true, UseMnemonic = false
        };
        private readonly Button _launch;
        private List<string> _baseline = [];
        private CancellationTokenSource? _polling;

        public string Email { get; private set; } = "";
        public string SelectedRegion { get; private set; } = "CN";
        public bool Confirmed { get; private set; }

        public AddAccountDialog(string presetRegion)
        {
            SuspendLayout();
            Text = "添加账号";
            StartPosition = FormStartPosition.Manual;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(460, 338);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowIcon = false;
            BackColor = Ui.Canvas;
            ForeColor = Ui.Ink;

            var regionLabel = Ui.Caption("区服");
            regionLabel.Location = new Point(20, 17);
            _region.Items.AddRange(RegionInfo.All);
            _region.SelectedItem = RegionInfo.FromCode(presetRegion);
            var emailLabel = Ui.Caption("邮箱");
            emailLabel.Location = new Point(20, 84);
            var hint = Ui.Caption("新账号可留空邮箱，启动战网后登录并勾选“记住密码”。");
            hint.Location = new Point(20, 148);
            hint.ForeColor = Ui.Muted;

            _launch = Ui.Action("启动战网并等待登录", 176, OnLaunchAndWait);
            _launch.Location = new Point(22, 182);
            var rescan = Ui.Action("刷新检测", 100, (_, _) => Scan());
            rescan.Location = new Point(206, 182);

            var cancel = Ui.Action("取消", 88, (_, _) => Close());
            cancel.Location = new Point(254, 282);
            var add = Ui.Action("添加", 88, OnAdd, primary: true);
            add.Location = new Point(350, 282);
            Controls.AddRange([regionLabel, _region, emailLabel, _email, hint, _launch, rescan, _status, cancel, add]);
            AcceptButton = add;
            CancelButton = cancel;
            ResumeLayout(performLayout: true);
        }

        private void Status(string text, Color color)
        {
            _status.Text = text;
            _status.ForeColor = color;
        }

        private async void OnLaunchAndWait(object? sender, EventArgs e)
        {
            if (_region.SelectedItem is not RegionInfo region) return;

            _polling?.Cancel();
            try { _baseline = AccountSwitcher.LoadAccounts(); }
            catch { _baseline = []; }

            _launch.Enabled = false;
            Status($"正在启动战网 · {region.DisplayName}", Ui.Blue);
            try
            {
                await Task.Run(() => AccountSwitcher.LaunchForRegion(region));
            }
            catch (Exception ex)
            {
                if (!IsDisposed) Status("启动失败：" + ex.Message, Ui.Error);
                return;
            }
            finally
            {
                if (!IsDisposed) _launch.Enabled = true;
            }
            if (IsDisposed) return;

            using var polling = new CancellationTokenSource();
            _polling = polling;
            try
            {
                await WaitForLogin(polling.Token);
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (_polling == polling) _polling = null;
            }
        }

        private async Task WaitForLogin(CancellationToken token)
        {
            var started = DateTime.UtcNow;
            while (!token.IsCancellationRequested)
            {
                List<string> saved;
                try { saved = await Task.Run(AccountSwitcher.LoadAccounts, token); }
                catch (OperationCanceledException) { throw; }
                catch { saved = []; } // 客户端写入配置期间可能暂时无法读取。

                if (token.IsCancellationRequested || FillNewAccount(saved)) return;
                int seconds = (int)(DateTime.UtcNow - started).TotalSeconds;
                if (seconds >= 180)
                {
                    Status("等待超时。登录后请点“刷新检测”。", Ui.Warning);
                    return;
                }
                if (seconds % 5 == 0) Status($"正在等待战网登录 · {seconds} 秒", Ui.Blue);
                await Task.Delay(800, token);
            }
        }

        private bool FillNewAccount(List<string> saved)
        {
            var added = saved.Except(_baseline, StringComparer.OrdinalIgnoreCase).ToList();
            if (added.Count == 0) return false;

            _email.Text = added[0];
            Status(added.Count == 1 ? "已填入邮箱，请确认后添加。"
                : $"已填入第一个账号。其他账号：{string.Join("、", added.Skip(1))}", Ui.Green);
            return true;
        }

        private void Scan()
        {
            try
            {
                var saved = AccountSwitcher.LoadAccounts();
                if (!FillNewAccount(saved))
                    Status(saved.Count == 0 ? "请先在战网登录并勾选“记住密码”。"
                        : $"未检测到新账号。已保存的 {saved.Count} 个账号可直接填写邮箱。", Ui.Warning);
            }
            catch (Exception ex) { Status("读取配置失败：" + ex.Message, Ui.Error); }
        }

        private void OnAdd(object? sender, EventArgs e)
        {
            if (_region.SelectedItem is not RegionInfo region) return;
            try
            {
                var saved = AccountSwitcher.LoadAccounts();
                if (string.IsNullOrWhiteSpace(_email.Text) && !FillNewAccount(saved))
                {
                    Status("请填写邮箱，或启动战网登录新账号。", Ui.Warning);
                    _email.Focus();
                    return;
                }

                string email = _email.Text.Trim();
                if (!saved.Contains(email, StringComparer.OrdinalIgnoreCase))
                {
                    Status("战网尚未保存此邮箱，请先登录并勾选“记住密码”。", Ui.Warning);
                    return;
                }
                Email = email;
            }
            catch (Exception ex)
            {
                Status("读取配置失败：" + ex.Message, Ui.Error);
                return;
            }

            SelectedRegion = region.Code;
            Confirmed = true;
            Close();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // 非模态窗口需手动对齐到主窗口所在的屏幕。
            var area = Owner?.Bounds ?? Screen.FromPoint(Cursor.Position).WorkingArea;
            var screen = Screen.FromRectangle(area).WorkingArea;
            int x = area.Left + (area.Width - Width) / 2;
            int y = area.Top + (area.Height - Height) / 2;
            Location = new Point(Math.Max(screen.Left, Math.Min(x, screen.Right - Width)),
                                 Math.Max(screen.Top, Math.Min(y, screen.Bottom - Height)));
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _polling?.Cancel();
            base.OnFormClosed(e);
        }
    }
}
