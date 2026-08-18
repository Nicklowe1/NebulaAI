using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace CrazyGamesBot
{
    public class MemoryDatabase
    {
        private SqliteConnection _db;
        public DateTime StartTime { get; } = DateTime.UtcNow;

        public MemoryDatabase(string dbPath)
        {
            _db = new SqliteConnection("Data Source=" + dbPath);
            _db.Open();
            InitDb();
        }

        private void InitDb()
        {
        using (var cmd = _db.CreateCommand())
        {
            cmd.CommandText =
                "CREATE TABLE IF NOT EXISTS channel_emotions (" +
                "channel_id INTEGER PRIMARY KEY, " +
                "mood TEXT, " +
                "intensity INTEGER, " +
                "updated_at REAL);";
            cmd.ExecuteNonQuery();

            cmd.CommandText =
                "CREATE TABLE IF NOT EXISTS user_rapport (" +
                "user_id INTEGER PRIMARY KEY, " +
                "rapport INTEGER, " +
                "updated_at REAL);";
            cmd.ExecuteNonQuery();

            cmd.CommandText =
                "CREATE TABLE IF NOT EXISTS emotion_journal (" +
                "id INTEGER PRIMARY KEY AUTOINCREMENT, " +
                "channel_id INTEGER, " +
                "event_text TEXT, " +
                "timestamp REAL);";
            cmd.ExecuteNonQuery();
        }

            // Migration: add author_id column if missing (old databases)
            try
            {
                using (var cmd = _db.CreateCommand())
                {
                    cmd.CommandText = "ALTER TABLE messages ADD COLUMN author_id INTEGER DEFAULT 0";
                    cmd.ExecuteNonQuery();
                }
            }
            catch { /* column already exists, ignore */ }

            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "CREATE TABLE IF NOT EXISTS user_facts (" +
                    "id INTEGER PRIMARY KEY AUTOINCREMENT, " +
                    "user_id INTEGER, " +
                    "user_name TEXT, " +
                    "fact TEXT, " +
                    "timestamp REAL" +
                    ");";
                cmd.ExecuteNonQuery();
            }

            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM messages WHERE content LIKE '%@@@%'";
                int deleted = cmd.ExecuteNonQuery();
                if (deleted > 0)
                    Console.WriteLine("Removed " + deleted + " spam messages");
            }

            Console.WriteLine("Database ready");
        }

        public void SaveMessage(ulong channelId, string authorName, ulong authorId, string role, string content)
        {
            if (string.IsNullOrWhiteSpace(content)) return;

            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "INSERT INTO messages (channel_id, author_name, author_id, role, content, timestamp) " +
                    "VALUES ($ch, $name, $id, $role, $content, $ts)";
                cmd.Parameters.AddWithValue("$ch", (long)channelId);
                cmd.Parameters.AddWithValue("$name", authorName);
                cmd.Parameters.AddWithValue("$id", (long)authorId);
                cmd.Parameters.AddWithValue("$role", role);
                cmd.Parameters.AddWithValue("$content", content);
                cmd.Parameters.AddWithValue("$ts", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                cmd.ExecuteNonQuery();
            }
        }

        public void UpsertUserProfile(ulong userId, string userName)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "CREATE TABLE IF NOT EXISTS user_profiles (user_id INTEGER PRIMARY KEY, user_name TEXT, first_seen REAL, last_seen REAL, message_count INTEGER DEFAULT 0); INSERT INTO user_profiles(user_id,user_name,first_seen,last_seen,message_count) VALUES($id,$name,$time,$time,1) ON CONFLICT(user_id) DO UPDATE SET user_name=$name,last_seen=$time,message_count=user_profiles.message_count+1;";
            cmd.Parameters.AddWithValue("$id", (long)userId); cmd.Parameters.AddWithValue("$name", userName); cmd.Parameters.AddWithValue("$time", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            cmd.ExecuteNonQuery();
        }

        public string GetUserIdentityText(ulong userId)
        {
            using var cmd = _db.CreateCommand(); cmd.CommandText = "SELECT user_name, message_count FROM user_profiles WHERE user_id=$id"; cmd.Parameters.AddWithValue("$id", (long)userId);
            using var reader = cmd.ExecuteReader(); return reader.Read() ? $"You are speaking with {reader.GetString(0)} (Discord user ID {userId}). They have sent {reader.GetInt64(1)} message(s)." : "";
        }

        public string GetUserRecentMessagesText(ulong userId, int limit = 6)
        {
            var lines = new List<string>(); using var cmd = _db.CreateCommand(); cmd.CommandText = "SELECT content FROM messages WHERE author_id=$id AND role='user' ORDER BY id DESC LIMIT $limit"; cmd.Parameters.AddWithValue("$id", (long)userId); cmd.Parameters.AddWithValue("$limit", limit);
            using var reader = cmd.ExecuteReader(); while (reader.Read()) lines.Add(reader.GetString(0)); lines.Reverse(); return string.Join("\n", lines);
        }

        public string GetHistoryText(ulong channelId, int limit = BotConfig.MaxHistory)
        {
            var rows = new List<Tuple<string, string, string>>();

            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "SELECT author_name, role, content FROM messages " +
                    "WHERE channel_id = $ch ORDER BY id DESC LIMIT $limit";
                cmd.Parameters.AddWithValue("$ch", (long)channelId);
                cmd.Parameters.AddWithValue("$limit", limit);

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        rows.Add(new Tuple<string, string, string>(
                            reader.GetString(0), reader.GetString(1), reader.GetString(2)));
                    }
                }
            }

            rows.Reverse();
            var lines = new List<string>();
            foreach (var row in rows)
            {
                if (row.Item2 == "user")
                    lines.Add(row.Item1 + ": " + row.Item3);
                else
                    lines.Add("Bot: " + row.Item3);
            }
            return string.Join("\n", lines);
        }

        public void SaveUserFact(ulong userId, string userName, string fact)
        {
            fact = fact.Trim();
            if (string.IsNullOrWhiteSpace(fact)) return;
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "INSERT INTO user_facts (user_id, user_name, fact, timestamp) " +
                    "SELECT $uid, $name, $fact, $ts WHERE NOT EXISTS (SELECT 1 FROM user_facts WHERE user_id = $uid AND lower(fact) = lower($fact))";
                cmd.Parameters.AddWithValue("$uid", (long)userId);
                cmd.Parameters.AddWithValue("$name", userName);
                cmd.Parameters.AddWithValue("$fact", fact);
                cmd.Parameters.AddWithValue("$ts", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                cmd.ExecuteNonQuery();
            }
            
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM user_facts WHERE id IN (SELECT id FROM user_facts WHERE user_id = $uid ORDER BY timestamp DESC, id DESC LIMIT -1 OFFSET 25)";
                cmd.Parameters.AddWithValue("$uid", (long)userId);
                cmd.ExecuteNonQuery();
            }
        }

        public List<string> GetUserFacts(ulong userId)
        {
            var facts = new List<string>();
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "SELECT fact FROM user_facts WHERE user_id = $uid ORDER BY id DESC LIMIT 10";
                cmd.Parameters.AddWithValue("$uid", (long)userId);

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        facts.Add(reader.GetString(0));
                    }
                }
            }
            return facts;
        }

        public string GetUserFactsText(ulong userId, string? context = null)
        {
            var facts = GetUserFacts(userId);
            if (facts.Count == 0) return "";
            if (!string.IsNullOrWhiteSpace(context))
            {
                var keywords = context.ToLowerInvariant().Split(new[] { ' ', ',', '.', '?', '!', ';', ':' }, StringSplitOptions.RemoveEmptyEntries);
                facts.Sort((a, b) => ScoreFact(b, keywords).CompareTo(ScoreFact(a, keywords)));
            }
            return string.Join("; ", facts);
        }

        private static int ScoreFact(string fact, string[] keywords)
        {
            string lower = fact.ToLowerInvariant();
            int score = 0;
            foreach (string word in keywords) if (word.Length > 2 && lower.Contains(word)) score++;
            return score;
        }

        public void ClearUserFacts(ulong userId)
        {
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM user_facts WHERE user_id = $uid";
                cmd.Parameters.AddWithValue("$uid", (long)userId);
                cmd.ExecuteNonQuery();
            }
        }

        public void ClearChannel(ulong channelId)
        {
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM messages WHERE channel_id = $ch";
                cmd.Parameters.AddWithValue("$ch", (long)channelId);
                cmd.ExecuteNonQuery();
            }
        }

        public void ClearAll()
        {
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM messages";
                cmd.ExecuteNonQuery();
            }
        }

        public long GetMessageCount()
        {
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM messages";
                object? result = cmd.ExecuteScalar();
                return result != null ? (long)result : 0;
            }
        }

        public long GetFactCount()
        {
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM user_facts";
                object? result = cmd.ExecuteScalar();
                return result != null ? (long)result : 0;
            }
        }

        public long GetChannelMessageCount(ulong channelId)
        {
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM messages WHERE channel_id = $ch";
                cmd.Parameters.AddWithValue("$ch", (long)channelId);
                object? result = cmd.ExecuteScalar();
                return result != null ? (long)result : 0;
            }
        }

        public List<ulong> GetUserIdsForChannel(ulong channelId)
        {
            var ids = new List<ulong>();
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "SELECT DISTINCT author_id FROM messages WHERE channel_id = $ch AND role = 'user' AND author_id > 0 ORDER BY author_id";
                cmd.Parameters.AddWithValue("$ch", (long)channelId);

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        ids.Add((ulong)reader.GetInt64(0));
                    }
                }
            }
            return ids;
        }

        public long GetUptimeSeconds()
        {
            return (long)(DateTime.UtcNow - StartTime).TotalSeconds;
        }

        public int ForgetMatchingFact(ulong userId, string search)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "DELETE FROM user_facts WHERE user_id = $uid AND lower(fact) LIKE lower($search)";
            cmd.Parameters.AddWithValue("$uid", (long)userId); cmd.Parameters.AddWithValue("$search", "%" + search.Trim() + "%");
            return cmd.ExecuteNonQuery();
        }

        public (string Mood, int Intensity) GetEmotion(ulong channelId)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT mood, intensity FROM channel_emotions WHERE channel_id = $channel";
            cmd.Parameters.AddWithValue("$channel", (long)channelId);
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? (reader.GetString(0), reader.GetInt32(1)) : ("calm", 1);
        }

        public void SaveEmotion(ulong channelId, string mood, int intensity, string eventText)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "INSERT INTO channel_emotions(channel_id,mood,intensity,updated_at) VALUES($channel,$mood,$intensity,$time) ON CONFLICT(channel_id) DO UPDATE SET mood=$mood,intensity=$intensity,updated_at=$time;";
            cmd.Parameters.AddWithValue("$channel", (long)channelId); cmd.Parameters.AddWithValue("$mood", mood); cmd.Parameters.AddWithValue("$intensity", intensity); cmd.Parameters.AddWithValue("$time", DateTimeOffset.UtcNow.ToUnixTimeSeconds()); cmd.ExecuteNonQuery();
            cmd.CommandText = "INSERT INTO emotion_journal(channel_id,event_text,timestamp) VALUES($channel,$event,$time)";
            cmd.Parameters.AddWithValue("$event", eventText); cmd.ExecuteNonQuery();
        }

        public int UpdateRapport(ulong userId, int change)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "INSERT INTO user_rapport(user_id,rapport,updated_at) VALUES($user,$rapport,$time) ON CONFLICT(user_id) DO UPDATE SET rapport=MAX(-5,MIN(5,user_rapport.rapport + $change)),updated_at=$time;";
            cmd.Parameters.AddWithValue("$user", (long)userId); cmd.Parameters.AddWithValue("$rapport", change); cmd.Parameters.AddWithValue("$change", change); cmd.Parameters.AddWithValue("$time", DateTimeOffset.UtcNow.ToUnixTimeSeconds()); cmd.ExecuteNonQuery();
            cmd.CommandText = "SELECT rapport FROM user_rapport WHERE user_id=$user"; return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public int GetRapport(ulong userId)
        {
            using var cmd = _db.CreateCommand(); cmd.CommandText = "SELECT rapport FROM user_rapport WHERE user_id=$user"; cmd.Parameters.AddWithValue("$user", (long)userId); object? value = cmd.ExecuteScalar(); return value == null ? 0 : Convert.ToInt32(value);
        }

        public string GetUptimeString()
        {
            long seconds = GetUptimeSeconds();
            long days = seconds / 86400;
            long hours = (seconds % 86400) / 3600;
            long mins = (seconds % 3600) / 60;
            long secs = seconds % 60;

            var parts = new List<string>();
            if (days > 0) parts.Add(days + "d");
            if (hours > 0) parts.Add(hours + "h");
            if (mins > 0) parts.Add(mins + "m");
            parts.Add(secs + "s");
            return string.Join(" ", parts);
        }
    }
}
