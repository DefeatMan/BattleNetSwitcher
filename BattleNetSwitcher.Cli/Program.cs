using System;
using System.Linq;
using System.Runtime.Versioning;
using BattleNetSwitcher.Core;

namespace BattleNetSwitcher.Cli
{
    [SupportedOSPlatform("windows")]
    internal static class Program
    {
        private static readonly string RegionCodes = string.Join(", ", RegionInfo.All.Select(r => r.Code));

        private static int Main(string[] args)
        {
            if (args.Length == 0) return Help();

            AccountBook.EnsureInitialized();
            var command = args[0].ToLowerInvariant();
            var (email, region) = ParseArguments(args, command is "snapshot" or "snap" ? 2 : 1);

            return command switch
            {
                "list" or "-l" or "--list" => Run("读取", () => ListAccounts(region)),
                "regions" => Run("读取", ListRegions),
                "switch" or "-s" or "--switch" => Run("切换", () => Switch(email, region)),
                "add" => Run("添加", () => AddAccount(email, region)),
                "remove" or "rm" => Run("移除", () => RemoveAccount(email, region)),
                "snapshot" or "snap" => Snapshot(args.ElementAtOrDefault(1), email, region),
                "version" or "-v" or "--version" => Version(),
                "help" or "-h" or "--help" or "/?" => Help(),
                _ when !command.StartsWith('-') => Run("切换", () => Switch(args[0], region)),
                _ => Help($"未知命令：{args[0]}")
            };
        }

        private static (string? Email, string? Region) ParseArguments(string[] args, int start)
        {
            string? email = null, region = null;
            for (int i = start; i < args.Length; i++)
            {
                var arg = args[i];
                int equals = arg.IndexOf('=');
                var name = equals < 0 ? arg : arg[..equals];
                if (IsRegionOption(name))
                {
                    if (equals >= 0) region ??= arg[(equals + 1)..];
                    else if (i + 1 < args.Length) region ??= args[i + 1];
                }
                else if (!arg.StartsWith('-') && !IsRegionOption(args[i - 1]))
                {
                    email ??= arg;
                }
            }
            return (email, region);
        }

