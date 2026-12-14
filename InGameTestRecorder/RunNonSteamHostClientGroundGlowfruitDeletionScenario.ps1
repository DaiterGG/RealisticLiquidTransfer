[CmdletBinding()]
param(
    [string]$GamePath = 'D:\SteamLibrary\steamapps\common\Casualties Unknown',
    [switch]$DisableQoL,
    [ValidateRange(30, 600)]
    [int]$ScenarioTimeoutSeconds = 240
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$runnerParameters = @{
    GamePath = $GamePath
    ScenarioName = 'nonsteam-host-client-ground-glowfruit-deleted'
    HostClient = $true
    ExpectedNoCraft = $true
    ScenarioTimeoutSeconds = $ScenarioTimeoutSeconds
}
if ($DisableQoL) {
    $runnerParameters.DisableQoL = $true
}

& (Join-Path $PSScriptRoot 'RunCraftScenario.ps1') @runnerParameters
