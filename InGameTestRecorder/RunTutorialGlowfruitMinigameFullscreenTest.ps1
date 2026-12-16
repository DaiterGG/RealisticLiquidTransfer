[CmdletBinding()]
param(
    [string]$GamePath = 'D:\SteamLibrary\steamapps\common\Casualties Unknown',
    [ValidateRange(30, 600)]
    [int]$ScenarioTimeoutSeconds = 240
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

& (Join-Path $PSScriptRoot 'RunCraftScenario.ps1') `
    -GamePath $GamePath `
    -ScenarioName 'tutorial-glowfruit-minigames-fullscreen' `
    -TutorialMultiGlowfruit `
    -DisableExternalMods `
    -Fullscreen `
    -ScenarioTimeoutSeconds $ScenarioTimeoutSeconds
