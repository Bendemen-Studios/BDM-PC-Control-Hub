# Read-only identity from the observed MMDevice property store; never infer from display name.
function Get-BdmChannel([string]$InstanceId) {
 $guid=[regex]::Match($InstanceId,'\{[0-9a-fA-F-]{36}\}$').Value
 if (!$guid -or $InstanceId -notmatch '^SWD\\MMDEVAPI\\\{0\.0\.0\.') { return }
 $r=Get-ItemProperty -LiteralPath "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\$guid\Properties" -ErrorAction SilentlyContinue
 if (!$r -or $r.'{a8b865dd-2e3d-4094-ad97-e593a70c75d6},8' -ne 'Root\BDMVirtualAudio') { return }
 $wave=$r.'{233164c8-1b2c-4c7d-bc68-b671687a2567},1'
 $topo=$r.'{b3f8fa53-0004-438e-9003-51a46e139bfc},11'
 foreach($name in @('Gaming','Retro Gaming','Media','Chat','Aux','Music')) {
  $suffix=$name.Replace(' ','')
  if ($wave -like "*\wavebdm$suffix" -and $topo -like "*\topologybdm$suffix") { return "BDM $name" }
 }
}
function Test-BdmRemoteAudio($Devices) {
 return @($Devices | Where-Object { $_.InstanceId -match '^SWD\\MMDEVAPI\\\{3\.' }).Count -gt 0
}
