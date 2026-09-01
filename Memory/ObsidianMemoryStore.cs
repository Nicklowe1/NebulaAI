using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CrazyGamesBot
{
    public sealed class ObsidianMemoryStore : IDisposable
    {
        private readonly HttpClient _http;
        private readonly string _baseUrl;
        private readonly string _memoryRoot;

        public ObsidianMemoryStore(
            string baseUrl,
            string apiKey,
            string memoryRoot)
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _memoryRoot = memoryRoot.Trim('/');

            var handler = new HttpClientHandler();

            // Obsidian's local API normally uses a self-signed certificate.
            if (IsLocalUrl(_baseUrl))
            {
                handler.ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
            }

            _http = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(10)
            };

            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", apiKey);
        }

        public async Task<bool> TestConnectionAsync(
            CancellationToken cancellationToken = default)
        {
            try
            {
                using var response = await _http.GetAsync(
                    _baseUrl + "/",
                    cancellationToken);

                Console.WriteLine(
                    $"[OBSIDIAN] HTTP {(int)response.StatusCode} {response.StatusCode}");

                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    "[OBSIDIAN] Connection failed: " + ex.Message);

                return false;
            }
        }

        public async Task<string?> ReadAsync(
            string vaultPath,
            CancellationToken cancellationToken = default)
        {
            try
            {
                string encodedPath = EncodePath(vaultPath);

                using var response = await _http.GetAsync(
                    $"{_baseUrl}/vault/{encodedPath}",
                    cancellationToken);

                if (response.StatusCode == HttpStatusCode.NotFound)
                    return null;

                response.EnsureSuccessStatusCode();

                return await response.Content.ReadAsStringAsync(
                    cancellationToken);
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    "[OBSIDIAN] Read failed: " + ex.Message);

                return null;
            }
        }

        public async Task<bool> WriteAsync(
            string vaultPath,
            string markdown,
            CancellationToken cancellationToken = default)
        {
            try
            {
                string encodedPath = EncodePath(vaultPath);

                using var content = new StringContent(
                    markdown,
                    Encoding.UTF8,
                    "text/markdown");

                using var response = await _http.PutAsync(
                    $"{_baseUrl}/vault/{encodedPath}",
                    content,
                    cancellationToken);

                response.EnsureSuccessStatusCode();

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    "[OBSIDIAN] Write failed: " + ex.Message);

                return false;
            }
        }

        public async Task<string> SearchAsync(
            string query,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(query))
                return string.Empty;

            try
            {
                string encodedQuery =
                    Uri.EscapeDataString(query.Trim());

                using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    $"{_baseUrl}/search/simple/?query={encodedQuery}");

                using var response = await _http.SendAsync(
                    request,
                    cancellationToken);

                if (!response.IsSuccessStatusCode)
                    return string.Empty;

                return await response.Content.ReadAsStringAsync(
                    cancellationToken);
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    "[OBSIDIAN] Search failed: " + ex.Message);

                return string.Empty;
            }
        }

        public async Task<bool> SaveUserMemoryAsync(
            MemoryItem memory,
            CancellationToken cancellationToken = default)
        {
            if (memory.UserId == 0)
                return false;

            if (string.IsNullOrWhiteSpace(memory.Content))
                return false;

            string path =
                $"{_memoryRoot}/People/{memory.UserId}.md";

            string markdown =
                await ReadAsync(
                    path,
                    cancellationToken)
                ?? CreateUserNote(memory);

            string cleanedMemory =
                memory.Content.Trim();

            // Do not duplicate the same memory.
            if (markdown.Contains(
                    cleanedMemory,
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string section =
                GetSectionName(memory.Type);

            markdown =
                AppendToSection(
                    markdown,
                    section,
                    "- " + cleanedMemory);

            return await WriteAsync(
                path,
                markdown,
                cancellationToken);
        }

        public async Task<string> GetUserMemoryAsync(
            ulong userId,
            CancellationToken cancellationToken = default)
        {
            if (userId == 0)
                return string.Empty;

            string path =
                $"{_memoryRoot}/People/{userId}.md";

            return await ReadAsync(
                path,
                cancellationToken) ?? string.Empty;
        }

        private static string CreateUserNote(
            MemoryItem memory)
        {
            string safeName =
                EscapeYaml(memory.UserName);

            return
                "---\n" +
                "type: person\n" +
                $"discord_id: {memory.UserId}\n" +
                $"name: \"{safeName}\"\n" +
                $"created: {DateTime.UtcNow:yyyy-MM-dd}\n" +
                $"updated: {DateTime.UtcNow:yyyy-MM-dd}\n" +
                "---\n\n" +
                $"# {memory.UserName}\n\n" +
                "## Facts\n\n" +
                "## Preferences\n\n" +
                "## Projects\n\n" +
                "## Relationship\n\n" +
                "## Experiences\n\n" +
                "## Notes\n";
        }

        private static string GetSectionName(string type)
        {
            return type.ToLowerInvariant() switch
            {
                "preference" => "## Preferences",
                "project" => "## Projects",
                "relationship" => "## Relationship",
                "experience" => "## Experiences",
                "note" => "## Notes",
                _ => "## Facts"
            };
        }

        private static string AppendToSection(
            string markdown,
            string heading,
            string item)
        {
            int headingIndex =
                markdown.IndexOf(
                    heading,
                    StringComparison.OrdinalIgnoreCase);

            if (headingIndex < 0)
            {
                return markdown.TrimEnd()
                       + "\n\n"
                       + heading
                       + "\n\n"
                       + item
                       + "\n";
            }

            int lineEnd =
                markdown.IndexOf(
                    '\n',
                    headingIndex);

            if (lineEnd < 0)
            {
                return markdown.TrimEnd()
                       + "\n"
                       + item
                       + "\n";
            }

            int nextHeading =
                markdown.IndexOf(
                    "\n## ",
                    lineEnd + 1,
                    StringComparison.Ordinal);

            if (nextHeading < 0)
                nextHeading = markdown.Length;

            string before =
                markdown[..nextHeading].TrimEnd();

            string after =
                markdown[nextHeading..];

            return before
                   + "\n"
                   + item
                   + "\n"
                   + after;
        }

        private static string EncodePath(string path)
        {
            string[] parts =
                path.Replace('\\', '/')
                    .Split(
                        '/',
                        StringSplitOptions.RemoveEmptyEntries);

            return string.Join(
                "/",
                Array.ConvertAll(
                    parts,
                    Uri.EscapeDataString));
        }

        private static bool IsLocalUrl(string url)
        {
            if (!Uri.TryCreate(
                    url,
                    UriKind.Absolute,
                    out var uri))
            {
                return false;
            }

            return
                uri.Host.Equals(
                    "localhost",
                    StringComparison.OrdinalIgnoreCase)
                ||
                uri.Host.Equals(
                    "127.0.0.1",
                    StringComparison.OrdinalIgnoreCase)
                ||
                uri.Host.Equals(
                    "::1",
                    StringComparison.OrdinalIgnoreCase);
        }

        private static string EscapeYaml(string value)
        {
            return value.Replace("\"", "\\\"");
        }

        public void Dispose()
        {
            _http.Dispose();
        }
    }
}