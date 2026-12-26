using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace BattleNetSwitcher.Forms
{
    internal sealed class ProcessPickerDialog : Form
    {
        private sealed record ProcessInfo(string Name, int Pid, string Path);

        private readonly List<ProcessInfo> _processes = [];
        private readonly TextBox _search = new() { AccessibleName = "搜索进程", PlaceholderText = "搜索进程名或路径" };
        private readonly ListView _list = new()
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
            MultiSelect = false, HideSelection = false, BorderStyle = BorderStyle.None,
            Margin = new Padding(0, 12, 0, 12), AccessibleName = "运行中的进程"
        };
        private readonly Label _count = new()
        {
            AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Ui.Muted, Margin = Padding.Empty
        };

        public string? SelectedPath { get; private set; }

        public ProcessPickerDialog()
        {
            SuspendLayout();
            Text = "选择运行中的进程";
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(800, 520);
            MinimumSize = new Size(560, 360);
            MinimizeBox = ShowIcon = false;
            BackColor = Ui.Canvas;
            ForeColor = Ui.Ink;

            var content = Ui.Page();
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(content);
            _search.TextChanged += (_, _) => ApplyFilter();
            content.Controls.Add(Ui.FieldRow(_search, Ui.Action("刷新", 84, (_, _) => LoadProcesses())));

            _list.Columns.Add("进程名", 190);
            _list.Columns.Add("PID", 76, HorizontalAlignment.Right);
            _list.Columns.Add("可执行文件路径");
            _list.ClientSizeChanged += (_, _) =>
                _list.Columns[2].Width = Math.Max(180, _list.ClientSize.Width - _list.Columns[0].Width - _list.Columns[1].Width);
            _list.DoubleClick += (_, _) => SelectProcess();
            content.Controls.Add(_list);

            var cancel = Ui.Action("取消", 88, (_, _) => DialogResult = DialogResult.Cancel);
            var ok = Ui.Action("选择", 88, (_, _) => SelectProcess(), primary: true);
            content.Controls.Add(Ui.FieldRow(_count, cancel, ok));
            CancelButton = cancel;
            AcceptButton = ok;
            ResumeLayout(performLayout: true);
            LoadProcesses();
        }

        private void LoadProcesses()
        {
            UseWaitCursor = true;
            try
            {
                _processes.Clear();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var process in Process.GetProcesses())
                {
                    using (process)
                    {
                        try
                        {
                            var path = process.MainModule?.FileName;
                            if (path == null || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                            if (seen.Add(path)) _processes.Add(new ProcessInfo(process.ProcessName, process.Id, path));
                        }
                        catch { /* 进程可能已退出，或无权访问。 */ }
                    }
                }
                _processes.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
                ApplyFilter();
            }
            finally { UseWaitCursor = false; }
        }

        private void ApplyFilter()
        {
            string query = _search.Text.Trim();
            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                foreach (var process in _processes)
                {
                    if (!process.Name.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                        !process.Path.Contains(query, StringComparison.OrdinalIgnoreCase)) continue;

                    var item = new ListViewItem(process.Name) { Tag = process.Path };
                    item.SubItems.Add(process.Pid.ToString());
                    item.SubItems.Add(process.Path);
                    _list.Items.Add(item);
                }
                if (_list.Items.Count > 0) _list.Items[0].Selected = true;
                _count.Text = query.Length == 0
                    ? $"共 {_processes.Count} 个进程"
                    : $"{_list.Items.Count} / {_processes.Count} 个匹配";
            }
            finally { _list.EndUpdate(); }
        }

        private void SelectProcess()
        {
            if (_list.SelectedItems.Count == 0)
            {
                MessageBox.Show(this, "请先选择一个进程。", "选择进程", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SelectedPath = (string)_list.SelectedItems[0].Tag!;
            DialogResult = DialogResult.OK;
        }
    }
}
