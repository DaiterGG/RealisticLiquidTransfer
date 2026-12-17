$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$projectPath = Join-Path $PSScriptRoot 'ContainerPushDiagnostics.csproj'
$gamePath = if ($env:GamePath) {
    $env:GamePath
} else {
    'D:\SteamLibrary\steamapps\common\Casualties Unknown'
}

dotnet build $projectPath --configuration Release --property:GamePath="$gamePath"
$dll = Join-Path $repositoryRoot 'bin\Release\net48\RealisticLiquidTransfer.dll'
& (Join-Path $PSScriptRoot 'bin\Release\net48\ContainerPushDiagnostics.exe') $dll
