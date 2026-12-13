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

Scenarios are compact, editable CSV files under `BepInEx\config\InGameTestRecorder\Scenarios`. Each file starts with format/version, scenario name, and recorded resolution rows, followed by timestamped events. For example:

```csv
recording,1,,,,
name,liquid-transfer-smoke,,,,
resolution,1920,1080,,,
time_ms,action,x,y,button,key
0,move,0.5,0.5,,
250,mouse-down,,,left,
420,move,0.68,0.44,,
500,mouse-up,,,left,
```

Times are milliseconds from recording start; mouse coordinates are normalized to the game client area. Older JSON recordings are still loadable, but new recordings are saved as CSV. Mouse coordinates adjust to the current resolution on replay. Replay uses Windows input injection, so the game must be focused; losing focus safely stops playback and releases inputs that the recorder pressed.

This version replays recorded input but does not assert game-state outcomes. Random gameplay, loading time, and frame-rate differences can affect replay results.
