using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using System.Collections;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace InGameTestRecorder;

[DefaultExecutionOrder(32000)]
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
    private const int WaitForBasicTutorial = 5;
    private const int WaitForInventoryOpen = 6;
    private const int ExitGame = 7;
    private const int OpenInventory = 8;
    private const int CaptureScreen = 9;
    private const int MinimizeWindow = 10;
    private const int WaitForCraftingOpen = 11;
    private const int OpenCrafting = 12;
    private const int SelectGlowfruitBiochem = 13;
    private const int ClickCraftButton = 14;
    private const int WaitForLiquidTransferMinigame = 15;
    private const int WaitForLiquidTransferMinigameClosed = 16;
    private const int MoveToMiddleGlowfruit = 17;
    private const int ClickMiddleGlowfruit = 18;
    private const int WaitForNonSteamHostGameplay = 19;
    private const int PrepareGlowfruitCraftLoadout = 20;
    private const int FinishLiquidTransferMinigame = 21;
    private const int WaitForNonSteamMultiplayerPair = 22;
    private const int WaitForGlowfruitCraftLoadout = 23;
    private const int WaitForNonSteamClientLateJoin = 24;
    private const int JoinNonSteamClientLateJoin = 25;
    private const int PrepareMultiGlowfruitCraftLoadout = 26;
    private const int ArmGlowfruitCraftVerification = 27;
    private const int ClickAllGlowfruitSources = 28;
    private const int WaitForGlowfruitCraftVerified = 29;
    private const int PrepareGroundGlowfruitDeletionLoadout = 30;
    private const int DeleteGroundGlowfruit = 31;
    private const int WaitForGroundGlowfruitDeletionLoadout = 32;
    private const int WaitForGroundGlowfruitDeleted = 33;
    private const int StartGameLiquidDrainTransfer = 34;
    private const int TeleportLiquidDropsThroughOpeningsAction = 35;
    private const int VerifyGameLiquidDrainTransfer = 36;
    private const int DeleteLiquidTransferSourceItem = 37;
    private const int ObserveLiquidTransferSourceDeletion = 38;
    private const int FinishLiquidTransferAfterSourceDeletion = 39;
    private const int ReportLiquidTransferSourceDeletionOutcome = 40;
    private const int DeleteLiquidTransferReceiverItem = 41;
    private const int ObserveLiquidTransferReceiverDeletion = 42;
    private const int FinishLiquidTransferAfterReceiverDeletion = 43;
    private const int ReportLiquidTransferReceiverDeletionOutcome = 44;
    private const int PrepareBottleCapsTransferLoadout = 45;
    private const int UnsealBottleCapsReceiver = 46;
    private const int UnsealBottleCapsSourceOne = 47;
    private const int UnsealBottleCapsSourceTwo = 48;
    private const int AssertBottleCapsSourceBlocksTransfer = 49;
    private const int StartBottleCapsTransferOne = 50;
    private const int ApplyBottleCapToReceiver = 51;
    private const int AssertBottleCapsReceiverBlocksTransfer = 52;
    private const int StartBottleCapsTransferTwo = 53;
    private const int VerifyBottleCapsTransfer = 54;
    private const int WaitForBottleCapsTransferLoadout = 55;
    private const int WaitForBottleCapsStateChange = 56;
    private const int AssertBottleCapsMultiplayerReady = 57;
    private const int PrepareCerealDirectLoadout = 58;
    private const int PrepareCerealIntermediateLoadout = 59;
    private const int SelectCerealRecipe = 60;
    private const int ClickCerealCraftButton = 61;
    private const int TeleportCerealDropsThroughOpenings = 62;
    private const int VerifyCerealCraft = 63;
    private const int WaitForCerealCraftLoadout = 64;
    private const int WaitForCerealCraftVerified = 65;
    private const int VerifyCraftingDisabled = 66;
    private const int FillBiochemContainerNearlyFull = 67;
    private const int StartNearFullContainerTransfer = 68;
    private const int CloseLiquidTransferMinigameWithoutFinishing = 69;
    private const int PrepareLocalGlowfruitCraftLoadout = 70;
    private const int StartNearFullLiquidDrainingMinigame = 71;
    private const int StartMinibarrelSourceTransfer = 72;
    private const int StartFunnelTransfer = 73;
    private const int StartSodaCanTransfer = 74;
    private const int TrackGlowfruitPositions = 75;
    private const int ClickMiddleGlowfruitWithInput = 76;
    private const string LiquidTransferMinigameTypeName = "LiquidTransferMinigame";
    private const string CraftingDisabledScenarioName = "nonsteam-host-crafting-disabled";
    private const int WindowWidth = 640;
    private const int WindowHeight = 360;
    private const int BasicTutorialTimeoutUpdates = 7200;
    private const int NonSteamHostTimeoutUpdates = 7200;
    private const int CerealCraftMultiplayerTimeoutUpdates = 14400;
    private const int InventoryTimeoutUpdates = 900;
    private const int MinigameCloseTimeoutUpdates = 180;
    private const int GlowfruitCraftVerificationTimeoutUpdates = 1800;
    private const int GlowfruitClickHandMoveTimeoutUpdates = 600;
    private const int GlowfruitClickStartTimeoutUpdates = 60;
    private const int GlowfruitClickStateLogIntervalUpdates = 15;
    private const int GlowfruitClickCount = 30;
    private const int GlowfruitHandStableUpdates = 10;
    private const float GlowfruitClickPositionTolerance = 12f;
    private const float GlowfruitHandStillTolerance = 0.5f;
    private const int CerealCraftVerificationTimeoutUpdates = 7200;
    private const float CerealIngredientAmountMilliliters = 500f;
    private const float CerealSimulationLossToleranceMilliliters = 15f;
    private const float CerealCraftAmountTolerance = 0.1f;
    private const int MultiGlowfruitCraftFruitCount = 3;
    private const float GlowfruitCraftOutputMilliliters = 10f;
    private const float GlowfruitCraftAmountTolerance = 0.05f;
    private const float LiquidTransferLossTolerance = 2f;
    private const string UnfocusPauseControllerType = "QoL_Unknown.EnhancedMenuController";
    private const string UnfocusPauseMethod = "RequestPauseForApplicationUnfocus";
    private const string MultiplayerUiType = "Together.UIBullshit";
    private const string MultiplayerBackgroundMethod = "SecondUpdate";
    private const string MultiplayerWorldType = "Together.WorldMP";
    private const string MultiplayerWorldGenerationMethod = "Patched_FinishWorldGeneration";
    private const string MultiplayerLifecycleType = "Together.Multiplayer";
    private const string MultiplayerDestroyMethod = "OnDestroy";
    private const string MultiplayerDisabledButtonType =
        "KrokoshaCasualtiesMP_DISABLED_STATE.KrokoshaCasualtiesMP_DISABLED_BUTTON_HANDLER";
    private const string MultiplayerDisabledButtonAwakeMethod = "Awake";

    private static readonly int[] KeyboardKeyCodes = GetKeyboardKeyCodes();
    private static bool unattendedTestMode;
    private static Harmony unattendedTestHarmony;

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
    private ConfigEntry<string> autoRunScenario;
    private string hostClientShutdownSignalPath;
    private IEnumerator liquidDropTransferRoutine;
    private WaterContainerItem liquidDrainTestSource;
    private WaterContainerItem liquidDrainTestReceiver;
    private float liquidDrainTestExpectedTotal;
    private float liquidDrainTestInitialSourceAmount;
    private float liquidDrainTestInitialSourceBiochem;
    private float liquidDrainTestInitialReceiverAmount;
    private float liquidDrainTestInitialReceiverBiochem;
    private float liquidDrainTestInitialPlayerBiochem;
    private string liquidTransferSourceDeletionItemId;
    private float liquidTransferSourceDeletionStartingAmount;
    private float liquidTransferSourceSimulationAfterDeletion;
    private float liquidTransferReceiverSimulationAfterDeletion;
    private int liquidTransferDropCountAfterDeletion;
    private bool liquidTransferSourceDeletionRequested;
    private bool liquidTransferSourceDeletionObserved;
    private bool liquidTransferMinigameOpenAfterSourceDeletion;
    private bool liquidTransferSimulationCapturedAfterDeletion;
    private string liquidTransferReceiverDeletionItemId;
    private float liquidTransferReceiverDeletionStartingAmount;
    private float liquidTransferSourceSimulationAfterReceiverDeletion;
    private float liquidTransferReceiverSimulationAfterReceiverDeletion;
    private int liquidTransferDropCountAfterReceiverDeletion;
    private bool liquidTransferReceiverDeletionRequested;
    private bool liquidTransferReceiverDeletionObserved;
    private bool liquidTransferMinigameOpenAfterReceiverDeletion;
    private bool liquidTransferSimulationCapturedAfterReceiverDeletion;
    private WaterContainerItem bottleCapsTransferSourceOne;
    private WaterContainerItem bottleCapsTransferSourceTwo;
    private WaterContainerItem bottleCapsTransferReceiver;
    private WaterContainerItem bottleCapsExpectedStateContainer;
    private bool bottleCapsExpectedSealed;
    private int bottleCapsExpectedCapCount;
    private bool bottleCapsTransferLoadoutPrepared;
    private bool cerealCraftIntermediateLoadout;
    private bool cerealCraftLoadoutPrepared;
    private bool waitingForCondition;
    private int waitingConditionType;
    private StreamWriter playbackRunLog;
    private int conditionDeadlineFrame;
    private float playbackMouseX = 0.5f;
    private float playbackMouseY = 0.5f;
    private bool testWindowConfigured;
    private bool automaticScenarioStarted;
    private bool unfocusPausePatchInstalled;
    private bool multiplayerBackgroundPatchInstalled;
    private bool worldGenerationPatchInstalled;
    private bool multiplayerDestroyPatchInstalled;
    private bool multiplayerDisabledButtonPatchInstalled;
    private RectTransform middleGlowfruitSource;
    private GlowfruitCraftVerification glowfruitCraftVerification;
    private bool multiGlowfruitCraftLoadoutPrepared;
    private bool groundGlowfruitDeletionLoadoutPrepared;
    private bool glowfruitPositionTraceActive;
    private int glowfruitRightClickReleaseFrame = -1;
    private bool glowfruitInputClickPending;
    private bool glowfruitInputClickSent;
    private int glowfruitInputClickDeadlineFrame;
    private int nextGlowfruitHandPositionLogFrame;
    private int glowfruitInputClickCount;
    private int glowfruitNextClickFrame;
    private int glowfruitHandStableUpdateCount;
    private bool glowfruitHandPositionInitialized;
    private bool glowfruitSourceStartVerified;
    private Vector2 glowfruitLastHandPosition;
    private Vector2 glowfruitInputClickTargetHandPosition;

    internal bool IsBusy => recordingScenario != null || playbackScenario != null;

    internal void Initialize(ManualLogSource pluginLogger, ConfigEntry<string> configuredAutoRunScenario)
    {
        logger = pluginLogger;
        autoRunScenario = configuredAutoRunScenario;
        hostClientShutdownSignalPath =
            Environment.GetEnvironmentVariable("RLT_HOST_CLIENT_SHUTDOWN_SIGNAL");
        unattendedTestMode = !string.IsNullOrWhiteSpace(autoRunScenario.Value);
        Application.runInBackground = true;
        Screen.fullScreen = false;
        Screen.SetResolution(WindowWidth, WindowHeight, false);
        logger.LogInfo($"Recorder controller initialized; auto-run scenario='{autoRunScenario.Value}'.");
        TryInstallUnattendedPatches();
        CreateInterface();
        EnsureEventSystem();
        RefreshScenarioFiles();
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryConfigureTestWindowAndStartScenario();
    }

    private static bool GetStaticBoolean(Type type, string propertyName)
    {
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Public
            | System.Reflection.BindingFlags.NonPublic
            | System.Reflection.BindingFlags.Static;
        var property = type.GetProperty(
            propertyName,
            flags);
        if (property?.PropertyType == typeof(bool))
        {
            return property.GetValue(null, null) is bool propertyValue && propertyValue;
        }

        var field = type.GetField(propertyName, flags);
        return field?.FieldType == typeof(bool)
            && field.GetValue(null) is bool fieldValue
            && fieldValue;
    }

    internal void Shutdown()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        ReleaseInjectedInputs();
        unattendedTestMode = false;
    }

    internal string GetDiagnosticState()
    {
        var world = WorldGeneration.world;
        var player = PlayerCamera.main;
        var tutorial = TutorialHandler.main;
        return $"focused={Application.isFocused}, runInBackground={Application.runInBackground}, "
            + $"playback={(playbackScenario != null ? playbackScenario.name : "none")}, "
            + $"event={playbackEventIndex}/{playbackScenario?.events.Count ?? 0}, "
            + $"waiting={waitingForCondition}, frameCount={Time.frameCount}, "
            + $"worldReady={(world && world.worldExists && !world.generatingWorld)}, "
            + $"tutorial='{(tutorial && tutorial.activeCourse ? tutorial.activeCourse.GetType().Name : "none")}', "
            + $"inventoryOpen={(player && player.radialOpen)}, paused={PauseHandler.paused}, "
            + $"craftingOpen={(player && player.craftingPanel && player.craftingPanel.activeSelf)}, "
            + $"minigame='{(MinigameBase.main && MinigameBase.main.currentMinigame ? MinigameBase.main.currentMinigame.GetType().Name : "none")}', "
            + $"timeScale={Time.timeScale:0.##}, "
            + $"unfocusPausePatch={(unfocusPausePatchInstalled ? "installed" : "not-installed")}, "
            + $"multiplayerBackgroundPatch={(multiplayerBackgroundPatchInstalled ? "installed" : "not-installed")}, "
            + $"worldGenerationPatch={(worldGenerationPatchInstalled ? "installed" : "not-installed")}, "
            + $"multiplayerDestroyPatch={(multiplayerDestroyPatchInstalled ? "installed" : "not-installed")}, "
            + $"multiplayerDisabledButtonPatch={(multiplayerDisabledButtonPatchInstalled ? "installed" : "not-installed")}";
    }

    internal void LogUpdateCount(int frameCount)
    {
        if (playbackRunLog != null)
        {
            WritePlaybackRunLog($"UPDATE_COUNT={frameCount}");
        }
    }

    internal void OnApplicationFocus(bool hasFocus)
    {
        Application.runInBackground = true;
        MaintainUnattendedTestMode();
        TryConfigureTestWindowAndStartScenario();
        if (hasFocus || string.IsNullOrWhiteSpace(autoRunScenario.Value))
        {
            return;
        }

        if (PauseHandler.main)
        {
            PauseHandler.main.isPaused = false;
        }

        Time.timeScale = 1f;
        logger.LogInfo(
            $"Maintained unattended test mode on focus loss; "
            + $"runInBackground={Application.runInBackground}, timeScale={Time.timeScale}, "
            + $"gamePaused={PauseHandler.paused}, {DescribeGameState()}");
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureEventSystem();
    }

    internal void Tick()
    {
        if (!string.IsNullOrWhiteSpace(hostClientShutdownSignalPath)
            && File.Exists(hostClientShutdownSignalPath))
        {
            logger.LogInfo("Host/client runner confirmed both results; exiting the game.");
            Application.Quit();
            return;
        }

        Application.runInBackground = true;
        TryConfigureTestWindowAndStartScenario();
        MaintainUnattendedTestMode();

        if (playbackScenario != null)
        {
            if (glowfruitRightClickReleaseFrame >= 0
                && Time.frameCount >= glowfruitRightClickReleaseFrame)
            {
                if (!ReleaseGlowfruitRightClick(out var releaseError))
                {
                    StopPlayback($"Replay failed: {releaseError}", true);
                    return;
                }
            }

            TraceGlowfruitPositions();
            if (!unattendedTestMode
                && Input.GetKeyDown(KeyCode.F10)
                && IsControlPressed())
            {
                StopPlayback("Replay cancelled.", false);
                return;
            }

            if (glowfruitInputClickPending && !AdvancePendingGlowfruitInputClick())
            {
                return;
            }

            AdvancePlayback();
            return;
        }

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

        if (recordingScenario != null)
        {
            RecordInputFrame();
        }
    }

    internal void MaintainUnattendedTestMode()
    {
        if (!unattendedTestMode)
        {
            return;
        }

        Application.runInBackground = true;
        TryInstallUnattendedPatches();
        if ((!PauseHandler.main || !PauseHandler.paused) && Time.timeScale > 0f)
        {
            return;
        }

        if (PauseHandler.main)
        {
            PauseHandler.main.isPaused = false;
        }

        Time.timeScale = 1f;
        logger.LogWarning("Restored game updates during unattended scenario playback.");
    }

    private void TryInstallUnattendedPatches()
    {
        if (!unattendedTestMode)
        {
            return;
        }

        TryPatch(
            UnfocusPauseControllerType,
            UnfocusPauseMethod,
            ref unfocusPausePatchInstalled,
            prefix: new HarmonyMethod(typeof(InputRecorderController), nameof(AllowUnfocusPause)),
            postfix: null,
            "QoL pause-on-unfocus");
        TryPatch(
            MultiplayerUiType,
            MultiplayerBackgroundMethod,
            ref multiplayerBackgroundPatchInstalled,
            prefix: null,
            postfix: new HarmonyMethod(typeof(InputRecorderController), nameof(KeepBackgroundEnabled)),
            "multiplayer background reset");
        TryPatch(
            MultiplayerWorldType,
            MultiplayerWorldGenerationMethod,
            ref worldGenerationPatchInstalled,
            prefix: null,
            postfix: new HarmonyMethod(typeof(InputRecorderController), nameof(KeepWorldGenerationInBackground)),
            "multiplayer world-generation background reset");
        TryPatch(
            MultiplayerLifecycleType,
            MultiplayerDestroyMethod,
            ref multiplayerDestroyPatchInstalled,
            prefix: null,
            postfix: new HarmonyMethod(typeof(InputRecorderController), nameof(KeepBackgroundEnabled)),
            "multiplayer shutdown background reset");
        TryPatch(
            MultiplayerDisabledButtonType,
            MultiplayerDisabledButtonAwakeMethod,
            ref multiplayerDisabledButtonPatchInstalled,
            prefix: null,
            postfix: new HarmonyMethod(typeof(InputRecorderController), nameof(KeepBackgroundEnabled)),
            "multiplayer disabled-button background reset");
    }

    private void TryPatch(
        string typeName,
        string methodName,
        ref bool installed,
        HarmonyMethod prefix,
        HarmonyMethod postfix,
        string description)
    {
        if (installed)
        {
            return;
        }

        var targetType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType(typeName, false))
            .FirstOrDefault(type => type != null);
        if (targetType == null)
        {
            return;
        }

        var targetMethod = AccessTools.Method(targetType, methodName, Type.EmptyTypes);
        if (targetMethod == null)
        {
            logger.LogError(
                $"Found {typeName}, but could not find {methodName}; "
                + $"{description} may affect the unattended test.");
            installed = true;
            return;
        }

        try
        {
            unattendedTestHarmony ??= new Harmony("com.liquidtransfer.ingametestrecorder.unfocused");
            unattendedTestHarmony.Patch(targetMethod, prefix: prefix, postfix: postfix);
            installed = true;
            logger.LogInfo($"Guarded {description} while the unattended test is active.");
        }
        catch (Exception exception)
        {
            installed = true;
            logger.LogError($"Could not guard {description}: {exception}");
        }
    }

    private static bool AllowUnfocusPause()
    {
        return !unattendedTestMode;
    }

    private static void KeepBackgroundEnabled()
    {
        if (unattendedTestMode)
        {
            Application.runInBackground = true;
        }
    }

    private static void KeepWorldGenerationInBackground(ref IEnumerator __result)
    {
        if (unattendedTestMode && __result != null)
        {
            __result = KeepBackgroundEnabledWhileRunning(__result);
        }
    }

    private static IEnumerator KeepBackgroundEnabledWhileRunning(IEnumerator coroutine)
    {
        while (true)
        {
            var hasNext = coroutine.MoveNext();
            Application.runInBackground = true;
            if (!hasNext)
            {
                yield break;
            }

            yield return coroutine.Current;
        }
    }

    private void TryConfigureTestWindowAndStartScenario()
    {
        if (testWindowConfigured)
        {
            return;
        }

        playbackWindow = NativeInput.GetCurrentProcessWindow();
        if (playbackWindow == IntPtr.Zero)
        {
            return;
        }

        if (!NativeInput.ConfigureTestWindow(playbackWindow, WindowWidth, WindowHeight, out var error))
        {
            testWindowConfigured = true;
            SetStatus(error, true);
            return;
        }

        testWindowConfigured = true;
        logger.LogInfo($"Configured windowed test run at {WindowWidth}x{WindowHeight}.");

        if (automaticScenarioStarted)
        {
            return;
        }

        automaticScenarioStarted = true;
        if (string.IsNullOrWhiteSpace(autoRunScenario.Value))
        {
            logger.LogInfo("Automatic scenario playback is disabled.");
            return;
        }

        scenarioNameField.text = autoRunScenario.Value.Trim();
        logger.LogInfo($"Starting configured scenario '{scenarioNameField.text}'.");
        StartPlaybackFromSelection();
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

        playbackWindow = NativeInput.GetCurrentProcessWindow();
        if (!NativeInput.IsCurrentProcessWindow(playbackWindow))
        {
            SetStatus("Could not locate the game window for input replay.", true);
            return;
        }

        playbackScenario = scenario;
        playbackEventIndex = 0;
        playbackStartMilliseconds = Stopwatch.GetTimestamp();
        waitingForCondition = false;
        playbackMouseX = 0.5f;
        playbackMouseY = 0.5f;
        injectedKeysDown.Clear();
        injectedMouseButtonsDown.Clear();
        panel.SetActive(false);
        SetStatus($"Replaying '{scenario.name}'. Ctrl+F10 cancels.", false);
        logger.LogInfo($"Replaying scenario '{scenario.name}' ({scenario.events.Count} events).");
        if (!TryOpenPlaybackRunLog(scenario.name, out var logError))
        {
            StopPlayback($"Replay failed: {logError}", true);
            return;
        }

        WritePlaybackRunLog($"PID={Process.GetCurrentProcess().Id}");
        WritePlaybackRunLog($"SCENARIO={scenario.name}");
        WritePlaybackRunLog("STATUS=RUNNING");
        WritePlaybackRunLog($"UPDATE_COUNT={Time.frameCount}");
    }

    private void AdvancePlayback()
    {
        if (!NativeInput.IsWindow(playbackWindow))
        {
            StopPlayback("Replay stopped because the game window is no longer available.", true);
            return;
        }

        if (liquidDropTransferRoutine != null)
        {
            try
            {
                if (liquidDropTransferRoutine.MoveNext())
                {
                    return;
                }
            }
            catch (Exception exception)
            {
                StopPlayback(
                    $"Replay failed: liquid drops could not pass through the container openings: "
                        + $"{exception.Message}",
                    true);
                return;
            }

            (liquidDropTransferRoutine as IDisposable)?.Dispose();
            liquidDropTransferRoutine = null;
            playbackEventIndex++;
            logger.LogInfo("Scenario teleported existing liquid drops through both opening segments.");
            WritePlaybackRunLog("Teleported existing liquid drops through both opening segments.");
            return;
        }

        if (waitingForCondition)
        {
            var now = Stopwatch.GetTimestamp();
            if (IsPlaybackConditionMet(waitingConditionType))
            {
                logger.LogInfo(GetConditionSuccessMessage(waitingConditionType));
                WritePlaybackRunLog(GetConditionSuccessMessage(waitingConditionType));
                waitingForCondition = false;
                playbackEventIndex++;
                playbackStartMilliseconds = now;
            }
            else if (Time.frameCount >= conditionDeadlineFrame)
            {
                StopPlayback(GetConditionTimeoutMessage(waitingConditionType), true);
                return;
            }
            else
            {
                return;
            }
        }

        while (playbackEventIndex < playbackScenario.events.Count)
        {
            var now = Stopwatch.GetTimestamp();
            var elapsedMilliseconds = (now - playbackStartMilliseconds)
                * 1000L / Stopwatch.Frequency;
            var inputEvent = playbackScenario.events[playbackEventIndex];
            if (inputEvent.timeMilliseconds > elapsedMilliseconds)
            {
                break;
            }

            if (IsWaitCondition(inputEvent.type))
            {
                if (IsPlaybackConditionMet(inputEvent.type))
                {
                    logger.LogInfo(GetConditionSuccessMessage(inputEvent.type));
                    WritePlaybackRunLog(GetConditionSuccessMessage(inputEvent.type));
                    playbackEventIndex++;
                    playbackStartMilliseconds = now;
                    continue;
                }

                waitingForCondition = true;
                waitingConditionType = inputEvent.type;
                var cerealMultiplayerWait = IsHostClientCerealCraftScenario()
                    && (inputEvent.type == WaitForNonSteamMultiplayerPair
                        || inputEvent.type == WaitForNonSteamClientLateJoin
                        || inputEvent.type == WaitForCerealCraftLoadout);
                var timeoutUpdates = GetConditionTimeoutUpdates(inputEvent.type, cerealMultiplayerWait);
                conditionDeadlineFrame = Time.frameCount + timeoutUpdates;
                logger.LogInfo(
                    $"Scenario waiting for {GetConditionName(inputEvent.type)}.");
                WritePlaybackRunLog($"WAITING_FOR={GetConditionName(inputEvent.type)}");
                return;
            }

            if (inputEvent.type == OpenInventory)
            {
                var player = PlayerCamera.main;
                var world = WorldGeneration.world;
                if (!player || !world || world.generatingWorld || !world.worldExists)
                {
                    StopPlayback("Replay failed: cannot open inventory before the tutorial world is ready.", true);
                    return;
                }

                player.radialOpen = true;
                playbackEventIndex++;
                logger.LogInfo(
                    $"Scenario opened the player inventory; worldReady={world.worldExists && !world.generatingWorld}, "
                    + $"radialOpen={player.radialOpen}.");
                continue;
            }

            if (inputEvent.type == OpenCrafting)
            {
                if (IsCerealCraftClientObserver())
                {
                    playbackEventIndex++;
                    logger.LogInfo("Scenario client skipped the host-only cereal crafting UI.");
                    WritePlaybackRunLog("Client skipped host-only cereal crafting UI.");
                    continue;
                }

                var player = PlayerCamera.main;
                var world = WorldGeneration.world;
                if (!player || !world || world.generatingWorld || !world.worldExists)
                {
                    StopPlayback("Replay failed: cannot open crafting before the tutorial world is ready.", true);
                    return;
                }

                if (!player.craftingPanel.activeSelf)
                {
                    player.OpenCraftScreen();
                }

                if (!player.craftingPanel.activeSelf)
                {
                    StopPlayback("Replay failed: the game's crafting UI did not open.", true);
                    return;
                }

                playbackEventIndex++;
                logger.LogInfo("Scenario opened the game's crafting UI.");
                WritePlaybackRunLog("Opened crafting UI.");
                continue;
            }

            if (inputEvent.type == SelectGlowfruitBiochem)
            {
                var player = PlayerCamera.main;
                if (!player || !player.craftingPanel.activeSelf || Recipes.recipes == null)
                {
                    StopPlayback("Replay failed: cannot select the Glowfruit Biochem recipe while crafting is closed.", true);
                    return;
                }

                var matchingRecipes = Recipes.recipes
                    .Where(IsGlowfruitBiochemRecipe)
                    .ToList();
                if (matchingRecipes.Count != 1)
                {
                    StopPlayback(
                        $"Replay failed: expected one Glowfruit Biochem recipe, found {matchingRecipes.Count}.",
                        true);
                    return;
                }

                var recipe = matchingRecipes[0];
                var ingredients = recipe.GetItemsForRecipe();
                if (ingredients == null || ingredients.Count != 1 || !ingredients[0])
                {
                    StopPlayback("Replay failed: no usable Glowplant fruit is available for crafting.", true);
                    return;
                }

                player.SelectRecipe(recipe.index);
                if (player.selectedRecipe != recipe.index)
                {
                    StopPlayback("Replay failed: the Glowfruit Biochem recipe could not be selected.", true);
                    return;
                }

                playbackEventIndex++;
                logger.LogInfo(
                    $"Scenario selected '{recipe.fullName}' using ingredient '{ingredients[0].id}'.");
                WritePlaybackRunLog(
                    $"Selected recipe '{recipe.fullName}' using ingredient '{ingredients[0].id}'.");
                continue;
            }

            if (inputEvent.type == ClickCraftButton)
            {
                var player = PlayerCamera.main;
                if (!player
                    || !player.craftingPanel.activeSelf
                    || player.selectedRecipe < 0
                    || player.selectedRecipe >= (Recipes.recipes?.Count ?? 0)
                    || !IsGlowfruitBiochemRecipe(Recipes.recipes[player.selectedRecipe]))
                {
                    StopPlayback("Replay failed: the Glowfruit Biochem recipe is not selected in the crafting UI.", true);
                    return;
                }

                player.TryCraft();
                playbackEventIndex++;
                logger.LogInfo("Scenario invoked the game's craft-button action for the Glowfruit Biochem recipe.");
                WritePlaybackRunLog("Invoked the Glowfruit Biochem craft action.");
                continue;
            }

            if (inputEvent.type == SelectCerealRecipe)
            {
                if (!TrySelectCerealRecipe(out var selectionError))
                {
                    StopPlayback($"Replay failed: {selectionError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == ClickCerealCraftButton)
            {
                if (!TryClickCerealCraftButton(out var craftError))
                {
                    StopPlayback($"Replay failed: {craftError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == PrepareGlowfruitCraftLoadout)
            {
                if (!TryPrepareGlowfruitCraftLoadout(out var preparationError))
                {
                    StopPlayback($"Replay failed: {preparationError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == PrepareCerealDirectLoadout
                || inputEvent.type == PrepareCerealIntermediateLoadout)
            {
                var intermediate = inputEvent.type == PrepareCerealIntermediateLoadout;
                if (!TryPrepareCerealCraftLoadout(intermediate, out var preparationError))
                {
                    StopPlayback($"Replay failed: {preparationError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == PrepareMultiGlowfruitCraftLoadout)
            {
                if (!TryPrepareMultiGlowfruitCraftLoadout(out var preparationError))
                {
                    StopPlayback($"Replay failed: {preparationError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == PrepareGroundGlowfruitDeletionLoadout)
            {
                if (!TryPrepareGroundGlowfruitDeletionLoadout(out var preparationError))
                {
                    StopPlayback($"Replay failed: {preparationError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == AssertBottleCapsMultiplayerReady)
            {
                if (!TryAssertBottleCapsMultiplayerReady(out var compatibilityError))
                {
                    StopPlayback($"Replay failed: {compatibilityError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == PrepareBottleCapsTransferLoadout)
            {
                if (!TryPrepareBottleCapsTransferLoadout(out var preparationError))
                {
                    StopPlayback($"Replay failed: {preparationError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == UnsealBottleCapsReceiver)
            {
                if (!TryUnsealBottleCapsContainer(bottleCapsTransferReceiver, "receiver", out var unsealError))
                {
                    StopPlayback($"Replay failed: {unsealError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == UnsealBottleCapsSourceOne)
            {
                if (!TryUnsealBottleCapsContainer(bottleCapsTransferSourceOne, "first source", out var unsealError))
                {
                    StopPlayback($"Replay failed: {unsealError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == UnsealBottleCapsSourceTwo)
            {
                if (!TryUnsealBottleCapsContainer(bottleCapsTransferSourceTwo, "second source", out var unsealError))
                {
                    StopPlayback($"Replay failed: {unsealError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == AssertBottleCapsSourceBlocksTransfer)
            {
                if (!TryAssertBottleCapsTransferBlocked(
                        bottleCapsTransferSourceOne,
                        bottleCapsTransferReceiver,
                        "sealed source",
                        out var blockError))
                {
                    StopPlayback($"Replay failed: {blockError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == StartBottleCapsTransferOne)
            {
                if (!TryStartBottleCapsTransfer(
                        bottleCapsTransferSourceOne,
                        bottleCapsTransferReceiver,
                        "first",
                        out var startError))
                {
                    StopPlayback($"Replay failed: {startError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == ApplyBottleCapToReceiver)
            {
                if (!TryApplyBottleCapToReceiver(out var capError))
                {
                    StopPlayback($"Replay failed: {capError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == AssertBottleCapsReceiverBlocksTransfer)
            {
                if (!TryAssertBottleCapsTransferBlocked(
                        bottleCapsTransferSourceTwo,
                        bottleCapsTransferReceiver,
                        "sealed receiver",
                        out var blockError))
                {
                    StopPlayback($"Replay failed: {blockError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == StartBottleCapsTransferTwo)
            {
                if (!TryStartBottleCapsTransfer(
                        bottleCapsTransferSourceTwo,
                        bottleCapsTransferReceiver,
                        "second",
                        out var startError))
                {
                    StopPlayback($"Replay failed: {startError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == VerifyBottleCapsTransfer)
            {
                if (!TryVerifyBottleCapsTransfer(out var verificationError))
                {
                    StopPlayback($"Replay failed: {verificationError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == ArmGlowfruitCraftVerification)
            {
                if (!TryArmGlowfruitCraftVerification(out var verificationError))
                {
                    StopPlayback($"Replay failed: {verificationError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == DeleteGroundGlowfruit)
            {
                if (!TryDeleteGroundGlowfruit(out var deletionError))
                {
                    StopPlayback($"Replay failed: {deletionError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == MoveToMiddleGlowfruit)
            {
                if (!MovePointerToMiddleGlowfruit(out var moveError))
                {
                    StopPlayback($"Replay failed: {moveError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == TrackGlowfruitPositions)
            {
                if (!StartGlowfruitPositionTrace(out var traceError))
                {
                    StopPlayback($"Replay failed: {traceError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == ClickMiddleGlowfruitWithInput)
            {
                if (!TryClickMiddleGlowfruitWithInput(out var clickError))
                {
                    StopPlayback($"Replay failed: {clickError}", true);
                    return;
                }

                playbackEventIndex++;
                return;
            }

            if (inputEvent.type == ClickMiddleGlowfruit)
            {
                if (!ClickMiddleGlowfruitSource(out var clickError))
                {
                    StopPlayback($"Replay failed: {clickError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == ClickAllGlowfruitSources)
            {
                if (!ClickAllGlowfruitSourcesForTest(out var clickError))
                {
                    StopPlayback($"Replay failed: {clickError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == StartGameLiquidDrainTransfer)
            {
                if (!TryStartGameLiquidDrainTransfer(out var drainError))
                {
                    StopPlayback($"Replay failed: {drainError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == FillBiochemContainerNearlyFull)
            {
                if (!TryFillBiochemContainerNearlyFull(out _, out var fillError))
                {
                    StopPlayback($"Replay failed: {fillError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == StartNearFullContainerTransfer)
            {
                if (!TryStartNearFullContainerTransfer(out var transferError))
                {
                    StopPlayback($"Replay failed: {transferError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == CloseLiquidTransferMinigameWithoutFinishing)
            {
                if (!TryCloseLiquidTransferMinigameWithoutFinishing(out var closeError))
                {
                    StopPlayback($"Replay failed: {closeError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == PrepareLocalGlowfruitCraftLoadout)
            {
                if (!TryPrepareLocalGlowfruitCraftLoadout(out var preparationError))
                {
                    StopPlayback($"Replay failed: {preparationError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == StartNearFullLiquidDrainingMinigame)
            {
                if (!TryStartNearFullLiquidDrainingMinigame(out var drainError))
                {
                    StopPlayback($"Replay failed: {drainError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == StartMinibarrelSourceTransfer
                || inputEvent.type == StartFunnelTransfer
                || inputEvent.type == StartSodaCanTransfer)
            {
                if (!TryStartSpecialContainerTransfer(inputEvent.type, out var transferError))
                {
                    StopPlayback($"Replay failed: {transferError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == TeleportLiquidDropsThroughOpeningsAction)
            {
                if (!TryCreateLiquidDropTransferRoutine(out var transferError))
                {
                    StopPlayback($"Replay failed: {transferError}", true);
                    return;
                }

                return;
            }

            if (inputEvent.type == TeleportCerealDropsThroughOpenings)
            {
                if (IsCerealCraftClientObserver())
                {
                    playbackEventIndex++;
                    logger.LogInfo("Scenario client skipped the host-only cereal minigame simulation.");
                    WritePlaybackRunLog("Client skipped host-only cereal minigame simulation.");
                    continue;
                }

                if (!TryCreateCerealDropTransferRoutine(out var cerealTransferError))
                {
                    StopPlayback($"Replay failed: {cerealTransferError}", true);
                    return;
                }

                return;
            }

            if (inputEvent.type == VerifyGameLiquidDrainTransfer)
            {
                if (!TryVerifyGameLiquidDrainTransfer(out var verificationError))
                {
                    StopPlayback($"Replay failed: {verificationError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == VerifyCerealCraft)
            {
                if (!TryVerifyCerealCraft(out var verificationError))
                {
                    StopPlayback($"Replay failed: {verificationError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == VerifyCraftingDisabled)
            {
                if (!TryRunCraftingDisabledTest(out var testError))
                {
                    StopPlayback($"Replay failed: {testError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == DeleteLiquidTransferSourceItem)
            {
                if (!TryDeleteLiquidTransferSourceItem(out var deletionError))
                {
                    StopPlayback($"Replay failed: {deletionError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == ObserveLiquidTransferSourceDeletion)
            {
                if (!TryObserveLiquidTransferSourceDeletion(out var observationError))
                {
                    StopPlayback($"Replay failed: {observationError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == FinishLiquidTransferAfterSourceDeletion)
            {
                if (!TryFinishLiquidTransferAfterSourceDeletion(out var finishError))
                {
                    StopPlayback($"Replay failed: {finishError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == ReportLiquidTransferSourceDeletionOutcome)
            {
                if (!TryReportLiquidTransferSourceDeletionOutcome(out var reportError))
                {
                    StopPlayback($"Replay failed: {reportError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == DeleteLiquidTransferReceiverItem)
            {
                if (!TryDeleteLiquidTransferReceiverItem(out var deletionError))
                {
                    StopPlayback($"Replay failed: {deletionError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == ObserveLiquidTransferReceiverDeletion)
            {
                if (!TryObserveLiquidTransferReceiverDeletion(out var observationError))
                {
                    StopPlayback($"Replay failed: {observationError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == FinishLiquidTransferAfterReceiverDeletion)
            {
                if (!TryFinishLiquidTransferAfterReceiverDeletion(out var finishError))
                {
                    StopPlayback($"Replay failed: {finishError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == ReportLiquidTransferReceiverDeletionOutcome)
            {
                if (!TryReportLiquidTransferReceiverDeletionOutcome(out var reportError))
                {
                    StopPlayback($"Replay failed: {reportError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == FinishLiquidTransferMinigame)
            {
                if (IsCerealCraftClientObserver())
                {
                    playbackEventIndex++;
                    logger.LogInfo("Scenario client skipped finishing the host-only cereal minigame.");
                    WritePlaybackRunLog("Client skipped finishing the host-only cereal minigame.");
                    continue;
                }

                if (!FinishActiveLiquidTransferMinigame(out var finishError))
                {
                    StopPlayback($"Replay failed: {finishError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == MinimizeWindow)
            {
                if (!NativeInput.MinimizeWindow(playbackWindow))
                {
                    StopPlayback("Replay failed: could not minimize the game window.", true);
                    return;
                }

                playbackEventIndex++;
                logger.LogInfo("Scenario minimized the game window for unfocused playback.");
                continue;
            }

            if (inputEvent.type == CaptureScreen)
            {
                if (!TryCaptureScreen(out var captureError))
                {
                    StopPlayback($"Replay failed: {captureError}", true);
                    return;
                }

                playbackEventIndex++;
                continue;
            }

            if (inputEvent.type == ExitGame)
            {
                var scenarioName = playbackScenario.name;
                StopPlayback($"Scenario '{scenarioName}' passed; exiting the game.", false);
                Application.Quit();
                return;
            }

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

    private static string DescribeGameState()
    {
        var world = WorldGeneration.world;
        var player = PlayerCamera.main;
        var tutorial = TutorialHandler.main;
        return $"scene='{SceneManager.GetActiveScene().name}', "
            + $"worldReady={(world && world.worldExists && !world.generatingWorld)}, "
            + $"tutorial='{(tutorial && tutorial.activeCourse ? tutorial.activeCourse.GetType().Name : "none")}', "
            + $"inventoryOpen={(player && player.radialOpen)}, "
            + $"craftingOpen={(player && player.craftingPanel && player.craftingPanel.activeSelf)}, "
            + $"minigame='{(MinigameBase.main && MinigameBase.main.currentMinigame ? MinigameBase.main.currentMinigame.GetType().Name : "none")}', "
            + $"playerReady={player && player.body}.";
    }

    private bool MovePointerToMiddleGlowfruit(out string error)
    {
        if (!IsLiquidTransferMinigameOpen()
            || !MinigameBase.main.spawnedMiniGame
            || Screen.width <= 0
            || Screen.height <= 0)
        {
            error = "the Glowfruit crafting minigame or its source containers are unavailable.";
            return false;
        }

        var source = MinigameBase.main.spawnedMiniGame
            .GetComponentsInChildren<RectTransform>(true)
            .Where(transform =>
                transform.gameObject.activeInHierarchy
                && IsGlowfruitSourceTransformName(transform.name))
            .OrderBy(transform => Mathf.Abs(transform.anchoredPosition.x))
            .ThenByDescending(transform => transform.anchoredPosition.y)
            .FirstOrDefault();
        if (!source)
        {
            error = "no active Glowfruit source container was found.";
            return false;
        }

        var sourceCanvas = source.GetComponentInParent<Canvas>();
        if (!sourceCanvas)
        {
            error = "the center Glowfruit source has no parent canvas.";
            return false;
        }

        var eventCamera = sourceCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : sourceCanvas.worldCamera;
        if (sourceCanvas.renderMode != RenderMode.ScreenSpaceOverlay && !eventCamera)
        {
            error = "the center Glowfruit source canvas has no event camera.";
            return false;
        }

        var screenPosition = RectTransformUtility.WorldToScreenPoint(eventCamera, source.position);
        var normalizedX = screenPosition.x / Screen.width;
        var normalizedY = screenPosition.y / Screen.height;
        if (float.IsNaN(normalizedX)
            || float.IsInfinity(normalizedX)
            || float.IsNaN(normalizedY)
            || float.IsInfinity(normalizedY)
            || normalizedX < 0f
            || normalizedX > 1f
            || normalizedY < 0f
            || normalizedY > 1f)
        {
            error = $"the center Glowfruit source is outside the game window ({screenPosition}).";
            return false;
        }

        if (PlayerCamera.uiScale <= 0f || !MinigameBase.main.minigameScreen)
        {
            error = "the game UI scale or minigame screen is unavailable.";
            return false;
        }

        var minigame = MinigameBase.main.currentMinigame;
        if (!minigame)
        {
            error = "the active minigame is unavailable.";
            return false;
        }

        var effectiveScaleProperty = minigame.GetType().GetProperty(
            "EffectiveScale",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (effectiveScaleProperty == null
            || effectiveScaleProperty.GetValue(minigame, null) is not float effectiveScale
            || float.IsNaN(effectiveScale)
            || float.IsInfinity(effectiveScale)
            || effectiveScale <= 0f)
        {
            error = "the active minigame layout scale is unavailable.";
            return false;
        }

        var handPosition = (
            (Vector2)screenPosition - (Vector2)MinigameBase.main.minigameScreen.position)
            / PlayerCamera.uiScale;
        glowfruitInputClickTargetHandPosition = handPosition;
        playbackMouseX = normalizedX;
        playbackMouseY = normalizedY;
        middleGlowfruitSource = source;
        if (!NativeInput.PostMouseMove(
            playbackWindow,
            normalizedX,
            normalizedY,
            GetInjectedMouseButtonMask(),
            out error,
            out var clientSize,
            out var cursorScreenPosition))
        {
            return false;
        }

        var targetLayoutPosition = handPosition / effectiveScale;
        var sourceMappingError = Vector2.Distance(
            targetLayoutPosition,
            source.anchoredPosition);
        logger.LogInfo(
            $"Scenario moved the mouse toward the center Glowfruit source '{source.name}' "
            + $"at ({normalizedX:0.###}, {normalizedY:0.###}); "
            + $"expectedHand=({handPosition.x:0.###},{handPosition.y:0.###}), "
            + $"layoutTarget=({targetLayoutPosition.x:0.###},{targetLayoutPosition.y:0.###}), "
            + $"source=({source.anchoredPosition.x:0.###},{source.anchoredPosition.y:0.###}), "
            + $"mappingError={sourceMappingError:0.###}, scale={effectiveScale:0.###}, "
            + $"gameScreen={Screen.width}x{Screen.height}, "
            + $"windowClient={clientSize.x:0}x{clientSize.y:0}, "
            + $"cursorScreen=({cursorScreenPosition.x:0},{cursorScreenPosition.y:0}).");
        error = null;
        return true;
    }

    private bool ClickMiddleGlowfruitSource(out string error)
    {
        if (!MovePointerToMiddleGlowfruit(out error))
        {
            return false;
        }

        if (!middleGlowfruitSource
            || !TryStartGlowfruitSourceForTest(middleGlowfruitSource, out error))
        {
            return false;
        }

        logger.LogInfo($"Scenario started the center Glowfruit source '{middleGlowfruitSource.name}'.");
        WritePlaybackRunLog($"Started Glowfruit source '{middleGlowfruitSource.name}'.");
        if (glowfruitCraftVerification != null)
        {
            glowfruitCraftVerification.StartedSources++;
        }

        return true;
    }

    private bool TryStartGlowfruitSourceForTest(RectTransform source, out string error)
    {
        var minigame = MinigameBase.main ? MinigameBase.main.currentMinigame : null;
        if (!minigame || !source)
        {
            error = "the minigame or Glowfruit source ended before activation.";
            return false;
        }

        var startSource = minigame.GetType().GetMethod(
            "TryStartGlowfruitBiochemSequenceForTest",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (startSource == null)
        {
            error = "the debug Glowfruit source activation helper is unavailable.";
            return false;
        }

        try
        {
            if (startSource.Invoke(minigame, new object[] { source }) is not bool started
                || !started)
            {
                error = $"Glowfruit source '{source.name}' did not start.";
                return false;
            }
        }
        catch (System.Reflection.TargetInvocationException exception)
        {
            error = $"Glowfruit source '{source.name}' could not start: "
                + $"{exception.InnerException?.Message ?? exception.Message}";
            return false;
        }
        catch (Exception exception)
        {
            error = $"Glowfruit source '{source.name}' could not start: {exception.Message}";
            return false;
        }

        error = null;
        return true;
    }

    private bool StartGlowfruitPositionTrace(out string error)
    {
        if (!IsLiquidTransferMinigameOpen() || !MinigameBase.main.spawnedMiniGame)
        {
            error = "the Glowfruit crafting minigame is not open.";
            return false;
        }

        var sourceCount = MinigameBase.main.spawnedMiniGame
            .GetComponentsInChildren<RectTransform>(true)
            .Count(transform =>
                transform.gameObject.activeInHierarchy
                && IsGlowfruitSourceTransformName(transform.name));
        if (sourceCount == 0)
        {
            error = "no active Glowfruit source containers were found to trace.";
            return false;
        }

        glowfruitPositionTraceActive = true;
        WritePlaybackRunLog($"GLOWFRUIT_POSITION_TRACE=started sources={sourceCount}");
        logger.LogInfo($"Scenario started Glowfruit position tracing for {sourceCount} source(s).");
        error = null;
        return true;
    }

    private void TraceGlowfruitPositions()
    {
        if (!glowfruitPositionTraceActive)
        {
            return;
        }

        var minigameRoot = MinigameBase.main
            ? MinigameBase.main.spawnedMiniGame
            : null;
        if (!IsLiquidTransferMinigameOpen() || !minigameRoot)
        {
            WritePlaybackRunLog(
                $"GLOWFRUIT_POSITION_TRACE=closed frame={Time.frameCount} "
                + $"elapsed={Time.unscaledTime:0.000}");
            glowfruitPositionTraceActive = false;
            return;
        }

        var sourceCount = 0;
        foreach (var source in minigameRoot.GetComponentsInChildren<RectTransform>(true))
        {
            if (!source.gameObject.activeInHierarchy
                || !IsGlowfruitSourceTransformName(source.name))
            {
                continue;
            }

            var anchoredPosition = source.anchoredPosition;
            var canvas = source.GetComponentInParent<Canvas>();
            var eventCamera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;
            var screenPosition = RectTransformUtility.WorldToScreenPoint(
                eventCamera,
                source.position);
            WritePlaybackRunLog(
                $"GLOWFRUIT_POSITION frame={Time.frameCount} "
                + $"elapsed={Time.unscaledTime:0.000} source={source.name} "
                + $"anchored=({anchoredPosition.x:0.000},{anchoredPosition.y:0.000}) "
                + $"screen=({screenPosition.x:0.0},{screenPosition.y:0.0})");
            sourceCount++;
        }

        if (sourceCount == 0)
        {
            WritePlaybackRunLog(
                $"GLOWFRUIT_POSITION frame={Time.frameCount} "
                + $"elapsed={Time.unscaledTime:0.000} source=none");
        }
    }

    private bool TryClickMiddleGlowfruitWithInput(out string error)
    {
        if (!MovePointerToMiddleGlowfruit(out error))
        {
            return false;
        }

        if (!middleGlowfruitSource)
        {
            error = "the center Glowfruit source ended before the click.";
            return false;
        }

        glowfruitInputClickPending = true;
        glowfruitInputClickSent = false;
        glowfruitInputClickCount = 0;
        glowfruitNextClickFrame = 0;
        glowfruitHandStableUpdateCount = 0;
        glowfruitHandPositionInitialized = false;
        glowfruitSourceStartVerified = false;
        glowfruitInputClickDeadlineFrame =
            Time.frameCount + GlowfruitClickHandMoveTimeoutUpdates;
        nextGlowfruitHandPositionLogFrame = Time.frameCount;
        WritePlaybackRunLog(
            $"Waiting for the game hand to reach '{middleGlowfruitSource.name}' before right-clicking.");
        error = null;
        return true;
    }

    private bool AdvancePendingGlowfruitInputClick()
    {
        if (!IsLiquidTransferMinigameOpen()
            || !MinigameBase.main
            || !middleGlowfruitSource)
        {
            StopPlayback(
                "Replay failed: the Glowfruit minigame or selected source ended before activation.",
                true);
            return false;
        }

        if (!glowfruitInputClickSent)
        {
            var minigame = MinigameBase.main.currentMinigame;
            var scaleProperty = minigame.GetType().GetProperty(
                "EffectiveScale",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (scaleProperty == null
                || scaleProperty.GetValue(minigame, null) is not float effectiveScale
                || float.IsNaN(effectiveScale)
                || float.IsInfinity(effectiveScale)
                || effectiveScale <= 0f)
            {
                StopPlayback("Replay failed: the minigame layout scale became unavailable.", true);
                return false;
            }

            var currentHandPosition = MinigameBase.main.handPos;
            var layoutError = Vector2.Distance(
                currentHandPosition / effectiveScale,
                middleGlowfruitSource.anchoredPosition);
            if (layoutError > GlowfruitClickPositionTolerance)
            {
                glowfruitHandStableUpdateCount = 0;
                glowfruitHandPositionInitialized = false;
                if (Time.frameCount >= glowfruitInputClickDeadlineFrame)
                {
                    StopPlayback(
                        $"Replay failed: the game hand did not reach '{middleGlowfruitSource.name}' "
                        + $"before the click (layoutError={layoutError:0.###}, "
                        + $"tolerance={GlowfruitClickPositionTolerance:0.###}).",
                        true);
                    return false;
                }

                if (Time.frameCount >= nextGlowfruitHandPositionLogFrame)
                {
                    WritePlaybackRunLog(
                        $"GLOWFRUIT_HAND_POSITION frame={Time.frameCount} "
                        + $"target=({glowfruitInputClickTargetHandPosition.x:0.###},"
                        + $"{glowfruitInputClickTargetHandPosition.y:0.###}) "
                        + $"actual=({currentHandPosition.x:0.###},{currentHandPosition.y:0.###}) "
                        + $"layoutError={layoutError:0.###}");
                    nextGlowfruitHandPositionLogFrame = Time.frameCount + 30;
                }

                return false;
            }

            if (!glowfruitHandPositionInitialized
                || Vector2.Distance(currentHandPosition, glowfruitLastHandPosition)
                    > GlowfruitHandStillTolerance)
            {
                glowfruitHandStableUpdateCount = 1;
            }
            else
            {
                glowfruitHandStableUpdateCount++;
            }

            glowfruitLastHandPosition = currentHandPosition;
            glowfruitHandPositionInitialized = true;
            if (glowfruitHandStableUpdateCount < GlowfruitHandStableUpdates)
            {
                if (Time.frameCount >= nextGlowfruitHandPositionLogFrame)
                {
                    WritePlaybackRunLog(
                        $"GLOWFRUIT_HAND_SETTLING frame={Time.frameCount} "
                        + $"position=({currentHandPosition.x:0.###},"
                        + $"{currentHandPosition.y:0.###}) "
                        + $"stableUpdates={glowfruitHandStableUpdateCount}/"
                        + $"{GlowfruitHandStableUpdates}");
                    nextGlowfruitHandPositionLogFrame =
                        Time.frameCount + GlowfruitClickStateLogIntervalUpdates;
                }

                return false;
            }

            WritePlaybackRunLog(
                $"GLOWFRUIT_HAND_STABLE frame={Time.frameCount} "
                + $"position=({currentHandPosition.x:0.###},"
                + $"{currentHandPosition.y:0.###}) "
                + $"stableUpdates={glowfruitHandStableUpdateCount}");
            RecordGlowfruitPosition("before-grab");
            if (!NativeInput.PostMouseButton(
                playbackWindow,
                1,
                true,
                GetInjectedMouseButtonMask() | GetMouseButtonMask(1),
                playbackMouseX,
                playbackMouseY,
                out var clickError))
            {
                StopPlayback($"Replay failed: {clickError}", true);
                return false;
            }

            injectedMouseButtonsDown.Add(1);
            glowfruitRightClickReleaseFrame = Time.frameCount + 1;
            glowfruitInputClickSent = true;
            glowfruitInputClickCount = 1;
            glowfruitInputClickDeadlineFrame =
                Time.frameCount + GlowfruitClickStartTimeoutUpdates;
            nextGlowfruitHandPositionLogFrame =
                Time.frameCount + GlowfruitClickStateLogIntervalUpdates;
            WritePlaybackRunLog(
                $"GLOWFRUIT_CLICK index=1 frame={Time.frameCount} "
                + $"source={middleGlowfruitSource.name} sent=true "
                + $"handStableUpdates={glowfruitHandStableUpdateCount}; "
                + $"Sent right-click after hand alignment "
                + $"at frame={Time.frameCount}; "
                + $"target=({glowfruitInputClickTargetHandPosition.x:0.###},"
                + $"{glowfruitInputClickTargetHandPosition.y:0.###}), "
                + $"actual=({currentHandPosition.x:0.###},{currentHandPosition.y:0.###}), "
                + $"layoutError={layoutError:0.###}.");
            return false;
        }

        if (!glowfruitSourceStartVerified)
        {
            if (!TryReadGlowfruitSourceStarted(
                middleGlowfruitSource,
                out var sourceStarted,
                out var stateError))
            {
                StopPlayback($"Replay failed: {stateError}", true);
                return false;
            }

            if (sourceStarted)
            {
                if (glowfruitCraftVerification != null)
                {
                    glowfruitCraftVerification.StartedSources++;
                }

                glowfruitSourceStartVerified = true;
                glowfruitNextClickFrame = Time.frameCount + 2;
                RecordGlowfruitPosition("after-grab");
                WritePlaybackRunLog(
                    $"Verified right-click started Glowfruit source "
                    + $"'{middleGlowfruitSource.name}' at frame={Time.frameCount}.");
            }
            else if (Time.frameCount >= glowfruitInputClickDeadlineFrame)
            {
                var actualHandPosition = MinigameBase.main.handPos;
                StopPlayback(
                    $"Replay failed: the real right-click did not start "
                    + $"'{middleGlowfruitSource.name}' "
                    + $"(hand=({actualHandPosition.x:0.###},{actualHandPosition.y:0.###}), "
                    + $"target=({glowfruitInputClickTargetHandPosition.x:0.###},"
                    + $"{glowfruitInputClickTargetHandPosition.y:0.###})).",
                    true);
                return false;
            }
            else if (Time.frameCount >= nextGlowfruitHandPositionLogFrame)
            {
                var actualHandPosition = MinigameBase.main.handPos;
                WritePlaybackRunLog(
                    $"GLOWFRUIT_CLICK_STATE frame={Time.frameCount} "
                    + $"source={middleGlowfruitSource.name} "
                    + $"hand=({actualHandPosition.x:0.###},{actualHandPosition.y:0.###}) "
                    + "started=false");
                nextGlowfruitHandPositionLogFrame =
                    Time.frameCount + GlowfruitClickStateLogIntervalUpdates;
            }

            if (!glowfruitSourceStartVerified)
            {
                return false;
            }
        }

        if (glowfruitInputClickCount < GlowfruitClickCount
            && Time.frameCount >= glowfruitNextClickFrame)
        {
            if (!NativeInput.PostMouseButton(
                playbackWindow,
                1,
                true,
                GetInjectedMouseButtonMask() | GetMouseButtonMask(1),
                playbackMouseX,
                playbackMouseY,
                out var clickError))
            {
                StopPlayback($"Replay failed: {clickError}", true);
                return false;
            }

            injectedMouseButtonsDown.Add(1);
            glowfruitRightClickReleaseFrame = Time.frameCount + 1;
            glowfruitInputClickCount++;
            glowfruitNextClickFrame = Time.frameCount + 3;
            WritePlaybackRunLog(
                $"GLOWFRUIT_CLICK index={glowfruitInputClickCount} "
                + $"frame={Time.frameCount} source={middleGlowfruitSource.name} "
                + "sent=true sequenceStarted=true");
            return false;
        }

        if (glowfruitInputClickCount == GlowfruitClickCount
            && glowfruitRightClickReleaseFrame < 0)
        {
            RecordGlowfruitPosition("after-clicks");
            WritePlaybackRunLog(
                $"GLOWFRUIT_CLICK_SUMMARY requested={GlowfruitClickCount} "
                + $"sent={glowfruitInputClickCount} sequenceStarted=true");
            glowfruitInputClickPending = false;
            glowfruitInputClickSent = false;
            playbackStartMilliseconds = Stopwatch.GetTimestamp();
            return true;
        }

        return false;
    }

    private void RecordGlowfruitPosition(string phase)
    {
        if (!middleGlowfruitSource)
        {
            return;
        }

        var source = middleGlowfruitSource;
        var anchoredPosition = source.anchoredPosition;
        var canvas = source.GetComponentInParent<Canvas>();
        var eventCamera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;
        var screenPosition = RectTransformUtility.WorldToScreenPoint(
            eventCamera,
            source.position);
        WritePlaybackRunLog(
            $"GLOWFRUIT_POSITION phase={phase} frame={Time.frameCount} "
            + $"elapsed={Time.unscaledTime:0.000} source={source.name} "
            + $"anchored=({anchoredPosition.x:0.000},{anchoredPosition.y:0.000}) "
            + $"screen=({screenPosition.x:0.0},{screenPosition.y:0.0})");
    }

    private bool TryReadGlowfruitSourceStarted(
        RectTransform source,
        out bool started,
        out string error)
    {
        started = false;
        var minigame = MinigameBase.main ? MinigameBase.main.currentMinigame : null;
        var getStarted = minigame
            ? minigame.GetType().GetMethod(
                "IsGlowfruitBiochemSequenceStartedForTest",
                BindingFlags.Instance | BindingFlags.NonPublic)
            : null;
        if (getStarted == null)
        {
            error = "the debug Glowfruit sequence-state query is unavailable.";
            return false;
        }

        try
        {
            if (getStarted.Invoke(minigame, new object[] { source }) is not bool sequenceStarted)
            {
                error = "the Glowfruit sequence-state query returned no result.";
                return false;
            }

            started = sequenceStarted;
            error = null;
            return true;
        }
        catch (System.Reflection.TargetInvocationException exception)
        {
            error = $"could not read the Glowfruit sequence state: "
                + $"{exception.InnerException?.Message ?? exception.Message}";
            return false;
        }
        catch (Exception exception)
        {
            error = $"could not read the Glowfruit sequence state: {exception.Message}";
            return false;
        }
    }

    private bool ReleaseGlowfruitRightClick(out string error)
    {
        var buttonMask = GetInjectedMouseButtonMask() & ~GetMouseButtonMask(1);
        if (!NativeInput.PostMouseButton(
            playbackWindow,
            1,
            false,
            buttonMask,
            playbackMouseX,
            playbackMouseY,
            out error))
        {
            return false;
        }

        injectedMouseButtonsDown.Remove(1);
        glowfruitRightClickReleaseFrame = -1;
        WritePlaybackRunLog($"Released Glowfruit source right-click at frame={Time.frameCount}.");
        error = null;
        return true;
    }

    private bool TryDeleteGroundGlowfruit(out string error)
    {
        var verification = glowfruitCraftVerification;
        if (!IsLiquidTransferMinigameOpen()
            || verification == null
            || !verification.ExpectDeletedFruitWithoutCraft
            || verification.InitialFruits.Count != 1)
        {
            error = "the ground-fruit deletion scenario or its minigame state is unavailable.";
            return false;
        }

        var netType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
            .FirstOrDefault(type => type != null);
        var multiplayerRunning = netType != null && GetStaticBoolean(netType, "IsRunning");
        if (multiplayerRunning && !GetStaticBoolean(netType, "IsHost"))
        {
            const string clientMessage =
                "Client left the ground-fruit deletion to the host authority.";
            logger.LogInfo(clientMessage);
            WritePlaybackRunLog(clientMessage);
            error = null;
            return true;
        }

        var fruit = verification.InitialFruits[0];
        if (!fruit)
        {
            error = "the ground Glowplant fruit is unavailable for deletion.";
            return false;
        }

        if (multiplayerRunning)
        {
            var registryType = netType.Assembly.GetType(
                "Together.NetObjectRegistry",
                throwOnError: false);
            var registerMethod = registryType?.GetMethod(
                "Server_EnsureItemIsNetworkRegistered",
                BindingFlags.Public | BindingFlags.Static);
            if (registerMethod == null)
            {
                error = "Together's host item-registration API is unavailable.";
                return false;
            }

            object syncInfo;
            try
            {
                syncInfo = registerMethod.Invoke(null, new object[] { fruit.gameObject });
            }
            catch (TargetInvocationException exception)
            {
                error = $"the host could not register the ground fruit for authoritative deletion: "
                    + $"{exception.InnerException?.Message ?? exception.Message}";
                return false;
            }
            catch (Exception exception)
            {
                error = $"the host could not register the ground fruit for authoritative deletion: "
                    + $"{exception.Message}";
                return false;
            }

            var destroyMethod = syncInfo?.GetType().GetMethod(
                "Destroy",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (syncInfo == null || destroyMethod == null)
            {
                error = "Together did not provide an authoritative destroy operation for the ground fruit.";
                return false;
            }

            try
            {
                destroyMethod.Invoke(syncInfo, null);
            }
            catch (TargetInvocationException exception)
            {
                error = $"the host could not delete the ground fruit authoritatively: "
                    + $"{exception.InnerException?.Message ?? exception.Message}";
                return false;
            }
            catch (Exception exception)
            {
                error = $"the host could not delete the ground fruit authoritatively: {exception.Message}";
                return false;
            }
        }
        else
        {
            UnityEngine.Object.Destroy(fruit.gameObject);
        }

        verification.GroundFruitDeleted = true;
        var message = multiplayerRunning
            ? "Scenario host requested authoritative deletion of the shared ground Glowplant fruit."
            : "Scenario deleted the ground Glowplant fruit after the minigame opened.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool ClickAllGlowfruitSourcesForTest(out string error)
    {
        if (!IsLiquidTransferMinigameOpen()
            || !MinigameBase.main.spawnedMiniGame
            || glowfruitCraftVerification == null
            || !glowfruitCraftVerification.RequireAllFruitsConsumed)
        {
            error = "the multi-fruit minigame or its armed verification state is unavailable.";
            return false;
        }

        var sources = MinigameBase.main.spawnedMiniGame
            .GetComponentsInChildren<RectTransform>(true)
            .Where(transform =>
                transform.gameObject.activeInHierarchy
                && IsGlowfruitSourceTransformName(transform.name))
            .OrderBy(GetGlowfruitSourceIndex)
            .ToList();
        if (sources.Count != MultiGlowfruitCraftFruitCount)
        {
            error = $"expected {MultiGlowfruitCraftFruitCount} active fruit sources, found {sources.Count}.";
            return false;
        }

        var minigame = MinigameBase.main.currentMinigame;
        var startSource = minigame.GetType().GetMethod(
            "TryStartGlowfruitBiochemSequenceForTest",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (startSource == null)
        {
            error = "the debug Glowfruit source activation helper is unavailable.";
            return false;
        }

        foreach (var source in sources)
        {
            try
            {
                if (startSource.Invoke(minigame, new object[] { source }) is not bool started
                    || !started)
                {
                    error = $"Glowfruit source '{source.name}' did not start.";
                    return false;
                }
            }
            catch (TargetInvocationException exception)
            {
                error = $"Glowfruit source '{source.name}' could not start: "
                    + $"{exception.InnerException?.Message ?? exception.Message}";
                return false;
            }
            catch (Exception exception)
            {
                error = $"Glowfruit source '{source.name}' could not start: {exception.Message}";
                return false;
            }

            glowfruitCraftVerification.StartedSources++;
            logger.LogInfo($"Scenario started Glowfruit source '{source.name}'.");
            WritePlaybackRunLog($"Started Glowfruit source '{source.name}'.");
        }

        error = null;
        return true;
    }

    private bool FinishActiveLiquidTransferMinigame(out string error)
    {
        var minigame = MinigameBase.main ? MinigameBase.main.currentMinigame : null;
        if (!minigame || !IsLiquidTransferMinigameOpen())
        {
            error = "the liquid-transfer minigame is not active.";
            return false;
        }

        var finish = minigame.GetType().GetMethod(
            "FinishOnEscape",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (finish == null)
        {
            error = "the liquid-transfer minigame commit handler is unavailable.";
            return false;
        }

        if (glowfruitCraftVerification != null
            && !TryCaptureGlowfruitCraftOutcomes(minigame, out error))
        {
            return false;
        }

        try
        {
            finish.Invoke(minigame, null);
        }
        catch (System.Reflection.TargetInvocationException exception)
        {
            error = $"the liquid-transfer minigame could not commit: "
                + $"{exception.InnerException?.Message ?? exception.Message}";
            return false;
        }
        catch (Exception exception)
        {
            error = $"the liquid-transfer minigame could not commit: {exception.Message}";
            return false;
        }

        logger.LogInfo("Scenario invoked the liquid-transfer minigame finish handler and closed it.");
        WritePlaybackRunLog("Invoked the liquid-transfer minigame finish handler and closed it.");
        error = null;
        return true;
    }

    private bool TryCaptureGlowfruitCraftOutcomes(Minigame minigame, out string error)
    {
        var verification = glowfruitCraftVerification;
        var captureMethod = minigame.GetType().GetMethod(
            "CaptureGlowfruitOutcomes",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (verification == null || captureMethod == null)
        {
            error = "the Glowfruit craft outcome capture method or armed assertions are unavailable.";
            return false;
        }

        Array outcomes;
        try
        {
            outcomes = captureMethod.Invoke(minigame, null) as Array;
        }
        catch (TargetInvocationException exception)
        {
            error = $"could not capture Glowfruit minigame outcomes: "
                + $"{exception.InnerException?.Message ?? exception.Message}";
            return false;
        }
        catch (Exception exception)
        {
            error = $"could not capture Glowfruit minigame outcomes: {exception.Message}";
            return false;
        }

        if (outcomes == null || outcomes.Length != verification.InitialFruits.Count)
        {
            error = $"Glowfruit outcome count did not match the initial fruit count "
                + $"(outcomes={outcomes?.Length ?? 0}, fruits={verification.InitialFruits.Count}).";
            return false;
        }

        var startedCount = 0;
        var totalLoss = 0f;
        var totalRetained = 0f;
        foreach (var outcome in outcomes)
        {
            if (outcome == null)
            {
                error = "the minigame returned a missing Glowfruit outcome.";
                return false;
            }

            var outcomeType = outcome.GetType();
            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var spawnedProperty = outcomeType.GetProperty("SpawnedMilliliters", flags);
            var retainedProperty = outcomeType.GetProperty("RetainedMilliliters", flags);
            if (spawnedProperty == null || retainedProperty == null)
            {
                error = "the minigame outcome is missing its spawned or retained volume.";
                return false;
            }

            int spawned;
            float retained;
            try
            {
                spawned = Convert.ToInt32(spawnedProperty.GetValue(outcome, null));
                retained = Convert.ToSingle(retainedProperty.GetValue(outcome, null));
            }
            catch (Exception exception)
            {
                error = $"could not read a Glowfruit outcome: {exception.Message}";
                return false;
            }

            if (spawned < 0 || spawned > 10 || float.IsNaN(retained) || float.IsInfinity(retained)
                || retained < 0f || retained > spawned + GlowfruitCraftAmountTolerance)
            {
                error = $"Glowfruit outcome has invalid volume (spawned={spawned}, retained={retained:F3}).";
                return false;
            }

            if (spawned > 0)
            {
                startedCount++;
                totalLoss += Mathf.Min(GlowfruitCraftOutputMilliliters, spawned - retained);
                totalRetained += retained;
            }

            if (verification.RequireAllFruitsConsumed && spawned != 10)
            {
                error = $"each clicked fruit must emit 10 ml; one source emitted {spawned} ml.";
                return false;
            }
        }

        if (startedCount != verification.StartedSources || startedCount == 0)
        {
            error = $"clicked and emitted source counts differ "
                + $"(clicked={verification.StartedSources}, emitted={startedCount}).";
            return false;
        }

        if (verification.ExpectDeletedFruitWithoutCraft)
        {
            if (!verification.GroundFruitDeleted
                || startedCount != 1
                || outcomes.Length != 1
                || totalRetained <= 0.001f)
            {
                error = "the deleted-fruit scenario must finish one source with some simulated liquid retained "
                    + $"(deleted={verification.GroundFruitDeleted}, sources={startedCount}, "
                    + $"retained={totalRetained:F3} ml).";
                return false;
            }

            verification.ExpectedCraftCount = 0;
            verification.TotalRetained = totalRetained;
            verification.ExpectedFinalBiochem = verification.InitialBiochem;
            verification.ExpectedNewContainerBiochem = 0f;
            verification.ResultsCaptured = true;
            logger.LogInfo(
                $"Scenario recorded {totalRetained:F3} mL retained in the minigame; "
                + "the deleted fruit must produce no game-side liquid.");
            WritePlaybackRunLog(
                $"Captured deleted-fruit outcome: simulatedRetained={totalRetained:F3} ml, "
                + $"expectedGameBiochem={verification.ExpectedFinalBiochem:F3} ml.");
            error = null;
            return true;
        }

        if (verification.RequireAllFruitsConsumed
            && (startedCount != verification.InitialFruits.Count
                || totalLoss <= 0.001f
                || totalRetained <= 0.001f))
        {
            error = $"the multi-fruit run must click every fruit and exercise both spill and retention "
                + $"(started={startedCount}/{verification.InitialFruits.Count}, "
                + $"spilled={totalLoss:F3} ml, retained={totalRetained:F3} ml).";
            return false;
        }

        verification.ExpectedCraftCount = startedCount;
        verification.TotalRetained = totalRetained;
        verification.ExpectedFinalBiochem = verification.InitialBiochem
            + startedCount * GlowfruitCraftOutputMilliliters
            - totalLoss;
        verification.ExpectedNewContainerBiochem =
            startedCount * GlowfruitCraftOutputMilliliters - totalLoss;
        verification.ResultsCaptured = true;
        logger.LogInfo(
            $"Scenario captured Glowfruit outcomes: clicked={startedCount}, "
            + $"retained={totalRetained:F3} ml, spilled={totalLoss:F3} ml, "
            + $"expectedFinalBiochem={verification.ExpectedFinalBiochem:F3} ml.");
        WritePlaybackRunLog(
            $"Captured Glowfruit outcomes: clicked={startedCount}, "
            + $"retained={totalRetained:F3} ml, spilled={totalLoss:F3} ml, "
            + $"expectedFinalBiochem={verification.ExpectedFinalBiochem:F3} ml.");
        error = null;
        return true;
    }

    private bool IsGlowfruitCraftVerificationComplete()
    {
        var verification = glowfruitCraftVerification;
        if (verification == null
            || !verification.ResultsCaptured
            || IsLiquidTransferMinigameOpen()
            || Time.unscaledTime < verification.NextResultPollTime)
        {
            return false;
        }

        verification.NextResultPollTime =
            Time.unscaledTime + 0.25f;
        if (!verification.Body)
        {
            return false;
        }

        var expectedRemainingFruitCount = verification.ExpectDeletedFruitWithoutCraft
            ? 0
            : verification.InitialFruits.Count - verification.ExpectedCraftCount;
        var survivingFruitReferences = verification.InitialFruits.Count(item => item);
        var currentFruitCount = GetGlowfruitItems(verification.Body).Count;
        if (survivingFruitReferences != expectedRemainingFruitCount
            || currentFruitCount != expectedRemainingFruitCount
            || (verification.RequireAllFruitsConsumed && expectedRemainingFruitCount != 0))
        {
            return false;
        }

        var containers = GetGlowfruitVerificationContainers(verification.Body);
        var actualBiochem = containers.Sum(GetBiochemAmount);
        if (Mathf.Abs(actualBiochem - verification.ExpectedFinalBiochem)
            > GlowfruitCraftAmountTolerance)
        {
            return false;
        }

        if (verification.RequireNoNewTempContainer
            && GetTempContainerItems(verification.Body)
                .Any(item => !verification.InitialTempContainers.Any(
                    initial => ReferenceEquals(initial, item))))
        {
            return false;
        }

        if (verification.RequireNewTempContainer)
        {
            if (verification.ExpectedFinalBiochem <= 0.001f)
            {
                return false;
            }

            var newTempContainers = GetTempContainerItems(verification.Body)
                .Where(item => !verification.InitialTempContainers.Any(
                    initial => ReferenceEquals(initial, item)))
                .ToList();
            if (newTempContainers.Count != 1
                || !newTempContainers[0].TryGetComponent<WaterContainerItem>(out var newContainer)
                || newContainer.stack == null
                || newContainer.stack.Count != 1
                || !string.Equals(
                    newContainer.stack[0].liquidId,
                    "biochem",
                    StringComparison.Ordinal)
                || Mathf.Abs(
                    newContainer.CurrentTotal - verification.ExpectedNewContainerBiochem)
                    > GlowfruitCraftAmountTolerance)
            {
                return false;
            }
        }

        logger.LogInfo(
            $"Scenario verified Glowfruit craft results: fruits={currentFruitCount}/"
            + $"{verification.InitialFruits.Count}, Biochem={actualBiochem:F3}/"
            + $"{verification.ExpectedFinalBiochem:F3} ml, "
            + $"simulatedRetained={verification.TotalRetained:F3} ml, "
            + $"newTempContainerRequired={verification.RequireNewTempContainer}.");
        WritePlaybackRunLog(
            $"Verified Glowfruit craft results: fruits={currentFruitCount}/"
            + $"{verification.InitialFruits.Count}, Biochem={actualBiochem:F3}/"
            + $"{verification.ExpectedFinalBiochem:F3} ml.");
        return true;
    }

    private string DescribeGlowfruitCraftVerificationFailure()
    {
        var verification = glowfruitCraftVerification;
        if (verification == null)
        {
            return "Glowfruit craft assertions were not armed.";
        }

        if (!verification.ResultsCaptured)
        {
            return "minigame outcomes were not captured before exit.";
        }

        if (!verification.Body)
        {
            return "the verified player body is no longer available.";
        }

        var remainingFruitCount = GetGlowfruitItems(verification.Body).Count;
        var currentBiochem = GetGlowfruitVerificationContainers(verification.Body)
            .Sum(GetBiochemAmount);
        var outputCount = GetTempContainerItems(verification.Body)
            .Count(item => !verification.InitialTempContainers.Any(
                initial => ReferenceEquals(initial, item)));
        return $"fruits={remainingFruitCount}/{verification.InitialFruits.Count - verification.ExpectedCraftCount}, "
            + $"Biochem={currentBiochem:F3}/{verification.ExpectedFinalBiochem:F3} ml, "
            + $"newTempContainers={outputCount}.";
    }

    private static List<Item> GetGlowfruitItems(Body body)
    {
        return body && body.slots != null
            ? body.GetAllItemsThorough()
                .Where(item => item && string.Equals(
                    item.id,
                    "glowplantfruit",
                    StringComparison.Ordinal))
                .ToList()
            : new List<Item>();
    }

    private static List<Item> GetNearbyGroundGlowfruitItems(Body body)
    {
        var fruits = new List<Item>();
        if (!body)
        {
            return fruits;
        }

        var seenInstanceIds = new HashSet<int>();
        var colliders = Physics2D.OverlapCircleAll(
            body.transform.position,
            10f,
            LayerMask.GetMask("Item"));
        foreach (var collider in colliders)
        {
            if (collider
                && collider.TryGetComponent<Item>(out var item)
                && string.Equals(item.id, "glowplantfruit", StringComparison.Ordinal)
                && !body.HoldingItem(item)
                && body.DoPickupCheck(item, noAlerts: true)
                && seenInstanceIds.Add(item.GetInstanceID()))
            {
                fruits.Add(item);
            }
        }

        return fruits;
    }

    private static List<WaterContainerItem> FindEligibleBiochemOutputContainers(Body body)
    {
        var containers = new List<WaterContainerItem>();
        if (!body)
        {
            return containers;
        }

        foreach (var item in body.GetAllItemsThorough())
        {
            if (!item
                || !item.TryGetComponent<WaterContainerItem>(out var container)
                || container.stack == null
                || container.stack.Count != 1
                || container.stack[0] == null
                || !string.Equals(container.stack[0].liquidId, "biochem", StringComparison.Ordinal)
                || container.stack[0].amount <= 0f)
            {
                continue;
            }

            containers.Add(container);
        }

        return containers;
    }

    private static List<WaterContainerItem> GetGlowfruitVerificationContainers(Body body)
    {
        var containers = new List<WaterContainerItem>();
        var seenInstanceIds = new HashSet<int>();
        if (body)
        {
            foreach (var item in body.GetAllItemsThorough())
            {
                AddVerificationContainer(item, containers, seenInstanceIds);
            }
        }

        foreach (var item in GetTempContainerItems(body))
        {
            AddVerificationContainer(item, containers, seenInstanceIds);
        }

        return containers;
    }

    private static void AddVerificationContainer(
        Item item,
        List<WaterContainerItem> containers,
        HashSet<int> seenInstanceIds)
    {
        if (item
            && seenInstanceIds.Add(item.GetInstanceID())
            && item.TryGetComponent<WaterContainerItem>(out var container)
            && container.stack != null)
        {
            containers.Add(container);
        }
    }

    private static List<Item> GetTempContainerItems(Body body)
    {
        var items = new List<Item>();
        var seenInstanceIds = new HashSet<int>();
        if (body)
        {
            foreach (var item in body.GetAllItemsThorough())
            {
                if (item && IsTempContainerItem(item) && seenInstanceIds.Add(item.GetInstanceID()))
                {
                    items.Add(item);
                }
            }

            foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>())
            {
                if (item
                    && IsTempContainerItem(item)
                    && (item.transform.position - body.transform.position).sqrMagnitude <= 100f
                    && seenInstanceIds.Add(item.GetInstanceID()))
                {
                    items.Add(item);
                }
            }
        }

        return items;
    }

    private static bool IsTempContainerItem(Item item)
    {
        return item
            && string.Equals(item.id, "craftingbottle", StringComparison.OrdinalIgnoreCase);
    }

    private static float GetBiochemAmount(WaterContainerItem container)
    {
        if (!container || container.stack == null)
        {
            return 0f;
        }

        var amount = 0f;
        foreach (var stack in container.stack)
        {
            if (stack != null && string.Equals(stack.liquidId, "biochem", StringComparison.Ordinal))
            {
                amount += stack.amount;
            }
        }

        return amount;
    }

    private static int GetGlowfruitSourceIndex(RectTransform source)
    {
        if (!source || string.Equals(source.name, "SourceContainer", StringComparison.Ordinal))
        {
            return 1;
        }

        return int.TryParse(
            source.name.Substring("GlowfruitSource".Length),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var index)
                ? index
                : int.MaxValue;
    }

    private bool TryPrepareGlowfruitCraftLoadout(out string error)
    {
        var world = WorldGeneration.world;
        var tutorial = TutorialHandler.main;
        var player = PlayerCamera.main;
        var netType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
            .FirstOrDefault(type => type != null);
        if (!world || world.generatingWorld || !world.worldExists || !player || !player.body
            || netType == null
            || !GetStaticBoolean(netType, "IsRunning")
            || GetStaticBoolean(netType, "IsRunningSteam"))
        {
            error = "the non-Steam multiplayer player is not ready for inventory setup.";
            return false;
        }

        if (!GetStaticBoolean(netType, "IsHost"))
        {
            logger.LogInfo("Scenario client is waiting for the host to prepare both Glowfruit craft loadouts.");
            WritePlaybackRunLog("Client waiting for host-authoritative Glowfruit craft loadouts.");
            error = null;
            return true;
        }

        if (IsCraftingDisabledScenario())
        {
            return TryPrepareCraftingDisabledGlowfruitLoadout(player.body, out error);
        }

        if (!tutorial)
        {
            error = "the host tutorial handler is unavailable for inventory setup.";
            return false;
        }

        var launchSetupType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType(
                "RealisticLiquidTransfer.DebugLaunchTutorialPatch",
                throwOnError: false))
            .FirstOrDefault(type => type != null);
        var prepareMethod = launchSetupType?.GetMethod(
            "PrepareGlowfruitCraftLoadout",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        if (prepareMethod == null)
        {
            error = "the debug-enabled Realistic Liquid Transfer loadout helper is unavailable.";
            return false;
        }

        var multiplayerPlayerType = netType.Assembly.GetType("Together.ScavPlayer", throwOnError: false);
        var allPlayersProperty = multiplayerPlayerType?.GetProperty(
            "AllPlayers",
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        if (!(allPlayersProperty?.GetValue(null, null) is IEnumerable players))
        {
            error = "the connected multiplayer player list is unavailable for host loadout setup.";
            return false;
        }

        var preparedCount = 0;
        foreach (var multiplayerPlayer in players)
        {
            var playerBody = GetMultiplayerPlayerBody(multiplayerPlayerType, multiplayerPlayer);
            if (!playerBody)
            {
                error = "a connected multiplayer player does not have a ready body for loadout setup.";
                return false;
            }

            try
            {
                if (prepareMethod.Invoke(null, new object[] { tutorial, playerBody }) is not bool prepared
                    || !prepared)
                {
                    error = "the Glowfruit crafting inventory could not be prepared for every player.";
                    return false;
                }
            }
            catch (System.Reflection.TargetInvocationException exception)
            {
                error = $"the Glowfruit crafting inventory setup failed: "
                    + $"{exception.InnerException?.Message ?? exception.Message}";
                return false;
            }
            catch (Exception exception)
            {
                error = $"the Glowfruit crafting inventory setup failed: {exception.Message}";
                return false;
            }

            preparedCount++;
        }

        if (preparedCount == 0)
        {
            error = "the connected multiplayer player list was empty during host loadout setup.";
            return false;
        }

        var loadoutMessage =
            $"Scenario host prepared one Glowplant fruit and a 10 mL Biochem waterbottle for {preparedCount} player(s).";
        logger.LogInfo(loadoutMessage);
        WritePlaybackRunLog(
            loadoutMessage);
        error = null;
        return true;
    }

    private bool TryPrepareCerealCraftLoadout(bool useQolIntermediate, out string error)
    {
        var world = WorldGeneration.world;
        var player = PlayerCamera.main;
        var body = player ? player.body : null;
        if (!world || world.generatingWorld || !world.worldExists || !player || !body)
        {
            error = "the game world player is not ready for the cereal-crafting loadout.";
            return false;
        }

        var qolAssembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(assembly =>
                assembly.GetType("QoL_Unknown.CraftingModule", throwOnError: false) != null);
        var qolModule = qolAssembly?.GetType("QoL_Unknown.CraftingModule", throwOnError: false);
        var qolRunner = qolAssembly?.GetType("QoL_Unknown.CraftRunner", throwOnError: false);
        var qolAvailable = qolModule != null
            && qolAssembly.GetType("QoL_Unknown.CraftPlanner", throwOnError: false) != null
            && qolRunner?.GetMethod(
                "Run",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) != null;
        if (qolAvailable != useQolIntermediate)
        {
            error = useQolIntermediate
                ? "the QoL Unknown craft planner is required for the powdered-milk intermediate scenario."
                : "QoL Unknown must be disabled for the direct cereal-craft comparison.";
            return false;
        }

        if (Recipes.recipes == null
            || Recipes.recipes.Count(recipe =>
                recipe?.result != null
                && !recipe.result.isLiquid
                && string.Equals(recipe.result.id, "bowlofcereal", StringComparison.Ordinal)) != 1)
        {
            error = "the game did not expose exactly one bowl-of-cereal recipe.";
            return false;
        }

        cerealCraftIntermediateLoadout = useQolIntermediate;
        cerealCraftLoadoutPrepared = false;

        var netType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
            .FirstOrDefault(type => type != null);
        if (netType != null && GetStaticBoolean(netType, "IsRunning"))
        {
            if (GetStaticBoolean(netType, "IsRunningSteam"))
            {
                error = "the cereal host/client scenario requires a non-Steam Together session.";
                return false;
            }

            if (!GetStaticBoolean(netType, "IsHost"))
            {
                logger.LogInfo("Scenario client is waiting for the host to prepare both cereal craft loadouts.");
                WritePlaybackRunLog("Client waiting for host-authoritative cereal craft loadouts.");
                error = null;
                return true;
            }

            var multiplayerPlayerType = netType.Assembly.GetType("Together.ScavPlayer", throwOnError: false);
            var allPlayersProperty = multiplayerPlayerType?.GetProperty(
                "AllPlayers",
                BindingFlags.Public | BindingFlags.Static);
            if (!(allPlayersProperty?.GetValue(null, null) is IEnumerable players))
            {
                error = "the connected multiplayer player list is unavailable for cereal loadout setup.";
                return false;
            }

            var preparedCount = 0;
            foreach (var multiplayerPlayer in players)
            {
                var playerBody = GetMultiplayerPlayerBody(multiplayerPlayerType, multiplayerPlayer);
                if (!playerBody)
                {
                    error = "a connected multiplayer player has no ready body for cereal loadout setup.";
                    return false;
                }

                if (!TryPrepareCerealCraftLoadoutForBody(useQolIntermediate, playerBody, out error))
                {
                    return false;
                }

                preparedCount++;
            }

            var minimumPlayers = IsCraftingDisabledScenario() ? 1 : 2;
            if (preparedCount < minimumPlayers)
            {
                error = $"cereal loadout setup found only {preparedCount} connected multiplayer player(s); "
                    + $"at least {minimumPlayers} required.";
                return false;
            }

            cerealCraftLoadoutPrepared = true;
            if (qolAvailable && !TryInvalidateCerealCraftInventoryCache(qolModule, out error))
            {
                return false;
            }

            var multiplayerMessage =
                $"Scenario host prepared cereal craft loadouts for {preparedCount} connected players.";
            logger.LogInfo(multiplayerMessage);
            WritePlaybackRunLog(multiplayerMessage);
            error = null;
            return true;
        }

        if (!TryPrepareCerealCraftLoadoutForBody(useQolIntermediate, body, out error))
        {
            return false;
        }

        if (qolAvailable && !TryInvalidateCerealCraftInventoryCache(qolModule, out error))
        {
            return false;
        }

        cerealCraftLoadoutPrepared = true;
        var message = useQolIntermediate
            ? "Prepared cereal, 30 mL powdered milk, and 470 mL water for the QoL milk-intermediate chain."
            : "Prepared cereal and 500 mL milk for direct crafting with QoL disabled.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryRunCraftingDisabledTest(out string error)
    {
        if (!IsCraftingDisabledScenario())
        {
            error = $"the '{CraftingDisabledScenarioName}' scenario is required for this test.";
            return false;
        }

        if (!TrySetCraftingDisabledSetting(true, out var previousValue, out error))
        {
            return false;
        }

        var testPassed = false;
        string testError = null;
        try
        {
            testPassed = TryVerifyCerealCraftUsesVanillaRecipe(out testError)
                && TryVerifyGlowfruitCraftUsesVanillaRecipe(out testError);
        }
        catch (Exception exception)
        {
            testError = $"the disabled-crafting test raised an exception: {exception}";
        }
        finally
        {
            if (!TrySetCraftingDisabledSetting(previousValue, out _, out var restoreError))
            {
                testError = string.IsNullOrEmpty(testError)
                    ? $"could not restore the previous realistic-crafting setting: {restoreError}"
                    : $"{testError} Also could not restore the previous realistic-crafting setting: {restoreError}";
                testPassed = false;
            }
        }

        if (!testPassed)
        {
            error = testError ?? "the vanilla crafting paths did not complete for both recipes.";
            return false;
        }

        var message = "Verified vanilla cereal and Glowfruit Biochem crafting succeeds with realistic crafting disabled.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryVerifyCerealCraftUsesVanillaRecipe(out string error)
    {
        if (!TryPrepareCerealCraftLoadout(useQolIntermediate: false, out error))
        {
            return false;
        }

        var player = PlayerCamera.main;
        if (!player || !player.body || !player.craftingPanel)
        {
            error = "the host cereal-crafting UI or body is unavailable.";
            return false;
        }

        if (!player.craftingPanel.activeSelf)
        {
            player.OpenCraftScreen();
        }

        if (!player.craftingPanel.activeSelf
            || !TrySelectCerealRecipe(out error)
            || !TryClickCerealCraftButton(out error))
        {
            error ??= "the cereal craft could not be attempted.";
            return false;
        }

        var activeMinigame = MinigameBase.main ? MinigameBase.main.currentMinigame : null;
        var cerealItems = player.body.GetAllItemsThorough().Where(item => item).ToList();
        var cerealCount = cerealItems.Count(item =>
            string.Equals(item.id, "cereal", StringComparison.Ordinal));
        var bowlCount = cerealItems.Count(item =>
            string.Equals(item.id, "bowlofcereal", StringComparison.Ordinal));
        var cerealOutput = cerealItems
            .Where(item => item.TryGetComponent<WaterContainerItem>(out _))
            .Sum(item => item.GetComponent<WaterContainerItem>().AmountOf("cereal"));
        if (activeMinigame
            || !IsCerealCraftResultReady())
        {
            error = $"vanilla cereal crafting with the setting enabled did not produce the expected result "
                + $"(minigame={activeMinigame?.GetType().Name ?? "none"}, cereal={cerealCount}, "
                + $"bowls={bowlCount}, cerealOutput={cerealOutput:F3} mL).";
            return false;
        }

        logger.LogInfo(
            $"Verified vanilla cereal crafting produced {bowlCount} bowls containing {cerealOutput:F3} mL.");
        WritePlaybackRunLog("Verified vanilla cereal crafting succeeds while the realistic-crafting setting is enabled.");
        error = null;
        return true;
    }

    private bool TryVerifyGlowfruitCraftUsesVanillaRecipe(out string error)
    {
        var player = PlayerCamera.main;
        if (!player || !player.body || !player.craftingPanel)
        {
            error = "the host Glowfruit-crafting UI or body is unavailable.";
            return false;
        }

        if (!TryPrepareCraftingDisabledGlowfruitLoadout(player.body, out error))
        {
            return false;
        }

        if (!player.craftingPanel.activeSelf)
        {
            player.OpenCraftScreen();
        }

        if (!player.craftingPanel.activeSelf || Recipes.recipes == null)
        {
            error = "the crafting UI did not remain open for the Glowfruit Biochem test.";
            return false;
        }

        var matches = Recipes.recipes.Where(IsGlowfruitBiochemRecipe).ToList();
        if (matches.Count != 1)
        {
            error = $"expected one Glowfruit Biochem recipe, found {matches.Count}.";
            return false;
        }

        var recipe = matches[0];
        var ingredients = recipe.GetItemsForRecipe();
        if (ingredients == null
            || ingredients.Count != 1
            || !ingredients[0]
            || !string.Equals(ingredients[0].id, "glowplantfruit", StringComparison.Ordinal))
        {
            error = "the Glowfruit Biochem recipe did not resolve the prepared fruit.";
            return false;
        }

        player.SelectRecipe(recipe.index);
        if (player.selectedRecipe != recipe.index)
        {
            error = "the Glowfruit Biochem recipe could not be selected.";
            return false;
        }

        var body = player.body;
        var initialFruitCount = GetGlowfruitItems(body).Count;
        var initialBiochem = GetGlowfruitVerificationContainers(body).Sum(GetBiochemAmount);
        if (initialFruitCount != 1 || Mathf.Abs(initialBiochem - 10f) > CerealCraftAmountTolerance)
        {
            error = $"the Glowfruit test loadout was unexpected (fruits={initialFruitCount}, "
                + $"Biochem={initialBiochem:F3} mL).";
            return false;
        }

        player.TryCraft();
        var activeMinigame = MinigameBase.main ? MinigameBase.main.currentMinigame : null;
        var remainingFruitCount = GetGlowfruitItems(body).Count;
        var remainingBiochem = GetGlowfruitVerificationContainers(body).Sum(GetBiochemAmount);
        if (activeMinigame
            || remainingFruitCount != 0
            || Mathf.Abs(remainingBiochem - (initialBiochem + GlowfruitCraftOutputMilliliters))
                > CerealCraftAmountTolerance)
        {
            error = $"vanilla Glowfruit Biochem crafting with the setting enabled did not produce the expected result "
                + $"(minigame={activeMinigame?.GetType().Name ?? "none"}, "
                + $"fruits={remainingFruitCount}/{initialFruitCount}, "
                + $"Biochem={remainingBiochem:F3}/{initialBiochem + GlowfruitCraftOutputMilliliters:F3} mL).";
            return false;
        }

        logger.LogInfo(
            $"Verified vanilla Glowfruit Biochem crafting consumed the fruit and produced "
            + $"{GlowfruitCraftOutputMilliliters:F3} mL Biochem.");
        WritePlaybackRunLog("Verified vanilla Glowfruit Biochem crafting succeeds with realistic crafting disabled.");
        error = null;
        return true;
    }

    private bool TryPrepareCraftingDisabledGlowfruitLoadout(Body body, out string error)
    {
        if (!body
            || GetGlowfruitItems(body).Count != 0
            || GetGlowfruitVerificationContainers(body).Sum(GetBiochemAmount) > CerealCraftAmountTolerance)
        {
            error = "the host inventory was not clear of Glowfruit/biochem inputs before setup.";
            return false;
        }

        if (!TryAddCerealTestItem(body, "glowplantfruit", out _, out error)
            || !TryAddCerealTestContainer(
                body,
                "waterbottle",
                "biochem",
                10f,
                out _,
                out error))
        {
            return false;
        }

        logger.LogInfo("Prepared one Glowplant fruit and a 10 mL Biochem bottle in the host inventory.");
        WritePlaybackRunLog("Prepared the Glowfruit Biochem inputs for the disabled-crafting test.");
        error = null;
        return true;
    }

    private bool IsCraftingDisabledScenario()
    {
        return string.Equals(
            playbackScenario?.name,
            CraftingDisabledScenarioName,
            StringComparison.Ordinal);
    }

    private static bool TrySetCraftingDisabledSetting(
        bool value,
        out bool previousValue,
        out string error)
    {
        previousValue = false;
        var settingsType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Settings", throwOnError: false))
            .FirstOrDefault(type => type != null);
        var settingBoolType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("SettingBool", throwOnError: false))
            .FirstOrDefault(type => type != null);
        var settingsPatchType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType(
                "RealisticLiquidTransfer.LiquidTransferSettingsPatch",
                throwOnError: false))
            .FirstOrDefault(type => type != null);
        var ensureRegistered = settingsPatchType?.GetMethod(
            "EnsureCurrentSettingsRegistered",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        var getSetting = settingsType?.GetMethods(
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .FirstOrDefault(method =>
            {
                var parameters = method.GetParameters();
                return method.Name == "Get"
                    && method.IsGenericMethodDefinition
                    && method.GetGenericArguments().Length == 1
                    && parameters.Length == 1
                    && parameters[0].ParameterType == typeof(string);
            });
        if (ensureRegistered == null || settingBoolType == null || getSetting == null)
        {
            error = "the realistic-crafting Gameplay setting API is unavailable to the test.";
            return false;
        }

        object setting;
        try
        {
            ensureRegistered.Invoke(null, null);
            setting = getSetting.MakeGenericMethod(settingBoolType).Invoke(
                null,
                new object[] { "realliquidtransfer.disablerealisticcrafting" });
        }
        catch (Exception exception)
        {
            error = $"the realistic-crafting Gameplay setting could not be loaded: {exception.Message}";
            return false;
        }

        if (setting == null)
        {
            error = "the realistic-crafting Gameplay setting was not registered.";
            return false;
        }

        var valueField = FindInstanceField(setting.GetType(), "value");
        if (valueField != null && valueField.FieldType == typeof(bool) && !valueField.IsInitOnly)
        {
            previousValue = (bool)valueField.GetValue(setting);
            valueField.SetValue(setting, value);
            error = null;
            return true;
        }

        var valueProperty = setting.GetType().GetProperty(
            "value",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (valueProperty?.PropertyType == typeof(bool) && valueProperty.CanWrite)
        {
            previousValue = (bool)valueProperty.GetValue(setting, null);
            valueProperty.SetValue(setting, value, null);
            error = null;
            return true;
        }

        error = "the realistic-crafting Gameplay setting value is not writable.";
        return false;
    }

    private static FieldInfo FindInstanceField(Type type, string name)
    {
        while (type != null)
        {
            var field = type.GetField(
                name,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                    | BindingFlags.DeclaredOnly);
            if (field != null)
            {
                return field;
            }

            type = type.BaseType;
        }

        return null;
    }

    private bool IsHostClientCerealCraftScenario() =>
        playbackScenario != null
        && (playbackScenario.name == "nonsteam-host-client-cereal-craft-without-qol"
            || playbackScenario.name == "nonsteam-host-client-cereal-craft-qol-intermediate");

    private bool IsCerealCraftClientObserver()
    {
        if (!IsHostClientCerealCraftScenario())
        {
            return false;
        }

        var netType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
            .FirstOrDefault(type => type != null);
        return netType != null
            && GetStaticBoolean(netType, "IsRunning")
            && !GetStaticBoolean(netType, "IsRunningSteam")
            && !GetStaticBoolean(netType, "IsHost");
    }

    private Body GetCerealCraftVerificationBody()
    {
        var localBody = PlayerCamera.main ? PlayerCamera.main.body : null;
        if (!IsCerealCraftClientObserver())
        {
            return localBody;
        }

        var remotePlayerBodies = GetCerealCraftRemotePlayerBodies(localBody, out _);
        return remotePlayerBodies.Count == 1 ? remotePlayerBodies[0] : null;
    }

    private List<Body> GetCerealCraftRemotePlayerBodies(Body localBody, out string registrySummary)
    {
        var netType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
            .FirstOrDefault(type => type != null);
        var netBodyType = netType?.Assembly.GetType("Together.NetBody", throwOnError: false);
        if (netBodyType == null)
        {
            registrySummary = "Together.NetBody type unavailable";
            return new List<Body>();
        }

        var allInstancesField = netBodyType?.GetField(
            "all_instances",
            BindingFlags.Public | BindingFlags.Static);
        if (allInstancesField == null)
        {
            registrySummary = "Together.NetBody.all_instances field unavailable";
            return new List<Body>();
        }

        if (!(allInstancesField.GetValue(null) is IEnumerable netBodies))
        {
            registrySummary = "Together.NetBody.all_instances is not enumerable";
            return new List<Body>();
        }

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
        var playerProperty = netBodyType.GetProperty("plr", flags);
        var syncBodyProperty = netBodyType.GetProperty("syncBody", flags);
        var remotePlayerBodies = new List<Body>();
        var playerBodyEntries = new List<string>();
        var namedPlayerBodies = new List<string>();
        var allInstanceCount = 0;
        foreach (var netBody in netBodies)
        {
            if (netBody == null)
            {
                continue;
            }

            allInstanceCount++;
            var multiplayerPlayer = playerProperty?.GetValue(netBody, null);
            var playerBody = GetMultiplayerPlayerBody(netBodyType, netBody);
            if (playerBody && playerBody.name.IndexOf("RLT_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                namedPlayerBodies.Add(playerBody.name);
            }

            if (multiplayerPlayer == null)
            {
                continue;
            }

            playerBodyEntries.Add(
                $"{(playerBody ? playerBody.name : "<no Body>")}, "
                + $"syncBody={syncBodyProperty?.GetValue(netBody, null) != null}");
            if (playerBody && playerBody != localBody)
            {
                remotePlayerBodies.Add(playerBody);
            }
        }

        registrySummary = $"NetBody.all_instances={allInstanceCount}, "
            + $"playerEntries=[{string.Join(", ", playerBodyEntries)}], "
            + $"namedRltBodies=[{string.Join(", ", namedPlayerBodies)}]";
        return remotePlayerBodies;
    }

    private bool TryPrepareCerealCraftLoadoutForBody(
        bool useQolIntermediate,
        Body body,
        out string error)
    {
        foreach (var item in body.GetAllItemsThorough().Where(item => item).ToList())
        {
            body.DropItem(item);
            UnityEngine.Object.Destroy(item.gameObject);
        }

        if (!TryAddCerealTestItem(body, "cereal", out _, out error))
        {
            return false;
        }

        if (useQolIntermediate)
        {
            if (!TryAddCerealTestContainer(body, "waterbottle", "powderedmilk", 30f, out _, out error)
                || !TryAddCerealTestContainer(body, "waterbottle", "water", 470f, out _, out error))
            {
                return false;
            }
        }
        else if (!TryAddCerealTestContainer(
                body,
                "milk",
                "milk",
                CerealIngredientAmountMilliliters,
                out _,
                out error))
        {
            return false;
        }

        if (body.skills != null)
        {
            body.skills.INT = 4;
            body.skills.UpdateExpBoundaries();
        }

        error = null;
        return true;
    }

    private static bool HasCerealCraftLoadout(Body body, bool useQolIntermediate)
    {
        if (!body)
        {
            return false;
        }

        var items = body.GetAllItemsThorough().Where(item => item).ToList();
        if (items.Count(item => string.Equals(item.id, "cereal", StringComparison.Ordinal)) != 1
            || items.Any(item => string.Equals(item.id, "bowlofcereal", StringComparison.Ordinal)))
        {
            return false;
        }

        var milk = GetCerealTestLiquidTotal(items, "milk");
        var powderedMilk = GetCerealTestLiquidTotal(items, "powderedmilk");
        var water = GetCerealTestLiquidTotal(items, "water");
        return useQolIntermediate
            ? Mathf.Abs(powderedMilk - 30f) <= CerealCraftAmountTolerance
                && Mathf.Abs(water - 470f) <= CerealCraftAmountTolerance
                && milk <= CerealCraftAmountTolerance
            : Mathf.Abs(milk - CerealIngredientAmountMilliliters) <= CerealCraftAmountTolerance
                && powderedMilk <= CerealCraftAmountTolerance
                && water <= CerealCraftAmountTolerance;
    }

    private bool IsCerealCraftResultReady()
    {
        var body = GetCerealCraftVerificationBody();
        if (!cerealCraftLoadoutPrepared || !body || IsAnyLiquidTransferOpen())
        {
            return false;
        }

        var items = body.GetAllItemsThorough().Where(item => item).ToList();
        var bowls = items
            .Where(item => string.Equals(item.id, "bowlofcereal", StringComparison.Ordinal))
            .ToList();
        var outputAmount = bowls
            .Where(item => item.TryGetComponent<WaterContainerItem>(out _))
            .Sum(item => item.GetComponent<WaterContainerItem>().AmountOf("cereal"));
        return bowls.Count == 3
            && outputAmount >= 3f * (CerealIngredientAmountMilliliters - CerealSimulationLossToleranceMilliliters)
            && outputAmount <= 1500f + CerealCraftAmountTolerance
            && GetCerealTestLiquidTotal(items, "milk") <= CerealCraftAmountTolerance
            && GetCerealTestLiquidTotal(items, "powderedmilk") <= CerealCraftAmountTolerance
            && GetCerealTestLiquidTotal(items, "water") <= CerealCraftAmountTolerance
            && items.Count(item => string.Equals(item.id, "cereal", StringComparison.Ordinal)) == 0;
    }

    private string DescribeCerealCraftVerificationFailure()
    {
        var body = GetCerealCraftVerificationBody();
        var transferOpen = IsAnyLiquidTransferOpen();
        var isClientObserver = IsCerealCraftClientObserver();
        var registrySummary = "not a client observer";
        var remotePlayerBodies = isClientObserver
            ? GetCerealCraftRemotePlayerBodies(
                PlayerCamera.main ? PlayerCamera.main.body : null,
                out registrySummary)
            : new List<Body>();
        if (!isClientObserver)
        {
            registrySummary = "not a client observer";
        }
        var remotePlayerBodySummary = string.Join(
            ", ",
            remotePlayerBodies.Select(candidate => candidate
                ? $"{candidate.name}#{candidate.GetInstanceID()}"
                : "<null>"));
        if (!cerealCraftLoadoutPrepared || !body)
        {
            return $"prepared={cerealCraftLoadoutPrepared}, "
                + $"verificationBodyPresent={body}, transferOpen={transferOpen}, "
                + $"clientObserver={isClientObserver}, registry={registrySummary}, "
                + $"remotePlayerBodies=[{remotePlayerBodySummary}].";
        }

        var items = body.GetAllItemsThorough().Where(item => item).ToList();
        var bowls = items
            .Where(item => string.Equals(item.id, "bowlofcereal", StringComparison.Ordinal))
            .ToList();
        var bowlAmounts = string.Join(
            ", ",
            bowls.Select(item => item.TryGetComponent<WaterContainerItem>(out var container)
                ? $"{item.name}#{item.GetInstanceID()}={container.AmountOf("cereal"):F3} mL"
                : $"{item.name}#{item.GetInstanceID()}=<no WaterContainerItem>"));
        var outputAmount = bowls
            .Where(item => item.TryGetComponent<WaterContainerItem>(out _))
            .Sum(item => item.GetComponent<WaterContainerItem>().AmountOf("cereal"));
        var milk = GetCerealTestLiquidTotal(items, "milk");
        var powderedMilk = GetCerealTestLiquidTotal(items, "powderedmilk");
        var water = GetCerealTestLiquidTotal(items, "water");
        var cerealItems = items.Count(item => string.Equals(item.id, "cereal", StringComparison.Ordinal));
        return $"prepared={cerealCraftLoadoutPrepared}, clientObserver={IsCerealCraftClientObserver()}, "
            + $"verificationBody='{body.name}'#{body.GetInstanceID()}, transferOpen={transferOpen}, "
            + $"bowls={bowls.Count}, cerealOutput={outputAmount:F3} mL "
            + $"(required={3f * (CerealIngredientAmountMilliliters - CerealSimulationLossToleranceMilliliters):F3}"
            + $"-{3f * CerealIngredientAmountMilliliters:F3} mL), bowlAmounts=[{bowlAmounts}], "
            + $"milkRemaining={milk:F3} mL, powderedMilkRemaining={powderedMilk:F3} mL, "
            + $"waterRemaining={water:F3} mL, cerealItems={cerealItems}.";
    }

    private static bool TryInvalidateCerealCraftInventoryCache(Type qolModule, out string error)
    {
        var invalidateInventory = qolModule.GetMethod(
            "InvalidateInventoryCache",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (invalidateInventory == null)
        {
            error = "QoL Unknown's inventory cache could not be refreshed for the test loadout.";
            return false;
        }

        try
        {
            invalidateInventory.Invoke(null, null);
        }
        catch (Exception exception)
        {
            error = $"QoL Unknown's inventory cache refresh failed: {exception.Message}";
            return false;
        }

        error = null;
        return true;
    }

    private bool TryAddCerealTestItem(
        Body body,
        string itemId,
        out Item addedItem,
        out string error)
    {
        addedItem = null;
        var prefab = Resources.Load<GameObject>(itemId);
        if (!prefab)
        {
            error = $"the game's '{itemId}' item prefab is unavailable.";
            return false;
        }

        var slotIndex = FindEmptyItemSlot(body);
        if (slotIndex < 0)
        {
            error = $"the cereal-crafting test inventory has no free slot for '{itemId}'.";
            return false;
        }

        var instance = UnityEngine.Object.Instantiate(
            prefab,
            body.transform.position,
            Quaternion.identity);
        addedItem = instance.GetComponent<Item>();
        if (!addedItem || !string.Equals(addedItem.id, itemId, StringComparison.Ordinal))
        {
            UnityEngine.Object.Destroy(instance);
            addedItem = null;
            error = $"the game's '{itemId}' prefab is missing its expected Item component.";
            return false;
        }

        body.PickUpItem(addedItem, slotIndex, force: true);
        if (body.GetItem(slotIndex) != addedItem)
        {
            UnityEngine.Object.Destroy(instance);
            addedItem = null;
            error = $"the game's '{itemId}' item could not be equipped for the cereal test.";
            return false;
        }

        error = null;
        return true;
    }

    private bool TryAddCerealTestContainer(
        Body body,
        string itemId,
        string liquidId,
        float amount,
        out WaterContainerItem addedContainer,
        out string error)
    {
        addedContainer = null;
        var prefab = Resources.Load<GameObject>(itemId);
        if (!prefab)
        {
            error = $"the game's '{itemId}' container prefab is unavailable.";
            return false;
        }

        var slotIndex = FindEmptyItemSlot(body);
        if (slotIndex < 0)
        {
            error = $"the cereal-crafting test inventory has no free slot for '{itemId}'.";
            return false;
        }

        var instance = UnityEngine.Object.Instantiate(
            prefab,
            body.transform.position,
            Quaternion.identity);
        var item = instance.GetComponent<Item>();
        addedContainer = instance.GetComponent<WaterContainerItem>();
        if (!item || !addedContainer || !string.Equals(item.id, itemId, StringComparison.Ordinal))
        {
            UnityEngine.Object.Destroy(instance);
            addedContainer = null;
            error = $"the game's '{itemId}' prefab is missing its expected liquid-container components.";
            return false;
        }

        addedContainer.DrainAll();
        var addedAmount = addedContainer.AddLiquid(liquidId, amount);
        if (Mathf.Abs(addedAmount - amount) > 0.001f)
        {
            UnityEngine.Object.Destroy(instance);
            addedContainer = null;
            error = $"the '{itemId}' container accepted {addedAmount:F3}/{amount:F3} mL of {liquidId}.";
            return false;
        }

        body.PickUpItem(item, slotIndex, force: true);
        if (body.GetItem(slotIndex) != item)
        {
            UnityEngine.Object.Destroy(instance);
            addedContainer = null;
            error = $"the '{itemId}' container could not be equipped for the cereal test.";
            return false;
        }

        error = null;
        return true;
    }

    private bool TrySelectCerealRecipe(out string error)
    {
        if (IsCerealCraftClientObserver())
        {
            logger.LogInfo("Scenario client skipped selecting the host-only cereal recipe.");
            WritePlaybackRunLog("Client skipped selecting the host-only cereal recipe.");
            error = null;
            return true;
        }

        var player = PlayerCamera.main;
        if (!cerealCraftLoadoutPrepared
            || !player
            || !player.craftingPanel
            || !player.craftingPanel.activeSelf
            || Recipes.recipes == null)
        {
            error = "the cereal-crafting loadout or crafting UI is unavailable.";
            return false;
        }

        var matches = Recipes.recipes
            .Where(recipe =>
                recipe?.result != null
                && !recipe.result.isLiquid
                && string.Equals(recipe.result.id, "bowlofcereal", StringComparison.Ordinal)
                && recipe.items != null
                && recipe.items.Count == 2)
            .ToList();
        if (matches.Count != 1)
        {
            error = $"expected one bowl-of-cereal recipe with two ingredients, found {matches.Count}.";
            return false;
        }

        var recipe = matches[0];
        player.SelectRecipe(recipe.index);
        if (player.selectedRecipe != recipe.index)
        {
            error = "the bowl-of-cereal recipe could not be selected.";
            return false;
        }

        var message = $"Selected the cereal recipe (QoL intermediate={cerealCraftIntermediateLoadout}).";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryClickCerealCraftButton(out string error)
    {
        if (IsCerealCraftClientObserver())
        {
            logger.LogInfo("Scenario client skipped crafting; it will verify the host-synchronized result.");
            WritePlaybackRunLog("Client waiting for the host's synchronized cereal craft result.");
            error = null;
            return true;
        }

        var player = PlayerCamera.main;
        if (!cerealCraftLoadoutPrepared
            || !player
            || !player.craftingPanel
            || !player.craftingPanel.activeSelf
            || Recipes.recipes == null
            || player.selectedRecipe < 0
            || player.selectedRecipe >= Recipes.recipes.Count
            || !string.Equals(
                Recipes.recipes[player.selectedRecipe]?.result?.id,
                "bowlofcereal",
                StringComparison.Ordinal))
        {
            error = "the bowl-of-cereal recipe is not selected in the open crafting UI.";
            return false;
        }

        if (!HasCerealCraftLoadout(player.body, cerealCraftIntermediateLoadout))
        {
            error = "the local player does not have the synchronized cereal craft ingredients.";
            return false;
        }

        if (cerealCraftIntermediateLoadout)
        {
            var qolModule = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("QoL_Unknown.CraftingModule", throwOnError: false))
                .FirstOrDefault(type => type != null);
            if (qolModule == null)
            {
                error = "QoL Unknown's crafting module is unavailable before the cereal craft.";
                return false;
            }

            if (!TryInvalidateCerealCraftInventoryCache(qolModule, out error))
            {
                return false;
            }
        }

        player.TryCraft();
        logger.LogInfo("Invoked the game's cereal recipe craft action.");
        WritePlaybackRunLog("Invoked the cereal recipe craft action.");
        error = null;
        return true;
    }

    private bool TryVerifyCerealCraft(out string error)
    {
        var body = GetCerealCraftVerificationBody();
        if (!cerealCraftLoadoutPrepared || !body || IsAnyLiquidTransferOpen())
        {
            error = "the cereal craft did not reach a closed, verifiable state.";
            return false;
        }

        var items = body.GetAllItemsThorough().Where(item => item).ToList();
        var bowls = items
            .Where(item => string.Equals(item.id, "bowlofcereal", StringComparison.Ordinal))
            .ToList();
        var outputAmount = bowls
            .Where(item => item.TryGetComponent<WaterContainerItem>(out _))
            .Sum(item => item.GetComponent<WaterContainerItem>().AmountOf("cereal"));
        var remainingMilk = GetCerealTestLiquidTotal(items, "milk");
        var remainingPowderedMilk = GetCerealTestLiquidTotal(items, "powderedmilk");
        var remainingWater = GetCerealTestLiquidTotal(items, "water");
        var remainingCerealItems = items.Count(item =>
            string.Equals(item.id, "cereal", StringComparison.Ordinal));
        if (bowls.Count != 3
            || outputAmount
                < 3f * (CerealIngredientAmountMilliliters - CerealSimulationLossToleranceMilliliters)
            || outputAmount > 1500f + CerealCraftAmountTolerance
            || remainingMilk > CerealCraftAmountTolerance
            || remainingPowderedMilk > CerealCraftAmountTolerance
            || remainingWater > CerealCraftAmountTolerance
            || remainingCerealItems != 0)
        {
            error = $"cereal crafting did not reconcile its intermediate inputs and output "
                + $"(bowls={bowls.Count}, cerealOutput={outputAmount:F3}/1500.000 mL, "
                + $"milkRemaining={remainingMilk:F3} mL, "
                + $"powderedMilkRemaining={remainingPowderedMilk:F3} mL, "
                + $"waterRemaining={remainingWater:F3} mL, cerealItems={remainingCerealItems}).";
            return false;
        }

        var message = $"{(IsCerealCraftClientObserver() ? "Verified host-synchronized cereal craft" : "Verified cereal craft")} "
            + $"(QoL intermediate={cerealCraftIntermediateLoadout}, bowls={bowls.Count}, "
            + $"cerealOutput={outputAmount:F3} mL, remaining milk/powdered milk/water="
            + $"{remainingMilk:F3}/{remainingPowderedMilk:F3}/{remainingWater:F3} mL).";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        cerealCraftLoadoutPrepared = false;
        error = null;
        return true;
    }

    private static float GetCerealTestLiquidTotal(IEnumerable<Item> items, string liquidId)
    {
        return items
            .Where(item => item && item.TryGetComponent<WaterContainerItem>(out _))
            .Sum(item => item.GetComponent<WaterContainerItem>().AmountOf(liquidId));
    }

    private bool TryCreateCerealDropTransferRoutine(out string error)
    {
        var minigame = MinigameBase.main ? MinigameBase.main.currentMinigame : null;
        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        if (!cerealCraftLoadoutPrepared || !body || !minigame || !IsLiquidTransferMinigameOpen())
        {
            error = "the cereal-crafting minigame or its prepared loadout is unavailable.";
            return false;
        }

        if (!(GetRequiredFieldValue(minigame, "sourceGameContainer") is WaterContainerItem milkSource)
            || Mathf.Abs(milkSource.AmountOf("milk") - CerealIngredientAmountMilliliters)
                > CerealCraftAmountTolerance)
        {
            error = "the cereal minigame did not receive the expected 500 mL milk source.";
            return false;
        }

        var simulation = GetRequiredFieldValue(minigame, "liquidSimulation");
        var getContainerAmount = simulation?.GetType().GetMethod(
            "GetContainerLiquidAmount",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (getContainerAmount == null
            || Mathf.Abs(InvokeFloatMethod(getContainerAmount, simulation, 1)
                - CerealIngredientAmountMilliliters) > CerealCraftAmountTolerance
            || Mathf.Abs(InvokeFloatMethod(getContainerAmount, simulation, 2)
                - CerealIngredientAmountMilliliters) > CerealCraftAmountTolerance)
        {
            error = "the cereal minigame did not seed 500 mL of milk and 500 mL of cereal particles.";
            return false;
        }

        if (cerealCraftIntermediateLoadout
            && (GetCerealTestLiquidTotal(body.GetAllItemsThorough(), "powderedmilk")
                    > CerealCraftAmountTolerance
                || GetCerealTestLiquidTotal(body.GetAllItemsThorough(), "water")
                    > CerealCraftAmountTolerance))
        {
            error = "QoL opened the cereal minigame before consuming the powdered-milk and water intermediate inputs.";
            return false;
        }

        liquidDropTransferRoutine = TeleportCerealDropsThroughOpeningSegments(minigame);
        var message = cerealCraftIntermediateLoadout
            ? "QoL consumed the powdered-milk and water inputs and produced the 500 mL milk required by cereal."
            : "Direct cereal-craft loadout supplied the expected 500 mL milk source.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private IEnumerator TeleportCerealDropsThroughOpeningSegments(object minigame)
    {
        var milkTransfer = TeleportDropsFromContainerToReceiver(
            minigame,
            sourceIndex: 1,
            sourceFieldName: "sourceContainer",
            expectedSourceAmount: CerealIngredientAmountMilliliters,
            expectedReceiverAmount: 0f,
            lossTolerance: CerealSimulationLossToleranceMilliliters,
            amountTolerance: CerealSimulationLossToleranceMilliliters);
        while (milkTransfer.MoveNext())
        {
            yield return milkTransfer.Current;
        }

        var cerealTransfer = TeleportDropsFromContainerToReceiver(
            minigame,
            sourceIndex: 2,
            sourceFieldName: "cerealParticleContainer",
            expectedSourceAmount: CerealIngredientAmountMilliliters,
            expectedReceiverAmount: null,
            lossTolerance: CerealSimulationLossToleranceMilliliters,
            amountTolerance: CerealSimulationLossToleranceMilliliters);
        while (cerealTransfer.MoveNext())
        {
            yield return cerealTransfer.Current;
        }
    }

    private bool TryPrepareMultiGlowfruitCraftLoadout(out string error)
    {
        var world = WorldGeneration.world;
        var tutorial = TutorialHandler.main;
        var player = PlayerCamera.main;
        var netType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
            .FirstOrDefault(type => type != null);
        var multiplayerRunning = netType != null && GetStaticBoolean(netType, "IsRunning");
        var nonSteamHost = multiplayerRunning
            && GetStaticBoolean(netType, "IsHost")
            && !GetStaticBoolean(netType, "IsRunningSteam");
        if (!world || world.generatingWorld || !world.worldExists || !player || !player.body
            || (multiplayerRunning && !nonSteamHost))
        {
            error = "the local tutorial or non-Steam host is not ready for the multi-fruit loadout.";
            return false;
        }

        var setupType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType(
                "RealisticLiquidTransfer.DebugLaunchTutorialPatch",
                throwOnError: false))
            .FirstOrDefault(type => type != null);
        var prepareMethod = setupType?.GetMethod(
            "PrepareMultiGlowfruitCraftLoadout",
            BindingFlags.Static | BindingFlags.NonPublic);
        if (prepareMethod == null)
        {
            error = "the debug multi-fruit loadout helper is unavailable.";
            return false;
        }

        try
        {
            if (prepareMethod.Invoke(null, new object[] { tutorial, player.body }) is not bool prepared
                || !prepared)
            {
                error = "the player could not prepare three Glowplant fruits without a Biochem bottle.";
                return false;
            }
        }
        catch (TargetInvocationException exception)
        {
            error = $"the multi-fruit loadout setup failed: "
                + $"{exception.InnerException?.Message ?? exception.Message}";
            return false;
        }
        catch (Exception exception)
        {
            error = $"the multi-fruit loadout setup failed: {exception.Message}";
            return false;
        }

        var fruits = GetGlowfruitItems(player.body);
        if (fruits.Count != MultiGlowfruitCraftFruitCount
            || FindEligibleBiochemOutputContainers(player.body).Count != 0)
        {
            error = $"the host loadout was not exact (fruits={fruits.Count}, "
                + $"eligibleBiochemContainers={FindEligibleBiochemOutputContainers(player.body).Count}).";
            return false;
        }

        multiGlowfruitCraftLoadoutPrepared = true;
        var loadoutMessage =
            "Scenario verified three Glowplant fruits and no existing Biochem output container.";
        logger.LogInfo(loadoutMessage);
        WritePlaybackRunLog(loadoutMessage);
        error = null;
        return true;
    }

    private bool TryPrepareGroundGlowfruitDeletionLoadout(out string error)
    {
        var world = WorldGeneration.world;
        var tutorial = TutorialHandler.main;
        var player = PlayerCamera.main;
        var netType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
            .FirstOrDefault(type => type != null);
        var multiplayerRunning = netType != null && GetStaticBoolean(netType, "IsRunning");
        if (!world || world.generatingWorld || !world.worldExists || !player || !player.body
            || (multiplayerRunning && GetStaticBoolean(netType, "IsRunningSteam")))
        {
            error = "the local tutorial or non-Steam multiplayer session is not ready for the ground-fruit loadout.";
            return false;
        }

        var setupType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType(
                "RealisticLiquidTransfer.DebugLaunchTutorialPatch",
                throwOnError: false))
            .FirstOrDefault(type => type != null);
        var prepareMethod = setupType?.GetMethod(
            "PrepareGroundGlowfruitDeletionLoadout",
            BindingFlags.Static | BindingFlags.NonPublic);
        if (prepareMethod == null)
        {
            error = "the ground-fruit deletion loadout helper is unavailable.";
            return false;
        }

        if (multiplayerRunning && !GetStaticBoolean(netType, "IsHost"))
        {
            groundGlowfruitDeletionLoadoutPrepared = true;
            const string clientMessage =
                "Client is waiting for the host to prepare the shared ground fruit and both Biochem bottles.";
            logger.LogInfo(clientMessage);
            WritePlaybackRunLog(clientMessage);
            error = null;
            return true;
        }

        try
        {
            if (multiplayerRunning)
            {
                if (!tutorial)
                {
                    error = "the host tutorial handler is unavailable for multiplayer loadout setup.";
                    return false;
                }

                var multiplayerPlayerType = netType.Assembly.GetType(
                    "Together.ScavPlayer",
                    throwOnError: false);
                var allPlayersProperty = multiplayerPlayerType?.GetProperty(
                    "AllPlayers",
                    BindingFlags.Public | BindingFlags.Static);
                if (!(allPlayersProperty?.GetValue(null, null) is IEnumerable players))
                {
                    error = "the connected player list is unavailable for multiplayer loadout setup.";
                    return false;
                }

                var preparedCount = 0;
                foreach (var multiplayerPlayer in players)
                {
                    var playerBody = GetMultiplayerPlayerBody(multiplayerPlayerType, multiplayerPlayer);
                    if (!playerBody
                        || prepareMethod.Invoke(
                            null,
                            new object[] { tutorial, playerBody, preparedCount == 0 }) is not bool prepared
                        || !prepared)
                    {
                        error = "the host could not prepare the shared fruit and both player containers.";
                        return false;
                    }

                    preparedCount++;
                }

                if (preparedCount != 2)
                {
                    error = $"expected two multiplayer players for the loadout, found {preparedCount}.";
                    return false;
                }
            }
            else if (prepareMethod.Invoke(
                    null,
                    new object[] { tutorial, player.body, true }) is not bool prepared
                || !prepared)
            {
                error = "the player could not prepare the ground fruit and Biochem container.";
                return false;
            }
        }
        catch (TargetInvocationException exception)
        {
            error = $"the ground-fruit loadout setup failed: "
                + $"{exception.InnerException?.Message ?? exception.Message}";
            return false;
        }
        catch (Exception exception)
        {
            error = $"the ground-fruit loadout setup failed: {exception.Message}";
            return false;
        }

        var groundFruits = GetNearbyGroundGlowfruitItems(player.body);
        var biochem = GetGlowfruitVerificationContainers(player.body)
            .Sum(GetBiochemAmount);
        if (groundFruits.Count != 1
            || GetGlowfruitItems(player.body).Count != 0
            || Mathf.Abs(biochem - 1f) > GlowfruitCraftAmountTolerance)
        {
            error = $"the ground-fruit loadout was not exact "
                + $"(groundFruits={groundFruits.Count}, heldFruits={GetGlowfruitItems(player.body).Count}, "
                + $"Biochem={biochem:F3} ml).";
            return false;
        }

        groundGlowfruitDeletionLoadoutPrepared = true;
        var message = multiplayerRunning
            ? "Scenario host prepared one shared ground Glowplant fruit and 1 mL Biochem for both players."
            : "Scenario verified one ground Glowplant fruit and a container with 1 mL Biochem.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryArmGlowfruitCraftVerification(out string error)
    {
        var player = PlayerCamera.main;
        var body = player ? player.body : null;
        if (!body || IsLiquidTransferMinigameOpen())
        {
            error = "cannot snapshot Glowfruit craft state without a player body outside the minigame.";
            return false;
        }

        var fruits = groundGlowfruitDeletionLoadoutPrepared
            ? GetNearbyGroundGlowfruitItems(body)
            : GetGlowfruitItems(body);
        if (fruits.Count == 0
            || (groundGlowfruitDeletionLoadoutPrepared && fruits.Count != 1)
            || (multiGlowfruitCraftLoadoutPrepared
                && fruits.Count != MultiGlowfruitCraftFruitCount))
        {
            error = $"the Glowfruit verification loadout is invalid (fruits={fruits.Count}).";
            return false;
        }

        if (body.skills != null)
        {
            body.skills.INT = 4;
            body.skills.UpdateExpBoundaries();
        }

        var verification = new GlowfruitCraftVerification
        {
            Body = body,
            InitialBiochem = GetGlowfruitVerificationContainers(body)
                .Sum(container => GetBiochemAmount(container)),
            RequireAllFruitsConsumed = multiGlowfruitCraftLoadoutPrepared,
            RequireNewTempContainer = FindEligibleBiochemOutputContainers(body).Count == 0,
            ExpectDeletedFruitWithoutCraft = groundGlowfruitDeletionLoadoutPrepared,
            RequireNoNewTempContainer = groundGlowfruitDeletionLoadoutPrepared
        };
        verification.InitialFruits.AddRange(fruits);
        verification.InitialTempContainers.AddRange(GetTempContainerItems(body));
        glowfruitCraftVerification = verification;
        logger.LogInfo(
            $"Scenario armed Glowfruit craft assertions: fruits={fruits.Count}, "
            + $"initialBiochem={verification.InitialBiochem:F3} ml, "
            + $"newTempContainerRequired={verification.RequireNewTempContainer}, INT=4.");
        WritePlaybackRunLog(
            $"Armed Glowfruit craft assertions: fruits={fruits.Count}, "
            + $"initialBiochem={verification.InitialBiochem:F3} ml.");
        multiGlowfruitCraftLoadoutPrepared = false;
        groundGlowfruitDeletionLoadoutPrepared = false;
        error = null;
        return true;
    }

    private static bool IsGlowfruitSourceTransformName(string name)
    {
        const string numberedSourcePrefix = "GlowfruitSource";
        return name == "SourceContainer"
            || (name.StartsWith(numberedSourcePrefix, StringComparison.Ordinal)
                && int.TryParse(
                    name.Substring(numberedSourcePrefix.Length),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out _));
    }

    private bool TryCaptureScreen(out string error)
    {
        var captureDirectory = Path.Combine(
            Application.persistentDataPath,
            "InGameTestRecorder",
            "Captures");
        var capturePath = Path.Combine(
            captureDirectory,
            $"{playbackScenario.name}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
        try
        {
            Directory.CreateDirectory(captureDirectory);
            ScreenCapture.CaptureScreenshot(capturePath);
        }
        catch (IOException exception)
        {
            error = $"Could not request screen capture: {exception.Message}";
            return false;
        }
        catch (UnauthorizedAccessException exception)
        {
            error = $"Could not request screen capture: {exception.Message}";
            return false;
        }

        logger.LogInfo(
            $"Scenario requested a screen capture at '{capturePath}'; {DescribeGameState()}");
        error = null;
        return true;
    }

    private bool ApplyEvent(TestInputEvent inputEvent, out string error)
    {
        switch (inputEvent.type)
        {
            case MouseMove:
                playbackMouseX = inputEvent.x;
                playbackMouseY = inputEvent.y;
                return NativeInput.PostMouseMove(
                    playbackWindow,
                    inputEvent.x,
                    inputEvent.y,
                    GetInjectedMouseButtonMask(),
                    out error);
            case MouseDown:
            case MouseUp:
                var isMouseDown = inputEvent.type == MouseDown;
                var buttonMask = GetInjectedMouseButtonMask();
                var buttonFlag = GetMouseButtonMask(inputEvent.button);
                buttonMask = isMouseDown
                    ? buttonMask | buttonFlag
                    : buttonMask & ~buttonFlag;
                if (!NativeInput.PostMouseButton(
                    playbackWindow,
                    inputEvent.button,
                    isMouseDown,
                    buttonMask,
                    playbackMouseX,
                    playbackMouseY,
                    out error))
                {
                    return false;
                }

                if (isMouseDown)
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
                if (!NativeInput.PostKey(
                    playbackWindow,
                    inputEvent.keyCode,
                    inputEvent.type == KeyDown,
                    out error))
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
            case JoinNonSteamClientLateJoin:
                return TryJoinNonSteamClientLateJoin(out error);
            default:
                error = $"Unknown input event type {inputEvent.type}.";
                return false;
        }
    }

    private bool IsPlaybackConditionMet(int conditionType)
    {
        if (conditionType == WaitForBasicTutorial)
        {
            var world = WorldGeneration.world;
            var tutorial = TutorialHandler.main;
            return world
                && world.worldExists
                && !world.generatingWorld
                && PlayerCamera.main
                && tutorial
                && tutorial.activeCourse is BasicCourse;
        }

        if (conditionType == WaitForNonSteamHostGameplay)
        {
            var world = WorldGeneration.world;
            var player = PlayerCamera.main;
            var netType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
                .FirstOrDefault(type => type != null);
            if (!world || world.generatingWorld || !world.worldExists || !player || !player.body || netType == null)
            {
                return false;
            }

            return GetStaticBoolean(netType, "IsRunning")
                && GetStaticBoolean(netType, "IsHost")
                && !GetStaticBoolean(netType, "IsRunningSteam");
        }

        if (conditionType == WaitForNonSteamMultiplayerPair)
        {
            var world = WorldGeneration.world;
            var player = PlayerCamera.main;
            var netType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
                .FirstOrDefault(type => type != null);
            if (!world || world.generatingWorld || !world.worldExists || !player || !player.body || netType == null
                || !GetStaticBoolean(netType, "IsRunning")
                || GetStaticBoolean(netType, "IsRunningSteam"))
            {
                return false;
            }

            var arguments = Environment.GetCommandLineArgs();
            var hostRequested = arguments.Any(argument =>
                string.Equals(argument, "--mp-starthost", StringComparison.OrdinalIgnoreCase));
            var clientRequested = arguments.Any(argument =>
                string.Equals(argument, "--mp-startclient", StringComparison.OrdinalIgnoreCase));
            if (hostRequested == clientRequested || GetStaticBoolean(netType, "IsHost") != hostRequested)
            {
                return false;
            }

            if (clientRequested)
            {
                // The client owns its local body; the host validates the complete roster.
                return true;
            }

            var multiplayerPlayerType = netType.Assembly.GetType("Together.ScavPlayer", throwOnError: false);
            var allPlayersProperty = multiplayerPlayerType?.GetProperty(
                "AllPlayers",
                BindingFlags.Public | BindingFlags.Static);
            if (!(allPlayersProperty?.GetValue(null, null) is IEnumerable players))
            {
                return false;
            }

            var playerCount = 0;
            foreach (var multiplayerPlayer in players)
            {
                if (GetMultiplayerPlayerBody(multiplayerPlayerType, multiplayerPlayer)
                    && ++playerCount >= 2)
                {
                    return true;
                }
            }

            return false;
        }

        if (conditionType == WaitForNonSteamClientLateJoin)
        {
            var netType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
                .FirstOrDefault(type => type != null);
            var lateJoinType = netType?.Assembly.GetType("Together.CharacterSelectWait", throwOnError: false);
            if (netType == null
                || lateJoinType == null
                || !GetStaticBoolean(netType, "IsRunning")
                || GetStaticBoolean(netType, "IsRunningSteam"))
            {
                return false;
            }

            if (GetStaticBoolean(netType, "IsHost"))
            {
                var playerType = netType.Assembly.GetType("Together.ScavPlayer", throwOnError: false);
                var playersField = playerType?.GetField(
                    "ClientIdToPlayerDict",
                    BindingFlags.Public | BindingFlags.Static);
                var minimumPlayers = IsCraftingDisabledScenario() ? 1 : 2;
                return GetStaticBoolean(lateJoinType, "Waiting")
                    && playersField?.GetValue(null) is IDictionary players
                    && players.Count >= minimumPlayers;
            }

            return GetStaticBoolean(lateJoinType, "Waiting")
                || IsNonSteamClientGameplayReady(netType);
        }

        if (conditionType == WaitForGlowfruitCraftLoadout)
        {
            return HasGlowfruitCraftLoadout(PlayerCamera.main ? PlayerCamera.main.body : null);
        }

        if (conditionType == WaitForCerealCraftLoadout)
        {
            var body = PlayerCamera.main ? PlayerCamera.main.body : null;
            if (!HasCerealCraftLoadout(body, cerealCraftIntermediateLoadout))
            {
                return false;
            }

            cerealCraftLoadoutPrepared = true;
            return true;
        }

        if (conditionType == WaitForCerealCraftVerified)
        {
            return IsCerealCraftResultReady();
        }

        if (conditionType == WaitForGroundGlowfruitDeletionLoadout)
        {
            return HasGroundGlowfruitDeletionLoadout(
                PlayerCamera.main ? PlayerCamera.main.body : null);
        }

        if (conditionType == WaitForGroundGlowfruitDeleted)
        {
            return IsGroundGlowfruitDeletionComplete();
        }

        if (conditionType == WaitForBottleCapsTransferLoadout)
        {
            return IsBottleCapsTransferLoadoutReady();
        }

        if (conditionType == WaitForBottleCapsStateChange)
        {
            return IsBottleCapsStateChangeComplete();
        }

        if (conditionType == WaitForInventoryOpen)
        {
            return PlayerCamera.main && PlayerCamera.main.radialOpen;
        }

        if (conditionType == WaitForCraftingOpen)
        {
            return IsCerealCraftClientObserver()
                || (PlayerCamera.main
                && PlayerCamera.main.craftingPanel
                && PlayerCamera.main.craftingPanel.activeSelf);
        }

        if (conditionType == WaitForLiquidTransferMinigameClosed)
        {
            return !MinigameBase.main
                || !MinigameBase.main.currentMinigame
                || !MinigameBase.main.spawnedMiniGame;
        }

        if (conditionType == WaitForGlowfruitCraftVerified)
        {
            return IsGlowfruitCraftVerificationComplete();
        }

        return conditionType == WaitForLiquidTransferMinigame
            && (IsCerealCraftClientObserver() || IsLiquidTransferMinigameOpen());
    }

    private static bool IsLiquidTransferMinigameOpen() =>
        MinigameBase.main
        && MinigameBase.main.currentMinigame
        && string.Equals(
            MinigameBase.main.currentMinigame.GetType().Name,
            LiquidTransferMinigameTypeName,
            StringComparison.Ordinal);

    private static bool IsNonSteamClientGameplayReady(Type netType)
    {
        var world = WorldGeneration.world;
        var player = PlayerCamera.main;
        return !GetStaticBoolean(netType, "IsHost")
            && world
            && world.worldExists
            && !world.generatingWorld
            && player
            && player.body;
    }

    private static Body GetMultiplayerPlayerBody(Type playerType, object multiplayerPlayer)
    {
        if (playerType == null || multiplayerPlayer == null)
        {
            return null;
        }

        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.Public
            | System.Reflection.BindingFlags.NonPublic;
        var bodyField = playerType.GetField("body", flags);
        if (bodyField?.GetValue(multiplayerPlayer) is Body fieldBody)
        {
            return fieldBody;
        }

        var bodyProperty = playerType.GetProperty("body", flags);
        return bodyProperty?.GetValue(multiplayerPlayer, null) as Body;
    }

    private static bool HasGlowfruitCraftLoadout(Body body)
    {
        if (!body || body.slots == null)
        {
            return false;
        }

        var fruitCount = 0;
        var biochemBottleCount = 0;
        for (var index = 0; index < body.slots.Length; index++)
        {
            var item = body.GetItem(index);
            if (!item)
            {
                continue;
            }

            if (string.Equals(item.id, "glowplantfruit", StringComparison.Ordinal))
            {
                fruitCount++;
            }
            else if (string.Equals(item.id, "waterbottle", StringComparison.Ordinal))
            {
                var container = item.GetComponent<WaterContainerItem>();
                if (container
                    && Mathf.Abs(container.CurrentTotal - 10f) <= 0.001f
                    && Mathf.Abs(container.AmountOf("biochem") - 10f) <= 0.001f)
                {
                    biochemBottleCount++;
                }
            }
        }

        return fruitCount == 1 && biochemBottleCount == 1;
    }

    private bool TryPrepareBottleCapsTransferLoadout(out string error)
    {
        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        if (!body)
        {
            error = "the player body is unavailable for the bottle-cap liquid-transfer test.";
            return false;
        }

        var netType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
            .FirstOrDefault(type => type != null);
        var multiplayerRunning = netType != null && GetStaticBoolean(netType, "IsRunning");
        if (multiplayerRunning && GetStaticBoolean(netType, "IsRunningSteam"))
        {
            error = "the bottle-cap host/client scenario requires a non-Steam Together session.";
            return false;
        }

        if (!TryGetBottleCapsModSettings(out var modActive, out var autoSealNewContainers, out error))
        {
            return false;
        }

        if (!modActive || !autoSealNewContainers)
        {
            error = $"Bottles Now With Caps must be active with AutoSealNewContainers enabled "
                + $"(active={modActive}, autoSealNewContainers={autoSealNewContainers}).";
            return false;
        }

        if (multiplayerRunning && !GetStaticBoolean(netType, "IsHost"))
        {
            bottleCapsTransferLoadoutPrepared = true;
            const string clientMessage =
                "Client is waiting for the host to prepare synchronized bottle-cap test containers.";
            logger.LogInfo(clientMessage);
            WritePlaybackRunLog(clientMessage);
            error = null;
            return true;
        }

        if (multiplayerRunning)
        {
            var tutorial = TutorialHandler.main;
            var setupType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType(
                    "RealisticLiquidTransfer.DebugLaunchTutorialPatch",
                    throwOnError: false))
                .FirstOrDefault(type => type != null);
            var prepareMethod = setupType?.GetMethod(
                "PrepareGlowfruitCraftLoadout",
                BindingFlags.Static | BindingFlags.NonPublic);
            if (!tutorial || prepareMethod == null)
            {
                error = "the host tutorial loadout helper is unavailable for bottle-cap test setup.";
                return false;
            }

            var playerType = netType.Assembly.GetType("Together.ScavPlayer", throwOnError: false);
            var playersProperty = playerType?.GetProperty(
                "AllPlayers",
                BindingFlags.Public | BindingFlags.Static);
            if (!(playersProperty?.GetValue(null, null) is IEnumerable players))
            {
                error = "the host could not read Together's player list for bottle-cap test setup.";
                return false;
            }

            var preparedCount = 0;
            foreach (var multiplayerPlayer in players)
            {
                var playerBody = GetMultiplayerPlayerBody(playerType, multiplayerPlayer);
                if (!playerBody)
                {
                    error = "a connected player body is unavailable for bottle-cap test setup.";
                    return false;
                }

                try
                {
                    if (prepareMethod.Invoke(null, new object[] { tutorial, playerBody }) is not bool prepared
                        || !prepared)
                    {
                        error = "the host could not prepare the standard liquid-transfer loadout for every player.";
                        return false;
                    }
                }
                catch (TargetInvocationException exception)
                {
                    error = $"the host's multiplayer bottle-cap loadout setup failed: "
                        + $"{exception.InnerException?.Message ?? exception.Message}";
                    return false;
                }
                catch (Exception exception)
                {
                    error = $"the host's multiplayer bottle-cap loadout setup failed: {exception.Message}";
                    return false;
                }

                if (!TryAddBottleCapsContainersToBody(playerBody, out error))
                {
                    return false;
                }

                preparedCount++;
            }

            if (preparedCount != 2)
            {
                error = $"the bottle-cap multiplayer loadout expected two players, found {preparedCount}.";
                return false;
            }

            bottleCapsTransferLoadoutPrepared = true;
            if (!TryBindBottleCapsTransferContainers(body))
            {
                error = "the host could not bind its synchronized bottle-cap test containers.";
                return false;
            }

            var hostMessage =
                $"Host prepared sealed bottle-cap test containers for both players ({preparedCount} players).";
            logger.LogInfo(hostMessage);
            WritePlaybackRunLog(hostMessage);
            error = null;
            return true;
        }

        if (!TryAddBottleCapsContainersToBody(body, out error))
        {
            return false;
        }

        bottleCapsTransferLoadoutPrepared = true;
        if (!TryBindBottleCapsTransferContainers(body))
        {
            error = "the local player could not bind the bottle-cap test containers.";
            return false;
        }

        var message = "Prepared two 10 mL Biochem sources and an empty canteen for the bottle-cap transfer lifecycle.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryAssertBottleCapsMultiplayerReady(out string error)
    {
        if (!TryGetBottleCapsModSettings(out var modActive, out var autoSealNewContainers, out error))
        {
            return false;
        }

        var capsAssembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(candidate => string.Equals(
                candidate.GetName().Name,
                "BottlesNowWithCaps",
                StringComparison.Ordinal));
        var pluginType = capsAssembly?.GetType("BottlesNowWithCaps.Plugin", throwOnError: false);
        var flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var togetherProperty = pluginType?.GetProperty("Together", flags);
        string togetherStatus;
        try
        {
            var togetherIntegration = togetherProperty?.GetValue(null, null);
            var statusField = togetherIntegration?.GetType().GetField(
                "status",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            togetherStatus = statusField?.GetValue(togetherIntegration)?.ToString();
        }
        catch (Exception exception)
        {
            error = $"could not read Bottles Now With Caps Together status: {exception.Message}";
            return false;
        }

        if (string.IsNullOrEmpty(togetherStatus))
        {
            error = "Bottles Now With Caps does not expose the expected Together integration status.";
            return false;
        }

        if (!string.Equals(togetherStatus, "Ready", StringComparison.Ordinal))
        {
            error = $"Bottles Now With Caps Together synchronization is unavailable (status={togetherStatus}); "
                + "verify that all peers use Together 5.5.4-5.5.6.";
            return false;
        }

        if (!modActive || !autoSealNewContainers)
        {
            error = "Bottles Now With Caps multiplayer integration is inactive or auto-sealing is disabled "
                + $"(active={modActive}, autoSealNewContainers={autoSealNewContainers}); "
                + "verify that all peers use a Together version supported by the installed Caps mod.";
            return false;
        }

        const string message =
            "Verified Bottles Now With Caps multiplayer integration is active with auto-sealing enabled.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryAddBottleCapsContainersToBody(Body body, out string error)
    {
        foreach (var fruit in GetGlowfruitItems(body))
        {
            body.DropItem(fruit);
        }

        var sourceMatches = body.GetAllItemsThorough()
            .Where(item => item
                && string.Equals(item.id, "waterbottle", StringComparison.Ordinal)
                && item.TryGetComponent<WaterContainerItem>(out var container)
                && Mathf.Abs(container.CurrentTotal - 10f) <= 0.001f
                && Mathf.Abs(container.AmountOf("biochem") - 10f) <= 0.001f)
            .Select(item => item.GetComponent<WaterContainerItem>())
            .ToList();
        if (sourceMatches.Count != 1)
        {
            error = $"expected one 10 mL Biochem waterbottle before creating the test loadout, found {sourceMatches.Count}.";
            return false;
        }

        if (!TryCreateBottleCapsTestContainer(
                body,
                "waterbottle",
                10f,
                out _,
                out error)
            || !TryCreateBottleCapsTestContainer(
                body,
                "canteen",
                0f,
                out _,
                out error))
        {
            return false;
        }

        return true;
    }

    private bool TryBindBottleCapsTransferContainers(Body body)
    {
        var containers = body ? body.GetAllItemsThorough()
            .Where(item => item && item.TryGetComponent<WaterContainerItem>(out _))
            .ToList() : new List<Item>();
        var sources = containers
            .Where(item => string.Equals(item.id, "waterbottle", StringComparison.Ordinal)
                && item.TryGetComponent<WaterContainerItem>(out var container)
                && Mathf.Abs(container.CurrentTotal - 10f) <= 0.001f
                && Mathf.Abs(container.AmountOf("biochem") - 10f) <= 0.001f)
            .Select(item => item.GetComponent<WaterContainerItem>())
            .ToList();
        var receivers = containers
            .Where(item => string.Equals(item.id, "canteen", StringComparison.Ordinal)
                && item.TryGetComponent<WaterContainerItem>(out var container)
                && Mathf.Abs(container.CurrentTotal) <= 0.001f)
            .Select(item => item.GetComponent<WaterContainerItem>())
            .ToList();
        if (sources.Count != 2 || receivers.Count != 1)
        {
            return false;
        }

        bottleCapsTransferSourceOne = sources[0];
        bottleCapsTransferSourceTwo = sources[1];
        bottleCapsTransferReceiver = receivers[0];
        return true;
    }

    private static bool TryCreateBottleCapsTestContainer(
        Body body,
        string itemId,
        float biochemAmount,
        out WaterContainerItem container,
        out string error)
    {
        container = null;
        var prefab = Resources.Load<GameObject>(itemId);
        if (!prefab)
        {
            error = $"the game's '{itemId}' prefab is unavailable for the bottle-cap test.";
            return false;
        }

        var instance = UnityEngine.Object.Instantiate(
            prefab,
            body.transform.position,
            Quaternion.identity);
        var item = instance.GetComponent<Item>();
        container = instance.GetComponent<WaterContainerItem>();
        if (!item || !container)
        {
            UnityEngine.Object.Destroy(instance);
            container = null;
            error = $"the game's '{itemId}' prefab is missing its item or liquid-container component.";
            return false;
        }

        container.DrainAll();
        if (biochemAmount > 0f
            && Mathf.Abs(container.AddLiquid("biochem", biochemAmount) - biochemAmount) > 0.001f)
        {
            UnityEngine.Object.Destroy(instance);
            container = null;
            error = $"the new '{itemId}' could not hold {biochemAmount:F3} mL of Biochem.";
            return false;
        }

        var slotIndex = body.FirstEmptySlot();
        if (!slotIndex.HasValue)
        {
            UnityEngine.Object.Destroy(instance);
            container = null;
            error = $"the player inventory has no slot for the bottle-cap test's '{itemId}'.";
            return false;
        }

        body.PickUpItem(item, slotIndex.Value, force: true);
        if (body.GetItem(slotIndex.Value) != item)
        {
            UnityEngine.Object.Destroy(instance);
            container = null;
            error = $"the new '{itemId}' could not be added to the player inventory.";
            return false;
        }

        error = null;
        return true;
    }

    private bool IsBottleCapsTransferLoadoutReady()
    {
        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        if (!bottleCapsTransferLoadoutPrepared || !body)
        {
            return false;
        }

        if ((!bottleCapsTransferSourceOne
                || !bottleCapsTransferSourceTwo
                || !bottleCapsTransferReceiver)
            && !TryBindBottleCapsTransferContainers(body))
        {
            return false;
        }

        if (!TryGetBottleCapsModSettings(out var modActive, out var autoSealNewContainers, out _)
            || !modActive
            || !autoSealNewContainers)
        {
            return false;
        }

        return IsBottleCapSealed(bottleCapsTransferSourceOne)
            && IsBottleCapSealed(bottleCapsTransferSourceTwo)
            && IsBottleCapSealed(bottleCapsTransferReceiver)
            && Mathf.Abs(bottleCapsTransferSourceOne.CurrentTotal - 10f) <= 0.001f
            && Mathf.Abs(bottleCapsTransferSourceOne.AmountOf("biochem") - 10f) <= 0.001f
            && Mathf.Abs(bottleCapsTransferSourceTwo.CurrentTotal - 10f) <= 0.001f
            && Mathf.Abs(bottleCapsTransferSourceTwo.AmountOf("biochem") - 10f) <= 0.001f
            && Mathf.Abs(bottleCapsTransferReceiver.CurrentTotal) <= 0.001f;
    }

    private bool IsBottleCapsStateChangeComplete()
    {
        var container = bottleCapsExpectedStateContainer;
        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        if (!container || !body
            || IsBottleCapSealed(container) != bottleCapsExpectedSealed
            || GetBottleCapCount(body) != bottleCapsExpectedCapCount)
        {
            return false;
        }

        bottleCapsExpectedStateContainer = null;
        return true;
    }

    private static bool TryGetBottleCapsModSettings(
        out bool active,
        out bool autoSealNewContainers,
        out string error)
    {
        active = false;
        autoSealNewContainers = false;
        var assembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(candidate => string.Equals(
                candidate.GetName().Name,
                "BottlesNowWithCaps",
                StringComparison.Ordinal));
        var pluginType = assembly?.GetType("BottlesNowWithCaps.Plugin", throwOnError: false);
        var flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var activeProperty = pluginType?.GetProperty("Active", flags);
        var autoSealProperty = pluginType?.GetProperty("AutoSealNewContainers", flags);
        if (activeProperty == null || autoSealProperty == null)
        {
            error = "Bottles Now With Caps is not loaded with its expected runtime API.";
            return false;
        }

        try
        {
            active = (bool)activeProperty.GetValue(null, null);
            autoSealNewContainers = (bool)autoSealProperty.GetValue(null, null);
        }
        catch (Exception exception)
        {
            error = $"could not read Bottles Now With Caps runtime settings: {exception.Message}";
            return false;
        }

        error = null;
        return true;
    }

    private static bool IsBottleCapSealed(WaterContainerItem container)
    {
        if (!container)
        {
            return false;
        }

        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var assembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(candidate => string.Equals(
                candidate.GetName().Name,
                "BottlesNowWithCaps",
                StringComparison.Ordinal));
        var operationsType = assembly?.GetType("BottlesNowWithCaps.BottleOperations", throwOnError: false);
        var isSealed = operationsType?.GetMethod(
            "IsSealed",
            flags,
            null,
            new[] { typeof(Item) },
            null);
        var item = container.GetComponent<Item>();
        return item && isSealed?.Invoke(null, new object[] { item }) is bool result && result;
    }

    private bool TryUnsealBottleCapsContainer(
        WaterContainerItem container,
        string label,
        out string error)
    {
        var player = PlayerCamera.main;
        if (!player
            || !container
            || !bottleCapsTransferLoadoutPrepared
            || !IsBottleCapSealed(container))
        {
            error = $"the {label} is unavailable or not sealed before the cap-removal interaction.";
            return false;
        }

        var beforeCapCount = GetBottleCapCount(player.body);
        var item = container.GetComponent<Item>();
        var method = typeof(PlayerCamera).GetMethod(
            "TryPerformRadialAction",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            new[] { typeof(RaycastResult) },
            null);
        if (!item || method == null || !player.radialMenu || !player.radialCircle)
        {
            error = "the game's radial cap-removal action is unavailable.";
            return false;
        }

        var originalDragItem = player.dragItem;
        var originalRadialOpen = player.radialOpen;
        var originalRadialMenuActive = player.radialMenu.gameObject.activeSelf;
        var originalRadialMenuScale = player.radialMenu.localScale;
        var originalRadialCirclePosition = player.radialCircle.transform.position;
        try
        {
            player.dragItem = item;
            player.radialOpen = true;
            player.radialMenu.gameObject.SetActive(true);
            player.radialMenu.localScale = Vector3.one;
            player.radialCircle.transform.position = Input.mousePosition;
            var radialCenter = GameObject.FindGameObjectWithTag("RadialCenter");
            if (!radialCenter)
            {
                error = "the game's radial center was unavailable after opening the inventory menu.";
                return false;
            }

            var hit = new RaycastResult { gameObject = radialCenter };
            if (!(method.Invoke(player, new object[] { hit }) is bool handled) || !handled)
            {
                error = $"the game's radial action did not handle removing the {label} cap.";
                return false;
            }
        }
        catch (TargetInvocationException exception)
        {
            error = $"the game's radial cap-removal action failed: "
                + $"{exception.InnerException?.Message ?? exception.Message}";
            return false;
        }
        catch (Exception exception)
        {
            error = $"the game's radial cap-removal action failed: {exception.Message}";
            return false;
        }
        finally
        {
            player.dragItem = originalDragItem;
            player.radialOpen = originalRadialOpen;
            player.radialMenu.localScale = originalRadialMenuScale;
            player.radialMenu.gameObject.SetActive(originalRadialMenuActive);
            player.radialCircle.transform.position = originalRadialCirclePosition;
        }

        if (IsBottleCapsNetworkClient())
        {
            QueueBottleCapsStateWait(
                container,
                sealedAfterAction: false,
                expectedCapCount: beforeCapCount + 1);
            logger.LogInfo($"Requested host-authoritative removal of the {label} cap.");
            error = null;
            return true;
        }

        var afterCapCount = GetBottleCapCount(player.body);
        if (IsBottleCapSealed(container) || afterCapCount != beforeCapCount + 1)
        {
            error = $"removing the {label} cap did not open the container and add exactly one cap "
                + $"(sealed={IsBottleCapSealed(container)}, caps={beforeCapCount}->{afterCapCount}).";
            return false;
        }

        QueueBottleCapsStateWait(
            container,
            sealedAfterAction: false,
            expectedCapCount: afterCapCount);
        var message = $"Bottle-cap interaction opened the {label} and added one inventory cap.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private static int GetBottleCapCount(Body body)
    {
        return body
            ? body.GetAllItemsThorough().Count(item => item
                && string.Equals(item.id, "bnwc_bottlecap", StringComparison.Ordinal))
            : 0;
    }

    private bool TryApplyBottleCapToReceiver(out string error)
    {
        var player = PlayerCamera.main;
        var receiver = bottleCapsTransferReceiver;
        if (!player || !receiver || IsBottleCapSealed(receiver))
        {
            error = "the receiver is unavailable or already capped.";
            return false;
        }

        var cap = player.body.GetAllItemsThorough()
            .FirstOrDefault(item => item
                && string.Equals(item.id, "bnwc_bottlecap", StringComparison.Ordinal));
        var beforeCapCount = GetBottleCapCount(player.body);
        var receiverItem = receiver.GetComponent<Item>();
        var method = typeof(PlayerCamera).GetMethod(
            "TryPerformInventoryAction",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            new[] { typeof(RaycastResult), typeof(List<RaycastResult>) },
            null);
        if (!cap || !receiverItem || method == null || !player.radialMenu)
        {
            error = "the game's inventory cap-install action or its receiver slot is unavailable.";
            return false;
        }

        var originalDragItem = player.dragItem;
        var originalRadialOpen = player.radialOpen;
        var originalRadialMenuActive = player.radialMenu.gameObject.activeSelf;
        var originalRadialMenuScale = player.radialMenu.localScale;
        var originalRadialMenuPosition = player.radialMenu.position;
        try
        {
            player.dragItem = cap;
            player.radialOpen = true;
            player.radialMenu.gameObject.SetActive(true);
            player.radialMenu.localScale = Vector3.one;
            var radialMenuPosition = player.radialMenu.position;
            radialMenuPosition.x = Input.mousePosition.x - 200f * PlayerCamera.uiScale;
            radialMenuPosition.y = Input.mousePosition.y;
            player.radialMenu.position = radialMenuPosition;
            var inventoryButton = UnityEngine.Object.FindObjectsOfType<InvButton>()
                .FirstOrDefault(button => button
                    && button.isBody
                    && button.GetItem() == receiverItem);
            if (!inventoryButton)
            {
                error = "the receiver's inventory slot did not appear when the inventory was opened.";
                return false;
            }

            var hit = new RaycastResult { gameObject = inventoryButton.gameObject };
            var casts = new List<RaycastResult> { hit };
            if (!(method.Invoke(player, new object[] { hit, casts }) is bool handled) || !handled)
            {
                error = "the game's inventory action did not handle installing the bottle cap.";
                return false;
            }
        }
        catch (TargetInvocationException exception)
        {
            error = $"the game's inventory cap-install action failed: "
                + $"{exception.InnerException?.Message ?? exception.Message}";
            return false;
        }
        catch (Exception exception)
        {
            error = $"the game's inventory cap-install action failed: {exception.Message}";
            return false;
        }
        finally
        {
            player.dragItem = originalDragItem;
            player.radialOpen = originalRadialOpen;
            player.radialMenu.localScale = originalRadialMenuScale;
            player.radialMenu.position = originalRadialMenuPosition;
            player.radialMenu.gameObject.SetActive(originalRadialMenuActive);
        }

        if (IsBottleCapsNetworkClient())
        {
            QueueBottleCapsStateWait(
                receiver,
                sealedAfterAction: true,
                expectedCapCount: beforeCapCount - 1);
            logger.LogInfo("Requested host-authoritative installation of the receiver cap.");
            error = null;
            return true;
        }

        if (!IsBottleCapSealed(receiver))
        {
            error = "the inventory cap-install action did not seal the receiving canteen.";
            return false;
        }

        QueueBottleCapsStateWait(
            receiver,
            sealedAfterAction: true,
            expectedCapCount: GetBottleCapCount(player.body));
        logger.LogInfo("Bottle-cap inventory interaction resealed the receiving canteen.");
        WritePlaybackRunLog("Resealed receiving canteen with a detached inventory cap.");
        error = null;
        return true;
    }

    private bool IsBottleCapsNetworkClient()
    {
        var netType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
            .FirstOrDefault(type => type != null);
        return netType != null
            && GetStaticBoolean(netType, "IsRunning")
            && !GetStaticBoolean(netType, "IsHost");
    }

    private void QueueBottleCapsStateWait(
        WaterContainerItem container,
        bool sealedAfterAction,
        int expectedCapCount)
    {
        bottleCapsExpectedStateContainer = container;
        bottleCapsExpectedSealed = sealedAfterAction;
        bottleCapsExpectedCapCount = expectedCapCount;
    }

    private bool TryAssertBottleCapsTransferBlocked(
        WaterContainerItem source,
        WaterContainerItem receiver,
        string label,
        out string error)
    {
        var player = PlayerCamera.main;
        var sourceItem = source ? source.GetComponent<Item>() : null;
        var receiverItem = receiver ? receiver.GetComponent<Item>() : null;
        if (!player || !player.body || !source || !receiver || !sourceItem || !receiverItem)
        {
            error = $"the {label} transfer endpoints are unavailable.";
            return false;
        }

        var sourceSealed = IsBottleCapSealed(source);
        var receiverSealed = IsBottleCapSealed(receiver);
        if ((label == "sealed source" && (!sourceSealed || receiverSealed))
            || (label == "sealed receiver" && (sourceSealed || !receiverSealed)))
        {
            error = $"the {label} test requires only the named endpoint to be sealed "
                + $"(sourceSealed={sourceSealed}, receiverSealed={receiverSealed}).";
            return false;
        }

        if (IsAnyLiquidTransferOpen())
        {
            error = "a liquid-transfer UI was already open before the blocked-transfer check.";
            return false;
        }

        var sourceAmount = source.CurrentTotal;
        var receiverAmount = receiver.CurrentTotal;
        try
        {
            player.body.CombineItems(receiverItem, sourceItem);
        }
        catch (Exception exception)
        {
            error = $"the game could not attempt the {label} liquid transfer: {exception.Message}";
            return false;
        }

        if (IsAnyLiquidTransferOpen()
            || Mathf.Abs(source.CurrentTotal - sourceAmount) > GlowfruitCraftAmountTolerance
            || Mathf.Abs(receiver.CurrentTotal - receiverAmount) > GlowfruitCraftAmountTolerance)
        {
            error = $"the cap did not block the {label} transfer without changing liquid "
                + $"(transferOpen={IsAnyLiquidTransferOpen()}, source={source.CurrentTotal:F3}/"
                + $"{sourceAmount:F3} mL, receiver={receiver.CurrentTotal:F3}/{receiverAmount:F3} mL).";
            return false;
        }

        var message = $"Verified the cap blocked transfer with only the {label} capped; liquid amounts were unchanged.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryStartBottleCapsTransfer(
        WaterContainerItem source,
        WaterContainerItem receiver,
        string label,
        out string error)
    {
        var player = PlayerCamera.main;
        var sourceItem = source ? source.GetComponent<Item>() : null;
        var receiverItem = receiver ? receiver.GetComponent<Item>() : null;
        if (!player || !player.body || !source || !receiver || !sourceItem || !receiverItem
            || IsBottleCapSealed(source) || IsBottleCapSealed(receiver))
        {
            error = $"the {label} transfer requires two available, uncapped containers.";
            return false;
        }

        if (IsAnyLiquidTransferOpen())
        {
            error = "a liquid-transfer UI was already open before the successful transfer.";
            return false;
        }

        liquidDrainTestSource = source;
        liquidDrainTestReceiver = receiver;
        liquidDrainTestInitialSourceAmount = source.CurrentTotal;
        liquidDrainTestInitialSourceBiochem = source.AmountOf("biochem");
        liquidDrainTestInitialReceiverAmount = receiver.CurrentTotal;
        liquidDrainTestInitialReceiverBiochem = receiver.AmountOf("biochem");
        liquidDrainTestExpectedTotal = source.CurrentTotal + receiver.CurrentTotal;
        try
        {
            player.body.CombineItems(receiverItem, sourceItem);
        }
        catch (Exception exception)
        {
            error = $"the game could not start the {label} liquid transfer: {exception.Message}";
            return false;
        }

        if (!IsLiquidTransferMinigameOpen())
        {
            error = $"the uncapped {label} container pair did not open the liquid-transfer minigame "
                + $"(transferUiOpen={IsAnyLiquidTransferOpen()}).";
            return false;
        }

        var message = $"Started {label} liquid transfer through the game's container-combine action "
            + $"(source={source.CurrentTotal:F3} mL, receiver={receiver.CurrentTotal:F3} mL).";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryVerifyBottleCapsTransfer(out string error)
    {
        var sourceOne = bottleCapsTransferSourceOne;
        var sourceTwo = bottleCapsTransferSourceTwo;
        var receiver = bottleCapsTransferReceiver;
        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        if (!sourceOne || !sourceTwo || !receiver || !body || IsAnyLiquidTransferOpen())
        {
            error = "the final bottle-cap transfer state is incomplete or a transfer UI remains open.";
            return false;
        }

        var totalBiochem = sourceOne.AmountOf("biochem")
            + sourceTwo.AmountOf("biochem")
            + receiver.AmountOf("biochem");
        var totalLiquid = sourceOne.CurrentTotal + sourceTwo.CurrentTotal + receiver.CurrentTotal;
        var caps = GetBottleCapCount(body);
        if (sourceOne.CurrentTotal > LiquidTransferLossTolerance
            || sourceOne.AmountOf("biochem") > LiquidTransferLossTolerance
            || sourceTwo.CurrentTotal > LiquidTransferLossTolerance
            || sourceTwo.AmountOf("biochem") > LiquidTransferLossTolerance
            || receiver.CurrentTotal < 20f - 2f * LiquidTransferLossTolerance
            || receiver.AmountOf("biochem") < 20f - 2f * LiquidTransferLossTolerance
            || totalLiquid < 20f - 2f * LiquidTransferLossTolerance
            || totalLiquid > 20f + GlowfruitCraftAmountTolerance
            || totalBiochem < 20f - 2f * LiquidTransferLossTolerance
            || totalBiochem > 20f + GlowfruitCraftAmountTolerance
            || !IsBottleCapSealed(receiver)
            || IsBottleCapSealed(sourceOne)
            || IsBottleCapSealed(sourceTwo)
            || caps != 2)
        {
            error = $"bottle-cap transfer lifecycle did not reconcile "
                + $"(sourceOne={sourceOne.CurrentTotal:F3}, sourceTwo={sourceTwo.CurrentTotal:F3}, "
                + $"receiver={receiver.CurrentTotal:F3}, Biochem={totalBiochem:F3}/20.000 mL, "
                + $"inventoryCaps={caps}, receiverSealed={IsBottleCapSealed(receiver)}, "
                + $"sourcesOpen={!IsBottleCapSealed(sourceOne) && !IsBottleCapSealed(sourceTwo)}).";
            return false;
        }

        var message = $"Verified capped-container liquid transfer lifecycle: "
            + $"sourceOne={sourceOne.CurrentTotal:F3} mL, sourceTwo={sourceTwo.CurrentTotal:F3} mL, "
            + $"receiver={receiver.CurrentTotal:F3} mL, conserved={totalLiquid:F3}/20.000 mL "
            + $"(up to {2f * LiquidTransferLossTolerance:F3} mL loss), "
            + $"receiver sealed, remaining caps={caps}.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private static bool IsAnyLiquidTransferOpen()
    {
        return IsLiquidTransferMinigameOpen()
            || UnityEngine.Object.FindObjectOfType<LiquidTransfer>();
    }

    private bool TryFillBiochemContainerNearlyFull(
        out WaterContainerItem source,
        out string error)
    {
        source = null;
        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        if (!body)
        {
            error = "the player body is unavailable for the nearly-full-container test.";
            return false;
        }

        var sourceMatches = body.GetAllItemsThorough()
            .Where(item => item
                && string.Equals(item.id, "waterbottle", StringComparison.Ordinal)
                && item.TryGetComponent<WaterContainerItem>(out _))
            .Select(item => item.GetComponent<WaterContainerItem>())
            .Where(container => container.AmountOf("biochem") > 0f)
            .ToList();
        if (sourceMatches.Count != 1)
        {
            error = $"expected one Biochem waterbottle for the nearly-full test, found {sourceMatches.Count}.";
            return false;
        }

        source = sourceMatches[0];
        if (source.Capacity <= 10f)
        {
            error = $"the Biochem waterbottle capacity is too small to fill nearly full ({source.Capacity:F3} mL).";
            source = null;
            return false;
        }

        var targetAmount = source.Capacity - 10f;
        source.DrainAll();
        var accepted = source.AddLiquid("biochem", targetAmount);
        if (Mathf.Abs(accepted - targetAmount) > 0.001f
            || Mathf.Abs(source.CurrentTotal - targetAmount) > 0.001f)
        {
            error = $"the Biochem waterbottle accepted {accepted:F3}/{targetAmount:F3} mL.";
            source = null;
            return false;
        }

        var fillPercent = 100f * source.CurrentTotal / source.Capacity;
        var message = $"Prepared nearly-full Biochem waterbottle: "
            + $"{source.CurrentTotal:F3}/{source.Capacity:F3} mL ({fillPercent:F1}%).";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryPrepareLocalGlowfruitCraftLoadout(out string error)
    {
        var world = WorldGeneration.world;
        var tutorial = TutorialHandler.main;
        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        if (!world || world.generatingWorld || !world.worldExists || !tutorial || !body)
        {
            error = "the local tutorial is not ready for Glowfruit loadout setup.";
            return false;
        }

        var netType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
            .FirstOrDefault(type => type != null);
        if (netType != null && GetStaticBoolean(netType, "IsRunning"))
        {
            error = "the local Glowfruit loadout action cannot run during multiplayer.";
            return false;
        }

        var setupType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType(
                "RealisticLiquidTransfer.DebugLaunchTutorialPatch",
                throwOnError: false))
            .FirstOrDefault(type => type != null);
        var prepareMethod = setupType?.GetMethod(
            "PrepareGlowfruitCraftLoadout",
            BindingFlags.Static | BindingFlags.NonPublic);
        if (prepareMethod == null)
        {
            error = "the debug Glowfruit loadout helper is unavailable.";
            return false;
        }

        try
        {
            if (prepareMethod.Invoke(null, new object[] { tutorial, body }) is not bool prepared
                || !prepared)
            {
                error = "the local player could not prepare a Glowfruit and Biochem loadout.";
                return false;
            }
        }
        catch (TargetInvocationException exception)
        {
            error = $"the local Glowfruit loadout setup failed: "
                + $"{exception.InnerException?.Message ?? exception.Message}";
            return false;
        }
        catch (Exception exception)
        {
            error = $"the local Glowfruit loadout setup failed: {exception.Message}";
            return false;
        }

        var biochemContainers = GetGlowfruitVerificationContainers(body)
            .Where(container => container.AmountOf("biochem") > 0f)
            .ToList();
        if (GetGlowfruitItems(body).Count == 0
            || biochemContainers.Count != 1
            || Mathf.Abs(biochemContainers[0].AmountOf("biochem") - 10f) > 0.001f)
        {
            error = "the local Glowfruit setup did not produce a fruit and exactly 10 mL of Biochem.";
            return false;
        }

        var message = "Scenario prepared one local Glowplant fruit and a 10 mL Biochem waterbottle.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryCloseLiquidTransferMinigameWithoutFinishing(out string error)
    {
        var manager = MinigameBase.main;
        if (!manager
            || !manager.currentMinigame
            || !string.Equals(
                manager.currentMinigame.GetType().Name,
                LiquidTransferMinigameTypeName,
                StringComparison.Ordinal))
        {
            error = "the active liquid-transfer minigame is unavailable to close.";
            return false;
        }

        manager.EndMinigame();
        if (manager.currentMinigame)
        {
            error = "the active liquid-transfer minigame did not close.";
            return false;
        }

        const string message = "Scenario closed the liquid-transfer minigame without finishing or committing it.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryStartNearFullContainerTransfer(out string error)
    {
        if (!TryFillBiochemContainerNearlyFull(out var source, out error))
        {
            return false;
        }

        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        var receiver = body.GetAllItemsThorough()
            .Where(item => item
                && item.TryGetComponent<WaterContainerItem>(out _))
            .Select(item => item.GetComponent<WaterContainerItem>())
            .FirstOrDefault(container => !ReferenceEquals(container, source)
                && Mathf.Abs(container.CurrentTotal) <= 0.001f);
        if (!receiver && !TryCreateInventoryCanteen(body, out receiver, out error))
        {
            return false;
        }

        var player = PlayerCamera.main;
        if (!player)
        {
            error = "the player camera is unavailable to start the nearly-full container transfer.";
            return false;
        }

        try
        {
            player.StartLiquidTransfer(receiver, source);
        }
        catch (Exception exception)
        {
            error = $"the game could not start the nearly-full container transfer: {exception.Message}";
            return false;
        }

        var message = $"Started container transfer with {source.CurrentTotal:F3}/{source.Capacity:F3} mL "
            + $"Biochem in the source and {receiver.CurrentTotal:F3} mL in the receiver.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryStartSpecialContainerTransfer(int actionType, out string error)
    {
        string sourceId;
        string liquidId;
        float sourceAmount;
        string receiverId;
        bool includeFunnel;
        switch (actionType)
        {
            case StartMinibarrelSourceTransfer:
                sourceId = "minibarrel";
                liquidId = "water";
                sourceAmount = 1000f;
                receiverId = "canteen";
                includeFunnel = false;
                break;
            case StartFunnelTransfer:
                sourceId = "waterbottle";
                liquidId = "biochem";
                sourceAmount = 490f;
                receiverId = "canteen";
                includeFunnel = true;
                break;
            case StartSodaCanTransfer:
                sourceId = "sodacan";
                liquidId = "soda";
                sourceAmount = 245f;
                receiverId = "sodacan";
                includeFunnel = false;
                break;
            default:
                error = $"unsupported special container transfer action {actionType}.";
                return false;
        }

        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        if (!body)
        {
            error = "the player body is unavailable for the special container-transfer test.";
            return false;
        }

        var manager = MinigameBase.main;
        if (!manager || manager.currentMinigame)
        {
            error = "the game minigame manager is unavailable or already active.";
            return false;
        }

        foreach (var item in body.GetAllItemsThorough().Where(item => item).ToList())
        {
            body.DropItem(item);
            UnityEngine.Object.Destroy(item.gameObject);
        }

        if (!TryAddTransferTestContainer(body, sourceId, liquidId, sourceAmount, out var source, out error)
            || !TryAddTransferTestContainer(body, receiverId, liquidId, 0f, out var receiver, out error))
        {
            return false;
        }

        if (includeFunnel && !TryAddTestFunnel(body, out error))
        {
            return false;
        }

        var player = PlayerCamera.main;
        if (!player)
        {
            error = "the player camera is unavailable to start the special container transfer.";
            return false;
        }

        try
        {
            player.StartLiquidTransfer(receiver, source);
        }
        catch (Exception exception)
        {
            error = $"the game could not start the {GetSpecialTransferLabel(actionType)}: {exception.Message}";
            return false;
        }

        var message = $"Started {GetSpecialTransferLabel(actionType)} with "
            + $"{source.CurrentTotal:F3}/{source.Capacity:F3} mL {liquidId} in '{sourceId}' "
            + $"and an empty '{receiverId}' receiver"
            + (includeFunnel ? " and funnel." : ".");
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryAddTransferTestContainer(
        Body body,
        string itemId,
        string liquidId,
        float amount,
        out WaterContainerItem addedContainer,
        out string error)
    {
        addedContainer = null;
        var prefab = Resources.Load<GameObject>(itemId);
        if (!prefab)
        {
            error = $"the game's '{itemId}' container prefab is unavailable.";
            return false;
        }

        var slotIndex = FindEmptyItemSlot(body);
        if (slotIndex < 0)
        {
            error = $"the special transfer test inventory has no free slot for '{itemId}'.";
            return false;
        }

        var instance = UnityEngine.Object.Instantiate(
            prefab,
            body.transform.position,
            Quaternion.identity);
        var item = instance.GetComponent<Item>();
        addedContainer = instance.GetComponent<WaterContainerItem>();
        if (!item || !addedContainer || !string.Equals(item.id, itemId, StringComparison.Ordinal))
        {
            UnityEngine.Object.Destroy(instance);
            addedContainer = null;
            error = $"the game's '{itemId}' prefab is missing its expected liquid-container components.";
            return false;
        }

        addedContainer.DrainAll();
        if (amount > 0f)
        {
            var acceptedAmount = addedContainer.AddLiquid(liquidId, amount);
            if (Mathf.Abs(acceptedAmount - amount) > 0.001f)
            {
                UnityEngine.Object.Destroy(instance);
                addedContainer = null;
                error = $"the '{itemId}' container accepted {acceptedAmount:F3}/{amount:F3} mL of {liquidId}.";
                return false;
            }
        }

        body.PickUpItem(item, slotIndex, force: true);
        if (body.GetItem(slotIndex) != item)
        {
            UnityEngine.Object.Destroy(instance);
            addedContainer = null;
            error = $"the '{itemId}' container could not be added to the test inventory.";
            return false;
        }

        error = null;
        return true;
    }

    private bool TryAddTestFunnel(Body body, out string error)
    {
        var funnelType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType(
                "RealisticLiquidTransfer.FunnelItem",
                throwOnError: false))
            .FirstOrDefault(type => type != null);
        var createMethod = funnelType?.GetMethod(
            "Create",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null,
            types: new[] { typeof(Vector2), typeof(float) },
            modifiers: null);
        if (createMethod == null)
        {
            error = "the liquid-transfer mod's funnel item factory is unavailable.";
            return false;
        }

        var slotIndex = FindEmptyItemSlot(body);
        if (slotIndex < 0)
        {
            error = "the special transfer test inventory has no free slot for the funnel.";
            return false;
        }

        GameObject instance;
        try
        {
            instance = createMethod.Invoke(
                null,
                new object[] { (Vector2)body.transform.position, 0f }) as GameObject;
        }
        catch (TargetInvocationException exception)
        {
            error = $"the liquid-transfer mod could not create the funnel: "
                + $"{exception.InnerException?.Message ?? exception.Message}";
            return false;
        }
        catch (Exception exception)
        {
            error = $"the liquid-transfer mod could not create the funnel: {exception.Message}";
            return false;
        }

        var item = instance ? instance.GetComponent<Item>() : null;
        if (!item || !string.Equals(item.id, "funnel", StringComparison.Ordinal))
        {
            if (instance)
            {
                UnityEngine.Object.Destroy(instance);
            }

            error = "the liquid-transfer mod created an invalid funnel item.";
            return false;
        }

        body.PickUpItem(item, slotIndex, force: true);
        if (body.GetItem(slotIndex) != item)
        {
            UnityEngine.Object.Destroy(instance);
            error = "the funnel could not be added to the special transfer test inventory.";
            return false;
        }

        error = null;
        return true;
    }

    private static string GetSpecialTransferLabel(int actionType)
    {
        switch (actionType)
        {
            case StartMinibarrelSourceTransfer: return "minibarrel-source transfer";
            case StartFunnelTransfer: return "funnel transfer";
            case StartSodaCanTransfer: return "soda-can transfer";
            default: return "special container transfer";
        }
    }

    private bool TryStartNearFullLiquidDrainingMinigame(out string error)
    {
        if (!TryFillBiochemContainerNearlyFull(out var source, out error))
        {
            return false;
        }

        var manager = MinigameBase.main;
        if (!manager || manager.currentMinigame)
        {
            error = "the game minigame manager is unavailable or already active.";
            return false;
        }

        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        var minigameType = assemblies
            .Select(assembly => assembly.GetType(
                "RealisticLiquidTransfer.LiquidTransferMinigame",
                throwOnError: false))
            .FirstOrDefault(type => type != null);
        var patchType = assemblies
            .Select(assembly => assembly.GetType(
                "RealisticLiquidTransfer.StartLiquidTransferPatch",
                throwOnError: false))
            .FirstOrDefault(type => type != null);
        if (minigameType == null || patchType == null)
        {
            error = "the liquid-transfer mod's draining minigame setup is unavailable.";
            return false;
        }

        const BindingFlags staticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var spriteNameMethod = patchType.GetMethod("GetContainerSpriteName", staticFlags);
        var compositionMethod = patchType.GetMethod("GetContainerComposition", staticFlags);
        if (spriteNameMethod == null || compositionMethod == null)
        {
            error = "the liquid-transfer mod's container appearance helpers are unavailable.";
            return false;
        }

        var constructors = minigameType.GetConstructors(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var constructor = constructors.FirstOrDefault(candidate =>
        {
            var parameters = candidate.GetParameters();
            return parameters.Length == 5
                && parameters[0].ParameterType == typeof(WaterContainerItem)
                && parameters[1].ParameterType == typeof(string)
                && parameters[2].ParameterType == typeof(float)
                && parameters[3].ParameterType == typeof(float)
                && parameters[4].ParameterType.IsArray;
        });
        if (constructor == null)
        {
            error = "the liquid-transfer mod's draining minigame constructor is unavailable.";
            return false;
        }

        try
        {
            var spriteName = spriteNameMethod.Invoke(null, new object[] { source, "drain" });
            var composition = compositionMethod.Invoke(null, new object[] { source, "drain" });
            var minigame = constructor.Invoke(new[]
            {
                source,
                spriteName,
                source.Capacity,
                source.CurrentTotal,
                composition
            });
            if (!(minigame is Minigame gameMinigame))
            {
                error = "the liquid-transfer mod created an invalid draining minigame.";
                return false;
            }

            manager.StartMinigame(gameMinigame, null);
        }
        catch (TargetInvocationException exception)
        {
            error = $"the draining minigame could not start: "
                + $"{exception.InnerException?.Message ?? exception.Message}";
            return false;
        }
        catch (Exception exception)
        {
            error = $"the draining minigame could not start: {exception.Message}";
            return false;
        }

        var message = $"Started liquid-draining minigame with "
            + $"{source.CurrentTotal:F3}/{source.Capacity:F3} mL Biochem in one container.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryStartGameLiquidDrainTransfer(out string error)
    {
        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        if (!body)
        {
            error = "the player body is unavailable for the liquid-transfer test.";
            return false;
        }

        var containers = body.GetAllItemsThorough()
            .Where(item => item
                && item.TryGetComponent<WaterContainerItem>(out _))
            .Select(item => item.GetComponent<WaterContainerItem>())
            .ToList();
        var sourceMatches = containers
            .Where(container => string.Equals(
                    container.GetComponent<Item>().id,
                    "waterbottle",
                    StringComparison.Ordinal)
                && Mathf.Abs(container.CurrentTotal - 10f) <= 0.001f
                && Mathf.Abs(container.AmountOf("biochem") - 10f) <= 0.001f)
            .ToList();
        if (sourceMatches.Count != 1)
        {
            error = $"expected one 10 mL Biochem source bottle, found {sourceMatches.Count}.";
            return false;
        }

        var source = sourceMatches[0];
        var receiver = containers.FirstOrDefault(container =>
            !ReferenceEquals(container, source)
            && Mathf.Abs(container.CurrentTotal) <= 0.001f);
        if (!receiver)
        {
            if (!TryCreateInventoryCanteen(body, out receiver, out error))
            {
                return false;
            }
        }

        var receiverItem = receiver.GetComponent<Item>();
        var sourceItem = source.GetComponent<Item>();
        if (!receiverItem || !sourceItem)
        {
            error = "the source or receiver does not have a game Item component.";
            return false;
        }

        var player = PlayerCamera.main;
        if (!player)
        {
            error = "the player camera is unavailable to start the liquid-transfer minigame.";
            return false;
        }

        liquidDrainTestSource = source;
        liquidDrainTestReceiver = receiver;
        liquidDrainTestInitialSourceAmount = source.CurrentTotal;
        liquidDrainTestInitialSourceBiochem = source.AmountOf("biochem");
        liquidDrainTestInitialReceiverAmount = receiver.CurrentTotal;
        liquidDrainTestInitialReceiverBiochem = receiver.AmountOf("biochem");
        liquidDrainTestInitialPlayerBiochem = GetGlowfruitVerificationContainers(body)
            .Sum(GetBiochemAmount);
        liquidDrainTestExpectedTotal = source.CurrentTotal + receiver.CurrentTotal;
        liquidTransferSourceDeletionRequested = false;
        liquidTransferSourceDeletionObserved = false;
        liquidTransferMinigameOpenAfterSourceDeletion = false;
        liquidTransferSimulationCapturedAfterDeletion = false;
        liquidTransferReceiverDeletionRequested = false;
        liquidTransferReceiverDeletionObserved = false;
        liquidTransferMinigameOpenAfterReceiverDeletion = false;
        liquidTransferSimulationCapturedAfterReceiverDeletion = false;
        try
        {
            player.StartLiquidTransfer(receiver, source);
        }
        catch (Exception exception)
        {
            error = $"the game could not start the liquid-transfer minigame: {exception.Message}";
            return false;
        }

        var message = $"Started the actual liquid-transfer minigame with "
            + $"{source.CurrentTotal:F3} mL Biochem in the source and "
            + $"{receiver.CurrentTotal:F3} mL in the receiver.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryDeleteLiquidTransferSourceItem(out string error)
    {
        var source = liquidDrainTestSource;
        var receiver = liquidDrainTestReceiver;
        var minigame = MinigameBase.main ? MinigameBase.main.currentMinigame : null;
        if (!IsLiquidTransferMinigameOpen()
            || !minigame
            || !source
            || !receiver)
        {
            error = "the open minigame or its source and receiver items are unavailable.";
            return false;
        }

        const BindingFlags instanceFlags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var simulation = GetRequiredFieldValue(minigame, "liquidSimulation");
        var getContainerAmount = simulation.GetType().GetMethod("GetContainerLiquidAmount", instanceFlags);
        if (getContainerAmount == null)
        {
            error = "the active minigame has no container amount diagnostics.";
            return false;
        }

        var simulatedSourceAmount = InvokeFloatMethod(getContainerAmount, simulation, 1);
        var simulatedReceiverAmount = InvokeFloatMethod(getContainerAmount, simulation, 0);
        if (simulatedSourceAmount > LiquidTransferLossTolerance
            || simulatedReceiverAmount
                < liquidDrainTestExpectedTotal - LiquidTransferLossTolerance
            || simulatedSourceAmount + simulatedReceiverAmount
                > liquidDrainTestExpectedTotal + GlowfruitCraftAmountTolerance)
        {
            error = $"the test must transfer nearly all simulated liquid before deleting the source item "
                + $"(source={simulatedSourceAmount:F3} mL, receiver={simulatedReceiverAmount:F3} mL).";
            return false;
        }

        var sourceItem = source.GetComponent<Item>();
        if (!sourceItem)
        {
            error = "the source container has no game Item component to delete.";
            return false;
        }

        liquidTransferSourceDeletionItemId = sourceItem.id;
        liquidTransferSourceDeletionStartingAmount = source.CurrentTotal;
        liquidTransferSourceDeletionRequested = true;
        UnityEngine.Object.Destroy(source.gameObject);

        var message = $"Liquid-source deletion: requested destruction of in-game "
            + $"'{liquidTransferSourceDeletionItemId}' ({liquidTransferSourceDeletionStartingAmount:F3} mL) "
            + "while the minigame was open, after the simulated pour reached the receiver.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryObserveLiquidTransferSourceDeletion(out string error)
    {
        if (!liquidTransferSourceDeletionRequested)
        {
            error = "the source item has not been deleted by this scenario.";
            return false;
        }

        var minigame = MinigameBase.main ? MinigameBase.main.currentMinigame : null;
        liquidTransferMinigameOpenAfterSourceDeletion = IsLiquidTransferMinigameOpen();
        liquidTransferSimulationCapturedAfterDeletion = false;
        liquidTransferDropCountAfterDeletion = -1;
        var simulationSummary = "simulation unavailable because the minigame was no longer active";
        if (liquidTransferMinigameOpenAfterSourceDeletion && minigame)
        {
            const BindingFlags instanceFlags =
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var simulation = GetRequiredFieldValue(minigame, "liquidSimulation");
            var simulationType = simulation.GetType();
            var getContainerAmount = simulationType.GetMethod("GetContainerLiquidAmount", instanceFlags);
            var captureDrops = simulationType.GetMethod("CaptureDropSnapshots", instanceFlags);
            if (getContainerAmount == null || captureDrops == null)
            {
                error = "the open minigame is missing its liquid amount or drop snapshot diagnostics.";
                return false;
            }

            liquidTransferSourceSimulationAfterDeletion =
                InvokeFloatMethod(getContainerAmount, simulation, 1);
            liquidTransferReceiverSimulationAfterDeletion =
                InvokeFloatMethod(getContainerAmount, simulation, 0);
            if (!(captureDrops.Invoke(simulation, null) is Array snapshots))
            {
                error = "the open minigame returned no simulated drop snapshots.";
                return false;
            }

            liquidTransferDropCountAfterDeletion = snapshots.Length;
            liquidTransferSimulationCapturedAfterDeletion = true;
            simulationSummary = $"simulatedSource={liquidTransferSourceSimulationAfterDeletion:F3} mL, "
                + $"simulatedReceiver={liquidTransferReceiverSimulationAfterDeletion:F3} mL, "
                + $"drops={liquidTransferDropCountAfterDeletion}";
        }

        liquidTransferSourceDeletionObserved = true;
        var receiver = liquidDrainTestReceiver;
        var receiverSummary = receiver
            ? $"{receiver.CurrentTotal:F3} mL"
            : "receiver item unavailable";
        var message = $"Liquid-source deletion observed: sourceItemPresent={(bool)liquidDrainTestSource}, "
            + $"minigameOpen={liquidTransferMinigameOpenAfterSourceDeletion}, "
            + $"{simulationSummary}, gameReceiver={receiverSummary}.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryFinishLiquidTransferAfterSourceDeletion(out string error)
    {
        if (!liquidTransferSourceDeletionRequested)
        {
            error = "the source item has not been deleted by this scenario.";
            return false;
        }

        if (!IsLiquidTransferMinigameOpen())
        {
            const string message =
                "Liquid-source deletion: the minigame had already closed; no finish action was needed.";
            logger.LogInfo(message);
            WritePlaybackRunLog(message);
            error = null;
            return true;
        }

        if (!FinishActiveLiquidTransferMinigame(out error))
        {
            return false;
        }

        error = null;
        return true;
    }

    private bool TryReportLiquidTransferSourceDeletionOutcome(out string error)
    {
        if (!liquidTransferSourceDeletionRequested || !liquidTransferSourceDeletionObserved)
        {
            error = "the source deletion outcome was not observed before the final report.";
            return false;
        }

        var receiver = liquidDrainTestReceiver;
        if (liquidDrainTestSource
            || (liquidTransferMinigameOpenAfterSourceDeletion
                && (!liquidTransferSimulationCapturedAfterDeletion
                    || liquidTransferSourceSimulationAfterDeletion > LiquidTransferLossTolerance
                    || liquidTransferReceiverSimulationAfterDeletion
                        < liquidDrainTestExpectedTotal - LiquidTransferLossTolerance)))
        {
            error = $"source deletion was not observed or its still-open minigame lost the simulated pour "
                + $"(minigameOpen={liquidTransferMinigameOpenAfterSourceDeletion}, "
                + $"source={liquidTransferSourceSimulationAfterDeletion:F3} mL, "
                + $"receiver={liquidTransferReceiverSimulationAfterDeletion:F3} mL).";
            return false;
        }

        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        var currentPlayerBiochem = body
            ? GetGlowfruitVerificationContainers(body).Sum(GetBiochemAmount)
            : -1f;
        var expectedPlayerBiochem =
            liquidDrainTestInitialPlayerBiochem - liquidDrainTestInitialSourceBiochem;
        if (!receiver
            || Mathf.Abs(receiver.CurrentTotal - liquidDrainTestInitialReceiverAmount)
                > GlowfruitCraftAmountTolerance
            || Mathf.Abs(receiver.AmountOf("biochem") - liquidDrainTestInitialReceiverBiochem)
                > GlowfruitCraftAmountTolerance
            || Mathf.Abs(currentPlayerBiochem - expectedPlayerBiochem)
                > GlowfruitCraftAmountTolerance
            || IsLiquidTransferMinigameOpen())
        {
            error = $"destroying the source must close the minigame without committing liquid "
                + $"to the surviving receiver (receiver={receiver?.CurrentTotal ?? -1f} mL, "
                + $"receiverBiochem={receiver?.AmountOf("biochem") ?? -1f} mL, "
                + $"inventoryBiochem={currentPlayerBiochem:F3}/{expectedPlayerBiochem:F3} mL, "
                + $"minigameOpen={IsLiquidTransferMinigameOpen()}).";
            return false;
        }

        var receiverSummary = $"{receiver.CurrentTotal:F3} mL";
        var simulationSummary = liquidTransferSimulationCapturedAfterDeletion
            ? $"simulatedSource={liquidTransferSourceSimulationAfterDeletion:F3} mL, "
                + $"simulatedReceiver={liquidTransferReceiverSimulationAfterDeletion:F3} mL, "
                + $"drops={liquidTransferDropCountAfterDeletion}"
            : "simulated liquid state unavailable after deletion";
        var message = $"Liquid-source deletion outcome: item='{liquidTransferSourceDeletionItemId}' "
            + $"destroyed={!liquidDrainTestSource}, originalItemAmount="
            + $"{liquidTransferSourceDeletionStartingAmount:F3} mL, "
            + $"minigameOpenAfterDelete={liquidTransferMinigameOpenAfterSourceDeletion}, "
            + $"minigameOpenAtReport={IsLiquidTransferMinigameOpen()}, "
            + $"{simulationSummary}, gameReceiver={receiverSummary}; "
            + "asserted no game-side transfer was committed.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryDeleteLiquidTransferReceiverItem(out string error)
    {
        var source = liquidDrainTestSource;
        var receiver = liquidDrainTestReceiver;
        var minigame = MinigameBase.main ? MinigameBase.main.currentMinigame : null;
        if (!IsLiquidTransferMinigameOpen()
            || !minigame
            || !source
            || !receiver)
        {
            error = "the open minigame or its source and receiver items are unavailable.";
            return false;
        }

        const BindingFlags instanceFlags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var simulation = GetRequiredFieldValue(minigame, "liquidSimulation");
        var getContainerAmount = simulation.GetType().GetMethod("GetContainerLiquidAmount", instanceFlags);
        if (getContainerAmount == null)
        {
            error = "the active minigame has no container amount diagnostics.";
            return false;
        }

        var simulatedSourceAmount = InvokeFloatMethod(getContainerAmount, simulation, 1);
        var simulatedReceiverAmount = InvokeFloatMethod(getContainerAmount, simulation, 0);
        if (simulatedSourceAmount > LiquidTransferLossTolerance
            || simulatedReceiverAmount
                < liquidDrainTestExpectedTotal - LiquidTransferLossTolerance
            || simulatedSourceAmount + simulatedReceiverAmount
                > liquidDrainTestExpectedTotal + GlowfruitCraftAmountTolerance)
        {
            error = $"the test must transfer nearly all simulated liquid before deleting the receiver item "
                + $"(source={simulatedSourceAmount:F3} mL, receiver={simulatedReceiverAmount:F3} mL).";
            return false;
        }

        var receiverItem = receiver.GetComponent<Item>();
        if (!receiverItem)
        {
            error = "the receiver container has no game Item component to delete.";
            return false;
        }

        liquidTransferReceiverDeletionItemId = receiverItem.id;
        liquidTransferReceiverDeletionStartingAmount = receiver.CurrentTotal;
        liquidTransferReceiverDeletionRequested = true;
        UnityEngine.Object.Destroy(receiver.gameObject);

        var message = $"Liquid-receiver deletion: requested destruction of in-game "
            + $"'{liquidTransferReceiverDeletionItemId}' "
            + $"({liquidTransferReceiverDeletionStartingAmount:F3} mL) "
            + "while the minigame was open, after the simulated pour reached the receiver.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryObserveLiquidTransferReceiverDeletion(out string error)
    {
        if (!liquidTransferReceiverDeletionRequested)
        {
            error = "the receiver item has not been deleted by this scenario.";
            return false;
        }

        var minigame = MinigameBase.main ? MinigameBase.main.currentMinigame : null;
        liquidTransferMinigameOpenAfterReceiverDeletion = IsLiquidTransferMinigameOpen();
        liquidTransferSimulationCapturedAfterReceiverDeletion = false;
        liquidTransferDropCountAfterReceiverDeletion = -1;
        var simulationSummary = "simulation unavailable because the minigame was no longer active";
        if (liquidTransferMinigameOpenAfterReceiverDeletion && minigame)
        {
            const BindingFlags instanceFlags =
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var simulation = GetRequiredFieldValue(minigame, "liquidSimulation");
            var simulationType = simulation.GetType();
            var getContainerAmount = simulationType.GetMethod("GetContainerLiquidAmount", instanceFlags);
            var captureDrops = simulationType.GetMethod("CaptureDropSnapshots", instanceFlags);
            if (getContainerAmount == null || captureDrops == null)
            {
                error = "the open minigame is missing its liquid amount or drop snapshot diagnostics.";
                return false;
            }

            liquidTransferSourceSimulationAfterReceiverDeletion =
                InvokeFloatMethod(getContainerAmount, simulation, 1);
            liquidTransferReceiverSimulationAfterReceiverDeletion =
                InvokeFloatMethod(getContainerAmount, simulation, 0);
            if (!(captureDrops.Invoke(simulation, null) is Array snapshots))
            {
                error = "the open minigame returned no simulated drop snapshots.";
                return false;
            }

            liquidTransferDropCountAfterReceiverDeletion = snapshots.Length;
            liquidTransferSimulationCapturedAfterReceiverDeletion = true;
            simulationSummary =
                $"simulatedSource={liquidTransferSourceSimulationAfterReceiverDeletion:F3} mL, "
                    + $"simulatedReceiver={liquidTransferReceiverSimulationAfterReceiverDeletion:F3} mL, "
                    + $"drops={liquidTransferDropCountAfterReceiverDeletion}";
        }

        liquidTransferReceiverDeletionObserved = true;
        var source = liquidDrainTestSource;
        var sourceSummary = source
            ? $"{source.CurrentTotal:F3} mL"
            : "source item unavailable";
        var message = $"Liquid-receiver deletion observed: receiverItemPresent={(bool)liquidDrainTestReceiver}, "
            + $"minigameOpen={liquidTransferMinigameOpenAfterReceiverDeletion}, "
            + $"{simulationSummary}, gameSource={sourceSummary}.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryFinishLiquidTransferAfterReceiverDeletion(out string error)
    {
        if (!liquidTransferReceiverDeletionRequested)
        {
            error = "the receiver item has not been deleted by this scenario.";
            return false;
        }

        if (!IsLiquidTransferMinigameOpen())
        {
            const string message =
                "Liquid-receiver deletion: the minigame had already closed; no finish action was needed.";
            logger.LogInfo(message);
            WritePlaybackRunLog(message);
            error = null;
            return true;
        }

        if (!FinishActiveLiquidTransferMinigame(out error))
        {
            return false;
        }

        error = null;
        return true;
    }

    private bool TryReportLiquidTransferReceiverDeletionOutcome(out string error)
    {
        if (!liquidTransferReceiverDeletionRequested || !liquidTransferReceiverDeletionObserved)
        {
            error = "the receiver deletion outcome was not observed before the final report.";
            return false;
        }

        var source = liquidDrainTestSource;
        if (liquidDrainTestReceiver
            || (liquidTransferMinigameOpenAfterReceiverDeletion
                && (!liquidTransferSimulationCapturedAfterReceiverDeletion
                    || liquidTransferSourceSimulationAfterReceiverDeletion > LiquidTransferLossTolerance
                    || liquidTransferReceiverSimulationAfterReceiverDeletion
                        < liquidDrainTestExpectedTotal - LiquidTransferLossTolerance)))
        {
            error = $"receiver deletion was not observed or its still-open minigame lost the simulated pour "
                + $"(simulated in the receiver; minigameOpen={liquidTransferMinigameOpenAfterReceiverDeletion}, "
                + $"source={liquidTransferSourceSimulationAfterReceiverDeletion:F3} mL, "
                + $"receiver={liquidTransferReceiverSimulationAfterReceiverDeletion:F3} mL).";
            return false;
        }

        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        var currentPlayerBiochem = body
            ? GetGlowfruitVerificationContainers(body).Sum(GetBiochemAmount)
            : -1f;
        var expectedPlayerBiochem =
            liquidDrainTestInitialPlayerBiochem - liquidDrainTestInitialReceiverBiochem;
        if (!source
            || Mathf.Abs(source.CurrentTotal - liquidDrainTestInitialSourceAmount)
                > GlowfruitCraftAmountTolerance
            || Mathf.Abs(source.AmountOf("biochem") - liquidDrainTestInitialSourceBiochem)
                > GlowfruitCraftAmountTolerance
            || Mathf.Abs(currentPlayerBiochem - expectedPlayerBiochem)
                > GlowfruitCraftAmountTolerance
            || IsLiquidTransferMinigameOpen())
        {
            error = $"destroying the receiver must close the minigame without changing the surviving source "
                + $"(source={source?.CurrentTotal ?? -1f} mL, "
                + $"sourceBiochem={source?.AmountOf("biochem") ?? -1f} mL, "
                + $"inventoryBiochem={currentPlayerBiochem:F3}/{expectedPlayerBiochem:F3} mL, "
                + $"minigameOpen={IsLiquidTransferMinigameOpen()}).";
            return false;
        }

        var sourceSummary = $"{source.CurrentTotal:F3} mL";
        var simulationSummary = liquidTransferSimulationCapturedAfterReceiverDeletion
            ? $"simulatedSource={liquidTransferSourceSimulationAfterReceiverDeletion:F3} mL, "
                + $"simulatedReceiver={liquidTransferReceiverSimulationAfterReceiverDeletion:F3} mL, "
                + $"drops={liquidTransferDropCountAfterReceiverDeletion}"
            : "simulated liquid state unavailable after deletion";
        var message = $"Liquid-receiver deletion outcome: item='{liquidTransferReceiverDeletionItemId}' "
            + $"destroyed={!liquidDrainTestReceiver}, originalItemAmount="
            + $"{liquidTransferReceiverDeletionStartingAmount:F3} mL, "
            + $"minigameOpenAfterDelete={liquidTransferMinigameOpenAfterReceiverDeletion}, "
            + $"minigameOpenAtReport={IsLiquidTransferMinigameOpen()}, "
            + $"{simulationSummary}, gameSource={sourceSummary}; "
            + "asserted no game-side transfer was committed.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private bool TryCreateLiquidDropTransferRoutine(out string error)
    {
        var minigame = MinigameBase.main ? MinigameBase.main.currentMinigame : null;
        if (!minigame || !IsLiquidTransferMinigameOpen())
        {
            error = "the liquid-transfer minigame is not active.";
            return false;
        }

        liquidDropTransferRoutine = TeleportLiquidDropsThroughOpenings(minigame);
        error = null;
        return true;
    }

    private IEnumerator TeleportLiquidDropsThroughOpenings(object minigame)
    {
        var transfer = TeleportDropsFromContainerToReceiver(
            minigame,
            sourceIndex: 1,
            sourceFieldName: "sourceContainer",
            expectedSourceAmount: liquidDrainTestInitialSourceAmount,
            expectedReceiverAmount: liquidDrainTestInitialReceiverAmount);
        while (transfer.MoveNext())
        {
            yield return transfer.Current;
        }
    }

    private IEnumerator TeleportDropsFromContainerToReceiver(
        object minigame,
        int sourceIndex,
        string sourceFieldName,
        float expectedSourceAmount,
        float? expectedReceiverAmount,
        float lossTolerance = LiquidTransferLossTolerance,
        float amountTolerance = GlowfruitCraftAmountTolerance)
    {
        const BindingFlags instanceFlags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var simulation = GetRequiredFieldValue(minigame, "liquidSimulation");
        var root = GetRequiredFieldValue(minigame, "screenRoot") as RectTransform;
        var receivingContainer = GetRequiredFieldValue(minigame, "receivingContainer");
        var sourceContainer = GetRequiredFieldValue(minigame, sourceFieldName);
        if (simulation == null || !root || receivingContainer == null || sourceContainer == null)
        {
            throw new InvalidOperationException("The active minigame is missing its simulation or container geometry.");
        }

        var simulationType = simulation.GetType();
        var captureDrops = simulationType.GetMethod("CaptureDropSnapshots", instanceFlags);
        var getDropRadius = simulationType.GetMethod("GetDropRadiusForDiagnostics", instanceFlags);
        var setDropKinematics = simulationType.GetMethod("SetDropKinematicsForDiagnostics", instanceFlags);
        var teleportDropThroughOpening =
            simulationType.GetMethod("TryTeleportDropThroughOpeningForDiagnostics", instanceFlags);
        var getContainerAmount = simulationType.GetMethod("GetContainerLiquidAmount", instanceFlags);
        if (captureDrops == null
            || getDropRadius == null
            || setDropKinematics == null
            || teleportDropThroughOpening == null
            || getContainerAmount == null)
        {
            throw new InvalidOperationException(
                "The debug build is missing the drop snapshot or opening-teleport diagnostics.");
        }

        var initialSourceAmount = InvokeFloatMethod(getContainerAmount, simulation, sourceIndex);
        var initialReceiverAmount = InvokeFloatMethod(getContainerAmount, simulation, 0);
        if (Mathf.Abs(initialSourceAmount - expectedSourceAmount) > CerealCraftAmountTolerance
            || (expectedReceiverAmount.HasValue
                && Mathf.Abs(initialReceiverAmount - expectedReceiverAmount.Value)
                    > CerealCraftAmountTolerance))
        {
            throw new InvalidOperationException(
                $"The active minigame source {sourceIndex} seeded unexpected liquid amounts "
                    + $"(source={initialSourceAmount:F3}/{expectedSourceAmount:F3} mL, "
                    + $"receiver={initialReceiverAmount:F3}"
                    + (expectedReceiverAmount.HasValue
                        ? $"/{expectedReceiverAmount.Value:F3}"
                        : string.Empty)
                    + " mL).");
        }

        var initialDrops = CaptureLiquidDropStates(captureDrops, simulation);
        var sourceAssignment = checked((byte)(sourceIndex + 1));
        var maximumTransfers = initialDrops.Count(drop => drop.Assignment == sourceAssignment);
        if (maximumTransfers == 0)
        {
            throw new InvalidOperationException(
                $"Minigame source {sourceIndex} did not seed any simulated liquid drops.");
        }

        var transferredDrops = 0;
        for (var transferIndex = 0; transferIndex < maximumTransfers; transferIndex++)
        {
            var sourceDrops = CaptureLiquidDropStates(captureDrops, simulation);
            var dropIndex = sourceDrops.FindIndex(drop => drop.Assignment == sourceAssignment);
            if (dropIndex < 0)
            {
                break;
            }

            var drop = sourceDrops[dropIndex];
            var radius = InvokeFloatMethod(getDropRadius, simulation, drop.Id);
            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius <= 0f)
            {
                throw new InvalidOperationException($"Simulated drop {drop.Id} has invalid radius {radius}.");
            }

            GetOpeningTransitPoints(root, sourceContainer, radius, out var sourceInside, out var sourceOutside);
            GetOpeningTransitPoints(
                root,
                receivingContainer,
                radius,
                out var receiverInside,
                out var receiverOutside);

            SetDropPosition(setDropKinematics, simulation, drop, sourceInside);
            if (!TryTeleportDropThroughOpening(
                    teleportDropThroughOpening,
                    simulation,
                    drop.Id,
                    sourceIndex,
                    sourceOutside))
            {
                throw new InvalidOperationException(
                    $"Drop {drop.Id} could not leave the source through its opening segment.");
            }

            yield return null;
            var currentDrop = RequireSimulatedDrop(captureDrops, simulation, drop.Id);
            if (currentDrop.Assignment != 0)
            {
                throw new InvalidOperationException(
                    $"Drop {drop.Id} did not leave the source through its opening segment.");
            }

            SetDropPosition(setDropKinematics, simulation, currentDrop, receiverOutside);
            yield return null;
            currentDrop = RequireSimulatedDrop(captureDrops, simulation, drop.Id);
            if (currentDrop.Assignment != 0)
            {
                throw new InvalidOperationException(
                    $"Drop {drop.Id} was not outside both containers before entering the receiver.");
            }

            if (!TryTeleportDropThroughOpening(
                    teleportDropThroughOpening,
                    simulation,
                    drop.Id,
                    0,
                    receiverInside))
            {
                throw new InvalidOperationException(
                    $"Drop {drop.Id} could not enter the receiver through its opening segment.");
            }

            var enteredReceiver = false;
            for (var frame = 0; frame < 5; frame++)
            {
                yield return null;
                currentDrop = RequireSimulatedDrop(captureDrops, simulation, drop.Id);
                if (currentDrop.Assignment == 1)
                {
                    enteredReceiver = true;
                    break;
                }
            }

            if (!enteredReceiver)
            {
                throw new InvalidOperationException(
                    $"Drop {drop.Id} did not enter the receiver through its opening segment.");
            }

            transferredDrops++;
            WritePlaybackRunLog(
                $"Teleported existing drop id={drop.Id}, volume={drop.Volume} "
                    + "through source and receiver opening segments.");
        }

        for (var frame = 0; frame < 3; frame++)
        {
            yield return null;
        }

        var finalSourceAmount = InvokeFloatMethod(getContainerAmount, simulation, sourceIndex);
        var finalReceiverAmount = InvokeFloatMethod(getContainerAmount, simulation, 0);
        var expectedTotal = initialSourceAmount + initialReceiverAmount;
        if (transferredDrops == 0
            || finalSourceAmount > lossTolerance
            || finalReceiverAmount
                < initialReceiverAmount + initialSourceAmount - lossTolerance
            || finalSourceAmount + finalReceiverAmount
                > expectedTotal + amountTolerance)
        {
            throw new InvalidOperationException(
                $"Simulated transfer from source {sourceIndex} did not move nearly all liquid into the receiver "
                    + $"(drops={transferredDrops}, source={finalSourceAmount:F3}/{initialSourceAmount:F3} mL, "
                    + $"receiver={finalReceiverAmount:F3} mL, "
                    + $"permitted loss={lossTolerance:F3} mL).");
        }

        var message = $"Minigame simulation moved {transferredDrops} existing drop(s) from source {sourceIndex}: "
            + $"source={finalSourceAmount:F3} mL, receiver={finalReceiverAmount:F3} mL, "
            + $"permitted loss={lossTolerance:F3} mL.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
    }

    private bool TryCreateInventoryCanteen(
        Body body,
        out WaterContainerItem receiver,
        out string error)
    {
        receiver = null;
        var prefab = Resources.Load<GameObject>("canteen");
        if (!prefab)
        {
            error = "the game's canteen prefab is unavailable for the empty receiver.";
            return false;
        }

        var instance = UnityEngine.Object.Instantiate(
            prefab,
            body.transform.position,
            Quaternion.identity);
        var item = instance.GetComponent<Item>();
        receiver = instance.GetComponent<WaterContainerItem>();
        if (!item || !receiver)
        {
            UnityEngine.Object.Destroy(instance);
            receiver = null;
            error = "the game's canteen prefab is missing its item or liquid-container component.";
            return false;
        }

        var prefabAmount = receiver.CurrentTotal;
        if (Mathf.Abs(prefabAmount) > 0.001f)
        {
            UnityEngine.Object.Destroy(instance);
            receiver = null;
            error = $"the game's receiver canteen prefab was not empty ({prefabAmount:F3} mL).";
            return false;
        }

        var slotIndex = FindEmptyItemSlot(body);
        if (slotIndex < 0)
        {
            var spareFruit = body.GetAllItemsThorough().FirstOrDefault(candidate =>
                candidate
                && string.Equals(candidate.id, "glowplantfruit", StringComparison.Ordinal));
            if (spareFruit)
            {
                body.DropItem(spareFruit);
                slotIndex = FindEmptyItemSlot(body);
                logger.LogInfo("Drain test dropped one debug Glowplant fruit to free a bottle slot.");
            }
        }

        if (slotIndex < 0)
        {
            UnityEngine.Object.Destroy(instance);
            receiver = null;
            error = "the player inventory has no slot for the empty canteen receiver.";
            return false;
        }

        body.PickUpItem(item, slotIndex, force: true);
        if (body.GetItem(slotIndex) != item)
        {
            UnityEngine.Object.Destroy(instance);
            receiver = null;
            error = "the empty canteen receiver could not be added to the player inventory.";
            return false;
        }

        error = null;
        return true;
    }

    private bool TryVerifyGameLiquidDrainTransfer(out string error)
    {
        var source = liquidDrainTestSource;
        var receiver = liquidDrainTestReceiver;
        if (!source || !receiver)
        {
            error = "the source or receiver bottle is no longer available after minigame commit.";
            return false;
        }

        var sourceAmount = source.CurrentTotal;
        var receiverAmount = receiver.CurrentTotal;
        var sourceBiochem = source.AmountOf("biochem");
        var receiverBiochem = receiver.AmountOf("biochem");
        var conservedTotal = sourceAmount + receiverAmount;
        var minimumTransferredAmount =
            liquidDrainTestExpectedTotal - LiquidTransferLossTolerance;
        if (sourceAmount > LiquidTransferLossTolerance
            || sourceBiochem > LiquidTransferLossTolerance
            || receiverAmount < minimumTransferredAmount
            || receiverBiochem < minimumTransferredAmount
            || conservedTotal < minimumTransferredAmount
            || conservedTotal > liquidDrainTestExpectedTotal + GlowfruitCraftAmountTolerance)
        {
            error = $"minigame commit did not transfer nearly all Biochem between game bottles "
                + $"(source={sourceAmount:F3} mL/{sourceBiochem:F3} mL Biochem, "
                + $"receiver={receiverAmount:F3} mL/{receiverBiochem:F3} mL Biochem, "
                + $"total={conservedTotal:F3} mL, permitted loss={LiquidTransferLossTolerance:F3} mL).";
            return false;
        }

        var message = $"Verified authentic minigame commit: source={sourceAmount:F3} mL, "
            + $"receiver={receiverAmount:F3} mL, conserved total={conservedTotal:F3} mL, "
            + $"permitted loss={LiquidTransferLossTolerance:F3} mL.";
        logger.LogInfo(message);
        WritePlaybackRunLog(message);
        error = null;
        return true;
    }

    private static object GetRequiredFieldValue(object instance, string name)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var field = instance?.GetType().GetField(name, flags);
        return field?.GetValue(instance)
            ?? throw new InvalidOperationException($"The minigame is missing field '{name}'.");
    }

    private static T GetRequiredPropertyValue<T>(object instance, string name)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var property = instance?.GetType().GetProperty(name, flags);
        if (property?.GetValue(instance, null) is T value)
        {
            return value;
        }

        throw new InvalidOperationException($"The simulated drop or container is missing property '{name}'.");
    }

    private static float InvokeFloatMethod(MethodInfo method, object instance, int argument)
    {
        if (method.Invoke(instance, new object[] { argument }) is float result)
        {
            return result;
        }

        throw new InvalidOperationException($"Diagnostic method '{method.Name}' returned no float.");
    }

    private static List<SimulatedDropState> CaptureLiquidDropStates(MethodInfo captureMethod, object simulation)
    {
        if (!(captureMethod.Invoke(simulation, null) is Array snapshots))
        {
            throw new InvalidOperationException("The simulation returned no drop snapshots.");
        }

        var drops = new List<SimulatedDropState>(snapshots.Length);
        foreach (var snapshot in snapshots)
        {
            if (snapshot == null)
            {
                continue;
            }

            drops.Add(new SimulatedDropState(
                GetRequiredPropertyValue<int>(snapshot, "Id"),
                GetRequiredPropertyValue<Vector2>(snapshot, "Position"),
                GetRequiredPropertyValue<Vector2>(snapshot, "Velocity"),
                GetRequiredPropertyValue<byte>(snapshot, "ContainerAssignment"),
                GetRequiredPropertyValue<int>(snapshot, "Volume")));
        }

        return drops;
    }

    private static SimulatedDropState RequireSimulatedDrop(
        MethodInfo captureMethod,
        object simulation,
        int id)
    {
        var drops = CaptureLiquidDropStates(captureMethod, simulation);
        var index = drops.FindIndex(drop => drop.Id == id);
        if (index < 0)
        {
            throw new InvalidOperationException($"Simulated drop {id} disappeared during the transfer.");
        }

        return drops[index];
    }

    private static void SetDropPosition(
        MethodInfo setKinematicsMethod,
        object simulation,
        SimulatedDropState drop,
        Vector2 position)
    {
        if (!(setKinematicsMethod.Invoke(
                simulation,
                new object[] { drop.Id, position, drop.Velocity }) is bool moved)
            || !moved)
        {
            throw new InvalidOperationException($"Could not teleport existing simulated drop {drop.Id}.");
        }
    }

    private static bool TryTeleportDropThroughOpening(
        MethodInfo teleportMethod,
        object simulation,
        int dropId,
        int containerIndex,
        Vector2 position)
    {
        return teleportMethod.Invoke(
            simulation,
            new object[] { dropId, containerIndex, position }) is bool crossed
            && crossed;
    }

    private static void GetOpeningTransitPoints(
        RectTransform root,
        object container,
        float dropRadius,
        out Vector2 inside,
        out Vector2 outside)
    {
        var hasOpening = GetRequiredPropertyValue<bool>(container, "HasOpening");
        var transform = GetRequiredPropertyValue<RectTransform>(container, "Transform");
        if (!hasOpening || !transform)
        {
            throw new InvalidOperationException("A test container has no opening segment.");
        }

        var left = GetRequiredPropertyValue<Vector2>(container, "LeftOpeningPoint");
        var right = GetRequiredPropertyValue<Vector2>(container, "RightOpeningPoint");
        var openingCenter = (left + right) * 0.5f;
        var openingInRoot = (Vector2)root.InverseTransformPoint(transform.TransformPoint(openingCenter));
        var centerInRoot = (Vector2)root.InverseTransformPoint(transform.TransformPoint(Vector3.zero));
        var outward = openingInRoot - centerInRoot;
        if (outward.sqrMagnitude <= 0.0001f)
        {
            throw new InvalidOperationException("A test container opening has no outward direction.");
        }

        outward.Normalize();
        var transitDistance = dropRadius * 4f;
        inside = openingInRoot - outward * transitDistance;
        outside = openingInRoot + outward * transitDistance;
    }

    private static int FindEmptyItemSlot(Body body)
    {
        if (!body || body.slots == null)
        {
            return -1;
        }

        for (var index = 0; index < body.slots.Length; index++)
        {
            if (!body.GetItem(index))
            {
                return index;
            }
        }

        return -1;
    }

    private readonly struct SimulatedDropState
    {
        internal SimulatedDropState(int id, Vector2 position, Vector2 velocity, byte assignment, int volume)
        {
            Id = id;
            Position = position;
            Velocity = velocity;
            Assignment = assignment;
            Volume = volume;
        }

        internal int Id { get; }
        internal Vector2 Position { get; }
        internal Vector2 Velocity { get; }
        internal byte Assignment { get; }
        internal int Volume { get; }
    }

    private static string DescribeGlowfruitCraftLoadout(Body body)
    {
        if (!body || body.slots == null)
        {
            return "player body is unavailable";
        }

        var fruitCount = 0;
        var bottleCount = 0;
        var biochemBottleCount = 0;
        for (var index = 0; index < body.slots.Length; index++)
        {
            var item = body.GetItem(index);
            if (!item)
            {
                continue;
            }

            if (string.Equals(item.id, "glowplantfruit", StringComparison.Ordinal))
            {
                fruitCount++;
            }
            else if (string.Equals(item.id, "waterbottle", StringComparison.Ordinal))
            {
                bottleCount++;
                var container = item.GetComponent<WaterContainerItem>();
                if (container
                    && Mathf.Abs(container.CurrentTotal - 10f) <= 0.001f
                    && Mathf.Abs(container.AmountOf("biochem") - 10f) <= 0.001f)
                {
                    biochemBottleCount++;
                }
            }
        }

        return $"fruits={fruitCount}, waterbottles={bottleCount}, "
            + $"10mLBiochemBottles={biochemBottleCount}";
    }

    private static bool HasGroundGlowfruitDeletionLoadout(Body body)
    {
        return body
            && GetNearbyGroundGlowfruitItems(body).Count == 1
            && GetGlowfruitItems(body).Count == 0
            && Mathf.Abs(
                GetGlowfruitVerificationContainers(body)
                    .Sum(GetBiochemAmount) - 1f)
                <= GlowfruitCraftAmountTolerance;
    }

    private bool IsGroundGlowfruitDeletionComplete()
    {
        var verification = glowfruitCraftVerification;
        if (verification == null
            || !verification.ExpectDeletedFruitWithoutCraft
            || verification.InitialFruits.Count != 1
            || verification.InitialFruits.Any(item => item))
        {
            return false;
        }

        verification.GroundFruitDeleted = true;
        return true;
    }

    private static bool IsWaitCondition(int conditionType) =>
        conditionType == WaitForBasicTutorial
        || conditionType == WaitForNonSteamHostGameplay
        || conditionType == WaitForNonSteamMultiplayerPair
        || conditionType == WaitForNonSteamClientLateJoin
        || conditionType == WaitForGlowfruitCraftLoadout
        || conditionType == WaitForCerealCraftLoadout
        || conditionType == WaitForCerealCraftVerified
        || conditionType == WaitForGroundGlowfruitDeletionLoadout
        || conditionType == WaitForGroundGlowfruitDeleted
        || conditionType == WaitForBottleCapsTransferLoadout
        || conditionType == WaitForBottleCapsStateChange
        || conditionType == WaitForInventoryOpen
        || conditionType == WaitForCraftingOpen
        || conditionType == WaitForLiquidTransferMinigame
        || conditionType == WaitForLiquidTransferMinigameClosed
        || conditionType == WaitForGlowfruitCraftVerified;

    private static int GetConditionTimeoutUpdates(int conditionType, bool cerealMultiplayerWait)
    {
        if (cerealMultiplayerWait)
        {
            return CerealCraftMultiplayerTimeoutUpdates;
        }

        if (conditionType == WaitForNonSteamHostGameplay
            || conditionType == WaitForNonSteamMultiplayerPair
            || conditionType == WaitForNonSteamClientLateJoin
            || conditionType == WaitForGlowfruitCraftLoadout
            || conditionType == WaitForCerealCraftLoadout
            || conditionType == WaitForGroundGlowfruitDeletionLoadout
            || conditionType == WaitForGroundGlowfruitDeleted
            || conditionType == WaitForBottleCapsTransferLoadout
            || conditionType == WaitForBottleCapsStateChange)
        {
            return NonSteamHostTimeoutUpdates;
        }

        if (conditionType == WaitForGlowfruitCraftVerified)
        {
            return GlowfruitCraftVerificationTimeoutUpdates;
        }

        if (conditionType == WaitForCerealCraftVerified)
        {
            return CerealCraftVerificationTimeoutUpdates;
        }

        if (conditionType == WaitForBasicTutorial)
        {
            return BasicTutorialTimeoutUpdates;
        }

        if (conditionType == WaitForLiquidTransferMinigameClosed)
        {
            return MinigameCloseTimeoutUpdates;
        }

        return InventoryTimeoutUpdates;
    }

    private static string GetConditionName(int conditionType)
    {
        switch (conditionType)
        {
            case WaitForBasicTutorial: return "Basic Training";
            case WaitForNonSteamHostGameplay: return "non-Steam host gameplay";
            case WaitForNonSteamMultiplayerPair: return "non-Steam host/client gameplay";
            case WaitForNonSteamClientLateJoin: return "client join readiness";
            case WaitForGlowfruitCraftLoadout: return "Glowfruit craft loadout";
            case WaitForCerealCraftLoadout: return "synchronized cereal craft loadout";
            case WaitForCerealCraftVerified: return "synchronized cereal craft result";
            case WaitForGroundGlowfruitDeletionLoadout: return "ground Glowfruit deletion loadout";
            case WaitForGroundGlowfruitDeleted: return "host-authoritative Glowplant fruit deletion";
            case WaitForBottleCapsTransferLoadout: return "Bottles Now With Caps transfer loadout";
            case WaitForBottleCapsStateChange: return "Bottles Now With Caps network state change";
            case WaitForInventoryOpen: return "inventory open";
            case WaitForCraftingOpen: return "crafting UI open";
            case WaitForLiquidTransferMinigame: return "liquid-transfer minigame";
            case WaitForLiquidTransferMinigameClosed: return "liquid-transfer minigame closed";
            case WaitForGlowfruitCraftVerified: return "Glowfruit craft results reconciled";
            default: throw new InvalidDataException($"Unknown wait condition {conditionType}.");
        }
    }

    private string GetConditionSuccessMessage(int conditionType)
    {
        switch (conditionType)
        {
            case WaitForBasicTutorial: return "Scenario reached the loaded Basic Training tutorial.";
            case WaitForNonSteamHostGameplay:
                return "Scenario verified a loaded world is running as a non-Steam multiplayer host.";
            case WaitForNonSteamMultiplayerPair:
                return "Scenario verified the non-Steam host/client session has two players.";
            case WaitForNonSteamClientLateJoin:
                return IsCraftingDisabledScenario()
                    ? "Scenario host reached the normal-run readiness gate."
                    : "Scenario verified the client is at character selection or has joined gameplay.";
            case WaitForGlowfruitCraftLoadout:
                return "Scenario verified the local player has one Glowplant fruit and a 10 mL Biochem waterbottle.";
            case WaitForCerealCraftLoadout:
                return "Scenario verified the local player has the host-prepared cereal craft ingredients.";
            case WaitForCerealCraftVerified:
                return IsCerealCraftClientObserver()
                    ? "Scenario client verified the host's cereal craft result has synchronized."
                    : "Scenario verified the host's multiplayer cereal craft result.";
            case WaitForGroundGlowfruitDeletionLoadout:
                return "Scenario verified one ground Glowplant fruit and 1 mL Biochem for this player.";
            case WaitForGroundGlowfruitDeleted:
                return "Scenario verified the ground Glowplant fruit was deleted by the host.";
            case WaitForBottleCapsTransferLoadout:
                return "Scenario verified the caps mod sealed both new containers and the test loadout is ready.";
            case WaitForBottleCapsStateChange:
                return "Scenario verified the bottle-cap state and inventory update synchronized.";
            case WaitForInventoryOpen: return "Scenario verified that the inventory is open.";
            case WaitForCraftingOpen:
                return IsCerealCraftClientObserver()
                    ? "Scenario client skipped opening the host's crafting UI."
                    : "Scenario verified that the crafting UI is open.";
            case WaitForLiquidTransferMinigame:
                return IsCerealCraftClientObserver()
                    ? "Scenario client skipped the host-owned liquid-transfer minigame."
                    : "Scenario verified that the liquid-transfer minigame opened.";
            case WaitForLiquidTransferMinigameClosed:
                return IsCerealCraftClientObserver()
                    ? "Scenario client skipped waiting for the host-owned liquid-transfer minigame to close."
                    : "Scenario verified that the liquid-transfer minigame closed.";
            case WaitForGlowfruitCraftVerified:
                return "Scenario verified the clicked Glowplant fruits disappeared and Biochem reconciled.";
            default: throw new InvalidDataException($"Unknown wait condition {conditionType}.");
        }
    }

    private string GetConditionTimeoutMessage(int conditionType)
    {
        switch (conditionType)
        {
            case WaitForBasicTutorial:
                return "Replay failed: Basic Training did not finish loading before the timeout.";
            case WaitForNonSteamHostGameplay:
                return "Replay failed: non-Steam host gameplay did not become ready before the timeout.";
            case WaitForNonSteamMultiplayerPair:
                return "Replay failed: the non-Steam host/client session did not reach two players before the timeout.";
            case WaitForNonSteamClientLateJoin:
                return IsCraftingDisabledScenario()
                    ? "Replay failed: the host did not reach the normal-run readiness gate before the timeout."
                    : "Replay failed: the client did not reach character selection or join gameplay before the timeout.";
            case WaitForGlowfruitCraftLoadout:
                return "Replay failed: the expected Glowfruit craft loadout did not reach the local player before the timeout. "
                    + $"{DescribeGlowfruitCraftLoadout(PlayerCamera.main ? PlayerCamera.main.body : null)}.";
            case WaitForCerealCraftLoadout:
                return "Replay failed: the host-prepared cereal craft ingredients did not synchronize to the local player before the timeout.";
            case WaitForCerealCraftVerified:
                return "Replay failed: cereal craft verification did not pass before the timeout. "
                    + $"{DescribeCerealCraftVerificationFailure()}";
            case WaitForGroundGlowfruitDeletionLoadout:
                return "Replay failed: the host did not prepare the ground fruit and 1 mL Biochem bottle before the timeout.";
            case WaitForGroundGlowfruitDeleted:
                return "Replay failed: the host's Glowplant fruit deletion did not reach this player before the timeout.";
            case WaitForBottleCapsTransferLoadout:
                return "Replay failed: the caps mod did not seal the prepared test containers before the timeout.";
            case WaitForBottleCapsStateChange:
                return "Replay failed: the bottle-cap state or cap inventory change did not synchronize before the timeout.";
            case WaitForInventoryOpen:
                return "Replay failed: inventory did not open before the timeout.";
            case WaitForCraftingOpen:
                return "Replay failed: crafting UI did not open before the timeout.";
            case WaitForLiquidTransferMinigame:
                return "Replay failed: the liquid-transfer minigame did not open before the timeout.";
            case WaitForLiquidTransferMinigameClosed:
                return "Replay failed: the liquid-transfer minigame did not close before the timeout.";
            case WaitForGlowfruitCraftVerified:
                return $"Replay failed: Glowfruit craft state did not reconcile before timeout. "
                    + $"{DescribeGlowfruitCraftVerificationFailure()}";
            default: throw new InvalidDataException($"Unknown wait condition {conditionType}.");
        }
    }

    private bool TryJoinNonSteamClientLateJoin(out string error)
    {
        var netType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Together.Net", throwOnError: false))
            .FirstOrDefault(type => type != null);
        var lateJoinType = netType?.Assembly.GetType("Together.CharacterSelectWait", throwOnError: false);
        if (netType == null
            || lateJoinType == null
            || !GetStaticBoolean(netType, "IsRunning")
            || GetStaticBoolean(netType, "IsRunningSteam"))
        {
            error = "the non-Steam client is not at character selection.";
            return false;
        }

        var isHost = GetStaticBoolean(netType, "IsHost");
        if (!GetStaticBoolean(lateJoinType, "Waiting"))
        {
            if (isHost)
            {
                var world = WorldGeneration.world;
                var player = PlayerCamera.main;
                if (world && world.worldExists && !world.generatingWorld && player && player.body)
                {
                    logger.LogInfo("Scenario host already started the normal world.");
                    WritePlaybackRunLog("Host already started the normal world.");
                    error = null;
                    return true;
                }

                error = "the host is not at the normal-run ready gate.";
                return false;
            }

            if (IsNonSteamClientGameplayReady(netType))
            {
                logger.LogInfo("Scenario client already joined the active game.");
                WritePlaybackRunLog("Client already joined the active game.");
                error = null;
                return true;
            }

            error = "the non-Steam client is not at character selection or in the active game.";
            return false;
        }

        var setReadyMethod = lateJoinType.GetMethod(
            "SetLocalReady",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[] { typeof(bool) },
            null);
        if (setReadyMethod == null)
        {
            error = "Together's character-selection confirmation method is unavailable.";
            return false;
        }

        try
        {
            setReadyMethod.Invoke(null, new object[] { true });
        }
        catch (TargetInvocationException exception)
        {
            error = $"Together could not confirm run readiness: {exception.InnerException?.Message ?? exception.Message}";
            return false;
        }
        catch (Exception exception)
        {
            error = $"Together could not confirm run readiness: {exception.Message}";
            return false;
        }

        var readinessMessage = isHost
            ? "Scenario host confirmed normal-run readiness."
            : "Scenario confirmed the client's character selection.";
        logger.LogInfo(readinessMessage);
        WritePlaybackRunLog(readinessMessage);
        error = null;
        return true;
    }

    private static bool IsGlowfruitBiochemRecipe(Recipe recipe)
    {
        if (recipe?.result == null
            || !recipe.result.isLiquid
            || !string.Equals(recipe.result.id, "biochem", StringComparison.Ordinal)
            || !Mathf.Approximately(recipe.result.resultCondition, 10f)
            || recipe.result.amount != 1
            || recipe.INT != 4
            || recipe.items == null
            || recipe.items.Count != 1)
        {
            return false;
        }

        var ingredient = recipe.items[0];
        return ingredient != null
            && !ingredient.isLiquid
            && string.Equals(ingredient.specificId, "glowplantfruit", StringComparison.Ordinal);
    }

    private int GetInjectedMouseButtonMask()
    {
        var mask = 0;
        foreach (var button in injectedMouseButtonsDown)
        {
            mask |= GetMouseButtonMask(button);
        }

        return mask;
    }

    private static int GetMouseButtonMask(int button)
    {
        switch (button)
        {
            case 0: return 0x0001;
            case 1: return 0x0002;
            case 2: return 0x0010;
            default: throw new ArgumentOutOfRangeException(nameof(button));
        }
    }

    private void StopPlayback(string message, bool isError)
    {
        var wasPlaying = playbackScenario != null;
        ReleaseInjectedInputs();
        (liquidDropTransferRoutine as IDisposable)?.Dispose();
        liquidDropTransferRoutine = null;
        cerealCraftIntermediateLoadout = false;
        cerealCraftLoadoutPrepared = false;
        liquidDrainTestSource = null;
        liquidDrainTestReceiver = null;
        liquidDrainTestExpectedTotal = 0f;
        liquidTransferSourceDeletionItemId = null;
        liquidTransferSourceDeletionStartingAmount = 0f;
        liquidTransferSourceSimulationAfterDeletion = 0f;
        liquidTransferReceiverSimulationAfterDeletion = 0f;
        liquidTransferDropCountAfterDeletion = 0;
        liquidTransferSourceDeletionRequested = false;
        liquidTransferSourceDeletionObserved = false;
        liquidTransferMinigameOpenAfterSourceDeletion = false;
        liquidTransferSimulationCapturedAfterDeletion = false;
        liquidTransferReceiverDeletionItemId = null;
        liquidTransferReceiverDeletionStartingAmount = 0f;
        liquidTransferSourceSimulationAfterReceiverDeletion = 0f;
        liquidTransferReceiverSimulationAfterReceiverDeletion = 0f;
        liquidTransferDropCountAfterReceiverDeletion = 0;
        liquidTransferReceiverDeletionRequested = false;
        liquidTransferReceiverDeletionObserved = false;
        liquidTransferMinigameOpenAfterReceiverDeletion = false;
        liquidTransferSimulationCapturedAfterReceiverDeletion = false;
        playbackScenario = null;
        playbackEventIndex = 0;
        waitingForCondition = false;
        glowfruitPositionTraceActive = false;
        glowfruitRightClickReleaseFrame = -1;
        glowfruitInputClickPending = false;
        glowfruitInputClickSent = false;
        glowfruitInputClickCount = 0;
        glowfruitNextClickFrame = 0;
        glowfruitHandStableUpdateCount = 0;
        glowfruitHandPositionInitialized = false;
        glowfruitSourceStartVerified = false;
        playbackWindow = IntPtr.Zero;
        if (panel)
        {
            panel.SetActive(true);
        }

        SetStatus(message, isError);
        if (wasPlaying)
        {
            logger.LogInfo(message);
            var passed = !isError
                && (message.StartsWith("Replay completed:", StringComparison.Ordinal)
                    || (message.StartsWith("Scenario '", StringComparison.Ordinal)
                        && message.EndsWith("' passed; exiting the game.", StringComparison.Ordinal)));
            WritePlaybackRunLog($"RESULT={(passed ? "PASS" : "FAIL")} {message}");
            ClosePlaybackRunLog();
        }
    }

    private bool TryOpenPlaybackRunLog(string scenarioName, out string error)
    {
        try
        {
            var directory = Path.Combine(
                Application.persistentDataPath,
                "InGameTestRecorder",
                "Runs");
            Directory.CreateDirectory(directory);
            var fileName = $"{scenarioName}-{Process.GetCurrentProcess().Id}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.log";
            var path = Path.Combine(directory, fileName);
            playbackRunLog = new StreamWriter(
                new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite),
                new UTF8Encoding(false))
            {
                AutoFlush = true
            };
            playbackRunLog.WriteLine($"Run log: {path}");
            error = null;
            return true;
        }
        catch (IOException exception)
        {
            error = $"could not create the per-process scenario log: {exception.Message}";
            return false;
        }
        catch (UnauthorizedAccessException exception)
        {
            error = $"could not create the per-process scenario log: {exception.Message}";
            return false;
        }
    }

    private void WritePlaybackRunLog(string message)
    {
        if (playbackRunLog == null)
        {
            return;
        }

        try
        {
            playbackRunLog.WriteLine($"{DateTime.Now:O} {message}");
        }
        catch (IOException exception)
        {
            logger?.LogError($"Writing scenario run log failed: {exception.Message}");
            ClosePlaybackRunLog();
        }
        catch (ObjectDisposedException exception)
        {
            logger?.LogError($"Writing scenario run log failed: {exception.Message}");
            ClosePlaybackRunLog();
        }
    }

    private void ClosePlaybackRunLog()
    {
        try
        {
            playbackRunLog?.Dispose();
        }
        catch (IOException exception)
        {
            logger?.LogError($"Closing scenario run log failed: {exception.Message}");
        }
        finally
        {
            playbackRunLog = null;
        }
    }

    private void ReleaseInjectedInputs()
    {
        foreach (var keyCode in injectedKeysDown.ToArray())
        {
            if (!NativeInput.PostKey(playbackWindow, keyCode, false, out var error))
            {
                logger?.LogError($"Could not release replayed key {keyCode}: {error}");
            }
        }

        foreach (var button in injectedMouseButtonsDown.ToArray())
        {
            var buttonMask = GetInjectedMouseButtonMask() & ~GetMouseButtonMask(button);
            if (!NativeInput.PostMouseButton(
                playbackWindow,
                button,
                false,
                buttonMask,
                playbackMouseX,
                playbackMouseY,
                out var error))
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
            else if (inputEvent.type != WaitForBasicTutorial
                && inputEvent.type != WaitForNonSteamHostGameplay
                && inputEvent.type != WaitForNonSteamMultiplayerPair
                && inputEvent.type != WaitForNonSteamClientLateJoin
                && inputEvent.type != JoinNonSteamClientLateJoin
                && inputEvent.type != WaitForGlowfruitCraftLoadout
                && inputEvent.type != WaitForCerealCraftLoadout
                && inputEvent.type != WaitForCerealCraftVerified
                && inputEvent.type != WaitForGroundGlowfruitDeletionLoadout
                && inputEvent.type != WaitForGroundGlowfruitDeleted
                && inputEvent.type != WaitForBottleCapsTransferLoadout
                && inputEvent.type != WaitForBottleCapsStateChange
                && inputEvent.type != AssertBottleCapsMultiplayerReady
                && inputEvent.type != WaitForInventoryOpen
                && inputEvent.type != OpenInventory
                && inputEvent.type != CaptureScreen
                && inputEvent.type != MinimizeWindow
                && inputEvent.type != WaitForCraftingOpen
                && inputEvent.type != OpenCrafting
                && inputEvent.type != SelectGlowfruitBiochem
                && inputEvent.type != SelectCerealRecipe
                && inputEvent.type != ClickCraftButton
                && inputEvent.type != ClickCerealCraftButton
                && inputEvent.type != WaitForLiquidTransferMinigame
                && inputEvent.type != WaitForLiquidTransferMinigameClosed
                && inputEvent.type != MoveToMiddleGlowfruit
                && inputEvent.type != ClickMiddleGlowfruit
                && inputEvent.type != TrackGlowfruitPositions
                && inputEvent.type != ClickMiddleGlowfruitWithInput
                && inputEvent.type != FinishLiquidTransferMinigame
                && inputEvent.type != PrepareGlowfruitCraftLoadout
                && inputEvent.type != PrepareCerealDirectLoadout
                && inputEvent.type != PrepareCerealIntermediateLoadout
                && inputEvent.type != PrepareMultiGlowfruitCraftLoadout
                && inputEvent.type != PrepareGroundGlowfruitDeletionLoadout
                && inputEvent.type != ArmGlowfruitCraftVerification
                && inputEvent.type != ClickAllGlowfruitSources
                && inputEvent.type != StartGameLiquidDrainTransfer
                && inputEvent.type != FillBiochemContainerNearlyFull
                && inputEvent.type != StartNearFullContainerTransfer
                && inputEvent.type != CloseLiquidTransferMinigameWithoutFinishing
                && inputEvent.type != PrepareLocalGlowfruitCraftLoadout
                && inputEvent.type != StartNearFullLiquidDrainingMinigame
                && inputEvent.type != StartMinibarrelSourceTransfer
                && inputEvent.type != StartFunnelTransfer
                && inputEvent.type != StartSodaCanTransfer
                && inputEvent.type != TeleportLiquidDropsThroughOpeningsAction
                && inputEvent.type != TeleportCerealDropsThroughOpenings
                && inputEvent.type != VerifyGameLiquidDrainTransfer
                && inputEvent.type != VerifyCerealCraft
                && inputEvent.type != VerifyCraftingDisabled
                && inputEvent.type != DeleteLiquidTransferSourceItem
                && inputEvent.type != ObserveLiquidTransferSourceDeletion
                && inputEvent.type != FinishLiquidTransferAfterSourceDeletion
                && inputEvent.type != ReportLiquidTransferSourceDeletionOutcome
                && inputEvent.type != DeleteLiquidTransferReceiverItem
                && inputEvent.type != ObserveLiquidTransferReceiverDeletion
                && inputEvent.type != FinishLiquidTransferAfterReceiverDeletion
                && inputEvent.type != ReportLiquidTransferReceiverDeletionOutcome
                && inputEvent.type != DeleteGroundGlowfruit
                && inputEvent.type != WaitForGlowfruitCraftVerified
                && inputEvent.type != WaitForBottleCapsTransferLoadout
                && inputEvent.type != PrepareBottleCapsTransferLoadout
                && inputEvent.type != UnsealBottleCapsReceiver
                && inputEvent.type != UnsealBottleCapsSourceOne
                && inputEvent.type != UnsealBottleCapsSourceTwo
                && inputEvent.type != AssertBottleCapsSourceBlocksTransfer
                && inputEvent.type != StartBottleCapsTransferOne
                && inputEvent.type != ApplyBottleCapToReceiver
                && inputEvent.type != AssertBottleCapsReceiverBlocksTransfer
                && inputEvent.type != StartBottleCapsTransferTwo
                && inputEvent.type != VerifyBottleCapsTransfer
                && inputEvent.type != ExitGame)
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
            case WaitForBasicTutorial:
            case WaitForNonSteamHostGameplay:
            case WaitForNonSteamMultiplayerPair:
            case WaitForNonSteamClientLateJoin:
            case WaitForGlowfruitCraftLoadout:
            case WaitForCerealCraftLoadout:
            case WaitForCerealCraftVerified:
            case WaitForGroundGlowfruitDeletionLoadout:
            case WaitForGroundGlowfruitDeleted:
            case WaitForBottleCapsTransferLoadout:
            case WaitForBottleCapsStateChange:
            case AssertBottleCapsMultiplayerReady:
            case JoinNonSteamClientLateJoin:
            case WaitForInventoryOpen:
            case WaitForCraftingOpen:
            case OpenInventory:
            case OpenCrafting:
            case SelectGlowfruitBiochem:
            case SelectCerealRecipe:
            case ClickCraftButton:
            case ClickCerealCraftButton:
            case WaitForLiquidTransferMinigame:
            case WaitForLiquidTransferMinigameClosed:
            case MoveToMiddleGlowfruit:
            case ClickMiddleGlowfruit:
            case TrackGlowfruitPositions:
            case ClickMiddleGlowfruitWithInput:
            case FinishLiquidTransferMinigame:
            case PrepareGlowfruitCraftLoadout:
            case PrepareCerealDirectLoadout:
            case PrepareCerealIntermediateLoadout:
            case PrepareMultiGlowfruitCraftLoadout:
            case PrepareGroundGlowfruitDeletionLoadout:
            case ArmGlowfruitCraftVerification:
            case ClickAllGlowfruitSources:
            case StartGameLiquidDrainTransfer:
            case FillBiochemContainerNearlyFull:
            case StartNearFullContainerTransfer:
            case CloseLiquidTransferMinigameWithoutFinishing:
            case PrepareLocalGlowfruitCraftLoadout:
            case StartNearFullLiquidDrainingMinigame:
            case StartMinibarrelSourceTransfer:
            case StartFunnelTransfer:
            case StartSodaCanTransfer:
            case TeleportLiquidDropsThroughOpeningsAction:
            case TeleportCerealDropsThroughOpenings:
            case VerifyGameLiquidDrainTransfer:
            case VerifyCerealCraft:
            case VerifyCraftingDisabled:
            case DeleteLiquidTransferSourceItem:
            case ObserveLiquidTransferSourceDeletion:
            case FinishLiquidTransferAfterSourceDeletion:
            case ReportLiquidTransferSourceDeletionOutcome:
            case DeleteLiquidTransferReceiverItem:
            case ObserveLiquidTransferReceiverDeletion:
            case FinishLiquidTransferAfterReceiverDeletion:
            case ReportLiquidTransferReceiverDeletionOutcome:
            case DeleteGroundGlowfruit:
            case WaitForGlowfruitCraftVerified:
            case PrepareBottleCapsTransferLoadout:
            case UnsealBottleCapsReceiver:
            case UnsealBottleCapsSourceOne:
            case UnsealBottleCapsSourceTwo:
            case AssertBottleCapsSourceBlocksTransfer:
            case StartBottleCapsTransferOne:
            case ApplyBottleCapToReceiver:
            case AssertBottleCapsReceiverBlocksTransfer:
            case StartBottleCapsTransferTwo:
            case VerifyBottleCapsTransfer:
            case CaptureScreen:
            case MinimizeWindow:
            case ExitGame:
                if (fields.Skip(2).Any(field => field.Length != 0))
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
            case WaitForBasicTutorial: return "wait-basic-tutorial";
            case WaitForInventoryOpen: return "wait-inventory-open";
            case WaitForNonSteamMultiplayerPair: return "wait-nonsteam-multiplayer-pair";
            case WaitForNonSteamClientLateJoin: return "wait-nonsteam-client-late-join";
            case JoinNonSteamClientLateJoin: return "join-nonsteam-client-late-join";
            case WaitForGlowfruitCraftLoadout: return "wait-glowfruit-craft-loadout";
            case WaitForCerealCraftLoadout: return "wait-cereal-craft-loadout";
            case WaitForCerealCraftVerified: return "wait-cereal-craft-verified";
            case WaitForGroundGlowfruitDeletionLoadout: return "wait-ground-glowfruit-deletion-loadout";
            case WaitForGroundGlowfruitDeleted: return "wait-ground-glowfruit-deleted";
            case OpenInventory: return "open-inventory";
            case WaitForCraftingOpen: return "wait-crafting-open";
            case OpenCrafting: return "open-crafting";
            case SelectGlowfruitBiochem: return "select-glowfruit-biochem";
            case SelectCerealRecipe: return "select-cereal-recipe";
            case ClickCraftButton: return "click-craft-button";
            case ClickCerealCraftButton: return "click-cereal-craft-button";
            case WaitForLiquidTransferMinigame: return "wait-liquid-transfer-minigame";
            case WaitForLiquidTransferMinigameClosed: return "wait-liquid-transfer-minigame-closed";
            case MoveToMiddleGlowfruit: return "move-to-middle-glowfruit";
            case ClickMiddleGlowfruit: return "click-middle-glowfruit";
            case TrackGlowfruitPositions: return "track-glowfruit-positions";
            case ClickMiddleGlowfruitWithInput: return "click-middle-glowfruit-with-input";
            case PrepareCerealDirectLoadout: return "prepare-cereal-direct-loadout";
            case PrepareCerealIntermediateLoadout: return "prepare-cereal-intermediate-loadout";
            case PrepareMultiGlowfruitCraftLoadout: return "prepare-multi-glowfruit-craft-loadout";
            case PrepareGroundGlowfruitDeletionLoadout: return "prepare-ground-glowfruit-deletion-loadout";
            case ArmGlowfruitCraftVerification: return "arm-glowfruit-craft-verification";
            case ClickAllGlowfruitSources: return "click-all-glowfruit-sources";
            case DeleteGroundGlowfruit: return "delete-ground-glowfruit";
            case WaitForGlowfruitCraftVerified: return "wait-glowfruit-craft-verified";
            case PrepareBottleCapsTransferLoadout: return "prepare-bottle-caps-transfer-loadout";
            case AssertBottleCapsMultiplayerReady: return "assert-bottle-caps-multiplayer-ready";
            case UnsealBottleCapsReceiver: return "unseal-bottle-caps-receiver";
            case UnsealBottleCapsSourceOne: return "unseal-bottle-caps-source-one";
            case UnsealBottleCapsSourceTwo: return "unseal-bottle-caps-source-two";
            case AssertBottleCapsSourceBlocksTransfer: return "assert-bottle-caps-source-blocks-transfer";
            case StartBottleCapsTransferOne: return "start-bottle-caps-transfer-one";
            case ApplyBottleCapToReceiver: return "apply-bottle-cap-to-receiver";
            case AssertBottleCapsReceiverBlocksTransfer: return "assert-bottle-caps-receiver-blocks-transfer";
            case StartBottleCapsTransferTwo: return "start-bottle-caps-transfer-two";
            case VerifyBottleCapsTransfer: return "verify-bottle-caps-transfer";
            case WaitForBottleCapsTransferLoadout: return "wait-bottle-caps-transfer-loadout";
            case WaitForBottleCapsStateChange: return "wait-bottle-caps-state-change";
            case FinishLiquidTransferMinigame: return "finish-liquid-transfer-minigame";
            case StartGameLiquidDrainTransfer: return "start-game-liquid-drain-transfer";
            case FillBiochemContainerNearlyFull: return "fill-biochem-container-nearly-full";
            case StartNearFullContainerTransfer: return "start-near-full-container-transfer";
            case CloseLiquidTransferMinigameWithoutFinishing:
                return "close-liquid-transfer-minigame-without-finishing";
            case PrepareLocalGlowfruitCraftLoadout: return "prepare-local-glowfruit-craft-loadout";
            case StartNearFullLiquidDrainingMinigame:
                return "start-near-full-liquid-draining-minigame";
            case StartMinibarrelSourceTransfer: return "start-minibarrel-source-transfer";
            case StartFunnelTransfer: return "start-funnel-transfer";
            case StartSodaCanTransfer: return "start-soda-can-transfer";
            case TeleportLiquidDropsThroughOpeningsAction: return "teleport-liquid-drops-through-openings";
            case TeleportCerealDropsThroughOpenings: return "teleport-cereal-drops-through-openings";
            case VerifyGameLiquidDrainTransfer: return "verify-game-liquid-drain-transfer";
            case VerifyCerealCraft: return "verify-cereal-craft";
            case VerifyCraftingDisabled: return "verify-crafting-disabled";
            case DeleteLiquidTransferSourceItem: return "delete-liquid-transfer-source-item";
            case ObserveLiquidTransferSourceDeletion: return "observe-liquid-transfer-source-deletion";
            case FinishLiquidTransferAfterSourceDeletion: return "finish-liquid-transfer-after-source-deletion";
            case ReportLiquidTransferSourceDeletionOutcome: return "report-liquid-transfer-source-deletion-outcome";
            case DeleteLiquidTransferReceiverItem: return "delete-liquid-transfer-receiver-item";
            case ObserveLiquidTransferReceiverDeletion: return "observe-liquid-transfer-receiver-deletion";
            case FinishLiquidTransferAfterReceiverDeletion: return "finish-liquid-transfer-after-receiver-deletion";
            case ReportLiquidTransferReceiverDeletionOutcome:
                return "report-liquid-transfer-receiver-deletion-outcome";
            case CaptureScreen: return "capture-screen";
            case MinimizeWindow: return "minimize-window";
            case ExitGame: return "exit";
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
            case "wait-basic-tutorial": type = WaitForBasicTutorial; return true;
            case "wait-nonsteam-host-gameplay": type = WaitForNonSteamHostGameplay; return true;
            case "wait-nonsteam-multiplayer-pair": type = WaitForNonSteamMultiplayerPair; return true;
            case "wait-nonsteam-client-late-join": type = WaitForNonSteamClientLateJoin; return true;
            case "join-nonsteam-client-late-join": type = JoinNonSteamClientLateJoin; return true;
            case "wait-glowfruit-craft-loadout": type = WaitForGlowfruitCraftLoadout; return true;
            case "wait-cereal-craft-loadout": type = WaitForCerealCraftLoadout; return true;
            case "wait-cereal-craft-verified": type = WaitForCerealCraftVerified; return true;
            case "wait-ground-glowfruit-deletion-loadout":
                type = WaitForGroundGlowfruitDeletionLoadout;
                return true;
            case "wait-ground-glowfruit-deleted": type = WaitForGroundGlowfruitDeleted; return true;
            case "wait-inventory-open": type = WaitForInventoryOpen; return true;
            case "open-inventory": type = OpenInventory; return true;
            case "wait-crafting-open": type = WaitForCraftingOpen; return true;
            case "open-crafting": type = OpenCrafting; return true;
            case "select-glowfruit-biochem": type = SelectGlowfruitBiochem; return true;
            case "select-cereal-recipe": type = SelectCerealRecipe; return true;
            case "click-craft-button": type = ClickCraftButton; return true;
            case "click-cereal-craft-button": type = ClickCerealCraftButton; return true;
            case "wait-liquid-transfer-minigame": type = WaitForLiquidTransferMinigame; return true;
            case "wait-liquid-transfer-minigame-closed": type = WaitForLiquidTransferMinigameClosed; return true;
            case "move-to-middle-glowfruit": type = MoveToMiddleGlowfruit; return true;
            case "click-middle-glowfruit": type = ClickMiddleGlowfruit; return true;
            case "track-glowfruit-positions": type = TrackGlowfruitPositions; return true;
            case "click-middle-glowfruit-with-input":
                type = ClickMiddleGlowfruitWithInput;
                return true;
            case "prepare-cereal-direct-loadout": type = PrepareCerealDirectLoadout; return true;
            case "prepare-cereal-intermediate-loadout":
                type = PrepareCerealIntermediateLoadout;
                return true;
            case "prepare-multi-glowfruit-craft-loadout": type = PrepareMultiGlowfruitCraftLoadout; return true;
            case "prepare-ground-glowfruit-deletion-loadout":
                type = PrepareGroundGlowfruitDeletionLoadout;
                return true;
            case "arm-glowfruit-craft-verification": type = ArmGlowfruitCraftVerification; return true;
            case "click-all-glowfruit-sources": type = ClickAllGlowfruitSources; return true;
            case "start-game-liquid-drain-transfer": type = StartGameLiquidDrainTransfer; return true;
            case "fill-biochem-container-nearly-full": type = FillBiochemContainerNearlyFull; return true;
            case "start-near-full-container-transfer": type = StartNearFullContainerTransfer; return true;
            case "close-liquid-transfer-minigame-without-finishing":
                type = CloseLiquidTransferMinigameWithoutFinishing;
                return true;
            case "prepare-local-glowfruit-craft-loadout":
                type = PrepareLocalGlowfruitCraftLoadout;
                return true;
            case "start-near-full-liquid-draining-minigame":
                type = StartNearFullLiquidDrainingMinigame;
                return true;
            case "start-minibarrel-source-transfer": type = StartMinibarrelSourceTransfer; return true;
            case "start-funnel-transfer": type = StartFunnelTransfer; return true;
            case "start-soda-can-transfer": type = StartSodaCanTransfer; return true;
            case "teleport-liquid-drops-through-openings":
                type = TeleportLiquidDropsThroughOpeningsAction;
                return true;
            case "teleport-cereal-drops-through-openings":
                type = TeleportCerealDropsThroughOpenings;
                return true;
            case "verify-game-liquid-drain-transfer": type = VerifyGameLiquidDrainTransfer; return true;
            case "verify-cereal-craft": type = VerifyCerealCraft; return true;
            case "verify-crafting-disabled": type = VerifyCraftingDisabled; return true;
            case "delete-liquid-transfer-source-item": type = DeleteLiquidTransferSourceItem; return true;
            case "observe-liquid-transfer-source-deletion":
                type = ObserveLiquidTransferSourceDeletion;
                return true;
            case "finish-liquid-transfer-after-source-deletion":
                type = FinishLiquidTransferAfterSourceDeletion;
                return true;
            case "report-liquid-transfer-source-deletion-outcome":
                type = ReportLiquidTransferSourceDeletionOutcome;
                return true;
            case "delete-liquid-transfer-receiver-item": type = DeleteLiquidTransferReceiverItem; return true;
            case "observe-liquid-transfer-receiver-deletion":
                type = ObserveLiquidTransferReceiverDeletion;
                return true;
            case "finish-liquid-transfer-after-receiver-deletion":
                type = FinishLiquidTransferAfterReceiverDeletion;
                return true;
            case "report-liquid-transfer-receiver-deletion-outcome":
                type = ReportLiquidTransferReceiverDeletionOutcome;
                return true;
            case "delete-ground-glowfruit": type = DeleteGroundGlowfruit; return true;
            case "wait-glowfruit-craft-verified": type = WaitForGlowfruitCraftVerified; return true;
            case "prepare-bottle-caps-transfer-loadout": type = PrepareBottleCapsTransferLoadout; return true;
            case "assert-bottle-caps-multiplayer-ready": type = AssertBottleCapsMultiplayerReady; return true;
            case "unseal-bottle-caps-receiver": type = UnsealBottleCapsReceiver; return true;
            case "unseal-bottle-caps-source-one": type = UnsealBottleCapsSourceOne; return true;
            case "unseal-bottle-caps-source-two": type = UnsealBottleCapsSourceTwo; return true;
            case "assert-bottle-caps-source-blocks-transfer":
                type = AssertBottleCapsSourceBlocksTransfer;
                return true;
            case "start-bottle-caps-transfer-one": type = StartBottleCapsTransferOne; return true;
            case "apply-bottle-cap-to-receiver": type = ApplyBottleCapToReceiver; return true;
            case "assert-bottle-caps-receiver-blocks-transfer":
                type = AssertBottleCapsReceiverBlocksTransfer;
                return true;
            case "start-bottle-caps-transfer-two": type = StartBottleCapsTransferTwo; return true;
            case "verify-bottle-caps-transfer": type = VerifyBottleCapsTransfer; return true;
            case "wait-bottle-caps-transfer-loadout": type = WaitForBottleCapsTransferLoadout; return true;
            case "wait-bottle-caps-state-change": type = WaitForBottleCapsStateChange; return true;
            case "finish-liquid-transfer-minigame": type = FinishLiquidTransferMinigame; return true;
            case "prepare-glowfruit-craft-loadout": type = PrepareGlowfruitCraftLoadout; return true;
            case "capture-screen": type = CaptureScreen; return true;
            case "minimize-window": type = MinimizeWindow; return true;
            case "exit": type = ExitGame; return true;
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

    private sealed class GlowfruitCraftVerification
    {
        internal Body Body;
        internal readonly List<Item> InitialFruits = new List<Item>();
        internal readonly List<Item> InitialTempContainers = new List<Item>();
        internal int StartedSources;
        internal int ExpectedCraftCount;
        internal float InitialBiochem;
        internal float ExpectedFinalBiochem;
        internal float ExpectedNewContainerBiochem;
        internal float TotalRetained;
        internal bool RequireAllFruitsConsumed;
        internal bool RequireNewTempContainer;
        internal bool ExpectDeletedFruitWithoutCraft;
        internal bool RequireNoNewTempContainer;
        internal bool GroundFruitDeleted;
        internal bool ResultsCaptured;
        internal float NextResultPollTime;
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
        private const uint WindowMessageMouseMove = 0x0200;
        private const uint WindowMessageLeftButtonDown = 0x0201;
        private const uint WindowMessageLeftButtonUp = 0x0202;
        private const uint WindowMessageRightButtonDown = 0x0204;
        private const uint WindowMessageRightButtonUp = 0x0205;
        private const uint WindowMessageMiddleButtonDown = 0x0207;
        private const uint WindowMessageMiddleButtonUp = 0x0208;
        private const uint WindowMessageKeyDown = 0x0100;
        private const uint WindowMessageKeyUp = 0x0101;
        private const uint SetWindowPosNoZOrder = 0x0004;
        private const uint SetWindowPosNoActivate = 0x0010;
        private const uint SetWindowPosShowWindow = 0x0040;
        private const int ShowWindowMinimize = 6;

        internal static bool IsCurrentProcessWindow(IntPtr window)
        {
            if (window == IntPtr.Zero)
            {
                return false;
            }

            GetWindowThreadProcessId(window, out var processId);
            return processId == (uint)Process.GetCurrentProcess().Id;
        }

        internal static bool IsWindow(IntPtr window) => IsWindowHandle(window);

        internal static bool MinimizeWindow(IntPtr window)
        {
            if (!IsCurrentProcessWindow(window))
            {
                return false;
            }

            ShowWindow(window, ShowWindowMinimize);
            return IsWindowMinimized(window);
        }

        internal static IntPtr GetCurrentProcessWindow()
        {
            var process = Process.GetCurrentProcess();
            process.Refresh();
            if (IsCurrentProcessWindow(process.MainWindowHandle))
            {
                return process.MainWindowHandle;
            }

            var result = IntPtr.Zero;
            EnumWindows((window, _) =>
            {
                if (!IsCurrentProcessWindow(window) || !IsWindowVisible(window))
                {
                    return true;
                }

                result = window;
                return false;
            }, IntPtr.Zero);
            return result;
        }

        internal static bool ConfigureTestWindow(IntPtr window, int width, int height, out string error)
        {
            if (!GetWindowRect(window, out var rect))
            {
                error = $"Could not read the game window bounds (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            if (!SetWindowPos(
                window,
                IntPtr.Zero,
                rect.Left,
                rect.Top,
                width,
                height,
                SetWindowPosNoZOrder | SetWindowPosNoActivate | SetWindowPosShowWindow))
            {
                error = $"Could not resize the game window (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            error = null;
            return true;
        }

        internal static bool PostMouseMove(
            IntPtr window,
            float normalizedX,
            float normalizedY,
            int buttonMask,
            out string error)
        {
            return PostMouseMove(
                window,
                normalizedX,
                normalizedY,
                buttonMask,
                out error,
                out _,
                out _);
        }

        internal static bool PostMouseMove(
            IntPtr window,
            float normalizedX,
            float normalizedY,
            int buttonMask,
            out string error,
            out Vector2 clientSize,
            out Vector2 cursorScreenPosition)
        {
            clientSize = Vector2.zero;
            cursorScreenPosition = Vector2.zero;
            if (!GetClientRect(window, out var clientRect))
            {
                error = $"Could not read the game window size (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            var width = clientRect.Right - clientRect.Left;
            var height = clientRect.Bottom - clientRect.Top;
            clientSize = new Vector2(width, height);
            var x = Mathf.Clamp(Mathf.RoundToInt(normalizedX * width), 0, Math.Max(width - 1, 0));
            var y = Mathf.Clamp(Mathf.RoundToInt((1f - normalizedY) * height), 0, Math.Max(height - 1, 0));
            var cursorPoint = new NativePoint { X = x, Y = y };
            if (!ClientToScreen(window, ref cursorPoint))
            {
                error = $"Could not map game client coordinates to the Xvfb screen "
                    + $"(Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            cursorScreenPosition = new Vector2(cursorPoint.X, cursorPoint.Y);
            if (!SetCursorPos(cursorPoint.X, cursorPoint.Y))
            {
                error = $"Could not move the desktop pointer to the game window "
                    + $"(Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            if (!PostMessage(
                window,
                WindowMessageMouseMove,
                new IntPtr(buttonMask),
                MakeLParam(x, y)))
            {
                error = $"Could not post mouse movement to the game window (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            error = null;
            return true;
        }

        internal static bool PostMouseButton(
            IntPtr window,
            int button,
            bool down,
            int buttonMask,
            float normalizedX,
            float normalizedY,
            out string error)
        {
            uint message;
            switch (button)
            {
                case 0: message = down ? WindowMessageLeftButtonDown : WindowMessageLeftButtonUp; break;
                case 1: message = down ? WindowMessageRightButtonDown : WindowMessageRightButtonUp; break;
                case 2: message = down ? WindowMessageMiddleButtonDown : WindowMessageMiddleButtonUp; break;
                default:
                    error = $"Unsupported mouse button {button}.";
                    return false;
            }

            if (!GetClientRect(window, out var clientRect))
            {
                error = $"Could not read the game window size (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            var width = clientRect.Right - clientRect.Left;
            var height = clientRect.Bottom - clientRect.Top;
            var x = Mathf.Clamp(Mathf.RoundToInt(normalizedX * width), 0, Math.Max(width - 1, 0));
            var y = Mathf.Clamp(Mathf.RoundToInt((1f - normalizedY) * height), 0, Math.Max(height - 1, 0));
            var cursorPoint = new NativePoint { X = x, Y = y };
            if (!ClientToScreen(window, ref cursorPoint))
            {
                error = $"Could not map game client coordinates to the desktop "
                    + $"(Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            if (!SetCursorPos(cursorPoint.X, cursorPoint.Y))
            {
                error = $"Could not move the desktop pointer to the game window "
                    + $"(Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            if (!PostMessage(window, WindowMessageMouseMove, new IntPtr(buttonMask), MakeLParam(x, y))
                || !PostMessage(window, message, new IntPtr(buttonMask), MakeLParam(x, y)))
            {
                error = $"Could not post mouse input to the game window (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            error = null;
            return true;
        }

        internal static bool PostKey(IntPtr window, int keyCode, bool down, out string error)
        {
            if (!TryGetVirtualKey(keyCode, out var virtualKey))
            {
                error = $"Unsupported key code {keyCode}.";
                return false;
            }

            if (!PostMessage(
                window,
                down ? WindowMessageKeyDown : WindowMessageKeyUp,
                new IntPtr(virtualKey),
                IntPtr.Zero))
            {
                error = $"Could not post keyboard input to the game window (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            error = null;
            return true;
        }

        private static IntPtr MakeLParam(int x, int y) =>
            new IntPtr((y << 16) | (x & 0xFFFF));

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetClientRect(IntPtr window, out NativeRect rect);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ClientToScreen(IntPtr window, ref NativePoint point);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(
            IntPtr window,
            IntPtr insertAfter,
            int x,
            int y,
            int width,
            int height,
            uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", EntryPoint = "IsWindow", SetLastError = true)]
        private static extern bool IsWindowHandle(IntPtr window);

        [DllImport("user32.dll", EntryPoint = "IsIconic", SetLastError = true)]
        private static extern bool IsWindowMinimized(IntPtr window);

        [DllImport("user32.dll", EntryPoint = "ShowWindow", SetLastError = true)]
        private static extern bool ShowWindow(IntPtr window, int command);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr lParam);

        private delegate bool EnumWindowsCallback(IntPtr window, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }
    }
}
