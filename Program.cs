using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;

namespace CrazyGamesBot
{
    class Program
    {
        static async Task Main(string[] args)
        {
            Directory.SetCurrentDirectory(AppContext.BaseDirectory);

            Console.SetOut(
                new DashboardLogWriter(Console.Out));

            string token = BotConfig.BotToken;

            // If Config.cs does not contain a token,
            // use the DISCORD_BOT_TOKEN environment variable.
            if (string.IsNullOrWhiteSpace(token))
            {
                token =
                    Environment.GetEnvironmentVariable(
                        "DISCORD_BOT_TOKEN") ?? "";
            }

            if (string.IsNullOrWhiteSpace(token))
            {
                Console.WriteLine(
                    "ERROR: Set your Discord bot token in Config.cs " +
                    "or DISCORD_BOT_TOKEN environment variable!");

                return;
            }

            Console.WriteLine(
                "Starting Crazy Games Bot...");

            var settingsManager =
                new BotSettingsManager(
                    BotConfig.SettingsPath);

            var builder =
                WebApplication.CreateBuilder(args);

            builder.Host.UseWindowsService();

            builder.WebHost.UseUrls(
                $"http://localhost:{settingsManager.Settings.DashboardPort}");

            var app = builder.Build();

            app.UseDefaultFiles();
            app.UseStaticFiles();

            DiscordBot bot = null!;

            app.MapGet(
                "/api/auth/status",
                () => Results.Ok(
                    new
                    {
                        needsSetup =
                            DashboardAuth.NeedsSetup(
                                settingsManager.Settings)
                    }));

            app.MapPost(
                "/api/auth/setup",
                (HttpContext context, PasswordRequest request) =>
                {
                    if (!DashboardAuth.NeedsSetup(
                            settingsManager.Settings))
                    {
                        return Results.Conflict();
                    }

                    try
                    {
                        DashboardAuth.SetPassword(
                            settingsManager.Settings,
                            request.Password);

                        settingsManager.SaveSettings(
                            settingsManager.Settings);

                        DashboardAuth.SignIn(
                            context.Response);

                        return Results.Ok();
                    }
                    catch (ArgumentException ex)
                    {
                        return Results.BadRequest(
                            ex.Message);
                    }
                });

            app.MapPost(
                "/api/auth/login",
                (HttpContext context, PasswordRequest request) =>
                {
                    if (!DashboardAuth.Verify(
                            settingsManager.Settings,
                            request.Password))
                    {
                        return Results.Unauthorized();
                    }

                    DashboardAuth.SignIn(
                        context.Response);

                    return Results.Ok();
                });

            app.Use(async (context, next) =>
            {
                if (
                    context.Request.Path.StartsWithSegments("/api") &&
                    !context.Request.Path.StartsWithSegments("/api/auth") &&
                    !DashboardAuth.IsAuthorized(context.Request))
                {
                    context.Response.StatusCode =
                        StatusCodes.Status401Unauthorized;

                    return;
                }

                await next();
            });

            app.MapGet(
                "/api/settings",
                () => settingsManager.Settings);

            app.MapPost(
                "/api/settings",
                (BotSettings settings) =>
                {
                    settingsManager.SaveSettings(settings);

                    if (bot != null)
                        bot.RefreshConfiguration();

                    return Results.Ok(settings);
                });

            app.MapPost(
                "/api/refresh",
                () =>
                {
                    settingsManager.ReloadSettings();

                    if (bot != null)
                        bot.RefreshConfiguration();

                    return Results.Ok();
                });

            app.MapGet(
                "/api/logs",
                () => Results.Text(
                    DashboardLogs.GetText(),
                    "text/plain"));

            app.MapPost(
                "/api/terminal",
                async (TerminalRequest request) =>
                    Results.Ok(
                        await DashboardTerminal.RunAsync(
                            request.Command)));

            // ---------------------------------------------------------
            // DATABASE
            // ---------------------------------------------------------

            var db =
                new MemoryDatabase(
                    BotConfig.DbPath);

            // ---------------------------------------------------------
            // OBSIDIAN MEMORY
            // ---------------------------------------------------------

            ObsidianMemoryStore? obsidian = null;

            if (settingsManager.Settings.ObsidianMemoryEnabled)
            {
                string apiKey =
                    Environment.GetEnvironmentVariable(
                        "OBSIDIAN_API_KEY") ?? "";

                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    Console.WriteLine(
                        "[OBSIDIAN] Missing OBSIDIAN_API_KEY.");
                }
                else
                {
                    obsidian =
                        new ObsidianMemoryStore(
                            settingsManager.Settings.ObsidianBaseUrl,
                            apiKey,
                            settingsManager.Settings.ObsidianMemoryRoot);

                    bool connected =
                        await obsidian.TestConnectionAsync();

                    if (connected)
                    {
                        Console.WriteLine(
                            "[OBSIDIAN] Connected successfully.");
                    }
                    else
                    {
                        Console.WriteLine(
                            "[OBSIDIAN] Could not connect. " +
                            "Nebula will continue using SQLite memory.");
                    }
                }
            }

            var memoryManager =
                new MemoryManager(
                    db,
                    obsidian);

            // ---------------------------------------------------------
            // OLLAMA
            // ---------------------------------------------------------

            var benchmark =
                new ModelBenchmarkService(
                    settingsManager);

            app.MapPost(
                "/api/benchmark",
                async () =>
                    Results.Ok(
                        await benchmark.RunAsync()));

            var ollamaBaseUrl =
                string.IsNullOrWhiteSpace(
                    settingsManager.Settings.OllamaBaseUrl)
                    ? BotConfig.OllamaUrl
                    : settingsManager.Settings.OllamaBaseUrl;

            var ollamaModel =
                string.IsNullOrWhiteSpace(
                    settingsManager.Settings.OllamaModel)
                    ? BotConfig.ModelName
                    : settingsManager.Settings.OllamaModel;

            Console.WriteLine(
                $"Using Ollama at {ollamaBaseUrl} " +
                $"with model {ollamaModel}");

            var ollama =
                new OllamaClient(
                    ollamaBaseUrl,
                    ollamaModel,
                    settingsManager);

            // ---------------------------------------------------------
            // DISCORD BOT
            // ---------------------------------------------------------

            bot =
                new DiscordBot(
                    db,
                    ollama,
                    settingsManager,
                    memoryManager);

            await app.StartAsync();

            Console.WriteLine(
                $"Dashboard available at " +
                $"http://localhost:{settingsManager.Settings.DashboardPort}/");

            await bot.StartAsync(token);

            await Task.Delay(-1);
        }
    }
}
