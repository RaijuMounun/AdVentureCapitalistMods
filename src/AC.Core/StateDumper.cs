using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AC.Logic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AC.Core
{
    /// <summary>Writes the game's own save export (GameSaveManager.ExportSave) as readable JSON.</summary>
    internal static class StateDumper
    {
        public static void Dump(string outputDir)
        {
            var saveManager = GameServices.SaveManager;
            if (saveManager == null || !GameServices.IsReady)
            {
                CorePlugin.Log.LogWarning("Dump skipped: the save is not loaded yet.");
                return;
            }

            string step = "export";
            try
            {
                // The game's export path: one entry per save container, "key|version" -> serialized data.
                // An empty id list means "only the registered containers", no extra PlayerPrefs reads.
                string exported = saveManager.ExportSave(new List<string>());

                step = "parse";
                var save = new JObject();
                foreach (var entry in JObject.Parse(exported).Properties())
                    save[entry.Name] = Expand(entry.Value);

                step = "redact";
                int removed = Redact(save);

                step = "write";
                var root = new JObject
                {
                    ["meta"] = new JObject
                    {
                        ["modVersion"] = CorePlugin.Version,
                        ["gameVersion"] = Application.version,
                        ["dumpedAtUtc"] = DateTime.UtcNow.ToString("o"),
                        ["redactedFields"] = removed,
                    },
                    ["save"] = save,
                };
                Directory.CreateDirectory(outputDir);
                string path = Path.Combine(outputDir, $"dump-{DateTime.Now:yyyyMMdd-HHmmss-fff}.json");
                File.WriteAllText(path, root.ToString(Formatting.Indented));
                CorePlugin.Log.LogInfo($"Dump written: {path} ({new FileInfo(path).Length / 1024} KB, {removed} fields redacted)");
            }
            catch (Exception e)
            {
                CorePlugin.Log.LogError($"Dump failed at step '{step}': {e}");
            }
        }

        /// <summary>
        /// Save containers and their blocks hold data as base64 zlib JSON strings, nested several levels deep.
        /// Decodes every such string into a JSON tree, recursively.
        /// </summary>
        private static JToken Expand(JToken token)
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
                    catch (JsonException)
                    {
                        return new JValue(json);
                    }
                default:
                    return token;
            }
        }

        /// <summary>Removes account and credential fields anywhere in the tree. Returns how many were removed.</summary>
        private static int Redact(JToken token)
        {
            int removed = 0;
            if (token is JObject obj)
            {
                // Save blocks look like {"Key": "RegisteredPlayfabIDs", "SerializedData": ...}: the sensitive word is
                // in the Key value, so drop the block's data and keep only its key.
                if (obj["Key"] is JValue key && key.Type == JTokenType.String && SensitiveKeys.IsSensitive(key.Value<string>()))
                {
                    foreach (var prop in obj.Properties().Where(p => p.Name != "Key").ToList())
                        prop.Remove();
                    obj["Redacted"] = true;
                    return 1;
                }
                foreach (var prop in obj.Properties().ToList())
                {
                    if (SensitiveKeys.IsSensitive(prop.Name))
                    {
                        prop.Remove();
                        removed++;
                    }
                    else
                    {
                        removed += Redact(prop.Value);
                    }
                }
            }
            else if (token is JArray array)
            {
                foreach (var item in array)
                    removed += Redact(item);
            }
            return removed;
        }
    }
}
