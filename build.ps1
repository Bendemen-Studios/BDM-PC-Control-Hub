$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
 & .\Fetch-HidMaestro.ps1
dotnet publish .\BdmAudioMixer.csproj -c Release -r win-x64 --self-contained true -o .\publish
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
& .\Fetch-ControllerRuntime.ps1 -Destination .\publish
& .\Fetch-OpenRgb.ps1 -Destination .\publish
Write-Host 'Start publish\BDM PC Control Hub.exe'
