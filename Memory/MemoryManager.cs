using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CrazyGamesBot
{
    public sealed class MemoryManager
    {
        private readonly MemoryDatabase _db;
        private readonly ObsidianMemoryStore? _obsidian;

        public MemoryManager(
            MemoryDatabase db,
            ObsidianMemoryStore? obsidian)
        {
            _db = db;
            _obsidian = obsidian;
        }

        public async Task RememberFactAsync(
            ulong userId,
            string userName,
            string fact,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(fact))
                return;

            // Keep the existing SQLite memory.
            _db.SaveUserFact(
                userId,
                userName,
                fact);

            if (_obsidian == null)
                return;

            var memory = new MemoryItem
            {
                UserId = userId,
                UserName = userName,
                Content = fact.Trim(),
                Type = GuessType(fact),
                Importance = GuessImportance(fact),
                Confidence = 0.95,
                CreatedUtc = DateTime.UtcNow
            };

            bool saved =
                await _obsidian.SaveUserMemoryAsync(
                    memory,
                    cancellationToken);

            if (saved)
            {
                Console.WriteLine(
                    "[MEMORY] Obsidian memory saved for " +
                    userName +
                    ": " +
                    fact);
            }
        }

        public async Task<string> BuildContextAsync(
            ulong userId,
            string query,
            CancellationToken cancellationToken = default)
        {
            var sections =
                new List<string>();

            // Existing SQLite facts.
            string sqliteFacts =
                _db.GetUserFactsText(
                    userId,
                    query);

            if (!string.IsNullOrWhiteSpace(sqliteFacts))
            {
                sections.Add(
                    "Known facts:\n" +
                    sqliteFacts);
            }

            if (_obsidian != null)
            {
                string obsidianMemory =
                    await _obsidian.GetUserMemoryAsync(
                        userId,
                        cancellationToken);

                if (!string.IsNullOrWhiteSpace(
                        obsidianMemory))
                {
                    sections.Add(
                        "Long-term memory:\n" +
                        Limit(
                            obsidianMemory,
                            5000));
                }

                string searchResults =
                    await _obsidian.SearchAsync(
                        query,
                        cancellationToken);

                if (!string.IsNullOrWhiteSpace(
                        searchResults))
                {
                    sections.Add(
                        "Related long-term memory:\n" +
                        Limit(
                            searchResults,
                            3000));
                }
            }

            return string.Join(
                "\n\n",
                sections);
        }

        private static string GuessType(string fact)
        {
            string text =
                fact.ToLowerInvariant();

            if (text.StartsWith("likes "))
                return "preference";

            if (text.StartsWith("favourite "))
                return "preference";

            if (text.Contains("working on"))
                return "project";

            if (text.Contains("project"))
                return "project";

            if (text.Contains("met "))
                return "relationship";

            return "fact";
        }

        private static double GuessImportance(string fact)
        {
            string text =
                fact.ToLowerInvariant();

            if (text.StartsWith("name is "))
                return 1.0;

            if (text.StartsWith("lives in "))
                return 0.9;

            if (text.Contains("project"))
                return 0.8;

            if (text.StartsWith("likes "))
                return 0.6;

            if (text.StartsWith("favourite "))
                return 0.6;

            return 0.5;
        }

        private static string Limit(
            string text,
            int maxCharacters)
        {
            if (text.Length <= maxCharacters)
                return text;

            return text[..maxCharacters] +
                   "\n[long-term memory truncated]";
        }
    }
}