# Nebula AI

Nebula AI is a Discord bot powered by local AI through Ollama, with persistent SQLite memory, emotion/rapport tracking, and a local web dashboard.

## Requirements

Before running Nebula AI, make sure you have:

* .NET 8 SDK
* Ollama
* A Discord bot application/token
* The required Ollama model
* PowerShell on Windows

## Configuration

### Discord Bot Token

Configure your Discord bot token in the application's configuration.

**Do not commit your real Discord token to GitHub.**

If using environment variables or a `.env` file, keep the file local and add it to `.gitignore`.

### Ollama

Nebula AI uses Ollama for local AI inference.

Default configuration:

```text
Ollama URL: http://localhost:11434
Model: llama3.2:1b
```

Make sure Ollama is running before starting the bot:

```powershell
ollama serve
```

Check that the model is installed:

```powershell
ollama list
```

If necessary:

```powershell
ollama pull llama3.2:1b
```

You can test Ollama directly:

```powershell
curl http://localhost:11434/api/tags
```

## Database

Nebula AI uses SQLite for persistent memory.

The default database is:

```text
bot_memory.db
```

The database is created automatically when Nebula AI starts.

If you need to completely reset the bot's memory:

1. Stop Nebula AI.
2. Delete or rename `bot_memory.db`.
3. Start Nebula AI again.

Example:

```powershell
Stop-Process -Name "CrazyGamesBot" -ErrorAction SilentlyContinue
Rename-Item ".\bot_memory.db" ".\bot_memory.db.old"
dotnet run
```

> When running a compiled/debug build, make sure you are modifying the database used by the actual executable. For example, a debug build may use `bin\Debug\net8.0\bot_memory.db`.

## Run Normally

From the project directory:

```powershell
dotnet run
```

## Development Without Manual Restarts

Nebula AI includes a development workflow that automatically rebuilds and restarts the bot when source files change.

### Install the Dashboard Service

If you want to use the dashboard, install the service first:

```powershell
.\Install-NebulaService.ps1
```

### Start Development Mode

Then run:

```powershell
.\Start-NebulaDev.ps1
```

Leave this PowerShell window open.

The development watcher will:

1. Detect C# or configuration changes.
2. Rebuild the project.
3. Restart Nebula AI.
4. Continue watching for additional changes.

Changes to files under `wwwroot` only require refreshing the dashboard in your browser.

Press:

```text
Ctrl+C
```

to stop the development process.

## Dashboard

The dashboard runs on the configured dashboard port.

Default:

```text
http://localhost:5000
```

If the dashboard is not loading, make sure the Nebula service has been installed and that Nebula AI is running.

## Troubleshooting

### Ollama is not reachable

If you see:

```text
Llama not reachable: No connection could be made because the target machine actively refused it.
```

Ollama is not listening on the configured address.

Start Ollama:

```powershell
ollama serve
```

Then test:

```powershell
curl http://localhost:11434/api/tags
```

### SQLite: `no such table`

Example:

```text
SQLite Error 1: 'no such table: channel_emotions'
```

First make sure Nebula AI is using the database you expect.

Check for databases:

```powershell
Get-ChildItem -Recurse -Filter "bot_memory.db" |
    Select-Object FullName, Length, LastWriteTime
```

Check which executable is running:

```powershell
Get-Process -Name "CrazyGamesBot" -ErrorAction SilentlyContinue |
    Select-Object Id, Path, StartTime
```

The database must be located where the running application expects it.

### Obsidian returns `401 Unauthorized`

Example:

```text
[OBSIDIAN] Read failed: Response status code does not indicate success: 401 (Unauthorized).
```

A `401` means the Obsidian service rejected the authentication credentials.

Check:

* Obsidian API URL
* API key/token
* `.env` configuration
* Whether the credentials are being loaded by the running build
* Whether the API key is still valid

Never commit API keys or other secrets to GitHub.

## Project Structure

```text
NebulaAI/
├── Memory/
│   └── ObsidianMemoryStore.cs
├── wwwroot/
│   └── Dashboard files
├── bot_memory.db
├── bot_settings.json
├── Config.cs
├── Program.cs
├── Install-NebulaService.ps1
├── Start-NebulaDev.ps1
└── README.md
```

## Development Notes

When debugging Nebula AI, always verify which executable is actually running.

For example:

```powershell
Get-Process -Name "CrazyGamesBot" |
    Select-Object Id, Path, StartTime
```

This is especially important when using `dotnet run`, Visual Studio, a compiled executable, or the Windows service, because each may use a different working directory and therefore a different SQLite database or configuration file.

## Security

Never commit the following to Git:

* Discord bot tokens
* API keys
* Obsidian credentials
* Passwords
* Private keys
* Production databases containing private user data

Use environment variables or local configuration files for secrets.

Before committing:

```powershell
git status
```

Review the files being committed and make sure no `.env` files or credentials are included.

## Useful Commands

Check the project:

```powershell
dotnet build
```

Run the bot:

```powershell
dotnet run
```

Check installed Ollama models:

```powershell
ollama list
```

Start Ollama:

```powershell
ollama serve
```

Check the running bot:

```powershell
Get-Process -Name "CrazyGamesBot" -ErrorAction SilentlyContinue
```

Find databases:

```powershell
Get-ChildItem -Recurse -Filter "bot_memory.db"
```

## License

Add your project's license here.

## Contributing

Pull requests and improvements are welcome.

When submitting changes, please avoid committing secrets, local databases, generated build files, or machine-specific configuration.
