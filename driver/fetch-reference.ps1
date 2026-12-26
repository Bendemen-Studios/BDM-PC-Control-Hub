$ErrorActionPreference = 'Stop'
$dest = Join-Path $PSScriptRoot 'Windows-driver-samples'
if (Test-Path $dest) { throw 'Reference already exists; refusing to overwrite.' }
git clone --depth 1 https://github.com/microsoft/Windows-driver-samples.git $dest
if ($LASTEXITCODE -ne 0) { throw 'Git clone failed.' }
git -C $dest rev-parse HEAD | Set-Content (Join-Path $PSScriptRoot 'reference-commit.txt')
Write-Host 'Reference fetched. This is upstream SysVAD, not an installable BDM driver.'
