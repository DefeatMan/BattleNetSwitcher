using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.Versioning;
using System.Windows.Forms;
using BattleNetSwitcher.Core;
using BattleNetSwitcher.Forms;

namespace BattleNetSwitcher
{
    [SupportedOSPlatform("windows")]
    internal static class Program
    {
        public static bool AutoDisabledPulloutDueToUacRefusal { get; private set; }

        [STAThread]
        private static void Main()
        {
            if (!AppSettings.Current.DisablePullout && !AccountSwitcher.IsProcessElevated())
            {
                if (TryRelaunchAsAdmin()) return;

                // 用户取消提权时仍可切换账号，下次启动不再请求权限。
                AutoDisabledPulloutDueToUacRefusal = true;

                try
                {
                    AppSettings.Current.DisablePullout = true;
                    AppSettings.Save();
                    AppSettings.Reload();
                }
                catch
                {
                    // 配置写入失败也不阻塞启动
                }
            }

            ApplicationConfiguration.Initialize();
            using var font = new Font(SystemFonts.MessageBoxFont!.FontFamily, 10F);
            Application.SetDefaultFont(font);
            Application.Run(new MainForm());
        }

        private static bool TryRelaunchAsAdmin()
        {
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return false;

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = AppContext.BaseDirectory,
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process.Start(psi);
                return true;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return false;
            }
        }
    }
}
