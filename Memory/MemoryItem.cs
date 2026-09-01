using System;

namespace CrazyGamesBot
{
    public sealed class MemoryItem
    {
        public string Type { get; set; } = "fact";
        public ulong UserId { get; set; }
        public string UserName { get; set; } = "";
        public string Content { get; set; } = "";
        public double Importance { get; set; } = 0.5;
        public double Confidence { get; set; } = 0.8;
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    }
}