using System;
using System.IO;

namespace BattleNetSwitcher.Core.Snapshots
{
    internal static class SnapshotPaths
    {
        public const string DefaultRootFolderName = "Snapshots";
        public const string RegionSeparator = "__";

        /// <summary>快照根目录。</summary>
        public static string RootDir
        {
            get
            {
                var custom = AppSettings.Current.SnapshotRootPath;
                if (!string.IsNullOrWhiteSpace(custom))
                    return custom;

                return Path.Combine(AppFiles.Root, DefaultRootFolderName);
            }
        }

        /// <summary>规范化区服代码；空 → "CN"。</summary>
        public static string NormalizeRegion(string? region)
        {
            if (string.IsNullOrWhiteSpace(region)) return "CN";
            return region.Trim().ToUpperInvariant();
        }

        public static string ForEmail(string email, string region)
            => Path.Combine(RootDir, EmailPrefix(email) + NormalizeRegion(region));

        public static string TempForEmail(string email, string region)
            => ForEmail(email, region) + ".tmp";

        public static string EmailPrefix(string email)
            => SafeName.FromEmail(email) + RegionSeparator;

        public static string ManifestFile(string snapshotDir)
            => Path.Combine(snapshotDir, "manifest.json");

        public static string RegistryFile(string snapshotDir)
            => Path.Combine(snapshotDir, "registry.json");

        public static string FilesDir(string snapshotDir)
            => Path.Combine(snapshotDir, "files");
    }
}
