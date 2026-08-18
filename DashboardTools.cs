using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace CrazyGamesBot
{
    public static class DashboardLogs
    {
        private static readonly object Sync = new();
        private static readonly Queue<string> Lines = new();
        private const int MaxLines = 400;
        public static void Add(string? line) { if (string.IsNullOrWhiteSpace(line)) return; lock (Sync) { Lines.Enqueue($"[{DateTime.Now:HH:mm:ss}] {line}"); while (Lines.Count > MaxLines) Lines.Dequeue(); } }
        public static string GetText() { lock (Sync) return string.Join(Environment.NewLine, Lines); }
    }

    public sealed class DashboardLogWriter : TextWriter
    {
        private readonly TextWriter _original;
        public DashboardLogWriter(TextWriter original) => _original = original;
        public override Encoding Encoding => _original.Encoding;
        public override void WriteLine(string? value) { _original.WriteLine(value); DashboardLogs.Add(value); }
        public override void Write(char value) => _original.Write(value);
        public override void Write(string? value) => _original.Write(value);
    }

    public class TerminalRequest { public string Command { get; set; } = ""; }
    public class TerminalResult { public string Output { get; set; } = ""; public int ExitCode { get; set; } }

    public static class DashboardTerminal
    {
        public static async Task<TerminalResult> RunAsync(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return new TerminalResult { Output = "Enter a PowerShell command." };
            using var process = new Process { StartInfo = new ProcessStartInfo { FileName = "powershell.exe", Arguments = "-NoProfile -NonInteractive -Command " + command, WorkingDirectory = Directory.GetCurrentDirectory(), RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true } };
            process.Start();
            var outputTask = process.StandardOutput.ReadToEndAsync(); var errorTask = process.StandardError.ReadToEndAsync();
            if (!await Task.Run(() => process.WaitForExit(30000))) { try { process.Kill(entireProcessTree: true); } catch { } return new TerminalResult { Output = "Command timed out after 30 seconds.", ExitCode = -1 }; }
            string output = (await outputTask) + (await errorTask);
            if (output.Length > 16000) output = output[..16000] + "\n…output truncated";
            DashboardLogs.Add("[TERMINAL] " + command);
            return new TerminalResult { Output = output, ExitCode = process.ExitCode };
        }
    }
}
