param([string]$Directory=(Join-Path $PSScriptRoot 'publish\openrgb'))
$ErrorActionPreference='Stop'
# Verify the portable runtime and published v6 protocol without hardware probing.
$exe=Join-Path $Directory 'OpenRGB.exe'
if(!(Test-Path -LiteralPath $exe -PathType Leaf)){throw 'Bundled executable missing.'}
if(!(Test-Path -LiteralPath (Join-Path $Directory 'OpenRGB-1.1-source.zip'))){throw 'Corresponding source missing.'}
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$listener.Start();$port=$listener.LocalEndpoint.Port;$listener.Stop()
$config=Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $config | Out-Null
$p=$null;$client=$null
function Read-Exact($stream,[int]$count){
 $data=New-Object byte[] $count;$offset=0
 while($offset -lt $count){$n=$stream.Read($data,$offset,$count-$offset);if($n -le 0){throw 'SDK disconnected.'};$offset+=$n}
 return ,$data
}
try{
 $p=Start-Process -FilePath $exe -WorkingDirectory $Directory -ArgumentList @('--server','--server-host','127.0.0.1','--server-port',"$port",'--nodetect','--noautoconnect','--config',("`"$config`"")) -PassThru -WindowStyle Hidden
 $deadline=[DateTime]::UtcNow.AddSeconds(50)
 while([DateTime]::UtcNow -lt $deadline){
  if($p.HasExited){throw "OpenRGB exited ($($p.ExitCode))."}
  $client=[Net.Sockets.TcpClient]::new()
  try{$client.Connect('127.0.0.1',$port);break}catch{$client.Dispose();$client=$null;Start-Sleep -Milliseconds 500}
 }
 if(!$client -or !$client.Connected){throw 'Portable SDK server not available.'}
 $stream=$client.GetStream();$stream.ReadTimeout=5000;$stream.WriteTimeout=5000
 function Invoke-Sdk([uint32]$command,[byte[]]$payload,[int]$responseCommand=-1){
  [byte[]]$request=[Text.Encoding]::ASCII.GetBytes('ORGB')+[BitConverter]::GetBytes([uint32]0)+[BitConverter]::GetBytes($command)+[BitConverter]::GetBytes([uint32]$payload.Length)+$payload
  $stream.Write($request,0,$request.Length)
  $acked=$false;$received=$null
  for($i=0;$i -lt 128;$i++){
   $h=Read-Exact $stream 16
   if([Text.Encoding]::ASCII.GetString($h,0,4) -cne 'ORGB'){throw 'Invalid SDK header.'}
   $device=[BitConverter]::ToUInt32($h,4);$id=[BitConverter]::ToUInt32($h,8);$length=[BitConverter]::ToUInt32($h,12)
   if($length -gt 4194304){throw 'Invalid SDK payload.'}
   $data=Read-Exact $stream $length
   if($id -eq 10 -and $device -eq 0){
    if($length -ne 8){throw 'Invalid SDK ACK.'}
    if([BitConverter]::ToUInt32($data,0) -eq $command){
     if([BitConverter]::ToUInt32($data,4) -ne 0){throw "SDK command $command rejected."};$acked=$true
    }
   }elseif($id -eq $responseCommand -and $device -eq 0){$received=$data}
   if($acked -and ($responseCommand -lt 0 -or $null -ne $received)){return ,$received}
  }
  throw "No complete SDK response for command $command."
 }
 $version=Invoke-Sdk 40 ([BitConverter]::GetBytes([uint32]6)) 40
 if($version.Length -ne 4 -or [BitConverter]::ToUInt32($version,0) -lt 6){throw 'SDK version 6 unavailable.'}
 Invoke-Sdk 50 ([Text.Encoding]::UTF8.GetBytes("BDM runtime test`0")) | Out-Null
 $flags=Invoke-Sdk 52 ([BitConverter]::GetBytes([uint32]1)) 53
 if($flags.Length -ne 4 -or ([BitConverter]::ToUInt32($flags,0) -band 1) -eq 0){throw 'SDK RGB capability unavailable.'}
 $ids=Invoke-Sdk 0 ([byte[]]@()) 0
 if($ids.Length -ne 4 -or [BitConverter]::ToUInt32($ids,0) -ne 0){throw 'Unexpected devices in no-detection runtime test.'}
 Write-Host 'OpenRGB 1.1 portable runtime, SDK v6 handshake, client capability and ACK validation passed (no hardware detection).'
}finally{
 if($client){$client.Dispose()}
 if($p){if(!$p.HasExited){Stop-Process -Id $p.Id -Force;$p.WaitForExit(3000)|Out-Null};$p.Dispose()}
 Remove-Item -LiteralPath $config -Recurse -Force -ErrorAction SilentlyContinue
}
