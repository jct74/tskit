using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using TsSuite.Shared;

namespace TsSuite.Builder
{
    public class BuildResult
    {
        public string name { get; set; }
        public bool isDebug { get; set; }
        public bool success { get; set; }
        public string au3Path { get; set; }
        public string outputExePath { get; set; }
        public long durationMs { get; set; }
        public int exitCode { get; set; }
        public string stdout { get; set; }
        public string stderr { get; set; }
        public string errorMessage { get; set; }
        public long fileSizeBytes { get; set; }

        public BuildResult()
        {
            name = "";
            au3Path = "";
            outputExePath = "";
            exitCode = -1;
            stdout = "";
            stderr = "";
            errorMessage = "";
        }
    }

    public static class AutoItCompiler
    {
        public static List<BuildResult> Compile(TsProject project, Action<string> log)
        {
            List<BuildResult> results = new List<BuildResult>();
            if (project == null)
            {
                Emit(log, "ERROR: Project is null.");
                return results;
            }
            if (project.build == null)
            {
                project.build = new BuildSettings();
            }

            string aut2exe = (project.build.aut2exePath ?? "").Trim();
            if (string.IsNullOrEmpty(aut2exe) || !File.Exists(aut2exe))
            {
                string msg = "Aut2exe.exe not found at: " + aut2exe;
                Emit(log, "ERROR: " + msg);
                BuildResult fail = new BuildResult();
                fail.name = "Aut2exe validation";
                fail.success = false;
                fail.errorMessage = msg;
                results.Add(fail);
                return results;
            }

            string outputDir = (project.build.outputDir ?? "").Trim();
            if (string.IsNullOrEmpty(outputDir))
            {
                outputDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "games");
            }

            try
            {
                Directory.CreateDirectory(outputDir);
            }
            catch (Exception ex)
            {
                string msg = "Failed to create output directory '" + outputDir + "': " + ex.Message;
                Emit(log, "ERROR: " + msg);
                BuildResult fail = new BuildResult();
                fail.name = "Output directory";
                fail.success = false;
                fail.errorMessage = msg;
                results.Add(fail);
                return results;
            }

            string slug = TsProject.Slugify(project.gameName);
            Emit(log, "Target game: " + (project.gameName ?? "MyGame") + " (slug: " + slug + ")");
            Emit(log, "Aut2exe: " + aut2exe);
            Emit(log, "Output folder: " + outputDir);

            if (!project.build.buildRelease && !project.build.buildDebug)
            {
                Emit(log, "WARNING: Neither Release nor Debug build target is checked.");
                return results;
            }

            if (project.build.buildRelease)
            {
                results.Add(CompileOne(project, false, slug, aut2exe, outputDir, log));
            }
            if (project.build.buildDebug)
            {
                results.Add(CompileOne(project, true, slug, aut2exe, outputDir, log));
            }

            return results;
        }

        private static BuildResult CompileOne(
            TsProject project,
            bool isDebug,
            string slug,
            string aut2exe,
            string outputDir,
            Action<string> log)
        {
            BuildResult res = new BuildResult();
            res.isDebug = isDebug;
            string prefix = isDebug ? "bugts-" : "ts-";
            res.name = prefix + slug + ".exe";
            res.outputExePath = Path.Combine(outputDir, res.name);

            string au3FileName = prefix + slug + ".au3";
            bool exportAu3 = project.build.exportAu3;
            string au3Path = exportAu3
                ? Path.Combine(outputDir, au3FileName)
                : Path.Combine(Path.GetTempPath(), "tsbuild_" + Guid.NewGuid().ToString("N") + "_" + au3FileName);
            res.au3Path = au3Path;

            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                Emit(log, "--- Building " + res.name + (isDebug ? " [DEBUG]" : " [RELEASE]") + " ---");
                string script = AutoItGenerator.GenerateScript(project, isDebug, slug);
                UTF8Encoding utf8NoBom = new UTF8Encoding(false);
                File.WriteAllText(au3Path, script, utf8NoBom);
                Emit(log, "Generated script: " + au3Path + " (" + script.Length + " chars)");

                string archFlag = string.Equals(project.build.architecture, "x86", StringComparison.OrdinalIgnoreCase)
                    ? "/x86"
                    : "/x64";
                int comp = project.build.compression;
                if (comp < 0) comp = 0;
                if (comp > 4) comp = 4;

                string args = string.Format("/in \"{0}\" /out \"{1}\" {2} /comp {3}", au3Path, res.outputExePath, archFlag, comp);
                Emit(log, "Running: \"" + aut2exe + "\" " + args);

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = aut2exe;
                psi.Arguments = args;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.WorkingDirectory = outputDir;

                StringBuilder stdoutSb = new StringBuilder();
                StringBuilder stderrSb = new StringBuilder();

                using (Process proc = new Process())
                {
                    proc.StartInfo = psi;
                    proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data != null)
                        {
                            stdoutSb.AppendLine(e.Data);
                        }
                    };
                    proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data != null)
                        {
                            stderrSb.AppendLine(e.Data);
                        }
                    };

                    proc.Start();
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                    proc.WaitForExit();

                    res.exitCode = proc.ExitCode;
                }

                res.stdout = stdoutSb.ToString().Trim();
                res.stderr = stderrSb.ToString().Trim();

                if (!string.IsNullOrEmpty(res.stdout))
                {
                    Emit(log, "stdout: " + res.stdout);
                }
                if (!string.IsNullOrEmpty(res.stderr))
                {
                    Emit(log, "stderr: " + res.stderr);
                }

                if (res.exitCode == 0 && File.Exists(res.outputExePath))
                {
                    FileInfo fi = new FileInfo(res.outputExePath);
                    res.fileSizeBytes = fi.Length;
                    res.success = true;
                    Emit(log, string.Format("SUCCESS: {0} ({1:N0} bytes) in {2}ms", res.outputExePath, res.fileSizeBytes, sw.ElapsedMilliseconds));
                }
                else
                {
                    res.success = false;
                    res.errorMessage = string.Format("Aut2exe exited with code {0}; output exists={1}", res.exitCode, File.Exists(res.outputExePath));
                    Emit(log, "FAILED: " + res.errorMessage);
                }
            }
            catch (Exception ex)
            {
                res.success = false;
                res.errorMessage = ex.Message;
                Emit(log, "EXCEPTION: " + ex.Message);
            }
            finally
            {
                sw.Stop();
                res.durationMs = sw.ElapsedMilliseconds;
                if (!exportAu3 && File.Exists(au3Path))
                {
                    try
                    {
                        File.Delete(au3Path);
                    }
                    catch
                    {
                        // Ignore temp cleanup failures
                    }
                }
            }

            return res;
        }

        private static void Emit(Action<string> log, string msg)
        {
            if (log != null)
            {
                log(msg);
            }
        }
    }
}
