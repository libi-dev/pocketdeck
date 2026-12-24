using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace PocketDeck
{
    internal sealed class Stub : ITools
    {
        public string Name = "Tiny_API_31";
        public string Second;
        public int Mutations;
        public string Output = "Success";
        public string[] Last;
        public bool Ready = true;
        public string Query(bool emulator, params string[] args)
        {
            if (emulator) return "Tiny_API_31\r\nTiny_API_31\nLarge_API_35\nINFO | unrelated message";
            if (args[0] == "devices")
                return "List of devices attached\nemulator-5554\tdevice\nUSB1\tdevice\n" +
                       (Second == null ? "" : "emulator-5556\tdevice\n");
            if (args[0] != "-s") throw new Exception("Untargeted command.");
            if (args.Last() == "name") return (args[1] == "emulator-5556" ? Second : Name) + "\r\nOK";
            if (args[2] == "shell") return Ready ? "1" : "0";
            Mutations++;
            Last = args;
            return Output;
        }
        public void Launch(string name, int port) { throw new Exception("Unexpected launch."); }
    }

    internal static class Check
    {
        static int count;
        static void That(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            count++;
            Console.WriteLine("PASS  " + label);
        }
        static void Reject<T>(Action run, string label) where T : Exception
        {
            try { run(); }
            catch (T) { That(true, label); return; }
            throw new Exception("Expected rejection for " + label);
        }
        static Android Backend(ITools tools)
        {
            return new Android(tools, text => { }, (device, state) => { });
        }

        public static void Main()
        {
            That(Commands.Quote("") == "\"\"", "Empty argument");
            That(Commands.Quote("a b\\") == "\"a b\\\\\"", "Trailing slash");
            That(Commands.Quote("a\"b") == "\"a\\\"b\"", "Embedded quote");
            That(!Commands.Info(@"C:\tools\demo.exe", "a & b").UseShellExecute, "No shell invocation");
            Reject<ArgumentException>(() => new Phone("../example"), "Reject invalid name");
            Reject<ArgumentException>(() => new LocalSdk("relative"), "Reject relative SDK path");
            That(Android.Serials("emulator-5554 device\nUSB device\nemulator-5556 offline\n10.0.0.2:5555 device")
                .SequenceEqual(new[] { "emulator-5554" }), "Ignore offline, physical and TCP targets");
            That(Android.FreePort(new[] { 5555, 5556 }) == 5558, "Skip occupied port pairs");
            Reject<InvalidOperationException>(() => Android.FreePort(Enumerable.Range(5554,32)), "No available port");

            var stub = new Stub();
            var android = Backend(stub);
            var phones = android.Discover();
            That(phones.Length == 2 && phones[0].Status == "Ready" && phones[1].Status == "Stopped", "Discover by AVD name");
            That(!android.Start(phones[0]), "Keep the running emulator");
            stub.Ready = false;
            That(android.Discover()[0].Status == "Starting", "Distinguish booting from ready");
            stub.Second = stub.Name;
            That(android.Discover()[0].Status == "Ambiguous", "Duplicate live names");
            Reject<InvalidOperationException>(() => android.Start(phones[0]), "Refuse ambiguous identity");
            stub.Second = null;
            stub.Ready = true;
            phones = android.Discover();

            string apk = Path.Combine(Path.GetTempPath(), "example build & " + Guid.NewGuid().ToString("N") + ".apk");
            File.WriteAllText(apk, "Synthetic text fixture");
            try
            {
                stub.Name = "Other";
                Reject<InvalidOperationException>(() => android.Install(phones[0], apk), "Refuse install after serial reuse");
                Reject<InvalidOperationException>(() => android.Stop(phones[0]), "Refuse stop after serial reuse");
                That(stub.Mutations == 0, "No mutation after identity change");
                stub.Name = phones[0].Label;
                android.Install(phones[0], apk);
                That(stub.Last.SequenceEqual(new[] { "-s", "emulator-5554", "install", "-r", apk }), "Explicit install target and full APK path");
                stub.Output = "Failure [INSTALL_FAILED_UPDATE_INCOMPATIBLE]";
                Reject<InvalidOperationException>(() => android.Install(phones[0], apk), "Surface install failure");
                Reject<ArgumentException>(() => new Batch(android).Run(phones, "demo.xapk", CancellationToken.None), "Reject unsupported package");
                Reject<ArgumentException>(() => new Batch(android).Run(new Phone[0], apk, CancellationToken.None), "Reject empty selection");
                Reject<ArgumentException>(() => new Batch(android).Run(new[] { phones[0], phones[0] }, apk, CancellationToken.None), "Reject duplicate selection");

                var queue = new Batch(android);
                var stopped = new List<string>();
                queue.Start = p => p == phones[1];
                queue.Stop = p => stopped.Add(p.Label);
                queue.Install = (p,f) => { if (p == phones[1]) throw new Exception("Fixture failure"); };
                queue.Run(phones, apk, CancellationToken.None);
                That(queue.Installed == 1 && queue.Failed.Single() == phones[1].Label, "Report individual errors");
                That(stopped.SequenceEqual(new[] { phones[1].Label }), "Stop only devices started by the queue, even after an install error");

                queue = new Batch(android);
                queue.Start = p => true;
                queue.Install = (p,f) => { };
                queue.Stop = p => { throw new Exception("Cannot stop"); };
                Reject<InvalidOperationException>(() => queue.Run(phones, apk, CancellationToken.None), "Pause after shutdown failure");
                That(queue.Installed == 1, "No second launch after stop failure");

                using (var cancel = new CancellationTokenSource())
                {
                    queue = new Batch(android);
                    queue.Start = p => true;
                    queue.Install = (p,f) => cancel.Cancel();
                    queue.Stop = p => { };
                    string result = queue.Run(phones, apk, cancel.Token);
                    That(queue.Installed == 1 && result.Contains("cancelled"), "Cancel at a device boundary");
                }
            }
            finally { File.Delete(apk); }

            var sample = Backend(new Sample());
            var list = sample.Discover();
            var one = new Batch(sample);
            one.Run(new[] { list[1] }, Sample.Apk, CancellationToken.None);
            That(sample.Discover()[1].Status == "Ready", "Single install leaves the target open");
            var multi = new Batch(sample);
            multi.Run(list.Take(3).ToArray(), Sample.Apk, CancellationToken.None);
            var final = sample.Discover();
            That(multi.Installed == 3 && final[0].Status == "Ready" && final[1].Status == "Ready" &&
                final[2].Status == "Stopped", "Sequential demo preserves open devices");
            Console.WriteLine("{0} checks passed. No live SDK calls.", count);
        }
    }
}
