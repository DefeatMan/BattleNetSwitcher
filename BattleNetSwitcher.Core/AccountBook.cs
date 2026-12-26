using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;

namespace BattleNetSwitcher.Core
{
    internal sealed class AccountEntry
    {
        [JsonPropertyName("email")]
        public string Email { get; set; } = "";

        [JsonPropertyName("region")]
        public string Region { get; set; } = "";

        public bool Matches(string email, string region) =>
            Email.Equals(email, StringComparison.OrdinalIgnoreCase) &&
            Region.Equals(region, StringComparison.OrdinalIgnoreCase);
    }

    internal static class AccountBook
    {
        private static readonly string StoragePath = Path.Combine(AppFiles.Root, "accounts.json");
        private static List<AccountEntry>? _cache;
        private static DateTime _cacheWriteTimeUtc;

        private static List<AccountEntry> Load()
        {
            // CLI 或用户可能在 GUI 运行时改写账号本。
            var writeTime = GetStorageWriteTimeUtc();
            if (_cache != null && writeTime == _cacheWriteTimeUtc) return _cache;

            var entries = AppFiles.Read<List<AccountEntry>>(StoragePath);
            if (entries.Any(e => e is null)) entries.Clear();
            _cache = entries
                .Where(e => !string.IsNullOrWhiteSpace(e.Email) && !string.IsNullOrWhiteSpace(e.Region))
                .DistinctBy(e => (e.Email.ToLowerInvariant(), e.Region.ToUpperInvariant()))
                .ToList();

            foreach (var entry in _cache)
                entry.Region = entry.Region.ToUpperInvariant();

            _cacheWriteTimeUtc = writeTime;
            return _cache;
        }

        private static void Save()
        {
            if (AppFiles.TryWrite(StoragePath, _cache))
                _cacheWriteTimeUtc = GetStorageWriteTimeUtc();
        }

        private static DateTime GetStorageWriteTimeUtc()
        {
            try
            {
                return File.Exists(StoragePath) ? File.GetLastWriteTimeUtc(StoragePath) : DateTime.MinValue;
            }
            catch { return DateTime.MinValue; }
        }

        public static List<string> GetEmailsForRegion(string region) => Load()
            .Where(e => e.Region.Equals(region, StringComparison.OrdinalIgnoreCase))
            .Select(e => e.Email)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        public static List<string> GetRegionsForEmail(string email) => Load()
            .Where(e => e.Email.Equals(email, StringComparison.OrdinalIgnoreCase))
            .Select(e => e.Region)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        public static List<string> GetActiveRegions()
        {
            var codes = Load().Select(e => e.Region).ToHashSet();
            var active = new List<string>();
            foreach (var region in RegionInfo.All)
                if (codes.Remove(region.Code)) active.Add(region.Code);

            // 手动写入的未知区服排在内置区服之后。
            active.AddRange(codes.OrderBy(code => code));
            return active;
        }

        public static bool Add(string email, string region)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(region)) return false;

            email = email.Trim();
            region = region.Trim().ToUpperInvariant();
            var entries = Load();
            if (entries.Any(e => e.Matches(email, region))) return false;

            entries.Add(new AccountEntry { Email = email, Region = region });
            Save();
            return true;
        }

        public static bool Remove(string email, string region)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(region)) return false;

            email = email.Trim();
            region = region.Trim().ToUpperInvariant();
            if (Load().RemoveAll(e => e.Matches(email, region)) == 0) return false;

            Save();
            return true;
        }

        public static void EnsureInitialized()
        {
            try
            {
                if (Load().Count > 0) return;

                // 战网只记录当前区服，其他区服需要用户手动补录。
                var (emails, region) = AccountSwitcher.ReadConfigAccountsAndRegion();
                foreach (var email in emails)
                    Add(email, region);
            }
            catch { /* 首次导入失败不阻塞启动。 */ }
        }
    }
}
