using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Collections.Generic;

namespace CrazyGamesBot
{
    public class BotSettings
    {
        public bool TtsEnabled { get; set; } = true;
        public bool VoiceEnabled { get; set; } = true;
        public int DashboardPort { get; set; } = 5000;
        public List<string> AnnouncementTimes { get; set; } = new() { "09:00" };
        public string AnnouncementMessage { get; set; } = "Good morning! Here is your daily announcement.";
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString)]
        public ulong AnnouncementChannelId { get; set; } = 0;
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString)]
        public ulong ResponseChannelId { get; set; } = 0;
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString)]
        public ulong AdminChannelId { get; set; } = 0;
        public bool SendAnnouncementsToOwnerIfNoChannel { get; set; } = false;
        public string BotSystemPrompt { get; set; } = BotConfig.SystemPrompt;
        public string OwnerAssistantPrompt { get; set; } = "You are Nebula's private assistant for the bot owner. Be practical, direct, and helpful. You may discuss bot administration, planning, coding, and private notes. Keep information from this DM private.";
        public bool EmotionalResponsesEnabled { get; set; } = true;
        public bool AutoMemoryEnabled { get; set; } = true;
        public bool ObsidianMemoryEnabled { get; set; } = false;

        public string ObsidianBaseUrl { get; set; } =
            "https://127.0.0.1:27124";

        public string ObsidianMemoryRoot { get; set; } =
            "NebulaMemory";
        public bool SelfMaintenanceEnabled { get; set; } = false;
        public int SelfMaintenanceIntervalMinutes { get; set; } = 60;
        public string CodeWriterModel { get; set; } = "qwen2.5-coder:3b";
        public string CodeReviewerModel { get; set; } = "codegemma:latest";
        public Dictionary<string, string> ChannelReplyModes { get; set; } = new();
        public bool ModerationSimulationEnabled { get; set; } = false;
        public string OllamaModel { get; set; } = BotConfig.ModelName;
        public string OllamaBaseUrl { get; set; } = BotConfig.OllamaUrl;
        public int OllamaTimeoutSeconds { get; set; } = 90;
        public double OllamaTemperature { get; set; } = 0.3;
        public int OllamaMaxTokens { get; set; } = 100;
        public double OllamaTopP { get; set; } = 0.9;
        public int OllamaMaxRetries { get; set; } = 1;
        public int OllamaKeepAliveMinutes { get; set; } = 30;
        // Set to 0 to keep this bot's model on CPU and avoid saturating the GPU.
        public int OllamaGpuLayers { get; set; } = 0;
        public string DashboardPasswordHash { get; set; } = "";
        public int OllamaRetryBaseDelayMs { get; set; } = 750;
        public bool ModerationEnabled { get; set; } = true;
        public bool AutoDeleteSpam { get; set; } = true;
        public int MaxMessagesPerTenSeconds { get; set; } = 6;
        public List<string> BlockedWords { get; set; } = new();
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString)]
        public ulong ModerationLogChannelId { get; set; } = 0;
        public bool WelcomeEnabled { get; set; } = false;
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString)]
        public ulong WelcomeChannelId { get; set; } = 0;
        public string WelcomeMessage { get; set; } = "Welcome {user} to {server}!";
        public bool GoodbyeEnabled { get; set; } = false;
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString)]
        public ulong GoodbyeChannelId { get; set; } = 0;
        public string GoodbyeMessage { get; set; } = "{user} left {server}.";
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString)]
        public ulong ReactionRoleMessageId { get; set; } = 0;
        public Dictionary<string, ulong> ReactionRoles { get; set; } = new();
    }

    public class BotSettingsManager
    {
        private readonly string _filePath;
        public BotSettings Settings { get; private set; }

        public BotSettingsManager(string filePath)
        {
            _filePath = filePath;
            Settings = LoadSettings();
        }

        private BotSettings LoadSettings()
        {
            try
            {
                if (!File.Exists(_filePath))
                {
                    var initialSettings = new BotSettings();
                    SaveSettings(initialSettings);
                    return initialSettings;
                }

                var json = File.ReadAllText(_filePath);
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var loadedSettings = JsonSerializer.Deserialize<BotSettings>(json, options);
                if (loadedSettings == null)
                {
                    loadedSettings = new BotSettings();
                }

                return loadedSettings;
            }
            catch
            {
                var fallbackSettings = new BotSettings();
                SaveSettings(fallbackSettings);
                return fallbackSettings;
            }
        }

        public void SaveSettings(BotSettings settings)
        {
            Settings = settings;
            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(_filePath, JsonSerializer.Serialize(settings, options));
        }

        public void Update(Action<BotSettings> update)
        {
            update(Settings);
            SaveSettings(Settings);
        }

        public void ReloadSettings()
        {
            Settings = LoadSettings();
        }
    }
}
