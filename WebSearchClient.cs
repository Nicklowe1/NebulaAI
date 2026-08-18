using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace CrazyGamesBot
{
    public class WebSearchClient
    {
        private readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        public WebSearchClient() => _http.DefaultRequestHeaders.UserAgent.ParseAdd("NebulaAI/1.0");

        public async Task<string> SearchAsync(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return "Use !web <search terms>.";
            try
            {
                string xml = await _http.GetStringAsync("https://www.bing.com/search?format=rss&q=" + Uri.EscapeDataString(query));
                var document = XDocument.Parse(xml);
                var results = new List<string>();
                foreach (var item in document.Descendants("item"))
                {
                    string title = item.Element("title")?.Value.Trim() ?? "";
                    string link = item.Element("link")?.Value.Trim() ?? "";
                    string description = item.Element("description")?.Value.Trim() ?? "";
                    if (!string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(link)) results.Add($"{title}\n{description}\nSource: {link}");
                    if (results.Count == 5) break;
                }
                return results.Count == 0 ? "No web results found." : string.Join("\n\n", results);
            }
            catch (Exception ex) { return "Web search is unavailable: " + ex.Message; }
        }
    }
}
