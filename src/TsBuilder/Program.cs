using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;
using TsSuite.Shared;

namespace TsSuite.Builder
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Win32Native.SetProcessDPIAware();

            if (args != null && args.Length >= 3 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                string tsinfoPath = args[1];
                string outDir = args[2];
                string logFile = args.Length >= 4 ? args[3] : Path.Combine(outDir, "selftest_result.txt");
                return RunSelfTest(tsinfoPath, outDir, logFile);
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string initialPath = (args != null && args.Length > 0) ? args[0] : null;
            Application.Run(new BuilderForm(initialPath));
            return 0;
        }

        private static int RunSelfTest(string tsinfoPath, string outDir, string logFile)
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("=== TS Builder Self-Test ===");
            report.AppendLine("Timestamp: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            report.AppendLine("tsinfoPath: " + tsinfoPath);
            report.AppendLine("outDir: " + outDir);
            report.AppendLine("logFile: " + logFile);
            report.AppendLine();

            bool allOk = false;
            try
            {
                Directory.CreateDirectory(outDir);

                string json = File.ReadAllText(tsinfoPath, Encoding.UTF8);
                TsInfo info = JsonHelper.Deserialize<TsInfo>(json);
                if (info == null)
                {
                    throw new InvalidOperationException("Failed to deserialize tsinfo JSON.");
                }

                TsProject project = TsProject.CreateDefault(outDir);
                BuilderForm.ImportTsInfoIntoProject(project, info);

                MachineIdentity current = SystemIdentity.GetCurrentIdentity();
                DeviceRow row = BuilderForm.AddMachineIfMissing(project, current);
                if (row != null)
                {
                    row.enabled = true;
                    row.SetValue("username", "test_user_01");
                    row.SetValue("password", "P@ss!+#^{}99");
                    row.SetValue("shortwait", "1.5");
                    row.SetValue("prepasswait", "1");
                }

                project.build.outputDir = outDir;
                project.build.buildRelease = true;
                project.build.buildDebug = true;
                project.build.exportAu3 = true;

                string projPath = Path.Combine(outDir, "selftest.tsproj");
                File.WriteAllText(projPath, JsonHelper.SerializePretty(project), new UTF8Encoding(false));
                report.AppendLine("Saved project: " + projPath);

                string csvPath = Path.Combine(outDir, "devices.csv");
                BuilderForm.ExportCsv(project, csvPath);
                report.AppendLine("Exported CSV: " + csvPath);
                report.AppendLine();

                List<BuildResult> results = AutoItCompiler.Compile(project, delegate(string msg)
                {
                    report.AppendLine("[LOG] " + msg);
                });

                report.AppendLine();
                report.AppendLine("=== Build Results ===");
                allOk = results.Count > 0;
                for (int i = 0; i < results.Count; i++)
                {
                    BuildResult r = results[i];
                    if (!r.success) allOk = false;
                    report.AppendLine(string.Format(
                        "Target: {0} | isDebug={1} | success={2} | exitCode={3} | durationMs={4} | sizeBytes={5}",
                        r.name, r.isDebug, r.success, r.exitCode, r.durationMs, r.fileSizeBytes));
                    report.AppendLine("  au3Path: " + (r.au3Path ?? ""));
                    report.AppendLine("  outputExePath: " + (r.outputExePath ?? ""));
                    if (!string.IsNullOrEmpty(r.stdout))
                    {
                        report.AppendLine("  stdout: " + r.stdout);
                    }
                    if (!string.IsNullOrEmpty(r.stderr))
                    {
                        report.AppendLine("  stderr: " + r.stderr);
                    }
                    if (!string.IsNullOrEmpty(r.errorMessage))
                    {
                        report.AppendLine("  errorMessage: " + r.errorMessage);
                    }
                }
            }
            catch (Exception ex)
            {
                allOk = false;
                report.AppendLine("SELF-TEST EXCEPTION: " + ex.ToString());
            }

            report.AppendLine();
            report.AppendLine("OVERALL: " + (allOk ? "PASS" : "FAIL"));

            try
            {
                string logDir = Path.GetDirectoryName(logFile);
                if (!string.IsNullOrEmpty(logDir))
                {
                    Directory.CreateDirectory(logDir);
                }
                File.WriteAllText(logFile, report.ToString(), new UTF8Encoding(false));
            }
            catch
            {
                // Ignore log write failure on exit
            }

            return allOk ? 0 : 1;
        }
    }
}
