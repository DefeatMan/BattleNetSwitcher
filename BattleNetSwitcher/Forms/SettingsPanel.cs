using System;
using System.Drawing;
using System.IO;
using System.Runtime.Versioning;
using System.Windows.Forms;
using BattleNetSwitcher.Core;

namespace BattleNetSwitcher.Forms
{
    [SupportedOSPlatform("windows")]
    internal sealed class SettingsPanel : UserControl
    {
        private readonly TextBox _txtExe = new();
        private readonly TextBox _txtConfig = new();
        private readonly TextBox _txtSnapshotRoot = new();
        private readonly CheckBox _chkUseSnapshot = Option("切换账号时自动更新和恢复快照");
        private readonly CheckBox _chkCloseBeforeSave = Option("手动保存快照前关闭战网");
        private readonly CheckBox _chkDisablePullout = Option("禁用一键拔线，启动时不再请求管理员权限");
        private readonly Label _lblStatus = new() { AutoSize = true, ForeColor = Ui.Green };

        // 参数为 true 时需要重启以应用权限变更。
        public event EventHandler<bool>? Saved;

        public SettingsPanel()
        {
            var content = Ui.Page();
            Controls.Add(content);
            AddPath("战网启动程序", _txtExe, "自动查找 Battle.net.exe", () =>
                SelectFile(_txtExe, "选择战网程序", "战网程序 (Battle.net*.exe)|Battle.net*.exe|可执行文件 (*.exe)|*.exe"), reset: false);
            AddPath("战网配置文件", _txtConfig, @"%APPDATA%\Battle.net\Battle.net.config", () =>
                SelectFile(_txtConfig, "选择 Battle.net.config", "战网配置 (Battle.net.config)|Battle.net.config|所有文件 (*.*)|*.*"));
            AddPath("快照目录", _txtSnapshotRoot, @"%APPDATA%\BattleNetSwitcher\Snapshots", SelectSnapshotFolder);
            content.Controls.AddRange([_chkUseSnapshot, _chkCloseBeforeSave, _chkDisablePullout]);

            var save = Ui.Action("保存设置", 108, OnSave, primary: true);
            var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
            _lblStatus.Margin = new Padding(12, 8, 0, 0);
            buttons.Controls.AddRange([save, _lblStatus]);
            content.Controls.Add(buttons);

            void AddPath(string title, TextBox input, string placeholder, Action browse, bool reset = true)
            {
                input.AccessibleName = title;
                input.PlaceholderText = placeholder;
                var pick = Ui.Action("浏览…", 76, (_, _) => browse());
                pick.AccessibleName = $"选择{title}";
                var row = reset
                    ? Ui.FieldRow(input, pick, Ui.Action("恢复默认", 96, (_, _) => input.Clear()))
                    : Ui.FieldRow(input, pick);
                row.Margin = new Padding(0, 0, 0, 12);
                content.Controls.Add(Ui.Caption(title));
                content.Controls.Add(row);
            }

            AppSettings.Reload();
            var settings = AppSettings.Current;
            _txtExe.Text = settings.BattleNetExePath ?? "";
            _txtConfig.Text = settings.BattleNetConfigPath ?? "";
            _txtSnapshotRoot.Text = settings.SnapshotRootPath ?? "";
            _chkDisablePullout.Checked = settings.DisablePullout;
            _chkUseSnapshot.Checked = settings.UseSnapshotOnSwitch;
            _chkCloseBeforeSave.Checked = settings.CloseBattleNetBeforeSave;
        }

        private static CheckBox Option(string text) =>
            new() { Text = text, AutoSize = true, Margin = new Padding(0, 0, 0, 8) };

        private void SelectFile(TextBox input, string title, string filter)
        {
            using var dialog = new OpenFileDialog { Title = title, Filter = filter };
            if (dialog.ShowDialog(this) == DialogResult.OK) input.Text = dialog.FileName;
        }

        private void SelectSnapshotFolder()
        {
            using var dialog = new FolderBrowserDialog { Description = "选择快照根目录" };
            if (dialog.ShowDialog(this) == DialogResult.OK) _txtSnapshotRoot.Text = dialog.SelectedPath;
        }

        private void OnSave(object? sender, EventArgs e)
        {
            string exe = _txtExe.Text.Trim();
            string config = _txtConfig.Text.Trim();
            string root = _txtSnapshotRoot.Text.Trim();

            if (exe.Length > 0 && !File.Exists(exe))
            {
                Warn("找不到指定的战网程序。");
                return;
            }
            if (config.Length > 0 && !File.Exists(config))
            {
                Warn("找不到指定的配置文件。");
                return;
            }
            if (root.Length > 0)
            {
                try { Directory.CreateDirectory(root); }
                catch (Exception ex)
                {
                    Warn("无法创建快照目录：" + ex.Message);
                    return;
                }
            }

            var settings = AppSettings.Current;
            bool needRestart = settings.DisablePullout != _chkDisablePullout.Checked;
            settings.BattleNetExePath = exe.Length == 0 ? null : exe;
            settings.BattleNetConfigPath = config.Length == 0 ? null : config;
            settings.SnapshotRootPath = root.Length == 0 ? null : root;
            settings.DisablePullout = _chkDisablePullout.Checked;
            settings.UseSnapshotOnSwitch = _chkUseSnapshot.Checked;
            settings.CloseBattleNetBeforeSave = _chkCloseBeforeSave.Checked;
            AppSettings.Save();
            AppSettings.Reload();

            _lblStatus.Text = "已保存";
            Saved?.Invoke(this, needRestart);
        }

        private void Warn(string message) =>
            MessageBox.Show(this, message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
