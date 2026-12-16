[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, ParameterSetName = 'Single')]
    [ValidateSet(
        'water-bottle-single-drop',
        'water-oil-inverted-layer-swap-velocity',
        'water-bottle-stationary-250-drops',
        'drop-collision-assignment-groups',
        'container-pose-carries-drops',
        'wall-recovery-push',
        'water-bottle-full-downward-impact',
        'square-container-movement-retains-drops',
        'assigned-wall-side-reentry',
        'static-full-minibarrel-containment',
        'minibarrel-rises-under-outside-drop',
        'bottle-lowered-into-minibarrel-dual-membership',
        'funnel-wall-single-drop',
        'syringe-center-bottle-intake',
        'upright-barrel-up-bottle-source',
        'water-bottle-self-drain',
        'angled-cup-opening-dwell',
        'milk-container-sideways-opening-velocity',
        'slow-bottle-20-percent-into-barrel-liquid',
        'three-container-third-ownership-physics',
        'three-container-owner-accounting',
        'three-container-third-container-carry',
        'glowfruit-crafting-single-drop')]
    [string]$Scenario,
    [Parameter(Mandatory = $true, ParameterSetName = 'All')]
    [switch]$All,
    [string]$UnityEditorPath = $env:UNITY_EDITOR
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$sourceRoot = Join-Path $repositoryRoot 'src'
$unityProjectPath = Join-Path $repositoryRoot 'unity-shader-project'
$generatedDirectory = Join-Path $unityProjectPath 'Assets\Editor\HeadlessLiquidDiagnostics'
$outputDirectory = Join-Path $repositoryRoot 'obj\liquid-simulation-diagnostics'
$profilingDirectory = Join-Path $unityProjectPath 'Assets\Editor\HeadlessLiquidProfiling'
$profilingMetaPath = "$profilingDirectory.meta"
$profilingBackupDirectory = Join-Path $outputDirectory 'excluded-headless-liquid-profiling'
$historyPath = Join-Path $PSScriptRoot 'test-history.md'
$scenariosToRun = if ($All) {
    @(
        'water-bottle-single-drop',
        'water-oil-inverted-layer-swap-velocity',
        'water-bottle-stationary-250-drops',
        'drop-collision-assignment-groups',
        'container-pose-carries-drops',
        'wall-recovery-push',
        'water-bottle-full-downward-impact',
        'square-container-movement-retains-drops',
        'assigned-wall-side-reentry',
        'static-full-minibarrel-containment',
        'minibarrel-rises-under-outside-drop',
        'bottle-lowered-into-minibarrel-dual-membership',
        'upright-barrel-up-bottle-source',
        'water-bottle-self-drain',
        'angled-cup-opening-dwell',
        'milk-container-sideways-opening-velocity',
        'slow-bottle-20-percent-into-barrel-liquid',
        'three-container-third-ownership-physics',
        'three-container-owner-accounting',
        'three-container-third-container-carry',
        'glowfruit-crafting-single-drop'
    )
}
else {
    @($Scenario)
}

if ([string]::IsNullOrWhiteSpace($UnityEditorPath)) {
    $unityEditorCandidates = @(
        'D:\unity\Editor\Unity.exe',
        (Join-Path $env:ProgramFiles 'Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe')
    )
    $UnityEditorPath = $unityEditorCandidates |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
        Select-Object -First 1
}

if ([string]::IsNullOrWhiteSpace($UnityEditorPath) -or -not (
        Test-Path -LiteralPath $UnityEditorPath -PathType Leaf)) {
    throw 'Unity Editor was not found. Set UNITY_EDITOR or pass -UnityEditorPath.'
}

$unityCli = Get-Command 'unity' -ErrorAction Stop
if (Test-Path -LiteralPath $generatedDirectory) {
    throw "Temporary Unity source directory already exists; inspect it before running: $generatedDirectory"
}

