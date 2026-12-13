# In-game Test Recorder

Standalone BepInEx plugin for recording and replaying real mouse and keyboard input in Casualties Unknown. It does not depend on Realistic Liquid Transfer.

## Build and install

Build from the repository root:

```powershell
dotnet build .\InGameTestRecorder\InGameTestRecorder.csproj -c Release
```

If the game is installed elsewhere, pass its path:

```powershell
dotnet build .\InGameTestRecorder\InGameTestRecorder.csproj -c Release /p:GamePath="C:\Games\Casualties Unknown"
```

Copy `InGameTestRecorder\bin\Release\net48\InGameTestRecorder.dll` into the game's `BepInEx\plugins` folder.

## Use

Open the recorder panel in game. Enter a scenario name and select **Record**. Perform the game actions to capture, including button clicks, drags, mouse movement, and supported keyboard keys. Press **Ctrl+F9** to stop and save.

Use the previous/next buttons to select saved scenarios, then select **Replay**. The recorder hides its panel while recording and replaying so it won't intercept the test inputs. Keyboard shortcuts are **Ctrl+F8** to record, **Ctrl+F9** to stop/save, and **Ctrl+F10** to replay or cancel.

Scenarios are JSON files under `BepInEx\config\InGameTestRecorder\Scenarios`. Mouse coordinates are stored relative to the game client area and adjusted to the current resolution on replay. Replay uses Windows input injection, so the game must be focused; losing focus safely stops playback and releases inputs that the recorder pressed.

This version replays recorded input but does not assert game-state outcomes. Random gameplay, loading time, and frame-rate differences can affect replay results.
