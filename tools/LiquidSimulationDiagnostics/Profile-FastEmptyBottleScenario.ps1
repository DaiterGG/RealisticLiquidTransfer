[CmdletBinding()]
param(
    [string]$UnityEditorPath = $env:UNITY_EDITOR,
    [string]$OutputDirectory,
    [ValidateRange(1, 60)]
    [int]$DurationSeconds = 3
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
$scenarioName = 'empty-water-bottle-fast-drag-left'
$updatesPerSecond = 60
$movementSpeed = 200
$movementDistance = $movementSpeed * $DurationSeconds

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
$capturePaths = @()
if ($DurationSeconds -eq 1) {
    $capturePaths = @($capturePath)
}
else {
    $captureStem = $capturePath.Substring(0, $capturePath.Length - '.data.raw'.Length)
    for ($segment = 1; $segment -le $DurationSeconds; $segment++) {
        $capturePaths += "$captureStem-segment-$('{0:D3}' -f $segment).data.raw"
    }
}
$diagnosticLogPath = Join-Path $resultDirectory "$scenarioName-$timestamp-diagnostics.log"
$unityLogPath = Join-Path $resultDirectory "$scenarioName-$timestamp-unity.log"
$reportPath = Join-Path $resultDirectory "$scenarioName-$timestamp-report.md"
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
        '-profiler-maxusedmemory',
        '2147483647',
        '-executeMethod',
        'RealisticLiquidTransfer.LiquidSimulationProfilerRunner.Run',
        '-diagnosticLog',
        $diagnosticLogPath,
        '-repositoryRoot',
        $repositoryRoot,
        '-profileCapture',
        $capturePath,
        '-moveBottle',
        '-emptyBottle',
        '-bottleMoveDistance',
        $movementDistance,
        '-durationSeconds',
        $DurationSeconds
    )
    Write-Output "Profiling an empty bottle moving $movementSpeed units/sec for $DurationSeconds simulated seconds ($movementDistance units, $($DurationSeconds * $updatesPerSecond) updates)."
    & $unityCli.Source @unityArguments
    $scenarioExitCode = $LASTEXITCODE

    if (-not (Test-Path -LiteralPath $diagnosticLogPath -PathType Leaf)) {
        throw "The fast-empty-bottle scenario did not create its diagnostic log: $diagnosticLogPath"
    }
    if ((Get-Content -LiteralPath $diagnosticLogPath -Raw) -notmatch '(?m)^PASS:') {
        throw "The fast-empty-bottle diagnostic did not pass. See: $diagnosticLogPath"
    }
    foreach ($segmentPath in $capturePaths) {
        if (-not (Test-Path -LiteralPath $segmentPath -PathType Leaf)) {
            throw "Unity did not create a profiler capture segment: $segmentPath"
        }
        if ((Get-Item -LiteralPath $segmentPath).Length -le 0) {
            throw "Unity created an empty profiler capture segment: $segmentPath"
        }
    }
    if ($scenarioExitCode -ne 0) {
        Write-Warning "Unity exited with code $scenarioExitCode after writing PASS and valid captures. See $unityLogPath"
    }

    & $reportScript `
        -CapturePath $capturePaths `
        -OutputPath $reportPath `
        -ModIdentifier 'LiquidSimulation.' `
        -UnityEditorPath $UnityEditorPath

    Write-Output "Profiler captures: $($capturePaths -join ', ')"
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
