using System;
using System.Drawing;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using System.Windows.Forms;
using BattleNetSwitcher.Core;

namespace BattleNetSwitcher.Forms
{
    [SupportedOSPlatform("windows")]
    internal sealed class AccountPanel : UserControl
    {
        private readonly ComboBox _cmbRegion = new()
        {
            AccessibleName = "区服", DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat, Width = 156, Anchor = AnchorStyles.Left, Margin = Padding.Empty
        };
        private readonly FlowLayoutPanel _listPanel = new()
        {
            Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Margin = new Padding(0, 14, 0, 0)
        };
        private readonly CheckBox _chkRestart = new()
        {
            Text = "自动重启战网", Checked = true, AutoSize = true,
            Anchor = AnchorStyles.Right, Margin = Padding.Empty
        };
        private readonly Label _lblStatus = new()
        {
            Anchor = AnchorStyles.Left | AnchorStyles.Right, Height = 24,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false, Margin = Padding.Empty
        };
        private readonly TableLayoutPanel _root = new()
        {
            Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 4, Padding = new Padding(20, 18, 20, 16)
        };
        private bool _busy;

        public AccountPanel()
        {
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _cmbRegion.SelectionChangeCommitted += (_, _) =>
            {
                RefreshAccountList();
                SaveLastRegion();
            };
            var add = Ui.Action("＋ 添加账号", 120, OnAddAccount, primary: true);
            add.MinimumSize = add.Size;
            add.Anchor = AnchorStyles.Right;
            _root.Controls.Add(_cmbRegion, 0, 0);
            _root.SetColumnSpan(_cmbRegion, 2);
            _root.Controls.Add(add, 2, 0);

            _listPanel.ClientSizeChanged += (_, _) => ResizeRows();
            _root.Controls.Add(_listPanel, 0, 1);
            _root.SetColumnSpan(_listPanel, 3);
            _root.Controls.Add(_lblStatus, 0, 2);
            _root.SetColumnSpan(_lblStatus, 3);

            var save = Ui.Action("更新当前快照", 126, OnSaveCurrentSnapshot);
            save.Margin = new Padding(0, 0, 8, 0);
            _root.Controls.Add(save, 0, 3);
            _root.Controls.Add(Ui.Action("刷新列表", 96, (_, _) => ReloadRegions()), 1, 3);
            _root.Controls.Add(_chkRestart, 2, 3);
            Controls.Add(_root);

            AccountBook.EnsureInitialized();
            ReloadRegions();
        }

        private RegionInfo? SelectedRegion => _cmbRegion.SelectedItem as RegionInfo;

        private void ReloadRegions(RegionInfo? preferred = null)
        {
            preferred ??= SelectedRegion;
            var codes = AccountBook.GetActiveRegions();
            var regions = RegionInfo.All.Where(r => codes.Contains(r.Code)).ToArray();

            _cmbRegion.BeginUpdate();
            try
            {
                _cmbRegion.Items.Clear();
                _cmbRegion.Items.AddRange(regions);
                _cmbRegion.Visible = regions.Length > 0;
                _cmbRegion.SelectedItem = preferred != null && regions.Contains(preferred)
                    ? preferred : regions.FirstOrDefault();
            }
            finally { _cmbRegion.EndUpdate(); }

            SaveLastRegion();
            RefreshAccountList();
        }

        private void SaveLastRegion()
        {
            try
            {
                string? code = SelectedRegion?.Code;
                if (string.IsNullOrEmpty(code)) return;

                using var key = Microsoft.Win32.Registry.CurrentUser
                    .CreateSubKey(@"Software\BattleNetTool");
                key?.SetValue("LastUiRegion", code);
            }
            catch { }
        }

