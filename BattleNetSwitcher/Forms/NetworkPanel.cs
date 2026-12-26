using System;
using System.Drawing;
using System.IO;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using System.Windows.Forms;
using BattleNetSwitcher.Core;
using Microsoft.Win32;

namespace BattleNetSwitcher.Forms
{
    [SupportedOSPlatform("windows")]
    internal sealed class NetworkPanel : UserControl
    {
        private readonly TextBox _txtAppPath = new()
        {
            ReadOnly = true, BackColor = Color.White, AccessibleName = "目标应用",
            PlaceholderText = "选择可执行文件或运行中的进程"
        };
        private readonly Button _btnBrowse;
        private readonly Button _btnPick;
        private readonly CheckBox _chkMute = new()
        {
            Text = "同时静音", Checked = true, AutoSize = true, Margin = new Padding(20, 3, 0, 0)
        };
        private readonly NumericUpDown _numSeconds = new()
        {
            AccessibleName = "断网时长（秒）", Width = 96, Minimum = 1, Maximum = 3600, Value = 3, Margin = Padding.Empty
        };
        private readonly Button _btnPull;
        private readonly Label _lblCountdown = new()
        {
            AutoSize = true, ForeColor = Ui.Blue, Margin = new Padding(0, 14, 0, 0)
        };

        private string? _appPath;
        private string? _procName;
        private string? _ruleName;
        private bool _busy;

        private const string RegKey = @"Software\BattleNetTool";

        public NetworkPanel()
        {
            var content = Ui.Page();
            Controls.Add(content);

            _btnBrowse = Ui.Action("浏览…", 76, OnBrowse);
            _btnPick = Ui.Action("选择进程", 100, OnPickFromProcess);
            content.Controls.Add(Ui.Caption("目标应用"));
            content.Controls.Add(Ui.FieldRow(_txtAppPath, _btnBrowse, _btnPick));

            var duration = Ui.Caption("断网时长");
            duration.Margin = new Padding(0, 22, 0, 10);
            content.Controls.Add(duration);
            var options = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            var unit = Ui.Caption("秒");
            unit.Margin = new Padding(8, 3, 0, 0);
            options.Controls.AddRange([_numSeconds, unit, _chkMute]);
            _numSeconds.ValueChanged += (_, _) => SaveSettings();
            content.Controls.Add(options);

            var hint = Ui.Caption("仅影响选中的应用，到时自动恢复。需要管理员权限。");
            hint.ForeColor = Ui.Muted;
            hint.Margin = new Padding(0, 16, 0, 20);
            content.Controls.Add(hint);
            _btnPull = Ui.Action("一键拔线", 116, OnPullCable, primary: true);
            content.Controls.Add(_btnPull);
            content.Controls.Add(_lblCountdown);

            LoadSettings();
            UpdateButtonStates();
        }

        private void UpdateButtonStates()
        {
            bool hasApp = !string.IsNullOrEmpty(_appPath) && !string.IsNullOrEmpty(_ruleName);

            _btnBrowse.Enabled = !_busy;
            _btnPick.Enabled = !_busy;
            _btnPull.Enabled = hasApp && !_busy;
            _numSeconds.Enabled = !_busy;
            _chkMute.Enabled = !_busy;
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            UpdateButtonStates();
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        }

