using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace PocketDeck
{
    internal sealed class CommandResult
    {
        public int Exit;
        public string Output;
        public string Checked()
        {
            if (Exit != 0) throw new InvalidOperationException(
                Output.Length > 0 ? Output : "Command failed with exit code " + Exit + ".");
            return Output;
        }
    }

    internal static class Commands
    {
        // Windows CommandLineToArgvW quoting. Paths may contain spaces and shell metacharacters.
        internal static string Quote(string arg)
        {
            var b = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\') { slashes++; continue; }
                b.Append('\\', c == '"' ? 2 * slashes + 1 : slashes);
                b.Append(c);
                slashes = 0;
            }
            return b.Append('\\', 2 * slashes).Append('"').ToString();
        }
        public static ProcessStartInfo Info(string file, params string[] args)
        {
            return new ProcessStartInfo(file, String.Join(" ", args.Select(Quote))) {
                CreateNoWindow = true, UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(file)
            };
        }
        public static CommandResult Run(string file, int seconds, params string[] args)
        {
            var info = Info(file, args);
            info.RedirectStandardOutput = info.RedirectStandardError = true;
            info.StandardOutputEncoding = info.StandardErrorEncoding = Encoding.UTF8;
            using (var process = Process.Start(info))
            {
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(seconds * 1000))
                {
                    try { process.Kill(); } catch (InvalidOperationException) { }
                    throw new TimeoutException(Path.GetFileName(file) + " did not respond in " + seconds + " seconds.");
                }
                return new CommandResult { Exit = process.ExitCode,
                    Output = (process.ExitCode == 0 ? stdout.Result : stdout.Result + "\n" + stderr.Result).Trim() };
            }
        }
    }

}
