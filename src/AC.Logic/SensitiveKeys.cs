using System;

namespace AC.Logic
{
    /// <summary>Decides which JSON names are dropped from state dumps (account data, credentials).</summary>
    public static class SensitiveKeys
    {
        // Specific credential names, not bare "token"/"session": the save also has session counters and minigame tokens.
        private static readonly string[] Fragments =
        {
            "accesstoken", "refreshtoken", "authtoken", "entitytoken", "sessionticket", "sessiontoken", "sessionid",
            "password", "secret", "email", "playfab", "authkey", "customid", "deviceid",
        };

        /// <summary>True when the name contains a credential fragment, ignoring case, '_' and '-'.</summary>
        public static bool IsSensitive(string? name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            string normalized = name!.Replace("_", "").Replace("-", "");
            foreach (string fragment in Fragments)
            {
                if (normalized.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }
    }
}
