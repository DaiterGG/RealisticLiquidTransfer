[CmdletBinding()]
param(
    [string]$GamePath = 'D:\SteamLibrary\steamapps\common\Casualties Unknown',
    [ValidateRange(30, 600)]
    [int]$ScenarioTimeoutSeconds = 240
)

& (Join-Path $PSScriptRoot 'RunCraftScenario.ps1') `
    -GamePath $GamePath `
    -ScenarioName 'tutorial-cereal-craft-without-qol' `
    -DisableQoL `
    -ScenarioTimeoutSeconds $ScenarioTimeoutSeconds
