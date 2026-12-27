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
 # ORGB, device 0, request protocol 40, payload length 4, client version 6.
 $request=[byte[]](79,82,71,66,0,0,0,0,40,0,0,0,4,0,0,0,6,0,0,0)
 $stream.Write($request,0,$request.Length)
 $matched=$false
 for($i=0;$i -lt 32;$i++){
  $h=Read-Exact $stream 16
  if([Text.Encoding]::ASCII.GetString($h,0,4) -cne 'ORGB'){throw 'Invalid SDK header.'}
  $id=[BitConverter]::ToUInt32($h,8);$length=[BitConverter]::ToUInt32($h,12)
  if($length -gt 4194304){throw 'Invalid SDK payload.'}
  $data=Read-Exact $stream $length
  if($id -eq 40){if($length -ne 4 -or [BitConverter]::ToUInt32($data,0) -lt 6){throw 'SDK version 6 unavailable.'};$matched=$true;break}
 }
 if(!$matched){throw 'No protocol negotiation reply.'}
 Write-Host 'OpenRGB 1.1 portable runtime and SDK v6 handshake passed (no hardware detection).'
}finally{
 if($client){$client.Dispose()}
 if($p){if(!$p.HasExited){Stop-Process -Id $p.Id -Force;$p.WaitForExit(3000)|Out-Null};$p.Dispose()}
 Remove-Item -LiteralPath $config -Recurse -Force -ErrorAction SilentlyContinue
}
