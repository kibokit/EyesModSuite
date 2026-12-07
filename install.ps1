param(
    [string]$GamePath = (Join-Path ([Environment]::GetFolderPath('Desktop')) 'eyes-2.2-windows'),
    [string]$CecilPath = '',
    [switch]$BuildOnly, [switch]$CompileFromSource, [string]$BuildPath=''
)
$ErrorActionPreference = 'Stop'
$GamePath = (Resolve-Path -LiteralPath $GamePath).Path
$managed = Join-Path $GamePath 'eyes-2.2-windows_Data\Managed'
$exe = Join-Path $GamePath 'eyes-2.2-windows.exe'
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Eyes executable not found: $exe" }
function Assert-Closed {
    foreach($p in @(Get-Process -Name 'eyes-2.2-windows' -ErrorAction SilentlyContinue)) {
        throw 'Eyes is running. Close it before installing or uninstalling.'
    }
}
Assert-Closed
$unity = Join-Path $managed 'UnityEngine.dll'
$expected = '36eaf3144bc51d7bb6e1f7913cb26c0d039fe250df56da4f56d68166c8e81f40'
if (!(Test-Path -LiteralPath $unity) -or (Get-FileHash -LiteralPath $unity -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expected) { throw 'Unsupported UnityEngine.dll. This release targets the supplied Eyes 2.2 Windows / Unity 4.1.2f1 build only.' }
$libs = @('mscorlib.dll','System.dll','UnityEngine.dll','Assembly-UnityScript.dll','Assembly-UnityScript-firstpass.dll','Assembly-CSharp-firstpass.dll','Assembly-CSharp.dll','Boo.Lang.dll','UnityScript.Lang.dll')
$refs = @(); foreach($lib in $libs) { $path=Join-Path $managed $lib; if(!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing library: $path" }; $refs += "/reference:$path" }
if(!$BuildOnly -and (Test-Path -LiteralPath (Join-Path $GamePath 'Mods\SpeedrunTools.dll'))) { throw 'Speedrun Tools is installed. Roll it back before installing Suite to avoid replacing its extended runtime.' }
$build=if($BuildPath){[IO.Path]::GetFullPath($BuildPath)}else{Join-Path $PSScriptRoot ('build-'+[Guid]::NewGuid().ToString('N'))}
New-Item -ItemType Directory -Path $build -ErrorAction Stop | Out-Null
$runtime=Join-Path $build 'EyesModRuntime.dll'; $api=Join-Path $build 'EyesModAPI.dll'; $bootstrap=Join-Path $build 'EyesModAPIBootstrap.dll'; $manager=Join-Path $build 'EyesModManager.dll'
$bin=Join-Path $PSScriptRoot 'bin'
$prebuilt=(Test-Path -LiteralPath $bin -PathType Container) -and !$CompileFromSource
if($prebuilt){
    & (Join-Path $PSScriptRoot 'verify-binaries.ps1') -Source $bin -Destination $build -Names @('EyesModRuntime.dll','EyesModAPI.dll','EyesModAPIBootstrap.dll','EyesModManager.dll','Patcher.exe')
    Write-Host 'Using prebuilt Suite components.'
}else{
$candidates=@('Microsoft.NET\Framework\v3.5\csc.exe','Microsoft.NET\Framework\v4.0.30319\csc.exe','Microsoft.NET\Framework64\v4.0.30319\csc.exe')
$compiler=$candidates | ForEach-Object { Join-Path $env:WINDIR $_ } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
$desktopCompiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if(!$compiler -or !(Test-Path -LiteralPath $desktopCompiler)) { throw 'Windows .NET Framework C# compiler not found.' }
$flags=@('/nologo','/noconfig','/nostdlib+','/target:library','/platform:x86','/langversion:Default','/optimize+')
function Compile([string[]]$Sources,[string]$Output,[string[]]$References) {
    $paths=@($Sources | ForEach-Object { Join-Path $PSScriptRoot $_ })
    & $compiler @flags @References "/out:$Output" @paths
    if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $Output)) { throw "Compilation failed: $Output" }
}
Write-Host "Game: $GamePath`nCompiler: $compiler`nBuilding Eyes Mod Suite 1.0.0-rc.1 by Kibokit"
# Runtime has no dependency on gameplay assemblies. Avoid introducing a reference cycle.
$runtimeRefs=@(('/reference:'+(Join-Path $managed 'mscorlib.dll')),('/reference:'+(Join-Path $managed 'System.dll')),('/reference:'+$unity))
Compile @('Runtime.cs') $runtime $runtimeRefs
Compile @('EyesModAPI.cs','Resources.cs') $api ($refs+@("/reference:$runtime"))
Compile @('Bootstrap.cs') $bootstrap ($refs+@("/reference:$runtime","/reference:$api"))
Compile @('Manager.cs') $manager ($refs+@("/reference:$runtime","/reference:$api"))
}
# Cecil runs only in the desktop installer, never in the old Unity Mono runtime.
$cecil=Join-Path $build 'Mono.Cecil.dll'
if($CecilPath) { Copy-Item -LiteralPath (Resolve-Path -LiteralPath $CecilPath).Path -Destination $cecil }
else {
    $local=Join-Path $PSScriptRoot 'tools\Mono.Cecil.dll'
    if(Test-Path -LiteralPath $local) { Copy-Item -LiteralPath $local -Destination $cecil }
    else {
        Write-Host 'Downloading pinned Mono.Cecil 0.11.5 from NuGet (installer only)...'
        [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
        $package=Join-Path $build 'cecil.zip'; $unpack=Join-Path $build 'cecil'
        try { Invoke-WebRequest -UseBasicParsing -Uri 'https://api.nuget.org/v3-flatcontainer/mono.cecil/0.11.5/mono.cecil.0.11.5.nupkg' -OutFile $package; Expand-Archive -LiteralPath $package -DestinationPath $unpack }
        catch { throw "Could not get Mono.Cecil. Obtain the net40 DLL from NuGet Mono.Cecil 0.11.5 and retry with -CecilPath. $($_.Exception.Message)" }
        Copy-Item -LiteralPath (Join-Path $unpack 'lib\net40\Mono.Cecil.dll') -Destination $cecil
    }
}
$patcher=Join-Path $build 'Patcher.exe'
if(!$prebuilt){
& $desktopCompiler /nologo /target:exe /platform:anycpu "/reference:$cecil" "/out:$patcher" (Join-Path $PSScriptRoot 'Patcher.cs')
if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $patcher)) { throw 'Patcher compilation failed.' }
}
$patched=Join-Path $build 'patched'
& $patcher $runtime (Join-Path $managed 'Assembly-UnityScript.dll') (Join-Path $managed 'Assembly-CSharp-firstpass.dll') $patched
if($LASTEXITCODE -ne 0) { throw 'Patcher failed. Game files were not changed.' }
if($BuildOnly) { Write-Host "Build and patch succeeded. No game files changed. Output: $build" -ForegroundColor Green; return }
Assert-Closed
$items=@(
    @{Relative='eyes-2.2-windows_Data\Managed\EyesModRuntime.dll';Source=$runtime},
    @{Relative='eyes-2.2-windows_Data\Managed\EyesModAPI.dll';Source=$api},
    @{Relative='Mods\EyesModAPIBootstrap.dll';Source=$bootstrap},
    @{Relative='Mods\EyesModManager.dll';Source=$manager},
    @{Relative='Mods\EyesModManager.modinfo';Source=(Join-Path $PSScriptRoot 'EyesModManager.modinfo')},
    @{Relative='Mods\EyesModAPIBootstrap.modinfo';Source=(Join-Path $PSScriptRoot 'EyesModAPIBootstrap.modinfo')},
    @{Relative='Mods\EyesModAPIBootstrap.modsettings';Source=(Join-Path $PSScriptRoot 'EyesModAPIBootstrap.modsettings')},
    @{Relative='eyes-2.2-windows_Data\Managed\Assembly-CSharp-firstpass.dll';Source=(Join-Path $patched 'Assembly-CSharp-firstpass.dll')},
    @{Relative='eyes-2.2-windows_Data\Managed\Assembly-UnityScript.dll';Source=(Join-Path $patched 'Assembly-UnityScript.dll')}
)
$backupRoot=Join-Path $GamePath 'ModBackups'; New-Item -ItemType Directory -Force -Path $backupRoot | Out-Null
$backup=Join-Path $backupRoot ('Suite-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8)); New-Item -ItemType Directory -Path $backup | Out-Null
$records=@(); $pointer=Join-Path $backupRoot 'EyesSuite-baseline.txt'; $latest=Join-Path $backupRoot 'EyesSuite-latest.txt'
foreach($item in $items) {
    $dest=Join-Path $GamePath $item.Relative; $copy=Join-Path $backup $item.Relative; $exists=Test-Path -LiteralPath $dest -PathType Leaf
    if($exists) { New-Item -ItemType Directory -Force -Path (Split-Path -Parent $copy) | Out-Null; Copy-Item -LiteralPath $dest -Destination $copy }
    $records += [pscustomobject]@{Relative=$item.Relative;Existed=$exists}
}
ConvertTo-Json -InputObject @($records) -Depth 3 | Set-Content -LiteralPath (Join-Path $backup 'manifest.json') -Encoding UTF8
try {
    foreach($item in $items) { $dest=Join-Path $GamePath $item.Relative; New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dest) | Out-Null; Copy-Item -LiteralPath $item.Source -Destination $dest -Force }
    if(!(Test-Path -LiteralPath $pointer)) { Set-Content -LiteralPath $pointer -Value (Split-Path -Leaf $backup) -Encoding UTF8 }
    Set-Content -LiteralPath $latest -Value (Split-Path -Leaf $backup) -Encoding UTF8
} catch {
    $failure=$_; Write-Warning "Install failed. Restoring snapshot: $backup"
    foreach($r in $records) { try { $dest=Join-Path $GamePath $r.Relative; if($r.Existed) { Copy-Item -LiteralPath (Join-Path $backup $r.Relative) -Destination $dest -Force } elseif(Test-Path -LiteralPath $dest) { Remove-Item -LiteralPath $dest -Force } } catch { Write-Warning "Manual restore required: $($r.Relative): $_" } }
    throw $failure
}
Write-Host 'Installed Loader 0.3.0 / API 0.2.0 / Manager 0.5.0 by Kibokit.' -ForegroundColor Green
Write-Host "Backup: $backup`nStart the game. Hold Shift for safe mode, or create Config\SafeMode.flag."
