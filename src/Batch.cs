using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace PocketDeck
{
    internal sealed class Batch
    {
        public readonly List<string> Failed = new List<string>();
        public int Installed;
        internal Func<Phone, bool> Start;
        internal Action<Phone> Stop;
        internal Action<Phone, string> Install;
        internal Action<string> Log;
        readonly Func<string, bool> valid;
        public Batch(Android android)
        {
            valid = android.IsApk;
            Start = android.Start;
            Stop = android.Stop;
            Install = android.Install;
            Log = android.Log;
        }
        public string Run(Phone[] devices, string apk, CancellationToken token)
        {
            if (devices.Length == 0 || devices.Select(x => x.Label).Distinct().Count() != devices.Length) throw new ArgumentException("Select one or more distinct devices.");
            if (!valid(apk))
                throw new ArgumentException("Choose an existing, standalone .apk file.");
            foreach (Phone p in devices)
            {
                if (token.IsCancellationRequested) break;
                bool launched = false;
                try
                {
                    launched = Start(p);
                    Install(p, apk);
                    Installed++;
                    Log(p.Label + "  •  Installed");
                }
                catch (BootFailure) { throw; }
                catch (Exception ex)
                {
                    Failed.Add(p.Label);
                    Log(p.Label + " failed. " + ex.Message);
                }
                finally
                {
                    // Keep phones the user opened before this job running.
                    if (launched && devices.Length > 1)
                    {
                        try { Stop(p); }
                        catch (Exception ex)
                        {
                            Log(p.Label + " could not stop. " + ex.Message);
                            throw new InvalidOperationException("Queue paused. Close " + p.Label + " before continuing.");
                        }
                    }
                }
            }
            return "Installed on " + Installed + " of " + devices.Length + " devices." +
                (Failed.Any() ? " See Activity for errors." : token.IsCancellationRequested ? " Queue cancelled." : "");
        }
    }
}
