using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using BattleNetSwitcher.Core.Snapshots;
using Microsoft.Win32;

namespace BattleNetSwitcher.Core
{
    internal sealed record SwitchWarning(string Message, string Detail)
    {
        public override string ToString() => $"{Message}：{Detail}";
    }

    [SupportedOSPlatform("windows")]
    internal static class AccountSwitcher
    {
        public static string ConfigPath
        {
            get
            {
                var path = AppSettings.Current.BattleNetConfigPath;
                return string.IsNullOrWhiteSpace(path)
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                   "Battle.net", "Battle.net.config")
                    : path;
            }
        }

        private static JsonNode ReadClient()
        {
            var path = ConfigPath;
            if (!File.Exists(path))
                throw new FileNotFoundException("未找到 Battle.net.config。请先登录战网，或在设置中指定配置文件。", path);

            var config = JsonNode.Parse(File.ReadAllText(path))
                         ?? throw new InvalidDataException("配置文件解析失败。");
            return config["Client"] ?? throw new InvalidDataException("战网配置缺少 Client 节点。");
        }

        private static List<string> SavedEmails(JsonNode client) =>
            client["SavedAccountNames"]?.GetValue<string>()
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .ToList() ?? [];

        public static List<string> LoadAccounts() => SavedEmails(ReadClient());

        // 列表展示允许战网尚未配置。添加或切换时用 LoadAccounts 报告具体错误。
        public static (List<string> emails, string region) ReadConfigAccountsAndRegion()
        {
            try
            {
                var client = ReadClient();
                var region = client["LoginSettings"]?["SelectedRegion"]?.GetValue<string>();
                return (SavedEmails(client), string.IsNullOrWhiteSpace(region) ? "CN" : region.ToUpperInvariant());
            }
            catch { return ([], "CN"); }
        }

        public static AccountEntry? CurrentAccount()
        {
            var (emails, region) = ReadConfigAccountsAndRegion();
            return emails.Count == 0 ? null : new AccountEntry { Email = emails[0], Region = region };
        }

        public static SnapshotInfo SaveSnapshot(
            string email,
            string region,
            Action<string>? log = null,
            bool closeBattleNet = true)
        {
            void L(string m) => log?.Invoke(m);

            if (string.IsNullOrWhiteSpace(email))
                throw new ArgumentException("邮箱不能为空。", nameof(email));

            if (closeBattleNet && AppSettings.Current.CloseBattleNetBeforeSave)
            {
                CloseBattleNet(L);
            }

            string configPath = ConfigPath;
            if (!File.Exists(configPath))
                throw new FileNotFoundException(
                    "未找到 Battle.net.config 文件，无法保存快照。" +
                    "请确认战网已安装并登录过该账号。", configPath);

            var info = SnapshotManager.Save(email, region, log);
            L($"快照保存完成：{info.Email} [{info.Region}]，" +
              $"{info.FileCount} 个文件，{info.UniqueIdCount} 个 UnifiedAuth 条目。");
            return info;
        }

        /// <summary>
        /// 恢复指定 (email, region) 的快照（不启动战网）。失败不抛异常，只返回 false。
        /// </summary>
        public static bool TryRestoreSnapshot(
            string email, string region, Action<string>? log = null, Action<SwitchWarning>? onFailure = null)
        {
            void L(string m) => log?.Invoke(m);

            if (string.IsNullOrWhiteSpace(email)) return false;

            try
            {
                if (!SnapshotManager.Exists(email, region))
                {
                    L($"{email} [{region}] 暂无快照。");
                    return false;
                }

                SnapshotManager.Restore(email, region, log);
                L($"已恢复 {email} [{region}] 的本地快照。");
                return true;
            }
            catch (Exception ex)
            {
                var warning = new SwitchWarning("恢复快照失败", ex.Message);
                if (onFailure != null) onFailure(warning);
                else log?.Invoke(warning.ToString());
                return false;
            }
        }

