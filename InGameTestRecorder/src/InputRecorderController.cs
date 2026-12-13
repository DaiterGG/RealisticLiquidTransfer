using BepInEx;
using BepInEx.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace InGameTestRecorder;

internal sealed class InputRecorderController : MonoBehaviour
{
    private const int ScenarioFormatVersion = 1;
    private const string ScenarioCsvHeader = "recording,1,,,,";
    private const string ScenarioCsvColumns = "time_ms,action,x,y,button,key";
    private const int MaximumScenarioEvents = 250000;
    private const int MaximumScenarioFileBytes = 32 * 1024 * 1024;
    private const float PanelWidth = 480f;
    private const float PanelHeight = 208f;
    private const int MouseMove = 0;
    private const int MouseDown = 1;
    private const int MouseUp = 2;
    private const int KeyDown = 3;
    private const int KeyUp = 4;

    private static readonly int[] KeyboardKeyCodes = GetKeyboardKeyCodes();
    private static readonly string ScenarioDirectory = Path.Combine(
        Paths.ConfigPath,
        "InGameTestRecorder",
        "Scenarios");

    private ManualLogSource logger;
    private Canvas canvas;
    private GameObject panel;
    private InputField scenarioNameField;
    private Text statusText;
    private EventSystem ownedEventSystem;
    private readonly List<string> scenarioFiles = new List<string>();
    private readonly HashSet<int> recordedKeysDown = new HashSet<int>();
    private readonly HashSet<int> injectedKeysDown = new HashSet<int>();
    private readonly HashSet<int> injectedMouseButtonsDown = new HashSet<int>();

    private TestScenario recordingScenario;
    private TestScenario playbackScenario;
    private Stopwatch clock;
    private long playbackStartMilliseconds;
    private int playbackEventIndex;
    private int selectedScenarioIndex = -1;
    private string status = "Ready";
    private Vector3 previousMousePosition;
    private IntPtr playbackWindow;

    internal bool IsBusy => recordingScenario != null || playbackScenario != null;

    internal void Initialize(ManualLogSource pluginLogger)
    {
        logger = pluginLogger;
        CreateInterface();
        RefreshScenarioFiles();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        ReleaseInjectedInputs();
    }

    private void OnApplicationQuit()
    {
        ReleaseInjectedInputs();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && playbackScenario != null)
        {
            StopPlayback("Replay stopped because the game lost focus.", false);
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureEventSystem();
    }

