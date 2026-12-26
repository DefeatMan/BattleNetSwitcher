using System.Text;

namespace BattleNetSwitcher.Core.Snapshots
{
    // 目录名参与查找已保存的快照，变更规则会影响现有数据。
    internal static class SafeName
    {
        public static string FromEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return "default";

            var sb = new StringBuilder(email.Length + 4);
            foreach (char c in email.ToLowerInvariant())
            {
                if (c == '@')
                {
                    sb.Append("_at_");
                }
                else if (char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_')
                {
                    sb.Append(c);
                }
                else
                {
                    sb.Append('_');
                }
            }

            string result = sb.ToString().Trim('.', '-', '_');
            if (string.IsNullOrEmpty(result)) result = "default";
            if (result.Length > 100) result = result.Substring(0, 100);
            return result;
        }
    }
}