        public static IReadOnlyList<SwitchWarning> SwitchAccount(string targetEmail, RegionInfo region, bool restart = true)
        {
            var warnings = new List<SwitchWarning>();

            if (string.IsNullOrWhiteSpace(targetEmail))
                throw new ArgumentException("目标邮箱不能为空。", nameof(targetEmail));

            string configPath = ConfigPath;
            if (!File.Exists(configPath))
                throw new FileNotFoundException(
                    "未找到 Battle.net.config 文件。" +
                    "若使用便携版，请在“设置”里指定配置文件路径。", configPath);

            var accounts = LoadAccounts();
            if (accounts.Count == 0)
                throw new InvalidOperationException(
                    "配置中没有保存任何账号。请在战网登录并勾选“记住密码”。");

            if (!accounts.Contains(targetEmail, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    $"战网未保存 {targetEmail}。请登录并勾选“记住密码”。");

            CloseBattleNet(_ => { });

            // 退出时客户端可能更新配置，必须在关闭后重新读取。
            var current = CurrentAccount();
            bool sameTarget = current?.Matches(targetEmail, region.Code) == true;
            // 目标快照可能同时覆盖配置和 .backup，先保留原始字节，恢复后再写备份。
            byte[] originalConfig = File.ReadAllBytes(configPath);
            bool snapshotRestored = false;
            if (AppSettings.Current.UseSnapshotOnSwitch && !sameTarget)
            {
                if (current != null)
                {
                    try
                    {
                        SaveSnapshot(current.Email, current.Region, closeBattleNet: false);
                    }
                    catch (Exception ex)
                    {
                        warnings.Add(new("原账号快照未更新", ex.Message));
                    }
                }
                snapshotRestored = TryRestoreSnapshot(targetEmail, region.Code, onFailure: warnings.Add);
            }

            // 快照恢复会覆盖 Battle.net.config，需要重新读一次
            if (snapshotRestored)
            {
                try
                {
                    var again = LoadAccounts();
                    if (again.Count > 0) accounts = again;
                }
                catch { }

                if (!accounts.Contains(targetEmail, StringComparer.OrdinalIgnoreCase))
                    accounts.Insert(0, targetEmail);
            }

            try
            {
                File.WriteAllBytes(configPath + ".backup", originalConfig);
            }
            catch (Exception ex)
            {
                warnings.Add(new("配置备份失败", ex.Message));
            }

            var config = JsonNode.Parse(File.ReadAllText(configPath))
                         ?? throw new InvalidDataException("无法解析配置文件。");

            var clientNode = config["Client"]
                             ?? throw new InvalidDataException("配置文件结构异常：缺少 Client 节点。");

            if (!accounts[0].Equals(targetEmail, StringComparison.OrdinalIgnoreCase))
            {
                accounts.RemoveAll(a => a.Equals(targetEmail, StringComparison.OrdinalIgnoreCase));
                accounts.Insert(0, targetEmail);
                clientNode["SavedAccountNames"] = string.Join(",", accounts);
            }

            TrySetConfigRegion(clientNode, region, warnings.Add);

            File.WriteAllText(configPath, config.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

            try
            {
                AccountBook.Add(targetEmail, region.Code);
            }
            catch (Exception ex)
            {
                warnings.Add(new("账号记录未保存", ex.Message));
            }

            if (restart)
            {
                try { LaunchForRegion(region, warnings.Add); }
                catch (Exception ex) { warnings.Add(new("请手动启动战网", ex.Message)); }
            }
            return warnings;
        }

        public static void LaunchForRegion(RegionInfo region, Action<SwitchWarning>? warn = null)
        {
            var exe = GetBattleNetPath();
            if (exe == null || !File.Exists(exe))
                throw new FileNotFoundException("未找到战网程序，请在设置中指定路径。", exe ?? "Battle.net.exe");

            string args = $"--setregion={region.Code} --setlanguage={region.DefaultLocale}";
            StartAsNormalUser(exe, args, Path.GetDirectoryName(exe) ?? "", warn);
        }

        private static void TrySetConfigRegion(JsonNode clientNode, RegionInfo region, Action<SwitchWarning> warn)
        {
            try
            {
                var loginSettings = clientNode["LoginSettings"] as JsonObject;
                if (loginSettings == null)
                {
                    loginSettings = new JsonObject();
                    clientNode["LoginSettings"] = loginSettings;
                }

                loginSettings["AllowedRegions"] = string.Join(";", RegionInfo.All.Select(r => r.Code));
                loginSettings["AllowedLocales"] =
                    "zhCN;deDE;enGB;enUS;esMX;esES;frFR;itIT;plPL;ptBR;ruRU;koKR;zhTW";
                loginSettings["SelectedRegion"] = region.Code;
            }
            catch (Exception ex)
            {
                warn(new("区服未更新", ex.Message));
            }
        }

        /// <summary>
        /// 关闭战网客户端：优先让它正常退出，只有超时才强杀。
        /// </summary>
        internal static void CloseBattleNet(Action<string> log)
        {
            Process[] procs;
            try
            {
                procs = Process.GetProcessesByName("Battle.net");
            }
            catch (Exception ex)
            {
                log($"枚举战网进程失败: {ex.Message}");
                return;
            }

            if (procs.Length == 0)
            {
                log("战网未在运行。");
                return;
            }

            Process? main = null;
            foreach (var p in procs)
            {
                try
                {
                    if (!p.HasExited && p.MainWindowHandle != IntPtr.Zero)
                    {
                        main = p;
                        break;
                    }
                }
                catch { }
            }

            bool gracefulSent = false;
            if (main != null)
            {
                try
                {
                    gracefulSent = main.CloseMainWindow();
                }
                catch (Exception ex)
                {
                    log($"发送退出请求失败: {ex.Message}");
                }
            }

            if (gracefulSent)
            {
                log("已请求战网正常退出，等待它自行收尾…");

                const int waitMs = 8000;
                const int stepMs = 250;
                for (int waited = 0; waited < waitMs; waited += stepMs)
                {
                    try
                    {
                        if (main!.HasExited) break;
                    }
                    catch { break; }
                    Thread.Sleep(stepMs);
                }

                try
                {
                    if (main!.HasExited) log("战网已正常退出。");
                    else log($"战网在 {waitMs / 1000} 秒内没有退出，将强制结束。");
                }
                catch { }
            }
            else
            {
                log("未找到战网主窗口，无法请求正常退出。");
            }

            foreach (var p in procs)
            {
                try
                {
                    if (p.HasExited) continue;

                    if (p.MainWindowHandle != IntPtr.Zero)
                    {
                        if (p.CloseMainWindow() && p.WaitForExit(3000)) continue;
                        if (p.HasExited) continue;
                    }

                    p.Kill();
                    p.WaitForExit(3000);
                }
                catch { }
            }

            bool anyAlive;
            try
            {
                anyAlive = Process.GetProcessesByName("Battle.net")
                                  .Any(p => { try { return !p.HasExited; } catch { return false; } });
            }
            catch { anyAlive = false; }

            if (!anyAlive) log("战网相关进程已全部结束。");

            Thread.Sleep(500);
        }

        public static string? GetBattleNetPath()
        {
            var custom = AppSettings.Current.BattleNetExePath;
            if (!string.IsNullOrWhiteSpace(custom) && File.Exists(custom))
                return custom;

            const string uninstallKey =
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Battle.net";
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(uninstallKey);
                if (key != null)
                {
                    if (key.GetValue("InstallLocation") is string installLocation &&
                        !string.IsNullOrEmpty(installLocation))
                    {
                        string exePath = Path.Combine(installLocation, "Battle.net.exe");
                        if (File.Exists(exePath)) return exePath;

                        string launcher = Path.Combine(installLocation, "Battle.net Launcher.exe");
                        if (File.Exists(launcher)) return launcher;
                    }

                    if (key.GetValue("DisplayIcon") is string displayIcon &&
                        !string.IsNullOrEmpty(displayIcon))
                    {
                        string cleaned = displayIcon.Trim('"');
                        int comma = cleaned.IndexOf(',');
                        if (comma > 0) cleaned = cleaned.Substring(0, comma);
                        if (File.Exists(cleaned)) return cleaned;
                    }
                }
            }
            catch { }

            const string clientKey = @"Software\Blizzard Entertainment\Battle.net";
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(clientKey);
                if (key?.GetValue("ClientPath") is string clientPath &&
                    !string.IsNullOrEmpty(clientPath) &&
                    File.Exists(clientPath))
                {
                    return clientPath;
                }
            }
            catch { }

            return null;
        }

