# Run this instead of `dotnet run` while editing Nebula.
# It watches .cs, .json, and wwwroot files, then automatically rebuilds/restarts the bot.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet watch run --no-hot-reload
