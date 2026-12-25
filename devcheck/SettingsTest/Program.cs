using System;
using System.IO;
using System.Text;
using ZayedLaserStudio.Core;

internal static class Program
{
    private static int _failures;

    private static void Check(bool condition, string what)
    {
        Console.WriteLine((condition ? "PASS  " : "FAIL  ") + what);
        if (!condition) _failures++;
    }

    private static int Main()
    {
        string path = SettingsService.SettingsFilePath;
        if (File.Exists(path)) File.Delete(path);
        foreach (string stale in Directory.GetFiles(Path.GetDirectoryName(path), "settings.json.corrupt-*"))
            File.Delete(stale);
        if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");

        // 1. fresh load creates the file
        StudioSettings fresh = SettingsService.Load();
        Check(File.Exists(path), "Load() with no file creates settings.json");
        Check(fresh.DefaultThicknessMm == 3.0, "defaults survive the first write");

        // 2. no BOM, and the file is valid JSON
        byte[] bytes = File.ReadAllBytes(path);
        Check(!(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF),
              "settings.json has no UTF-8 BOM (first bytes: " + BitConverter.ToString(bytes, 0, Math.Min(6, bytes.Length)) + ")");
        string text = new UTF8Encoding(false).GetString(bytes);
        Check(text.TrimStart().StartsWith("{"), "settings.json starts with '{'");
        Check(!text.Contains("\uFEFF"), "settings.json contains no U+FEFF anywhere");

        // 3. round trip of edited values
        fresh.DefaultThicknessMm = 4.0;
        fresh.DefaultKerfMm = 0.18;
        fresh.WorkspaceRoot = "/tmp/zayed-ws";
        SettingsService.Save(fresh);
        StudioSettings reloaded = SettingsService.Load();
        Check(Math.Abs(reloaded.DefaultThicknessMm - 4.0) < 1e-9, "thickness round-trips (4.0)");
        Check(Math.Abs(reloaded.DefaultKerfMm - 0.18) < 1e-9, "kerf round-trips (0.18)");
        Check(reloaded.WorkspaceRoot == "/tmp/zayed-ws", "workspace root round-trips");
        Check(reloaded.Profiles != null && reloaded.Profiles.Count == 3, "profiles round-trip (3)");

        // 4. repeated loads never rewrite the file (timestamp + content stable)
        DateTime stamp = File.GetLastWriteTimeUtc(path);
        string before = File.ReadAllText(path, new UTF8Encoding(false));
        System.Threading.Thread.Sleep(1100);
        SettingsService.Load(); SettingsService.Load(); SettingsService.Load();
        Check(File.GetLastWriteTimeUtc(path) == stamp, "three Load() calls do not touch the file");
        Check(File.ReadAllText(path, new UTF8Encoding(false)) == before, "three Load() calls leave content byte-identical");
        Check(!File.Exists(path + ".tmp"), "no leftover .tmp file after save");

        // 5. a corrupt file is quarantined, defaults come back, nothing throws
        File.WriteAllText(path, "{ this is not json ", new UTF8Encoding(false));
        StudioSettings afterCorrupt = SettingsService.Load();
        Check(afterCorrupt != null && afterCorrupt.DefaultThicknessMm > 0, "corrupt file falls back to defaults");
        Check(Directory.GetFiles(Path.GetDirectoryName(path), "settings.json.corrupt-*").Length == 1,
              "corrupt file was moved aside, not silently overwritten");

        // 6. hostile JSON: null profiles, zero thickness
        File.WriteAllText(path, "{\"WorkspaceRoot\":null,\"DefaultThicknessMm\":0,\"Profiles\":null}", new UTF8Encoding(false));
        StudioSettings hostile = SettingsService.Load();
        Check(hostile.WorkspaceRoot == @"C:\Zayed_Studio", "null workspace root repaired");
        Check(hostile.DefaultThicknessMm == 0.5, "zero thickness clamped to 0.5mm");
        Check(hostile.Profiles != null && hostile.Profiles.Count == 3, "null profiles list rebuilt");

        Console.WriteLine(_failures == 0 ? "\nALL CHECKS PASSED" : "\n" + _failures + " CHECK(S) FAILED");
        return _failures == 0 ? 0 : 1;
    }
}
