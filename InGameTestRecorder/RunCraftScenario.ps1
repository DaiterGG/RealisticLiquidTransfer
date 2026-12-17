[CmdletBinding()]
param(
    [string]$GamePath = 'D:\SteamLibrary\steamapps\common\Casualties Unknown',
    [ValidatePattern('^[a-z0-9][a-z0-9-]*$')]
    [string]$ScenarioName = 'tutorial-craft-glowfruit-biochem',
    [switch]$NonSteamHost,
    [switch]$HostClient,
    [switch]$ExpectedNoCraft,
    [switch]$TutorialMultiGlowfruit,
    [switch]$TutorialGroundGlowfruitDeletion,
    [switch]$EnableBottlesNowWithCaps,
    [switch]$CerealCraft,
    [switch]$DisableQoL,
    [switch]$DisableTogether,
    [switch]$DisableExternalMods,
    [switch]$Fullscreen,
    [ValidateRange(30, 600)]
    [int]$ScenarioTimeoutSeconds = 240
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$gameRoot = [System.IO.Path]::GetFullPath($GamePath)
$repoRoot = Split-Path -Parent $PSScriptRoot
$pluginsRoot = Join-Path $gameRoot 'BepInEx\plugins'
$configRoot = Join-Path $gameRoot 'BepInEx\config'
$gameSettingsPath = Join-Path $env:USERPROFILE 'AppData\LocalLow\Orsoniks\CasualtiesUnknown\settings.json'
$scenarioRoot = Join-Path $configRoot 'InGameTestRecorder\Scenarios'
$scenarioPath = Join-Path $scenarioRoot "$scenarioName.csv"
$configPath = Join-Path $configRoot 'com.liquidtransfer.ingametestrecorder.cfg'
$mainLogPath = Join-Path $gameRoot 'BepInEx\LogOutput.log'
$debugLogRoot = Join-Path $gameRoot 'BepInEx\LogOutput'
$gameExecutable = Join-Path $gameRoot 'CasualtiesUnknown.exe'
$launcherPath = Join-Path $PSScriptRoot 'RunGame.ps1'
$rltPluginPath = Join-Path $pluginsRoot 'RealisticLiquidTransfer.dll'
$recorderPluginPath = Join-Path $pluginsRoot 'InGameTestRecorder.dll'
$bottlesNowWithCapsSourcePath = Join-Path $gameRoot 'BepInEx\BottlesNowWithCaps.dll'
$bottlesNowWithCapsPluginPath = Join-Path $pluginsRoot 'BottlesNowWithCaps.dll'
$bottlesNowWithCapsConfigPath = Join-Path $configRoot 'BottlesNowWithCaps.cfg'
$rltBuildPath = Join-Path $repoRoot 'bin\Release\net48\RealisticLiquidTransfer.dll'
$recorderBuildPath = Join-Path $repoRoot 'InGameTestRecorder\bin\Release\net48\InGameTestRecorder.dll'
$sourceScenarioPath = Join-Path $PSScriptRoot "Scenarios\$scenarioName.csv"
$profileName = if ($HostClient) {
    'non-Steam host/client'
} elseif ($DisableExternalMods) {
    'with only the test plugins'
} elseif ($DisableQoL -and $DisableTogether) {
    'without QoL or Together'
} elseif ($DisableQoL) {
    'without QoL'
} else {
    'with QoL'
}
$gameProcessId = $null
$hostProcessId = $null
$clientProcessId = $null
$clientGameRoot = $null
$hostScenarioLogPath = $null
$clientScenarioLogPath = $null
$scenarioRunLogRoot = Join-Path (Split-Path -Parent $gameSettingsPath) 'InGameTestRecorder\Runs'
$runLogDirectory = $null
$runStartedUtc = [datetime]::MinValue
$scenarioResult = $null
$hostResult = $null
$clientResult = $null
$hostPassObservedAt = $null
$clientPassObservedAt = $null
$clientShutdownSignalPath = $null
$hostShutdownSignalPath = $null
$previousHostClientShutdownSignal = [System.Environment]::GetEnvironmentVariable(
    'RLT_HOST_CLIENT_SHUTDOWN_SIGNAL',
    [System.EnvironmentVariableTarget]::Process)
$debugBuildAttempted = $false
$installationModified = $false
$scenarioRootExisted = Test-Path -LiteralPath $scenarioRoot -PathType Container
$backupRoot = $null

if (-not (Test-Path -LiteralPath $gameExecutable -PathType Leaf)) {
    throw "Game executable not found: $gameExecutable"
}
if ($TutorialMultiGlowfruit -and ($NonSteamHost -or $HostClient)) {
    throw 'The local tutorial multi-fruit scenario cannot be combined with multiplayer launch modes.'
}
if ($TutorialGroundGlowfruitDeletion -and
    ($NonSteamHost -or $HostClient -or $TutorialMultiGlowfruit)) {
    throw 'The local ground-fruit deletion scenario cannot be combined with other launch modes.'
}
if ($ExpectedNoCraft -and -not $HostClient) {
    throw 'ExpectedNoCraft can only be used with the host/client runner.'
}
if ($CerealCraft -and -not $HostClient) {
    throw 'CerealCraft can only be used with the host/client runner.'
}
if ($CerealCraft -and $ScenarioName -notin @(
        'nonsteam-host-client-cereal-craft-without-qol',
        'nonsteam-host-client-cereal-craft-qol-intermediate')) {
    throw 'CerealCraft requires one of the registered host/client cereal scenarios.'
}
if ($EnableBottlesNowWithCaps -and $NonSteamHost) {
    throw 'The Bottles Now With Caps scenario requires either single-player or host/client launch mode.'
}
if ($DisableTogether -and ($NonSteamHost -or $HostClient)) {
    throw 'Together cannot be disabled for a multiplayer launch.'
}
if ($DisableExternalMods -and ($NonSteamHost -or $HostClient)) {
    throw 'External mods cannot be disabled for a multiplayer launch.'
}
if (-not (Test-Path -LiteralPath $pluginsRoot -PathType Container)) {
    throw "BepInEx plugin directory not found: $pluginsRoot"
}
if (-not (Test-Path -LiteralPath $sourceScenarioPath -PathType Leaf)) {
    throw "Crafting scenario not found: $sourceScenarioPath"
}
if ($EnableBottlesNowWithCaps -and
    -not (Test-Path -LiteralPath $bottlesNowWithCapsSourcePath -PathType Leaf)) {
    throw "Bottles Now With Caps DLL was not found at its installed path: $bottlesNowWithCapsSourcePath"
}
if (-not (Test-Path -LiteralPath $launcherPath -PathType Leaf)) {
    throw "Game launcher not found: $launcherPath"
}
if (Get-Process -Name 'CasualtiesUnknown' -ErrorAction SilentlyContinue) {
    throw 'Close Casualties Unknown before running a crafting test.'
}

$managedFiles = @(
    @{ Path = $rltPluginPath; BackupName = 'RealisticLiquidTransfer.dll'; Existed = $false; RestoreAfterTest = $true }
    @{ Path = $recorderPluginPath; BackupName = 'InGameTestRecorder.dll'; Existed = $false; RestoreAfterTest = $false }
    @{ Path = $configPath; BackupName = 'recorder.cfg'; Existed = $false; RestoreAfterTest = $true }
    @{ Path = $mainLogPath; BackupName = 'LogOutput.log'; Existed = $false; RestoreAfterTest = $true }
    @{ Path = $scenarioPath; BackupName = 'scenario.csv'; Existed = $false; RestoreAfterTest = $true }
)
if ($EnableBottlesNowWithCaps) {
    $managedFiles += @(
        @{ Path = $bottlesNowWithCapsPluginPath; BackupName = 'BottlesNowWithCaps.plugins.dll'; Existed = $false; RestoreAfterTest = $true }
        @{ Path = $bottlesNowWithCapsConfigPath; BackupName = 'BottlesNowWithCaps.cfg'; Existed = $false; RestoreAfterTest = $true }
    )
}

$priorDebugLogPaths = @()
if (Test-Path -LiteralPath $debugLogRoot -PathType Container) {
    $priorDebugLogPaths = @(
        Get-ChildItem -LiteralPath $debugLogRoot -Filter 'RealisticLiquidTransfer-debug-*.log' -File |
            ForEach-Object FullName
    )
}

function Invoke-ReleaseBuild {
    param(
        [Parameter(Mandatory)]
        [string]$ProjectPath,
        [string[]]$AdditionalProperties = @()
    )

    $buildArguments = @('build', $ProjectPath, '-c', 'Release', "-p:GamePath=$gameRoot") + $AdditionalProperties
    & dotnet @buildArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Build of '$ProjectPath' failed with exit code $LASTEXITCODE."
    }
}

