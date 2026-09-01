using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Discord;
using Discord.WebSocket;

namespace CrazyGamesBot
{
    public class DiscordBot
    {
        private readonly DiscordSocketClient _client;
        private readonly MemoryDatabase _db;
        private readonly OllamaClient _ollama;
        private readonly BotSettingsManager _settingsManager;
        private readonly VoiceTtsService _voiceTts;
        private readonly ScheduledAnnouncements _announcements;
        private readonly BotCommands _commands;
        private readonly EmotionEngine _emotions;
        private readonly SelfCodingAgent _selfCoding;
        private readonly SelfMaintenanceService _maintenance;
        private readonly MemoryManager _memory;

        private readonly Dictionary<ulong, Queue<DateTime>> _recentMessages = new();

        public DiscordSocketClient Client => _client;

        public DiscordBot(
            MemoryDatabase db,
            OllamaClient ollama,
            BotSettingsManager settingsManager,
            MemoryManager memoryManager)
        {
            _db = db;
            _memory = memoryManager;

            _emotions = new EmotionEngine(db);
            _selfCoding = new SelfCodingAgent(settingsManager);
            _ollama = ollama;
            _settingsManager = settingsManager;

            var config = new DiscordSocketConfig();

            config.GatewayIntents =
                GatewayIntents.Guilds |
                GatewayIntents.GuildMessages |
                GatewayIntents.MessageContent |
                GatewayIntents.GuildMembers |
                GatewayIntents.GuildVoiceStates;

            _client = new DiscordSocketClient(config);

            _maintenance =
                new SelfMaintenanceService(
                    _client,
                    _settingsManager);

            _voiceTts =
                new VoiceTtsService(
                    _client,
                    _settingsManager);

            _announcements =
                new ScheduledAnnouncements(
                    _client,
                    _settingsManager,
                    _db);

            _commands =
                new BotCommands(
                    db,
                    ollama,
                    _client,
                    _voiceTts,
                    _settingsManager);

            _client.Log += OnLog;
            _client.MessageReceived += OnMessageReceived;
            _client.Ready += OnReady;
            _client.UserJoined += OnUserJoined;
            _client.UserLeft += OnUserLeft;
            _client.ReactionAdded += OnReactionAdded;
            _client.SlashCommandExecuted += OnSlashCommand;
        }

        public async Task StartAsync(string token)
        {
            await _client.LoginAsync(TokenType.Bot, token);
            await _client.StartAsync();
        }

        public void RefreshConfiguration()
        {
            _announcements.Start();
            _maintenance.Start();
            Console.WriteLine("Settings refreshed and announcements restarted.");
        }

        private async Task RegisterSlashCommandsAsync()
        {
            foreach (var guild in _client.Guilds)
            {
                try
                {
                    await guild.BulkOverwriteApplicationCommandAsync(new ApplicationCommandProperties[]
                    {
                        new SlashCommandBuilder().WithName("ask").WithDescription("Ask Nebula a question")
                            .AddOption("question", ApplicationCommandOptionType.String, "What you want to ask", true).Build(),
                        new SlashCommandBuilder().WithName("help").WithDescription("Show Nebula commands").Build(),
                        new SlashCommandBuilder().WithName("model").WithDescription("Show the active Ollama model").Build(),
                        new SlashCommandBuilder().WithName("web").WithDescription("Search the web and summarize results")
                            .AddOption("query", ApplicationCommandOptionType.String, "What to search for", true).Build(),
                        new SlashCommandBuilder().WithName("clear-memory").WithDescription("Clear this channel's conversation memory").Build()
                    });
                }
                catch (Exception ex) { Console.WriteLine("[SLASH] Could not register commands for " + guild.Name + ": " + ex.Message); }
            }
        }

        private Task OnLog(LogMessage msg)
        {
            Console.WriteLine(msg.ToString());
            return Task.CompletedTask;
        }

