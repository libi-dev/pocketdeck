using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using System.Threading;

namespace PocketDeck
{
    internal sealed class Phone
    {
        public readonly string Label;
        public string Serial;
        public string Status = "Stopped";
        public Phone(string name)
        {
            if (!Regex.IsMatch(name, @"\A[A-Za-z0-9_][A-Za-z0-9_.-]*\z"))
                throw new ArgumentException("Unsupported virtual device name.");
            Label = name;
        }
    }

    internal sealed class BootFailure : Exception
    {
        public BootFailure(string text) : base(text) { }
    }

    // These are the only two boundaries between the manager and an external process.
    internal interface ITools
    {
        string Query(bool emulator, params string[] args);
        void Launch(string name, int port);
    }

    internal sealed class LocalSdk : ITools
    {
        readonly string emulator, adb;
        public LocalSdk(string folder)
        {
            if (String.IsNullOrWhiteSpace(folder) || !Regex.IsMatch(folder, @"^[a-zA-Z]:[\\/]"))
                throw new ArgumentException("Select the local root of your trusted SDK installation.");
            string root = Path.GetFullPath(folder);
            emulator = Path.Combine(root, @"emulator\emulator.exe");
            adb = Path.Combine(root, @"platform-tools\adb.exe");
            if (!File.Exists(emulator) || !File.Exists(adb))
                throw new FileNotFoundException("Choose an SDK containing Android Emulator and Platform-Tools.");
            foreach (string env in new[] { "ADB_SERVER_SOCKET", "ANDROID_ADB_SERVER_ADDRESS", "ANDROID_ADB_SERVER_PORT" })
                if (!String.IsNullOrEmpty(Environment.GetEnvironmentVariable(env)))
                    throw new InvalidOperationException("Custom ADB server settings are unsupported. Check " + env + ".");
        }

        public string Query(bool useEmulator, params string[] args)
        {
            int timeout = args.Contains("install") ? 300 : 15;
            return Commands.Run(useEmulator ? emulator : adb, timeout, args).Checked();
        }

        public void Launch(string name, int port)
        {
            var info = Commands.Info(emulator, "-avd", name, "-port", port.ToString());
            using (var process = Process.Start(info))
                if (process == null) throw new InvalidOperationException("Emulator process did not start.");
        }
    }

    internal sealed class Android
    {
        readonly ITools tools;
        public readonly Action<string> Log;
        readonly Action<Phone, string> report;
        public Android(ITools tools, Action<string> log, Action<Phone, string> report)
        {
            this.tools = tools;
            Log = log;
            this.report = report;
        }

        static string[] Lines(string text)
        {
            return text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
        }

        public Phone[] Discover()
        {
            var phones = Lines(tools.Query(true, "-list-avds"))
                .Where(x => Regex.IsMatch(x, @"^[a-zA-Z0-9_][a-zA-Z0-9_.-]*$"))
                .Distinct(StringComparer.OrdinalIgnoreCase).Select(x => new Phone(x)).ToArray();
            var connections = Online();
            foreach (var p in phones) Resolve(p, connections);
            return phones;
        }

        // Ignore USB devices, TCP/IP endpoints and offline transports.
        internal static string[] Serials(string text)
        {
            return Lines(text).Select(x => Regex.Match(x, @"^(emulator-\d+)\s+device(?:\s|$)"))
                .Where(m => m.Success).Select(m => m.Groups[1].Value).Distinct().ToArray();
        }

        string Name(string serial)
        {
            if (String.IsNullOrEmpty(serial) || !Regex.IsMatch(serial, @"\Aemulator-\d+\z"))
                throw new InvalidOperationException("No verified emulator serial.");
            var lines = Lines(tools.Query(false, "-s", serial, "emu", "avd", "name"));
            if (lines.Length < 1 || lines[0] == "KO" || lines[0] == "OK" ||
                lines.Skip(1).Any(line => line != "OK"))
                throw new InvalidOperationException("Could not verify the emulator name for " + serial + ".");
            return lines[0];
        }

