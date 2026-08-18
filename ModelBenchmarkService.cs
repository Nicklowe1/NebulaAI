using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace CrazyGamesBot
{
    public class ModelBenchmarkService
    {
        private readonly BotSettingsManager _settings;
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(120) };
        public ModelBenchmarkService(BotSettingsManager settings) => _settings = settings;

        public async Task<object> RunAsync()
        {
            var setting = _settings.Settings;
            var process = Process.GetProcessesByName("ollama").FirstOrDefault();
            var cpuStart = process?.TotalProcessorTime ?? TimeSpan.Zero;
            var stopwatch = Stopwatch.StartNew();
            try
            {
                var payload = new { model = setting.OllamaModel, stream = false, keep_alive = "30m", messages = new[] { new { role = "user", content = "In one short sentence, explain what a benchmark is." } }, options = new { num_predict = 40, temperature = 0.1, num_gpu = setting.OllamaGpuLayers } };
                using var response = await _http.PostAsJsonAsync(setting.OllamaBaseUrl.TrimEnd('/') + "/api/chat", payload);
                string body = await response.Content.ReadAsStringAsync();
                stopwatch.Stop();
                if (!response.IsSuccessStatusCode) return new { ok = false, error = body, elapsedMs = stopwatch.ElapsedMilliseconds };
                using var json = JsonDocument.Parse(body);
                int tokens = json.RootElement.TryGetProperty("eval_count", out var evalCount) ? evalCount.GetInt32() : 0;
                double tokensPerSecond = json.RootElement.TryGetProperty("eval_duration", out var evalDuration) && evalDuration.GetInt64() > 0 ? tokens / (evalDuration.GetInt64() / 1_000_000_000d) : 0;
                double cpuPercent = 0;
                if (process != null) { process.Refresh(); cpuPercent = Math.Round((process.TotalProcessorTime - cpuStart).TotalMilliseconds / Math.Max(1, stopwatch.ElapsedMilliseconds) / Environment.ProcessorCount * 100, 1); }
                return new { ok = true, model = setting.OllamaModel, elapsedMs = stopwatch.ElapsedMilliseconds, tokens, tokensPerSecond = Math.Round(tokensPerSecond, 1), cpuPercent, memoryMb = process == null ? 0 : Math.Round(process.WorkingSet64 / 1024d / 1024d, 1), gpu = GetGpuUsage() };
            }
            catch (Exception ex) { stopwatch.Stop(); return new { ok = false, error = ex.Message, elapsedMs = stopwatch.ElapsedMilliseconds }; }
        }

        private static string GetGpuUsage()
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo { FileName = "nvidia-smi", Arguments = "--query-gpu=name,utilization.gpu,memory.used,memory.total --format=csv,noheader,nounits", RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true });
                if (process == null || !process.WaitForExit(3000)) return "Unavailable";
                return process.StandardOutput.ReadToEnd().Trim();
            }
            catch { return "Unavailable"; }
        }
    }
}
