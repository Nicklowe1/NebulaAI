# Nebula AI

## Run normally

```powershell
dotnet run
```

## Develop without manual restarts

Run this once in a PowerShell window and leave it open:
You have the install the service if you want the dashborad then you can run the start-nebula in powershell

```powershell
.\Install-NebulaService.ps1
```

```powershell
.\Start-NebulaDev.ps1
```

It watches the project. When you save a C# or configuration change, it automatically rebuilds and restarts Nebula. Changes to the dashboard files in `wwwroot` only need a browser refresh.

Use `Ctrl+C` in that window to stop the bot.
