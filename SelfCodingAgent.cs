using System;
using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Tasks;

namespace CrazyGamesBot
{
    public class SelfCodingAgent
    {
        private sealed class Draft { public string File { get; set; } = ""; public string Old { get; set; } = ""; public string New { get; set; } = ""; }
        private readonly OllamaClient _coder;
        private readonly SelfProjectEditor _editor = new();
        private readonly ConcurrentDictionary<ulong, Draft> _drafts = new();
        public SelfCodingAgent(BotSettingsManager settings) => _coder = new OllamaClient(settings.Settings.OllamaBaseUrl, "qwen2.5-coder:3b", settings);

        public async Task<string?> TryHandleAsync(ulong userId, string request)
        {
            if (request.Equals("apply it", StringComparison.OrdinalIgnoreCase) || request.Equals("apply", StringComparison.OrdinalIgnoreCase))
            {
                if (!_drafts.TryRemove(userId, out var draft)) return "There is no pending code edit to apply.";
                return _editor.Replace(draft.File + " | " + draft.Old + " | " + draft.New);
            }
            if (!LooksLikeCodeRequest(request)) return null;
            string plan = await _coder.AskAsync("You edit a local C# Discord bot. Return JSON only: {\"file\":\"relative source file\",\"old\":\"exact unique text currently in the file\",\"new\":\"replacement text\"}. Make one small safe edit. Never edit Config.cs, bin, obj, or databases. Available files:\n" + _editor.List(), request);
            try
            {
                int start = plan.IndexOf('{'); int end = plan.LastIndexOf('}');
                if (start < 0 || end <= start) return "qwen-coder did not return a valid edit draft.";
                using var json = JsonDocument.Parse(plan[start..(end + 1)]);
                var root = json.RootElement;
                var draft = new Draft { File = root.GetProperty("file").GetString() ?? "", Old = root.GetProperty("old").GetString() ?? "", New = root.GetProperty("new").GetString() ?? "" };
                if (string.IsNullOrWhiteSpace(draft.File) || string.IsNullOrWhiteSpace(draft.Old)) return "qwen-coder returned an incomplete edit draft.";
                string current = _editor.Read(draft.File);
                if (current.StartsWith("That editable") || !current.Contains(draft.Old, StringComparison.Ordinal)) return "qwen-coder's draft did not match the current file, so nothing was changed.";
                _drafts[userId] = draft;
                return "qwen-coder drafted an edit for " + draft.File + ". Reply `apply it` to make the backed-up change.\n\nOld:\n" + draft.Old + "\n\nNew:\n" + draft.New;
            }
            catch { return "qwen-coder returned an invalid draft, so nothing was changed."; }
        }

        private static bool LooksLikeCodeRequest(string text)
        {
            string lower = text.ToLowerInvariant();
            return lower.Contains("your code") || lower.Contains("the code") || lower.StartsWith("edit ") || lower.StartsWith("fix ") || lower.StartsWith("add ") || lower.StartsWith("change ") || lower.StartsWith("update ");
        }
    }
}
