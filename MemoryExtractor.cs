using System;
using System.Text.RegularExpressions;

namespace CrazyGamesBot
{
    public static class MemoryExtractor
    {
        public static string? ExtractPersonalFact(string message)
        {
            string text = message.Trim();
            foreach (string pattern in new[]
            {
                @"^my name is (?<fact>[\w -]{2,40})[.!]?$",
                @"^i live in (?<fact>[\w ,'-]{2,80})[.!]?$",
                @"^i(?: really)? like (?<fact>[\w ,'-]{2,100})[.!]?$",
                @"^my favou?rite (?<fact>[\w ,'-]{2,100}) is (?<value>[\w ,'-]{2,100})[.!]?$",
                @"^i am (?<fact>\d{1,3} years old)[.!]?$"
            })
            {
                var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
                if (!match.Success) continue;
                if (match.Groups["value"].Success) return "Favourite " + match.Groups["fact"].Value.Trim() + ": " + match.Groups["value"].Value.Trim();
                string fact = match.Groups["fact"].Value.Trim();
                if (text.StartsWith("I live", StringComparison.OrdinalIgnoreCase)) return "Lives in " + fact;
                if (text.StartsWith("I like", StringComparison.OrdinalIgnoreCase)) return "Likes " + fact;
                if (text.StartsWith("My name", StringComparison.OrdinalIgnoreCase)) return "Name is " + fact;
                return fact;
            }
            return null;
        }
    }
}
