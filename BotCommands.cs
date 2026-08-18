using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Discord.WebSocket;

namespace CrazyGamesBot
{
    public class BotCommands
    {
        private static readonly HashSet<string> AdminCommands = new(StringComparer.OrdinalIgnoreCase)
        {
            "clear", "clearall", "status", "help", "help_bot", "ping", "stats", "uptime", "model",
            "recode", "selfrecode", "history", "remember", "memory", "forgetme", "forget", "myid", "userid",
            "userids", "useridlist", "channels", "dashboard", "tts", "speak", "ask", "poll", "remind",
            "modon", "modoff", "modsimulate", "mode", "blockword", "unblockword", "welcome", "goodbye", "reactionrole", "image", "web", "morse", "morselearn", "morsecheck", "code"
        };

        private static readonly HashSet<string> FunCommands = new(StringComparer.OrdinalIgnoreCase)
        {
            "8ball", "roll", "coinflip", "flip", "choose", "topic", "joke", "roast", "compliment",
            "wouldyourather", "wyr", "morse"
        };

        private readonly MemoryDatabase _db;
        private readonly OllamaClient _ollama;
        private readonly DiscordSocketClient _client;
        private readonly VoiceTtsService _voiceTts;
        private readonly BotSettingsManager _settingsManager;
        private readonly Random _rng = new Random();
        private readonly WebSearchClient _webSearch = new WebSearchClient();
        private readonly Dictionary<ulong, string> _morseChallenges = new();
        private readonly SelfProjectEditor _projectEditor = new();

        public BotCommands(MemoryDatabase db, OllamaClient ollama, DiscordSocketClient client, VoiceTtsService voiceTts, BotSettingsManager settingsManager)
        {
            _db = db;
            _ollama = ollama;
            _client = client;
            _voiceTts = voiceTts;
            _settingsManager = settingsManager;
        }

        public async Task<string> HandleAsync(string command, string args, ulong channelId, ulong userId, string userName, SocketMessage message)
        {
            string cmd = command.ToLower();

            if (cmd == "clear") return ClearChannel(channelId);
            if (cmd == "clearall") return ClearAll();
            if (cmd == "status") return await GetStatus();
            if (cmd == "help" || cmd == "help_bot") return GetHelp();
            if (cmd == "ping") return GetPing();
            if (cmd == "stats") return GetStats(channelId);
            if (cmd == "uptime") return "Bot has been running for " + _db.GetUptimeString();
            if (cmd == "model") return "Running " + GetConfiguredOllamaModel() + " via Ollama at " + GetConfiguredOllamaUrl();
            if (cmd == "setmodel") return SetModel(args);
            if (cmd == "models") return await ListModelsAsync();
            if (cmd == "recode" || cmd == "selfrecode") return await RecodeSelfAsync(args, userName);
            if (cmd == "history") return GetHistory(channelId);
            if (cmd == "remember") return RememberFact(userId, userName, args);
            if (cmd == "memory") return ShowMemory(userId, userName);
            if (cmd == "forgetme") return ForgetMe(userId, userName);
            if (cmd == "forget") return ForgetFact(userId, args);
            if (cmd == "myid" || cmd == "userid") return GetMyId(userId, userName);
            if (cmd == "userids" || cmd == "useridlist") return GetUserIds(channelId);
            if (cmd == "channels") return GetChannelCount();
            if (cmd == "dashboard") return GetDashboardUrl();
            if (cmd == "tts" || cmd == "speak") return await SpeakAsync(message, args);
            if (cmd == "ask") return await AskAssistant(args);
            if (cmd == "poll") return CreatePoll(args);
            if (cmd == "remind") return await CreateReminderAsync(message, args);
            if (cmd == "modon") return SetModeration(true);
            if (cmd == "modoff") return SetModeration(false);
            if (cmd == "modsimulate") return SetModerationSimulation(args);
            if (cmd == "mode") return SetReplyMode(channelId, args);
            if (cmd == "blockword") return AddBlockedWord(args);
            if (cmd == "unblockword") return RemoveBlockedWord(args);
            if (cmd == "welcome") return SetWelcome(args);
            if (cmd == "goodbye") return SetGoodbye(args);
            if (cmd == "reactionrole") return SetReactionRole(args);
            if (cmd == "image") return await CreateImagePromptAsync(args);
            if (cmd == "web") return await SearchWebAsync(args);
            if (cmd == "morse") return TranslateMorse(args);
            if (cmd == "morselearn") return StartMorseLesson(userId);
            if (cmd == "morsecheck") return CheckMorseAnswer(userId, args);
            if (cmd == "code") return userId == BotConfig.OwnerUserId ? EditCode(args) : "This command is owner-only.";

            // Fun commands
            if (cmd == "8ball") return EightBall();
            if (cmd == "roll") return RollDice(args);
            if (cmd == "coinflip" || cmd == "flip") return CoinFlip();
            if (cmd == "choose") return Choose(args);
            if (cmd == "topic") return RandomTopic();
            if (cmd == "joke") return await AskLlama("Tell me a short, clean, funny joke. Just the joke, nothing else.");
            if (cmd == "roast") return await AskLlama("Roast " + (string.IsNullOrWhiteSpace(args) ? userName : args) + " in one sentence. Keep it funny not mean.");
            if (cmd == "compliment") return await AskLlama("Give " + (string.IsNullOrWhiteSpace(args) ? userName : args) + " a genuine but funny compliment in one sentence.");
            if (cmd == "wouldyourather" || cmd == "wyr") return WouldYouRather();
            if (cmd == "morse") return MorseCode.Convert(args);

            return "";
        }

