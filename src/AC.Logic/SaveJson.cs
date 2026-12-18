using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AC.Logic
{
    /// <summary>Turns the game's save export into readable, redacted JSON.</summary>
    public static class SaveJson
    {
        /// <summary>
        /// Save containers and their blocks hold data as base64 zlib JSON strings, nested several levels deep.
        /// Decodes every such string into a JSON tree, recursively. Changes the tree in place where it can.
        /// </summary>
        public static JToken Expand(JToken token)
        {
            switch (token)
            {
                case JObject obj:
                    foreach (var prop in obj.Properties().ToList())
                        prop.Value = Expand(prop.Value);
                    return obj;
                case JArray array:
                    for (int i = 0; i < array.Count; i++)
                        array[i] = Expand(array[i]);
                    return array;
                case JValue value when value.Type == JTokenType.String:
                    if (!PayloadCodec.TryDecode(value.Value<string>(), out string? json))
                        return value;
                    try
                    {
                        return Expand(JToken.Parse(json!));
                    }
                    catch (JsonReaderException)
                    {
                        return new JValue(json);
                    }
                default:
                    return token;
            }
        }

        /// <summary>
        /// Removes account and credential data anywhere in the tree (see <see cref="SensitiveKeys"/>).
        /// Returns the paths of what was removed, for the log.
        /// </summary>
        public static List<string> Redact(JToken token)
        {
            var removed = new List<string>();
            Redact(token, "", removed);
            return removed;
        }

        private static void Redact(JToken token, string path, List<string> removed)
        {
            if (token is JObject obj)
            {
                // Save blocks look like {"Key": "RegisteredPlayfabIDs", "SerializedData": ...}: the sensitive word is
                // in the Key value, so drop the block's data and keep only its key.
                if (obj["Key"] is JValue key && key.Type == JTokenType.String && SensitiveKeys.IsSensitive(key.Value<string>()))
                {
                    foreach (var prop in obj.Properties().Where(p => p.Name != "Key").ToList())
                        prop.Remove();
                    obj["Redacted"] = true;
                    removed.Add(path + "(" + key.Value<string>() + ")");
                    return;
                }
                foreach (var prop in obj.Properties().ToList())
                {
                    string childPath = path.Length == 0 ? prop.Name : path + "." + prop.Name;
                    if (SensitiveKeys.IsSensitive(prop.Name))
                    {
                        prop.Remove();
                        removed.Add(childPath);
                    }
                    else
                    {
                        Redact(prop.Value, childPath, removed);
                    }
                }
            }
            else if (token is JArray array)
            {
                for (int i = 0; i < array.Count; i++)
                    Redact(array[i], path + "[" + i + "]", removed);
            }
        }
    }
}
