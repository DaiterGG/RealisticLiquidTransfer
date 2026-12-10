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
$shaderProjectDirectory = Join-Path $repositoryRoot 'unity-shader-project'
$shaderSourceDirectory = Join-Path $shaderProjectDirectory 'Assets\Shaders'
$shaderBuildBundle = Join-Path $shaderProjectDirectory 'AssetBundles\liquidshaders.bundle'
$shaderBuildLog = Join-Path $repositoryRoot 'obj\true-preview-shader-bundle-build.log'
$shaderFingerprintPath = Join-Path $repositoryRoot 'obj\true-preview-shader-sources.sha256'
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
    $containerSpriteSourceDirectory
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
$UnityEditorPath = (Resolve-Path -LiteralPath $UnityEditorPath).Path

$shaderExtensions = @('.shader', '.compute', '.hlsl', '.cginc', '.glsl', '.raytrace')
$shaderFiles = @(
    Get-ChildItem -LiteralPath $shaderSourceDirectory -File -Recurse |
        Where-Object { $shaderExtensions -contains $_.Extension.ToLowerInvariant() } |
        Sort-Object -Property FullName
)
if ($shaderFiles.Count -eq 0) {
    throw "No shader source files were found in $shaderSourceDirectory."
}

$shaderFingerprintLines = foreach ($shaderFile in $shaderFiles) {
    "$($shaderFile.FullName)|$((Get-FileHash -LiteralPath $shaderFile.FullName -Algorithm SHA256).Hash)"
}
$shaderFingerprint = $shaderFingerprintLines -join "`n"
$needsShaderBundleBuild = -not (Test-Path -LiteralPath $shaderBundleSource -PathType Leaf)
$fingerprintExists = Test-Path -LiteralPath $shaderFingerprintPath -PathType Leaf
if ($fingerprintExists) {
    $savedFingerprint = [System.IO.File]::ReadAllText($shaderFingerprintPath)
    $needsShaderBundleBuild = $needsShaderBundleBuild `
        -or ($shaderFingerprint -cne $savedFingerprint)
}
elseif (-not $needsShaderBundleBuild) {
    $latestShaderWrite = ($shaderFiles |
        Sort-Object -Property LastWriteTimeUtc -Descending |
        Select-Object -First 1).LastWriteTimeUtc
    $bundleWriteTime = (Get-Item -LiteralPath $shaderBundleSource).LastWriteTimeUtc
    $needsShaderBundleBuild = $latestShaderWrite -gt $bundleWriteTime
}

if ($needsShaderBundleBuild) {
    Write-Output 'Shader sources changed; rebuilding the liquid shader bundle.'
    New-Item -ItemType Directory -Path (Split-Path -Parent $shaderBuildLog) -Force |
        Out-Null
    $unityArguments = @(
        '-batchmode',
        '-nographics',
        '-quit',
        '-projectPath', "`"$shaderProjectDirectory`"",
        '-buildTarget', 'StandaloneWindows64',
        '-executeMethod', 'RealisticLiquidTransfer.Editor.BuildLiquidShaderBundle.Build',
        '-logFile', "`"$shaderBuildLog`""
    )
    $buildStartedAtUtc = [DateTime]::UtcNow
    $unityProcess = Start-Process `
        -FilePath $UnityEditorPath `
        -ArgumentList $unityArguments `
        -Wait `
        -PassThru

    if ($unityProcess.ExitCode -ne 0) {
        throw "Unity shader bundle build failed with exit code $($unityProcess.ExitCode). See $shaderBuildLog."
    }
    if (-not (Test-Path -LiteralPath $shaderBuildLog -PathType Leaf)) {
        throw "Unity shader bundle build did not create a log: $shaderBuildLog"
    }
    if ((Get-Item -LiteralPath $shaderBuildLog).LastWriteTimeUtc -lt $buildStartedAtUtc) {
        throw "Unity shader bundle build did not update its log: $shaderBuildLog"
    }
    if (Select-String -LiteralPath $shaderBuildLog `
            -Pattern "Shader error in 'RealisticLiquidTransfer/LiquidSurface'" `
            -Quiet) {
        throw "Unity reported liquid shader compilation errors. See $shaderBuildLog."
    }
    if (-not (Select-String -LiteralPath $shaderBuildLog `
            -Pattern 'Built URP liquid shader and container impact audio bundle with Unity ' `
            -Quiet)) {
        throw "Unity did not confirm a successful shader bundle build. See $shaderBuildLog."
    }
    if (-not (Test-Path -LiteralPath $shaderBuildBundle -PathType Leaf)) {
        throw "Unity did not produce a fresh shader bundle: $shaderBuildBundle"
    }
    if ((Get-Item -LiteralPath $shaderBuildBundle).LastWriteTimeUtc -lt $buildStartedAtUtc) {
        throw "Unity did not produce a fresh shader bundle: $shaderBuildBundle"
    }

    Copy-Item -LiteralPath $shaderBuildBundle -Destination $shaderBundleSource -Force
    [System.IO.File]::WriteAllText(
        $shaderFingerprintPath,
        $shaderFingerprint,
        [System.Text.UTF8Encoding]::new($false))
}
elseif (-not $fingerprintExists) {
    New-Item -ItemType Directory -Path (Split-Path -Parent $shaderFingerprintPath) -Force |
        Out-Null
    [System.IO.File]::WriteAllText(
        $shaderFingerprintPath,
        $shaderFingerprint,
        [System.Text.UTF8Encoding]::new($false))
}

Copy-Item -LiteralPath $shaderBundleSource `
    -Destination (Join-Path $streamingAssetsDirectory 'liquidshaders.bundle') `
    -Force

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
