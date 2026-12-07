param([Parameter(Mandatory=$true)][string]$Source,[Parameter(Mandatory=$true)][string]$Destination,[Parameter(Mandatory=$true)][string[]]$Names)
$ErrorActionPreference='Stop'
$manifest=Get-Content -LiteralPath (Join-Path $Source 'SHA256SUMS.txt') -Raw
foreach($name in $Names){
    $file=Join-Path $Source $name
    $pattern='(?m)^([a-fA-F0-9]{64})  '+[regex]::Escape($name)+'\r?$'
    $matchesFound=[regex]::Matches($manifest,$pattern)
    if($matchesFound.Count -ne 1 -or !(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing binary or checksum: $name"}
    if((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $matchesFound[0].Groups[1].Value){throw "Checksum mismatch: $name"}
}
foreach($name in $Names){Copy-Item -LiteralPath (Join-Path $Source $name) -Destination (Join-Path $Destination $name)}