New-Item -ItemType Directory -Path $generatedDirectory | Out-Null
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$profilingAssetsExcluded = $false
$sourceFiles = @(
    'LiquidSimulation.cs',
    'LiquidSimulation.Physics.cs',
    'LiquidSimulation.ContainerShape.cs',
    'LiquidSimulation.Geometry.cs',
    'LiquidSimulation.DensitySwaps.cs',
    'LiquidSimulation.ContainerModule.cs',
    'LiquidSimulation.GraphicsModule.cs',
    'LiquidSimulation.MultiContainer.cs',
    'LiquidSimulation.Debug.cs',
    'LiquidContainerLayout.cs',
    'FunnelGeometry.cs',
    'ContainerShapeCollision.cs',
    'LiquidDensityCatalog.cs',
    'ContainerBoundaryData.cs',
    'Generated\ContainerBoundaries.g.cs'
)
$generatedFiles = @()
try {
    if ((Test-Path -LiteralPath $profilingDirectory -PathType Container) -or (Test-Path -LiteralPath $profilingMetaPath -PathType Leaf)) {
        if (Test-Path -LiteralPath $profilingBackupDirectory) {
            throw "Profiling source backup already exists; inspect it before running: $profilingBackupDirectory"
        }

        New-Item -ItemType Directory -Path $profilingBackupDirectory | Out-Null
        $profilingAssetsExcluded = $true
        if (Test-Path -LiteralPath $profilingDirectory -PathType Container) {
            Move-Item -LiteralPath $profilingDirectory -Destination $profilingBackupDirectory
        }
        if (Test-Path -LiteralPath $profilingMetaPath -PathType Leaf) {
            Move-Item -LiteralPath $profilingMetaPath -Destination $profilingBackupDirectory
        }
    }

    foreach ($sourceFile in $sourceFiles) {
        $destination = Join-Path $generatedDirectory (Split-Path -Leaf $sourceFile)
        $source = Get-Content -LiteralPath (Join-Path $sourceRoot $sourceFile) -Raw
        $source = "#define LIQUID_TRANSFER_DIAGNOSTICS`r`n" + $source
        $source = [regex]::Replace(
            $source,
            '(?m)^namespace RealisticLiquidTransfer;',
            "namespace RealisticLiquidTransfer`r`n{",
            1)
        $source = $source.TrimEnd() + "`r`n}"
        [System.IO.File]::WriteAllText(
            $destination,
            $source,
            [System.Text.UTF8Encoding]::new($false))
        $generatedFiles += $destination
    }

    $runnerDestination = Join-Path $generatedDirectory 'LiquidSimulationDiagnosticsRunner.cs'
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Runner.cs') -Destination $runnerDestination -Force
    $generatedFiles += $runnerDestination

    $passedScenarios = [System.Collections.Generic.List[string]]::new()
    $failedScenarios = [System.Collections.Generic.List[string]]::new()
    $runTimestamp = Get-Date
    $commit = (& git -C $repositoryRoot rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($commit)) {
        throw 'Could not determine the current Git commit for the test history.'
    }

    foreach ($scenarioName in $scenariosToRun) {
        $timestamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
        $diagnosticLogPath = Join-Path $outputDirectory "$scenarioName-$timestamp.log"
        $unityLogPath = Join-Path $outputDirectory "$scenarioName-$timestamp-unity.log"
        Write-Output "Running scenario: $scenarioName"

        try {
            $unityArguments = @(
                'run',
                $unityProjectPath,
                '--editor-path',
                $UnityEditorPath,
                '--timeout',
                '300',
                '--log-file',
                $unityLogPath,
                '--no-tail',
                '--',
                '-nographics',
                '-executeMethod',
                'RealisticLiquidTransfer.LiquidSimulationDiagnosticsRunner.Run',
                '-scenario',
                $scenarioName,
                '-diagnosticLog',
                $diagnosticLogPath,
                '-repositoryRoot',
                $repositoryRoot
            )
            & $unityCli.Source @unityArguments
            $scenarioExitCode = $LASTEXITCODE
            if ($scenarioExitCode -ne 0) {
                throw "Unity exited with code $scenarioExitCode."
            }

            if (-not (Test-Path -LiteralPath $diagnosticLogPath -PathType Leaf)) {
                throw 'The scenario did not create its diagnostic log.'
            }

            $diagnosticOutput = Get-Content -LiteralPath $diagnosticLogPath -Raw
            if ($diagnosticOutput -notmatch '(?m)^PASS:') {
                throw 'The diagnostic log did not contain a PASS result.'
            }

            $passedScenarios.Add($scenarioName)
            Write-Output "PASS: $scenarioName"
        }
        catch {
            $failedScenarios.Add($scenarioName)
            Write-Output "FAIL: $scenarioName - $($_.Exception.Message)"
        }

        Write-Output "Diagnostic log: $diagnosticLogPath"
        Write-Output "Unity editor log: $unityLogPath"
    }

    if ($All) {
        $historyEntry = @(
            "## Test run: $($runTimestamp.ToString('yyyy-MM-dd HH:mm:ss zzz'))"
            ''
            "**Commit:** ``$commit``"
            ''
            '> The commit identifies repository HEAD when the run started; local changes may be present on top of it.'
            ''
            "**Passed:** $($passedScenarios.Count) of $($scenariosToRun.Count)"
            ''
            '### Passed scenarios'
            ''
        )
        if ($passedScenarios.Count -eq 0) {
            $historyEntry += '- None'
        }
        else {
            $historyEntry += $passedScenarios | ForEach-Object { "- $_" }
        }

        if ($failedScenarios.Count -gt 0) {
            $historyEntry += @('', '### Failed scenarios', '')
            $historyEntry += $failedScenarios | ForEach-Object { "- $_" }
        }

        $historyEntry += ''
        Add-Content -LiteralPath $historyPath -Value ($historyEntry -join [Environment]::NewLine)
        Write-Output "Full-suite history updated: $historyPath"
        Write-Output "Passed $($passedScenarios.Count) of $($scenariosToRun.Count) scenarios."

        if ($failedScenarios.Count -gt 0) {
            throw "$($failedScenarios.Count) scenario(s) failed. See the diagnostic logs and test history."
        }
    }
    elseif ($failedScenarios.Count -gt 0) {
        throw "Scenario '$Scenario' failed. See the diagnostic log."
    }
}
finally {
    foreach ($generatedFile in $generatedFiles) {
        if (Test-Path -LiteralPath $generatedFile -PathType Leaf) {
            Remove-Item -LiteralPath $generatedFile -Force
        }
        if (Test-Path -LiteralPath "$generatedFile.meta" -PathType Leaf) {
            Remove-Item -LiteralPath "$generatedFile.meta" -Force
        }
    }
    if (Test-Path -LiteralPath "$generatedDirectory.meta" -PathType Leaf) {
        Remove-Item -LiteralPath "$generatedDirectory.meta" -Force
    }
    if (Test-Path -LiteralPath $generatedDirectory -PathType Container) {
        if (@(Get-ChildItem -LiteralPath $generatedDirectory -Force).Count -eq 0) {
            Remove-Item -LiteralPath $generatedDirectory -Force
        }
    }

    if ($profilingAssetsExcluded) {
        if (Test-Path -LiteralPath $profilingDirectory -PathType Container) {
            if (@(Get-ChildItem -LiteralPath $profilingDirectory -Force).Count -ne 0) {
                throw "Unexpected profiling assets appeared while diagnostics were running: $profilingDirectory"
            }

            Remove-Item -LiteralPath $profilingDirectory -Force
        }

        $backedUpProfilingDirectory = Join-Path $profilingBackupDirectory 'HeadlessLiquidProfiling'
        if (Test-Path -LiteralPath $backedUpProfilingDirectory -PathType Container) {
            Move-Item -LiteralPath $backedUpProfilingDirectory -Destination (Split-Path -Parent $profilingDirectory)
        }

        $backedUpProfilingMeta = Join-Path $profilingBackupDirectory 'HeadlessLiquidProfiling.meta'
        if (Test-Path -LiteralPath $backedUpProfilingMeta -PathType Leaf) {
            if (Test-Path -LiteralPath $profilingMetaPath -PathType Leaf) {
                Remove-Item -LiteralPath $profilingMetaPath -Force
            }

            Move-Item -LiteralPath $backedUpProfilingMeta -Destination $profilingMetaPath
        }

        if (Test-Path -LiteralPath $profilingBackupDirectory -PathType Container) {
            if (@(Get-ChildItem -LiteralPath $profilingBackupDirectory -Force).Count -ne 0) {
                throw "Profiling source backup is not empty after restore: $profilingBackupDirectory"
            }

            Remove-Item -LiteralPath $profilingBackupDirectory -Force
        }
    }
}