        #region 普通权限启动

        private const uint PROCESS_QUERY_INFORMATION = 0x0400;
        private const uint TOKEN_ASSIGN_PRIMARY       = 0x0001;
        private const uint TOKEN_DUPLICATE            = 0x0002;
        private const uint TOKEN_QUERY                = 0x0008;
        private const uint MAXIMUM_ALLOWED            = 0x02000000;
        private const int  SecurityImpersonation      = 2;
        private const int  TokenPrimary               = 1;
        private const uint LOGON_WITH_PROFILE         = 0x00000001;
        private const uint CREATE_UNICODE_ENVIRONMENT = 0x00000400;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb;
            public string? lpReserved;
            public string? lpDesktop;
            public string? lpTitle;
            public int dwX;
            public int dwY;
            public int dwXSize;
            public int dwYSize;
            public int dwXCountChars;
            public int dwYCountChars;
            public int dwFillAttribute;
            public int dwFlags;
            public short wShowWindow;
            public short cbReserved2;
            public IntPtr lpReserved2;
            public IntPtr hStdInput;
            public IntPtr hStdOutput;
            public IntPtr hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess;
            public IntPtr hThread;
            public int dwProcessId;
            public int dwThreadId;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool DuplicateTokenEx(
            IntPtr hExistingToken,
            uint dwDesiredAccess,
            IntPtr lpTokenAttributes,
            int ImpersonationLevel,
            int TokenType,
            out IntPtr phNewToken);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcessWithTokenW(
            IntPtr hToken,
            uint dwLogonFlags,
            string? lpApplicationName,
            StringBuilder lpCommandLine,
            uint dwCreationFlags,
            IntPtr lpEnvironment,
            string? lpCurrentDirectory,
            ref STARTUPINFO lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr hObject);