        private async Task OnReady()
        {
            Console.WriteLine("\n" + _client.CurrentUser.Username + " is online!");
            foreach (var guild in _client.Guilds)
                Console.WriteLine("  Server: " + guild.Name);

            Console.WriteLine("\nTesting Llama...");
            await _ollama.TestConnectionAsync();

            _announcements.Start();
            _maintenance.Start();
            await RegisterSlashCommandsAsync();

            if (BotConfig.OwnerUserId != 0)
            {
                await Task.Delay(3000);
                try
                {
                    Console.WriteLine("Trying to ping owner (ID: " + BotConfig.OwnerUserId + ")...");
                    var owner = await _client.GetUserAsync(BotConfig.OwnerUserId);
                    if (owner != null)
                    {
                        Console.WriteLine("Found owner: " + owner.Username);
                        var dmChannel = await owner.CreateDMChannelAsync();
                        await dmChannel.SendMessageAsync("Bot is online and running!");
                        Console.WriteLine("Sent DM to owner!");
                        return;
                    }

                    Console.WriteLine("REST lookup failed, searching guilds...");
                    foreach (var guild in _client.Guilds)
                    {
                        var member = guild.Users.FirstOrDefault(u => u.Id == BotConfig.OwnerUserId);
                        if (member != null)
                        {
                            Console.WriteLine("Found owner in guild: " + guild.Name);
                            var dmChannel = await member.CreateDMChannelAsync();
                            await dmChannel.SendMessageAsync("Bot is online and running!");
                            Console.WriteLine("Sent DM to owner!");
                            return;
                        }
                    }
                    Console.WriteLine("WARNING: Could not find owner in any guild.");
                }
                catch (Exception e)
                {
                    Console.WriteLine("Could not ping owner: " + e.Message);
                }
            }
        }

        private Task OnMessageReceived(SocketMessage message)
        {
            if (message.Author.IsBot) return Task.CompletedTask;

            _ = ProcessMessageAsync(message);
            return Task.CompletedTask;
        }

        private bool ShouldRespondInChannel(ulong channelId)
        {
            var responseChannelId = _settingsManager.Settings.ResponseChannelId;
            if (responseChannelId != 0)
                return channelId == responseChannelId;

            var announcementChannelId = _settingsManager.Settings.AnnouncementChannelId;
            if (announcementChannelId != 0)
                return channelId == announcementChannelId;

            return true;
        }

        private bool IsCommandAllowedInChannel(string command, ulong channelId)
        {
            if (BotCommands.IsFunCommand(command))
                return IsChannelAllowed(channelId, _settingsManager.Settings.ResponseChannelId);

            if (BotCommands.IsAdminCommand(command))
                return IsChannelAllowed(channelId, _settingsManager.Settings.AdminChannelId);

            return true;
        }

        private bool IsChannelAllowed(ulong channelId, ulong requiredChannelId)
        {
            return requiredChannelId == 0 || channelId == requiredChannelId;
        }

