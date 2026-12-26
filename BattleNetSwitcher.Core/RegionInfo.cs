using System;
using System.Linq;

namespace BattleNetSwitcher.Core
{
    internal sealed record RegionInfo(string Code, string DisplayName, string DefaultLocale)
    {
        public static RegionInfo[] All { get; } =
        [
            new("CN", "国服 (CN)", "zhCN"),
            new("US", "美服 (US)", "enUS"),
            new("EU", "欧服 (EU)", "enGB"),
            new("KR", "亚服 (KR)", "koKR"),
            new("TW", "台服 (TW)", "zhTW"),
        ];

        public static RegionInfo? TryFromCode(string? code) =>
            All.FirstOrDefault(r => r.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

        public static RegionInfo FromCode(string? code) => TryFromCode(code) ?? All[0];

        public override string ToString() => DisplayName;
    }
}
