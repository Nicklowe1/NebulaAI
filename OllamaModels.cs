using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CrazyGamesBot
{
    public class OllamaRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = "";

        [JsonPropertyName("messages")]
        public List<OllamaMessage> Messages { get; set; } = new List<OllamaMessage>();

        [JsonPropertyName("stream")]
        public bool Stream { get; set; } = false;

        [JsonPropertyName("options")]
        public OllamaOptions Options { get; set; } = new OllamaOptions();

        [JsonPropertyName("keep_alive")]
        public string KeepAlive { get; set; } = "30m";
    }

    public class OllamaOptions
    {
        [JsonPropertyName("temperature")]
        public double Temperature { get; set; } = 0.3;

        [JsonPropertyName("num_predict")]
        public int NumPredict { get; set; } = 100;

        [JsonPropertyName("top_p")]
        public double TopP { get; set; } = 0.9;

        [JsonPropertyName("num_gpu")]
        public int NumGpu { get; set; } = 0;
    }

    public class OllamaMessage
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = "";

        [JsonPropertyName("content")]
        public string Content { get; set; } = "";
    }

    public class OllamaResponse
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = "";

        [JsonPropertyName("message")]
        public OllamaMessage Message { get; set; } = new OllamaMessage();

        [JsonPropertyName("done")]
        public bool Done { get; set; }
    }
}
