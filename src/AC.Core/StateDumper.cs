using System;
using System.Collections.Generic;
using System.IO;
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
                    save[entry.Name] = SaveJson.Expand(entry.Value);

                step = "redact";
                List<string> removed = SaveJson.Redact(save);

                step = "write";
                var root = new JObject
                {
                    ["meta"] = new JObject
                    {
                        ["modVersion"] = CorePlugin.Version,
                        ["gameVersion"] = Application.version,
                        ["dumpedAtUtc"] = DateTime.UtcNow.ToString("o"),
                        ["redacted"] = new JArray(removed),
                    },
                    ["save"] = save,
                };
                Directory.CreateDirectory(outputDir);
                string path = Path.Combine(outputDir, $"dump-{DateTime.Now:yyyyMMdd-HHmmss-fff}.json");
                File.WriteAllText(path, root.ToString(Formatting.Indented));
                CorePlugin.Log.LogInfo($"Dump written: {path} ({new FileInfo(path).Length / 1024} KB); redacted: {string.Join(", ", removed)}");
            }
            catch (Exception e)
            {
                CorePlugin.Log.LogError($"Dump failed at step '{step}': {e}");
            }
        }
    }
}