        private string LoadLastRegion()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser
                    .OpenSubKey(@"Software\BattleNetTool");
                return key?.GetValue("LastUiRegion") as string ?? "CN";
            }
            catch
            {
                return "CN";
            }
        }

        private void RefreshAccountList()
        {
            var region = SelectedRegion;
            var emails = region == null ? [] : AccountBook.GetEmailsForRegion(region.Code);
            var current = region == null ? null : AccountSwitcher.CurrentAccount();

            _listPanel.SuspendLayout();
            try
            {
                while (_listPanel.Controls.Count > 0)
                    _listPanel.Controls[^1].Dispose();

                if (region == null || emails.Count == 0)
                {
                    _listPanel.Controls.Add(new Label
                    {
                        Text = region == null ? "暂无账号，点击“添加账号”开始。" : $"{region.DisplayName} 暂无账号。",
                        TextAlign = ContentAlignment.MiddleCenter,
                        Height = LogicalToDeviceUnits(100), ForeColor = Ui.Muted
                    });
                }
                else
                {
                    foreach (var email in emails)
                    {
                        var row = new AccountRow(email, current?.Matches(email, region.Code) == true, _listPanel.Controls.Count);
                        if (_listPanel.IsHandleCreated)
                        {
                            row.Height = LogicalToDeviceUnits(row.Height);
                            row.Margin = new Padding(0, 0, 0, LogicalToDeviceUnits(row.Margin.Bottom));
                        }
                        row.SwitchRequested += OnRowSwitchRequested;
                        row.RemoveRequested += OnRowRemoveRequested;
                        _listPanel.Controls.Add(row);
                    }
                }
                ResizeRows();
            }
            finally { _listPanel.ResumeLayout(); }

            SetStatus(region == null ? "" : $"共 {emails.Count} 个账号", Ui.Muted);
        }

        private void ResizeRows()
        {
            foreach (Control row in _listPanel.Controls)
                row.Width = Math.Max(1, _listPanel.ClientSize.Width - row.Margin.Horizontal);
        }

        private void OnAddAccount(object? sender, EventArgs e)
        {
            if (_busy) return;

            string preset = SelectedRegion?.Code ?? LoadLastRegion();

            var dlg = new AddAccountDialog(preset);
            dlg.FormClosed += (_, _) =>
            {
                if (!dlg.Confirmed) return;

                if (AccountBook.Add(dlg.Email, dlg.SelectedRegion))
                {
                    ReloadRegions(RegionInfo.TryFromCode(dlg.SelectedRegion));
                }
                else
                {
                    MessageBox.Show(this,
                        $"{dlg.Email} 已经在 {dlg.SelectedRegion} 区服中。",
                        "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            dlg.Show(this);
        }

        private async void OnSaveCurrentSnapshot(object? sender, EventArgs e)
        {
            if (_busy) return;

            // 快照跟随战网配置中的当前账号，可能与界面选中的区服不同。
            var current = AccountSwitcher.CurrentAccount();
            if (current == null)
            {
                MessageBox.Show(this, "请先在战网登录并勾选“记住密码”。", "无法更新快照",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var email = current.Email;
            var regionCode = current.Region;
            var regionDisplay = RegionInfo.TryFromCode(regionCode)?.DisplayName ?? regionCode;
            bool exists = false;
            try { exists = SnapshotManager.Exists(email, regionCode); } catch { }
            string verb = exists ? "更新" : "保存";

            var close = AppSettings.Current.CloseBattleNetBeforeSave ? "保存前会关闭战网。" : "";
            var confirm = MessageBox.Show(this,
                $"{verb} {email} 在{regionDisplay}的快照？\r\n请确认已完成登录和验证。{close}",
                $"{verb}当前快照",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            SetBusy(true);
            try
            {
                SetStatus($"正在{verb} {email} 的快照…", Ui.Blue);
                await Task.Run(() => AccountSwitcher.SaveSnapshot(email, regionCode));
                if (IsDisposed) return;
                RefreshAccountList();
                SetStatus($"已{verb} {email} 的快照。", Ui.Green);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) SetStatus($"{verb}失败：" + ex.Message, Ui.Error);
            }
            finally
            {
                if (!IsDisposed) SetBusy(false);
            }
        }

        private async void OnRowSwitchRequested(object? sender, string email)
        {
            if (_busy || string.IsNullOrEmpty(email)) return;

            var region = SelectedRegion;
            if (region == null) return;

            bool restart = _chkRestart.Checked;
            SetBusy(true);
            SetStatus($"正在切换到 {email}…", Ui.Blue);
            try
            {
                var warnings = await Task.Run(() => AccountSwitcher.SwitchAccount(email, region, restart));
                if (IsDisposed) return;
                bool switched = await WaitForAccountAsync(email, region.Code);
                if (IsDisposed) return;

                ReloadRegions();
                if (warnings.Count > 0)
                {
                    string result = switched ? "已切换" : "尚未确认切换结果";
                    SetStatus($"{result}。{string.Join("，", warnings.Select(w => w.Message))}。", Ui.Warning);
                }
                else if (!switched)
                    SetStatus("尚未确认切换结果，请刷新列表。", Ui.Warning);
                else
                    SetStatus($"已切换到 {email}" + (restart ? "" : "，请手动启动战网。"), Ui.Green);
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                RefreshAccountList();
                SetStatus("切换失败：" + ex.Message, Ui.Error);
            }
            finally
            {
                if (!IsDisposed) SetBusy(false);
            }
        }

        private void SetStatus(string text, Color color)
        {
            _lblStatus.ForeColor = color;
            _lblStatus.Text = text.ReplaceLineEndings(" ");
        }

        private static async Task<bool> WaitForAccountAsync(string email, string region)
        {
            for (int i = 0; i < 5; i++)
            {
                if (AccountSwitcher.CurrentAccount()?.Matches(email, region) == true) return true;
                await Task.Delay(400);
            }
            return AccountSwitcher.CurrentAccount()?.Matches(email, region) == true;
        }

        private void OnRowRemoveRequested(object? sender, string email)
        {
            if (_busy) return;

            var region = SelectedRegion;
            if (region == null) return;

            try
            {
                if (AccountBook.Remove(email, region.Code))
                {
                    // GUI 移除操作同时清理该邮箱所有区服的快照。
                    try { SnapshotManager.RemoveAll(email); } catch { }

                    ReloadRegions();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "移除失败",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            foreach (Control control in _root.Controls)
                if (control != _lblStatus) control.Enabled = !busy;
            UseWaitCursor = busy;
        }
    }
}