        private string EditCode(string args)
        {
            var parts = args.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "Code editor: !code list, !code read <file>, or !code replace <file> | <exact old text> | <new text>";
            return parts[0].ToLowerInvariant() switch
            {
                "list" => _projectEditor.List(),
                "read" => parts.Length > 1 ? _projectEditor.Read(parts[1]) : "Usage: !code read <file>",
                "replace" => parts.Length > 1 ? _projectEditor.Replace(parts[1]) : "Usage: !code replace <file> | <exact old text> | <new text>",
                _ => "Code editor: !code list, !code read <file>, or !code replace <file> | <exact old text> | <new text>"
            };
        }

        public Task<string> HandleSlashAsync(string command, string args, ulong channelId)
        {
            return command switch
            {
                "ask" => AskAssistant(args),
                "help" => Task.FromResult(GetHelp()),
                "model" => Task.FromResult("Running " + GetConfiguredOllamaModel() + " via Ollama at " + GetConfiguredOllamaUrl()),
                "clear" => Task.FromResult(ClearChannel(channelId)),
                _ => Task.FromResult("Unknown command.")
            };
        }

        public static bool IsAdminCommand(string command)
        {
            return AdminCommands.Contains(command);
        }

        public static bool IsFunCommand(string command)
        {
            return FunCommands.Contains(command);
        }

        private async Task<string> SpeakAsync(SocketMessage message, string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return "Use `!tts <text>` to have me speak in your current voice channel.";

            if (message.Author is not SocketGuildUser guildUser)
                return "I can only speak in voice channels on a server.";

            var voiceChannel = guildUser.VoiceChannel;
            if (voiceChannel == null)
                return "Join a voice channel first, then use `!tts <text>`.";

            await _voiceTts.JoinAndSpeakAsync(guildUser.Guild.Id, voiceChannel.Id, text);
            return "Spoken in voice channel.";
        }

        private async Task<string> AskAssistant(string prompt)
        {
            if (string.IsNullOrWhiteSpace(prompt)) return "Usage: !ask <question>";
            string system = string.IsNullOrWhiteSpace(_settingsManager.Settings.BotSystemPrompt) ? BotConfig.SystemPrompt : _settingsManager.Settings.BotSystemPrompt;
            string reply = await _ollama.AskAsync(system, prompt);
            return string.IsNullOrWhiteSpace(reply) ? "Ollama did not return a response." : MessageCleaner.CleanResponse(reply);
        }

        private string CreatePoll(string args)
        {
            var options = args.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (options.Length < 3) return "Usage: !poll Question | option one | option two (up to 9 options)";
            if (options.Length > 10) return "A poll can have up to 9 options.";
            var lines = new List<string> { "**POLL: " + options[0] + "**" };
            for (int i = 1; i < options.Length; i++) lines.Add((i) + ". " + options[i]);
            return string.Join("\n", lines) + "\nReply with the option number to vote.";
        }

