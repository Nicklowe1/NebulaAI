using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace CrazyGamesBot
{
    public class OllamaClient
    {
        private class OllamaTagsResponse
        {
            [JsonPropertyName("models")]
            public List<OllamaModelInfo> Models { get; set; } = new();
        }

        private class OllamaModelInfo
        {
            [JsonPropertyName("name")]
            public string Name { get; set; } = "";
        }
        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private readonly string _model;
        private readonly BotSettingsManager _settingsManager;

        public OllamaClient(string baseUrl, string model, BotSettingsManager settingsManager)
        {
            _baseUrl = baseUrl;
            _model = model;
            _settingsManager = settingsManager;

            var handler = new SocketsHttpHandler
            {
                MaxConnectionsPerServer = 10,
                PooledConnectionLifetime = BotConfig.OllamaPooledConnectionLifetime
            };

            _httpClient = new HttpClient(handler)
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
        }

        public async Task<string> AskAsync(string systemPrompt, string userMessage)
        {
            var settings = _settingsManager.Settings;
            var requestTimeout = TimeSpan.FromSeconds(Math.Max(settings.OllamaTimeoutSeconds, (int)BotConfig.OllamaTimeout.TotalSeconds));
            int currentMaxTokens = Math.Min(Math.Max(settings.OllamaMaxTokens, 50), BotConfig.OllamaMaxTokens);
            var candidateModels = GetCandidateModels(_model);
            var sanitizedSystemPrompt = TruncatePrompt(systemPrompt, 900);
            var sanitizedUserMessage = TruncatePrompt(userMessage, 1200);

            foreach (var candidateModel in candidateModels)
            {
                var request = new OllamaRequest
                {
                    Model = candidateModel,
                    Stream = false,
                    KeepAlive = Math.Clamp(settings.OllamaKeepAliveMinutes, 1, 120) + "m",
                    Options = new OllamaOptions
                    {
                        Temperature = settings.OllamaTemperature,
                        NumPredict = currentMaxTokens,
                        TopP = settings.OllamaTopP,
                        NumGpu = Math.Max(0, settings.OllamaGpuLayers)
                    },
                    Messages = new List<OllamaMessage>
                    {
                        new OllamaMessage { Role = "system", Content = sanitizedSystemPrompt },
                        new OllamaMessage { Role = "user", Content = sanitizedUserMessage }
                    }
                };

                for (int attempt = 1; attempt <= settings.OllamaMaxRetries; attempt++)
                {
                    try
                    {
                        request.Options.Temperature = settings.OllamaTemperature;
                        request.Options.TopP = settings.OllamaTopP;
                        request.Options.NumPredict = currentMaxTokens;
                        request.Options.NumGpu = Math.Max(0, settings.OllamaGpuLayers);

                        Console.WriteLine($"[INFO] Ollama request attempt {attempt}/{settings.OllamaMaxRetries} using model {candidateModel}: timeout={requestTimeout.TotalSeconds}s, maxTokens={currentMaxTokens}, temp={settings.OllamaTemperature}, topP={settings.OllamaTopP}");

                        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, _baseUrl + "/api/chat")
                        {
                            Content = JsonContent.Create(request)
                        };
                        using var cts = new CancellationTokenSource(requestTimeout);
                        using var response = await _httpClient.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                        if (!response.IsSuccessStatusCode)
                        {
                            var body = await response.Content.ReadAsStringAsync();
                            var statusCode = (int)response.StatusCode;
                            Console.WriteLine($"[ERR] Llama error attempt {attempt}/{settings.OllamaMaxRetries} using model {candidateModel}: {statusCode} {response.ReasonPhrase}. Response body: {body}");

                            if (attempt >= settings.OllamaMaxRetries || !IsRetryableStatus(response.StatusCode))
                            {
                                if (!string.Equals(candidateModel, _model, StringComparison.OrdinalIgnoreCase))
                                {
                                    Console.WriteLine($"[WARN] Ollama fallback model {candidateModel} also failed; giving up.");
                                }
                                break;
                            }

                            if (response.StatusCode == HttpStatusCode.InternalServerError && currentMaxTokens > 50)
                            {
                                int reduced = Math.Max(50, currentMaxTokens / 2);
                                Console.WriteLine($"[INFO] Reducing Ollama max tokens from {currentMaxTokens} to {reduced} for retry.");
                                currentMaxTokens = reduced;
                            }

                            await Task.Delay(GetRetryDelay(attempt, settings.OllamaRetryBaseDelayMs));
                            continue;
                        }

                        var result = await response.Content.ReadFromJsonAsync<OllamaResponse>();
                        if (result != null && result.Message != null && !string.IsNullOrEmpty(result.Message.Content))
                        {
                            return result.Message.Content.Trim();
                        }

                        Console.WriteLine("[ERR] Llama error: received empty or malformed response.");
                        return "";
                    }
                    catch (TaskCanceledException ex)
                    {
                        Console.WriteLine($"[ERR] Llama timeout error attempt {attempt}/{settings.OllamaMaxRetries} using model {candidateModel}: {ex.Message}");
                        if (attempt >= settings.OllamaMaxRetries)
                            break;

                        if (currentMaxTokens > 50)
                        {
                            int reduced = Math.Max(50, currentMaxTokens / 2);
                            Console.WriteLine($"[INFO] Timeout retry will reduce Ollama max tokens from {currentMaxTokens} to {reduced}.");
                            currentMaxTokens = reduced;
                        }
                    }
                    catch (Exception ex) when (IsRetryableException(ex))
                    {
                        Console.WriteLine($"[ERR] Llama retryable error attempt {attempt}/{settings.OllamaMaxRetries} using model {candidateModel}: {ex.Message}");
                        if (attempt >= settings.OllamaMaxRetries)
                            break;
                    }
                    catch (System.Text.Json.JsonException e)
                    {
                        Console.WriteLine("[ERR] Llama JSON parse error: " + e.Message);
                        return "";
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine($"[ERR] Llama error attempt {attempt}/{settings.OllamaMaxRetries} using model {candidateModel}: {e.Message}");
                        if (attempt >= settings.OllamaMaxRetries)
                            break;
                    }

                    await Task.Delay(GetRetryDelay(attempt, settings.OllamaRetryBaseDelayMs));
                }

                if (!string.Equals(candidateModel, _model, StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine($"[WARN] Falling back from {_model} to {candidateModel} because the primary model failed.");
                }

                if (string.Equals(candidateModel, _model, StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("[WARN] Primary Ollama model failed repeatedly. Trying a fallback model.");
                }
            }

            return "";
        }

        private List<string> GetCandidateModels(string configuredModel)
        {
            var models = new List<string>();
            if (!string.IsNullOrWhiteSpace(configuredModel))
                models.Add(configuredModel);
            return models;
        }

        private static string TruncatePrompt(string value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            return value.Length <= maxLength ? value : value[..maxLength] + "...";
        }

        private static bool IsRetryableStatus(HttpStatusCode statusCode)
        {
            return statusCode == HttpStatusCode.TooManyRequests || ((int)statusCode >= 500 && (int)statusCode < 600);
        }

        private static bool IsRetryableException(Exception ex)
        {
            return ex is HttpRequestException || ex is TaskCanceledException || ex is System.IO.IOException;
        }

        private static int GetRetryDelay(int attempt, int baseDelayMs)
        {
            return baseDelayMs * (int)Math.Pow(2, attempt - 1);
        }

        public async Task<bool> TestConnectionAsync()
        {
            try
            {
                var request = new OllamaRequest
                {
                    Model = _model,
                    Stream = false,
                    Messages = new List<OllamaMessage>
                    {
                        new OllamaMessage { Role = "system", Content = "You are a helpful assistant." },
                        new OllamaMessage { Role = "user", Content = "Say exactly: I am working fine" }
                    }
                };

                var response = await _httpClient.PostAsJsonAsync(_baseUrl + "/api/chat", request);
                if (!response.IsSuccessStatusCode)
                {
                    var body = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"WARNING: Llama test connection failed: {(int)response.StatusCode} {response.ReasonPhrase}. Response body: {body}");
                    return false;
                }

                var result = await response.Content.ReadFromJsonAsync<OllamaResponse>();
                if (result != null && result.Message != null)
                {
                    Console.WriteLine("Llama says: " + result.Message.Content);
                }
                return true;
            }
            catch (Exception e)
            {
                Console.WriteLine("WARNING: Llama not reachable: " + e.Message);
                return false;
            }
        }

        public async Task<string> ListModelsAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync(_baseUrl + "/api/tags");
                if (!response.IsSuccessStatusCode)
                {
                    var body = await response.Content.ReadAsStringAsync();
                    return "Could not reach Ollama models endpoint: " + body;
                }

                var result = await response.Content.ReadFromJsonAsync<OllamaTagsResponse>();
                if (result?.Models == null || result.Models.Count == 0)
                    return "No Ollama models found.";

                var names = new List<string>();
                foreach (var model in result.Models)
                {
                    if (!string.IsNullOrWhiteSpace(model.Name))
                        names.Add(model.Name);
                }

                return string.Join("\n", names);
            }
            catch (Exception e)
            {
                return "Could not list Ollama models: " + e.Message;
            }
        }
    }
}
