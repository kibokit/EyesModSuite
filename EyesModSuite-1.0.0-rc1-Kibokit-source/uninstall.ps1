param(
    [string]$GamePath=(Join-Path ([Environment]::GetFolderPath('Desktop')) 'eyes-2.2-windows'),
    [switch]$Latest,
    [string]$OriginalGameZip=''
)
$ErrorActionPreference='Stop'
$GamePath=(Resolve-Path -LiteralPath $GamePath).Path
if(Get-Process -Name 'eyes-2.2-windows' -ErrorAction SilentlyContinue) { throw 'Close Eyes before restoring files.' }
$root=Join-Path $GamePath 'ModBackups'
if($OriginalGameZip) {
    if($Latest) { throw 'Choose either -Latest or -OriginalGameZip.' }
    # Full vanilla restoration from the user's unmodified distribution. Verify hashes before replacing anything.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $OriginalGameZip).Path)
    $temp=Join-Path ([IO.Path]::GetTempPath()) ('EyesRestore-'+[Guid]::NewGuid().ToString('N')); New-Item -ItemType Directory -Path $temp | Out-Null
    $hashes=@{'Assembly-UnityScript.dll'='ff4921de59adab4f0631651161e175e30bce59f9af980337a77032d933f8f319';'Assembly-CSharp-firstpass.dll'='163922bfb993457ff46ade5988aeba94f28d304f4c18f8e9497a3c94dcec782e'}
    try {
        foreach($name in $hashes.Keys) {
            $entry=@($zip.Entries | Where-Object { $_.FullName.EndsWith('/Managed/'+$name) }); if($entry.Count -ne 1) { throw "Missing or ambiguous original: $name" }
            $file=Join-Path $temp $name; [IO.Compression.ZipFileExtensions]::ExtractToFile($entry[0],$file)
            if((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hashes[$name]) { throw "Original hash mismatch: $name" }
        }
        $managed=Join-Path $GamePath 'eyes-2.2-windows_Data\Managed'
        $snapshot=Join-Path $root ('VanillaRestore-'+[Guid]::NewGuid().ToString('N')); New-Item -ItemType Directory -Force -Path $snapshot | Out-Null
        $paths=@('eyes-2.2-windows_Data\Managed\Assembly-UnityScript.dll','eyes-2.2-windows_Data\Managed\Assembly-CSharp-firstpass.dll','eyes-2.2-windows_Data\Managed\EyesModRuntime.dll','eyes-2.2-windows_Data\Managed\EyesModAPI.dll','Mods\EyesModAPIBootstrap.dll','Mods\EyesModManager.dll','Mods\EyesModAPIBootstrap.modinfo','Mods\EyesModAPIBootstrap.modsettings','Mods\EyesModManager.modinfo')
        $existing=@(); foreach($rel in $paths) { $src=Join-Path $GamePath $rel; if(Test-Path -LiteralPath $src) { $dst=Join-Path $snapshot $rel; New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dst) | Out-Null; Copy-Item -LiteralPath $src -Destination $dst; $existing+=$rel } }
        try {
            foreach($name in $hashes.Keys) { Copy-Item -LiteralPath (Join-Path $temp $name) -Destination (Join-Path $managed $name) -Force }
            foreach($rel in $paths) { if($rel.EndsWith('Assembly-UnityScript.dll') -or $rel.EndsWith('Assembly-CSharp-firstpass.dll')) { continue }; $file=Join-Path $GamePath $rel; if(Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force } }
        } catch { foreach($rel in $existing) { try { Copy-Item -LiteralPath (Join-Path $snapshot $rel) -Destination (Join-Path $GamePath $rel) -Force } catch { Write-Warning "Restore manually: $rel" } }; throw }
        foreach($name in @('EyesSuite-baseline.txt','EyesSuite-latest.txt')) { $file=Join-Path $root $name; if(Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file } }
        Write-Host "Vanilla game assemblies restored. Third-party mods, configs and logs preserved. Backup: $snapshot" -ForegroundColor Green
    } finally { $zip.Dispose(); Remove-Item -LiteralPath $temp -Recurse -Force }
    return
}
$pointer=Join-Path $root $(if($Latest){'EyesSuite-latest.txt'}else{'EyesSuite-baseline.txt'})
if(!(Test-Path -LiteralPath $pointer)) { throw 'No installer backup found. Use -OriginalGameZip with an original Eyes 2.2 archive to restore vanilla.' }
$name=(Get-Content -LiteralPath $pointer -Raw).Trim(); if($name -notmatch '^Suite-[a-zA-Z0-9-]+$') { throw 'Invalid backup pointer.' }
$backup=Join-Path $root $name
$records=ConvertFrom-Json -InputObject (Get-Content -LiteralPath (Join-Path $backup 'manifest.json') -Raw)
$allowed=@('eyes-2.2-windows_Data\Managed\EyesModRuntime.dll','eyes-2.2-windows_Data\Managed\EyesModAPI.dll','Mods\EyesModAPIBootstrap.dll','Mods\EyesModManager.dll','Mods\EyesModManager.modinfo','Mods\EyesModAPIBootstrap.modinfo','Mods\EyesModAPIBootstrap.modsettings','eyes-2.2-windows_Data\Managed\Assembly-CSharp-firstpass.dll','eyes-2.2-windows_Data\Managed\Assembly-UnityScript.dll')
foreach($r in $records) { if($allowed -notcontains $r.Relative) { throw 'Invalid backup manifest.' }; if($r.Existed -and !(Test-Path -LiteralPath (Join-Path $backup $r.Relative))) { throw "Missing backup file: $($r.Relative)" } }
# Restore game assemblies before removing runtime DLLs.
foreach($r in @($records | Sort-Object @{Expression={if($_.Relative -like '*Assembly-*'){0}else{1}}})) {
    $dest=Join-Path $GamePath $r.Relative
    if($r.Existed) { Copy-Item -LiteralPath (Join-Path $backup $r.Relative) -Destination $dest -Force } elseif(Test-Path -LiteralPath $dest) { Remove-Item -LiteralPath $dest -Force }
}
if(!$Latest) { Remove-Item -LiteralPath $pointer; $lp=Join-Path $root 'EyesSuite-latest.txt'; if(Test-Path -LiteralPath $lp) { Remove-Item -LiteralPath $lp } }
Write-Host "Restored files from $backup. Existing mods and configs were not deleted." -ForegroundColor Green
