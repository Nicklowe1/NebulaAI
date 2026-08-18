using System;
using System.IO;
using System.Runtime.Versioning;
using System.Speech.Synthesis;
using System.Threading.Tasks;
using Discord.Audio;
using Discord.WebSocket;
using NAudio.Wave;

namespace CrazyGamesBot
{
    public class VoiceTtsService
    {
        private readonly DiscordSocketClient _client;
        private readonly BotSettingsManager _settingsManager;

        public VoiceTtsService(DiscordSocketClient client, BotSettingsManager settingsManager)
        {
            _client = client;
            _settingsManager = settingsManager;
        }

        public async Task JoinAndSpeakAsync(ulong guildId, ulong voiceChannelId, string text)
        {
            if (!_settingsManager.Settings.VoiceEnabled || !_settingsManager.Settings.TtsEnabled)
                return;

            if (!OperatingSystem.IsWindows())
            {
                Console.WriteLine("[WARN] Voice TTS is currently only supported on Windows.");
                return;
            }

            var guild = _client.GetGuild(guildId);
            if (guild == null) return;

            var voiceChannel = guild.GetVoiceChannel(voiceChannelId);
            if (voiceChannel == null) return;

            try
            {
                var audioClient = await voiceChannel.ConnectAsync();
                await SpeakTextAsync(audioClient, text);
                await audioClient.StopAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ERR] Voice TTS failed: " + ex.Message);
                if (ex.Message.Contains("opus", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("[WARN] Opus native audio library is missing. Install the Windows VC++ runtime or the Opus runtime files and restart the bot.");
                }
            }
        }

        [SupportedOSPlatform("windows")]
        private async Task SpeakTextAsync(IAudioClient audioClient, string text)
        {
            // Guard for non-Windows platforms at runtime.
            if (!OperatingSystem.IsWindows())
                return;

            if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "opus.dll")))
            {
                Console.WriteLine("[WARN] opus.dll is not present in the app folder. Voice TTS will not work until the native Opus library is available.");
                return;
            }

            using var synthStream = new MemoryStream();
            using var synthesizer = new SpeechSynthesizer();
            synthesizer.SetOutputToWaveStream(synthStream);
            synthesizer.Rate = 0;
            synthesizer.Volume = 80;
            synthesizer.Speak(text);
            synthStream.Position = 0;

            using var waveReader = new WaveFileReader(synthStream);
            using var resampler = new MediaFoundationResampler(waveReader, new WaveFormat(48000, 16, 2))
            {
                ResamplerQuality = 60
            };

            using var discordStream = audioClient.CreatePCMStream(AudioApplication.Mixed);
            var buffer = new byte[3840];
            int read;
            while ((read = resampler.Read(buffer, 0, buffer.Length)) > 0)
            {
                await discordStream.WriteAsync(buffer, 0, read);
            }
            await discordStream.FlushAsync();
        }
    }
}
