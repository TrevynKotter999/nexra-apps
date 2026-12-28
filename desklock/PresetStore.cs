using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace DeskLock
{
    public static class PresetStore
    {
        public static readonly string AppDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DeskLock"
        );

        public static readonly string PreviewsDir = Path.Combine(AppDir, "previews");
        private static readonly string PresetsPath = Path.Combine(AppDir, "presets.json");
        private static readonly string SettingsPath = Path.Combine(AppDir, "settings.json");

        public static List<LayoutPreset> LoadAll()
        {
            try
            {
                if (!File.Exists(PresetsPath))
                    return new List<LayoutPreset>();

                string json = File.ReadAllText(PresetsPath);
                if (string.IsNullOrWhiteSpace(json))
                    return new List<LayoutPreset>();

                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                return serializer.Deserialize<List<LayoutPreset>>(json) ?? new List<LayoutPreset>();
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
            File.WriteAllText(PresetsPath, json);
        }

        public static AppSettings LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                    return new AppSettings();

                string json = File.ReadAllText(SettingsPath);
                if (string.IsNullOrWhiteSpace(json))
                    return new AppSettings();

                var serializer = new JavaScriptSerializer();
                return serializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }

        public static void SaveSettings(AppSettings settings)
        {
            if (!Directory.Exists(AppDir))
                Directory.CreateDirectory(AppDir);

            var serializer = new JavaScriptSerializer();
            File.WriteAllText(SettingsPath, serializer.Serialize(settings ?? new AppSettings()));
        }
    }
}
