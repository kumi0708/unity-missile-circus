using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace MissileCircus.Editor
{
    /// A resident batch-mode editor that watches Library/MCDev for command files, so that a shader or script change
    /// is on a real GPU image within seconds instead of a full editor start. Development tool, not part of the player.
    [InitializeOnLoad]
    public static class DevServer
    {
        const string Dir = "Library/MCDev";
        [Serializable] class Cmd { public string id = "", op = "", arg = ""; }

        static DevServer()
        {
            if (!Environment.GetCommandLineArgs().Contains("-mcDevServer")) return;
            Directory.CreateDirectory(Dir);
            CompilationPipeline.compilationStarted += _ => SessionState.SetString("mc.err", "");
            CompilationPipeline.assemblyCompilationFinished += (a, m) =>
            {
                var e = m.Where(x => x.type == CompilerMessageType.Error).Select(x => x.message).ToArray();
                if (e.Length > 0) SessionState.SetString("mc.err", SessionState.GetString("mc.err", "") + string.Join("\n", e) + "\n");
            };
            EditorApplication.update += Tick;
            File.WriteAllText(Dir + "/ready", DateTime.Now.ToString("HH:mm:ss"));
        }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string file = Directory.GetFiles(Dir, "*.cmd").OrderBy(x => x).FirstOrDefault();
            if (file == null) { System.Threading.Thread.Sleep(15); return; }
            Cmd c;
            try { c = JsonUtility.FromJson<Cmd>(File.ReadAllText(file)); } catch { return; }
            if (SessionState.GetString("mc.seen", "") != c.id)
            {
                SessionState.SetString("mc.seen", c.id);
                AssetDatabase.Refresh();
                return; // a domain reload may happen here; the command file is still on disk
            }
            var sb = new StringBuilder(); bool ok = true;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                if (EditorUtility.scriptCompilationFailed) { ok = false; sb.AppendLine(SessionState.GetString("mc.err", "compile failed")); }
                else if (ShaderErrors(sb)) ok = false;
                else { sb.AppendLine(Execute(c)); if (ShaderErrors(sb)) ok = false; }
            }
            catch (Exception e) { ok = false; sb.AppendLine(e.ToString()); }
            File.Delete(file);
            File.WriteAllText($"{Dir}/{c.id}.tmp", (ok ? "OK " : "FAIL ") + watch.ElapsedMilliseconds + "ms\n" + sb);
            File.Move($"{Dir}/{c.id}.tmp", $"{Dir}/{c.id}.res");
            if (c.op == "quit") EditorApplication.Exit(0);
        }

        static bool ShaderErrors(StringBuilder sb)
        {
            bool bad = false;
            foreach (string p in AssetDatabase.FindAssets("t:Shader t:ComputeShader", new[] { Setup.Root }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
            {
                var s = AssetDatabase.LoadAssetAtPath<Shader>(p);
                var cs = AssetDatabase.LoadAssetAtPath<ComputeShader>(p);
                var msgs = s ? ShaderUtil.GetShaderMessages(s) : cs ? ShaderUtil.GetComputeShaderMessages(cs) : Array.Empty<ShaderMessage>();
                foreach (var m in msgs.Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).Take(6))
                { bad = true; sb.AppendLine($"{Path.GetFileName(p)}({Path.GetFileName(m.file)}:{m.line}): {m.message}"); }
            }
            return bad;
        }

        static string Execute(Cmd c)
        {
            switch (c.op)
            {
                case "refresh": return "refreshed";
                case "configure": Setup.Configure(); return "configured";
                case "build": { var e = Build.Run(c.arg == "Development"); if (e != null) throw new Exception(e); return "built"; }
                case "quit": return "bye";
                default:
                {
                    int i = c.arg.IndexOf('|'); // op "call": Type.Method|argument
                    string name = i < 0 ? c.arg : c.arg.Substring(0, i), arg = i < 0 ? "" : c.arg.Substring(i + 1);
                    int d = name.LastIndexOf('.');
                    var t = typeof(DevServer).Assembly.GetType("MissileCircus.Editor." + name.Substring(0, d), true);
                    var m = t.GetMethod(name.Substring(d + 1));
                    try { Build.Resident = arg; return (m.GetParameters().Length == 0 ? m.Invoke(null, null) : m.Invoke(null, new object[] { arg }))?.ToString() ?? "done"; }
                    catch (System.Reflection.TargetInvocationException e) { throw e.InnerException; }
                }
            }
        }
    }
}
