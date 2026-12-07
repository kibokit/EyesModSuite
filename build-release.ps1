param([string]$GamePath=(Join-Path ([Environment]::GetFolderPath('Desktop')) 'eyes-2.2-windows'),[string]$CecilPath='', [string]$OutputDirectory=(Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference='Stop'
$work=Join-Path ([IO.Path]::GetTempPath()) ('EyesRelease-'+[Guid]::NewGuid().ToString('N'))
$build=Join-Path $work 'build';$stage=Join-Path $work 'package'
New-Item -ItemType Directory -Path $work|Out-Null
try {
    & (Join-Path $PSScriptRoot 'install.ps1') -GamePath $GamePath -CecilPath $CecilPath -BuildOnly -CompileFromSource -BuildPath $build
    $files=@(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'release-files.txt') | Where-Object { $_.Trim() -ne '' })
    New-Item -ItemType Directory -Path $stage|Out-Null
    foreach($rel in $files){
        if($rel -notmatch '^[A-Za-z0-9_.-]+(/[A-Za-z0-9_.-]+)*$' -or ($rel.Split('/') -contains '..') -or $rel -match '\.(dll|exe|zip|assets|pdb)$'){throw "Invalid distribution entry: $rel"}
        $src=Join-Path $PSScriptRoot $rel;$dst=Join-Path $stage $rel
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dst)|Out-Null
        Copy-Item -LiteralPath $src -Destination $dst
    }
    $bin=Join-Path $stage 'bin';New-Item -ItemType Directory -Path $bin|Out-Null
    $names=@('EyesModRuntime.dll','EyesModAPI.dll','EyesModAPIBootstrap.dll','EyesModManager.dll','Patcher.exe')
    $sums=@();foreach($name in $names){
        $src=Join-Path $build $name;$dst=Join-Path $bin $name
        Copy-Item -LiteralPath $src -Destination $dst
        $sums+=((Get-FileHash -LiteralPath $dst -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$name)
    }
    $sums|Set-Content -LiteralPath (Join-Path $bin 'SHA256SUMS.txt') -Encoding ASCII
    New-Item -ItemType Directory -Force -Path $OutputDirectory|Out-Null
    $zip=Join-Path $OutputDirectory 'EyesModSuite-1.0.0-rc1-Kibokit-windows.zip'
    # ZipFile includes hidden files, unlike Compress-Archive. No original/modified game assemblies are copied.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    if(Test-Path -LiteralPath $zip){throw "Output already exists: $zip. Move it before rebuilding."}
    [IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip)
    $hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    ($hash+'  '+(Split-Path -Leaf $zip))|Set-Content -LiteralPath ($zip+'.sha256') -Encoding ASCII
    Write-Host "Release: $zip`nSHA256: $hash" -ForegroundColor Green
} finally {Remove-Item -LiteralPath $work -Recurse -Force}
