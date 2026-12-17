[CmdletBinding()]
param(
    [ValidateSet(
        'water-bottle-200-drops-idle',
        'water-bottle-200-drops-moving',
        'glowfruit-five-source-idle',
        'glowfruit-five-source-moving')]
    [string]$Scenario = 'water-bottle-200-drops-idle',
    [string]$UnityEditorPath = $env:UNITY_EDITOR,
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$unityProjectPath = Join-Path $repositoryRoot 'unity-shader-project'
$generatedDirectory = Join-Path $unityProjectPath 'Assets\Editor\HeadlessLiquidProfiling'
$sourceRoot = Join-Path $repositoryRoot 'src'
$resultDirectory = if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    Join-Path $repositoryRoot 'obj\liquid-simulation-profiling'
}
else {
    [System.IO.Path]::GetFullPath($OutputDirectory)
}
$profilerRunnerSource = Join-Path $PSScriptRoot 'LiquidSimulationProfilerRunner.cs'
$reportScript = Join-Path $PSScriptRoot 'Analyze-UnityProfiler.ps1'
$scenarioName = $Scenario
$dropCount = 200
$durationSeconds = 1
$updatesPerSecond = 60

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
if (-not (Test-Path -LiteralPath $profilerRunnerSource -PathType Leaf)) {
    throw "Profiler runner source was not found: $profilerRunnerSource"
}
if (-not (Test-Path -LiteralPath $reportScript -PathType Leaf)) {
    throw "Profiler report script was not found: $reportScript"
}
if (Test-Path -LiteralPath $generatedDirectory) {
    throw "Temporary Unity source directory already exists; inspect it before running: $generatedDirectory"
}

New-Item -ItemType Directory -Path $generatedDirectory | Out-Null
New-Item -ItemType Directory -Path $resultDirectory -Force | Out-Null
$timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$capturePath = Join-Path $resultDirectory "$scenarioName-$timestamp.data.raw"
$diagnosticLogPath = Join-Path $resultDirectory "$scenarioName-$timestamp-diagnostics.log"
$unityLogPath = Join-Path $resultDirectory "$scenarioName-$timestamp-unity.log"
$reportPath = Join-Path $resultDirectory "$scenarioName-$timestamp-report.md"
$sourceFiles = @(
    'LiquidSimulation.cs',
    'LiquidSimulation.MultiContainer.cs',
    'LiquidSimulation.Physics.cs',
    'LiquidSimulation.ContainerShape.cs',
    'LiquidSimulation.Geometry.cs',
    'LiquidSimulation.DensitySwaps.cs',
    'LiquidSimulation.ContainerModule.cs',
    'LiquidSimulation.GraphicsModule.cs',
    'LiquidSimulation.Debug.cs',
    'LiquidContainerLayout.cs',
    'FunnelGeometry.cs',
    'ContainerShapeCollision.cs',
    'LiquidDensityCatalog.cs',
    'ContainerBoundaryData.cs',
    'Generated\ContainerBoundaries.g.cs'
)
$generatedFiles = [System.Collections.Generic.List[string]]::new()

try {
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
        $generatedFiles.Add($destination)
    }

    $profilerRunnerDestination = Join-Path $generatedDirectory 'LiquidSimulationProfilerRunner.cs'
    Copy-Item -LiteralPath $profilerRunnerSource -Destination $profilerRunnerDestination -Force
    $generatedFiles.Add($profilerRunnerDestination)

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
        'RealisticLiquidTransfer.LiquidSimulationProfilerRunner.Run',
        '-diagnosticLog',
        $diagnosticLogPath,
        '-repositoryRoot',
        $repositoryRoot,
        '-scenario',
        $Scenario,
        '-profileCapture',
        $capturePath
    )
    if ($Scenario -eq 'water-bottle-200-drops-moving') {
        $unityArguments += '-moveBottle'
    }
    $workloadDescription = if ($Scenario -eq 'glowfruit-five-source-idle') {
        'five idle Glowfruit sources and one receiver with 500 ml water'
    }
    elseif ($Scenario -eq 'glowfruit-five-source-moving') {
        'five Glowfruit sources, one 500 ml water receiver, and one moving fruit source'
    }
    elseif ($Scenario -eq 'water-bottle-200-drops-moving') {
        'a moving water bottle with 200 drops'
    }
    else {
        "$dropCount bottle drops at rest"
    }
    $reportModIdentifier = if ($Scenario -like 'glowfruit-*') {
        'RealisticLiquidTransfer'
    }
    else {
        'LiquidSimulation.'
    }
    Write-Output "Profiling $workloadDescription for $durationSeconds simulated second ($updatesPerSecond updates/sec)."
    & $unityCli.Source @unityArguments
    $scenarioExitCode = $LASTEXITCODE
    if ($scenarioExitCode -ne 0) {
        throw "Unity exited with code $scenarioExitCode. See: $unityLogPath"
    }

    if (-not (Test-Path -LiteralPath $diagnosticLogPath -PathType Leaf)) {
        throw "The profiling scenario did not create its diagnostic log: $diagnosticLogPath"
    }
    if ((Get-Content -LiteralPath $diagnosticLogPath -Raw) -notmatch '(?m)^PASS:') {
        throw "The one-second diagnostic did not pass. See: $diagnosticLogPath"
    }
    if (-not (Test-Path -LiteralPath $capturePath -PathType Leaf)) {
        throw "Unity did not create a profiler capture: $capturePath"
    }
    if ((Get-Item -LiteralPath $capturePath).Length -le 0) {
        throw "Unity created an empty profiler capture: $capturePath"
    }

    & $reportScript `
        -CapturePath $capturePath `
        -OutputPath $reportPath `
        -ModIdentifier $reportModIdentifier `
        -UnityEditorPath $UnityEditorPath

    Write-Output "Profiler capture: $capturePath"
    Write-Output "Diagnostic log: $diagnosticLogPath"
    Write-Output "Unity log: $unityLogPath"
    Write-Output "Report: $reportPath"
}
finally {
    foreach ($generatedFile in $generatedFiles) {
        foreach ($path in @($generatedFile, "$generatedFile.meta")) {
            if (Test-Path -LiteralPath $path -PathType Leaf) {
                Remove-Item -LiteralPath $path -Force
            }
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
}
