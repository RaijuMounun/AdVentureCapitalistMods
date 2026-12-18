using System;

namespace AC.Logic
{
    /// <summary>Decides which JSON property names are dropped from state dumps (account data, credentials).</summary>
    public static class SensitiveKeys
    {
        private static readonly string[] Fragments =
        {
            "token", "session", "ticket", "password", "secret", "email", "playfab", "authkey", "customid", "deviceid",
        };

        public static bool IsSensitive(string? propertyName)
        {
            if (string.IsNullOrEmpty(propertyName))
                return false;
            foreach (string fragment in Fragments)
            {
                if (propertyName!.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }
    }
}