    private void Start()
    {
        EnsureEventSystem();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F8) && IsControlPressed())
        {
            StartRecording();
            return;
        }

        if (Input.GetKeyDown(KeyCode.F9) && IsControlPressed())
        {
            StopRecording();
            return;
        }

        if (Input.GetKeyDown(KeyCode.F10) && IsControlPressed())
        {
            if (playbackScenario != null)
            {
                StopPlayback("Replay cancelled.", false);
            }
            else
            {
                StartPlaybackFromSelection();
            }

            return;
        }

        if (playbackScenario != null)
        {
            AdvancePlayback();
            return;
        }

        if (recordingScenario != null)
        {
            RecordInputFrame();
        }
    }

    private void CreateInterface()
    {
        var canvasObject = new GameObject(
            "InGameTestRecorderCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 32760;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        panel = CreateImage(
            "RecorderPanel",
            canvasObject.transform,
            new Vector2(PanelWidth, PanelHeight),
            new Vector2(16f, -16f),
            new Color(0.055f, 0.07f, 0.09f, 0.96f),
            new Vector2(0f, 1f));

        CreateLabel(
            "Title",
            "IN-GAME TEST RECORDER",
            panel.transform,
            new Vector2(16f, -12f),
            new Vector2(PanelWidth - 32f, 28f),
            19,
            TextAnchor.MiddleLeft);
        CreateLabel(
            "Description",
            "Record real clicks, drags, mouse movement, and keyboard input.",
            panel.transform,
            new Vector2(16f, -40f),
            new Vector2(PanelWidth - 32f, 22f),
            13,
            TextAnchor.MiddleLeft);

        CreateScenarioNameField();
        CreateButton("Previous", "<", panel.transform, new Vector2(288f, -72f), new Vector2(42f, 30f), BrowsePrevious);
        CreateButton("Next", ">", panel.transform, new Vector2(334f, -72f), new Vector2(42f, 30f), BrowseNext);
        CreateButton("Record", "Record", panel.transform, new Vector2(16f, -112f), new Vector2(180f, 36f), StartRecording);
        CreateButton("Replay", "Replay", panel.transform, new Vector2(208f, -112f), new Vector2(180f, 36f), StartPlaybackFromSelection);
        statusText = CreateLabel(
            "Status",
            status,
            panel.transform,
            new Vector2(16f, -154f),
            new Vector2(PanelWidth - 32f, 20f),
            13,
            TextAnchor.MiddleLeft);
        CreateLabel(
            "Shortcuts",
            "Ctrl+F8 record  |  Ctrl+F9 stop/save  |  Ctrl+F10 replay/cancel",
            panel.transform,
            new Vector2(16f, -176f),
            new Vector2(PanelWidth - 32f, 20f),
            12,
            TextAnchor.MiddleLeft);
    }

    private void CreateScenarioNameField()
    {
        var background = CreateImage(
            "ScenarioNameBackground",
            panel.transform,
            new Vector2(260f, 30f),
            new Vector2(16f, -70f),
            new Color(0.16f, 0.18f, 0.2f, 1f),
            new Vector2(0f, 1f));
        scenarioNameField = background.AddComponent<InputField>();
        scenarioNameField.targetGraphic = background.GetComponent<Image>();
        scenarioNameField.lineType = InputField.LineType.SingleLine;
        scenarioNameField.characterLimit = 64;

        var text = CreateLabel(
            "ScenarioNameText",
            "liquid-transfer-smoke",
            background.transform,
            new Vector2(8f, -3f),
            new Vector2(244f, 24f),
            14,
            TextAnchor.MiddleLeft);
        text.supportRichText = false;
        scenarioNameField.textComponent = text;

        var placeholder = CreateLabel(
            "ScenarioNamePlaceholder",
            "scenario-name",
            background.transform,
            new Vector2(8f, -3f),
            new Vector2(244f, 24f),
            14,
            TextAnchor.MiddleLeft);
        placeholder.color = new Color(1f, 1f, 1f, 0.45f);
        scenarioNameField.placeholder = placeholder;
    }

    private void CreateButton(
        string objectName,
        string label,
        Transform parent,
        Vector2 position,
        Vector2 size,
        UnityEngine.Events.UnityAction action)
    {
        var buttonObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        ConfigureRect(buttonObject.GetComponent<RectTransform>(), size, position, new Vector2(0f, 1f));

        var image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.16f, 0.36f, 0.48f, 1f);
        var button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);

        var buttonLabel = CreateLabel(
            objectName + "Label",
            label,
            buttonObject.transform,
            Vector2.zero,
            size,
            14,
            TextAnchor.MiddleCenter);
        buttonLabel.raycastTarget = false;
    }

    private static GameObject CreateImage(
        string objectName,
        Transform parent,
        Vector2 size,
        Vector2 position,
        Color color,
        Vector2 anchor)
    {
        var imageObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        imageObject.transform.SetParent(parent, false);
        ConfigureRect(imageObject.GetComponent<RectTransform>(), size, position, anchor);
        imageObject.GetComponent<Image>().color = color;
        return imageObject;
    }

    private static Text CreateLabel(
        string objectName,
        string content,
        Transform parent,
        Vector2 position,
        Vector2 size,
        int fontSize,
        TextAnchor alignment)
    {
        var textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Text));
        textObject.transform.SetParent(parent, false);
        ConfigureRect(textObject.GetComponent<RectTransform>(), size, position, new Vector2(0f, 1f));
        var text = textObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (!text.font)
        {
            text.font = Font.CreateDynamicFontFromOSFont("Arial", fontSize);
        }

        text.text = content;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    private static void ConfigureRect(
        RectTransform rect,
        Vector2 size,
        Vector2 position,
        Vector2 anchor)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private void EnsureEventSystem()
    {
        var eventSystems = FindObjectsOfType<EventSystem>();
        if (eventSystems.Length > 0)
        {
            if (ownedEventSystem && ownedEventSystem != EventSystem.current)
            {
                Destroy(ownedEventSystem.gameObject);
                ownedEventSystem = null;
            }

            return;
        }

        if (ownedEventSystem)
        {
            return;
        }

        var eventSystemObject = new GameObject(
            "InGameTestRecorderEventSystem",
            typeof(EventSystem),
            typeof(StandaloneInputModule));
        DontDestroyOnLoad(eventSystemObject);
        ownedEventSystem = eventSystemObject.GetComponent<EventSystem>();
    }

    private void StartRecording()
    {
        if (IsBusy)
        {
            SetStatus("Stop the current recording or replay first.", true);
            return;
        }

        if (!IsWindowsPlayer())
        {
            SetStatus("Input replay currently requires the Windows game build.", true);
            return;
        }

        if (!TryGetScenarioPath(scenarioNameField.text, out _, out var error))
        {
            SetStatus(error, true);
            return;
        }

        recordingScenario = new TestScenario
        {
            formatVersion = ScenarioFormatVersion,
            name = scenarioNameField.text.Trim(),
            recordedWidth = Screen.width,
            recordedHeight = Screen.height,
            events = new List<TestInputEvent>()
        };
        recordedKeysDown.Clear();
        previousMousePosition = Input.mousePosition;
        clock = Stopwatch.StartNew();
        panel.SetActive(false);
        SetStatus($"Recording '{recordingScenario.name}'. Press Ctrl+F9 to stop.", false);
        logger.LogInfo($"Recording scenario '{recordingScenario.name}'.");
    }

    private void StopRecording(bool eventLimitReached = false)
    {
        if (recordingScenario == null)
        {
            return;
        }

        var endTime = clock.ElapsedMilliseconds;
        foreach (var keyCode in recordedKeysDown.ToArray())
        {
            if (recordingScenario.events.Count >= MaximumScenarioEvents)
            {
                eventLimitReached = true;
                break;
            }

            AddEvent(KeyUp, endTime, keyCode: keyCode);
        }

        recordedKeysDown.Clear();
        for (var button = 0; button < 3; button++)
        {
            if (Input.GetMouseButton(button)
                && recordingScenario.events.Count < MaximumScenarioEvents)
            {
                AddEvent(MouseUp, endTime, button: button);
            }
            else if (Input.GetMouseButton(button))
            {
                eventLimitReached = true;
            }
        }

        var scenario = recordingScenario;
        recordingScenario = null;
        clock = null;
        panel.SetActive(true);

        if (!TryGetScenarioPath(scenario.name, out var path, out var pathError))
        {
            SetStatus(pathError, true);
            return;
        }

        try
        {
            Directory.CreateDirectory(ScenarioDirectory);
            File.WriteAllText(path, SerializeScenarioCsv(scenario), new UTF8Encoding(false));
        }
        catch (IOException exception)
        {
            SetStatus($"Could not save scenario: {exception.Message}", true);
            return;
        }
        catch (UnauthorizedAccessException exception)
        {
            SetStatus($"Could not save scenario: {exception.Message}", true);
            return;
        }

        RefreshScenarioFiles();
        var eventCount = scenario.events.Count;
        SetStatus(
            eventLimitReached
                ? $"Saved '{scenario.name}' ({eventCount} events); event limit reached."
                : $"Saved '{scenario.name}' ({eventCount} input events).",
            eventLimitReached);
        logger.LogInfo($"Saved scenario '{scenario.name}' with {eventCount} input events to '{path}'.");
    }

    private void RecordInputFrame()
    {
        var position = Input.mousePosition;
        if (position != previousMousePosition)
        {
            var x = Screen.width > 0 ? position.x / Screen.width : 0f;
            var y = Screen.height > 0 ? position.y / Screen.height : 0f;
            if (!AddEvent(MouseMove, clock.ElapsedMilliseconds, x, y))
            {
                return;
            }

            previousMousePosition = position;
        }

        for (var button = 0; button < 3; button++)
        {
            if (Input.GetMouseButtonDown(button))
            {
                if (!AddEvent(MouseDown, clock.ElapsedMilliseconds, button: button))
                {
                    return;
                }
            }

            if (Input.GetMouseButtonUp(button))
            {
                if (!AddEvent(MouseUp, clock.ElapsedMilliseconds, button: button))
                {
                    return;
                }
            }
        }

        var controlChord = IsControlPressed()
            && (Input.GetKey(KeyCode.F8) || Input.GetKey(KeyCode.F9) || Input.GetKey(KeyCode.F10));
        foreach (var keyCode in KeyboardKeyCodes)
        {
            if (keyCode == (int)KeyCode.F8
                || keyCode == (int)KeyCode.F9
                || keyCode == (int)KeyCode.F10
                || (controlChord
                    && (keyCode == (int)KeyCode.LeftControl
                        || keyCode == (int)KeyCode.RightControl)))
            {
                continue;
            }

            var key = (KeyCode)keyCode;
            if (Input.GetKeyDown(key) && TryGetVirtualKey(keyCode, out _))
            {
                if (!AddEvent(KeyDown, clock.ElapsedMilliseconds, keyCode: keyCode))
                {
                    return;
                }

                recordedKeysDown.Add(keyCode);
            }

            if (Input.GetKeyUp(key) && recordedKeysDown.Remove(keyCode))
            {
                if (!AddEvent(KeyUp, clock.ElapsedMilliseconds, keyCode: keyCode))
                {
                    return;
                }
            }
        }
    }

    private bool AddEvent(
        int type,
        long timeMilliseconds,
        float x = 0f,
        float y = 0f,
        int button = 0,
        int keyCode = 0)
    {
        if (recordingScenario.events.Count >= MaximumScenarioEvents)
        {
            StopRecording(eventLimitReached: true);
            return false;
        }

        recordingScenario.events.Add(new TestInputEvent
        {
            timeMilliseconds = timeMilliseconds,
            type = type,
            x = x,
            y = y,
            button = button,
            keyCode = keyCode
        });
        return true;
    }

    private void StartPlaybackFromSelection()
    {
        if (IsBusy)
        {
            SetStatus("Stop the current recording or replay first.", true);
            return;
        }

        if (!IsWindowsPlayer())
        {
            SetStatus("Input replay currently requires the Windows game build.", true);
            return;
        }

        if (!TryGetScenarioPath(scenarioNameField.text, out var csvPath, out var pathError))
        {
            SetStatus(pathError, true);
            return;
        }

        var legacyJsonPath = Path.ChangeExtension(csvPath, ".json");
        var path = File.Exists(csvPath) ? csvPath : legacyJsonPath;
        TestScenario scenario;
        try
        {
            var fileInfo = new FileInfo(path);
            if (!fileInfo.Exists)
            {
                SetStatus($"Scenario '{scenarioNameField.text.Trim()}' was not found.", true);
                return;
            }

            if (fileInfo.Length > MaximumScenarioFileBytes)
            {
                SetStatus("Scenario file is too large to load.", true);
                return;
            }

            var scenarioText = File.ReadAllText(path);
            if (string.Equals(Path.GetExtension(path), ".csv", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryParseScenarioCsv(scenarioText, out scenario, out var csvError))
                {
                    SetStatus(csvError, true);
                    return;
                }
            }
            else
            {
                scenario = JsonUtility.FromJson<TestScenario>(scenarioText);
            }
        }
        catch (IOException exception)
        {
            SetStatus($"Could not load scenario: {exception.Message}", true);
            return;
        }
        catch (UnauthorizedAccessException exception)
        {
            SetStatus($"Could not load scenario: {exception.Message}", true);
            return;
        }
        catch (ArgumentException exception)
        {
            SetStatus($"Scenario file is invalid: {exception.Message}", true);
            return;
        }

        if (!ValidateScenario(scenario, out var validationError))
        {
            SetStatus(validationError, true);
            return;
        }

        playbackWindow = NativeInput.GetForegroundWindow();
        if (!NativeInput.IsCurrentProcessWindow(playbackWindow))
        {
            SetStatus("Focus the game window before replaying.", true);
            return;
        }

        playbackScenario = scenario;
        playbackEventIndex = 0;
        playbackStartMilliseconds = Stopwatch.GetTimestamp();
        injectedKeysDown.Clear();
        injectedMouseButtonsDown.Clear();
        panel.SetActive(false);
        SetStatus($"Replaying '{scenario.name}'. Ctrl+F10 cancels.", false);
        logger.LogInfo($"Replaying scenario '{scenario.name}' ({scenario.events.Count} events).");
    }

    private void AdvancePlayback()
    {
        if (NativeInput.GetForegroundWindow() != playbackWindow)
        {
            StopPlayback("Replay stopped because the game lost focus.", false);
            return;
        }

        var elapsedMilliseconds = (Stopwatch.GetTimestamp() - playbackStartMilliseconds)
            * 1000L / Stopwatch.Frequency;
        while (playbackEventIndex < playbackScenario.events.Count
            && playbackScenario.events[playbackEventIndex].timeMilliseconds <= elapsedMilliseconds)
        {
            var inputEvent = playbackScenario.events[playbackEventIndex];
            if (!ApplyEvent(inputEvent, out var error))
            {
                StopPlayback($"Replay failed: {error}", true);
                return;
            }

            playbackEventIndex++;
        }

        if (playbackEventIndex >= playbackScenario.events.Count)
        {
            StopPlayback($"Replay completed: '{playbackScenario.name}'.", false);
        }
    }

    private bool ApplyEvent(TestInputEvent inputEvent, out string error)
    {
        switch (inputEvent.type)
        {
            case MouseMove:
                return NativeInput.SetClientCursorPosition(
                    playbackWindow,
                    inputEvent.x,
                    inputEvent.y,
                    out error);
            case MouseDown:
            case MouseUp:
                if (!NativeInput.SetMouseButton(inputEvent.button, inputEvent.type == MouseDown, out error))
                {
                    return false;
                }

                if (inputEvent.type == MouseDown)
                {
                    injectedMouseButtonsDown.Add(inputEvent.button);
                }
                else
                {
                    injectedMouseButtonsDown.Remove(inputEvent.button);
                }

                return true;
            case KeyDown:
            case KeyUp:
                if (!NativeInput.SetKey(inputEvent.keyCode, inputEvent.type == KeyDown, out error))
                {
                    return false;
                }

                if (inputEvent.type == KeyDown)
                {
                    injectedKeysDown.Add(inputEvent.keyCode);
                }
                else
                {
                    injectedKeysDown.Remove(inputEvent.keyCode);
                }

                return true;
            default:
                error = $"Unknown input event type {inputEvent.type}.";
                return false;
        }
    }

    private void StopPlayback(string message, bool isError)
    {
        var wasPlaying = playbackScenario != null;
        playbackScenario = null;
        playbackEventIndex = 0;
        playbackWindow = IntPtr.Zero;
        ReleaseInjectedInputs();
        if (panel)
        {
            panel.SetActive(true);
        }

        SetStatus(message, isError);
        if (wasPlaying)
        {
            logger.LogInfo(message);
        }
    }

    private void ReleaseInjectedInputs()
    {
        foreach (var keyCode in injectedKeysDown.ToArray())
        {
            if (!NativeInput.SetKey(keyCode, false, out var error))
            {
                logger?.LogError($"Could not release replayed key {keyCode}: {error}");
            }
        }

        foreach (var button in injectedMouseButtonsDown.ToArray())
        {
            if (!NativeInput.SetMouseButton(button, false, out var error))
            {
                logger?.LogError($"Could not release replayed mouse button {button}: {error}");
            }
        }

        injectedKeysDown.Clear();
        injectedMouseButtonsDown.Clear();
    }

    private bool ValidateScenario(TestScenario scenario, out string error)
    {
        if (scenario == null || scenario.formatVersion != ScenarioFormatVersion)
        {
            error = "Unsupported or invalid scenario format.";
            return false;
        }

        if (scenario.events == null || scenario.events.Count > MaximumScenarioEvents)
        {
            error = "Scenario has an invalid or excessive event list.";
            return false;
        }

        long previousTime = -1;
        foreach (var inputEvent in scenario.events)
        {
            if (inputEvent == null
                || inputEvent.timeMilliseconds < previousTime
                || inputEvent.timeMilliseconds < 0)
            {
                error = "Scenario events are malformed or out of order.";
                return false;
            }

            previousTime = inputEvent.timeMilliseconds;
            if (inputEvent.type == MouseMove)
            {
                if (float.IsNaN(inputEvent.x) || float.IsInfinity(inputEvent.x)
                    || float.IsNaN(inputEvent.y) || float.IsInfinity(inputEvent.y))
                {
                    error = "Scenario contains an invalid mouse position.";
                    return false;
                }
            }
            else if (inputEvent.type == MouseDown || inputEvent.type == MouseUp)
            {
                if (inputEvent.button < 0 || inputEvent.button > 2)
                {
                    error = "Scenario contains an unsupported mouse button.";
                    return false;
                }
            }
            else if (inputEvent.type == KeyDown || inputEvent.type == KeyUp)
            {
                if (!TryGetVirtualKey(inputEvent.keyCode, out _))
                {
                    error = $"Scenario contains an unsupported key code ({inputEvent.keyCode}).";
                    return false;
                }
            }
            else
            {
                error = $"Scenario contains an unknown event type ({inputEvent.type}).";
                return false;
            }
        }

        error = null;
        return true;
    }

    private void RefreshScenarioFiles()
    {
        try
        {
            Directory.CreateDirectory(ScenarioDirectory);
            scenarioFiles.Clear();
            scenarioFiles.AddRange(Directory.GetFiles(ScenarioDirectory, "*.csv"));
            foreach (var legacyJsonPath in Directory.GetFiles(ScenarioDirectory, "*.json"))
            {
                var csvPath = Path.ChangeExtension(legacyJsonPath, ".csv");
                if (!File.Exists(csvPath))
                {
                    scenarioFiles.Add(legacyJsonPath);
                }
            }
            scenarioFiles.Sort(StringComparer.OrdinalIgnoreCase);
            selectedScenarioIndex = scenarioFiles.Count - 1;
            if (selectedScenarioIndex >= 0)
            {
                scenarioNameField.text = Path.GetFileNameWithoutExtension(
                    scenarioFiles[selectedScenarioIndex]);
            }
        }
        catch (IOException exception)
        {
            SetStatus($"Could not read scenario folder: {exception.Message}", true);
        }
        catch (UnauthorizedAccessException exception)
        {
            SetStatus($"Could not read scenario folder: {exception.Message}", true);
        }
    }

    private void BrowsePrevious()
    {
        BrowseScenario(-1);
    }

    private void BrowseNext()
    {
        BrowseScenario(1);
    }

    private void BrowseScenario(int direction)
    {
        if (scenarioFiles.Count == 0)
        {
            SetStatus("No saved scenarios yet.", false);
            return;
        }

        selectedScenarioIndex = (selectedScenarioIndex + direction + scenarioFiles.Count)
            % scenarioFiles.Count;
        scenarioNameField.text = Path.GetFileNameWithoutExtension(
            scenarioFiles[selectedScenarioIndex]);
        SetStatus($"Selected '{scenarioNameField.text}'.", false);
    }

    private static bool TryGetScenarioPath(string rawName, out string path, out string error)
    {
        var name = rawName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 64 || name == "." || name == "..")
        {
            path = null;
            error = "Enter a scenario name (1-64 characters).";
            return false;
        }

        foreach (var character in name)
        {
            if (!(char.IsLetterOrDigit(character)
                || character == '-'
                || character == '_'
                || character == '.'))
            {
                path = null;
                error = "Use only letters, numbers, hyphens, underscores, and periods in scenario names.";
                return false;
            }
        }

        if (name.Contains("..") || name[0] == '.')
        {
            path = null;
            error = "Scenario names cannot contain path traversal or start with a period.";
            return false;
        }

        path = Path.Combine(ScenarioDirectory, name + ".csv");
        error = null;
        return true;
    }

    private static string SerializeScenarioCsv(TestScenario scenario)
    {
        var builder = new StringBuilder();
        builder.AppendLine(ScenarioCsvHeader);
        builder.Append("name,").Append(scenario.name).AppendLine(",,,,");
        builder.Append("resolution,")
            .Append(scenario.recordedWidth.ToString(CultureInfo.InvariantCulture))
            .Append(',')
            .Append(scenario.recordedHeight.ToString(CultureInfo.InvariantCulture))
            .AppendLine(",,,");
        builder.AppendLine(ScenarioCsvColumns);

        foreach (var inputEvent in scenario.events)
        {
            var fields = new[]
            {
                inputEvent.timeMilliseconds.ToString(CultureInfo.InvariantCulture),
                GetActionName(inputEvent.type),
                inputEvent.type == MouseMove
                    ? inputEvent.x.ToString("R", CultureInfo.InvariantCulture)
                    : string.Empty,
                inputEvent.type == MouseMove
                    ? inputEvent.y.ToString("R", CultureInfo.InvariantCulture)
                    : string.Empty,
                inputEvent.type == MouseDown || inputEvent.type == MouseUp
                    ? GetMouseButtonName(inputEvent.button)
                    : string.Empty,
                inputEvent.type == KeyDown || inputEvent.type == KeyUp
                    ? ((KeyCode)inputEvent.keyCode).ToString()
                    : string.Empty
            };
            builder.AppendLine(string.Join(",", fields));
        }

        return builder.ToString();
    }

    private static bool TryParseScenarioCsv(
        string contents,
        out TestScenario scenario,
        out string error)
    {
        scenario = null;
        using (var reader = new StringReader(contents))
        {
            if (reader.ReadLine()?.TrimStart('\uFEFF') != ScenarioCsvHeader)
            {
                error = "Unsupported scenario CSV format or version.";
                return false;
            }

            var nameLine = reader.ReadLine()?.Split(',');
            if (nameLine == null
                || nameLine.Length != 6
                || nameLine[0] != "name"
                || !IsValidScenarioName(nameLine[1])
                || nameLine.Skip(2).Any(field => field.Length != 0))
            {
                error = "Scenario CSV has an invalid name row.";
                return false;
            }

            var resolutionLine = reader.ReadLine()?.Split(',');
            if (resolutionLine == null
                || resolutionLine.Length != 6
                || resolutionLine[0] != "resolution"
                || !int.TryParse(resolutionLine[1], NumberStyles.None, CultureInfo.InvariantCulture, out var width)
                || !int.TryParse(resolutionLine[2], NumberStyles.None, CultureInfo.InvariantCulture, out var height)
                || width <= 0
                || height <= 0
                || resolutionLine.Skip(3).Any(field => field.Length != 0))
            {
                error = "Scenario CSV has an invalid resolution row.";
                return false;
            }

            if (reader.ReadLine() != ScenarioCsvColumns)
            {
                error = "Scenario CSV is missing the expected event columns.";
                return false;
            }

            scenario = new TestScenario
            {
                formatVersion = ScenarioFormatVersion,
                name = nameLine[1],
                recordedWidth = width,
                recordedHeight = height,
                events = new List<TestInputEvent>()
            };

            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length == 0)
                {
                    continue;
                }

                if (scenario.events.Count >= MaximumScenarioEvents)
                {
                    error = "Scenario CSV exceeds the supported event limit.";
                    scenario = null;
                    return false;
                }

                if (!TryParseScenarioEvent(line, out var inputEvent))
                {
                    error = $"Invalid event row near item {scenario.events.Count + 1}.";
                    scenario = null;
                    return false;
                }

                scenario.events.Add(inputEvent);
            }
        }

        error = null;
        return true;
    }

    private static bool TryParseScenarioEvent(string line, out TestInputEvent inputEvent)
    {
        inputEvent = null;
        var fields = line.Split(',');
        if (fields.Length != 6
            || !long.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out var time)
            || time < 0
            || !TryParseActionName(fields[1], out var type))
        {
            return false;
        }

        var parsedEvent = new TestInputEvent
        {
            timeMilliseconds = time,
            type = type
        };
        switch (type)
        {
            case MouseMove:
                if (!float.TryParse(fields[2], NumberStyles.Float, CultureInfo.InvariantCulture, out parsedEvent.x)
                    || !float.TryParse(fields[3], NumberStyles.Float, CultureInfo.InvariantCulture, out parsedEvent.y)
                    || fields[4].Length != 0
                    || fields[5].Length != 0)
                {
                    return false;
                }

                break;
            case MouseDown:
            case MouseUp:
                if (fields[2].Length != 0
                    || fields[3].Length != 0
                    || !TryParseMouseButtonName(fields[4], out parsedEvent.button)
                    || fields[5].Length != 0)
                {
                    return false;
                }

                break;
            case KeyDown:
            case KeyUp:
                if (fields[2].Length != 0
                    || fields[3].Length != 0
                    || fields[4].Length != 0
                    || !Enum.TryParse(fields[5], out KeyCode keyCode)
                    || !TryGetVirtualKey((int)keyCode, out _))
                {
                    return false;
                }

                parsedEvent.keyCode = (int)keyCode;
                break;
            default:
                return false;
        }

        inputEvent = parsedEvent;
        return true;
    }

    private static bool IsValidScenarioName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 64 || name.Contains("..") || name[0] == '.')
        {
            return false;
        }

        foreach (var character in name)
        {
            if (!(char.IsLetterOrDigit(character)
                || character == '-'
                || character == '_'
                || character == '.'))
            {
                return false;
            }
        }

        return true;
    }

    private static string GetActionName(int type)
    {
        switch (type)
        {
            case MouseMove: return "move";
            case MouseDown: return "mouse-down";
            case MouseUp: return "mouse-up";
            case KeyDown: return "key-down";
            case KeyUp: return "key-up";
            default: throw new InvalidDataException($"Unknown input event type {type}.");
        }
    }

    private static bool TryParseActionName(string action, out int type)
    {
        switch (action)
        {
            case "move": type = MouseMove; return true;
            case "mouse-down": type = MouseDown; return true;
            case "mouse-up": type = MouseUp; return true;
            case "key-down": type = KeyDown; return true;
            case "key-up": type = KeyUp; return true;
            default: type = -1; return false;
        }
    }

    private static string GetMouseButtonName(int button)
    {
        switch (button)
        {
            case 0: return "left";
            case 1: return "right";
            case 2: return "middle";
            default: throw new InvalidDataException($"Unknown mouse button {button}.");
        }
    }

    private static bool TryParseMouseButtonName(string name, out int button)
    {
        switch (name)
        {
            case "left": button = 0; return true;
            case "right": button = 1; return true;
            case "middle": button = 2; return true;
            default: button = -1; return false;
        }
    }

    private void SetStatus(string message, bool isError)
    {
        status = message;
        if (statusText)
        {
            statusText.text = status;
            statusText.color = isError
                ? new Color(1f, 0.55f, 0.48f, 1f)
                : Color.white;
        }

        if (isError)
        {
            logger?.LogError(message);
        }
    }

    private static bool IsWindowsPlayer() =>
        Application.platform == RuntimePlatform.WindowsPlayer
        || Application.platform == RuntimePlatform.WindowsEditor;

    private static bool IsControlPressed() =>
        Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);

    private static int[] GetKeyboardKeyCodes()
    {
        var keyCodes = new HashSet<int>();
        foreach (KeyCode keyCode in Enum.GetValues(typeof(KeyCode)))
        {
            var value = (int)keyCode;
            if (value >= 8 && value < 330 && value != (int)KeyCode.Mouse0
                && value != (int)KeyCode.Mouse1 && value != (int)KeyCode.Mouse2
                && value != (int)KeyCode.Mouse3 && value != (int)KeyCode.Mouse4
                && value != (int)KeyCode.Mouse5 && value != (int)KeyCode.Mouse6
                && TryGetVirtualKey(value, out _))
            {
                keyCodes.Add(value);
            }
        }

        return keyCodes.OrderBy(value => value).ToArray();
    }

    private static bool TryGetVirtualKey(int keyCode, out ushort virtualKey)
    {
        if (keyCode >= 'a' && keyCode <= 'z')
        {
            virtualKey = (ushort)(keyCode - ('a' - 'A'));
            return true;
        }

        if ((keyCode >= '0' && keyCode <= '9')
            || keyCode == 8
            || keyCode == 9
            || keyCode == 13
            || keyCode == 27
            || keyCode == 32)
        {
            virtualKey = (ushort)keyCode;
            return true;
        }

        switch ((KeyCode)keyCode)
        {
            case KeyCode.Backspace: virtualKey = 0x08; return true;
            case KeyCode.Tab: virtualKey = 0x09; return true;
            case KeyCode.Clear: virtualKey = 0x0C; return true;
            case KeyCode.Return:
            case KeyCode.KeypadEnter: virtualKey = 0x0D; return true;
            case KeyCode.Pause: virtualKey = 0x13; return true;
            case KeyCode.Escape: virtualKey = 0x1B; return true;
            case KeyCode.Space: virtualKey = 0x20; return true;
            case KeyCode.PageUp: virtualKey = 0x21; return true;
            case KeyCode.PageDown: virtualKey = 0x22; return true;
            case KeyCode.End: virtualKey = 0x23; return true;
            case KeyCode.Home: virtualKey = 0x24; return true;
            case KeyCode.LeftArrow: virtualKey = 0x25; return true;
            case KeyCode.UpArrow: virtualKey = 0x26; return true;
            case KeyCode.RightArrow: virtualKey = 0x27; return true;
            case KeyCode.DownArrow: virtualKey = 0x28; return true;
            case KeyCode.Insert: virtualKey = 0x2D; return true;
            case KeyCode.Delete: virtualKey = 0x2E; return true;
            case KeyCode.Keypad0: virtualKey = 0x60; return true;
            case KeyCode.Keypad1: virtualKey = 0x61; return true;
            case KeyCode.Keypad2: virtualKey = 0x62; return true;
            case KeyCode.Keypad3: virtualKey = 0x63; return true;
            case KeyCode.Keypad4: virtualKey = 0x64; return true;
            case KeyCode.Keypad5: virtualKey = 0x65; return true;
            case KeyCode.Keypad6: virtualKey = 0x66; return true;
            case KeyCode.Keypad7: virtualKey = 0x67; return true;
            case KeyCode.Keypad8: virtualKey = 0x68; return true;
            case KeyCode.Keypad9: virtualKey = 0x69; return true;
            case KeyCode.KeypadMultiply: virtualKey = 0x6A; return true;
            case KeyCode.KeypadPlus: virtualKey = 0x6B; return true;
            case KeyCode.KeypadMinus: virtualKey = 0x6D; return true;
            case KeyCode.KeypadPeriod: virtualKey = 0x6E; return true;
            case KeyCode.KeypadDivide: virtualKey = 0x6F; return true;
            case KeyCode.F1: virtualKey = 0x70; return true;
            case KeyCode.F2: virtualKey = 0x71; return true;
            case KeyCode.F3: virtualKey = 0x72; return true;
            case KeyCode.F4: virtualKey = 0x73; return true;
            case KeyCode.F5: virtualKey = 0x74; return true;
            case KeyCode.F6: virtualKey = 0x75; return true;
            case KeyCode.F7: virtualKey = 0x76; return true;
            case KeyCode.F8: virtualKey = 0x77; return true;
            case KeyCode.F9: virtualKey = 0x78; return true;
            case KeyCode.F10: virtualKey = 0x79; return true;
            case KeyCode.F11: virtualKey = 0x7A; return true;
            case KeyCode.F12: virtualKey = 0x7B; return true;
            case KeyCode.F13: virtualKey = 0x7C; return true;
            case KeyCode.F14: virtualKey = 0x7D; return true;
            case KeyCode.F15: virtualKey = 0x7E; return true;
            case KeyCode.Numlock: virtualKey = 0x90; return true;
            case KeyCode.ScrollLock: virtualKey = 0x91; return true;
            case KeyCode.LeftShift: virtualKey = 0xA0; return true;
            case KeyCode.RightShift: virtualKey = 0xA1; return true;
            case KeyCode.LeftControl: virtualKey = 0xA2; return true;
            case KeyCode.RightControl: virtualKey = 0xA3; return true;
            case KeyCode.LeftAlt: virtualKey = 0xA4; return true;
            case KeyCode.RightAlt: virtualKey = 0xA5; return true;
            case KeyCode.Semicolon: virtualKey = 0xBA; return true;
            case KeyCode.Equals: virtualKey = 0xBB; return true;
            case KeyCode.Comma: virtualKey = 0xBC; return true;
            case KeyCode.Minus: virtualKey = 0xBD; return true;
            case KeyCode.Period: virtualKey = 0xBE; return true;
            case KeyCode.Slash: virtualKey = 0xBF; return true;
            case KeyCode.BackQuote: virtualKey = 0xC0; return true;
            case KeyCode.LeftBracket: virtualKey = 0xDB; return true;
            case KeyCode.Backslash: virtualKey = 0xDC; return true;
            case KeyCode.RightBracket: virtualKey = 0xDD; return true;
            case KeyCode.Quote: virtualKey = 0xDE; return true;
            case KeyCode.CapsLock: virtualKey = 0x14; return true;
            case KeyCode.LeftWindows: virtualKey = 0x5B; return true;
            case KeyCode.RightWindows: virtualKey = 0x5C; return true;
            default:
                virtualKey = 0;
                return false;
        }
    }

    [Serializable]
    private sealed class TestScenario
    {
        public int formatVersion;
        public string name;
        public int recordedWidth;
        public int recordedHeight;
        public List<TestInputEvent> events;
    }

    [Serializable]
    private sealed class TestInputEvent
    {
        public long timeMilliseconds;
        public int type;
        public float x;
        public float y;
        public int button;
        public int keyCode;
    }

    private static class NativeInput
    {
        private const uint InputMouse = 0;
        private const uint InputKeyboard = 1;
        private const uint MouseLeftDown = 0x0002;
        private const uint MouseLeftUp = 0x0004;
        private const uint MouseRightDown = 0x0008;
        private const uint MouseRightUp = 0x0010;
        private const uint MouseMiddleDown = 0x0020;
        private const uint MouseMiddleUp = 0x0040;
        private const uint KeyUpFlag = 0x0002;

        internal static bool IsCurrentProcessWindow(IntPtr window)
        {
            if (window == IntPtr.Zero)
            {
                return false;
            }

            GetWindowThreadProcessId(window, out var processId);
            return processId == (uint)Process.GetCurrentProcess().Id;
        }

        internal static bool SetClientCursorPosition(
            IntPtr window,
            float normalizedX,
            float normalizedY,
            out string error)
        {
            if (!GetClientRect(window, out var clientRect))
            {
                error = $"Could not read the game window size (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            var width = clientRect.Right - clientRect.Left;
            var height = clientRect.Bottom - clientRect.Top;
            var point = new NativePoint
            {
                X = Mathf.Clamp(Mathf.RoundToInt(normalizedX * width), 0, Math.Max(width - 1, 0)),
                Y = Mathf.Clamp(Mathf.RoundToInt((1f - normalizedY) * height), 0, Math.Max(height - 1, 0))
            };
            if (!ClientToScreen(window, ref point))
            {
                error = $"Could not map game coordinates to the desktop (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            if (!SetCursorPos(point.X, point.Y))
            {
                error = $"Could not move the cursor (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            error = null;
            return true;
        }

        internal static bool SetMouseButton(int button, bool down, out string error)
        {
            uint flags;
            switch (button)
            {
                case 0: flags = down ? MouseLeftDown : MouseLeftUp; break;
                case 1: flags = down ? MouseRightDown : MouseRightUp; break;
                case 2: flags = down ? MouseMiddleDown : MouseMiddleUp; break;
                default:
                    error = $"Unsupported mouse button {button}.";
                    return false;
            }

            return SendMouse(flags, out error);
        }

        internal static bool SetKey(int keyCode, bool down, out string error)
        {
            if (!TryGetVirtualKey(keyCode, out var virtualKey))
            {
                error = $"Unsupported key code {keyCode}.";
                return false;
            }

            var input = new NativeInputData
            {
                Type = InputKeyboard,
                Data = new NativeInputUnion
                {
                    Keyboard = new NativeKeyboardInput
                    {
                        VirtualKey = virtualKey,
                        Flags = down ? 0u : KeyUpFlag
                    }
                }
            };

            return Send(input, out error);
        }

        private static bool SendMouse(uint flags, out string error)
        {
            var input = new NativeInputData
            {
                Type = InputMouse,
                Data = new NativeInputUnion
                {
                    Mouse = new NativeMouseInput { Flags = flags }
                }
            };
            return Send(input, out error);
        }

        private static bool Send(NativeInputData input, out string error)
        {
            if (SendInput(1, new[] { input }, Marshal.SizeOf(typeof(NativeInputData))) != 1)
            {
                error = $"Windows rejected simulated input (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            error = null;
            return true;
        }

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetClientRect(IntPtr window, out NativeRect rect);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ClientToScreen(IntPtr window, ref NativePoint point);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint count, NativeInputData[] inputs, int inputSize);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeInputData
        {
            public uint Type;
            public NativeInputUnion Data;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct NativeInputUnion
        {
            [FieldOffset(0)]
            public NativeMouseInput Mouse;

            [FieldOffset(0)]
            public NativeKeyboardInput Keyboard;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeMouseInput
        {
            public int X;
            public int Y;
            public uint MouseData;
            public uint Flags;
            public uint Time;
            public IntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeKeyboardInput
        {
            public ushort VirtualKey;
            public ushort ScanCode;
            public uint Flags;
            public uint Time;
            public IntPtr ExtraInfo;
        }
    }
}
