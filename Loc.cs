using System;

namespace NpcSocial
{
    internal static class L
    {
        public static bool IsEn
        {
            get
            {
                return Plugin.Language != null
                    && string.Equals((Plugin.Language.Value ?? "").Trim(), "en", StringComparison.OrdinalIgnoreCase);
            }
        }

        public static string T(string zh, string en)
        {
            return IsEn ? en : zh;
        }

        public static string PlayerLocalName()
        {
            return IsEn ? "Manaka" : "真菜香";
        }

        public static string PlayerOnlineName()
        {
            return "M-chan";
        }

        public static string PlayerNameFor(string channel)
        {
            return channel == "online" ? "M-chan" : PlayerLocalName();
        }

        public static bool IsPlayerName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string n = name.Trim();
            return string.Equals(n, "me", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "M-chan", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "Manaka", StringComparison.OrdinalIgnoreCase)
                || n == "真菜香";
        }

        public static string ChannelLabel(string channel)
        {
            return channel == "online" ? "Skyline" : T("现实", "Real Life");
        }
    }
}
