using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MissileCircus.Editor
{
    public static class Build
    {
        public const string InfoPath = Setup.Root + "/Generated/BuildInfo.json";

        static string Arg(string key, string fallback)
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, key);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback;
        }

        /// The argument of a script: handed over by the resident editor (DevServer), or -mcArg on the command line.
        public static string Resident; public static string Argument => Resident ?? Arg("-mcArg", "");
        /// Reports a failure to the caller: an exception for the resident editor, an exit code for a batch run.
        public static void Fail(string error) { if (Resident != null) throw new Exception(error); Debug.LogError("[Build] " + error); EditorApplication.Exit(1); }

        /// Entry point for Scripts/build.ps1.
        public static void BuildWindows()
        {
            string error = Argument is "Release" or "Development" ? Run(Argument == "Development") : "unknown configuration '" + Argument + "'";
            if (error != null) Fail(error);
        }

        public static string Run(bool development)
        {
            WriteInfo(development);
            Setup.Configure();
            string dir = "Builds/" + (development ? "Development" : "Release");
            Directory.CreateDirectory(dir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Setup.ScenePath },
                locationPathName = dir + "/" + Setup.Product + ".exe",
                target = BuildTarget.StandaloneWindows64,
                options = development ? BuildOptions.Development : BuildOptions.None
            });
            Debug.Log($"[Build] {report.summary.result} {report.summary.totalTime} {report.summary.totalSize / 1048576} MB");
            if (report.summary.result != BuildResult.Succeeded) return "Build " + report.summary.result + " errors=" + report.summary.totalErrors;
            File.Copy(InfoPath, dir + "/BuildInfo.json", true);
            return null;
        }

        // A bare "unity" would start this very editor (Windows looks in the caller's folder first), so the command line tool is looked up on the PATH.
        static string CliVersion() { foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')) { try { var f = Path.Combine(d.Trim(), "unity.exe"); if (d.Length > 0 && !File.Exists(Path.Combine(d.Trim(), "Data", "Managed", "UnityEngine.dll")) && File.Exists(f)) return Exec(f, "--version"); } catch (ArgumentException) { } } return null; }
        static string Exec(string file, string args)
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo(file, args) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true });
                string o = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(8000);
                return p.ExitCode == 0 && o.Length > 0 ? o : null;
            }
            catch { return null; }
        }

        public static void WriteInfo(bool development)
        {
            string hdrp = UnityEditor.PackageManager.PackageInfo.FindForPackageName("com.unity.render-pipelines.high-definition")?.version;
            string commit = Exec("git", "rev-parse --short=12 HEAD");
            if (commit != null && Exec("git", "status --porcelain -- Assets Packages ProjectSettings") != null) commit += "+local";
            var info = new BuildInfo
            {
                version = PlayerSettings.bundleVersion,
                buildTimeUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
                commit = commit ?? "N/A",
                configuration = development ? "Development" : "Release",
                platform = "Windows x64",
                unityVersion = Application.unityVersion,
                hdrpVersion = hdrp ?? "N/A",
                unityCliVersion = CliVersion() ?? "N/A",
                scriptingBackend = PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone).ToString(),
                graphicsApis = string.Join(", ", PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64).Select(x => x.ToString())),
                colorSpace = PlayerSettings.colorSpace.ToString()
            };
            Directory.CreateDirectory(Path.GetDirectoryName(InfoPath));
            File.WriteAllText(InfoPath, JsonUtility.ToJson(info, true));
            // The file is not in the repository, so its identity is fixed here: a random one would change the asset library and mark every fresh clone as modified.
            if (!File.Exists(InfoPath + ".meta")) File.WriteAllText(InfoPath + ".meta", "fileFormatVersion: 2\nguid: 2b388a551128d2a43b12216914774289\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n");
            AssetDatabase.ImportAsset(InfoPath);
        }
    }
}
