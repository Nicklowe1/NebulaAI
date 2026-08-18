using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CrazyGamesBot
{
    public static class MessageCleaner
    {
        public static string CleanMessage(string text)
        {
            text = Regex.Replace(text, @"<@!?[0-9]+>", "");
            text = Regex.Replace(text, @"<#[0-9]+>", "");
            text = Regex.Replace(text, @"<@&[0-9]+>", "");
            var lines = text.Split('\n').Where(l => !l.TrimStart().StartsWith('>'));
            text = string.Join(" ", lines);
            return Regex.Replace(text, @"\s+", " ").Trim();
        }

        public static string CleanResponse(string text)
        {
            text = Regex.Replace(text, @"<@!?[0-9]+>", "");
            text = Regex.Replace(text, "@everyone", "", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "@here", "", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"@+\S*", "");
            return Regex.Replace(text, @"\s+", " ").Trim();
        }
    }
}