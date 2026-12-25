using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace ZayedLaserStudio.Core
{
    public static class SettingsService
    {
        private static readonly DataContractJsonSerializer Serializer =
            new DataContractJsonSerializer(typeof(StudioSettings));

        public static string SettingsFilePath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "ZayedLaserStudio");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                return Path.Combine(dir, "settings.json");
            }
        }

        public static StudioSettings Load()
        {
            try
            {
                string path = SettingsFilePath;
                if (File.Exists(path))
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    using (var ms = new MemoryStream(bytes))
                    {
                        var loaded = Serializer.ReadObject(ms) as StudioSettings;
                        if (loaded != null)
                            return loaded;
                    }
                }
            }
            catch
            {
                // Fall back to defaults if JSON is corrupted
            }

            var defaults = new StudioSettings();
            Save(defaults);
            return defaults;
        }

        public static void Save(StudioSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            using (var ms = new MemoryStream())
            {
                Serializer.WriteObject(ms, settings);
                File.WriteAllText(SettingsFilePath, Encoding.UTF8.GetString(ms.ToArray()), Encoding.UTF8);
            }

            if (settings.AutoCreateFolders)
                EnsureWorkspaceFolders(settings.WorkspaceRoot);
        }

        public static void EnsureWorkspaceFolders(string root)
        {
            if (string.IsNullOrWhiteSpace(root)) return;
            string[] subdirs =
            {
                "01_Templates",
                "02_Library",
                "03_Settings",
                "04_Projects",
                "05_Ready_To_Upload"
            };
            foreach (var sub in subdirs)
            {
                string full = Path.Combine(root, sub);
                if (!Directory.Exists(full))
                    Directory.CreateDirectory(full);
            }
        }
    }
}