        private Task<string> CreateReminderAsync(SocketMessage message, string args)
        {
            var pieces = args.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (pieces.Length < 2 || !int.TryParse(pieces[0], out int minutes) || minutes < 1 || minutes > 10080)
                return Task.FromResult("Usage: !remind <minutes> <message> (1 to 10080 minutes)");
            _ = Task.Run(async () =>
            {
                await Task.Delay(TimeSpan.FromMinutes(minutes));
                await message.Channel.SendMessageAsync(message.Author.Mention + " reminder: " + pieces[1]);
            });
            return Task.FromResult("Okay, I'll remind you in " + minutes + " minute(s).");
        }

        private string SetModeration(bool enabled)
        {
            _settingsManager.Update(s => s.ModerationEnabled = enabled);
            return "Moderation is now " + (enabled ? "enabled" : "disabled") + ".";
        }

        private string SetModerationSimulation(string value)
        {
            bool enabled = !value.Equals("off", StringComparison.OrdinalIgnoreCase);
            _settingsManager.Update(s => s.ModerationSimulationEnabled = enabled);
            return "Moderation simulation is " + (enabled ? "enabled. Rule hits will be reported but not deleted." : "disabled.");
        }

        private string SetReplyMode(ulong channelId, string mode)
        {
            mode = mode.Trim().ToLowerInvariant();
            if (mode is not ("concise" or "detailed" or "playful" or "serious" or "tutor")) return "Usage: !mode concise, detailed, playful, serious, or tutor";
            _settingsManager.Update(s => s.ChannelReplyModes[channelId.ToString()] = mode);
            return "Reply mode set to " + mode + " for this channel.";
        }

        private string AddBlockedWord(string word)
        {
            word = word.Trim();
            if (string.IsNullOrWhiteSpace(word)) return "Usage: !blockword <word or phrase>";
            _settingsManager.Update(s => { if (!s.BlockedWords.Contains(word, StringComparer.OrdinalIgnoreCase)) s.BlockedWords.Add(word); });
            return "Blocked word added.";
        }

        private string RemoveBlockedWord(string word)
        {
            word = word.Trim();
            _settingsManager.Update(s => s.BlockedWords.RemoveAll(x => x.Equals(word, StringComparison.OrdinalIgnoreCase)));
            return "Blocked word removed.";
        }

        private string SetWelcome(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "Usage: !welcome <message>. Use {user} and {server} as placeholders.";
            _settingsManager.Update(s => { s.WelcomeEnabled = true; s.WelcomeMessage = text; });
            return "Welcome message saved. Set its channel ID in the dashboard.";
        }

        private string SetGoodbye(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "Usage: !goodbye <message>. Use {user} and {server} as placeholders.";
            _settingsManager.Update(s => { s.GoodbyeEnabled = true; s.GoodbyeMessage = text; });
            return "Goodbye message saved. Set its channel ID in the dashboard.";
        }

        private string SetReactionRole(string args)
        {
            var parts = args.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2 || !ulong.TryParse(parts[1], out var roleId)) return "Usage: !reactionrole <emoji> <role-id>. Set the message ID in the dashboard.";
            _settingsManager.Update(s => s.ReactionRoles[parts[0]] = roleId);
            return "Reaction role saved for " + parts[0] + ".";
        }

        private async Task<string> CreateImagePromptAsync(string idea)
        {
            if (string.IsNullOrWhiteSpace(idea)) return "Usage: !image <what you want to create>";
            string prompt = await _ollama.AskAsync("You write concise prompts for local Stable Diffusion or ComfyUI image models. Return only the image prompt.", idea);
            return string.IsNullOrWhiteSpace(prompt) ? "Ollama could not write an image prompt." : "Local image prompt:\n" + MessageCleaner.CleanResponse(prompt) + "\n\nPaste it into your local image generator (such as ComfyUI).";
        }

        private async Task<string> SearchWebAsync(string query)
        {
            string results = await _webSearch.SearchAsync(query);
            if (results.StartsWith("Web search is unavailable") || results == "No web results found.") return results;
            string answer = await _ollama.AskAsync("Answer the user's question using only the search results below. Be concise. Include the source URLs at the end. If results are insufficient, say so.\n\nSearch results:\n" + results, query);
            return string.IsNullOrWhiteSpace(answer) ? results : MessageCleaner.CleanResponse(answer);
        }