        private static bool IsRegionOption(string name) =>
            name.Equals("--region", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("-r", StringComparison.OrdinalIgnoreCase);

        private static int Run(string operation, Func<int> action)
        {
            try { return action(); }
            catch (Exception ex) { return Error($"{operation}失败：{ex.Message}"); }
        }

        private static int Error(string message)
        {
            Console.Error.WriteLine(message);
            return 1;
        }

        private static int ListAccounts(string? filter)
        {
            var current = AccountSwitcher.CurrentAccount();
            var regions = AccountBook.GetActiveRegions();
            if (!string.IsNullOrEmpty(filter))
                regions.RemoveAll(code => !code.Equals(filter, StringComparison.OrdinalIgnoreCase));

            if (regions.Count == 0)
                Console.WriteLine(string.IsNullOrEmpty(filter)
                    ? "没有已保存的账号。" : $"区服 {filter} 下没有账号。");

            foreach (var code in regions)
            {
                Console.WriteLine($"[{RegionInfo.TryFromCode(code)?.DisplayName ?? code}]");
                foreach (var email in AccountBook.GetEmailsForRegion(code))
                {
                    var mark = current?.Matches(email, code) == true ? "  <-- 当前" : "";
                    var snap = "";
                    try { if (SnapshotManager.Exists(email, code)) snap = "  [快照]"; }
                    catch { /* 快照不可读时仍显示账号。 */ }

                    Console.WriteLine($"  {email}{mark}{snap}");
                }
                Console.WriteLine();
            }
            return 0;
        }

        private static int ListRegions()
        {
            var regions = AccountBook.GetActiveRegions();
            Console.WriteLine(regions.Count == 0 ? "没有任何有账号的区服。" : "有账号的区服：");
            foreach (var code in regions)
            {
                var info = RegionInfo.TryFromCode(code);
                int count = AccountBook.GetEmailsForRegion(code).Count;
                Console.WriteLine($"  {code}  {info?.DisplayName}  ({count} 个账号)");
            }
            return 0;
        }

        private static RegionInfo? ValidateRegion(string code)
        {
            var region = RegionInfo.TryFromCode(code);
            if (region == null) Error($"错误：未知区服 '{code}'。可用：{RegionCodes}");
            return region;
        }

        private static string? ResolveRegion(string email, string? option, bool useConfig)
        {
            if (!string.IsNullOrEmpty(option)) return ValidateRegion(option)?.Code;

            var regions = AccountBook.GetRegionsForEmail(email);
            if (regions.Count == 1) return regions[0];
            if (regions.Count > 1)
            {
                Error($"账号 {email} 在多个区服有记录，请用 --region 指定：{string.Join(", ", regions)}");
                return null;
            }

            // 只有快照的保存和恢复可以使用配置中的当前区服。
            if (useConfig) return AccountSwitcher.ReadConfigAccountsAndRegion().region;

            Error($"本地未记录 {email} 的区服。请用 --region 指定，或先用 add 添加账号。");
            return null;
        }

        private static int Switch(string? email, string? region)
        {
            if (string.IsNullOrEmpty(email)) return Error("错误：缺少邮箱参数。");
            var code = ResolveRegion(email, region, useConfig: false);
            if (code == null) return 1;

            var target = RegionInfo.FromCode(code);
            var warnings = AccountSwitcher.SwitchAccount(email, target);
            Console.WriteLine($"已切换到 {email} [{target.Code}]。");
            foreach (var warning in warnings) Console.Error.WriteLine(warning);
            return 0;
        }

        private static int AddAccount(string? email, string? region)
        {
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(region))
                return Error("用法：add <邮箱> --region <区服>");

            var info = ValidateRegion(region);
            if (info == null) return 1;

            try
            {
                if (!AccountSwitcher.LoadAccounts().Contains(email, StringComparer.OrdinalIgnoreCase))
                    return Error($"战网未保存 {email}。请登录该账号并勾选“记住密码”。");
            }
            catch (Exception ex) { return Error("读取战网配置失败：" + ex.Message); }

            Console.WriteLine(AccountBook.Add(email, info.Code)
                ? $"已将 {email} 添加到 [{info.DisplayName}]。"
                : $"{email} 已经在 [{info.DisplayName}] 中。");
            return 0;
        }

        private static int RemoveAccount(string? email, string? region)
        {
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(region))
                return Error("用法：remove <邮箱> --region <区服>");

            var info = ValidateRegion(region);
            if (info == null) return 1;

            Console.WriteLine(AccountBook.Remove(email, info.Code)
                ? $"已从 [{info.DisplayName}] 移除 {email}。"
                : $"{email} 不在 [{info.DisplayName}] 中。");
            return 0;
        }

        private static int Snapshot(string? command, string? email, string? region)
        {
            var sub = command?.ToLowerInvariant();
            switch (sub)
            {
                case "list" or "ls":
                    return Run("读取快照列表", () => SnapshotList(region));

                case "remove" or "rm" or "delete":
                    if (string.IsNullOrEmpty(email))
                        return Error("用法：snapshot remove <邮箱> [--region <区服>]。省略区服会删除该邮箱的全部快照。");
                    return Run("删除快照", () => SnapshotRemove(email, region));

                case "save" or "restore":
                    if (string.IsNullOrEmpty(email))
                        return Error($"用法：snapshot {sub} <邮箱> [--region <区服>]");
                    var code = ResolveRegion(email, region, useConfig: true);
                    if (code == null) return 1;
                    return sub == "save"
                        ? Run("保存快照", () => SnapshotSave(email, code))
                        : Run("恢复快照", () => SnapshotRestore(email, code));

                case "help" or "-h" or "--help":
                    Console.WriteLine(SnapshotHelp);
                    return 0;

                default:
                    if (sub != null) Error($"未知 snapshot 子命令：{sub}");
                    Console.WriteLine(SnapshotHelp);
                    return 1;
            }
        }

