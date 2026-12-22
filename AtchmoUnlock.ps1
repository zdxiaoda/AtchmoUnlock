# AtchmoUnlock - one script for install / run / uninstall (Windows PowerShell 5.1+).
#
# Usage:
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\AtchmoUnlock.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\AtchmoUnlock.ps1 install [-Source <dir>] [-Dest <dir>] [-Recreate]
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\AtchmoUnlock.ps1 run [game args...]
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\AtchmoUnlock.ps1 uninstall [-Dest <dir>] [-Yes]
#
# By default the original ..\Atchmo folder is NOT modified; the script creates/updates
# a separate ..\AtchmoMod copy (StreamingAssets is shared with an NTFS junction).

param(
    [Parameter(Position = 0)]
    [string]$Action = "",
    [string]$Source = "",
    [string]$Dest = "",
    [switch]$Recreate,
    [switch]$Yes,
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$Rest
)

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
$defaultSource = Join-Path $root "Atchmo"
$defaultDest = if ($env:ATCHMO_MOD_DIR) { $env:ATCHMO_MOD_DIR } else { Join-Path $root "AtchmoMod" }
$dist = Join-Path $here "dist"
$markerName = ".atchmo-mod-install"

function Assert-Dist {
    if (-not (Test-Path (Join-Path $dist "BepInEx\plugins\AtchmoMod\AtchmoMod.dll"))) {
        throw "dist folder is incomplete (missing dist\BepInEx\plugins\AtchmoMod\AtchmoMod.dll). Re-download the release package."
    }
}

function Invoke-Install {
    Assert-Dist
    $src = if ($Source) { $Source } else { $defaultSource }
    $dst = if ($Dest) { $Dest } else { $defaultDest }
    if (-not (Test-Path (Join-Path $src "Atchmo.exe"))) {
        throw "Atchmo.exe not found in source folder: $src"
    }
    $src = (Resolve-Path $src).Path
    if ($src.TrimEnd('\') -ieq $dst.TrimEnd('\')) {
        throw "destination must be a separate copy folder, not the original Atchmo folder"
    }

    Write-Host "Installing AtchmoUnlock"
    Write-Host "  original game : $src"
    Write-Host "  mod copy      : $dst"

    $destExe = Join-Path $dst "Atchmo.exe"
    $junction = Join-Path $dst "Atchmo_Data\StreamingAssets"

    if ($Recreate -and (Test-Path $dst)) {
        if (Test-Path $junction) { cmd /c rmdir "$junction" | Out-Null }
        Remove-Item -Path $dst -Recurse -Force
    }

    if (-not (Test-Path $destExe)) {
        New-Item -ItemType Directory -Path $dst -Force | Out-Null
        $srcStreaming = Join-Path $src "Atchmo_Data\StreamingAssets"
        & robocopy $src $dst /E /XD $srcStreaming /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "robocopy failed with exit code $LASTEXITCODE" }
        if (-not (Test-Path $junction)) {
            New-Item -ItemType Junction -Path $junction -Target $srcStreaming | Out-Null
        }
        Write-Host "StreamingAssets linked (no extra disk space used)."
    } else {
        Write-Host "Existing copy found, updating mod files only."
    }

    & robocopy $dist $dst /E /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy overlay failed with exit code $LASTEXITCODE" }
    Set-Content -Path (Join-Path $dst $markerName) -Value "" -Encoding ASCII

    Write-Host ""
    Write-Host "Install complete. Start the game with:"
    Write-Host "    powershell -NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" run"
    Write-Host ""
    Write-Host "Logs     : $(Join-Path $dst 'BepInEx\LogOutput.log')"
    Write-Host "Settings : $(Join-Path $dst 'BepInEx\config\com.tacitly.atchnomod.cfg')"
}

function Invoke-Run {
    $game = $defaultDest
    $exe = Join-Path $game "Atchmo.exe"
    if (-not (Test-Path $exe)) {
        throw "modded copy not found at $game. Run install first."
    }
    if ($Rest -and $Rest.Count -gt 0) {
        Start-Process -FilePath $exe -WorkingDirectory $game -ArgumentList $Rest
    } else {
        Start-Process -FilePath $exe -WorkingDirectory $game
    }
}

