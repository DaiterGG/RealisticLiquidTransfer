using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RealisticLiquidTransfer.TruePreview
{

internal sealed class TruePreviewBootstrap : MonoBehaviour
{
    private const float ReferenceCapacity = 250f;
    private static readonly LiquidPreset Water =
        new LiquidPreset("water", "Water", new Color(0.20f, 0.64f, 0.95f, 0.86f));
    private static readonly LiquidPreset Oil =
        new LiquidPreset("oil", "Oil", new Color(0.96f, 0.72f, 0.18f, 0.9f));
    private static readonly LiquidPreset Milk =
        new LiquidPreset("milk", "Milk", new Color(0.94f, 0.96f, 0.99f, 0.95f));
    private static readonly LiquidPreset Coffee =
        new LiquidPreset("coffee", "Coffee", new Color(0.38f, 0.18f, 0.08f, 0.92f));
    private static readonly PreviewScenario[] Scenarios =
    {
        new PreviewScenario(
            "Bottle to jug",
            "Pour water from a full jug into an empty bottle.",
            "waterbottle",
            500f,
            0f,
            Water,
            "waterjug",
            2000f,
            1000f,
            Water),
        new PreviewScenario(
            "Water + oil",
            "Transfer oil into a partly filled water bottle and observe density layering.",
            "waterbottle",
            500f,
            250f,
            Water,
            "waterjug",
            2000f,
            750f,
            Oil),
        new PreviewScenario(
            "Can to canteen",
            "Move coffee from a canteen into a narrow soda can.",
            "sodacan",
            350f,
            0f,
            Water,
            "canteen",
            500f,
            300f,
            Coffee),
        new PreviewScenario(
            "Barrel pour",
            "Pour a large water load from a barrel into a partly filled jug.",
            "default351-2000",
            2000f,
            750f,
            Milk,
            "minibarreltop",
            5000f,
            3500f,
            Water)
    };
    private static readonly Dictionary<string, Sprite> ContainerSpriteCache =
        new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

    private Canvas canvas;
    private RectTransform contentRoot;
    private RectTransform simulationRoot;
    private RectTransform[] containerTransforms;
    private ContainerBoundaryData[] containerBoundaries;
    private ContainerRotationState[] containerRotationStates;
    private readonly ContainerRotationController rotationController =
        new ContainerRotationController();
    private LiquidSimulation liquidSimulation;
    private Text receiverAmountText;
    private Text sourceAmountText;
    private Text statusText;
    private Text scenarioDescriptionText;
    private Button pauseButton;
    private Button surfaceShaderButton;
    private Button[] scenarioButtons;
    private float fitScale;
    private float amountRefreshTimer;
    private int heldContainerIndex = -1;
    private int rotatingContainerIndex = -1;
    private Vector2 heldOffset;
    private Vector2 lastContentSize;
    private int selectedScenarioIndex;
    private bool paused;
    private bool surfaceShaderRequested = true;

    private readonly float[] liquidAmounts = new float[2];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreatePreview()
    {
        if (FindObjectOfType<TruePreviewBootstrap>())
        {
            return;
        }

        new GameObject("TruePreview").AddComponent<TruePreviewBootstrap>();
    }

    private void Start()
    {
        try
        {
            LiquidShaderAssets.Load();
        }
        catch (Exception exception)
        {
            Debug.LogError($"[TruePreview] Could not load liquid shader bundle: {exception}");
        }

        Application.targetFrameRate = 60;
        CreateUi();
        BuildSimulation();
    }

    private void Update()
    {
        if (liquidSimulation == null)
        {
            return;
        }

        if ((contentRoot.rect.size - lastContentSize).sqrMagnitude > 16f)
        {
            BuildSimulation();
        }

        HandleKeyboard();
        HandleContainerInput();
        if (!paused)
        {
            liquidSimulation.Tick(Time.unscaledDeltaTime);
        }

        amountRefreshTimer -= Time.unscaledDeltaTime;
        if (amountRefreshTimer <= 0f)
        {
            amountRefreshTimer = 0.1f;
            UpdateAmounts();
        }
    }

    private void OnDestroy()
    {
        if (simulationRoot)
        {
            Destroy(simulationRoot.gameObject);
        }

        if (canvas)
        {
            Destroy(canvas.gameObject);
        }

        LiquidShaderAssets.Unload();

        foreach (var sprite in ContainerSpriteCache.Values)
        {
            if (sprite)
            {
                Destroy(sprite);
            }
        }

        ContainerSpriteCache.Clear();
    }

    private void CreateUi()
    {
        if (!FindObjectOfType<EventSystem>())
        {
            new GameObject(
                "EventSystem",
                typeof(EventSystem),
                typeof(StandaloneInputModule));
        }

        var canvasObject = new GameObject(
            "PreviewCanvas",
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0.5f;

        var canvasRect = canvasObject.GetComponent<RectTransform>();
        CreatePanel(canvasRect, "Backdrop", new Color(0.035f, 0.055f, 0.08f, 1f), true);

        contentRoot = CreateRect(canvasRect, "SimulationViewport");
        contentRoot.anchorMin = Vector2.zero;
        contentRoot.anchorMax = Vector2.one;
        contentRoot.offsetMin = new Vector2(0f, 92f);
        contentRoot.offsetMax = new Vector2(0f, -138f);

        var header = CreateRect(canvasRect, "Header");
        header.anchorMin = new Vector2(0f, 1f);
        header.anchorMax = Vector2.one;
        header.pivot = new Vector2(0.5f, 1f);
        header.sizeDelta = new Vector2(0f, 138f);
        CreatePanel(header, "HeaderTint", new Color(0.06f, 0.1f, 0.14f, 0.96f), true);

        var footer = CreateRect(canvasRect, "Controls");
        footer.anchorMin = Vector2.zero;
        footer.anchorMax = new Vector2(1f, 0f);
        footer.pivot = new Vector2(0.5f, 0f);
        footer.sizeDelta = new Vector2(0f, 126f);
        CreatePanel(footer, "FooterTint", new Color(0.06f, 0.1f, 0.14f, 0.96f), true);

        CreateText(
            header,
            "Title",
            "REALISTIC LIQUID TRANSFER",
            27,
            Color.white,
            new Vector2(-470f, -37f),
            new Vector2(560f, 42f),
            TextAnchor.MiddleLeft);
        scenarioDescriptionText = CreateText(
            header,
            "Subtitle",
            string.Empty,
            16,
            new Color(0.63f, 0.76f, 0.84f),
            new Vector2(-470f, -79f),
            new Vector2(560f, 28f),
            TextAnchor.MiddleLeft);

        receiverAmountText = CreateText(
            header,
            "ReceiverAmount",
            string.Empty,
            19,
            new Color(0.5f, 0.87f, 1f),
            new Vector2(190f, -45f),
            new Vector2(300f, 48f),
            TextAnchor.MiddleCenter);
        sourceAmountText = CreateText(
            header,
            "SourceAmount",
            string.Empty,
            19,
            new Color(1f, 0.82f, 0.47f),
            new Vector2(490f, -45f),
            new Vector2(320f, 48f),
            TextAnchor.MiddleCenter);
        statusText = CreateText(
            header,
            "Status",
            string.Empty,
            15,
            Color.white,
            new Vector2(255f, -94f),
            new Vector2(510f, 28f),
            TextAnchor.MiddleCenter);

        CreateText(
            footer,
            "Help",
            "Left-drag: move     Right-drag: tilt     R: reset     Space: pause",
            15,
            new Color(0.76f, 0.84f, 0.9f),
            new Vector2(0f, 108f),
            new Vector2(800f, 24f),
            TextAnchor.MiddleCenter);
        scenarioButtons = new Button[Scenarios.Length];
        var scenarioSpacing = 238f;
        var firstScenarioX = -scenarioSpacing * (Scenarios.Length - 1) * 0.5f;
        for (var i = 0; i < Scenarios.Length; i++)
        {
            var scenarioIndex = i;
            scenarioButtons[i] = CreateButton(
                footer,
                $"{i + 1}: {Scenarios[i].Name}",
                new Vector2(firstScenarioX + scenarioSpacing * i, 73f),
                () => SelectScenario(scenarioIndex),
                new Vector2(224f, 34f),
                13);
        }

        CreateButton(footer, "Reset Scenario", new Vector2(-110f, 30f), ResetSimulation);
        pauseButton = CreateButton(footer, "Pause", new Vector2(110f, 30f), TogglePause);
        surfaceShaderButton = CreateButton(
            footer,
            "Shaders: ON",
            new Vector2(340f, 30f),
            ToggleSurfaceShaders,
            new Vector2(210f, 42f));
        UpdateScenarioButtons();
        UpdateSurfaceShaderButton();
    }

    private void BuildSimulation()
    {
        Canvas.ForceUpdateCanvases();
        heldContainerIndex = -1;
        rotatingContainerIndex = -1;
        paused = false;
        if (pauseButton)
        {
            var pauseLabel = pauseButton.GetComponentInChildren<Text>();
            if (pauseLabel)
            {
                pauseLabel.text = "Pause";
            }
        }

        if (simulationRoot)
        {
            Destroy(simulationRoot.gameObject);
        }

        simulationRoot = CreateRect(contentRoot, "LiquidSimulationRoot");
        simulationRoot.anchorMin = new Vector2(0.5f, 0.5f);
        simulationRoot.anchorMax = new Vector2(0.5f, 0.5f);
        simulationRoot.pivot = new Vector2(0.5f, 0.5f);
        simulationRoot.sizeDelta = contentRoot.rect.size;

        var scenario = Scenarios[selectedScenarioIndex];
        var receiverSprite = LoadContainerSprite(scenario.ReceiverSpriteName);
        var sourceSprite = LoadContainerSprite(scenario.SourceSpriteName);
        var receiverBoundary = GetBoundary(scenario.ReceiverSpriteName);
        var sourceBoundary = GetBoundary(scenario.SourceSpriteName);
        var referenceArea = EstimateArea(GetBoundary("default").WallCenterlinePoints);
        var receiverTransform = CreateContainer(
            simulationRoot,
            "ReceivingContainer",
            receiverSprite,
            receiverBoundary,
            scenario.ReceiverCapacity,
            referenceArea);
        var sourceTransform = CreateContainer(
            simulationRoot,
            "SourceContainer",
            sourceSprite,
            sourceBoundary,
            scenario.SourceCapacity,
            referenceArea);

        LiquidContainerLayout.PositionContainersSideBySide(
            receiverTransform,
            receiverBoundary.OpeningPosition,
            sourceTransform,
            sourceBoundary.OpeningPosition);
        fitScale = LiquidContainerLayout.GetFitScale(
            contentRoot,
            simulationRoot,
            receiverTransform,
            sourceTransform);
        simulationRoot.localScale = Vector3.one * fitScale;
        containerTransforms = new[] { receiverTransform, sourceTransform };
        containerBoundaries = new[] { receiverBoundary, sourceBoundary };
        containerRotationStates = new[]
        {
            new ContainerRotationState(),
            new ContainerRotationState()
        };

        liquidSimulation = new LiquidSimulation(
            simulationRoot,
            receiverTransform,
            receiverBoundary.WallCenterlinePoints,
            scenario.ReceiverCapacity,
            sourceTransform,
            sourceBoundary.WallCenterlinePoints,
            scenario.SourceCapacity,
            scenario.ReceiverAmount,
            scenario.SourceAmount,
            CreateProfile(scenario.ReceiverAmount, scenario.ReceiverLiquid),
            CreateProfile(scenario.SourceAmount, scenario.SourceLiquid),
            LiquidSimulation.DefaultPackingTenths / 100f,
            firstOpeningWidth: receiverBoundary.OpeningWidth,
            secondOpeningWidth: sourceBoundary.OpeningWidth,
            firstOpeningLeft: GetOpeningEdge(receiverBoundary, -1f),
            firstOpeningRight: GetOpeningEdge(receiverBoundary, 1f),
            secondOpeningLeft: GetOpeningEdge(sourceBoundary, -1f),
            secondOpeningRight: GetOpeningEdge(sourceBoundary, 1f));
        liquidSimulation.ConfigureForMinigame(false);
        liquidSimulation.SetSurfaceShaderEnabled(surfaceShaderRequested);
        lastContentSize = contentRoot.rect.size;
        amountRefreshTimer = 0f;
        UpdateAmounts();
        UpdateSurfaceShaderButton();
    }

    private RectTransform CreateContainer(
        RectTransform parent,
        string objectName,
        Sprite sprite,
        ContainerBoundaryData boundary,
        float capacity,
        double referenceArea)
    {
        var area = EstimateArea(boundary.WallCenterlinePoints);
        if (!LiquidContainerLayout.TryGetAreaScaledScale(
                capacity,
                ReferenceCapacity,
                referenceArea,
                area,
                out var scale))
        {
            throw new System.InvalidOperationException(
                $"Could not calculate the preview scale for container '{sprite.name}'.");
        }

        var container = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)).GetComponent<Image>();
        container.transform.SetParent(parent, false);
        container.sprite = sprite;
        container.preserveAspect = false;
        container.raycastTarget = false;
        container.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        container.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        container.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        container.rectTransform.sizeDelta = sprite.rect.size;
        container.rectTransform.localScale = Vector3.one * scale;
        return container.rectTransform;
    }

    private void HandleKeyboard()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            ResetSimulation();
        }
        else if (Input.GetKeyDown(KeyCode.Space))
        {
            TogglePause();
        }
    }

    private void HandleContainerInput()
    {
        if (!TryGetSimulationPointer(out var pointer))
        {
            return;
        }

        var eventSystem = EventSystem.current;
        if (Input.GetMouseButtonDown(0)
            && (eventSystem == null || !eventSystem.IsPointerOverGameObject()))
        {
            heldContainerIndex = GetContainerAtPoint(pointer);
            if (heldContainerIndex >= 0)
            {
                heldOffset = containerTransforms[heldContainerIndex].anchoredPosition - pointer;
                containerTransforms[heldContainerIndex].SetAsLastSibling();
            }
        }

        if (Input.GetMouseButtonDown(1)
            && (eventSystem == null || !eventSystem.IsPointerOverGameObject()))
        {
            rotatingContainerIndex = GetContainerAtPoint(pointer);
            if (rotatingContainerIndex >= 0)
            {
                var container = containerTransforms[rotatingContainerIndex];
                var boundary = containerBoundaries[rotatingContainerIndex];
                rotationController.Begin(
                    container,
                    pointer,
                    boundary.WallCenterlinePoints,
                    GetOpeningEdge(boundary, -1f),
                    GetOpeningEdge(boundary, 1f),
                    containerRotationStates[rotatingContainerIndex]);
                container.SetAsLastSibling();
            }
        }

        if (heldContainerIndex >= 0 && Input.GetMouseButton(0))
        {
            var containerIndex = heldContainerIndex;
            var container = containerTransforms[containerIndex];
            ContainerMovementSystem.TryMove(
                container,
                pointer + heldOffset,
                () => WouldOverlapOtherContainer(containerIndex),
                out _,
                out _);
            liquidSimulation.RefreshContainerGeometry(container);
        }

        if (rotatingContainerIndex >= 0 && Input.GetMouseButton(1))
        {
            var containerIndex = rotatingContainerIndex;
            var container = containerTransforms[rotatingContainerIndex];
            rotationController.Rotate(
                pointer,
                () => WouldOverlapOtherContainer(containerIndex));
            liquidSimulation.RefreshContainerGeometry(container);
        }

        if (Input.GetMouseButtonUp(0))
        {
            heldContainerIndex = -1;
        }

        if (Input.GetMouseButtonUp(1))
        {
            rotatingContainerIndex = -1;
        }
    }

    private bool WouldOverlapOtherContainer(int movingIndex)
    {
        var otherIndex = movingIndex == 0 ? 1 : 0;
        var movingTransform = containerTransforms[movingIndex];
        var otherTransform = containerTransforms[otherIndex];
        var movingBoundary = containerBoundaries[movingIndex];
        var otherBoundary = containerBoundaries[otherIndex];
        return ContainerShapeCollision.ContainerWallsIntersect(
            movingBoundary.WallCenterlinePoints,
            movingTransform.anchoredPosition,
            movingTransform.localScale.x,
            movingTransform.localEulerAngles.z,
            movingBoundary.OpeningWidth * Mathf.Abs(movingTransform.localScale.x),
            otherBoundary.WallCenterlinePoints,
            otherTransform.anchoredPosition,
            otherTransform.localScale.x,
            otherTransform.localEulerAngles.z,
            otherBoundary.OpeningWidth * Mathf.Abs(otherTransform.localScale.x));
    }

    private int GetContainerAtPoint(Vector2 point)
    {
        if (liquidSimulation.ContainsContainer(1, point))
        {
            return 1;
        }

        return liquidSimulation.ContainsContainer(0, point) ? 0 : -1;
    }

    private bool TryGetSimulationPointer(out Vector2 point)
    {
        point = Vector2.zero;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                contentRoot,
                Input.mousePosition,
                canvas.worldCamera,
                out var contentPoint))
        {
            return false;
        }

        point = contentPoint / Mathf.Max(fitScale, 0.01f);
        return true;
    }

    private void UpdateAmounts()
    {
        if (liquidSimulation == null)
        {
            return;
        }

        liquidSimulation.GetContainerLiquidAmounts(liquidAmounts);
        var scenario = Scenarios[selectedScenarioIndex];
        receiverAmountText.text =
            $"RECEIVER   {liquidAmounts[0]:F0} ml / {scenario.ReceiverCapacity:F0} ml";
        sourceAmountText.text =
            $"SOURCE   {liquidAmounts[1]:F0} ml / {scenario.SourceCapacity:F0} ml";
        statusText.text =
            $"{selectedScenarioIndex + 1}/{Scenarios.Length}  {scenario.Name}  "
            + $"{scenario.SourceLiquid.Name} -> {scenario.ReceiverLiquid.Name}  "
            + $"|  {liquidSimulation.Count} liquid units";
        scenarioDescriptionText.text = scenario.Description;
        UpdateScenarioButtons();

        if (paused)
        {
            statusText.text += "  |  PAUSED";
        }
    }

    private void ResetSimulation()
    {
        BuildSimulation();
    }

    private void SelectScenario(int scenarioIndex)
    {
        if ((uint)scenarioIndex >= Scenarios.Length)
        {
            throw new System.ArgumentOutOfRangeException(nameof(scenarioIndex));
        }

        selectedScenarioIndex = scenarioIndex;
        BuildSimulation();
    }

    private void TogglePause()
    {
        paused = !paused;
        if (pauseButton)
        {
            var label = pauseButton.GetComponentInChildren<Text>();
            if (label)
            {
                label.text = paused ? "Resume" : "Pause";
            }
        }

        UpdateAmounts();
    }

    private void ToggleSurfaceShaders()
    {
        if (liquidSimulation == null || !liquidSimulation.SurfaceShaderAvailable)
        {
            return;
        }

        surfaceShaderRequested = !liquidSimulation.SurfaceShaderEnabled;
        liquidSimulation.SetSurfaceShaderEnabled(surfaceShaderRequested);
        UpdateSurfaceShaderButton();
    }

    private void UpdateSurfaceShaderButton()
    {
        if (!surfaceShaderButton)
        {
            return;
        }

        var available = liquidSimulation != null && liquidSimulation.SurfaceShaderAvailable;
        surfaceShaderButton.interactable = available;
        var label = surfaceShaderButton.GetComponentInChildren<Text>();
        if (label)
        {
            label.text = !available
                ? "Shaders unavailable"
                : $"Shaders: {(liquidSimulation.SurfaceShaderEnabled ? "ON" : "OFF")}";
        }
    }

    private static Sprite LoadContainerSprite(string spriteName)
    {
        if (ContainerSpriteCache.TryGetValue(spriteName, out var cachedSprite) && cachedSprite)
        {
            return cachedSprite;
        }

        var sourceSprite = Resources.Load<Sprite>($"PreviewContainers/{spriteName}");
        if (!sourceSprite)
        {
            throw new System.InvalidOperationException(
                $"Preview sprite '{spriteName}.png' is missing. Run TruePreview\\Open.ps1.");
        }

        var texture = sourceSprite.texture;
        var pixels = texture.GetPixels32();
        if (!TryFindVisiblePixelBounds(
                pixels,
                texture.width,
                texture.height,
                out var visibleBounds))
        {
            throw new System.InvalidOperationException(
                $"Preview sprite '{spriteName}.png' contains no visible pixels.");
        }

        var sprite = Sprite.Create(
            texture,
            new Rect(
                visibleBounds.x,
                visibleBounds.y,
                visibleBounds.width,
                visibleBounds.height),
            new Vector2(0.5f, 0.5f),
            sourceSprite.pixelsPerUnit);
        sprite.name = sourceSprite.name;
        ContainerSpriteCache[spriteName] = sprite;
        return sprite;
    }

    private static bool TryFindVisiblePixelBounds(
        Color32[] pixels,
        int width,
        int height,
        out RectInt bounds)
    {
        var minimumX = width;
        var minimumY = height;
        var maximumX = -1;
        var maximumY = -1;
        for (var y = 0; y < height; y++)
        {
            var rowStart = y * width;
            for (var x = 0; x < width; x++)
            {
                if (pixels[rowStart + x].a < 32)
                {
                    continue;
                }

                minimumX = Math.Min(minimumX, x);
                minimumY = Math.Min(minimumY, y);
                maximumX = Math.Max(maximumX, x);
                maximumY = Math.Max(maximumY, y);
            }
        }

        if (maximumX < minimumX || maximumY < minimumY)
        {
            bounds = default;
            return false;
        }

        bounds = new RectInt(
            minimumX,
            minimumY,
            maximumX - minimumX + 1,
            maximumY - minimumY + 1);
        return true;
    }

    private static ContainerBoundaryData GetBoundary(string spriteName)
    {
        if (!GeneratedContainerBoundaryCatalog.TryGet(spriteName, out var boundary)
            || !boundary.HasOpening
            || boundary.WallCenterlinePoints.Length < 3)
        {
            throw new System.InvalidOperationException(
                $"Generated container boundary '{spriteName}' is missing or incomplete.");
        }

        return boundary;
    }

    private static Vector2 GetOpeningEdge(ContainerBoundaryData boundary, float side)
    {
        return boundary.OpeningPosition
            + new Vector2(boundary.OpeningWidth * 0.5f * side, 0f);
    }

    private static LiquidProfileEntry[] CreateProfile(float amount, LiquidPreset liquid)
    {
        return amount > 0f
            ? new[] { new LiquidProfileEntry(liquid.Id, amount, liquid.Color) }
            : System.Array.Empty<LiquidProfileEntry>();
    }

    private void UpdateScenarioButtons()
    {
        if (scenarioButtons == null)
        {
            return;
        }

        for (var i = 0; i < scenarioButtons.Length; i++)
        {
            scenarioButtons[i].image.color = i == selectedScenarioIndex
                ? new Color(0.12f, 0.48f, 0.58f, 1f)
                : new Color(0.12f, 0.34f, 0.48f, 1f);
        }
    }

    private static double EstimateArea(Vector2[] outline)
    {
        var twiceArea = 0d;
        for (var i = 0; i < outline.Length; i++)
        {
            var current = outline[i];
            var next = outline[(i + 1) % outline.Length];
            twiceArea += (double)current.x * next.y - (double)next.x * current.y;
        }

        return System.Math.Abs(twiceArea) * 0.5d;
    }

    private static RectTransform CreateRect(RectTransform parent, string objectName)
    {
        var rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static Image CreatePanel(
        RectTransform parent,
        string objectName,
        Color color,
        bool stretch)
    {
        var image = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        var rect = image.rectTransform;
        if (stretch)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        return image;
    }

    private static Text CreateText(
        RectTransform parent,
        string objectName,
        string value,
        int fontSize,
        Color color,
        Vector2 position,
        Vector2 size,
        TextAnchor alignment)
    {
        var text = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(parent, false);
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = fontSize;
        text.color = color;
        text.text = value;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        text.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        text.rectTransform.anchoredPosition = position;
        text.rectTransform.sizeDelta = size;
        return text;
    }

    private static Button CreateButton(
        RectTransform parent,
        string label,
        Vector2 position,
        UnityEngine.Events.UnityAction onClick,
        Vector2? size = null,
        int fontSize = 16)
    {
        var buttonObject = new GameObject(
            label,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        var button = buttonObject.GetComponent<Button>();
        var buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.SetParent(parent, false);
        button.image.color = new Color(0.12f, 0.34f, 0.48f, 1f);
        button.targetGraphic = button.image;
        buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = position;
        buttonRect.sizeDelta = size ?? new Vector2(190f, 42f);
        CreateText(
            buttonRect,
            "Label",
            label,
            fontSize,
            Color.white,
            Vector2.zero,
            buttonRect.sizeDelta,
            TextAnchor.MiddleCenter);
        button.onClick.AddListener(onClick);
        return button;
    }

    private readonly struct LiquidPreset
    {
        internal LiquidPreset(string id, string name, Color color)
        {
            Id = id;
            Name = name;
            Color = color;
        }

        internal string Id { get; }
        internal string Name { get; }
        internal Color Color { get; }
    }

    private readonly struct PreviewScenario
    {
        internal PreviewScenario(
            string name,
            string description,
            string receiverSpriteName,
            float receiverCapacity,
            float receiverAmount,
            LiquidPreset receiverLiquid,
            string sourceSpriteName,
            float sourceCapacity,
            float sourceAmount,
            LiquidPreset sourceLiquid)
        {
            Name = name;
            Description = description;
            ReceiverSpriteName = receiverSpriteName;
            ReceiverCapacity = receiverCapacity;
            ReceiverAmount = receiverAmount;
            ReceiverLiquid = receiverLiquid;
            SourceSpriteName = sourceSpriteName;
            SourceCapacity = sourceCapacity;
            SourceAmount = sourceAmount;
            SourceLiquid = sourceLiquid;
        }

        internal string Name { get; }
        internal string Description { get; }
        internal string ReceiverSpriteName { get; }
        internal float ReceiverCapacity { get; }
        internal float ReceiverAmount { get; }
        internal LiquidPreset ReceiverLiquid { get; }
        internal string SourceSpriteName { get; }
        internal float SourceCapacity { get; }
        internal float SourceAmount { get; }
        internal LiquidPreset SourceLiquid { get; }
    }
}
}
