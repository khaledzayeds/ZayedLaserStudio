using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace ZayedLaserStudio.Core
{
    /// <summary>
    /// Loads/saves <see cref="StudioSettings"/> as JSON under %AppData%\ZayedLaserStudio.
    ///
    /// Fixes vs. Phase 1:
    ///  * writes UTF-8 WITHOUT a BOM (new UTF8Encoding(false)); the old code decoded the
    ///    serializer output and re-encoded it with Encoding.UTF8, which stamped two BOMs
    ///    and could make the next load fail;
    ///  * the file is fully read and closed before anything is written, so a load never
    ///    writes over the file it is reading (the old Load() called Save() from inside the
    ///    read path);
    ///  * a corrupt file is moved aside instead of being silently overwritten;
    ///  * saving goes through a temp file + replace so a crash mid-write cannot truncate
    ///    the settings;
    ///  * a fresh DataContractJsonSerializer per call (the old static instance is not safe
    ///    to reuse across threads).
    /// </summary>
    public static class SettingsService
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static string SettingsDirectory
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "ZayedLaserStudio");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string SettingsFilePath => Path.Combine(SettingsDirectory, "settings.json");

        public static StudioSettings Load()
        {
            string path = SettingsFilePath;

            // Nothing on disk yet: create defaults once, then return them.
            if (!File.Exists(path))
            {
                StudioSettings fresh = new StudioSettings();
                TrySave(fresh);
                return fresh;
            }

            byte[] bytes;
            try
            {
                // Read everything and close the handle before any write can happen.
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var buffer = new MemoryStream())
                {
                    fs.CopyTo(buffer);
                    bytes = buffer.ToArray();
                }
            }
            catch
            {
                return new StudioSettings();
            }

            try
            {
                var serializer = new DataContractJsonSerializer(typeof(StudioSettings));
                using (var ms = new MemoryStream(bytes))
                {
                    StudioSettings loaded = serializer.ReadObject(ms) as StudioSettings;
                    if (loaded != null)
                    {
                        loaded.Normalize();
                        return loaded;
                    }
                }
            }
            catch
            {
                QuarantineCorruptFile(path);
            }

            StudioSettings defaults = new StudioSettings();
            TrySave(defaults);
            return defaults;
        }

        public static void Save(StudioSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            settings.Normalize();

            string path = SettingsFilePath;
            var serializer = new DataContractJsonSerializer(typeof(StudioSettings));
            byte[] payload;
            using (var ms = new MemoryStream())
            {
                serializer.WriteObject(ms, settings);
                payload = ms.ToArray();
            }

            string json = Utf8NoBom.GetString(payload);
            if (json.Length > 0 && json[0] == '\uFEFF')
                json = json.Substring(1);

            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, json, Utf8NoBom);

            try
            {
                if (File.Exists(path))
                    File.Replace(tempPath, path, null);
                else
                    File.Move(tempPath, path);
            }
            catch
            {
                // Some network/AV setups block File.Replace; fall back to a plain overwrite.
                File.Copy(tempPath, path, true);
                TryDelete(tempPath);
            }

            if (settings.AutoCreateFolders)
                EnsureWorkspaceFolders(settings.WorkspaceRoot);
        }

        private static void TrySave(StudioSettings settings)
        {
            try
            {
                Save(settings);
            }
            catch
            {
                // Settings that cannot be persisted must never stop the add-in from loading.
            }
        }

        private static void QuarantineCorruptFile(string path)
        {
            try
            {
                string backup = path + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Move(path, backup);
            }
            catch
            {
                // Best effort only.
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // Best effort only.
            }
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
            foreach (string sub in subdirs)
            {
                string full = Path.Combine(root, sub);
                if (!Directory.Exists(full))
                    Directory.CreateDirectory(full);
            }
        }
    }
}