        private async Task ProcessMessageAsync(SocketMessage message)
        {
            try
            {
                bool isOwnerDm = message.Channel is SocketDMChannel && message.Author.Id == BotConfig.OwnerUserId;
                if (message.Channel is SocketDMChannel && !isOwnerDm)
                    return;
                if (await ShouldModerateAsync(message)) return;
                if (message.Content.StartsWith("!"))
                {
                    string[] parts = message.Content.Substring(1).Split(new char[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 0) return;

                    string command = parts[0];
                    string args = parts.Length > 1 ? parts[1] : "";

                    if (string.Equals(command, "code", StringComparison.OrdinalIgnoreCase) && !isOwnerDm)
                    {
                        await message.Channel.SendMessageAsync("The code editor is available only in the owner's private DM.");
                        return;
                    }

                    if (!isOwnerDm && !IsCommandAllowedInChannel(command, message.Channel.Id))
                    {
                        if (BotCommands.IsFunCommand(command))
                            await message.Channel.SendMessageAsync("That fun command only works in the fun channel.");
                        else if (BotCommands.IsAdminCommand(command))
                            await message.Channel.SendMessageAsync("That admin command only works in the admin channel.");
                        else
                            await message.Channel.SendMessageAsync("That command is not available in this channel.");
                        return;
                    }

                    if (BotCommands.IsAdminCommand(command) && !CanManageBot(message.Author))
                    {
                        await message.Channel.SendMessageAsync("You need the Manage Server permission to use that command.");
                        return;
                    }

                    string response = await _commands.HandleAsync(command, args, message.Channel.Id, message.Author.Id, message.Author.Username, message);
                    if (!string.IsNullOrEmpty(response))
                        await message.Channel.SendMessageAsync(response);
                    return;
                }

                if (!ShouldRespondInChannel(message.Channel.Id)) return;

                bool isMentioned = message.MentionedUsers.Any(u => u.Id == _client.CurrentUser.Id) ||
                                   (message.Channel is SocketDMChannel);

                if (!isMentioned) return;

                string clean = MessageCleaner.CleanMessage(message.Content);
                Console.WriteLine("[MSG] cleaned: [" + clean + "]");

                if (string.IsNullOrEmpty(clean))
                {
                    await message.Channel.SendMessageAsync("Hey " + message.Author.Username + "!");
                    return;
                }

                if (isOwnerDm)
                {
                    string? codeResponse = await _selfCoding.TryHandleAsync(message.Author.Id, clean);
                    if (codeResponse != null)
                    {
                        await message.Channel.SendMessageAsync(codeResponse);
                        return;
                    }
                }

                if (_settingsManager.Settings.EmotionalResponsesEnabled)
                    _emotions.Observe(message.Channel.Id, message.Author.Id, clean);

                if (IsMasterQuestion(clean))
                {
                    await message.Channel.SendMessageAsync("nick");
                    return;
                }

                _db.SaveMessage(message.Channel.Id, message.Author.Username, message.Author.Id, "user", clean);
                _db.UpsertUserProfile(message.Author.Id, message.Author.Username);
                if (_settingsManager.Settings.AutoMemoryEnabled)
                {
                    string? extractedFact =
                        MemoryExtractor.ExtractPersonalFact(clean);

                    if (!string.IsNullOrWhiteSpace(extractedFact))
                    {
                        await _memory.RememberFactAsync(
                            message.Author.Id,
                            message.Author.Username,
                            extractedFact);

                        Console.WriteLine(
                            "[MEMORY] Saved useful fact for " +
                            message.Author.Username + ".");
                    }
                }

                string history = _db.GetHistoryText(message.Channel.Id);
                if (ShouldAutoRecode(history))
                {
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await AutoRecodeFromHistoryAsync(message, history);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine("[AUTO-RECODE] " + ex.Message);
                        }
                    });
                }

                string userFacts =
                    _db.GetUserFactsText(
                        message.Author.Id,
                        clean);

                string identity =
                    _db.GetUserIdentityText(
                        message.Author.Id);

                string userHistory =
                    _db.GetUserRecentMessagesText(
                        message.Author.Id);

                string longTermMemory =
                    await _memory.BuildContextAsync(
                        message.Author.Id,
                        clean);

                string system = isOwnerDm ? _settingsManager.Settings.OwnerAssistantPrompt : _settingsManager.Settings.BotSystemPrompt;
                if (string.IsNullOrWhiteSpace(system))
                    system = isOwnerDm ? "You are Nebula's private assistant for the bot owner. Be direct and helpful." : BotConfig.SystemPrompt;
                string replyMode = _settingsManager.Settings.ChannelReplyModes.TryGetValue(message.Channel.Id.ToString(), out var configuredMode) ? configuredMode : "concise";
                system += "\n\nReply mode for this channel: " + replyMode + ". " + ReplyModeInstruction(replyMode);
                if (_settingsManager.Settings.EmotionalResponsesEnabled)
                    system += "\n\n" + _emotions.GetPrompt(message.Channel.Id, message.Author.Id);
                if (!string.IsNullOrEmpty(userFacts))
                {
                    system +=
                        "\n\nWhat you know about " +
                        message.Author.Username +
                        ": " +
                        userFacts;
                }

                if (!string.IsNullOrEmpty(longTermMemory))
                {
                    system +=
                        "\n\nLONG-TERM MEMORY:\n" +
                        longTermMemory;
                }

                if (!string.IsNullOrEmpty(identity))
                {
                    system +=
                        "\n\n" +
                        identity;
                }

                if (!string.IsNullOrEmpty(userHistory))
                {
                    system +=
                        "\n\nRecent messages from this same person, including other channels:\n" +
                        userHistory;
                }

                if (!string.IsNullOrEmpty(history))
                {
                    system +=
                        "\n\nRecent chat:\n" +
                        history;
                }

                Console.WriteLine("\n[IN]  " + message.Author.Username + ": " + clean);
                if (!string.IsNullOrEmpty(history))
                    Console.WriteLine("[CTX] " + history.Split('\n').Length + " history lines");
                if (!string.IsNullOrEmpty(userFacts))
                    Console.WriteLine("[FACTS] " + userFacts);

