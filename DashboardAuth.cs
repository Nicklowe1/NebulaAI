using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;

namespace CrazyGamesBot
{
    public static class DashboardAuth
    {
        private const string CookieName = "nebula_session";
        private static readonly ConcurrentDictionary<string, DateTime> Sessions = new();
        public static bool NeedsSetup(BotSettings settings) => string.IsNullOrWhiteSpace(settings.DashboardPasswordHash);
        public static void SetPassword(BotSettings settings, string password)
        {
            if (password.Length < 10) throw new ArgumentException("Use a password with at least 10 characters.");
            byte[] salt = RandomNumberGenerator.GetBytes(16);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 150000, HashAlgorithmName.SHA256, 32);
            settings.DashboardPasswordHash = Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(hash);
        }
        public static bool Verify(BotSettings settings, string password)
        {
            try { var parts = settings.DashboardPasswordHash.Split(':'); var actual = Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(parts[0]), 150000, HashAlgorithmName.SHA256, 32); return CryptographicOperations.FixedTimeEquals(actual, Convert.FromBase64String(parts[1])); }
            catch { return false; }
        }
        public static void SignIn(HttpResponse response)
        {
            string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)); Sessions[token] = DateTime.UtcNow.AddHours(12);
            response.Cookies.Append(CookieName, token, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = false, IsEssential = true, MaxAge = TimeSpan.FromHours(12) });
        }
        public static bool IsAuthorized(HttpRequest request) => request.Cookies.TryGetValue(CookieName, out var token) && Sessions.TryGetValue(token, out var expires) && expires > DateTime.UtcNow;
    }
    public class PasswordRequest { public string Password { get; set; } = ""; }
}
