[CmdletBinding()]
param(
    [string]$GamePath = 'D:\SteamLibrary\steamapps\common\Casualties Unknown',
    [switch]$DisableQoL,
    [ValidateRange(30, 600)]
    [int]$ScenarioTimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$runnerParameters = @{
    GamePath = $GamePath
    ScenarioName = 'nonsteam-host-client-bottle-caps-liquid-transfer'
    HostClient = $true
    EnableBottlesNowWithCaps = $true
    ScenarioTimeoutSeconds = $ScenarioTimeoutSeconds
}
if ($DisableQoL) {
    $runnerParameters.DisableQoL = $true
}

& (Join-Path $PSScriptRoot 'RunCraftScenario.ps1') @runnerParameters
