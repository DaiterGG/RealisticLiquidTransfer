[CmdletBinding()]
param(
    [string]$GamePath = 'D:\SteamLibrary\steamapps\common\Casualties Unknown',
    [switch]$DisableQoL,
    [switch]$DisableTogether,
    [ValidateRange(1, 600)]
    [int]$StartupTimeoutSeconds = 120
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$gameRoot = [System.IO.Path]::GetFullPath($GamePath)
$gameExecutable = Join-Path $gameRoot 'CasualtiesUnknown.exe'
$pluginsRoot = Join-Path $gameRoot 'BepInEx\plugins'
$logPath = Join-Path $gameRoot 'BepInEx\LogOutput.log'

if (-not (Test-Path -LiteralPath $gameExecutable -PathType Leaf)) {
    throw "Game executable not found: $gameExecutable"
}

$mods = @(
    [pscustomobject]@{
        Name = 'QoL Unknown'
        Path = Join-Path $pluginsRoot 'QoL Unknown.dll'
        Disabled = [bool]$DisableQoL
    }
    [pscustomobject]@{
        Name = 'Together'
        Path = Join-Path $pluginsRoot 'Together\CasualtiesMP.dll'
        Disabled = [bool]$DisableTogether
    }
)

foreach ($mod in $mods) {
    $disabledPath = "$($mod.Path).disabled"
    if ((Test-Path -LiteralPath $mod.Path -PathType Leaf) -and
        (Test-Path -LiteralPath $disabledPath -PathType Leaf)) {
        throw "Both enabled and disabled DLLs exist for $($mod.Name): '$($mod.Path)' and '$disabledPath'."
    }
}

$renamedMods = [System.Collections.Generic.List[object]]::new()
$gameProcess = $null

try {
    foreach ($mod in $mods) {
        $disabledPath = "$($mod.Path).disabled"
        $pluginExists = Test-Path -LiteralPath $mod.Path -PathType Leaf
        $disabledExists = Test-Path -LiteralPath $disabledPath -PathType Leaf

        if ($mod.Disabled) {
            if ($pluginExists) {
                Move-Item -LiteralPath $mod.Path -Destination $disabledPath
                Write-Host "Disabled $($mod.Name) for this game run."
            } elseif (-not $disabledExists) {
                Write-Warning "$($mod.Name) plugin DLL was not found; it cannot be disabled."
                continue
            } else {
                Write-Host "$($mod.Name) is already disabled for this launch."
            }

            $renamedMods.Add($mod)
        } elseif ($disabledExists) {
            Move-Item -LiteralPath $disabledPath -Destination $mod.Path
            Write-Host "Restored $($mod.Name) before launch."
        }
    }

    $launchStartedUtc = [System.DateTime]::UtcNow
    $gameProcess = Start-Process `
        -FilePath $gameExecutable `
        -WorkingDirectory $gameRoot `
        -PassThru
    Write-Host "Started Casualties Unknown (PID $($gameProcess.Id))."

    if ($renamedMods.Count -gt 0) {
        $deadline = [System.DateTime]::UtcNow.AddSeconds($StartupTimeoutSeconds)
        $loaderReady = $false

        while ([System.DateTime]::UtcNow -lt $deadline) {
            $gameProcess.Refresh()
            if ($gameProcess.HasExited) {
                break
            }

            if ((Test-Path -LiteralPath $logPath -PathType Leaf) -and
                (Get-Item -LiteralPath $logPath).LastWriteTimeUtc -ge $launchStartedUtc) {
                try {
                    $logContents = Get-Content -LiteralPath $logPath -Raw -ErrorAction Stop
                } catch [System.IO.IOException] {
                    Start-Sleep -Seconds 1
                    continue
                }

                if ($logContents -match 'Chainloader startup complete') {
                    $loaderReady = $true
                    break
                }
            }

            Start-Sleep -Seconds 1
        }

        if ($loaderReady) {
            Write-Host 'BepInEx finished loading plugins; restoring renamed DLLs for future runs.'
        } elseif (-not $gameProcess.HasExited) {
            Write-Warning "BepInEx startup was not confirmed within $StartupTimeoutSeconds seconds. The selected DLLs will stay disabled until the game exits."
            $gameProcess.WaitForExit()
        }
    }
} finally {
    foreach ($mod in $renamedMods) {
        $disabledPath = "$($mod.Path).disabled"
        if (Test-Path -LiteralPath $disabledPath -PathType Leaf) {
            if (Test-Path -LiteralPath $mod.Path -PathType Leaf) {
                throw "Cannot restore $($mod.Name): both '$($mod.Path)' and '$disabledPath' exist."
            }

            Move-Item -LiteralPath $disabledPath -Destination $mod.Path
            Write-Host "Restored $($mod.Name) DLL."
        }
    }
}
