$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$project = Join-Path $PSScriptRoot "SpriteBoundaryGenerator.csproj"
$spriteDirectory = Join-Path $repositoryRoot "resources\sprites\containers"
$definitionDirectory = Join-Path $repositoryRoot "resources\container-boundaries"

New-Item -ItemType Directory -Force -Path $definitionDirectory | Out-Null
& dotnet run --project $project --configuration Release -- --edit $spriteDirectory $definitionDirectory
if ($LASTEXITCODE -ne 0) {
    throw "Sprite boundary editor exited with code $LASTEXITCODE."
}
