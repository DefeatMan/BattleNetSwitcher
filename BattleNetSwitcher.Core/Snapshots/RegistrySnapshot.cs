using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace BattleNetSwitcher.Core.Snapshots
{
    // JSON 类型由注册表值类型决定，二进制数据用 Base64 表示。
    internal sealed class RegistryValueSnapshot
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("kind")]
        public string Kind { get; set; } = "REG_SZ";

        [JsonPropertyName("value")]
        public JsonNode? Value { get; set; }
    }

    /// <summary>单个注册表键（含递归子键）的快照。</summary>
    internal sealed class RegistryKeySnapshot
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("values")]
        public List<RegistryValueSnapshot> Values { get; set; } = new();

        [JsonPropertyName("subKeys")]
        public List<RegistryKeySnapshot> SubKeys { get; set; } = new();
    }
}