function Stop-GameProcess {
    param(
        [Parameter(Mandatory)]
        [int]$ProcessId,
        [ValidateRange(1, 120)]
        [int]$TimeoutSeconds = 20,
        [switch]$CloseRequested,
        [switch]$WaitOnly
    )

    if (-not $CloseRequested -and -not $WaitOnly) {
        $process = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
        if ($process -and $process.CloseMainWindow()) {
            $CloseRequested = $true
        }
    }

    if ($CloseRequested -or $WaitOnly) {
        try {
            Wait-Process -Id $ProcessId -Timeout $TimeoutSeconds -ErrorAction Stop
        } catch {
            if (-not (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue)) {
                return $true
            }
        }

        if (-not (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue)) {
            return $true
        }
    }

    if (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue) {
        Write-Host "Graceful shutdown did not finish for game process $ProcessId; forcing stop."
        Stop-Process -Id $ProcessId -Force -ErrorAction Stop
    }

    try {
        Wait-Process -Id $ProcessId -Timeout $TimeoutSeconds -ErrorAction Stop
    } catch {
        if (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue) {
            return $false
        }
    }

    return -not [bool](Get-Process -Id $ProcessId -ErrorAction SilentlyContinue)
}

function Set-GameFullscreenPreference {
    if (-not (Test-Path -LiteralPath $gameSettingsPath -PathType Leaf)) {
        Write-Host 'No saved game settings found; the game defaults to fullscreen.'
        return
    }

    $gameSettings = Get-Content -LiteralPath $gameSettingsPath -Raw | ConvertFrom-Json
    $settingsEntries = if ($gameSettings -is [array]) {
        $gameSettings
    } elseif ($gameSettings.value -is [array]) {
        $gameSettings.value
    } else {
        throw "Unrecognized settings format in '$gameSettingsPath'."
    }

    $fullscreenSettings = @($settingsEntries | Where-Object { $_.name -eq 'fullscreen' })
    if ($fullscreenSettings.Count -ne 1) {
        throw "Expected one fullscreen preference in '$gameSettingsPath', found $($fullscreenSettings.Count)."
    }

    $fullscreenSettings[0].value = $true
    $settingsJson = ConvertTo-Json -InputObject $gameSettings -Depth 100
    [System.IO.File]::WriteAllText(
        $gameSettingsPath,
        $settingsJson,
        [System.Text.UTF8Encoding]::new($false))
    Write-Host 'Set the saved game display mode to fullscreen.'
}

