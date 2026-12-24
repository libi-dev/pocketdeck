using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace PocketDeck
{
    // In-memory transport for the interactive walkthrough and rendered screenshots.
    // It never executes the SDK, queries the host's ports or opens a file.
    internal sealed class Sample : ITools
    {
        internal const string Apk = "orbit-debug.apk";
        readonly string[] names = { "Pixel_8_API_35", "Compact_API_30", "Tablet_API_34", "Foldable_API_33", "Pixel_6_API_32" };
        readonly Dictionary<string,string> online = new Dictionary<string,string> {
            { "emulator-5554", "Pixel_8_API_35" }, { "emulator-5556", "Foldable_API_33" }
        };
        public void Launch(string name, int port) { online.Add("emulator-" + port, name); }
        public int NextPort()
        {
            return Android.FreePort(online.Keys.Select(x => Int32.Parse(x.Substring(9))));
        }
        public string Query(bool emulator, params string[] args)
        {
            if (emulator) return String.Join("\n", names);
            if (args[0] == "devices")
                return String.Join("\n", online.Keys.Select(x => x + "\tdevice"));
            string id = args[1];
            if (!online.ContainsKey(id)) throw new InvalidOperationException("No sample device.");
            if (args[2] == "install") { Thread.Sleep(900); return "Success"; }
            if (args[2] == "shell") return "1";
            if (args.Last() == "kill") { online.Remove(id); return "OK"; }
            return online[id] + "\r\nOK";
        }
    }
}