        Dictionary<string, string> Online()
        {
            var result = new Dictionary<string, string>();
            foreach (string serial in Serials(tools.Query(false, "devices")))
                result.Add(serial, Name(serial));
            return result;
        }

        void Resolve(Phone p, Dictionary<string, string> online)
        {
            var matches = online.Where(x => x.Value == p.Label).Select(x => x.Key).ToArray();
            p.Serial = matches.Length == 1 ? matches[0] : null;
            p.Status = matches.Length > 1 ? "Ambiguous" : p.Serial == null ? "Stopped" :
                Booted(p) ? "Ready" : "Starting";
        }

        bool Booted(Phone p)
        {
            return tools.Query(false, "-s", p.Serial, "shell", "getprop", "sys.boot_completed").Trim() == "1";
        }

        void CheckIdentity(Phone p)
        {
            if (p.Label != Name(p.Serial))
                throw new InvalidOperationException("Device identity changed. Refresh and check the target.");
        }

        internal static int FreePort(IEnumerable<int> ports)
        {
            var used = new HashSet<int>(ports);
            for (int port = 5554; port <= 5584; port += 2)
                if (!used.Contains(port) && !used.Contains(port + 1)) return port;
            throw new InvalidOperationException("No free emulator port pair. Stop an unused emulator first.");
        }

        public bool Start(Phone p)
        {
            Resolve(p, Online());
            if (p.Status == "Ambiguous") throw new InvalidOperationException("Two emulators have the same name.");
            bool launched = p.Serial == null;
            if (launched)
            {
                int port = tools is Sample ? ((Sample)tools).NextPort() : FreePort(IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(x => x.Port));
                p.Serial = "emulator-" + port;
                Log(p.Label + "  •  Starting " + p.Serial);
                tools.Launch(p.Label, port);
            }
            report(p, "Starting");
            var watch = Stopwatch.StartNew();
            string error = "";
            while (watch.Elapsed.TotalSeconds < 180)
            {
                try
                {
                    if (Serials(tools.Query(false, "devices")).Contains(p.Serial))
                    {
                        CheckIdentity(p);
                        if (Booted(p))
                        {
                            report(p, "Ready");
                            return launched;
                        }
                    }
                }
                catch (Exception ex) { error = ex.Message; }
                Thread.Sleep(1500);
            }
            // No automatic stop when identity or boot status is uncertain.
            throw new BootFailure(p.Label + " did not become ready. Check the emulator before retrying. " + error);
        }

        public bool IsApk(string file)
        {
            if (tools is Sample) return file == Sample.Apk;
            return String.Equals(Path.GetExtension(file), ".apk", StringComparison.OrdinalIgnoreCase) && File.Exists(file);
        }

        public void Install(Phone p, string file)
        {
            string path = tools is Sample ? Sample.Apk : Path.GetFullPath(file);
            if (!(tools is Sample) && !IsApk(path))
                throw new ArgumentException("Select a standalone APK.");
            CheckIdentity(p);
            report(p, "Installing");
            string output = tools.Query(false, "-s", p.Serial, "install", "-r", path);
            if (!Regex.IsMatch(output, @"(?m)^Success\s*$"))
                throw new InvalidOperationException(String.IsNullOrEmpty(output) ? "No install confirmation." : output);
            report(p, "Installed");
        }

        public void Stop(Phone p)
        {
            CheckIdentity(p);
            report(p, "Stopping");
            tools.Query(false, "-s", p.Serial, "emu", "kill");
            for (int i = 0; i < 30; i++)
            {
                var devices = tools.Query(false, "devices");
                if (!Regex.IsMatch(devices, "(?m)^" + Regex.Escape(p.Serial) + @"\s"))
                {
                    Log(p.Label + "  •  Stopped");
                    p.Serial = null;
                    report(p, "Stopped");
                    return;
                }
                Thread.Sleep(1000);
            }
            throw new TimeoutException("Emulator is still connected. Check its window.");
        }
    }
}
