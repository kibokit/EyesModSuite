param(
    [string]$GamePath=(Join-Path ([Environment]::GetFolderPath('Desktop')) 'eyes-2.2-windows'),
    [string]$Source=(Join-Path $PSScriptRoot 'Example.cs'),
    [string]$Name='SDKExample',
    [switch]$Install
)
$ErrorActionPreference='Stop'
if($Name -notmatch '^[A-Za-z0-9_-]+$') { throw 'Invalid mod file name.' }
$GamePath=(Resolve-Path -LiteralPath $GamePath).Path
if($Install -and (Get-Process -Name 'eyes-2.2-windows' -ErrorAction SilentlyContinue)) { throw 'Close Eyes before installing the mod.' }
$managed=Join-Path $GamePath 'eyes-2.2-windows_Data\Managed'
$libs=@('mscorlib.dll','System.dll','UnityEngine.dll','Assembly-UnityScript.dll','Assembly-UnityScript-firstpass.dll','Assembly-CSharp-firstpass.dll','Assembly-CSharp.dll','Boo.Lang.dll','UnityScript.Lang.dll','EyesModRuntime.dll','EyesModAPI.dll')
$refs=@(); foreach($lib in $libs){$p=Join-Path $managed $lib;if(!(Test-Path -LiteralPath $p)){throw "Missing: $p"};$refs+="/reference:$p"}
$c=@('Microsoft.NET\Framework\v3.5\csc.exe','Microsoft.NET\Framework\v4.0.30319\csc.exe','Microsoft.NET\Framework64\v4.0.30319\csc.exe') | ForEach-Object {Join-Path $env:WINDIR $_} | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
if(!$c){throw 'No C# compiler found.'}
$out=Join-Path $PSScriptRoot 'build'; New-Item -ItemType Directory -Force -Path $out | Out-Null
$dll=Join-Path $out ($Name+'.dll'); if(Test-Path -LiteralPath $dll){Remove-Item -LiteralPath $dll}
& $c /nologo /noconfig /nostdlib+ /target:library /platform:x86 /langversion:Default /optimize+ @refs "/out:$dll" (Resolve-Path -LiteralPath $Source).Path
if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $dll)){throw 'Build failed.'}
Write-Host "Built: $dll" -ForegroundColor Green
if($Install){
    $mods=Join-Path $GamePath 'Mods'; New-Item -ItemType Directory -Force -Path $mods | Out-Null
    $dest=Join-Path $mods ($Name+'.dll'); if(Test-Path -LiteralPath $dest){$backup=Join-Path $GamePath 'ModBackups';New-Item -ItemType Directory -Force -Path $backup|Out-Null;Copy-Item -LiteralPath $dest -Destination (Join-Path $backup ($Name+'-'+[Guid]::NewGuid().ToString('N')+'.dll.bak'))}
    Copy-Item -LiteralPath $dll -Destination $dest -Force
    foreach($ext in @('.modinfo','.modsettings')){ $src=Join-Path $PSScriptRoot ($Name+$ext); if(Test-Path -LiteralPath $src){Copy-Item -LiteralPath $src -Destination (Join-Path $mods ($Name+$ext)) -Force} }
    Write-Host "Installed $Name. Restart Eyes."
}
