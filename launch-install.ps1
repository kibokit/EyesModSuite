$ErrorActionPreference='Stop'
try {
    $default=Join-Path ([Environment]::GetFolderPath('Desktop')) 'eyes-2.2-windows'
    Write-Host "Game folder (Enter = $default)"
    $game=Read-Host 'Path'
    if([string]::IsNullOrWhiteSpace($game)){$game=$default}else{$game=$game.Trim().Trim('"')}
    Write-Host 'Close the game. A dry build/patch check will run before installation.'
    & (Join-Path $PSScriptRoot 'install.ps1') -GamePath $game -BuildOnly
    if((Read-Host 'Type YES to install') -ceq 'YES'){
        & (Join-Path $PSScriptRoot 'install.ps1') -GamePath $game
    }else{Write-Host 'Cancelled; game unchanged.'}
} catch {Write-Host $_ -ForegroundColor Red;exit 1}
