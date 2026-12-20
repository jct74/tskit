using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;
using TsSuite.Shared;

namespace TsSuite.Coordinator
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Win32Native.SetProcessDPIAware();

            if (args != null && args.Length >= 1 &&
                string.Equals(args[0], "--dump-id", StringComparison.OrdinalIgnoreCase))
            {
                string outputPath = args.Length >= 2 ? args[1] : null;
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["machine"] = SystemIdentity.GetCurrentIdentity();
                payload["screen"] = SystemIdentity.GetPrimaryScreenInfo();

                string json = JsonHelper.SerializePretty(payload);
                if (!string.IsNullOrEmpty(outputPath))
                {
                    string dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    File.WriteAllText(outputPath, json, new UTF8Encoding(false));
                }
                else
                {
                    Console.OutputEncoding = Encoding.UTF8;
                    Console.WriteLine(json);
                }
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new CoordinatorForm());
        }
    }
}