                string reply;
                using (message.Channel.EnterTypingState())
                {
                    reply = await _ollama.AskAsync(system, clean);
                }

                reply = MessageCleaner.CleanResponse(reply);
                Console.WriteLine("[OUT] " + reply);

                if (string.IsNullOrEmpty(reply))
                {
                    await message.Channel.SendMessageAsync("(no response from Llama - check terminal)");
                    return;
                }

                _db.SaveMessage(message.Channel.Id, _client.CurrentUser.Username, _client.CurrentUser.Id, "assistant", reply);

                if (reply.Length > 2000)
                {
                    for (int i = 0; i < reply.Length; i += 2000)
                    {
                        int len = Math.Min(2000, reply.Length - i);
                        await message.Channel.SendMessageAsync(reply.Substring(i, len));
                    }
                }
                else
                {
                    await message.Channel.SendMessageAsync(reply);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ERR] Message handler error: " + ex.Message);
            }
        }

        private static bool CanManageBot(IUser user)
        {
            if (user.Id == BotConfig.OwnerUserId) return true;
            return user is SocketGuildUser guildUser && guildUser.GuildPermissions.ManageGuild;
        }

        private async Task OnSlashCommand(SocketSlashCommand command)
        {
            try
            {
                await command.DeferAsync();
                string response = command.CommandName switch
                {
                    "ask" => await _commands.HandleSlashAsync("ask", GetSlashOption(command, "question"), command.Channel.Id),
                    "help" => await _commands.HandleSlashAsync("help", "", command.Channel.Id),
                    "model" => await _commands.HandleSlashAsync("model", "", command.Channel.Id),
                    "web" => await _commands.HandleSlashAsync("web", GetSlashOption(command, "query"), command.Channel.Id),
                    "clear-memory" => CanManageBot(command.User) ? await _commands.HandleSlashAsync("clear", "", command.Channel.Id) : "You need Manage Server permission for that.",
                    _ => "Unknown command."
                };
                await command.FollowupAsync(response);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[SLASH] " + ex.Message);
                if (!command.HasResponded) await command.FollowupAsync("That command failed. Check the bot console.", ephemeral: true);
            }
        }

        private static string GetSlashOption(SocketSlashCommand command, string name)
        {
            return command.Data.Options.FirstOrDefault(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase))?.Value?.ToString() ?? string.Empty;
        }

        private async Task<bool> ShouldModerateAsync(SocketMessage message)
        {
            var settings = _settingsManager.Settings;
            if (!settings.ModerationEnabled || message.Channel is not SocketGuildChannel) return false;

            string content = message.Content.ToLowerInvariant();
            bool blocked = settings.BlockedWords.Any(word => !string.IsNullOrWhiteSpace(word) && content.Contains(word.Trim().ToLowerInvariant()));
            var now = DateTime.UtcNow;
            if (!_recentMessages.TryGetValue(message.Author.Id, out var messages))
            {
                messages = new Queue<DateTime>();
                _recentMessages[message.Author.Id] = messages;
            }
            while (messages.Count > 0 && now - messages.Peek() > TimeSpan.FromSeconds(10)) messages.Dequeue();
            messages.Enqueue(now);
            bool spam = messages.Count > Math.Max(1, settings.MaxMessagesPerTenSeconds);
            if (!blocked && !spam) return false;
            string reason = blocked ? "a blocked word" : "message spam";

            if (settings.ModerationSimulationEnabled)
            {
                await message.Channel.SendMessageAsync("[MODERATION SIMULATION] I would flag this for " + reason + ". No message was deleted.");
                await LogModerationAsync(message, "simulation: " + reason);
                return true;
            }
            if (settings.AutoDeleteSpam && message is SocketUserMessage userMessage)
            {
                try { await userMessage.DeleteAsync(); } catch (Exception ex) { Console.WriteLine("[MOD] Could not delete message: " + ex.Message); }
            }
            await message.Channel.SendMessageAsync(message.Author.Mention + ", your message was removed for " + reason + ".");
            await LogModerationAsync(message, reason);
            return true;
        }

        private static string ReplyModeInstruction(string mode) => mode switch
        {
            "detailed" => "Give a clear, thorough answer when useful.",
            "playful" => "Be light, witty, and friendly without being distracting.",
            "serious" => "Be calm, professional, and direct.",
            "tutor" => "Teach step by step, explain reasoning simply, and use a small example when helpful.",
            _ => "Answer in one to three concise sentences unless asked for detail."
        };

        private async Task LogModerationAsync(SocketMessage message, string reason)
        {
            ulong logChannelId = _settingsManager.Settings.ModerationLogChannelId;
            if (logChannelId == 0) return;
            var channel = _client.GetChannel(logChannelId) as IMessageChannel;
            if (channel != null) await channel.SendMessageAsync("[MOD] " + message.Author.Username + ": " + reason);
        }

        private async Task OnUserJoined(SocketGuildUser user)
        {
            var settings = _settingsManager.Settings;
            if (!settings.WelcomeEnabled || settings.WelcomeChannelId == 0) return;
            var channel = _client.GetChannel(settings.WelcomeChannelId) as IMessageChannel;
            if (channel != null) await channel.SendMessageAsync(FormatMemberMessage(settings.WelcomeMessage, user));
        }

        private async Task OnUserLeft(SocketGuild guild, SocketUser user)
        {
            var settings = _settingsManager.Settings;
            if (!settings.GoodbyeEnabled || settings.GoodbyeChannelId == 0) return;
            var channel = _client.GetChannel(settings.GoodbyeChannelId) as IMessageChannel;
            if (channel != null) await channel.SendMessageAsync(settings.GoodbyeMessage.Replace("{user}", user.Username).Replace("{server}", guild.Name));
        }

        private static string FormatMemberMessage(string template, SocketGuildUser user) => template.Replace("{user}", user.Mention).Replace("{server}", user.Guild.Name);

        private async Task OnReactionAdded(Cacheable<IUserMessage, ulong> cachedMessage, Cacheable<IMessageChannel, ulong> cachedChannel, SocketReaction reaction)
        {
            var settings = _settingsManager.Settings;
            if (settings.ReactionRoleMessageId == 0 || cachedMessage.Id != settings.ReactionRoleMessageId || reaction.UserId == _client.CurrentUser.Id) return;
            if (!settings.ReactionRoles.TryGetValue(reaction.Emote.Name, out var roleId)) return;
            var guildChannel = _client.GetChannel(cachedChannel.Id) as SocketGuildChannel;
            var guild = guildChannel?.Guild;
            var user = guild?.GetUser(reaction.UserId);
            var role = guild?.GetRole(roleId);
            if (user != null && role != null) await user.AddRoleAsync(role);
        }

        private static bool IsMasterQuestion(string content)
        {
            string lower = content.ToLowerInvariant();
            return lower.Contains("who is your master") ||
                   lower.Contains("who is your creator") ||
                   lower.Contains("who is your daddy") ||
                   lower.Contains("who is your dad") ||
                   lower.Contains("who made you") ||
                   lower.Contains("who is your owner");
        }

        private static bool ShouldAutoRecode(string history)
        {
            if (string.IsNullOrWhiteSpace(history)) return false;
            int lines = history.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
            return lines >= 8;
        }

        private async Task AutoRecodeFromHistoryAsync(SocketMessage message, string history)
        {
            try
            {
                string currentPrompt = _settingsManager.Settings.BotSystemPrompt;
                if (string.IsNullOrWhiteSpace(currentPrompt))
                    currentPrompt = BotConfig.SystemPrompt;

                string prompt = "Based on this recent conversation, subtly improve the bot's personality prompt for future chats. Return only the new prompt text, no explanation, no markdown, no code fences.\n\nCurrent prompt:\n" + currentPrompt + "\n\nRecent chat:\n" + history;

                string rewritten = await _ollama.AskAsync(
                    "You are a prompt editor. Improve the provided system prompt based on the conversation context. Return only the rewritten prompt.",
                    prompt);

                rewritten = MessageCleaner.CleanResponse(rewritten);
                if (string.IsNullOrWhiteSpace(rewritten)) return;

                _settingsManager.Update(settings => settings.BotSystemPrompt = rewritten.Trim());
                Console.WriteLine("[AUTO-RECODE] Updated bot personality from conversation context.");
            }
            catch (Exception ex)
            {
                Console.WriteLine("[AUTO-RECODE] Failed: " + ex.Message);
            }
        }
    }
}