        private static string TranslateMorse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "Usage: !morse <text> or !morse .- -... -.-.  (/ separates words)";
            bool isMorse = text.All(c => c is '.' or '-' or '/' or ' ');
            return isMorse ? MorseCode.Decode(text) : MorseCode.Encode(text);
        }

        private string StartMorseLesson(ulong userId)
        {
            string word = MorseCode.RandomChallenge(_rng);
            _morseChallenges[userId] = word;
            return "Morse lesson: decode this and reply with `!morsecheck <answer>`\n`" + MorseCode.Encode(word) + "`";
        }

        private string CheckMorseAnswer(ulong userId, string answer)
        {
            if (!_morseChallenges.TryGetValue(userId, out var expected)) return "Start a lesson first with `!morselearn`.";
            if (string.Equals(answer.Trim(), expected, StringComparison.OrdinalIgnoreCase)) { _morseChallenges.Remove(userId); return "Correct! nice work. Use `!morselearn` for another one."; }
            return "Not quite. Try again, or use `!morse " + MorseCode.Encode(expected) + "` to reveal it.";
        }

        private string GetDashboardUrl()
        {
            return "Dashboard available at http://localhost:" + _settingsManager.Settings.DashboardPort + "/";
        }

        private string ClearChannel(ulong channelId)
        {
            _db.ClearChannel(channelId);
            return "Memory cleared for this channel!";
        }

        private string ClearAll() { _db.ClearAll(); return "ALL memory wiped!"; }

        private async Task<string> GetStatus()
        {
            bool ok = await _ollama.TestConnectionAsync();
            long count = _db.GetMessageCount();
            long facts = _db.GetFactCount();
            if (ok) return "Online! Llama working. " + count + " messages, " + facts + " facts stored.";
            return "Llama not responding - make sure Ollama is running!";
        }

        private string GetPing()
        {
            int latency = (int)_client.Latency;
            if (latency < 0) return "Still connecting...";
            return "Pong! " + latency + "ms";
        }

        private string GetConfiguredOllamaModel()
        {
            return string.IsNullOrWhiteSpace(_settingsManager.Settings.OllamaModel) ? BotConfig.ModelName : _settingsManager.Settings.OllamaModel;
        }

        private string GetConfiguredOllamaUrl()
        {
            return string.IsNullOrWhiteSpace(_settingsManager.Settings.OllamaBaseUrl) ? BotConfig.OllamaUrl : _settingsManager.Settings.OllamaBaseUrl;
        }

        private string SetModel(string modelName)
        {
            if (string.IsNullOrWhiteSpace(modelName))
                return "Usage: !setmodel <model-name>";

            _settingsManager.Update(settings => settings.OllamaModel = modelName.Trim());
            return "Ollama model set to: " + modelName.Trim();
        }

        private async Task<string> ListModelsAsync()
        {
            return await _ollama.ListModelsAsync();
        }

        private string GetStats(ulong channelId)
        {
            return "**Bot Stats**\n" +
                   "Messages stored: " + _db.GetMessageCount() + "\n" +
                   "Facts stored: " + _db.GetFactCount() + "\n" +
                   "This channel: " + _db.GetChannelMessageCount(channelId) + " messages\n" +
                   "Uptime: " + _db.GetUptimeString() + "\n" +
                   "Model: " + GetConfiguredOllamaModel() + "\n" +
                   "Servers: " + _client.Guilds.Count;
        }

        private string GetHistory(ulong channelId)
        {
            string history = _db.GetHistoryText(channelId);
            if (string.IsNullOrEmpty(history)) return "No history in this channel yet.";
            return "Recent chat:\n" + history;
        }

        private string RememberFact(ulong userId, string userName, string fact)
        {
            if (string.IsNullOrWhiteSpace(fact)) return "Tell me what to remember! Example: !remember I like pizza";
            _db.SaveUserFact(userId, userName, fact.Trim());
            return "Got it! I'll remember that about you.";
        }

        private string ShowMemory(ulong userId, string userName)
        {
            var facts = _db.GetUserFacts(userId);
            if (facts.Count == 0) return "I don't have any stored facts about you yet. Use !remember <something> to tell me things.";
            string result = "What I know about " + userName + ":\n";
            int i = 1;
            foreach (var f in facts) { result += i + ". " + f + "\n"; i++; }
            return result;
        }

        private string ForgetMe(ulong userId, string userName)
        {
            _db.ClearUserFacts(userId);
            return "I've forgotten everything I knew about you.";
        }

        private string ForgetFact(ulong userId, string search)
        {
            if (string.IsNullOrWhiteSpace(search)) return "Usage: !forget <memory word or phrase>";
            int removed = _db.ForgetMatchingFact(userId, search);
            return removed == 0 ? "I couldn't find a matching memory." : "Forgot " + removed + " matching memory" + (removed == 1 ? "." : "ies.");
        }

        private string GetMyId(ulong userId, string userName)
        {
            return userName + "'s ID: " + userId;
        }

        private string GetUserIds(ulong channelId)
        {
            var ids = _db.GetUserIdsForChannel(channelId);
            if (ids.Count == 0) return "No user IDs recorded in this channel yet.";
            return "User IDs in this channel:\n" + string.Join("\n", ids.Select(id => id.ToString()));
        }

        private string GetChannelCount() { return "I'm in " + _client.Guilds.Count + " server(s)."; }

        private string EightBall()
        {
            string[] answers = {
                "yep, definitely", "no doubt about it", "absolutely yes",
                "nah", "not looking good", "my sources say no",
                "maybe, who knows", "ask again later", "I wouldn't count on it",
                "100%", "zero chance", "the universe says yes"
            };
            return answers[_rng.Next(answers.Length)];
        }

        private string RollDice(string args)
        {
            int sides = 6;
            int count = 1;
            if (!string.IsNullOrWhiteSpace(args))
            {
                var parts = args.ToLower().Split('d');
                if (parts.Length == 2 && int.TryParse(parts[0], out int n) && int.TryParse(parts[1], out int s))
                {
                    count = Math.Max(1, Math.Min(20, n));
                    sides = Math.Max(2, Math.Min(1000, s));
                }
                else if (int.TryParse(args, out int single)) sides = Math.Max(2, Math.Min(1000, single));
            }
            var rolls = new int[count];
            int total = 0;
            for (int i = 0; i < count; i++) { rolls[i] = _rng.Next(1, sides + 1); total += rolls[i]; }
            if (count == 1) return "Rolled a d" + sides + ": " + rolls[0];
            return "Rolled " + count + "d" + sides + ": [" + string.Join(", ", rolls) + "] = " + total;
        }

        private string CoinFlip()
        {
            return _rng.Next(2) == 0 ? "Heads!" : "Tails!";
        }

        private string Choose(string args)
        {
            if (string.IsNullOrWhiteSpace(args)) return "Give me options to choose from! Example: !choose pizza tacos burgers";
            var options = args.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (options.Length < 2) options = args.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (options.Length < 2) return "I need at least 2 options!";
            var choice = options[_rng.Next(options.Length)].Trim();
            return "I pick: " + choice;
        }

        private string RandomTopic()
        {
            string[] topics = {
                "What's the weirdest food combo you actually enjoy?",
                "If you could have any superpower but only for 10 minutes, what would it be?",
                "What's a movie everyone loves that you think is overrated?",
                "If animals could talk, which species would be the rudest?",
                "What's the most useless skill you have?",
                "If you had to eat one meal forever, what would it be?",
                "What's the worst advice you've ever gotten?",
                "If you could teleport anywhere right now, where would you go?"
            };
            return "Conversation starter: " + topics[_rng.Next(topics.Length)];
        }

        private string WouldYouRather()
        {
            string[] options = {
                "Would you rather always be 10 minutes late or 20 minutes early to everything?",
                "Would you rather have unlimited pizza for life or unlimited tacos for life?",
                "Would you rather be able to fly or be invisible?",
                "Would you rather never use social media again or never watch TV again?",
                "Would you rather have the ability to talk to animals or speak every language?",
                "Would you rather always have to sing instead of talk or dance everywhere you go?",
                "Would you rather live without music or live without movies?",
                "Would you rather be the funniest person in the room or the smartest?"
            };
            return options[_rng.Next(options.Length)];
        }

        private async Task<string> RecodeSelfAsync(string request, string userName)
        {
            if (string.IsNullOrWhiteSpace(request))
                return "Tell me what to change. Example: !recode make yourself shorter and more sarcastic";

            string currentPrompt = _settingsManager.Settings.BotSystemPrompt;
            if (string.IsNullOrWhiteSpace(currentPrompt))
                currentPrompt = BotConfig.SystemPrompt;

            string prompt = "Rewrite this bot personality prompt so it better matches the request. Return only the new prompt text, no explanation, no markdown, no code fences.\n\nCurrent prompt:\n" + currentPrompt + "\n\nRequested change:\n" + request;

            string rewritten = await _ollama.AskAsync(
                "You are a prompt editor. Rewrite the provided system prompt clearly and compactly. Return only the rewritten prompt.",
                prompt);

            rewritten = MessageCleaner.CleanResponse(rewritten);
            if (string.IsNullOrWhiteSpace(rewritten))
                return "I couldn't rewrite myself right now. Try again in a moment.";

            _settingsManager.Update(settings => settings.BotSystemPrompt = rewritten.Trim());
            return "I rewrote my own instructions. I'll use the new version from now on.";
        }

        private async Task<string> AskLlama(string prompt)
        {
            string result = await _ollama.AskAsync("You are a funny Discord bot. Reply in one short sentence. No @ symbols. No markdown.", prompt);
            result = MessageCleaner.CleanResponse(result);
            if (string.IsNullOrEmpty(result)) return "Llama is asleep right now";
            return result;
        }

        private string GetHelp()
        {
            return "**Commands:**\n" +
                   "`@bot <message>` - Chat with me\n" +
                   "`!tts <text>` - Join your voice channel and speak the text aloud\n" +
                   "`!ask <question>` - Ask Ollama without mentioning the bot\n" +
                   "`!image <idea>` - Create a prompt for a local image model\n" +
                   "`!web <search terms>` - Search the web and summarize results\n" +
                   "`!morse <text or dots/dashes>` - Translate Morse code\n" +
                   "`!morselearn` - Start a Morse-code practice question\n" +
                   "`!poll Question | A | B` - Create a poll\n" +
                   "`!remind <minutes> <message>` - Set a reminder while the bot is online\n" +
                   "`!dashboard` - Get the dashboard URL\n\n" +
                   "**Memory:**\n" +
                   "`!remember <text>` - Store a fact about yourself\n" +
                   "`!memory` - Show what I know about you\n" +
                   "`!forgetme` - Clear your stored facts\n" +
                   "`!forget <word>` - Forget a specific memory\n" +
                   "`!myid` - Show your Discord user ID\n" +
                   "`!userids` - List the user IDs seen in this channel\n" +
                   "`!history` - Show recent chat in this channel\n\n" +
                   "**Fun:**\n" +
                   "`!8ball` - Magic 8 ball\n" +
                   "`!roll` or `!roll 2d6` - Roll dice\n" +
                   "`!flip` - Coin flip\n" +
                   "`!choose <a> <b> <c>` - Pick from options\n" +
                   "`!topic` - Random conversation starter\n" +
                   "`!wyr` - Would you rather\n" +
                   "`!morse <text or code>` - Encode or decode Morse code\n" +
                   "`!joke` - AI tells a joke\n" +
                   "`!roast <name>` - AI roasts someone\n" +
                   "`!compliment <name>` - AI compliments someone\n\n" +
                   "**Bot:**\n" +
                   "`!status` - Check if Llama is working\n" +
                   "`!stats` - Bot statistics\n" +
                   "`!ping` - Latency check\n" +
                   "`!uptime` - How long I've been running\n" +
                   "`!model` - Which AI model I'm using\n" +
                   "`!setmodel <name>` - Switch the active Ollama model\n" +
                   "`!models` - List Ollama models available on the server\n" +
                   "`!recode <change>` - Rewrite my own active personality prompt\n" +
                   "`!clear` - Clear this channel's memory\n" +
                   "`!clearall` - Wipe ALL memory\n" +
                   "`!modon` / `!modoff` - Toggle moderation\n" +
                   "`!blockword <word>` - Block a word or phrase\n" +
                   "`!unblockword <word>` - Remove a blocked word\n" +
                   "`!welcome <message>` / `!goodbye <message>` - Configure member messages\n" +
                   "`!reactionrole <emoji> <role-id>` - Assign a role on reaction\n" +
                   "`!help` - This message";
        }
    }
}
