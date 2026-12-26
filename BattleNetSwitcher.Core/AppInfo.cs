using System;
using System.Linq;
using System.Reflection;

namespace BattleNetSwitcher.Core
{
    internal static class AppInfo
    {
        private static readonly Assembly Assembly = typeof(AppInfo).Assembly;

        public static string Version { get; } = ReadVersion();
        public static string RepositoryUrl { get; } = ReadRepositoryUrl();
        public static string ReleasesUrl =>
            RepositoryUrl.Length == 0 ? "" : RepositoryUrl.TrimEnd('/') + "/releases";

        private static string ReadVersion()
        {
            try
            {
                var raw = Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                       ?? Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version
                       ?? Assembly.GetName().Version?.ToString();

                if (string.IsNullOrEmpty(raw)) return "0.0.0";

                // 去掉 SDK 附加的提交号和 Windows 文件版本的第四段。
                return string.Join(".", raw.Split('+')[0].Split('.').Take(3));
            }
            catch { return "0.0.0"; }
        }

        private static string ReadRepositoryUrl()
        {
            try
            {
                return Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .FirstOrDefault(a => a.Key.Equals("RepositoryUrl", StringComparison.OrdinalIgnoreCase))
                    ?.Value ?? "";
            }
            catch { return ""; }
        }
    }
}
