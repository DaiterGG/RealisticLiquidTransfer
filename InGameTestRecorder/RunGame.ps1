[CmdletBinding()]
param(
    [string]$GamePath = 'D:\SteamLibrary\steamapps\common\Casualties Unknown',
    [switch]$DisableQoL,
    [switch]$DisableTogether,
    [switch]$DisableExternalMods,
    [switch]$PassThru,
    [string[]]$GameArguments = @(),
    [ValidateSet('Normal', 'Minimized', 'Maximized', 'Hidden')]
    [string]$WindowStyle = 'Normal',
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
$testPluginPaths = @(
    [System.IO.Path]::GetFullPath((Join-Path $pluginsRoot 'RealisticLiquidTransfer.dll'))
    [System.IO.Path]::GetFullPath((Join-Path $pluginsRoot 'InGameTestRecorder.dll'))
)

$renamedMods = [System.Collections.Generic.List[object]]::new()
$gameProcess = $null

try {
    if ($DisableExternalMods) {
        $externalPlugins = Get-ChildItem -LiteralPath $pluginsRoot -Filter '*.dll' -File -Recurse |
            Where-Object { $testPluginPaths -notcontains $_.FullName }
        foreach ($plugin in $externalPlugins) {
            $disabledPath = "$($plugin.FullName).disabled"
            if (Test-Path -LiteralPath $disabledPath -PathType Leaf) {
                $disabledPath = "$($plugin.FullName).disabled-run-$([guid]::NewGuid().ToString('N'))"
            }

            Move-Item -LiteralPath $plugin.FullName -Destination $disabledPath
            Write-Host "Disabled external plugin $($plugin.FullName)."
            $renamedMods.Add([pscustomobject]@{
                Name = $plugin.Name
                Path = $plugin.FullName
                DisabledPath = $disabledPath
            })
        }
    } else {
        foreach ($mod in $mods) {
            $pluginExists = Test-Path -LiteralPath $mod.Path -PathType Leaf

            if ($mod.Disabled) {
                if ($pluginExists) {
                    $disabledPath = "$($mod.Path).disabled"
                    if (Test-Path -LiteralPath $disabledPath -PathType Leaf) {
                        $disabledPath = "$($mod.Path).disabled-run-$([guid]::NewGuid().ToString('N'))"
                    }

                    Move-Item -LiteralPath $mod.Path -Destination $disabledPath
                    Write-Host "Disabled $($mod.Name) for this game run."
                    $renamedMods.Add([pscustomobject]@{
                        Name = $mod.Name
                        Path = $mod.Path
                        DisabledPath = $disabledPath
                    })
                }
            }
        }
    }

    $launchStartedUtc = [System.DateTime]::UtcNow
    $startParameters = @{
        FilePath = $gameExecutable
        WorkingDirectory = $gameRoot
        PassThru = $true
        WindowStyle = $WindowStyle
    }
    if ($GameArguments.Count -gt 0) {
        $startParameters.ArgumentList = $GameArguments
    }

    $gameProcess = Start-Process @startParameters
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
        $disabledPath = $mod.DisabledPath
        if (Test-Path -LiteralPath $disabledPath -PathType Leaf) {
            if (Test-Path -LiteralPath $mod.Path -PathType Leaf) {
                throw "Cannot restore $($mod.Name): both '$($mod.Path)' and '$disabledPath' exist."
            }

            Move-Item -LiteralPath $disabledPath -Destination $mod.Path
            Write-Host "Restored $($mod.Name) DLL."
        }
    }
}

if ($PassThru -and $gameProcess) {
    Write-Output $gameProcess.Id
}
