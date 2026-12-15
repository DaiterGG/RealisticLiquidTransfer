[CmdletBinding()]
param(
    [string]$GamePath = 'D:\SteamLibrary\steamapps\common\Casualties Unknown',
    [ValidateRange(30, 600)]
    [int]$ScenarioTimeoutSeconds = 600
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

& (Join-Path $PSScriptRoot 'RunCraftScenario.ps1') `
    -GamePath $GamePath `
    -ScenarioName 'nonsteam-host-client-cereal-craft-without-qol' `
    -HostClient `
    -CerealCraft `
    -DisableQoL `
    -ScenarioTimeoutSeconds $ScenarioTimeoutSeconds
