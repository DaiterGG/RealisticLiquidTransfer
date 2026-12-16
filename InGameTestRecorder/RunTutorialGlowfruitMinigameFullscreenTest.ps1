[CmdletBinding()]
param(
    [string]$GamePath = 'D:\SteamLibrary\steamapps\common\Casualties Unknown',
    [ValidateRange(30, 600)]
    [int]$ScenarioTimeoutSeconds = 240
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$runnerPath = Join-Path $PSScriptRoot 'RunCraftScenario.ps1'
$scenarios = @(
    @{
        Name = 'tutorial-glowfruit-existing-biochem-minigame'
        TutorialMultiGlowfruit = $false
    }
    @{
        Name = 'tutorial-glowfruit-no-biochem-minigame'
        TutorialMultiGlowfruit = $true
    }
    @{
        Name = 'tutorial-container-transfer-near-full-minigame'
        TutorialMultiGlowfruit = $false
    }
)

foreach ($scenario in $scenarios) {
    $runnerParameters = @{
        GamePath = $GamePath
        ScenarioName = $scenario.Name
        DisableExternalMods = $true
        Fullscreen = $true
        ScenarioTimeoutSeconds = $ScenarioTimeoutSeconds
    }
    if ($scenario.TutorialMultiGlowfruit) {
        $runnerParameters.TutorialMultiGlowfruit = $true
    }

    & $runnerPath @runnerParameters
}
