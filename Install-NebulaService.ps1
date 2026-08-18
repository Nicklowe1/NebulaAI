# Run PowerShell as Administrator, then run this script once.
$ErrorActionPreference = 'Stop'
$serviceName = 'NebulaAI'
$projectRoot = $PSScriptRoot
Set-Location $projectRoot
dotnet publish -c Release -o "$projectRoot\publish"
$exe = "$projectRoot\publish\CrazyGamesBot.exe"
if (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) { sc.exe stop $serviceName | Out-Null; sc.exe delete $serviceName | Out-Null; Start-Sleep -Seconds 2 }
sc.exe create $serviceName binPath= "`"$exe`"" start= auto DisplayName= "Nebula AI Discord Bot"
sc.exe description $serviceName "Nebula Discord bot and local dashboard"
sc.exe start $serviceName
Write-Host "Nebula service installed and started. Open http://localhost:5000 to complete password setup."