        /// <summary>当前进程是否处于管理员提权状态（UAC elevated）。</summary>
        public static bool IsProcessElevated()
        {
            try
            {
                using var id = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        // 优先用当前桌面用户启动战网，失败时直接启动会继承本进程权限。
        private static void StartAsNormalUser(
            string exePath, string arguments, string workingDir, Action<SwitchWarning>? warn)
        {
            if (string.IsNullOrWhiteSpace(exePath))
                throw new ArgumentException("可执行文件路径不能为空。", nameof(exePath));

            // 未提权：本来就是普通权限，直接起。
            if (!IsProcessElevated())
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = arguments,
                    UseShellExecute = true,
                    WorkingDirectory = workingDir
                });
                return;
            }

            try
            {
                // 1) 找当前会话的 explorer.exe（始终以登录用户普通 token 运行）
                int sessionId = Process.GetCurrentProcess().SessionId;
                int explorerPid = -1;
                foreach (var p in Process.GetProcessesByName("explorer"))
                {
                    try
                    {
                        if (p.SessionId == sessionId)
                        {
                            explorerPid = p.Id;
                            break;
                        }
                    }
                    catch { }
                }

                if (explorerPid < 0)
                    throw new InvalidOperationException(
                        "未找到当前会话的 explorer.exe，无法降权启动。");

                // 2) 打开 explorer 进程句柄 → 令牌句柄
                IntPtr hProcess = OpenProcess(PROCESS_QUERY_INFORMATION, false, explorerPid);
                if (hProcess == IntPtr.Zero)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "OpenProcess 失败");

                IntPtr hToken = IntPtr.Zero;
                IntPtr hDupToken = IntPtr.Zero;
                PROCESS_INFORMATION pi = default;

                try
                {
                    if (!OpenProcessToken(hProcess,
                            TOKEN_DUPLICATE | TOKEN_QUERY | TOKEN_ASSIGN_PRIMARY, out hToken))
                        throw new Win32Exception(Marshal.GetLastWin32Error(), "OpenProcessToken 失败");

                    // 3) 复制为 Primary Token
                    if (!DuplicateTokenEx(hToken, MAXIMUM_ALLOWED, IntPtr.Zero,
                            SecurityImpersonation, TokenPrimary, out hDupToken))
                        throw new Win32Exception(Marshal.GetLastWin32Error(), "DuplicateTokenEx 失败");

                    var si = new STARTUPINFO
                    {
                        cb = Marshal.SizeOf(typeof(STARTUPINFO)),
                        lpDesktop = "winsta0\\default"   // 保证窗口显示在用户桌面
                    };

                    // lpApplicationName 与 lpCommandLine 同时提供，
                    // 命令行包含程序名 + 参数。
                    var cmd = new StringBuilder();
                    cmd.Append('"').Append(exePath).Append('"');
                    if (!string.IsNullOrWhiteSpace(arguments))
                        cmd.Append(' ').Append(arguments);

                    // 4) 用复制出来的 token 创建进程
                    if (!CreateProcessWithTokenW(
                            hDupToken,
                            LOGON_WITH_PROFILE,
                            exePath,
                            cmd,
                            CREATE_UNICODE_ENVIRONMENT,
                            IntPtr.Zero,
                            workingDir,
                            ref si,
                            out pi))
                    {
                        throw new Win32Exception(
                            Marshal.GetLastWin32Error(), "CreateProcessWithTokenW 失败");
                    }
                }
                finally
                {
                    if (pi.hProcess != IntPtr.Zero) CloseHandle(pi.hProcess);
                    if (pi.hThread != IntPtr.Zero) CloseHandle(pi.hThread);
                    if (hDupToken != IntPtr.Zero) CloseHandle(hDupToken);
                    if (hToken != IntPtr.Zero) CloseHandle(hToken);
                    if (hProcess != IntPtr.Zero) CloseHandle(hProcess);
                }
            }
            catch (Exception ex)
            {
                warn?.Invoke(new("战网将以管理员权限启动", ex.Message));

                Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = arguments,
                    UseShellExecute = true,
                    WorkingDirectory = workingDir
                });
            }
        }

        #endregion
    }
}
