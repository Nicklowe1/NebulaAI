using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Discord.WebSocket;

namespace CrazyGamesBot
{
    public class SelfMaintenanceService : IDisposable
    {
        private readonly DiscordSocketClient _client; private readonly BotSettingsManager _settings; private readonly OllamaClient _writer; private readonly OllamaClient _reviewer; private Timer? _timer; private int _running;
        public SelfMaintenanceService(DiscordSocketClient client, BotSettingsManager settings) { _client = client; _settings = settings; _writer = new OllamaClient(settings.Settings.OllamaBaseUrl, settings.Settings.CodeWriterModel, settings); _reviewer = new OllamaClient(settings.Settings.OllamaBaseUrl, settings.Settings.CodeReviewerModel, settings); }
        public void Start() { _timer?.Dispose(); if (!_settings.Settings.SelfMaintenanceEnabled) return; _timer = new Timer(_ => _ = InspectAsync(), null, TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(Math.Clamp(_settings.Settings.SelfMaintenanceIntervalMinutes, 15, 1440))); }
        private async Task InspectAsync()
        {
            if (Interlocked.Exchange(ref _running, 1) == 1) return;
            try
            {
                var errors = DashboardLogs.GetText().Split('\n').Where(x => x.Contains("[ERR]", StringComparison.OrdinalIgnoreCase) || x.Contains("exception", StringComparison.OrdinalIgnoreCase)).TakeLast(12).ToArray();
                if (errors.Length < 2) return;
                string evidence = string.Join("\n", errors);
                string proposal = await _writer.AskAsync("You are the code-writer role for a local Discord bot. Propose one concise, low-risk fix for these repeated errors. Do not apply it.", evidence);
                if (string.IsNullOrWhiteSpace(proposal)) return;
                string review = await _reviewer.AskAsync("You are an independent code-reviewer. Reply APPROVE or REJECT with one reason for this proposal.\nEvidence:\n" + evidence, proposal);
                var owner = await _client.GetUserAsync(BotConfig.OwnerUserId); if (owner == null) return;
                var dm = await owner.CreateDMChannelAsync(); await dm.SendMessageAsync("Self-maintenance found repeated errors.\n\nWriter:\n" + proposal + "\n\nReviewer:\n" + review);
            }
            catch (Exception ex) { Console.WriteLine("[MAINTENANCE] " + ex.Message); }
            finally { Interlocked.Exchange(ref _running, 0); }
        }
        public void Dispose() => _timer?.Dispose();
    }
}