        private static int SnapshotSave(string email, string region)
        {
            var verb = SnapshotManager.Exists(email, region) ? "更新" : "保存";
            Console.WriteLine($"{verb}快照：{email} [{region}]");
            var info = AccountSwitcher.SaveSnapshot(email, region, Console.WriteLine);
            Console.WriteLine($"更新时间：{info.UpdatedUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}");
            return 0;
        }

        private static int SnapshotList(string? filter)
        {
            var list = SnapshotManager.List();
            if (!string.IsNullOrEmpty(filter))
            {
                var region = ValidateRegion(filter);
                if (region == null) return 1;
                list = list.Where(s => s.Region.Equals(region.Code, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (list.Count == 0)
            {
                Console.WriteLine("没有已保存的快照。");
                return 0;
            }

            Console.WriteLine($"共 {list.Count} 个快照：");
            foreach (var snap in list)
            {
                Console.WriteLine($"  {snap.Email}  [{snap.Region}]  {snap.UpdatedUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}");
                Console.WriteLine($"    文件：{snap.FileCount} 个，UnifiedAuth：{snap.UniqueIdCount} 个");
                Console.WriteLine($"    目录：{snap.DirectoryPath}");
            }
            return 0;
        }

        private static int SnapshotRemove(string email, string? region)
        {
            if (string.IsNullOrEmpty(region))
            {
                int count = SnapshotManager.RemoveAll(email);
                Console.WriteLine(count == 0 ? $"{email} 没有已保存的快照。" : $"已删除 {email} 的 {count} 个快照（所有区服）。");
                return 0;
            }

            var info = ValidateRegion(region);
            if (info == null) return 1;
            Console.WriteLine(SnapshotManager.Remove(email, info.Code)
                ? $"已删除 {email} [{info.Code}] 的快照。"
                : $"{email} 没有 [{info.Code}] 区服的快照。");
            return 0;
        }

        private static int SnapshotRestore(string email, string region)
        {
            if (!SnapshotManager.Exists(email, region))
                return Error($"{email} [{region}] 没有已保存的快照。");

            Console.WriteLine("请先关闭战网客户端。");
            if (!AccountSwitcher.TryRestoreSnapshot(email, region, Console.WriteLine))
                return Error("恢复失败。");

            Console.WriteLine("恢复完成，下次启动战网时生效。");
            return 0;
        }

        private const string SnapshotHelp = """
            snapshot save <邮箱> [-r 区服]     保存快照，先在战网登录该账号
            snapshot list [-r 区服]            列出快照
            snapshot remove <邮箱> [-r 区服]   删除快照，省略区服会删除该邮箱的所有快照
            snapshot restore <邮箱> [-r 区服]  恢复快照，先手动关闭战网
            """;

        private static int Version()
        {
            Console.WriteLine($"BattleNetSwitcher CLI v{AppInfo.Version}");
            Console.WriteLine("  Windows 10/11 x64");
            if (!string.IsNullOrEmpty(AppInfo.RepositoryUrl))
                Console.WriteLine($"  {AppInfo.RepositoryUrl}");
            return 0;
        }

        private static int Help(string? error = null)
        {
            if (error != null) Console.Error.WriteLine(error);
            Console.WriteLine($"""
                BattleNetSwitcher CLI v{AppInfo.Version}
                用法：BattleNetSwitcher.Cli <命令> [参数]

                list [-r 区服]            列出账号
                regions                   列出有账号的区服
                [switch] <邮箱> [-r 区服] 切换账号，同一邮箱有多个区服时须指定区服
                add <邮箱> -r 区服        添加已在战网保存的账号
                remove <邮箱> -r 区服     移除区服记录，保留快照
                {SnapshotHelp}
                version                   显示版本
                help                      显示帮助

                -r / --region 可选值：{RegionCodes}
                """);
            return error == null ? 0 : 1;
        }
    }
}