function Invoke-Uninstall {
    $target = if ($Dest) { $Dest } else { $defaultDest }
    if (-not (Test-Path $target)) {
        Write-Host "Nothing to uninstall: $target does not exist."
        return
    }
    if ((Get-Item $target).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "$target is a junction/symlink; refusing to delete it."
    }
    $targetReal = (Resolve-Path $target).Path
    $rootReal = (Resolve-Path $root).Path
    $hereReal = (Resolve-Path $here).Path
    $srcReal = if (Test-Path $defaultSource) { (Resolve-Path $defaultSource).Path } else { "" }
    $driveRoot = [IO.Path]::GetPathRoot($targetReal)

    if ($targetReal.TrimEnd('\') -ieq $rootReal.TrimEnd('\') -or
        $targetReal.TrimEnd('\') -ieq $hereReal.TrimEnd('\') -or
        ($srcReal -and $targetReal.TrimEnd('\') -ieq $srcReal.TrimEnd('\')) -or
        $targetReal.TrimEnd('\') -ieq $driveRoot.TrimEnd('\') -or
        $targetReal.TrimEnd('\') -ieq $env:USERPROFILE.TrimEnd('\')) {
        throw "refusing to delete protected directory: $targetReal"
    }
    if (-not (Test-Path (Join-Path $targetReal "Atchmo.exe")) -or
        (-not (Test-Path (Join-Path $targetReal "winhttp.dll")) -and -not (Test-Path (Join-Path $targetReal "BepInEx")))) {
        throw "$targetReal does not look like an AtchmoMod install copy (missing Atchmo.exe / BepInEx). Refusing to delete."
    }
    if (-not (Test-Path (Join-Path $targetReal $markerName))) {
        Write-Host "warning: marker $markerName not found; deleting after safety checks."
    }
    if (-not $Yes) {
        $answer = Read-Host "Delete $targetReal ? [y/N]"
        if ($answer -notmatch '^(y|yes)$') {
            Write-Host "Cancelled."
            return
        }
    }

    $junction = Join-Path $targetReal "Atchmo_Data\StreamingAssets"
    if ((Test-Path $junction) -and ((Get-Item $junction).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        cmd /c rmdir "$junction" | Out-Null
    }
    Remove-Item -Path $targetReal -Recurse -Force
    Write-Host "Removed: $targetReal"
    Write-Host "Original game folder was not modified."
    Write-Host "Game saves/settings under AppData\LocalLow were kept."
}

function Show-Usage {
    Write-Host "AtchmoUnlock usage:"
    Write-Host "  .\AtchmoUnlock.ps1                 interactive menu"
    Write-Host "  .\AtchmoUnlock.ps1 install [-Source dir] [-Dest dir] [-Recreate]"
    Write-Host "  .\AtchmoUnlock.ps1 run [game args...]"
    Write-Host "  .\AtchmoUnlock.ps1 uninstall [-Dest dir] [-Yes]"
}

try {
    $act = $Action.Trim().ToLowerInvariant()
    if ($act -eq "") {
        while ($true) {
            Write-Host ""
            Write-Host "AtchmoUnlock"
            Write-Host "  1) Install / update mod copy (Atchmo -> AtchmoMod)"
            Write-Host "  2) Start game"
            Write-Host "  3) Uninstall (remove AtchmoMod copy)"
            Write-Host "  0) Exit"
            $choice = Read-Host "Choose [0-3]"
            switch ($choice) {
                "1" { Invoke-Install; break }
                "2" { Invoke-Run; break }
                "3" { Invoke-Uninstall; break }
                { $_ -eq "0" -or $_ -eq "q" } { return }
                default { Write-Host "Invalid choice." }
            }
        }
    }
    switch ($act) {
        "install" { Invoke-Install }
        "run" { Invoke-Run }
        "uninstall" { Invoke-Uninstall }
        "remove" { Invoke-Uninstall }
        "help" { Show-Usage }
        "-h" { Show-Usage }
        "--help" { Show-Usage }
        default { Show-Usage; exit 1 }
    }
}
catch {
    Write-Host ("error: " + $_.Exception.Message) -ForegroundColor Red
    exit 1
}
