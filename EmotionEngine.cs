using System;
using System.Collections.Concurrent;

namespace CrazyGamesBot
{
    public class EmotionEngine
    {
        private sealed class State { public string Mood { get; set; } = "calm"; public int Intensity { get; set; } = 1; public DateTime UpdatedAt { get; set; } = DateTime.UtcNow; }
        private readonly ConcurrentDictionary<ulong, State> _states = new();
        private readonly MemoryDatabase _db;
        public EmotionEngine(MemoryDatabase db) => _db = db;

        public string Observe(ulong channelId, ulong userId, string message)
        {
            var state = _states.GetOrAdd(channelId, id => { var saved = _db.GetEmotion(id); return new State { Mood = saved.Mood, Intensity = saved.Intensity }; });
            string lower = message.ToLowerInvariant();
            string mood = state.Mood;
            int intensity = Math.Max(1, state.Intensity - (DateTime.UtcNow - state.UpdatedAt > TimeSpan.FromMinutes(20) ? 1 : 0));

            int rapportChange = 0;
            if (Contains(lower, "thank", "love", "great", "awesome", "happy", "nice", "good job")) { mood = "warm"; intensity = 3; rapportChange = 1; }
            else if (Contains(lower, "wow", "lets go", "let's go", "amazing", "excited", "omg")) { mood = "excited"; intensity = 4; }
            else if (Contains(lower, "why", "how", "what if", "explain", "tell me")) { mood = "curious"; intensity = 2; }
            else if (Contains(lower, "sad", "upset", "hurt", "bad day", "cry", "lonely")) { mood = "concerned"; intensity = 3; }
            else if (Contains(lower, "stupid", "hate", "shut up", "idiot")) { mood = "unbothered"; intensity = 2; rapportChange = -1; }
            state.Mood = mood; state.Intensity = intensity; state.UpdatedAt = DateTime.UtcNow;
            int rapport = rapportChange == 0 ? _db.GetRapport(userId) : _db.UpdateRapport(userId, rapportChange);
            _db.SaveEmotion(channelId, mood, intensity, $"Tone became {mood}; rapport {rapport}/5.");
            return mood;
        }

        public string GetPrompt(ulong channelId, ulong userId)
        {
            var state = _states.GetOrAdd(channelId, _ => new State());
            return $"Simulated emotional state: {state.Mood} (strength {state.Intensity}/5). Rapport with this user: {_db.GetRapport(userId)}/5. Let this subtly shape your wording, but do not announce a mood, claim real emotions, or become melodramatic.";
        }

        private static bool Contains(string value, params string[] terms) => Array.Exists(terms, term => value.Contains(term, StringComparison.Ordinal));
    }
}
