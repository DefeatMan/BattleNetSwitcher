using System;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace BattleNetSwitcher.Core
{
    // GUI 和 CLI 共用的 config.json 与 accounts.json。
    internal static class AppFiles
    {
        public static string Root { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "BattleNetSwitcher");

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static T Read<T>(string path) where T : class, new()
        {
            try
            {
                return File.Exists(path)
                    ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? new T()
                    : new T();
            }
            catch { return new T(); }
        }

        public static bool TryWrite<T>(string path, T value)
        {
            try
            {
                Directory.CreateDirectory(Root);
                File.WriteAllText(path, JsonSerializer.Serialize(value, Options));
                return true;
            }
            catch { return false; }
        }
    }
}
