$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet publish .\BdmAudioMixer.csproj -c Release -r win-x64 --self-contained true -o .\publish
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Write-Host 'Start publish\BdmAudioMixer.exe'
