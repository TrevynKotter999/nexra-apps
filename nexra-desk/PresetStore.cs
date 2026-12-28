using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace NexraDesk
{
    public static class PresetStore
    {
        private static readonly string AppDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "NexraDesk"
        );

        private static readonly string FilePath = Path.Combine(AppDir, "presets.json");

        public static string GetStoragePath()
        {
            return FilePath;
        }

        public static List<LayoutPreset> LoadAll()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return new List<LayoutPreset>();

                string json = File.ReadAllText(FilePath);
                if (string.IsNullOrWhiteSpace(json))
                    return new List<LayoutPreset>();

                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var list = serializer.Deserialize<List<LayoutPreset>>(json);
                return list ?? new List<LayoutPreset>();
            }
            catch
            {
                return new List<LayoutPreset>();
            }
        }

        public static void SaveAll(List<LayoutPreset> presets)
        {
            if (!Directory.Exists(AppDir))
                Directory.CreateDirectory(AppDir);

            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string json = serializer.Serialize(presets ?? new List<LayoutPreset>());
            File.WriteAllText(FilePath, json);
        }
    }
}
