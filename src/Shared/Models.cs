using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TsSuite.Shared
{
    public class MachineIdentity
    {
        public string hostname { get; set; }
        public List<string> macs { get; set; }
        public string smbiosUuid { get; set; }

        public MachineIdentity()
        {
            hostname = "";
            macs = new List<string>();
            smbiosUuid = "";
        }
    }

    public class ScreenInfo
    {
        public int width { get; set; }
        public int height { get; set; }

        public ScreenInfo()
        {
            width = 0;
            height = 0;
        }
    }

    public class TsStep
    {
        public int index { get; set; }
        public string type { get; set; }
        public int deltaMs { get; set; }
        public int elapsedMs { get; set; }
        public int x { get; set; }
        public int y { get; set; }
        public string button { get; set; }
        public string windowTitle { get; set; }
        public string windowExe { get; set; }
        public int waitTimeoutMs { get; set; }
        public bool maximizeWindow { get; set; }
        public string launchTarget { get; set; }
        public string token { get; set; }
        public string mappedColumn { get; set; }
        public string keyExpr { get; set; }
        public int sleepMs { get; set; }
        public string sleepColumn { get; set; }
        public string note { get; set; }

        public TsStep()
        {
            type = "click";
            button = "left";
            windowTitle = "";
            windowExe = "";
            waitTimeoutMs = 30000;
            maximizeWindow = false;
            launchTarget = "";
            token = "";
            mappedColumn = "";
            keyExpr = "";
            sleepMs = 2000;
            sleepColumn = "";
            note = "";
        }

        public TsStep Clone()
        {
            TsStep copy = new TsStep();
            copy.index = index;
            copy.type = type;
            copy.deltaMs = deltaMs;
            copy.elapsedMs = elapsedMs;
            copy.x = x;
            copy.y = y;
            copy.button = button;
            copy.windowTitle = windowTitle;
            copy.windowExe = windowExe;
            copy.waitTimeoutMs = waitTimeoutMs;
            copy.maximizeWindow = maximizeWindow;
            copy.launchTarget = launchTarget;
            copy.token = token;
            copy.mappedColumn = mappedColumn;
            copy.keyExpr = keyExpr;
            copy.sleepMs = sleepMs;
            copy.sleepColumn = sleepColumn;
            copy.note = note;
            return copy;
        }

        public string Describe()
        {
            string t = type == null ? "" : type.ToLowerInvariant();
            if (t == "click")
            {
                return string.Format("{0} click ({1}, {2})", string.IsNullOrEmpty(button) ? "left" : button, x, y);
            }
            if (t == "launch")
            {
                return string.Format("Launch: {0}", launchTarget ?? "");
            }
            if (t == "win_wait_activate")
            {
                string target = !string.IsNullOrEmpty(windowTitle) ? windowTitle : (windowExe ?? "");
                return string.Format("Wait/Focus: {0} ({1}ms){2}", target, waitTimeoutMs, maximizeWindow ? " [MAX]" : "");
            }
            if (t == "sleep")
            {
                if (!string.IsNullOrEmpty(sleepColumn))
                {
                    return string.Format("Sleep: {{{0}}}s (fallback {1}ms)", sleepColumn, sleepMs);
                }
                return string.Format("Sleep: {0}ms", sleepMs);
            }
            if (t == "placeholder")
            {
                string col = !string.IsNullOrEmpty(mappedColumn) ? mappedColumn : "(unmapped)";
                return string.Format("{0} -> [{1}]", token ?? "", col);
            }
            if (t == "keyevent")
            {
                return string.Format("{0} -> Send(\"{1}\")", token ?? "", keyExpr ?? "{ENTER}");
            }
            return t;
        }
    }

    public class TsInfo
    {
        public string schemaVersion { get; set; }
        public string gameName { get; set; }
        public string capturedAt { get; set; }
        public MachineIdentity machine { get; set; }
        public ScreenInfo screen { get; set; }
        public List<string> launches { get; set; }
        public Dictionary<string, string> gameUris { get; set; }
        public List<TsStep> steps { get; set; }

        public TsInfo()
        {
            schemaVersion = "1.0";
            gameName = "";
            capturedAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss");
            machine = new MachineIdentity();
            screen = new ScreenInfo();
            launches = new List<string>();
            gameUris = new Dictionary<string, string>();
            steps = new List<TsStep>();
        }
    }

    public class ColumnDef
    {
        public string key { get; set; }
        public string headerName { get; set; }

        public ColumnDef()
        {
            key = "";
            headerName = "";
        }

        public ColumnDef(string k, string h)
        {
            key = k;
            headerName = h;
        }
    }

    public class DeviceRow
    {
        public string id { get; set; }
        public bool enabled { get; set; }
        public Dictionary<string, string> values { get; set; }

        public DeviceRow()
        {
            id = Guid.NewGuid().ToString("N").Substring(0, 8);
            enabled = true;
            values = new Dictionary<string, string>();
        }

        public string GetValue(string key)
        {
            if (values == null || string.IsNullOrEmpty(key))
            {
                return "";
            }
            string val;
            if (values.TryGetValue(key, out val))
            {
                return val ?? "";
            }
            foreach (KeyValuePair<string, string> kv in values)
            {
                if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return kv.Value ?? "";
                }
            }
            return "";
        }

        public void SetValue(string key, string val)
        {
            if (values == null)
            {
                values = new Dictionary<string, string>();
            }
            values[key] = val ?? "";
        }
    }

    public class PreflightSettings
    {
        public string skipLoginIfProcessRunning { get; set; }
        public string skipLoginLaunchTarget { get; set; }
        public string closeProcesses { get; set; }
        public bool blockInputDuringRun { get; set; }

        public PreflightSettings()
        {
            skipLoginIfProcessRunning = "";
            skipLoginLaunchTarget = "";
            closeProcesses = "";
            blockInputDuringRun = false;
        }
    }

    public class BuildSettings
    {
        public string aut2exePath { get; set; }
        public string outputDir { get; set; }
        public string architecture { get; set; }
        public int compression { get; set; }
        public bool buildRelease { get; set; }
        public bool buildDebug { get; set; }
        public bool exportAu3 { get; set; }
        public string abortHotkey { get; set; }

        public BuildSettings()
        {
            aut2exePath = @"C:\Program Files (x86)\AutoIt3\Aut2Exe\Aut2exe.exe";
            outputDir = "";
            architecture = "x64";
            compression = 2;
            buildRelease = true;
            buildDebug = true;
            exportAu3 = true;
            abortHotkey = "{PAUSE}";
        }
    }

    public class TsProject
    {
        public string schemaVersion { get; set; }
        public string gameName { get; set; }
        public ScreenInfo screen { get; set; }
        public List<string> launches { get; set; }
        public Dictionary<string, string> gameUris { get; set; }
        public List<TsStep> steps { get; set; }
        public List<ColumnDef> columns { get; set; }
        public List<DeviceRow> rows { get; set; }
        public PreflightSettings preflight { get; set; }
        public BuildSettings build { get; set; }

        public TsProject()
        {
            schemaVersion = "1.0";
            gameName = "MyGame";
            screen = new ScreenInfo();
            launches = new List<string>();
            gameUris = new Dictionary<string, string>();
            steps = new List<TsStep>();
            columns = new List<ColumnDef>();
            rows = new List<DeviceRow>();
            preflight = new PreflightSettings();
            build = new BuildSettings();
        }

        public static TsProject CreateDefault(string baseDir)
        {
            TsProject p = new TsProject();
            p.gameName = "MyGame";
            p.columns.Add(new ColumnDef("hostname", "Hostname"));
            p.columns.Add(new ColumnDef("mac", "MAC Address(es)"));
            p.columns.Add(new ColumnDef("smbios_uuid", "SMBIOS UUID"));
            p.columns.Add(new ColumnDef("username", "Username"));
            p.columns.Add(new ColumnDef("password", "Password"));
            p.columns.Add(new ColumnDef("shortwait", "Short Wait (s)"));
            p.columns.Add(new ColumnDef("prepasswait", "Pre-Pass Wait (s)"));

            string autoItX86 = @"C:\Program Files (x86)\AutoIt3\Aut2Exe\Aut2exe.exe";
            string autoItX64 = @"C:\Program Files (x86)\AutoIt3\Aut2Exe\Aut2exe_x64.exe";
            string autoItProg = @"C:\Program Files\AutoIt3\Aut2Exe\Aut2exe.exe";

            if (File.Exists(autoItX86))
            {
                p.build.aut2exePath = autoItX86;
            }
            else if (File.Exists(autoItX64))
            {
                p.build.aut2exePath = autoItX64;
            }
            else if (File.Exists(autoItProg))
            {
                p.build.aut2exePath = autoItProg;
            }

            if (!string.IsNullOrEmpty(baseDir))
            {
                p.build.outputDir = Path.Combine(baseDir, "games");
            }
            else
            {
                p.build.outputDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "games");
            }

            return p;
        }

        public static string Slugify(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "game";
            }
            StringBuilder sb = new StringBuilder();
            bool prevDash = false;
            for (int i = 0; i < name.Length; i++)
            {
                char c = char.ToLowerInvariant(name[i]);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    sb.Append(c);
                    prevDash = false;
                }
                else if ((c == ' ' || c == '-' || c == '_') && !prevDash && sb.Length > 0)
                {
                    sb.Append('-');
                    prevDash = true;
                }
            }
            string result = sb.ToString().Trim('-');
            return string.IsNullOrEmpty(result) ? "game" : result;
        }

        public void ReindexSteps()
        {
            if (steps == null)
            {
                return;
            }
            for (int i = 0; i < steps.Count; i++)
            {
                steps[i].index = i;
            }
        }
    }
}