function Find-ScenarioRunLog {
    param(
        [Parameter(Mandatory)]
        [int]$ProcessId,
        [Parameter(Mandatory)]
        [datetime]$StartedUtc
    )

    if (-not (Test-Path -LiteralPath $scenarioRunLogRoot -PathType Container)) {
        return $null
    }

    Get-ChildItem -LiteralPath $scenarioRunLogRoot -Filter "$scenarioName-$ProcessId-*.log" -File |
        Where-Object { $_.LastWriteTimeUtc -ge $StartedUtc } |
        Sort-Object LastWriteTimeUtc -Descending |
        Select-Object -First 1
}

function Test-GlowfruitCraftResult {
    param(
        [Parameter(Mandatory)]
        [int]$ProcessId,
        [Parameter(Mandatory)]
        [string]$LogRoot,
        [Parameter(Mandatory)]
        [ValidateSet('Host', 'Client')]
        [string]$ExpectedRoute
    )

    $liquidLog = Get-ChildItem `
        -LiteralPath $LogRoot `
        -Filter "RealisticLiquidTransfer-debug-$ProcessId-*.log" `
        -File `
        -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTimeUtc -ge $runStartedUtc } |
        Sort-Object LastWriteTimeUtc -Descending |
        Select-Object -First 1
    if (-not $liquidLog) {
        return $false
    }

    try {
        $liquidLogText = Get-Content -LiteralPath $liquidLog.FullName -Raw -ErrorAction Stop
    } catch [System.IO.IOException] {
        return $false
    }

    $resultPattern = 'Multiplayer Glowfruit source \d+: gameYield=[\d.]+ ml, minigameLoss=[\d.]+ ml, drained=[\d.]+ ml, route=' + [regex]::Escape($ExpectedRoute)
    return $liquidLogText -match $resultPattern
}

