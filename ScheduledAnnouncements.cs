using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Discord;
using Discord.WebSocket;

namespace CrazyGamesBot
{
    public class ScheduledAnnouncements
    {
        private readonly DiscordSocketClient _client;
        private readonly BotSettingsManager _settingsManager;
        private readonly MemoryDatabase _db;
        private CancellationTokenSource _cts = new CancellationTokenSource();

        public ScheduledAnnouncements(DiscordSocketClient client, BotSettingsManager settingsManager, MemoryDatabase db)
        {
            _client = client;
            _settingsManager = settingsManager;
            _db = db;
        }

        public void Start()
        {
            _cts.Cancel();
            _cts = new CancellationTokenSource();
            _ = RunAsync(_cts.Token);
        }

        public void Stop()
        {
            _cts.Cancel();
        }

        private async Task RunAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var now = DateTime.Now;
                var settings = _settingsManager.Settings;
                var nextTimes = GetNextScheduledTimes(settings.AnnouncementTimes, now).ToList();
                if (nextTimes.Count == 0)
                {
                    try
                    {
                        await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken);
                    }
                    catch (TaskCanceledException) { return; }
                    continue;
                }

                var next = nextTimes.Min();
                var delay = next - now;
                if (delay < TimeSpan.Zero) delay = TimeSpan.Zero;

                try
                {
                    await Task.Delay(delay, cancellationToken);
                }
                catch (TaskCanceledException)
                {
                    return;
                }

                if (cancellationToken.IsCancellationRequested) break;

                await PostAnnouncementAsync(settings);
            }
        }

        private IEnumerable<DateTime> GetNextScheduledTimes(IEnumerable<string> times, DateTime utcNow)
        {
            foreach (var timeText in times)
            {
                if (TimeSpan.TryParseExact(timeText, "hh\\:mm", CultureInfo.InvariantCulture, out var parsed))
                {
                    var candidate = utcNow.Date + parsed;
                    if (candidate <= utcNow)
                        candidate = candidate.AddDays(1);
                    yield return candidate;
                }
            }
        }

        private async Task PostAnnouncementAsync(BotSettings settings)
        {
            if (settings.AnnouncementChannelId == 0 && !settings.SendAnnouncementsToOwnerIfNoChannel) return;

            IMessageChannel? channel = null;
            if (settings.AnnouncementChannelId != 0)
            {
                channel = _client.GetChannel(settings.AnnouncementChannelId) as IMessageChannel;
            }

            if (channel == null && settings.SendAnnouncementsToOwnerIfNoChannel && BotConfig.OwnerUserId != 0)
            {
                var owner = await _client.GetUserAsync(BotConfig.OwnerUserId);
                if (owner != null)
                {
                    channel = await owner.CreateDMChannelAsync();
                }
            }

            if (channel == null) return;

            try
            {
                await channel.SendMessageAsync(settings.AnnouncementMessage);
                _db.SaveMessage(channel.Id, _client.CurrentUser.Username, _client.CurrentUser.Id, "assistant", settings.AnnouncementMessage);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ERR] Announcement failed: " + ex.Message);
            }
        }
    }
}
