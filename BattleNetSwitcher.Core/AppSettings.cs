using System.IO;
using System.Text.Json.Serialization;

namespace BattleNetSwitcher.Core
{
    internal sealed class AppSettingsData
    {
        [JsonPropertyName("battleNetExePath")]
        public string? BattleNetExePath { get; set; }

        [JsonPropertyName("battleNetConfigPath")]
        public string? BattleNetConfigPath { get; set; }

        [JsonPropertyName("disablePullout")]
        public bool DisablePullout { get; set; }

        [JsonPropertyName("useSnapshotOnSwitch")]
        public bool UseSnapshotOnSwitch { get; set; } = true;

        [JsonPropertyName("closeBattleNetBeforeSave")]
        public bool CloseBattleNetBeforeSave { get; set; } = true;

        [JsonPropertyName("snapshotRootPath")]
        public string? SnapshotRootPath { get; set; }
    }

    internal static class AppSettings
    {
        private static readonly string StoragePath = Path.Combine(AppFiles.Root, "config.json");
        private static AppSettingsData? _cache;

        public static AppSettingsData Current => _cache ??= AppFiles.Read<AppSettingsData>(StoragePath);
        public static void Reload() => _cache = AppFiles.Read<AppSettingsData>(StoragePath);
        public static void Save() => AppFiles.TryWrite(StoragePath, Current);
    }
}
