using System;
using System.IO;
using UnityEngine;

namespace MissileCircus
{
    /// Everything the viewer can change and expects to find again. Stored as JSON next to the player's other data.
    [Serializable]
    public sealed class AppSettings
    {
        public int version = 1; public string language = ""; public string quality = "High"; public bool autoResolution = false; public string style = "Cinematic";
        public float master = .8f, music = .85f, effects = .8f, ambience = .7f; public bool mute = false, spatialFirst = true;
        public float mouse = 1, flySpeed = 1, smoothing = 1; public bool invertY = false, horizonLock = true;
        public float shake = 1, flash = 1; public bool motionBlur = true, grain = true, chroma = true, vignette = true, flare = true, calm = false;
        public bool vsync = true; public int fpsLimit = 0; public int display = 0; public int width = 0, height = 0; public float uiScale = 1; public bool buildLine = true, fpsOverlay = true;
        public bool keepPlaying = true, loop = false, welcomeSeen = false;

        static string FilePath => Path.Combine(Application.persistentDataPath, "settings.json");
        public static AppSettings Load(out string warning)
        {
            warning = null; var s = new AppSettings();
            try { if (File.Exists(FilePath)) { JsonUtility.FromJsonOverwrite(File.ReadAllText(FilePath), s); } }
            catch (Exception e) { warning = e.GetType().Name; s = new AppSettings(); }
            s.Sanitize(); return s;
        }
        public bool Save() { try { Directory.CreateDirectory(Application.persistentDataPath); string tmp = FilePath + ".tmp"; File.WriteAllText(tmp, JsonUtility.ToJson(this, true)); if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath); return true; } catch (Exception e) { Debug.LogWarning("[Settings] not saved: " + e.GetType().Name); return false; } }
        public void Sanitize()
        {
            if (language != "ja" && language != "en") language = Application.systemLanguage == SystemLanguage.Japanese ? "ja" : "en"; if (!Quality.TryParse(quality, out _)) quality = "High"; if (style != "Cel") style = "Cinematic";
            static float C(float v, float a, float b, float d) => float.IsFinite(v) ? Mathf.Clamp(v, a, b) : d;
            master = C(master, 0, 1, .8f); music = C(music, 0, 1, .85f); effects = C(effects, 0, 1, .8f); ambience = C(ambience, 0, 1, .7f); mouse = C(mouse, .1f, 4, 1); flySpeed = C(flySpeed, .1f, 8, 1); smoothing = C(smoothing, 0, 2, 1); shake = C(shake, 0, 1, 1); flash = C(flash, 0, 1, 1); uiScale = C(uiScale, .75f, 1.6f, 1); fpsLimit = fpsLimit == 30 || fpsLimit == 60 || fpsLimit == 120 ? fpsLimit : 0; display = Mathf.Clamp(display, 0, 1);
        }
    }

    /// Where the application may write: its own folder, the working directory, its data directory and the user's picture folder.
    public static class SafePath
    {
        public static string Photos => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "MissileCircus");
        public static string Diagnostics => Path.Combine(Application.persistentDataPath, "Diagnostics");
        public static bool TryResolve(string path, out string full)
        {
            full = null; if (string.IsNullOrWhiteSpace(path)) return false;
            try { full = Path.GetFullPath(path); } catch { return false; }
            foreach (var root in new[] { Directory.GetCurrentDirectory(), Path.Combine(Application.dataPath, ".."), Application.persistentDataPath, Photos })
            { string r = Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar; if (full.StartsWith(r, StringComparison.OrdinalIgnoreCase)) return true; }
            return false;
        }
    }
}
