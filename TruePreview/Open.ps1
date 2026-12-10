[CmdletBinding()]
param(
    [string]$UnityEditorPath = $env:UNITY_EDITOR,
    [string]$PreviewScenario
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$sourceRoot = Join-Path $repositoryRoot 'src'
$generatedSourceDirectory = Join-Path $PSScriptRoot 'Assets\GeneratedPreviewSource'
$containerSpriteSourceDirectory = Join-Path $repositoryRoot 'resources\sprites\containers'
$containerSpriteDirectory = Join-Path $PSScriptRoot 'Assets\Resources\PreviewContainers'
$shaderBundleSource = Join-Path $repositoryRoot 'resources\liquidshaders.bundle'
$streamingAssetsDirectory = Join-Path $PSScriptRoot 'Assets\StreamingAssets'
$sourceFiles = @(
    'LiquidSimulation.cs',
    'LiquidSimulation.Physics.cs',
    'LiquidSimulation.ContainerShape.cs',
    'LiquidSimulation.Geometry.cs',
    'LiquidSimulation.DensitySwaps.cs',
    'LiquidSimulation.ContainerModule.cs',
    'LiquidSimulation.MultiContainer.cs',
    'LiquidSimulation.GraphicsModule.cs',
    'LiquidContainerLayout.cs',
    'FunnelGeometry.cs',
    'ContainerShapeCollision.cs',
    'ContainerRotationController.cs',
    'LiquidShaderAssets.cs',
    'LiquidDensityCatalog.cs',
    'ContainerBoundaryData.cs',
    'Generated\ContainerBoundaries.g.cs'
)

foreach ($requiredPath in @(
    (Join-Path $PSScriptRoot 'Packages\manifest.json'),
    (Join-Path $PSScriptRoot 'ProjectSettings\ProjectVersion.txt'),
    $containerSpriteSourceDirectory,
    $shaderBundleSource
)) {
    if (-not (Test-Path -LiteralPath $requiredPath)) {
        throw "Required preview project input was not found: $requiredPath"
    }
}

New-Item -ItemType Directory -Path $generatedSourceDirectory -Force | Out-Null
foreach ($sourceFile in $sourceFiles) {
    $sourcePath = Join-Path $sourceRoot $sourceFile
    if (-not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) {
        throw "Preview source file was not found: $sourcePath"
    }

    $source = Get-Content -LiteralPath $sourcePath -Raw
    $source = "#define LIQUID_TRANSFER_PREVIEW`r`n" + $source
    $source = [regex]::Replace(
        $source,
        '(?m)^namespace RealisticLiquidTransfer;',
        "namespace RealisticLiquidTransfer`r`n{",
        1)
    $source = $source.TrimEnd() + "`r`n}"
    $destination = Join-Path $generatedSourceDirectory (Split-Path -Leaf $sourceFile)
    [System.IO.File]::WriteAllText(
        $destination,
        $source,
        [System.Text.UTF8Encoding]::new($false))
}

New-Item -ItemType Directory -Path $containerSpriteDirectory -Force | Out-Null
Get-ChildItem -LiteralPath $containerSpriteSourceDirectory -File -Filter '*.png' |
    Copy-Item -Destination $containerSpriteDirectory -Force
New-Item -ItemType Directory -Path $streamingAssetsDirectory -Force | Out-Null
Copy-Item -LiteralPath $shaderBundleSource `
    -Destination (Join-Path $streamingAssetsDirectory 'liquidshaders.bundle') `
    -Force

if ([string]::IsNullOrWhiteSpace($UnityEditorPath)) {
    $unityEditorCandidates = @(
        'D:\unity\Editor\Unity.exe',
        (Join-Path $env:ProgramFiles 'Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe')
    )
    $UnityEditorPath = $unityEditorCandidates |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
        Select-Object -First 1
}

if ([string]::IsNullOrWhiteSpace($UnityEditorPath) -or
    -not (Test-Path -LiteralPath $UnityEditorPath -PathType Leaf)) {
    throw 'Unity 2022.3.62f3 Editor was not found. Set UNITY_EDITOR or pass -UnityEditorPath.'
}

$unity = Get-Command 'unity' -ErrorAction Stop
$buildDirectory = Join-Path $PSScriptRoot 'Build'
$playerPath = Join-Path $buildDirectory 'TruePreview.exe'
New-Item -ItemType Directory -Path $buildDirectory -Force | Out-Null

& $unity.Source build $PSScriptRoot `
    --target StandaloneWindows64 `
    --execute-method RealisticLiquidTransfer.TruePreview.Editor.TruePreviewBuild.BuildWindowsPlayer `
    --output $playerPath `
    --editor-path $UnityEditorPath `
    --allow-dirty-build `
    --no-provenance
if ($LASTEXITCODE -ne 0) {
    throw "Unity failed to build the standalone preview with exit code $LASTEXITCODE."
}

$previousPreviewScenario = $env:TRUE_PREVIEW_SCENARIO
try {
    if (-not [string]::IsNullOrWhiteSpace($PreviewScenario)) {
        $env:TRUE_PREVIEW_SCENARIO = $PreviewScenario
    }

    & $unity.Source build run $PSScriptRoot --build-path $playerPath
}
finally {
    $env:TRUE_PREVIEW_SCENARIO = $previousPreviewScenario
}

if ($LASTEXITCODE -ne 0) {
    throw "Unity failed to launch the standalone preview with exit code $LASTEXITCODE."
}
