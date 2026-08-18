using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CrazyGamesBot
{
    public static class MorseCode
    {
        private static readonly Dictionary<char, string> EncodeMap = new()
        {
            ['A']=".-", ['B']="-...", ['C']="-.-.", ['D']="-..", ['E']=".", ['F']="..-.", ['G']="--.", ['H']="....", ['I']="..", ['J']=".---", ['K']="-.-", ['L']=".-..", ['M']="--", ['N']="-.", ['O']="---", ['P']=".--.", ['Q']="--.-", ['R']=".-.", ['S']="...", ['T']="-", ['U']="..-", ['V']="...-", ['W']=".--", ['X']="-..-", ['Y']="-.--", ['Z']="--..",
            ['0']="-----", ['1']=".----", ['2']="..---", ['3']="...--", ['4']="....-", ['5']=".....", ['6']="-....", ['7']="--...", ['8']="---..", ['9']="----.", ['.']=".-.-.-", [',']="--..--", ['?']="..--..", ['!']="-.-.--", ['/']="-..-.", ['@']=".--.-."
        };
        private static readonly Dictionary<string, char> DecodeMap = EncodeMap.ToDictionary(pair => pair.Value, pair => pair.Key);

        public static string Convert(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "Usage: !morse <text or .- / -...>";
            bool looksLikeMorse = input.All(c => c == '.' || c == '-' || c == '/' || char.IsWhiteSpace(c));
            return looksLikeMorse ? Decode(input) : Encode(input);
        }

        public static string Encode(string input)
        {
            var words = input.ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" / ", words.Select(word => string.Join(" ", word.Select(c => EncodeMap.TryGetValue(c, out var code) ? code : "?"))));
        }

        public static string Decode(string input)
        {
            var words = input.Trim().Split('/', StringSplitOptions.TrimEntries);
            return string.Join(" ", words.Select(word => string.Concat(word.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(code => DecodeMap.TryGetValue(code, out var letter) ? letter : '?'))));
        }

        public static string RandomChallenge(Random random)
        {
            string[] words = { "NEBULA", "DISCORD", "SIGNAL", "ORBIT", "COMET", "COSMOS", "GALAXY", "ROCKET" };
            return words[random.Next(words.Length)];
        }
    }
}