        private void OnBrowse(object? sender, EventArgs e)
        {
            if (_busy) return;

            using var dlg = new OpenFileDialog
            {
                Filter = "可执行文件 (*.exe)|*.exe",
                Title = "选择要绑定的应用"
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            SetTargetApp(dlg.FileName);
        }

        private void OnPickFromProcess(object? sender, EventArgs e)
        {
            if (_busy) return;

            Cursor = Cursors.WaitCursor;
            try
            {
                using var dlg = new ProcessPickerDialog();
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (string.IsNullOrEmpty(dlg.SelectedPath)) return;
                SetTargetApp(dlg.SelectedPath);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void SetTargetApp(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

            if (!string.IsNullOrEmpty(_ruleName))
            {
                try { FirewallManager.DeleteRule(_ruleName); } catch { }
                if (!string.IsNullOrEmpty(_procName))
                    AudioSessionController.MuteByNameAsync(_procName, false);
            }

            _appPath = path;
            _procName = Path.GetFileNameWithoutExtension(path);
            _ruleName = "BattleNetTool_" + _procName + "_" +
                        Guid.NewGuid().ToString("N")[..8];

            _txtAppPath.Text = _appPath;
            _lblCountdown.Text = "";

            SaveSettings();
            UpdateButtonStates();
        }

        private bool EnsureAppSelected()
        {
            if (!string.IsNullOrEmpty(_appPath)) return true;

            MessageBox.Show(this, "请先选择目标应用。", "提示",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        private async void OnPullCable(object? sender, EventArgs e)
        {
            if (_busy || !EnsureAppSelected()) return;

            SetBusy(true);

            string ruleName = _ruleName!;
            string procName = _procName!;
            bool mute = _chkMute.Checked;
            int seconds = (int)_numSeconds.Value;

            bool ruleCreated = false;

            try
            {
                await Task.Run(() => FirewallManager.CreateBlockRule(ruleName, _appPath!));
                ruleCreated = true;

                if (mute) AudioSessionController.MuteByNameAsync(procName, true);

                for (int i = seconds; i > 0; i--)
                {
                    _lblCountdown.Text = $"已断网，{i} 秒后自动恢复…";
                    await Task.Delay(1000);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "拔线失败",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (ruleCreated)
                {
                    try
                    {
                        await Task.Run(() => FirewallManager.SetRuleEnabled(ruleName, false));
                        await Task.Run(() => FirewallManager.DeleteRule(ruleName));
                    }
                    catch (Exception ex)
                    {
                        _lblCountdown.Text = "恢复失败：" + ex.Message;
                    }
                }

                if (mute) AudioSessionController.MuteByNameAsync(procName, false);

                if (_lblCountdown.Text.StartsWith("已断网", StringComparison.Ordinal))
                    _lblCountdown.Text = "已恢复。";

                SetBusy(false);
            }
        }

        public void CleanupRules()
        {
            if (string.IsNullOrEmpty(_ruleName)) return;

            try
            {
                if (!string.IsNullOrEmpty(_procName))
                    AudioSessionController.MuteByNameAsync(_procName, false);
                FirewallManager.DeleteRule(_ruleName);
            }
            catch { }
        }

        private void LoadSettings()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RegKey);
                if (key == null) return;

                _appPath = key.GetValue("AppPath") as string;
                _procName = key.GetValue("ProcName") as string;
                _ruleName = key.GetValue("RuleName") as string;

                if (int.TryParse(key.GetValue("PullSeconds")?.ToString(), out int sec) &&
                    sec >= (int)_numSeconds.Minimum && sec <= (int)_numSeconds.Maximum)
                {
                    _numSeconds.Value = sec;
                }

                if (!string.IsNullOrEmpty(_appPath))
                {
                    if (string.IsNullOrEmpty(_procName))
                        _procName = Path.GetFileNameWithoutExtension(_appPath);

                    if (string.IsNullOrEmpty(_ruleName))
                        _ruleName = "BattleNetTool_" + _procName + "_" +
                                    Guid.NewGuid().ToString("N")[..8];

                    _txtAppPath.Text = _appPath;
                }
            }
            catch { }
        }

        private void SaveSettings()
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RegKey);
                if (key == null) return;

                key.SetValue("AppPath", _appPath ?? "");
                key.SetValue("ProcName", _procName ?? "");
                key.SetValue("RuleName", _ruleName ?? "");
                key.SetValue("PullSeconds", (int)_numSeconds.Value);
            }
            catch { }
        }
    }
}
