[CmdletBinding()]
param([string]$KitVersion, [string]$MSBuildPath)
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot 'reference'
if (!(Test-Path (Join-Path $root 'wil\include\wil\resource.h'))) { throw 'WIL missing.' }
$kit = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots' -Name KitsRoot10 -ErrorAction SilentlyContinue).KitsRoot10
if (!$kit) { $kit = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10' }
function Test-Kit([string]$v) {
    foreach ($f in @("Include\$v\km\portcls.h", "Include\$v\km\wdm.h", "Include\$v\km\ntddk.h", "Include\$v\um\Windows.h", "Lib\$v\km\x64\portcls.lib", "build\$v\WindowsDriver.common.targets")) {
        if (!(Test-Path (Join-Path $kit $f))) { return $false }
    }
    return $true
}
if (!$KitVersion) {
    $KitVersion = Get-ChildItem (Join-Path $kit 'Include') -Directory | Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' } | Sort-Object { [version]$_.Name } -Descending | Where-Object { Test-Kit $_.Name } | Select-Object -First 1 -ExpandProperty Name
}
if (!$KitVersion -or !(Test-Kit $KitVersion)) { throw 'No complete matching WDK/SDK found (kernel headers, library and build targets required).' }
if (!$MSBuildPath) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (!(Test-Path $vswhere)) { throw 'Visual Studio Installer not found.' }
    $vs = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath | Select-Object -First 1
    if (!$vs) { throw 'Visual Studio with MSBuild and C++ workload not found.' }
    $MSBuildPath = Join-Path $vs 'MSBuild\Current\Bin\amd64\MSBuild.exe'
}
if (!(Test-Path $MSBuildPath -PathType Leaf)) { throw "64-bit MSBuild not found: $MSBuildPath" }
Write-Host "WDK: $kit ($KitVersion)"
Write-Host "MSBuild: $MSBuildPath"
foreach ($arch in @('x86','x64')) {
    foreach ($tool in @('InfVerif.dll','ApiValidator.exe','aitstatic.exe')) {
        $path = Join-Path $kit "bin\$KitVersion\$arch\$tool"
        Write-Host "$arch $tool : $(Test-Path $path)"
    }
}
$signTool = Join-Path $kit "bin\$KitVersion\x86\signtool.exe"
if (!(Test-Path -LiteralPath $signTool -PathType Leaf)) { throw 'Matching x86 SignTool not found.' }
$cert = & (Join-Path $PSScriptRoot 'select-test-certificate.ps1') -SignTool $signTool
Write-Host "Build identity: $([Security.Principal.WindowsIdentity]::GetCurrent().Name)"
Write-Host "Selected signing thumbprint: $($cert.Thumbprint)"
# Remove only known generated x64 Debug directories, never source or settings.
$solutionRoot = Join-Path $root 'audio\sysvad'
$projects = @(Get-ChildItem -LiteralPath $solutionRoot -Recurse -File -Filter '*.vcxproj')
$cleanPaths = @((Join-Path $solutionRoot 'x64\Debug')) + @($projects | ForEach-Object { Join-Path $_.DirectoryName 'x64\Debug' })
foreach ($path in ($cleanPaths | Select-Object -Unique)) {
    if (!(Test-Path -LiteralPath $path)) { continue }
    # Refuse junctions/symlinks, including ancestors and descendants.
    $item = Get-Item -LiteralPath $path -Force
    $ancestor = $item
    while ($ancestor) {
        if ($ancestor.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing to clean reparse point: $($ancestor.FullName)" }
        $ancestor = $ancestor.Parent
    }
    $pending = New-Object 'System.Collections.Generic.Queue[string]'
    $pending.Enqueue($path)
    while ($pending.Count -gt 0) {
        foreach ($child in (Get-ChildItem -LiteralPath ($pending.Dequeue()) -Force)) {
            if ($child.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing to clean reparse point: $($child.FullName)" }
            if ($child.PSIsContainer) { $pending.Enqueue($child.FullName) }
        }
    }
    Write-Host "Cleaning generated output: $path"
    try { Remove-Item -LiteralPath $path -Recurse -Force -ErrorAction Stop }
    catch { throw "Cannot clean $path. Close Visual Studio and other builds, or extract the source ZIP into a new writable folder under your user account. No permissions changed. $($_.Exception.Message)" }
}
foreach ($path in ($cleanPaths | Select-Object -Unique)) {
    try {
        New-Item -ItemType Directory -Path $path -Force | Out-Null
        $probe = Join-Path $path ('bdm-write-' + [guid]::NewGuid().ToString('N') + '.tmp')
        [IO.File]::WriteAllText($probe,'write check')
        Remove-Item -LiteralPath $probe -Force
    } catch { throw "Build output is not writable: $path. Use a fresh writable source folder. $($_.Exception.Message)" }
}
Write-Host "StampInf local date: $((Get-Date).ToString('yyyy-MM-dd')); UTC date: $([DateTime]::UtcNow.ToString('yyyy-MM-dd'))"
Write-Host 'Inf2Cat local-time validation enabled; catalog generation and signing remain enabled.'
$old = $ErrorActionPreference
try {
    $ErrorActionPreference = 'Continue'
    & $MSBuildPath (Join-Path $root 'audio\sysvad\sysvad.sln') /m /t:Build /p:Configuration=Debug /p:Platform=x64 "/p:WindowsTargetPlatformVersion=$KitVersion" /nr:false "/p:TestCertificate=$($cert.Thumbprint)" /p:SignMode=TestSign /p:Inf2CatUseLocalTime=true
    $code = $LASTEXITCODE
} finally { $ErrorActionPreference = $old }
if ($code -ne 0) { throw "Driver build failed: $code. If InfVerif or ApiValidator fails, repair the matching WDK/SDK or use a supported build environment. Validation remains enabled." }

$package = Join-Path $root 'audio\sysvad\x64\Debug\package'
foreach ($name in @('ComponentizedAudioSample.inf','ComponentizedAudioSampleExtension.inf','ComponentizedApoSample.inf')) {
    $inf = Join-Path $package $name
    $line = @(Get-Content -LiteralPath $inf | Where-Object { $_ -match '^\s*DriverVer\s*=' })
    if ($line.Count -ne 1 -or $line[0] -notmatch '^\s*DriverVer\s*=\s*(\d{1,2}/\d{1,2}/\d{4})\s*,') { throw "Invalid DriverVer: $name" }
    $date = [datetime]::ParseExact($Matches[1], 'M/d/yyyy', [Globalization.CultureInfo]::InvariantCulture)
    if ($date.Date -gt (Get-Date).Date) { throw "Future DriverVer in $name; package will not be exported." }
    Write-Host "$name : $($line[0])"
}
foreach ($name in @('sysvad.cat','TabletAudioSample.sys')) {
    $file = Join-Path $package $name
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing signed build output: $file" }
    $signer = (Get-AuthenticodeSignature -FilePath $file).SignerCertificate
    if (!$signer -or $signer.Thumbprint -ne $cert.Thumbprint) { throw "Unexpected signer for $name; package will not be exported." }
}