function Initialize-ClientGameRoot {
    param(
        [Parameter(Mandatory)]
        [string]$DestinationPath
    )

    New-Item -ItemType Directory -Path $DestinationPath | Out-Null
    Get-ChildItem -LiteralPath $gameRoot -File -Force |
        Where-Object { $_.Name -ne 'steam_appid.txt' -and $_.Name -notlike 'preloader_*.log' } |
        Copy-Item -Destination $DestinationPath
    Copy-Item -LiteralPath (Join-Path $gameRoot 'BepInEx') -Destination $DestinationPath -Recurse

    foreach ($directoryName in @('CasualtiesUnknown_Data', 'MonoBleedingEdge')) {
        New-Item `
            -ItemType Junction `
            -Path (Join-Path $DestinationPath $directoryName) `
            -Target (Join-Path $gameRoot $directoryName) | Out-Null
    }
}

function Copy-HostClientLogs {
    if (-not $runLogDirectory) {
        return
    }

    foreach ($entry in @(
        @{
            Role = 'host'
            ProcessId = $hostProcessId
            ScenarioLog = $hostScenarioLogPath
            DebugLogRoot = $debugLogRoot
        }
        @{
            Role = 'client'
            ProcessId = $clientProcessId
            ScenarioLog = $clientScenarioLogPath
            DebugLogRoot = Join-Path $clientGameRoot 'BepInEx\LogOutput'
        }
    )) {
        if (-not $entry.ProcessId) {
            continue
        }

        if ($entry.ScenarioLog -and (Test-Path -LiteralPath $entry.ScenarioLog -PathType Leaf)) {
            Copy-Item -LiteralPath $entry.ScenarioLog -Destination (Join-Path $runLogDirectory "$($entry.Role)-scenario.log") -Force
        }

        $liquidLog = Get-ChildItem `
            -LiteralPath $entry.DebugLogRoot `
            -Filter "RealisticLiquidTransfer-debug-$($entry.ProcessId)-*.log" `
            -File `
            -ErrorAction SilentlyContinue |
            Where-Object { $_.LastWriteTimeUtc -ge $runStartedUtc } |
            Sort-Object LastWriteTimeUtc -Descending |
            Select-Object -First 1
        if ($liquidLog) {
            Copy-Item -LiteralPath $liquidLog.FullName -Destination (Join-Path $runLogDirectory "$($entry.Role)-liquid.log") -Force
        }
    }

    $summary = @(
        "Scenario: $scenarioName"
        "Host PID: $hostProcessId"
        "Client PID: $clientProcessId"
        "Result: $scenarioResult"
        "Host scenario log: $(Join-Path $runLogDirectory 'host-scenario.log')"
        "Host liquid log: $(Join-Path $runLogDirectory 'host-liquid.log')"
        "Host Unity log: $(Join-Path $runLogDirectory 'host-unity.log')"
        "Client scenario log: $(Join-Path $runLogDirectory 'client-scenario.log')"
        "Client liquid log: $(Join-Path $runLogDirectory 'client-liquid.log')"
        "Client Unity log: $(Join-Path $runLogDirectory 'client-unity.log')"
    )
    [System.IO.File]::WriteAllLines(
        (Join-Path $runLogDirectory 'summary.txt'),
        $summary,
        [System.Text.UTF8Encoding]::new($false))
}

try {
    Push-Location $repoRoot
    try {
        $debugBuildAttempted = $true
        Invoke-ReleaseBuild `
            -ProjectPath '.\RealisticLiquidTransfer.csproj' `
            -AdditionalProperties @('-p:EnableDebugLogging=true')
        Invoke-ReleaseBuild -ProjectPath '.\InGameTestRecorder\InGameTestRecorder.csproj'
    } finally {
        Pop-Location
    }

    $captureDirectory = Join-Path (Split-Path -Parent $gameSettingsPath) 'InGameTestRecorder\Captures'
    if (Test-Path -LiteralPath $captureDirectory -PathType Container) {
        $captureNamePattern = '^' + [regex]::Escape($scenarioName) + '-\d{8}-\d{6}-\d{3}\.png$'
        Get-ChildItem -LiteralPath $captureDirectory -Filter "$scenarioName-*.png" -File |
            Where-Object { $_.Name -match $captureNamePattern } |
            ForEach-Object {
                Remove-Item -LiteralPath $_.FullName -Force -ErrorAction Stop
                Write-Host "Removed previous screenshot '$($_.Name)'."
            }
    }

    $backupRoot = Join-Path $env:TEMP ("rlt-craft-test-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $backupRoot | Out-Null
    foreach ($managedFile in $managedFiles) {
        $managedFile.Existed = Test-Path -LiteralPath $managedFile.Path -PathType Leaf
    }
    foreach ($managedFile in $managedFiles) {
        if ($managedFile.Existed) {
            Copy-Item -LiteralPath $managedFile.Path -Destination (Join-Path $backupRoot $managedFile.BackupName)
        }
    }

    $installationModified = $true
    New-Item -ItemType Directory -Path $scenarioRoot -Force | Out-Null
    Copy-Item -LiteralPath $rltBuildPath -Destination $rltPluginPath -Force
    Copy-Item -LiteralPath $recorderBuildPath -Destination $recorderPluginPath -Force
    Copy-Item -LiteralPath $sourceScenarioPath -Destination $scenarioPath -Force
    if ($EnableBottlesNowWithCaps) {
        Copy-Item -LiteralPath $bottlesNowWithCapsSourcePath -Destination $bottlesNowWithCapsPluginPath -Force
        $bottlesNowWithCapsTestConfig = @'
[General]
EnableMod = true
AutoSealNewContainers = true

[Inventory]
FullInventoryCapBehavior = WarnAndKeepSealed

[Diagnostics]
EnableDebugLogging = true
'@
        [System.IO.File]::WriteAllText(
            $bottlesNowWithCapsConfigPath,
            $bottlesNowWithCapsTestConfig + "`r`n",
            [System.Text.UTF8Encoding]::new($false))
    }

    if ($managedFiles[2].Existed) {
        $configText = [System.IO.File]::ReadAllText($configPath)
        $configText = [System.Text.RegularExpressions.Regex]::Replace(
            $configText,
            '(?m)^Auto Run Scenario =.*$',
            "Auto Run Scenario = $scenarioName")
    } else {
        $configText = "[Playback]`r`nAuto Run Scenario = $scenarioName`r`n"
    }
    [System.IO.File]::WriteAllText($configPath, $configText, [System.Text.UTF8Encoding]::new($false))

    $runStartedUtc = [System.DateTime]::UtcNow
    $sawScenarioStart = $false
    $mainLogText = ''
    if ($HostClient) {
        $runLogDirectory = Join-Path $repoRoot (
            'obj\liquid-multiplayer-scenarios\host-client-' +
            [System.DateTime]::Now.ToString('yyyyMMdd-HHmmss-fff'))
        New-Item -ItemType Directory -Path $runLogDirectory -Force | Out-Null
        $clientShutdownSignalPath = Join-Path $runLogDirectory 'shutdown-client.signal'
        $hostShutdownSignalPath = Join-Path $runLogDirectory 'shutdown-host.signal'
        $env:RLT_HOST_CLIENT_SHUTDOWN_SIGNAL = $clientShutdownSignalPath

        $hostUnityLogPath = Join-Path $runLogDirectory 'host-unity.log'
        $clientGameRoot = Join-Path $runLogDirectory 'client-game'
        Initialize-ClientGameRoot -DestinationPath $clientGameRoot
        $clientUnityLogPath = Join-Path $runLogDirectory 'client-unity.log'
        $hostArguments = @(
            '-screen-fullscreen', '0',
            '-screen-width', '640',
            '-screen-height', '360',
            '-screen-position', '0', '0',
            '-logFile', $hostUnityLogPath,
            '--mp-ip-port', '127.0.0.1:7790',
            '--mp-setname', 'RLT_Host',
            '--mp-setrule', 'LateJoinAllowed', '1',
            '--mp-starthost',
            '--mp-immidiate-start',
            '--mp-nosteam',
            '--mp-verbose')
        $hostLauncherParameters = @{
            GamePath = $gameRoot
            PassThru = $true
            GameArguments = $hostArguments
        }
        if ($DisableQoL) {
            $hostLauncherParameters.DisableQoL = $true
        }
        $env:RLT_HOST_CLIENT_SHUTDOWN_SIGNAL = $hostShutdownSignalPath
        $hostLaunchedProcessId = & $launcherPath @hostLauncherParameters
        if (-not $hostLaunchedProcessId) {
            throw 'Game launcher did not return a host process ID.'
        }
        $hostProcessId = [int]$hostLaunchedProcessId

        $hostReadyDeadline = [System.DateTime]::UtcNow.AddSeconds([Math]::Min($ScenarioTimeoutSeconds, 90))
        $hostReady = $false
        while ([System.DateTime]::UtcNow -lt $hostReadyDeadline) {
            if (-not (Get-Process -Id $hostProcessId -ErrorAction SilentlyContinue)) {
                throw 'The host exited before becoming ready for its client.'
            }

            if (-not $hostScenarioLogPath) {
                $hostScenarioLogPath = Find-ScenarioRunLog -ProcessId $hostProcessId -StartedUtc $runStartedUtc |
                    Select-Object -ExpandProperty FullName -ErrorAction SilentlyContinue
            }
            if ($hostScenarioLogPath -and (Test-Path -LiteralPath $hostScenarioLogPath -PathType Leaf)) {
                try {
                    $hostReadyLog = Get-Content -LiteralPath $hostScenarioLogPath -Raw -ErrorAction Stop
                } catch [System.IO.IOException] {
                    Start-Sleep -Milliseconds 250
                    continue
                }

                if ($hostReadyLog -match 'RESULT=FAIL') {
                    throw "The host scenario failed before client launch; see $hostScenarioLogPath."
                }
                if (($hostReadyLog -match 'WAITING_FOR=client join readiness') -or
                    ($hostReadyLog -match 'WAITING_FOR=non-Steam host/client gameplay') -or
                    ($hostReadyLog -match 'Scenario verified the non-Steam host/client session has two players')) {
                    $hostReady = $true
                    break
                }
            }

            Start-Sleep -Milliseconds 250
        }
        if (-not $hostReady) {
            throw 'The host did not become ready for a client before the startup deadline.'
        }

        $clientArguments = @(
            '-screen-fullscreen', '0',
            '-screen-width', '640',
            '-screen-height', '360',
            '-screen-position', '660', '0',
            '-logFile', $clientUnityLogPath,
            '--mp-ip-port', '127.0.0.1:7790',
            '--mp-setname', 'RLT_Client',
            '--mp-immidiate-start',
            '--mp-startclient',
            '--mp-nosteam',
            '--mp-verbose')
        $clientLauncherParameters = @{
            GamePath = $clientGameRoot
            PassThru = $true
            GameArguments = $clientArguments
            WindowStyle = 'Minimized'
        }
        if ($DisableQoL) {
            $clientLauncherParameters.DisableQoL = $true
        }
        $env:RLT_HOST_CLIENT_SHUTDOWN_SIGNAL = $clientShutdownSignalPath
        $clientLaunchedProcessId = & $launcherPath @clientLauncherParameters
        if (-not $clientLaunchedProcessId) {
            throw 'Game launcher did not return a client process ID.'
        }
        $clientProcessId = [int]$clientLaunchedProcessId
        $deadline = [System.DateTime]::UtcNow.AddSeconds($ScenarioTimeoutSeconds)
        while ([System.DateTime]::UtcNow -lt $deadline) {
            if (-not $hostScenarioLogPath) {
                $hostScenarioLogPath = Find-ScenarioRunLog -ProcessId $hostProcessId -StartedUtc $runStartedUtc |
                    Select-Object -ExpandProperty FullName -ErrorAction SilentlyContinue
            }
            if (-not $clientScenarioLogPath) {
                $clientScenarioLogPath = Find-ScenarioRunLog -ProcessId $clientProcessId -StartedUtc $runStartedUtc |
                    Select-Object -ExpandProperty FullName -ErrorAction SilentlyContinue
            }

            foreach ($entry in @(
                @{
                    ProcessId = $hostProcessId
                    LogPath = $hostScenarioLogPath
                    Role = 'host'
                    LiquidLogRoot = $debugLogRoot
                    LiquidRoute = 'Host'
                }
                @{
                    ProcessId = $clientProcessId
                    LogPath = $clientScenarioLogPath
                    Role = 'client'
                    LiquidLogRoot = (Join-Path $clientGameRoot 'BepInEx\LogOutput')
                    LiquidRoute = 'Client'
                }
            )) {
                if (-not $entry.LogPath -or -not (Test-Path -LiteralPath $entry.LogPath -PathType Leaf)) {
                    if (-not (Get-Process -Id $entry.ProcessId -ErrorAction SilentlyContinue)) {
                        $scenarioResult = "$($entry.Role) process exited before creating its scenario log."
                        break
                    }

                    continue
                }

                try {
                    $runLogText = Get-Content -LiteralPath $entry.LogPath -Raw -ErrorAction Stop
                } catch [System.IO.IOException] {
                    continue
                }

                if ($runLogText -match 'RESULT=FAIL') {
                    if ($EnableBottlesNowWithCaps) {
                        if ($entry.Role -eq 'host') {
                            $hostResult = "failed; see $($entry.LogPath)"
                        } else {
                            $clientResult = "failed; see $($entry.LogPath)"
                        }
                    } else {
                        $scenarioResult = "$($entry.Role) replay failed; see $($entry.LogPath)"
                        break
                    }
                }
                if ($runLogText -match 'RESULT=PASS' -and $runLogText -notmatch 'RESULT=FAIL') {
                    if ($entry.Role -eq 'host' -and -not $hostPassObservedAt) {
                        $hostPassObservedAt = [System.DateTime]::UtcNow
                    } elseif ($entry.Role -eq 'client' -and -not $clientPassObservedAt) {
                        $clientPassObservedAt = [System.DateTime]::UtcNow
                    }

                    if ($ExpectedNoCraft -or $EnableBottlesNowWithCaps -or $CerealCraft) {
                        if ($entry.Role -eq 'host') {
                            $hostResult = 'completed'
                        } else {
                            $clientResult = 'completed'
                        }
                    } elseif (Test-GlowfruitCraftResult `
                            -ProcessId $entry.ProcessId `
                            -LogRoot $entry.LiquidLogRoot `
                            -ExpectedRoute $entry.LiquidRoute) {
                        if ($entry.Role -eq 'host') {
                            $hostResult = 'completed'
                        } else {
                            $clientResult = 'completed'
                        }
                    } elseif (
                        ($entry.Role -eq 'host' -and
                            ([System.DateTime]::UtcNow - $hostPassObservedAt).TotalSeconds -ge 5) -or
                        ($entry.Role -eq 'client' -and
                            ([System.DateTime]::UtcNow - $clientPassObservedAt).TotalSeconds -ge 5)) {
                        $scenarioResult =
                            "$($entry.Role) replay passed without a completed multiplayer Glowfruit result."
                        break
                    }
                } elseif (-not (Get-Process -Id $entry.ProcessId -ErrorAction SilentlyContinue)) {
                    $scenarioResult = "$($entry.Role) process exited without reporting a terminal replay result."
                    break
                }
            }

            if ($scenarioResult) {
                break
            }
            if ($EnableBottlesNowWithCaps -and $hostResult -and $clientResult) {
                if ($hostResult -eq 'completed' -and $clientResult -eq 'completed') {
                    $scenarioResult = 'completed'
                } else {
                    $scenarioResult = "host/client cap checks failed (host=$hostResult; client=$clientResult)."
                }

                break
            }
            if ($hostResult -eq 'completed' -and $clientResult -eq 'completed') {
                $scenarioResult = 'completed'
                break
            }

            Start-Sleep -Milliseconds 250
        }

        if (-not $scenarioResult) {
            $scenarioResult = 'timed out waiting for both host and client replays.'
        }
    } else {
        $launcherParameters = @{ GamePath = $gameRoot; PassThru = $true }
        $gameArguments = @()
        if ($NonSteamHost) {
            $gameArguments = @(
                '--mp-starthost',
                '--mp-immidiate-start',
                '--mp-nosteam')
            if ($scenarioName -ne 'nonsteam-host-crafting-disabled') {
                $gameArguments += '--mp-setstarttutorial'
            }
        } elseif ($TutorialMultiGlowfruit) {
            $gameArguments = @('--rlt-multi-glowfruit')
        } elseif ($TutorialGroundGlowfruitDeletion) {
            $gameArguments = @('--rlt-ground-glowfruit-deletion')
        }
        if ($Fullscreen) {
            $gameArguments += @('-screen-fullscreen', '1')
        }
        if ($gameArguments.Count -gt 0) {
            $launcherParameters.GameArguments = $gameArguments
        }
        if ($DisableQoL) {
            $launcherParameters.DisableQoL = $true
        }
        if ($DisableTogether) {
            $launcherParameters.DisableTogether = $true
        }
        if ($DisableExternalMods) {
            $launcherParameters.DisableExternalMods = $true
        }
        $launchedProcessId = & $launcherPath @launcherParameters
        if (-not $launchedProcessId) {
            throw 'Game launcher did not return a process ID.'
        }
        $gameProcessId = [int]$launchedProcessId

        $deadline = [System.DateTime]::UtcNow.AddSeconds($ScenarioTimeoutSeconds)
        $sawScenarioStart = $false
        while ([System.DateTime]::UtcNow -lt $deadline) {
            if (-not (Get-Process -Id $gameProcessId -ErrorAction SilentlyContinue)) {
                break
            }

            if ((Test-Path -LiteralPath $mainLogPath -PathType Leaf) -and
                (Get-Item -LiteralPath $mainLogPath).LastWriteTimeUtc -ge $runStartedUtc) {
                try {
                    $mainLogText = Get-Content -LiteralPath $mainLogPath -Raw -ErrorAction Stop
                } catch [System.IO.IOException] {
                    Start-Sleep -Seconds 1
                    continue
                }

                if ($mainLogText -match [regex]::Escape("Starting configured scenario '$scenarioName'")) {
                    $sawScenarioStart = $true
                }
                if ($sawScenarioStart -and $mainLogText -match 'Replay completed:') {
                    $scenarioResult = 'completed'
                    break
                }
                if ($sawScenarioStart -and
                    $mainLogText -match [regex]::Escape("Scenario '$scenarioName' passed; exiting the game.")) {
                    $scenarioResult = 'completed'
                    break
                }
                if ($sawScenarioStart -and $mainLogText -match 'Replay failed:') {
                    $scenarioResult = 'failed'
                    break
                }
            }

            Start-Sleep -Seconds 1
        }
    }

    if ($gameProcessId -and -not (Stop-GameProcess -ProcessId $gameProcessId)) {
        throw "Game process $gameProcessId did not exit; refusing to restore files while it may still have DLLs mapped."
    }

    if (-not $HostClient -and (Test-Path -LiteralPath $mainLogPath -PathType Leaf)) {
        $mainLogText = Get-Content -LiteralPath $mainLogPath -Raw
    }
    if ($sawScenarioStart) {
        if ($mainLogText -match 'Replay completed:' -or
            $mainLogText -match [regex]::Escape("Scenario '$scenarioName' passed; exiting the game.")) {
            $scenarioResult = 'completed'
        } elseif ($mainLogText -match 'Replay failed:') {
            $scenarioResult = 'failed'
        }
    }
    $scenarioStatus = if ($scenarioResult) { $scenarioResult } else { 'timed out or game exited' }
    Write-Host "Crafting scenario ($profileName): $scenarioStatus."
    if ($HostClient) {
        Write-Host "Host PID $hostProcessId result: $hostResult."
        Write-Host "Client PID $clientProcessId result: $clientResult."
        Write-Host "Per-process logs: $runLogDirectory"
    } else {
        Write-Host 'Relevant game log:'
        $mainLogText -split "\r?\n" |
            Where-Object {
                $_ -match 'Loading \[QoL Unknown|Loading \[Together|Bottles|Bottle Cap|Scenario selected|Scenario positioned the game hand|Scenario started (the )?center Glowfruit source|Scenario started Glowfruit source|Scenario verified|Scenario requested a screen capture|Started the actual liquid-transfer minigame|Minigame simulation moved|Verified authentic minigame commit|Liquid-(source|receiver) deletion|Bottle-cap|Bottle cap|Scenario captured Glowfruit outcomes|Scenario armed Glowfruit craft assertions|non-Steam host|prepared Basic Training|equipped .waterbottle|equipped .glowplantfruit|Minigame Start entered|Committing Glowfruit minigame|Committed cereal crafting|minigame.*cereal|cereal.*(craft|output)|QoL consumed|powdered milk|powdered-milk|powderedmilk|milk intermediate|Aborted liquid-transfer commit|Could not commit the liquid-transfer minigame|Glowfruit source|gameYield=|minigameLoss=|drained=|Replay completed|Replay failed|passed; exiting the game'
            } |
            ForEach-Object { Write-Host $_ }

        $debugLogs = @()
        if (Test-Path -LiteralPath $debugLogRoot -PathType Container) {
            $debugLogs = @(
                Get-ChildItem -LiteralPath $debugLogRoot -Filter 'RealisticLiquidTransfer-debug-*.log' -File |
                    Where-Object { $priorDebugLogPaths -notcontains $_.FullName } |
                    Sort-Object LastWriteTime -Descending
            )
        }
        if ($debugLogs.Count -gt 0) {
            Write-Host 'Liquid transfer trace:'
            Get-Content -LiteralPath $debugLogs[0].FullName |
                Select-String -Pattern 'Committing Glowfruit|Committed cereal crafting|cereal craft|powderedmilk|bowlofcereal|started=|spawned=|retained=|Aborted liquid-transfer commit|Could not commit the liquid-transfer minigame|Escape finish commit (returned|threw)|EndMinigame'
        }
    }

    if ($scenarioResult -ne 'completed') {
        throw "Crafting scenario did not complete successfully ($scenarioStatus)."
    }
} finally {
    $cleanupErrors = [System.Collections.Generic.List[string]]::new()
    if ($null -eq $previousHostClientShutdownSignal) {
        Remove-Item Env:RLT_HOST_CLIENT_SHUTDOWN_SIGNAL -ErrorAction SilentlyContinue
    } else {
        $env:RLT_HOST_CLIENT_SHUTDOWN_SIGNAL = $previousHostClientShutdownSignal
    }

    $gameExited = $true
    $processIdsToStop = if ($HostClient) {
        @($clientProcessId, $hostProcessId)
    } else {
        @($gameProcessId)
    }
    $coordinatedExit = $HostClient -and $scenarioResult -eq 'completed'
    $clientShutdownSignalPublished = $false
    $hostShutdownSignalPublished = $false
    $clientExitedForShutdown = $false
    if ($coordinatedExit) {
        try {
            [System.IO.File]::WriteAllText(
                $clientShutdownSignalPath,
                'Both host and client reported success; client may exit.',
                [System.Text.UTF8Encoding]::new($false))
            $clientShutdownSignalPublished = $true
        } catch {
            $coordinatedExit = $false
            $cleanupErrors.Add("Could not signal the client to exit: $($_.Exception.Message)")
        }
    }

    $closeRequestedProcessIds = [System.Collections.Generic.HashSet[int]]::new()
    if ($HostClient -and -not $coordinatedExit) {
        foreach ($processIdToStop in $processIdsToStop) {
            if (-not $processIdToStop) {
                continue
            }

            try {
                $process = Get-Process -Id $processIdToStop -ErrorAction SilentlyContinue
                if ($process -and $process.CloseMainWindow()) {
                    [void]$closeRequestedProcessIds.Add($processIdToStop)
                }
            } catch {
                $cleanupErrors.Add(
                    "Could not request graceful close for game process ${processIdToStop}: $($_.Exception.Message)")
            }
        }
    }

    foreach ($processIdToStop in $processIdsToStop) {
        if (-not $processIdToStop) {
            continue
        }

        try {
            $stopParameters = @{ ProcessId = $processIdToStop }
            if ($coordinatedExit -and $processIdToStop -eq $clientProcessId) {
                $stopParameters.WaitOnly = $true
            } elseif ($coordinatedExit -and $clientExitedForShutdown -and
                $processIdToStop -eq $hostProcessId) {
                if (-not $hostShutdownSignalPublished) {
                    [System.IO.File]::WriteAllText(
                        $hostShutdownSignalPath,
                        'Both results are complete and the client has exited; host may exit.',
                        [System.Text.UTF8Encoding]::new($false))
                    $hostShutdownSignalPublished = $true
                }

                $stopParameters.WaitOnly = $true
            } elseif ($closeRequestedProcessIds.Contains($processIdToStop)) {
                $stopParameters.CloseRequested = $true
            }
            $processStopped = Stop-GameProcess @stopParameters
            if (-not $processStopped) {
                $gameExited = $false
                $cleanupErrors.Add("Game process $processIdToStop did not exit after shutdown was requested.")
            } elseif ($coordinatedExit -and $processIdToStop -eq $clientProcessId) {
                $clientExitedForShutdown = $true
            }
        } catch {
            $gameExited = $false
            $cleanupErrors.Add("Could not stop game process ${processIdToStop}: $($_.Exception.Message)")
        }
    }

    if ($HostClient -and $runLogDirectory) {
        try {
            Copy-HostClientLogs
            if ($scenarioResult -eq 'completed') {
                foreach ($logName in @(
                    'host-scenario.log',
                    'host-liquid.log',
                    'client-scenario.log',
                    'client-liquid.log')) {
                    if (-not (Test-Path -LiteralPath (Join-Path $runLogDirectory $logName) -PathType Leaf)) {
                        $cleanupErrors.Add("Expected per-process run log '$logName' was not captured.")
                    }
                }
            }

            Write-Host "Host/client run logs: $runLogDirectory"
        } catch {
            $cleanupErrors.Add("Could not capture host/client run logs: $($_.Exception.Message)")
        }
    }

    if ($clientGameRoot -and $gameExited -and (Test-Path -LiteralPath $clientGameRoot -PathType Container)) {
        try {
            foreach ($directoryName in @('CasualtiesUnknown_Data', 'MonoBleedingEdge')) {
                $linkedDirectory = Join-Path $clientGameRoot $directoryName
                if (-not (Test-Path -LiteralPath $linkedDirectory -PathType Container)) {
                    continue
                }

                $linkedItem = Get-Item -LiteralPath $linkedDirectory -Force
                if (($linkedItem.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -eq 0) {
                    throw "Refusing to remove non-link client directory '$linkedDirectory'."
                }

                [System.IO.Directory]::Delete($linkedDirectory, $false)
            }

            $clientRootRemoved = $false
            for ($attempt = 0; $attempt -lt 30; $attempt++) {
                try {
                    Remove-Item -LiteralPath $clientGameRoot -Recurse -Force -ErrorAction Stop
                    $clientRootRemoved = $true
                    break
                } catch {
                    if ($attempt -eq 29) {
                        throw
                    }

                    Start-Sleep -Seconds 1
                }
            }

            if (-not $clientRootRemoved) {
                throw "Temporary client game root '$clientGameRoot' could not be removed."
            }
        } catch {
            $cleanupErrors.Add("Could not remove the temporary client game root '$clientGameRoot': $($_.Exception.Message)")
        }
    } elseif ($clientGameRoot -and -not $gameExited) {
        $cleanupErrors.Add("Temporary client game root was retained because a game process may still be using it: '$clientGameRoot'.")
    }

    if ($backupRoot -and $installationModified -and $gameExited) {
        foreach ($managedFile in $managedFiles) {
            try {
                if (-not $managedFile.RestoreAfterTest) {
                    if (Test-Path -LiteralPath $managedFile.Path -PathType Leaf) {
                        Remove-Item -LiteralPath $managedFile.Path -Force
                    }
                } elseif ($managedFile.Existed) {
                    Copy-Item `
                        -LiteralPath (Join-Path $backupRoot $managedFile.BackupName) `
                        -Destination $managedFile.Path `
                        -Force
                } elseif (Test-Path -LiteralPath $managedFile.Path -PathType Leaf) {
                    Remove-Item -LiteralPath $managedFile.Path -Force
                }
            } catch {
                $cleanupErrors.Add("Could not restore '$($managedFile.Path)': $($_.Exception.Message)")
            }
        }

        if (-not $scenarioRootExisted -and
            (Test-Path -LiteralPath $scenarioRoot -PathType Container) -and
            -not (Get-ChildItem -LiteralPath $scenarioRoot -Force)) {
            Remove-Item -LiteralPath $scenarioRoot -Force
        }

        try {
            Set-GameFullscreenPreference
        } catch {
            $cleanupErrors.Add("Could not set the game's saved display mode to fullscreen: $($_.Exception.Message)")
        }
    } elseif ($installationModified -and -not $gameExited) {
        $cleanupErrors.Add('Installed files were left untouched because the game process may still have DLLs mapped.')
    }

    if ($gameExited -and (Test-Path -LiteralPath $debugLogRoot -PathType Container)) {
        Get-ChildItem -LiteralPath $debugLogRoot -Filter 'RealisticLiquidTransfer-debug-*.log' -File |
            Where-Object { $priorDebugLogPaths -notcontains $_.FullName } |
            ForEach-Object {
                $debugLogPath = $_.FullName
                try {
                    Remove-Item -LiteralPath $debugLogPath -Force
                } catch {
                    $cleanupErrors.Add("Could not remove generated debug log '$debugLogPath': $($_.Exception.Message)")
                }
            }
    }

    if ($debugBuildAttempted) {
        Push-Location $repoRoot
        try {
            Invoke-ReleaseBuild `
                -ProjectPath '.\RealisticLiquidTransfer.csproj' `
                -AdditionalProperties @('-p:EnableDebugLogging=false')
        } catch {
            $cleanupErrors.Add("Could not restore the normal Release build: $($_.Exception.Message)")
        } finally {
            Pop-Location
        }
    }

    if ($cleanupErrors.Count -gt 0) {
        if ($backupRoot) {
            Write-Warning "Backup files were kept at '$backupRoot'."
        }
        throw "Test cleanup failed: $($cleanupErrors -join ' ')"
    }

    if ($backupRoot -and (Test-Path -LiteralPath $backupRoot -PathType Container)) {
        Remove-Item -LiteralPath $backupRoot -Recurse -Force
    }

}
