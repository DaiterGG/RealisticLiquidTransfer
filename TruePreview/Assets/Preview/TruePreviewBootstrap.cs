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
    private const string SingleAngledDropScenarioId = "angled-single-container-drop";
    private const string PreviousJunctionScenarioId = "angled-opening-wall-kick-repro";
    private const string SelectedScenarioPreference = "RealisticLiquidTransfer.TruePreview.SelectedScenario";
    private const string OpacityTransitionWidthPreference =
        "RealisticLiquidTransfer.TruePreview.OpacityTransitionWidthSlider";
    private const float OpacityTransitionWidthSliderMaximum = 1000f;
    private const string PreviewScalePreference =
        "RealisticLiquidTransfer.TruePreview.PreviewScaleSlider";
    private const float PreviewScaleSliderMaximum = 1000f;
    private const string MoldRingVariationPreference =
        "RealisticLiquidTransfer.TruePreview.MoldRingVariationSlider";
    private const string MoldCircleCoveragePreference =
        "RealisticLiquidTransfer.TruePreview.MoldCircleCoverageSlider";
    private const string DropSizeMultiplierPreference =
        "RealisticLiquidTransfer.TruePreview.DropSizeMultiplierSlider.v2";
    private const float MoldRingVariationSliderMaximum = 3000f;
    private const float MoldSliderMaximum = 1000f;
    private const float DropSizeSliderMaximum = 1000f;
    private const float GlowfruitJarCapacityMinimum = 100f;
    private const float GlowfruitJarCapacityMaximum = 2000f;
    private const float GlowfruitJarFillAmountMaximum = GlowfruitJarCapacityMaximum;
    private const float DefaultGlowfruitJarCapacity = 1000f;
    private const float DefaultGlowfruitJarFillAmount = 500f;
    private const string SingleGlowfruitScenarioId = "glowfruit-biochem-1";
    private const string GlowfruitJarScenarioId = "glowfruit-biochem-emptyjar-1";
    private const string GlowfruitJarCapacityPreference =
        "RealisticLiquidTransfer.TruePreview.GlowfruitJarCapacity";
    private const string GlowfruitJarFillAmountPreference =
        "RealisticLiquidTransfer.TruePreview.GlowfruitJarFillAmount";
    private const float MinimumDropSizeMultiplier = 0.1f;
    private const float MaximumDropSizeMultiplier = 10f;
    private const float DefaultMoldRingVariationSliderValue = 0f;
    private const float DefaultMoldCircleCoverageSliderValue = 250f;
    private const float MinimumZoomFactor = 0.5f;
    private const float MaximumZoomFactor = 4f;
    private const float ZoomStep = 1.15f;
    private const float GlowfruitSequenceDurationSeconds = 2f;
    private const float GlowfruitDropContainerIgnoreDelaySeconds = 1f;
    private const int GlowfruitSequenceMilliliters = 10;
    private const int FruitAudioClipCount = 3;
    private static readonly LiquidPreset[] GameRegistryLiquids =
    {
        new LiquidPreset("water", "Water", new Color32(117, 209, 255, 255)),
        new LiquidPreset("carbonatedwater", "Carbonated Water", new Color32(102, 166, 255, 255)),
        new LiquidPreset("lrdserum", "LRD Serum", new Color32(212, 203, 135, 255)),
        new LiquidPreset("morphine", "Morphine", new Color(0.588f, 0.482f, 0.373f)),
        new LiquidPreset("biochem", "Biochem", new Color(0.702f, 1f, 0.145f)),
        new LiquidPreset("opium", "Opium", new Color(1f, 0.922f, 0.318f)),
        new LiquidPreset("painkillers", "Painkillers", new Color(1f, 1f, 1f)),
        new LiquidPreset("heroin", "Heroin", new Color(0.92f, 0.92f, 0.92f)),
        new LiquidPreset("naloxone", "Naloxone", new Color(0.91f, 0.847f, 0.745f)),
        new LiquidPreset("naltrexone", "Naltrexone", new Color(1f, 1f, 1f)),
        new LiquidPreset("ceftriaxone", "Ceftriaxone", new Color(0.275f, 0.812f, 0.188f)),
        new LiquidPreset("fentanyl", "Fentanyl", new Color(0.341f, 0.949f, 1f)),
        new LiquidPreset("ketchup", "Ketchup", new Color32(255, 43, 43, 255)),
        new LiquidPreset("milk", "Milk", new Color32(255, 255, 255, 255)),
        new LiquidPreset("chloroform", "Chloroform", new Color32(186, 209, 167, 255)),
        new LiquidPreset("highgradestimulant", "High-grade stimulant", new Color32(255, 255, 255, 255)),
        new LiquidPreset("midgradestimulant", "Mid-grade stimulant", new Color32(209, 209, 209, 255)),
        new LiquidPreset("lowgradestimulant", "Low-grade stimulant", new Color32(144, 144, 144, 255)),
        new LiquidPreset("applejuice", "Apple juice", new Color32(197, 255, 97, 255)),
        new LiquidPreset("orangejuice", "Orange juice", new Color32(255, 137, 41, 255)),
        new LiquidPreset("lemonade", "Lemonade", new Color32(255, 247, 97, 255)),
        new LiquidPreset("urine", "Urine", new Color32(255, 218, 84, 255)),
        new LiquidPreset("icetea", "Iced tea", new Color32(250, 135, 52, 255)),
        new LiquidPreset("soup", "Soup", new Color32(125, 81, 0, 255)),
        new LiquidPreset("chocolatemilk", "Chocolate milk", new Color32(143, 92, 55, 255)),
        new LiquidPreset("cereal", "Cereal", new Color32(255, 219, 156, 255)),
        new LiquidPreset("coffee", "Coffee", new Color32(80, 50, 30, 255)),
        new LiquidPreset("energydrink", "Energy drink", new Color32(187, 0, 255, 255)),
        new LiquidPreset("sportsdrink", "Sports drink", new Color32(10, 59, 255, 255)),
        new LiquidPreset("oliveoil", "Olive oil", new Color32(129, 135, 7, 200)),
        new LiquidPreset("hotsauce", "Hot sauce", new Color32(255, 0, 0, 200)),
        new LiquidPreset("icecream", "Ice cream", new Color32(237, 255, 189, 255)),
        new LiquidPreset("yogurt", "Yogurt", new Color32(213, 235, 240, 255)),
        new LiquidPreset("mold", "Mold", new Color32(63, 79, 50, 255)),
        new LiquidPreset("powderedmilk", "Powdered milk", new Color32(242, 242, 242, 255)),
        new LiquidPreset("radwater", "Rad water", new Color32(121, 224, 221, 255)),
        new LiquidPreset("mercury", "Mercury", new Color32(77, 77, 77, 255)),
        new LiquidPreset("soda", "Soda", new Color32(112, 94, 73, 255)),
        new LiquidPreset("alcohol", "Alcohol", new Color32(118, 230, 103, 255)),
        new LiquidPreset("bleach", "Bleach", new Color32(255, 255, 255, 255)),
        new LiquidPreset("reliefcream", "Relief cream", new Color32(189, 91, 201, 255)),
        new LiquidPreset("localanesthetic", "Local anesthetic", new Color32(206, 186, 255, 170)),
        new LiquidPreset("woundglue", "Wound glue", new Color32(201, 201, 201, 255)),
        new LiquidPreset("braingrow", "Brain grow", new Color32(192, 83, 94, 255)),
        new LiquidPreset("mindwipe", "Mindwipe", new Color32(33, 72, 94, 255)),
        new LiquidPreset("antidepressants", "Antidepressants", new Color32(100, 161, 133, 146)),
        new LiquidPreset("antibiotics", "Antibiotics", new Color32(158, 93, 236, 255)),
        new LiquidPreset("antivenom", "Antivenom", new Color32(77, 255, 112, 255)),
        new LiquidPreset("antiserum", "Antiserum", new Color32(117, 62, 93, 201)),
        new LiquidPreset("keratinbooster", "Keratin booster", new Color32(255, 209, 84, 201)),
        new LiquidPreset("antirad", "Anti-rad", new Color32(251, 193, 6, 255)),
        new LiquidPreset("sleepingpills", "Sleeping pills", new Color32(140, 168, 147, 255)),
        new LiquidPreset("procoagulant", "Procoagulant", new Color32(189, 86, 96, 255)),
        new LiquidPreset("epinephrine", "Epinephrine", new Color32(161, 255, 233, 255)),
        new LiquidPreset("oxyline", "Oxyline", new Color32(77, 255, 222, 255)),
        new LiquidPreset("sodiumnitroprusside", "Sodium nitroprusside", new Color32(207, 88, 41, 255)),
        new LiquidPreset("vasopressin", "Vasopressin", new Color32(255, 255, 255, 160)),
        new LiquidPreset("amiodarone", "Amiodarone", new Color32(255, 220, 212, 160)),
        new LiquidPreset("streptokinase", "Streptokinase", new Color32(66, 126, 130, 255)),
        new LiquidPreset("saline", "Saline", new Color32(196, 196, 196, 255)),
        new LiquidPreset("ringersolution", "Ringer's solution", new Color(0.929f, 0.929f, 0.929f)),
        new LiquidPreset("blood", "Blood", new Color32(255, 201, 0, 255)),
        new LiquidPreset("redblood", "Red blood", new Color32(199, 10, 10, 255)),
        new LiquidPreset("alienblood", "Alien blood", new Color32(255, 235, 18, 255)),
        new LiquidPreset("disinfectant", "Disinfectant", new Color32(200, 255, 255, 255)),
        new LiquidPreset("groundwater", "Groundwater", new Color32(89, 138, 212, 255)),
        new LiquidPreset("lumalgae", "Lumalgae", new Color32(33, 153, 0, 255)),
        new LiquidPreset("redsludge", "Red sludge", new Color32(201, 46, 28, 255)),
        new LiquidPreset("oil", "Oil", new Color32(71, 50, 21, 255)),
        new LiquidPreset("sap", "Sap", new Color32(247, 189, 52, 255)),
        new LiquidPreset("dirtywater", "Dirty water", new Color32(153, 126, 67, 255)),
        new LiquidPreset("fat", "Fat", new Color32(209, 190, 63, 255)),
        new LiquidPreset("soap", "Soap", new Color32(161, 255, 186, 255)),
        new LiquidPreset("producejuice", "Produce juice", new Color32(255, 254, 181, 255)),
        new LiquidPreset("refinedjuice", "Refined juice", new Color32(255, 225, 115, 255))
    };
    private static readonly Dictionary<string, LiquidPreset> GameRegistryLiquidsById =
        CreateGameRegistryLiquidLookup();
    private static readonly LiquidPreset Water = GetGameRegistryLiquid("water", "Water");
    private static readonly LiquidPreset Biochem =
        GetGameRegistryLiquid("biochem", "Biochem");
    private static readonly LiquidPreset Oil = GetGameRegistryLiquid("oil", "Oil");
    private static readonly LiquidPreset OliveOil =
        GetGameRegistryLiquid("oliveoil", "Olive oil");
    private static readonly LiquidPreset Milk = GetGameRegistryLiquid("milk", "Milk");
    private static readonly LiquidPreset Cereal = new LiquidPreset(
        LiquidDensityCatalog.CerealParticleLiquidId,
        "Cereal particles",
        new Color32(255, 219, 156, 255));
    private static readonly LiquidPreset Coffee = GetGameRegistryLiquid("coffee", "Coffee");
    private static readonly LiquidPreset Lumalgae =
        GetGameRegistryLiquid("lumalgae", "Lumalgae");
    private static readonly LiquidPreset Ketchup =
        GetGameRegistryLiquid("ketchup", "Ketchup");
    private static readonly LiquidPreset Mercury =
        GetGameRegistryLiquid("mercury", "Mercury");
    private static readonly LiquidPreset Mold = GetGameRegistryLiquid("mold", "Mold");
    private static readonly LiquidPreset Soap = GetGameRegistryLiquid("soap", "Soap");
    private static readonly LiquidPreset DirtyWater =
        GetGameRegistryLiquid("dirtywater", "Dirty water");
    private static readonly LiquidLayer[] SevenLiquidBarrelContents =
    {
        new LiquidLayer(500f, Ketchup),
        new LiquidLayer(500f, Mercury),
        new LiquidLayer(500f, Mold),
        new LiquidLayer(500f, Oil),
        new LiquidLayer(500f, DirtyWater)
    };
    private static readonly LiquidLayer[] SevenLiquidJarContents =
    {
        new LiquidLayer(143f, Ketchup),
        new LiquidLayer(143f, Mercury),
        new LiquidLayer(143f, Mold),
        new LiquidLayer(143f, Oil),
        new LiquidLayer(142f, DirtyWater)
    };
    private static readonly LiquidLayer[] BiochemBottleContents =
    {
        new LiquidLayer(200f, Biochem),
        new LiquidLayer(200f, Mold),
        new LiquidLayer(200f, Soap)
    };
    private static readonly PreviewScenario[] FeaturedScenarios =
    {
        new PreviewScenario(
            "bottle-to-jug",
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
            "three-container-transfer",
            "Three-container transfer",
            "Start with water, coffee, and oil in three containers; drag and pour between any pair.",
            "waterbottle",
            500f,
            180f,
            Water,
            "waterjug",
            2000f,
            600f,
            Coffee,
            thirdSpriteName: "canteen",
            thirdCapacity: 500f,
            thirdAmount: 120f,
            thirdLiquid: Oil),
        CreateGlowfruitCraftScenario(1),
        new PreviewScenario(
            GlowfruitJarScenarioId,
            "Glowfruit -> Biochem (1 fruit, jar)",
            "Choose the jar's starting Biochem amount with the slider, then right-click "
                + "the fruit to spawn more drops and pour them into the jar.",
            "emptyjar",
            1000f,
            0f,
            Biochem,
            "glow1",
            10f,
            0f,
            Biochem,
            circularSourceLayout: true),
        CreateGlowfruitCraftScenario(2),
        CreateGlowfruitCraftScenario(3),
        CreateGlowfruitCraftScenario(4),
        CreateGlowfruitCraftScenario(5),
        new PreviewScenario(
            "milk-water-bowl",
            "Milk + cereal into bowl",
            "An empty bowl in the middle, with 500 ml milk on the left and "
                + "1,000 ml simulated cereal filling half the box on the right.",
            "bowlofcereal",
            1500f,
            0f,
            Milk,
            "milk",
            1000f,
            500f,
            Milk,
            thirdSpriteName: "box",
            thirdCapacity: 1000f,
            thirdAmount: 500f,
            thirdLiquid: Cereal,
            placement: ScenarioPlacement.ThreeContainersAroundReceiver,
            receiverScaleMultiplier: 0.7f,
            thirdAmountDisplayMultiplier: 2f),
        new PreviewScenario(
            SingleAngledDropScenarioId,
            "Horizontal cup, 20ml water",
            "A cup turned 90 degrees with 20ml of water near its opening.",
            "coffee",
            250f,
            0f,
            Coffee,
            "coffee",
            250f,
            20f,
            Water,
            sourceRotationDegrees: -90f,
            placement: ScenarioPlacement.SingleAngledContainer),
        new PreviewScenario(
            "water-and-oil",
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
            "water-and-olive-oil",
            "Water + olive oil",
            "Transfer olive oil into a partly filled water bottle and observe density layering.",
            "waterbottle",
            500f,
            250f,
            Water,
            "waterjug",
            2000f,
            750f,
            OliveOil),
        new PreviewScenario(
            "can-to-canteen",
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
            "barrel-pour",
            "Barrel pour",
            "Pour a large water load from a barrel into a partly filled jug.",
            "default351-2000",
            2000f,
            750f,
            Milk,
            "minibarreltop",
            5000f,
            3500f,
            Water),
        new PreviewScenario(
            "minibarrel-seven-liquids",
            "Minibarrel: seven liquids",
            "Pour Lumalgae, water, ketchup, mercury, mold, oil, and dirty water from the minibarrel into the bottle.",
            "waterbottle",
            500f,
            0f,
            Water,
            "minibarreltop",
            5000f,
            500f,
            Lumalgae,
            sourceSecondaryAmount: 500f,
            sourceSecondaryLiquid: Water,
            sourceAdditionalLiquids: SevenLiquidBarrelContents,
            neverMixLiquidsWithSameDensity: true),
        new PreviewScenario(
            "jug-seven-liquids-1000ml",
            "1,000 ml jar: seven liquids",
            "Start with 143 ml each of Lumalgae, water, ketchup, mercury, mold, and oil, plus "
                + "142 ml dirty water (1,000 ml total) in the jar; transfer into the empty bottle.",
            "waterbottle",
            500f,
            0f,
            Water,
            "emptyjar",
            1000f,
            143f,
            Lumalgae,
            sourceSecondaryAmount: 143f,
            sourceSecondaryLiquid: Water,
            sourceAdditionalLiquids: SevenLiquidJarContents,
            neverMixLiquidsWithSameDensity: true),
        new PreviewScenario(
            "jar-biochem-mix-and-mercury-funnel",
            "Jar + bottle: Biochem mix + Mercury",
            "Pour 1,000 ml (200 ml each of Lumalgae, Biochem, Mold, Soap, and Water) "
                + "through a funnel into a 1,000 ml bottle containing 300 ml Mercury.",
            "waterbottle",
            1000f,
            300f,
            Mercury,
            "emptyjar",
            1000f,
            100f,
            Lumalgae,
            sourceSecondaryAmount: 200f,
            sourceSecondaryLiquid: Water,
            sourceAdditionalLiquids: BiochemBottleContents,
            usesFunnelWalls: true,
            neverMixLiquidsWithSameDensity: true),
    };
    private static readonly PreviewScenario[] Scenarios = BuildScenarios();

    private static PreviewScenario CreateGlowfruitCraftScenario(int fruitCount)
    {
        return new PreviewScenario(
            $"glowfruit-biochem-{fruitCount}",
            $"Glowfruit -> Biochem ({fruitCount} fruit{(fruitCount == 1 ? string.Empty : "s")})",
            $"Right-click a fruit to spawn Biochem drops, then pour them into the coffee cup.",
            "coffee",
            100f,
            0f,
            Biochem,
            "glow1",
            10f,
            0f,
            Biochem,
            additionalSourceCount: fruitCount - 1,
            receiverScaleMultiplier: LiquidContainerLayout.GlowfruitCupScaleMultiplier,
            circularSourceLayout: true);
    }

    private static PreviewScenario[] BuildScenarios()
    {
        var pairCount = (GameRegistryLiquids.Length + 1) / 2;
        var scenarios = new List<PreviewScenario>(
            FeaturedScenarios.Length + pairCount);
        scenarios.AddRange(FeaturedScenarios);

        for (var firstIndex = 0; firstIndex < GameRegistryLiquids.Length; firstIndex += 2)
        {
            var secondIndex = firstIndex + 1;
            if (secondIndex >= GameRegistryLiquids.Length)
            {
                secondIndex = 0;
            }

            var firstLiquid = GameRegistryLiquids[firstIndex];
            var secondLiquid = GameRegistryLiquids[secondIndex];
            scenarios.Add(new PreviewScenario(
                $"registry-pair-{firstLiquid.Id}-{secondLiquid.Id}",
                $"{firstLiquid.Name} + {secondLiquid.Name} (jar)",
                $"Start with 500 ml each of {firstLiquid.Name} and {secondLiquid.Name} "
                    + "in a 1,000 ml jar, then transfer into the empty bottle.",
                "waterbottle",
                500f,
                0f,
                firstLiquid,
                "emptyjar",
                1000f,
                500f,
                firstLiquid,
                sourceSecondaryAmount: 500f,
                sourceSecondaryLiquid: secondLiquid,
                neverMixLiquidsWithSameDensity: true));
        }

        return scenarios.ToArray();
    }

    private static Dictionary<string, LiquidPreset> CreateGameRegistryLiquidLookup()
    {
        var lookup = new Dictionary<string, LiquidPreset>(
            GameRegistryLiquids.Length,
            StringComparer.OrdinalIgnoreCase);
        foreach (var liquid in GameRegistryLiquids)
        {
            lookup.Add(liquid.Id, liquid);
        }

        return lookup;
    }

    private static LiquidPreset GetGameRegistryLiquid(string id, string name)
    {
        if (!GameRegistryLiquidsById.TryGetValue(id, out var liquid))
        {
            throw new InvalidOperationException(
                $"Preview liquid '{id}' is missing from the game registry.");
        }

        return new LiquidPreset(liquid.Id, name, liquid.Color);
    }

    private static readonly Dictionary<string, Sprite> ContainerSpriteCache =
        new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Sprite> DisplayContainerSpriteCache =
        new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

    private Canvas canvas;
    private RectTransform contentRoot;
    private RectTransform simulationRoot;
    private RectTransform[] containerTransforms;
    private Image[] containerDisplayImages;
    private ContainerBoundaryData[] containerBoundaries;
    private ContainerRotationState[] containerRotationStates;
    private TruePreviewWallOverlay wallDebugOverlay;
    private readonly ContainerRotationController rotationController =
        new ContainerRotationController();
    private readonly System.Random fruitAudioRandom = new System.Random();
    private readonly int[] fruitAudioClipOrder = new int[FruitAudioClipCount];
    private int nextFruitAudioClipIndex = FruitAudioClipCount;
    private LiquidSimulation liquidSimulation;
    private GlowfruitSequence[] glowfruitSequences;
    private AudioSource fruitAudioSource;
    private Text receiverAmountText;
    private Text sourceAmountText;
    private Text thirdAmountText;
    private Text statusText;
    private Text scenarioDescriptionText;
    private Text controlsHelpText;
    private UnityEngine.UI.Dropdown scenarioDropdown;
    private UnityEngine.UI.Slider previewScaleSlider;
    private Text previewScaleValueText;
    private UnityEngine.UI.Slider glowfruitJarFillSlider;
    private Text glowfruitJarFillValueText;
    private UnityEngine.UI.Slider glowfruitJarCapacitySlider;
    private Text glowfruitJarCapacityValueText;
    private Text opacityTransitionWidthValueText;
    private Text moldRingVariationValueText;
    private Text moldCircleCoverageValueText;
    private Text dropSizeMultiplierValueText;
    private UnityEngine.UI.Slider dropSizeMultiplierSlider;
    private Button pauseButton;
    private Button surfaceShaderButton;
    private Button wallDebugButton;
    private float fitScale;
    private float zoomFactor = 1f;
    private float glowfruitJarCapacity = DefaultGlowfruitJarCapacity;
    private float glowfruitJarFillAmount = DefaultGlowfruitJarFillAmount;
    private float activeReceiverCapacity;
    private float amountRefreshTimer;
    private int heldContainerIndex = -1;
    private int rotatingContainerIndex = -1;
    private bool leftPressPendingUntilRightReleased;
    private Vector2 heldOffset;
    private Vector2 lastContentSize;
    private int selectedScenarioIndex;
    private int scenarioLayoutSequence;
    private bool paused;
    private bool previewDropDiagnosticsEnabled;
    private bool surfaceShaderRequested = true;
    private bool wallDebugVisible = true;
    private bool warnedMissingFruitAudio;
    private float moldRingWidthVariation =
        DefaultMoldRingVariationSliderValue / MoldSliderMaximum;
    private float moldCircleCoverage = 0.25f;
    private float dropSizeMultiplier = LiquidSimulation.GlowfruitDropRadiusMultiplier;

    private float[] liquidAmounts = new float[2];

    private sealed class GlowfruitSequence
    {
        internal float ElapsedSeconds;
        internal int SpawnedMilliliters;
        internal int SpriteStage;
        internal bool Started;
        internal bool Finished;
    }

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
        selectedScenarioIndex = LoadSelectedScenarioIndex();
        if (!FindObjectOfType<AudioListener>())
        {
            gameObject.AddComponent<AudioListener>();
        }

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
        HandleZoom();
        HandleContainerInput();
        if (!paused)
        {
            UpdateGlowfruitSequences(Time.unscaledDeltaTime);
            liquidSimulation.Tick(Time.unscaledDeltaTime);
            if (previewDropDiagnosticsEnabled)
            {
                liquidSimulation.LogPreviewDropDiagnostics(Time.frameCount);
            }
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
        PlayerPrefs.Save();

        foreach (var sprite in ContainerSpriteCache.Values)
        {
            if (sprite)
            {
                Destroy(sprite);
            }
        }

        ContainerSpriteCache.Clear();
        foreach (var sprite in DisplayContainerSpriteCache.Values)
        {
            if (sprite)
            {
                Destroy(sprite);
            }
        }

        DisplayContainerSpriteCache.Clear();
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
        CreatePanel(canvasRect, "Backdrop", Color.black, true);

        contentRoot = CreateRect(canvasRect, "SimulationViewport");
        contentRoot.anchorMin = Vector2.zero;
        contentRoot.anchorMax = Vector2.one;
        contentRoot.offsetMin = new Vector2(0f, 92f);
        contentRoot.offsetMax = new Vector2(-330f, -138f);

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
        thirdAmountText = CreateText(
            header,
            "ThirdAmount",
            string.Empty,
            18,
            new Color(0.65f, 1f, 0.65f),
            new Vector2(700f, -45f),
            new Vector2(250f, 48f),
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
        wallDebugButton = CreateButton(
            header,
            "Walls: ON",
            new Vector2(690f, -94f),
            ToggleWallDebug,
            new Vector2(150f, 36f),
            13);

        controlsHelpText = CreateText(
            footer,
            "Help",
            "Left-drag: move     Right-drag: tilt     Scroll: zoom     R: reset     Space: pause     B: walls",
            15,
            new Color(0.76f, 0.84f, 0.9f),
            new Vector2(0f, 108f),
            new Vector2(800f, 24f),
            TextAnchor.MiddleCenter);
        scenarioDropdown = CreateScenarioDropdown(footer);

        CreateButton(footer, "Reset Scenario", new Vector2(-110f, 30f), ResetSimulation);
        pauseButton = CreateButton(footer, "Pause", new Vector2(110f, 30f), TogglePause);
        surfaceShaderButton = CreateButton(
            footer,
            "Shaders: ON",
            new Vector2(340f, 30f),
            ToggleSurfaceShaders,
            new Vector2(210f, 42f));
        CreateSliderPanel(canvasRect);
        UpdateSurfaceShaderButton();
    }

    private void BuildSimulation()
    {
        Canvas.ForceUpdateCanvases();
        heldContainerIndex = -1;
        rotatingContainerIndex = -1;
        leftPressPendingUntilRightReleased = false;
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

        glowfruitJarFillSlider = null;
        glowfruitJarFillValueText = null;
        simulationRoot = CreateRect(contentRoot, "LiquidSimulationRoot");
        simulationRoot.anchorMin = new Vector2(0.5f, 0.5f);
        simulationRoot.anchorMax = new Vector2(0.5f, 0.5f);
        simulationRoot.pivot = new Vector2(0.5f, 0.5f);
        simulationRoot.sizeDelta = contentRoot.rect.size;

        var scenario = Scenarios[selectedScenarioIndex];
        var isGlowfruitJarScenario = scenario.Id == GlowfruitJarScenarioId;
        previewDropDiagnosticsEnabled =
            scenario.Id == SingleGlowfruitScenarioId || isGlowfruitJarScenario;
        if (isGlowfruitJarScenario)
        {
            glowfruitJarFillAmount = Mathf.Clamp(
                Mathf.Round(PlayerPrefs.GetFloat(
                    GlowfruitJarFillAmountPreference,
                    DefaultGlowfruitJarFillAmount)),
                0f,
                GlowfruitJarCapacityMaximum);
        }

        var receiverCapacity = isGlowfruitJarScenario
            ? glowfruitJarCapacity
            : scenario.ReceiverCapacity;
        var receiverAmount = isGlowfruitJarScenario
            ? Mathf.Min(glowfruitJarFillAmount, receiverCapacity)
            : scenario.ReceiverAmount;
        if (isGlowfruitJarScenario && receiverAmount < glowfruitJarFillAmount)
        {
            if (glowfruitJarFillSlider)
            {
                glowfruitJarFillSlider.SetValueWithoutNotify(receiverAmount);
            }

            SetGlowfruitJarFillAmount(receiverAmount, true);
        }

        if (glowfruitJarCapacitySlider)
        {
            glowfruitJarCapacitySlider.interactable = isGlowfruitJarScenario;
        }

        activeReceiverCapacity = receiverCapacity;

        if (scenario.CircularSourceLayout)
        {
            ShuffleFruitAudioClipOrder();
        }

        var isSingleAngledContainer = scenario.Placement
            == ScenarioPlacement.SingleAngledContainer;
        var receiverSprite = LoadContainerSprite(scenario.ReceiverSpriteName);
        var sourceSprite = LoadContainerSprite(scenario.SourceSpriteName);
        var receiverBoundary = scenario.ReceiverBoundaryOverride
            ?? GetBoundary(scenario.ReceiverSpriteName);
        var sourceBoundary = scenario.SourceBoundaryOverride
            ?? GetBoundary(scenario.SourceSpriteName);
        var referenceArea = EstimateArea(GetBoundary("default").WallCenterlinePoints);
        var receiverTransform = CreateContainer(
            simulationRoot,
            "ReceivingContainer",
            receiverSprite,
            receiverBoundary,
            receiverCapacity,
            referenceArea,
            scenario.ReceiverBoundaryOverride != null
                && !scenario.ReceiverBoundaryOverride.HasOpening);
        var thirdTransform = string.IsNullOrEmpty(scenario.ThirdSpriteName)
            ? null
            : CreateContainer(
                simulationRoot,
                "ThirdContainer",
                LoadContainerSprite(scenario.ThirdSpriteName),
                GetBoundary(scenario.ThirdSpriteName),
                scenario.ThirdCapacity,
                referenceArea);
        var sourceTransform = CreateContainer(
            simulationRoot,
            "SourceContainer",
            sourceSprite,
            sourceBoundary,
            scenario.SourceCapacity,
            referenceArea,
            scenario.SourceBoundaryOverride != null
                && !scenario.SourceBoundaryOverride.HasOpening);
        var additionalSourceTransforms = new RectTransform[scenario.AdditionalSourceCount];
        for (var index = 0; index < additionalSourceTransforms.Length; index++)
        {
            additionalSourceTransforms[index] = CreateContainer(
                simulationRoot,
                $"AdditionalSource{index + 1}",
                sourceSprite,
                sourceBoundary,
                scenario.SourceCapacity,
                referenceArea,
                scenario.SourceBoundaryOverride != null
                    && !scenario.SourceBoundaryOverride.HasOpening);
        }
        if (scenario.ReceiverScaleOverride > 0f)
        {
            receiverTransform.localScale = Vector3.one * scenario.ReceiverScaleOverride;
        }

        if (scenario.SourceScaleOverride > 0f)
        {
            sourceTransform.localScale = Vector3.one * scenario.SourceScaleOverride;
        }

        receiverTransform.localScale *= scenario.ReceiverScaleMultiplier;

        if (isSingleAngledContainer)
        {
            var receiverArea = EstimateArea(receiverBoundary.WallCenterlinePoints);
            var sourceArea = EstimateArea(sourceBoundary.WallCenterlinePoints);
            if (!LiquidContainerLayout.TryGetAreaScaledScale(
                    scenario.SourceCapacity,
                    receiverCapacity,
                    receiverArea,
                    sourceArea,
                    out var exactSourceScale))
            {
                throw new InvalidOperationException(
                    "Could not calculate the exact cup scale for the angled preview.");
            }

            receiverTransform.localScale =
                Vector3.one * LiquidContainerLayout.ContainerScale;
            sourceTransform.localScale = Vector3.one * exactSourceScale;
            // LiquidSimulation requires two slots; only the cup is shown.
            receiverTransform.anchoredPosition = Vector2.one * 10000f;
            receiverTransform.GetComponent<Image>().enabled = false;
        }

        receiverTransform.localRotation = Quaternion.Euler(
            0f,
            0f,
            scenario.ReceiverRotationDegrees);
        sourceTransform.localRotation = Quaternion.Euler(
            0f,
            0f,
            scenario.SourceRotationDegrees);
        if (isSingleAngledContainer)
        {
            sourceTransform.anchoredPosition = Vector2.zero;
        }
        else if (scenario.UsesFunnelWalls)
        {
            var receiverOpening = (Vector2)simulationRoot.InverseTransformPoint(
                receiverTransform.TransformPoint(receiverBoundary.OpeningPosition));
            var sourceOpening = (Vector2)simulationRoot.InverseTransformPoint(
                sourceTransform.TransformPoint(sourceBoundary.OpeningPosition));
            var containerSeparation = (
                receiverSprite.rect.width * receiverTransform.localScale.x
                + sourceSprite.rect.width * sourceTransform.localScale.x) * 0.5f
                + LiquidSimulation.DefaultDropRadius * 4f;
            sourceTransform.anchoredPosition += receiverOpening
                + Vector2.right * containerSeparation
                - sourceOpening;
            LiquidContainerLayout.AlignContainerCenterY(receiverTransform, sourceTransform);
        }
        else if (scenario.CircularSourceLayout)
        {
            var glowfruitSources = new RectTransform[additionalSourceTransforms.Length + 1];
            glowfruitSources[0] = sourceTransform;
            Array.Copy(
                additionalSourceTransforms,
                0,
                glowfruitSources,
                1,
                additionalSourceTransforms.Length);
            PositionGlowfruitSourcesInCluster(
                receiverTransform,
                glowfruitSources,
                CreateScenarioLayoutRandom());
        }
        else if (scenario.Placement == ScenarioPlacement.ThreeContainersAroundReceiver)
        {
            receiverTransform.anchoredPosition = Vector2.zero;
            PositionContainerBeside(
                receiverTransform,
                sourceTransform,
                true);
            PositionContainerBeside(
                receiverTransform,
                thirdTransform,
                false);
        }
        else if (scenario.Placement == ScenarioPlacement.SideBySide)
        {
            LiquidContainerLayout.PositionContainersSideBySideByCenter(
                receiverTransform,
                sourceTransform);
            if (thirdTransform)
            {
                var sourceWidth = sourceTransform.rect.width
                    * Mathf.Abs(sourceTransform.localScale.x);
                var thirdWidth = thirdTransform.rect.width
                    * Mathf.Abs(thirdTransform.localScale.x);
                thirdTransform.anchoredPosition = new Vector2(
                    sourceTransform.anchoredPosition.x
                        + sourceWidth * 0.5f
                        + LiquidContainerLayout.ContainerGap
                        + thirdWidth * 0.5f,
                    sourceTransform.anchoredPosition.y);
            }
        }
        else
        {
            PositionScenarioContainers(
                scenario.Placement,
                receiverTransform,
                receiverBoundary,
                sourceTransform,
                sourceBoundary);
        }
        var visibleContainers = new List<RectTransform>
        {
            receiverTransform,
            sourceTransform
        };
        if (thirdTransform)
        {
            visibleContainers.Add(thirdTransform);
        }

        visibleContainers.AddRange(additionalSourceTransforms);
        fitScale = isSingleAngledContainer
            ? LiquidContainerLayout.GetFitScale(contentRoot, simulationRoot, sourceTransform)
            : LiquidContainerLayout.GetFitScale(
                contentRoot,
                simulationRoot,
                visibleContainers.ToArray());
        zoomFactor = PreviewScaleFromSliderValue(
            PlayerPrefs.GetFloat(
                PreviewScalePreference,
                PreviewScaleToSliderValue(1f)));
        simulationRoot.localScale = Vector3.one * EffectiveScale;
        UpdatePreviewScaleControls();

        var funnelWallHalfWidth = 0f;
        var funnelWallPoints = scenario.UsesFunnelWalls
            ? CreateFunnelWalls(
                simulationRoot,
                receiverTransform,
                receiverBoundary,
                sourceTransform,
                receiverSprite,
                sourceSprite,
                receiverBoundary.OpeningWidth,
                out funnelWallHalfWidth)
            : null;
        var transformList = new List<RectTransform>
        {
            receiverTransform,
            sourceTransform
        };
        var boundaryList = new List<ContainerBoundaryData>
        {
            receiverBoundary,
            sourceBoundary
        };
        if (thirdTransform)
        {
            transformList.Add(thirdTransform);
            boundaryList.Add(GetBoundary(scenario.ThirdSpriteName));
        }

        transformList.AddRange(additionalSourceTransforms);
        for (var index = 0; index < additionalSourceTransforms.Length; index++)
        {
            boundaryList.Add(sourceBoundary);
        }

        containerTransforms = transformList.ToArray();
        containerDisplayImages = new Image[containerTransforms.Length];
        for (var index = 0; index < containerTransforms.Length; index++)
        {
            var displayTransform = containerTransforms[index].Find(
                $"{containerTransforms[index].name}Display");
            containerDisplayImages[index] = displayTransform
                ? displayTransform.GetComponent<Image>()
                : containerTransforms[index].GetComponent<Image>();
        }
        containerBoundaries = boundaryList.ToArray();
        glowfruitSequences = scenario.CircularSourceLayout
            ? new GlowfruitSequence[containerTransforms.Length - 1]
            : Array.Empty<GlowfruitSequence>();
        for (var index = 0; index < glowfruitSequences.Length; index++)
        {
            glowfruitSequences[index] = new GlowfruitSequence();
        }
        containerRotationStates = new ContainerRotationState[containerTransforms.Length];
        for (var index = 0; index < containerRotationStates.Length; index++)
        {
            containerRotationStates[index] = new ContainerRotationState();
        }
        var wallOverlayObject = new GameObject(
            "WallDebugOverlay",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TruePreviewWallOverlay));
        var wallOverlayRect = wallOverlayObject.GetComponent<RectTransform>();
        wallOverlayRect.SetParent(simulationRoot, false);
        wallOverlayRect.anchorMin = Vector2.zero;
        wallOverlayRect.anchorMax = Vector2.one;
        wallOverlayRect.offsetMin = Vector2.zero;
        wallOverlayRect.offsetMax = Vector2.zero;
        wallDebugOverlay = wallOverlayObject.GetComponent<TruePreviewWallOverlay>();
        wallDebugOverlay.Configure(containerTransforms, containerBoundaries, wallDebugVisible);

        if (containerTransforms.Length > 2 || scenario.CircularSourceLayout)
        {
            var setups = new LiquidSimulationContainerSetup[containerTransforms.Length];
            for (var index = 0; index < setups.Length; index++)
            {
                var boundary = containerBoundaries[index];
                if (index == 0)
                {
                    setups[index] = new LiquidSimulationContainerSetup(
                        containerTransforms[index],
                        boundary.WallCenterlinePoints,
                        receiverCapacity,
                        CreateProfile(
                            receiverAmount,
                            scenario.ReceiverLiquid,
                            scenario.ReceiverSecondaryAmount,
                            scenario.ReceiverSecondaryLiquid),
                        boundary.OpeningWidth,
                        GetOpeningEdge(boundary, -1f),
                        GetOpeningEdge(boundary, 1f));
                }
                else if (index == 1)
                {
                    setups[index] = CreateSourceSetup(
                        containerTransforms[index],
                        boundary,
                        scenario);
                }
                else if (thirdTransform && index == 2)
                {
                    setups[index] = new LiquidSimulationContainerSetup(
                        containerTransforms[index],
                        boundary.WallCenterlinePoints,
                        scenario.ThirdCapacity,
                        CreateProfile(
                            scenario.ThirdAmount,
                            scenario.ThirdLiquid,
                            0f,
                            default(LiquidPreset)),
                        boundary.OpeningWidth,
                        GetOpeningEdge(boundary, -1f),
                        GetOpeningEdge(boundary, 1f));
                }
                else
                {
                    setups[index] = CreateSourceSetup(
                        containerTransforms[index],
                        boundary,
                        scenario);
                }
            }

            liquidSimulation = new LiquidSimulation(
                simulationRoot,
                setups,
                LiquidSimulation.DefaultPackingTenths / 100f,
                funnelWallPoints: funnelWallPoints,
                funnelWallHalfWidth: funnelWallHalfWidth,
                neverMixLiquidsWithSameDensity: scenario.NeverMixLiquidsWithSameDensity);
        }
        else
        {
            liquidSimulation = new LiquidSimulation(
                simulationRoot,
                receiverTransform,
                receiverBoundary.WallCenterlinePoints,
                receiverCapacity,
                sourceTransform,
                sourceBoundary.WallCenterlinePoints,
                scenario.SourceCapacity,
                receiverAmount + scenario.ReceiverSecondaryAmount,
                scenario.SourceAmount
                    + scenario.SourceSecondaryAmount
                    + GetLiquidLayerAmount(scenario.SourceAdditionalLiquids),
                CreateProfile(
                    receiverAmount,
                    scenario.ReceiverLiquid,
                    scenario.ReceiverSecondaryAmount,
                    scenario.ReceiverSecondaryLiquid),
                CreateProfile(
                    scenario.SourceAmount,
                    scenario.SourceLiquid,
                    scenario.SourceSecondaryAmount,
                    scenario.SourceSecondaryLiquid,
                    scenario.SourceAdditionalLiquids),
                LiquidSimulation.DefaultPackingTenths / 100f,
                firstOpeningWidth: receiverBoundary.OpeningWidth,
                secondOpeningWidth: sourceBoundary.OpeningWidth,
                firstOpeningLeft: GetOpeningEdge(receiverBoundary, -1f),
                firstOpeningRight: GetOpeningEdge(receiverBoundary, 1f),
                secondOpeningLeft: GetOpeningEdge(sourceBoundary, -1f),
                secondOpeningRight: GetOpeningEdge(sourceBoundary, 1f),
                funnelWallPoints: funnelWallPoints,
                funnelWallHalfWidth: funnelWallHalfWidth,
                neverMixLiquidsWithSameDensity: scenario.NeverMixLiquidsWithSameDensity);
        }
        liquidAmounts = new float[containerTransforms.Length];
        liquidSimulation.ConfigureForMinigame(false);
        liquidSimulation.SetPreviewDropDiagnosticsEnabled(previewDropDiagnosticsEnabled);
        if (previewDropDiagnosticsEnabled)
        {
            Debug.Log(
                "[TruePreview.DropDiag] Enabled after each simulation tick. "
                + "Assignment: 0=unassigned, 1=receiver, 2=Glowfruit; membership values "
                + "are bitmasks, and actualMembership is recomputed from drop position.");
        }

        if (isGlowfruitJarScenario)
        {
            CreateGlowfruitJarFillSlider(receiverTransform);
            glowfruitJarFillSlider.maxValue = receiverCapacity;
        }

        if (scenario.CircularSourceLayout)
        {
            liquidSimulation.SetDropRadiusMultiplier(dropSizeMultiplier);
        }

        if (dropSizeMultiplierSlider)
        {
            dropSizeMultiplierSlider.interactable = scenario.CircularSourceLayout;
        }

        liquidSimulation.ApplyMoldVisualSettings(
            moldRingWidthVariation,
            moldCircleCoverage);
        liquidSimulation.SetSurfaceShaderEnabled(surfaceShaderRequested);
        if (isSingleAngledContainer)
        {
            LogAngledSingleContainerState(sourceTransform);
        }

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
        double referenceArea,
        bool renderSimpleSquare = false)
    {
        var area = EstimateArea(boundary.WallCenterlinePoints);
        var displaySprite = renderSimpleSquare
            ? null
            : GetDisplayContainerSprite(sprite);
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
        container.sprite = renderSimpleSquare ? null : sprite;
        container.preserveAspect = false;
        container.raycastTarget = false;
        container.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        container.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        container.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        if (renderSimpleSquare)
        {
            container.color = new Color(0f, 0f, 0f, 0f);
            var minimumX = float.PositiveInfinity;
            var maximumX = float.NegativeInfinity;
            var minimumY = float.PositiveInfinity;
            var maximumY = float.NegativeInfinity;
            foreach (var point in boundary.WallCenterlinePoints)
            {
                minimumX = Mathf.Min(minimumX, point.x);
                maximumX = Mathf.Max(maximumX, point.x);
                minimumY = Mathf.Min(minimumY, point.y);
                maximumY = Mathf.Max(maximumY, point.y);
            }

            container.rectTransform.sizeDelta = new Vector2(
                maximumX - minimumX,
                maximumY - minimumY);
            CreateSquareFrame(container.rectTransform);
        }
        else
        {
            container.rectTransform.sizeDelta = sprite.rect.size;
            if (displaySprite != sprite)
            {
                container.color = Color.clear;
                var displayImage = new GameObject(
                    $"{objectName}Display",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image)).GetComponent<Image>();
                var displayRect = displayImage.rectTransform;
                displayRect.SetParent(container.rectTransform, false);
                displayRect.anchorMin = new Vector2(0.5f, 0.5f);
                displayRect.anchorMax = new Vector2(0.5f, 0.5f);
                displayRect.pivot = new Vector2(0.5f, 0.5f);
                displayRect.sizeDelta = displaySprite.rect.size;
                displayImage.sprite = displaySprite;
                displayImage.preserveAspect = false;
                displayImage.raycastTarget = false;
            }
        }

        container.rectTransform.localScale = Vector3.one * scale;
        return container.rectTransform;
    }

    private void CreateGlowfruitJarFillSlider(RectTransform container)
    {
        const float sliderCenterXMultiplier = 0.32f;
        var sliderCenterX = container.rect.width * sliderCenterXMultiplier;
        glowfruitJarFillValueText = CreateText(
            container,
            "GlowfruitJarFillValue",
            string.Empty,
            14,
            Color.white,
            new Vector2(sliderCenterX, container.rect.height * 0.35f),
            new Vector2(container.rect.width * 0.6f, 24f),
            TextAnchor.MiddleCenter);
        glowfruitJarFillSlider = CreateSliderControl(
            container,
            "GlowfruitJarFillSlider",
            0f,
            GlowfruitJarFillAmountMaximum,
            glowfruitJarFillAmount,
            OnGlowfruitJarFillSliderChanged,
            new Vector2(20f, container.rect.height * 0.56f),
            vertical: true,
            centerX: sliderCenterX);
        glowfruitJarFillSlider.wholeNumbers = true;
        glowfruitJarFillSlider.SetValueWithoutNotify(
            Mathf.Round(glowfruitJarFillSlider.value));
        SetGlowfruitJarFillAmount(glowfruitJarFillSlider.value, false);

        var sliderCanvas = glowfruitJarFillSlider.gameObject.AddComponent<Canvas>();
        sliderCanvas.overrideSorting = true;
        sliderCanvas.sortingOrder = 10;
        glowfruitJarFillSlider.gameObject.AddComponent<GraphicRaycaster>();
        var valueCanvas = glowfruitJarFillValueText.gameObject.AddComponent<Canvas>();
        valueCanvas.overrideSorting = true;
        valueCanvas.sortingOrder = 10;
        var valueOutline = glowfruitJarFillValueText.gameObject.AddComponent<Outline>();
        valueOutline.effectColor = Color.black;
        valueOutline.effectDistance = new Vector2(1f, -1f);
    }

    private static void PositionContainerBeside(
        RectTransform center,
        RectTransform side,
        bool placeLeft)
    {
        var direction = placeLeft ? -1f : 1f;
        var horizontalOffset = (
            center.rect.width * Mathf.Abs(center.localScale.x)
            + side.rect.width * Mathf.Abs(side.localScale.x)) * 0.5f
            + LiquidContainerLayout.ContainerGap;
        side.anchoredPosition = new Vector2(
            center.anchoredPosition.x + direction * horizontalOffset,
            center.anchoredPosition.y);
    }

    private System.Random CreateScenarioLayoutRandom()
    {
        var seed = unchecked(
            Environment.TickCount
                ^ (++scenarioLayoutSequence * 397)
                ^ selectedScenarioIndex);
        return new System.Random(seed);
    }

    private static void PositionGlowfruitSourcesInCluster(
        RectTransform receiver,
        RectTransform[] sources,
        System.Random random)
    {
        var receiverHeight = receiver.rect.height * Mathf.Abs(receiver.localScale.y);
        receiver.anchoredPosition = new Vector2(
            0f,
            -receiverHeight * 0.5f - LiquidContainerLayout.ContainerGap * 2f);
        var receiverTop = receiver.anchoredPosition.y + receiverHeight * 0.5f;
        InitializeGlowfruitOrientations(sources, random);
        var sourceWidths = new float[sources.Length];
        var sourceHeights = new float[sources.Length];
        for (var index = 0; index < sources.Length; index++)
        {
            var rotation = sources[index].localEulerAngles.z * Mathf.Deg2Rad;
            var width = sources[index].rect.width * Mathf.Abs(sources[index].localScale.x);
            var height = sources[index].rect.height * Mathf.Abs(sources[index].localScale.y);
            sourceWidths[index] =
                Mathf.Abs(Mathf.Cos(rotation)) * width
                + Mathf.Abs(Mathf.Sin(rotation)) * height;
            sourceHeights[index] =
                Mathf.Abs(Mathf.Sin(rotation)) * width
                + Mathf.Abs(Mathf.Cos(rotation)) * height;
        }

        var lowerRowCount = sources.Length <= 2
            ? sources.Length
            : (sources.Length + 1) / 2;
        var upperRowCount = sources.Length - lowerRowCount;
        var lowerRowHeight = 0f;
        var upperRowHeight = 0f;
        for (var index = 0; index < lowerRowCount; index++)
        {
            lowerRowHeight = Mathf.Max(lowerRowHeight, sourceHeights[index]);
        }

        for (var index = lowerRowCount; index < sources.Length; index++)
        {
            upperRowHeight = Mathf.Max(upperRowHeight, sourceHeights[index]);
        }

        var clusterGap = Mathf.Max(1f, LiquidContainerLayout.ContainerGap * 0.03f);
        var positionJitter = clusterGap * 0.4f;
        var lowerRowCenterY = receiverTop
            + LiquidContainerLayout.ContainerGap
            + lowerRowHeight * 0.5f;
        var upperRowCenterY = lowerRowCenterY
            + lowerRowHeight * 0.5f
            + clusterGap
            + upperRowHeight * 0.5f;
        for (var row = 0; row < 2; row++)
        {
            var firstIndex = row == 0 ? 0 : lowerRowCount;
            var rowCount = row == 0 ? lowerRowCount : upperRowCount;
            var rowWidth = clusterGap * Mathf.Max(0, rowCount - 1);
            for (var index = firstIndex; index < firstIndex + rowCount; index++)
            {
                rowWidth += sourceWidths[index];
            }

            var x = -rowWidth * 0.5f;
            var rowCenterY = row == 0 ? lowerRowCenterY : upperRowCenterY;
            for (var index = firstIndex; index < firstIndex + rowCount; index++)
            {
                x += sourceWidths[index] * 0.5f;
                var jitterX = ((float)random.NextDouble() * 2f - 1f) * positionJitter;
                var jitterY = ((float)random.NextDouble() * 2f - 1f) * positionJitter;
                sources[index].anchoredPosition = new Vector2(x + jitterX, rowCenterY + jitterY);
                x += sourceWidths[index] * 0.5f + clusterGap;
            }
        }
    }

    private static void InitializeGlowfruitOrientations(
        RectTransform[] sources,
        System.Random random)
    {
        var sourceIndices = new int[sources.Length];
        for (var index = 0; index < sourceIndices.Length; index++)
        {
            sourceIndices[index] = index;
            sources[index].localRotation = Quaternion.Euler(
                0f,
                0f,
                (float)random.NextDouble() * 10f);
        }

        for (var index = sourceIndices.Length - 1; index > 0; index--)
        {
            var swapIndex = random.Next(index + 1);
            (sourceIndices[index], sourceIndices[swapIndex]) =
                (sourceIndices[swapIndex], sourceIndices[index]);
        }

        for (var index = 0; index < sourceIndices.Length / 2; index++)
        {
            var source = sources[sourceIndices[index]];
            var scale = source.localScale;
            scale.x = -Mathf.Abs(scale.x);
            source.localScale = scale;
        }
    }

    private static LiquidSimulationContainerSetup CreateSourceSetup(
        RectTransform transform,
        ContainerBoundaryData boundary,
        PreviewScenario scenario)
    {
        var composition = scenario.CircularSourceLayout
            ? Array.Empty<LiquidProfileEntry>()
            : CreateProfile(
                scenario.SourceAmount,
                scenario.SourceLiquid,
                scenario.SourceSecondaryAmount,
                scenario.SourceSecondaryLiquid,
                scenario.SourceAdditionalLiquids);
        var registeredLiquidTypes = scenario.CircularSourceLayout
            ? new[]
            {
                new LiquidProfileEntry(
                    "biochem",
                    0f,
                    scenario.SourceLiquid.Color)
            }
            : Array.Empty<LiquidProfileEntry>();
        return new LiquidSimulationContainerSetup(
            transform,
            boundary.WallCenterlinePoints,
            scenario.SourceCapacity,
            composition,
            boundary.OpeningWidth,
            GetOpeningEdge(boundary, -1f),
            GetOpeningEdge(boundary, 1f),
            registeredLiquidTypes: registeredLiquidTypes);
    }

    private static void CreateSquareFrame(RectTransform parent)
    {
        var color = new Color(0.58f, 0.82f, 0.9f, 0.95f);
        const float thickness = 5f;
        var top = CreatePanel(parent, "TopWall", color, false).rectTransform;
        top.anchorMin = new Vector2(0f, 1f);
        top.anchorMax = new Vector2(1f, 1f);
        top.pivot = new Vector2(0.5f, 1f);
        top.sizeDelta = new Vector2(0f, thickness);

        var bottom = CreatePanel(parent, "BottomWall", color, false).rectTransform;
        bottom.anchorMin = Vector2.zero;
        bottom.anchorMax = new Vector2(1f, 0f);
        bottom.pivot = new Vector2(0.5f, 0f);
        bottom.sizeDelta = new Vector2(0f, thickness);

        var left = CreatePanel(parent, "LeftWall", color, false).rectTransform;
        left.anchorMin = Vector2.zero;
        left.anchorMax = new Vector2(0f, 1f);
        left.pivot = new Vector2(0f, 0.5f);
        left.sizeDelta = new Vector2(thickness, 0f);

        var right = CreatePanel(parent, "RightWall", color, false).rectTransform;
        right.anchorMin = new Vector2(1f, 0f);
        right.anchorMax = Vector2.one;
        right.pivot = new Vector2(1f, 0.5f);
        right.sizeDelta = new Vector2(thickness, 0f);
    }

    private static void PositionScenarioContainers(
        ScenarioPlacement placement,
        RectTransform receiver,
        ContainerBoundaryData receiverBoundary,
        RectTransform source,
        ContainerBoundaryData sourceBoundary)
    {
        switch (placement)
        {
            case ScenarioPlacement.NestedContainers:
                receiver.anchoredPosition = Vector2.zero;
                source.anchoredPosition = Vector2.zero;
                break;
            case ScenarioPlacement.SourceAboveReceiver:
                receiver.anchoredPosition = new Vector2(0f, -100f);
                var receiverTop = GetBoundaryMaximumY(receiverBoundary)
                    * receiver.localScale.y
                    + receiver.anchoredPosition.y;
                var sourceBottom = GetBoundaryMinimumY(sourceBoundary)
                    * source.localScale.y;
                source.anchoredPosition = new Vector2(
                    0f,
                    receiverTop - sourceBottom + LiquidSimulation.DefaultDropRadius * 4f);
                break;
            case ScenarioPlacement.ReceiverPartiallySubmerged:
                source.anchoredPosition = Vector2.zero;
                var sourceOpening = source.anchoredPosition.y
                    + sourceBoundary.OpeningPosition.y * source.localScale.y;
                var receiverMinimum = GetBoundaryMinimumY(receiverBoundary);
                var receiverHeight = GetBoundaryMaximumY(receiverBoundary) - receiverMinimum;
                var receiverBottom = sourceOpening - receiverHeight * receiver.localScale.y * 0.2f;
                receiver.anchoredPosition = new Vector2(
                    0f,
                    receiverBottom - receiverMinimum * receiver.localScale.y);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(placement), placement, null);
        }
    }

    private void LogAngledSingleContainerState(RectTransform source)
    {
        if (!liquidSimulation.TryGetPreviewDropState(
                1,
                out var dropPosition,
                out var dropVelocity))
        {
            throw new InvalidOperationException(
                "The angled single-container scenario did not seed its expected drop.");
        }

        Debug.Log(
            "[TruePreview] Angled single-container initial state coordinateSpace=root-local "
            + $"sourcePosition=({source.anchoredPosition.x:F3},{source.anchoredPosition.y:F3}) "
            + $"sourceRotation={Mathf.DeltaAngle(0f, source.localEulerAngles.z):F3}deg "
            + $"sourceScale=({source.localScale.x:F3},{source.localScale.y:F3}) "
            + $"dropId=1 position=({dropPosition.x:F3},{dropPosition.y:F3}) "
            + $"velocity=({dropVelocity.x:F3},{dropVelocity.y:F3}) "
            + "volume=2ml.");
    }

    private Vector2[] CreateFunnelWalls(
        RectTransform parent,
        RectTransform receiver,
        ContainerBoundaryData receiverBoundary,
        RectTransform source,
        Sprite receiverSprite,
        Sprite sourceSprite,
        float receiverOpeningWidth,
        out float wallHalfWidth)
    {
        var funnelSprite = LoadContainerSprite("funnel");
        var leftSide = CreateFunnelSide(parent, "FunnelLeftSide", funnelSprite);
        var rightSide = CreateFunnelSide(parent, "FunnelRightSide", funnelSprite);
        var openingCenter = (Vector2)parent.InverseTransformPoint(
            receiver.TransformPoint(receiverBoundary.OpeningPosition));
        var targetTopWidth = Mathf.Max(
            receiverSprite.rect.width * receiver.localScale.x,
            sourceSprite.rect.width * source.localScale.x);
        var outletGap = receiverOpeningWidth
            * receiver.localScale.x
            * FunnelGeometry.OutletGapRatio;
        var funnelScale = FunnelGeometry.PositionSides(
            leftSide,
            rightSide,
            funnelSprite.rect.size,
            FunnelGeometry.GetOutletAlignedCenter(openingCenter),
            targetTopWidth,
            outletGap);
        var wallPoints = new Vector2[FunnelGeometry.WallPointCount];
        FunnelGeometry.WriteWallPoints(
            parent,
            leftSide,
            rightSide,
            funnelSprite.rect.size,
            wallPoints);
        wallHalfWidth = FunnelGeometry.WallCollisionHalfWidth * funnelScale;
        return wallPoints;
    }

    private static RectTransform CreateFunnelSide(
        RectTransform parent,
        string objectName,
        Sprite sprite)
    {
        var image = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = sprite;
        image.preserveAspect = false;
        image.raycastTarget = false;
        image.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        image.rectTransform.sizeDelta = sprite.rect.size;
        return image.rectTransform;
    }

    private static float GetBoundaryMinimumY(ContainerBoundaryData boundary)
    {
        var minimum = float.PositiveInfinity;
        foreach (var point in boundary.WallCenterlinePoints)
        {
            minimum = Mathf.Min(minimum, point.y);
        }

        return minimum;
    }

    private static float GetBoundaryMaximumY(ContainerBoundaryData boundary)
    {
        var maximum = float.NegativeInfinity;
        foreach (var point in boundary.WallCenterlinePoints)
        {
            maximum = Mathf.Max(maximum, point.y);
        }

        return maximum;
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
        else if (Input.GetKeyDown(KeyCode.B))
        {
            ToggleWallDebug();
        }
    }

    private void ToggleWallDebug()
    {
        wallDebugVisible = !wallDebugVisible;
        if (wallDebugButton)
        {
            var label = wallDebugButton.GetComponentInChildren<Text>();
            if (label)
            {
                label.text = wallDebugVisible ? "Walls: ON" : "Walls: OFF";
            }
        }

        if (wallDebugOverlay)
        {
            wallDebugOverlay.SetVisible(wallDebugVisible);
        }
    }

    private void HandleContainerInput()
    {
        if (!TryGetSimulationPointer(out var pointer))
        {
            return;
        }

        var eventSystem = EventSystem.current;
        if (Input.GetMouseButtonDown(0))
        {
            if (Input.GetMouseButton(1))
            {
                leftPressPendingUntilRightReleased =
                    !Scenarios[selectedScenarioIndex].CircularSourceLayout;
            }
            else
            {
                BeginLeftContainerDrag(pointer, eventSystem);
            }
        }

        if (Input.GetMouseButtonDown(1))
        {
            rotatingContainerIndex = -1;
            var containerIndex = GetContainerAtPoint(pointer);
            if (Scenarios[selectedScenarioIndex].CircularSourceLayout)
            {
                if (containerIndex > 0)
                {
                    StartGlowfruitSequence(containerIndex);
                }
            }
            else if ((eventSystem == null || !eventSystem.IsPointerOverGameObject())
                && containerIndex >= 0)
            {
                rotatingContainerIndex = containerIndex;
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

        if (Input.GetMouseButtonUp(1))
        {
            rotatingContainerIndex = -1;
            if (leftPressPendingUntilRightReleased && Input.GetMouseButton(0))
            {
                leftPressPendingUntilRightReleased = false;
                BeginLeftContainerDrag(pointer, eventSystem);
            }
        }

        if (heldContainerIndex >= 0
            && (!Input.GetMouseButton(1)
                || (Scenarios[selectedScenarioIndex].CircularSourceLayout
                    && heldContainerIndex > 0))
            && Input.GetMouseButton(0))
        {
            var containerIndex = heldContainerIndex;
            var container = containerTransforms[containerIndex];
            ContainerMovementSystem.TryMove(
                container,
                pointer + heldOffset,
                () => WouldOverlapOtherContainer(containerIndex),
                ContainerMovementSystem.DefaultMaximumDragLeashDistance,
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
            leftPressPendingUntilRightReleased = false;
        }

    }

    private void StartGlowfruitSequence(int containerIndex)
    {
        var sourceIndex = containerIndex - 1;
        if ((uint)sourceIndex >= glowfruitSequences.Length)
        {
            return;
        }

        var sequence = glowfruitSequences[sourceIndex];
        if (sequence.Started || sequence.Finished)
        {
            return;
        }

        sequence.Started = true;
        PlayFruitTriggerSound();
    }

    private void PlayFruitTriggerSound()
    {
        if (fruitAudioSource && fruitAudioSource.isPlaying)
        {
            return;
        }

        if (nextFruitAudioClipIndex >= fruitAudioClipOrder.Length)
        {
            ShuffleFruitAudioClipOrder();
        }

        var addressName = $"Liquid.Fruit{fruitAudioClipOrder[nextFruitAudioClipIndex]}";
        if (!LiquidShaderAssets.TryGetAudioClip(addressName, out var clip))
        {
            if (!warnedMissingFruitAudio)
            {
                warnedMissingFruitAudio = true;
                Debug.LogWarning(
                    $"[TruePreview] Fruit trigger audio '{addressName}' "
                    + "is missing from the liquid shader bundle.");
            }

            return;
        }

        nextFruitAudioClipIndex++;
        if (!fruitAudioSource)
        {
            fruitAudioSource = gameObject.AddComponent<AudioSource>();
            fruitAudioSource.playOnAwake = false;
            fruitAudioSource.loop = false;
            fruitAudioSource.spatialBlend = 0f;
            fruitAudioSource.volume = 1f;
            fruitAudioSource.dopplerLevel = 0f;
        }

        fruitAudioSource.clip = clip;
        fruitAudioSource.Play();
    }

    private void ShuffleFruitAudioClipOrder()
    {
        for (var index = 0; index < fruitAudioClipOrder.Length; index++)
        {
            fruitAudioClipOrder[index] = index + 1;
        }

        for (var index = fruitAudioClipOrder.Length - 1; index > 0; index--)
        {
            var swapIndex = fruitAudioRandom.Next(index + 1);
            var clipIndex = fruitAudioClipOrder[index];
            fruitAudioClipOrder[index] = fruitAudioClipOrder[swapIndex];
            fruitAudioClipOrder[swapIndex] = clipIndex;
        }

        nextFruitAudioClipIndex = 0;
    }

    private void UpdateGlowfruitSequences(float deltaTime)
    {
        for (var sourceIndex = 0; sourceIndex < glowfruitSequences.Length; sourceIndex++)
        {
            var sequence = glowfruitSequences[sourceIndex];
            if (!sequence.Started || sequence.Finished)
            {
                continue;
            }

            sequence.ElapsedSeconds = Mathf.Min(
                GlowfruitSequenceDurationSeconds,
                sequence.ElapsedSeconds + deltaTime);
            var spriteStage = Mathf.Min(2, Mathf.FloorToInt(sequence.ElapsedSeconds));
            if (spriteStage > sequence.SpriteStage)
            {
                sequence.SpriteStage = spriteStage;
                SetGlowfruitSequenceSprite(sourceIndex, spriteStage);
            }

            var dropsDue = sequence.ElapsedSeconds >= GlowfruitSequenceDurationSeconds
                ? GlowfruitSequenceMilliliters
                : 1 + Mathf.FloorToInt(
                    sequence.ElapsedSeconds
                        * (GlowfruitSequenceMilliliters - 1)
                        / GlowfruitSequenceDurationSeconds);
            while (sequence.SpawnedMilliliters < dropsDue)
            {
                if (!TrySpawnGlowfruitMilliliter(sourceIndex + 1))
                {
                    break;
                }

                sequence.SpawnedMilliliters++;
            }

            if (sequence.ElapsedSeconds >= GlowfruitSequenceDurationSeconds)
            {
                if (sequence.SpawnedMilliliters < GlowfruitSequenceMilliliters)
                {
                    Debug.LogWarning(
                        $"[TruePreview] Fruit {sourceIndex + 1} completed its secretion "
                        + $"after spawning {sequence.SpawnedMilliliters} of "
                        + $"{GlowfruitSequenceMilliliters} ml.");
                }

                sequence.Finished = true;
            }
        }
    }

    private bool TrySpawnGlowfruitMilliliter(int containerIndex)
    {
        if (liquidSimulation.TrySpawnLiquidDropInLowerHeight(
                containerIndex,
                "biochem",
                1f,
                0.3f,
                GlowfruitDropContainerIgnoreDelaySeconds))
        {
            return true;
        }

        return false;
    }

    private void SetGlowfruitSequenceSprite(int sourceIndex, int spriteStage)
    {
        var sprite = LoadContainerSprite(spriteStage == 1 ? "glow2" : "glow3");
        var displayImage = containerDisplayImages[sourceIndex + 1];
        displayImage.sprite = GetDisplayContainerSprite(sprite);
        if (displayImage.rectTransform != containerTransforms[sourceIndex + 1])
        {
            displayImage.rectTransform.sizeDelta = displayImage.sprite.rect.size;
        }
    }

    private void BeginLeftContainerDrag(Vector2 pointer, EventSystem eventSystem)
    {
        heldContainerIndex = -1;
        if (eventSystem != null && eventSystem.IsPointerOverGameObject())
        {
            return;
        }

        heldContainerIndex = GetContainerAtPoint(pointer);
        if (heldContainerIndex >= 0)
        {
            heldOffset = containerTransforms[heldContainerIndex].anchoredPosition - pointer;
            containerTransforms[heldContainerIndex].SetAsLastSibling();
        }
    }

    private float EffectiveScale => fitScale * zoomFactor;

    private void HandleZoom()
    {
        var scroll = Input.mouseScrollDelta.y;
        if (Mathf.Approximately(scroll, 0f)
            || Input.GetMouseButton(0)
            || Input.GetMouseButton(1)
            || !RectTransformUtility.RectangleContainsScreenPoint(
                contentRoot,
                Input.mousePosition,
                canvas.worldCamera))
        {
            return;
        }

        zoomFactor = Mathf.Clamp(
            zoomFactor * Mathf.Pow(ZoomStep, scroll),
            MinimumZoomFactor,
            MaximumZoomFactor);
        simulationRoot.localScale = Vector3.one * EffectiveScale;
        PlayerPrefs.SetFloat(
            PreviewScalePreference,
            PreviewScaleToSliderValue(zoomFactor));
        UpdatePreviewScaleControls();
    }

    private bool WouldOverlapOtherContainer(int movingIndex)
    {
        var movingTransform = containerTransforms[movingIndex];
        var movingBoundary = containerBoundaries[movingIndex];
        for (var otherIndex = 0; otherIndex < containerTransforms.Length; otherIndex++)
        {
            if (otherIndex == movingIndex)
            {
                continue;
            }

            var otherTransform = containerTransforms[otherIndex];
            var otherBoundary = containerBoundaries[otherIndex];
            if (ContainerShapeCollision.ContainerWallsIntersect(
                    movingBoundary.WallCenterlinePoints,
                    movingTransform.anchoredPosition,
                    movingTransform.localScale.x,
                    movingTransform.localEulerAngles.z,
                    movingBoundary.OpeningWidth * Mathf.Abs(movingTransform.localScale.x),
                    otherBoundary.WallCenterlinePoints,
                    otherTransform.anchoredPosition,
                    otherTransform.localScale.x,
                    otherTransform.localEulerAngles.z,
                    otherBoundary.OpeningWidth * Mathf.Abs(otherTransform.localScale.x)))
            {
                return true;
            }
        }

        return false;
    }

    private int GetContainerAtPoint(Vector2 point)
    {
        for (var index = containerTransforms.Length - 1; index >= 0; index--)
        {
            if (liquidSimulation.ContainsContainer(index, point))
            {
                return index;
            }
        }

        return -1;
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

        point = contentPoint / Mathf.Max(EffectiveScale, 0.01f);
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
        var isSingleAngledContainer = scenario.Placement
            == ScenarioPlacement.SingleAngledContainer;
        var hasAdditionalSources = scenario.CircularSourceLayout;
        controlsHelpText.text = scenario.CircularSourceLayout
            ? "Left-drag: move     Right-click fruit: 10 ml over 2s (once)     Scroll: zoom     R: reset     Space: pause     B: walls"
            : "Left-drag: move     Right-drag: tilt     Scroll: zoom     R: reset     Space: pause     B: walls";
        var hasThirdContainer = !string.IsNullOrEmpty(scenario.ThirdSpriteName)
            || hasAdditionalSources;
        receiverAmountText.rectTransform.anchoredPosition = hasThirdContainer
            ? new Vector2(155f, -45f)
            : new Vector2(190f, -45f);
        receiverAmountText.rectTransform.sizeDelta = hasThirdContainer
            ? new Vector2(220f, 48f)
            : new Vector2(300f, 48f);
        sourceAmountText.rectTransform.anchoredPosition = hasThirdContainer
            ? new Vector2(425f, -45f)
            : new Vector2(490f, -45f);
        sourceAmountText.rectTransform.sizeDelta = hasThirdContainer
            ? new Vector2(220f, 48f)
            : new Vector2(320f, 48f);
        receiverAmountText.text =
            $"RECEIVER   {liquidAmounts[0]:F0} ml / {activeReceiverCapacity:F0} ml";
        receiverAmountText.gameObject.SetActive(!isSingleAngledContainer);
        sourceAmountText.text = isSingleAngledContainer
            ? $"CONTAINER   {liquidAmounts[1]:F0} ml / {scenario.SourceCapacity:F0} ml"
            : hasAdditionalSources
                ? $"FRUIT 1   {liquidAmounts[1]:F0} ml / {scenario.SourceCapacity:F0} ml"
                : $"SOURCE   {liquidAmounts[1]:F0} ml / {scenario.SourceCapacity:F0} ml";
        thirdAmountText.gameObject.SetActive(hasThirdContainer);
        if (hasThirdContainer)
        {
            if (hasAdditionalSources)
            {
                var sourceTotal = 0f;
                for (var index = 1; index < liquidAmounts.Length; index++)
                {
                    sourceTotal += liquidAmounts[index];
                }

                var sourceCapacity = scenario.SourceCapacity
                    * (scenario.AdditionalSourceCount + 1);
                thirdAmountText.text =
                    $"ALL FRUITS   {sourceTotal:F0} ml / {sourceCapacity:F0} ml";
            }
            else
            {
                thirdAmountText.text =
                    $"THIRD   {liquidAmounts[2] * scenario.ThirdAmountDisplayMultiplier:F0} ml "
                    + $"/ {scenario.ThirdCapacity:F0} ml";
            }
        }

        var liquidDescription = isSingleAngledContainer
            ? $"{scenario.SourceLiquid.Name} in tilted container"
            : hasAdditionalSources
                ? $"{scenario.SourceLiquid.Name} x {scenario.AdditionalSourceCount + 1} -> "
                    + scenario.ReceiverLiquid.Name
            : hasThirdContainer
                ? $"{scenario.ReceiverLiquid.Name}, {scenario.SourceLiquid.Name}, and {scenario.ThirdLiquid.Name}"
            : $"{GetLiquidNames(scenario.SourceLiquid, scenario.SourceSecondaryAmount, scenario.SourceSecondaryLiquid)}"
                + $" -> {GetLiquidNames(scenario.ReceiverLiquid, scenario.ReceiverSecondaryAmount, scenario.ReceiverSecondaryLiquid)}";
        statusText.text =
            $"{selectedScenarioIndex + 1}/{Scenarios.Length}  {scenario.Name}  "
            + $"{liquidDescription}  |  {liquidSimulation.Count} liquid units";
        scenarioDescriptionText.text = scenario.Description;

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

        if (selectedScenarioIndex == scenarioIndex)
        {
            return;
        }

        selectedScenarioIndex = scenarioIndex;
        PlayerPrefs.SetString(
            SelectedScenarioPreference,
            Scenarios[selectedScenarioIndex].Id);
        PlayerPrefs.Save();
        BuildSimulation();
    }

    private static int LoadSelectedScenarioIndex()
    {
        var requestedScenarioId = Environment.GetEnvironmentVariable(
            "TRUE_PREVIEW_SCENARIO");
        if (!string.IsNullOrWhiteSpace(requestedScenarioId))
        {
            for (var index = 0; index < Scenarios.Length; index++)
            {
                if (string.Equals(
                        Scenarios[index].Id,
                        requestedScenarioId,
                        StringComparison.Ordinal))
                {
                    return index;
                }
            }

            throw new ArgumentException(
                $"Unknown TruePreview scenario '{requestedScenarioId}'.");
        }

        var arguments = Environment.GetCommandLineArgs();
        for (var argumentIndex = 0; argumentIndex < arguments.Length; argumentIndex++)
        {
            if (!string.Equals(
                    arguments[argumentIndex],
                    "-truePreviewScenario",
                    StringComparison.Ordinal))
            {
                continue;
            }

            if (argumentIndex + 1 >= arguments.Length)
            {
                throw new ArgumentException(
                    "The -truePreviewScenario argument requires a scenario ID.");
            }

            var commandLineScenarioId = arguments[argumentIndex + 1];
            for (var index = 0; index < Scenarios.Length; index++)
            {
                if (string.Equals(
                        Scenarios[index].Id,
                        commandLineScenarioId,
                        StringComparison.Ordinal))
                {
                    return index;
                }
            }

            throw new ArgumentException(
                $"Unknown TruePreview scenario '{commandLineScenarioId}'.");
        }

        var savedScenarioId = PlayerPrefs.GetString(
            SelectedScenarioPreference,
            SingleAngledDropScenarioId);
        if (string.Equals(
                savedScenarioId,
                PreviousJunctionScenarioId,
                StringComparison.Ordinal))
        {
            savedScenarioId = SingleAngledDropScenarioId;
        }

        for (var index = 0; index < Scenarios.Length; index++)
        {
            if (string.Equals(
                    Scenarios[index].Id,
                    savedScenarioId,
                    StringComparison.Ordinal))
            {
                return index;
            }
        }

        for (var index = 0; index < Scenarios.Length; index++)
        {
            if (string.Equals(
                    Scenarios[index].Id,
                    SingleAngledDropScenarioId,
                    StringComparison.Ordinal))
            {
                return index;
            }
        }

        throw new InvalidOperationException(
            $"Default preview scenario '{SingleAngledDropScenarioId}' is missing.");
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

    private void OnOpacityTransitionWidthSliderChanged(float sliderValue)
    {
        SetOpacityTransitionWidthSliderValue(sliderValue, true);
    }

    private void SetOpacityTransitionWidthSliderValue(float sliderValue, bool savePreference)
    {
        var width = OpacityTransitionWidthFromSliderValue(sliderValue);
        if (liquidSimulation != null)
        {
            liquidSimulation.ApplyOpacityTransitionWidth(width);
        }
        else
        {
            LiquidSimulation.SetOpacityTransitionWidth(width);
        }

        if (savePreference)
        {
            PlayerPrefs.SetFloat(OpacityTransitionWidthPreference, sliderValue);
        }

        if (opacityTransitionWidthValueText)
        {
            opacityTransitionWidthValueText.text = width.ToString("G3");
        }
    }

    private void OnMoldRingVariationSliderChanged(float sliderValue)
    {
        SetMoldRingVariationSliderValue(sliderValue, true);
    }

    private void SetMoldRingVariationSliderValue(float sliderValue, bool savePreference)
    {
        moldRingWidthVariation = Mathf.Clamp(
            sliderValue / MoldSliderMaximum,
            0f,
            MoldRingVariationSliderMaximum / MoldSliderMaximum);
        liquidSimulation?.ApplyMoldVisualSettings(
            moldRingWidthVariation,
            moldCircleCoverage);
        if (savePreference)
        {
            PlayerPrefs.SetFloat(MoldRingVariationPreference, sliderValue);
        }

        if (moldRingVariationValueText)
        {
            moldRingVariationValueText.text =
                $"{sliderValue / 10f:F0}%";
        }
    }

    private void OnMoldCircleCoverageSliderChanged(float sliderValue)
    {
        SetMoldCircleCoverageSliderValue(sliderValue, true);
    }

    private void SetMoldCircleCoverageSliderValue(float sliderValue, bool savePreference)
    {
        moldCircleCoverage = Mathf.Clamp01(sliderValue / MoldSliderMaximum);
        liquidSimulation?.ApplyMoldVisualSettings(
            moldRingWidthVariation,
            moldCircleCoverage);
        if (savePreference)
        {
            PlayerPrefs.SetFloat(MoldCircleCoveragePreference, sliderValue);
        }

        if (moldCircleCoverageValueText)
        {
            moldCircleCoverageValueText.text =
                $"{moldCircleCoverage * 100f:F0}%";
        }
    }

    private static float OpacityTransitionWidthFromSliderValue(float sliderValue)
    {
        var minimumExponent = Mathf.Log10(LiquidSimulation.MinimumOpacityTransitionWidth);
        var maximumExponent = Mathf.Log10(LiquidSimulation.MaximumOpacityTransitionWidth);
        var normalizedValue = Mathf.Clamp01(
            sliderValue / OpacityTransitionWidthSliderMaximum);
        return Mathf.Pow(
            10f,
            Mathf.Lerp(minimumExponent, maximumExponent, normalizedValue));
    }

    private static float OpacityTransitionWidthToSliderValue(float width)
    {
        var minimumExponent = Mathf.Log10(LiquidSimulation.MinimumOpacityTransitionWidth);
        var maximumExponent = Mathf.Log10(LiquidSimulation.MaximumOpacityTransitionWidth);
        var normalizedValue = (
            Mathf.Log10(Mathf.Clamp(
                width,
                LiquidSimulation.MinimumOpacityTransitionWidth,
                LiquidSimulation.MaximumOpacityTransitionWidth))
            - minimumExponent)
            / (maximumExponent - minimumExponent);
        return normalizedValue * OpacityTransitionWidthSliderMaximum;
    }

    private static float PreviewScaleFromSliderValue(float sliderValue)
    {
        var normalizedValue = Mathf.Clamp01(
            sliderValue / PreviewScaleSliderMaximum);
        return Mathf.Pow(
            10f,
            Mathf.Lerp(
                Mathf.Log10(MinimumZoomFactor),
                Mathf.Log10(MaximumZoomFactor),
                normalizedValue));
    }

    private static float PreviewScaleToSliderValue(float scale)
    {
        var minimumExponent = Mathf.Log10(MinimumZoomFactor);
        var maximumExponent = Mathf.Log10(MaximumZoomFactor);
        var normalizedValue = (
            Mathf.Log10(Mathf.Clamp(scale, MinimumZoomFactor, MaximumZoomFactor))
            - minimumExponent)
            / (maximumExponent - minimumExponent);
        return normalizedValue * PreviewScaleSliderMaximum;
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
                32,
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
        if (IsGlowfruitSpriteName(spriteName)
            && TryFindVisiblePixelBounds(
                pixels,
                texture.width,
                texture.height,
                8,
                out var displayBounds))
        {
            displayBounds = ExpandBoundsSymmetrically(
                visibleBounds,
                displayBounds,
                texture.width,
                texture.height);
            var displaySprite = Sprite.Create(
                texture,
                new Rect(
                    displayBounds.x,
                    displayBounds.y,
                    displayBounds.width,
                    displayBounds.height),
                new Vector2(0.5f, 0.5f),
                sourceSprite.pixelsPerUnit);
            displaySprite.name = $"{sourceSprite.name}-display";
            DisplayContainerSpriteCache[spriteName] = displaySprite;
        }

        return sprite;
    }

    private static bool IsGlowfruitSpriteName(string spriteName)
    {
        return string.Equals(spriteName, "glow1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(spriteName, "glow2", StringComparison.OrdinalIgnoreCase)
            || string.Equals(spriteName, "glow3", StringComparison.OrdinalIgnoreCase);
    }

    private static Sprite GetDisplayContainerSprite(Sprite geometrySprite)
    {
        return geometrySprite
            && DisplayContainerSpriteCache.TryGetValue(
                geometrySprite.name,
                out var displaySprite)
            && displaySprite
                ? displaySprite
                : geometrySprite;
    }

    private static bool TryFindVisiblePixelBounds(
        Color32[] pixels,
        int width,
        int height,
        byte minimumAlpha,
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
                if (pixels[rowStart + x].a < minimumAlpha)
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

    private static RectInt ExpandBoundsSymmetrically(
        RectInt originalBounds,
        RectInt expandedBounds,
        int textureWidth,
        int textureHeight)
    {
        var horizontalPadding = Mathf.Max(
            originalBounds.xMin - expandedBounds.xMin,
            expandedBounds.xMax - originalBounds.xMax);
        var verticalPadding = Mathf.Max(
            originalBounds.yMin - expandedBounds.yMin,
            expandedBounds.yMax - originalBounds.yMax);
        var minimumX = Mathf.Max(0, originalBounds.xMin - horizontalPadding);
        var minimumY = Mathf.Max(0, originalBounds.yMin - verticalPadding);
        var maximumX = Mathf.Min(textureWidth, originalBounds.xMax + horizontalPadding);
        var maximumY = Mathf.Min(textureHeight, originalBounds.yMax + verticalPadding);
        return new RectInt(
            minimumX,
            minimumY,
            maximumX - minimumX,
            maximumY - minimumY);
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

    private static LiquidProfileEntry[] CreateProfile(
        float amount,
        LiquidPreset liquid,
        float secondaryAmount,
        LiquidPreset secondaryLiquid,
        LiquidLayer[] additionalLiquids = null)
    {
        var profile = new List<LiquidProfileEntry>(2 + (additionalLiquids?.Length ?? 0));
        if (amount > 0f)
        {
            profile.Add(new LiquidProfileEntry(liquid.Id, amount, liquid.Color));
        }

        if (secondaryAmount > 0f)
        {
            profile.Add(new LiquidProfileEntry(
                secondaryLiquid.Id,
                secondaryAmount,
                secondaryLiquid.Color));
        }

        if (additionalLiquids != null)
        {
            foreach (var additionalLiquid in additionalLiquids)
            {
                if (additionalLiquid.Amount > 0f)
                {
                    profile.Add(new LiquidProfileEntry(
                        additionalLiquid.Liquid.Id,
                        additionalLiquid.Amount,
                        additionalLiquid.Liquid.Color));
                }
            }
        }

        return profile.ToArray();
    }

    private static float GetLiquidLayerAmount(LiquidLayer[] liquids)
    {
        var amount = 0f;
        if (liquids != null)
        {
            foreach (var liquid in liquids)
            {
                amount += liquid.Amount;
            }
        }

        return amount;
    }

    private static string GetLiquidNames(
        LiquidPreset primary,
        float secondaryAmount,
        LiquidPreset secondary)
    {
        return secondaryAmount > 0f
            ? $"{primary.Name} + {secondary.Name}"
            : primary.Name;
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

    private void CreateOpacityTransitionWidthSlider(RectTransform parent)
    {
        const float groupCenter = 225f;
        CreateText(
            parent,
            "OpacityTransitionWidthLabel",
            "Opacity transition width",
            15,
            new Color(0.76f, 0.84f, 0.9f),
            new Vector2(0f, groupCenter + 28f),
            new Vector2(280f, 24f),
            TextAnchor.MiddleCenter);
        opacityTransitionWidthValueText = CreateText(
            parent,
            "OpacityTransitionWidthValue",
            string.Empty,
            20,
            new Color(0.5f, 0.87f, 1f),
            new Vector2(0f, groupCenter + 3f),
            new Vector2(160f, 30f),
            TextAnchor.MiddleCenter);

        var sliderObject = new GameObject(
            "OpacityTransitionWidthSlider",
            typeof(RectTransform),
            typeof(UnityEngine.UI.Slider));
        var slider = sliderObject.GetComponent<UnityEngine.UI.Slider>();
        var sliderRect = slider.GetComponent<RectTransform>();
        sliderRect.SetParent(parent, false);
        sliderRect.anchorMin = new Vector2(0.5f, 0.5f);
        sliderRect.anchorMax = new Vector2(0.5f, 0.5f);
        sliderRect.pivot = new Vector2(0.5f, 0.5f);
        sliderRect.anchoredPosition = new Vector2(0f, groupCenter - 20f);
        sliderRect.sizeDelta = new Vector2(240f, 20f);

        var background = new GameObject(
                "Background",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        background.transform.SetParent(sliderRect, false);
        background.rectTransform.anchorMin = Vector2.zero;
        background.rectTransform.anchorMax = Vector2.one;
        background.rectTransform.offsetMin = Vector2.zero;
        background.rectTransform.offsetMax = Vector2.zero;
        background.color = new Color(0.16f, 0.22f, 0.27f, 1f);
        background.raycastTarget = true;

        var fillArea = CreateRect(sliderRect, "Fill Area");
        fillArea.anchorMin = Vector2.zero;
        fillArea.anchorMax = Vector2.one;
        fillArea.offsetMin = new Vector2(8f, 6f);
        fillArea.offsetMax = new Vector2(-8f, -6f);
        var fill = new GameObject(
                "Fill",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        fill.transform.SetParent(fillArea, false);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = Vector2.zero;
        fill.rectTransform.offsetMax = Vector2.zero;
        fill.color = new Color(0.28f, 0.78f, 0.86f, 1f);
        fill.raycastTarget = false;

        var handleArea = CreateRect(sliderRect, "Handle Slide Area");
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(8f, 0f);
        handleArea.offsetMax = new Vector2(-8f, 0f);
        var handle = new GameObject(
                "Handle",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        handle.transform.SetParent(handleArea, false);
        handle.rectTransform.anchorMin = new Vector2(0f, 0f);
        handle.rectTransform.anchorMax = new Vector2(0f, 1f);
        handle.rectTransform.sizeDelta = new Vector2(14f, 0f);
        handle.color = Color.white;
        handle.raycastTarget = true;

        slider.minValue = 0f;
        slider.maxValue = OpacityTransitionWidthSliderMaximum;
        slider.direction =
            UnityEngine.UI.Slider.Direction.LeftToRight;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.navigation = new Navigation
        {
            mode = Navigation.Mode.None
        };
        slider.value = PlayerPrefs.GetFloat(
            OpacityTransitionWidthPreference,
            OpacityTransitionWidthToSliderValue(
                LiquidSimulation.DefaultOpacityTransitionWidth));
        slider.onValueChanged.AddListener(
            OnOpacityTransitionWidthSliderChanged);
        SetOpacityTransitionWidthSliderValue(
            slider.value,
            false);
        CreateText(
            parent,
            "OpacityTransitionWidthRange",
            "0.001 (sharp)  -  1000 (broad)",
            12,
            new Color(0.63f, 0.76f, 0.84f),
            new Vector2(0f, groupCenter - 42f),
            new Vector2(280f, 22f),
            TextAnchor.MiddleCenter);
    }

    private void CreateSliderPanel(RectTransform parent)
    {
        var panel = CreateRect(parent, "SliderControls");
        panel.anchorMin = new Vector2(1f, 0f);
        panel.anchorMax = Vector2.one;
        panel.pivot = new Vector2(1f, 0.5f);
        panel.offsetMin = new Vector2(-320f, 8f);
        panel.offsetMax = new Vector2(0f, -8f);
        CreatePanel(
            panel,
            "SliderControlsBackground",
            new Color(0.06f, 0.1f, 0.14f, 0.96f),
            true);
        CreateText(
            panel,
            "SliderControlsTitle",
            "SLIDER CONTROLS",
            19,
            Color.white,
            new Vector2(0f, 318f),
            new Vector2(280f, 32f),
            TextAnchor.MiddleCenter);
        CreateOpacityTransitionWidthSlider(panel);
        CreateMoldRingVariationSlider(panel);
        CreateMoldCircleCoverageSlider(panel);
        CreatePreviewScaleSlider(panel);
        CreateDropSizeSlider(panel);
        CreateGlowfruitJarCapacitySlider(panel);
    }

    private void CreateGlowfruitJarCapacitySlider(RectTransform parent)
    {
        const float groupCenter = -225f;
        CreateText(
            parent,
            "GlowfruitJarCapacityLabel",
            "Jar capacity",
            15,
            new Color(0.76f, 0.84f, 0.9f),
            new Vector2(0f, groupCenter + 28f),
            new Vector2(280f, 24f),
            TextAnchor.MiddleCenter);
        glowfruitJarCapacityValueText = CreateText(
            parent,
            "GlowfruitJarCapacityValue",
            string.Empty,
            20,
            new Color(0.5f, 0.87f, 1f),
            new Vector2(0f, groupCenter + 3f),
            new Vector2(160f, 30f),
            TextAnchor.MiddleCenter);
        var savedCapacity = PlayerPrefs.GetFloat(
            GlowfruitJarCapacityPreference,
            DefaultGlowfruitJarCapacity);
        glowfruitJarCapacitySlider = CreateSliderControl(
            parent,
            "GlowfruitJarCapacitySlider",
            groupCenter - 20f,
            GlowfruitJarCapacityMaximum,
            savedCapacity,
            OnGlowfruitJarCapacitySliderChanged);
        glowfruitJarCapacitySlider.minValue = GlowfruitJarCapacityMinimum;
        glowfruitJarCapacitySlider.wholeNumbers = true;
        glowfruitJarCapacitySlider.SetValueWithoutNotify(
            Mathf.Clamp(
                Mathf.Round(glowfruitJarCapacitySlider.value),
                GlowfruitJarCapacityMinimum,
                GlowfruitJarCapacityMaximum));
        SetGlowfruitJarCapacity(glowfruitJarCapacitySlider.value, false);
        CreateText(
            parent,
            "GlowfruitJarCapacityRange",
            "100 - 2,000 ml (apply on reset)",
            12,
            new Color(0.63f, 0.76f, 0.84f),
            new Vector2(0f, groupCenter - 42f),
            new Vector2(280f, 22f),
            TextAnchor.MiddleCenter);
    }

    private void OnGlowfruitJarCapacitySliderChanged(float sliderValue)
    {
        SetGlowfruitJarCapacity(sliderValue, true);
    }

    private void SetGlowfruitJarCapacity(float sliderValue, bool savePreference)
    {
        glowfruitJarCapacity = Mathf.Clamp(
            Mathf.Round(sliderValue),
            GlowfruitJarCapacityMinimum,
            GlowfruitJarCapacityMaximum);
        if (savePreference)
        {
            PlayerPrefs.SetFloat(
                GlowfruitJarCapacityPreference,
                glowfruitJarCapacity);
        }

        if (glowfruitJarCapacityValueText)
        {
            glowfruitJarCapacityValueText.text = $"{glowfruitJarCapacity:F0} ml";
        }

        if (glowfruitJarFillSlider)
        {
            glowfruitJarFillSlider.maxValue = glowfruitJarCapacity;
            if (glowfruitJarFillAmount > glowfruitJarCapacity)
            {
                glowfruitJarFillSlider.SetValueWithoutNotify(glowfruitJarCapacity);
                SetGlowfruitJarFillAmount(glowfruitJarCapacity, savePreference);
            }
        }
    }

    private void OnGlowfruitJarFillSliderChanged(float sliderValue)
    {
        SetGlowfruitJarFillAmount(sliderValue, true);
    }

    private void SetGlowfruitJarFillAmount(float sliderValue, bool savePreference)
    {
        glowfruitJarFillAmount = Mathf.Clamp(
            Mathf.Round(sliderValue),
            0f,
            glowfruitJarCapacity);
        if (savePreference)
        {
            PlayerPrefs.SetFloat(
                GlowfruitJarFillAmountPreference,
                glowfruitJarFillAmount);
        }

        if (glowfruitJarFillValueText)
        {
            glowfruitJarFillValueText.text = $"{glowfruitJarFillAmount:F0} ml";
        }

        if (glowfruitJarFillSlider
            && !Mathf.Approximately(
                glowfruitJarFillSlider.value,
                glowfruitJarFillAmount))
        {
            glowfruitJarFillSlider.SetValueWithoutNotify(glowfruitJarFillAmount);
        }
    }

    private void CreatePreviewScaleSlider(RectTransform parent)
    {
        const float groupCenter = -45f;
        CreateText(
            parent,
            "PreviewScaleLabel",
            "Minigame scale",
            15,
            new Color(0.76f, 0.84f, 0.9f),
            new Vector2(0f, groupCenter + 28f),
            new Vector2(280f, 24f),
            TextAnchor.MiddleCenter);
        previewScaleValueText = CreateText(
            parent,
            "PreviewScaleValue",
            string.Empty,
            20,
            new Color(0.5f, 0.87f, 1f),
            new Vector2(0f, groupCenter + 3f),
            new Vector2(160f, 30f),
            TextAnchor.MiddleCenter);

        var savedValue = PlayerPrefs.GetFloat(
            PreviewScalePreference,
            PreviewScaleToSliderValue(1f));
        previewScaleSlider = CreateSliderControl(
            parent,
            "PreviewScaleSlider",
            groupCenter - 20f,
            PreviewScaleSliderMaximum,
            savedValue,
            OnPreviewScaleSliderChanged);
        SetPreviewScaleSliderValue(previewScaleSlider.value, false);
        CreateText(
            parent,
            "PreviewScaleRange",
            "50%  -  400%",
            12,
            new Color(0.63f, 0.76f, 0.84f),
            new Vector2(0f, groupCenter - 42f),
            new Vector2(280f, 22f),
            TextAnchor.MiddleCenter);
    }

    private void OnPreviewScaleSliderChanged(float sliderValue)
    {
        SetPreviewScaleSliderValue(sliderValue, true);
    }

    private void SetPreviewScaleSliderValue(float sliderValue, bool savePreference)
    {
        zoomFactor = PreviewScaleFromSliderValue(sliderValue);
        if (simulationRoot)
        {
            simulationRoot.localScale = Vector3.one * EffectiveScale;
        }

        if (savePreference)
        {
            PlayerPrefs.SetFloat(PreviewScalePreference, sliderValue);
        }

        UpdatePreviewScaleControls();
    }

    private void UpdatePreviewScaleControls()
    {
        if (previewScaleSlider)
        {
            previewScaleSlider.SetValueWithoutNotify(
                PreviewScaleToSliderValue(zoomFactor));
        }

        if (previewScaleValueText)
        {
            previewScaleValueText.text = $"{zoomFactor * 100f:F0}%";
        }
    }

    private void CreateMoldRingVariationSlider(RectTransform parent)
    {
        const float groupCenter = 135f;
        CreateText(
            parent,
            "MoldRingVariationLabel",
            "Mold white-ring width variation",
            15,
            new Color(0.76f, 0.84f, 0.9f),
            new Vector2(0f, groupCenter + 28f),
            new Vector2(280f, 24f),
            TextAnchor.MiddleCenter);
        moldRingVariationValueText = CreateText(
            parent,
            "MoldRingVariationValue",
            string.Empty,
            20,
            new Color(0.5f, 0.87f, 1f),
            new Vector2(0f, groupCenter + 3f),
            new Vector2(160f, 30f),
            TextAnchor.MiddleCenter);

        var savedValue = PlayerPrefs.GetFloat(
            MoldRingVariationPreference,
            DefaultMoldRingVariationSliderValue);
        var slider = CreateSliderControl(
            parent,
            "MoldRingVariationSlider",
            groupCenter - 20f,
            MoldRingVariationSliderMaximum,
            savedValue,
            OnMoldRingVariationSliderChanged);
        SetMoldRingVariationSliderValue(slider.value, false);
        CreateText(
            parent,
            "MoldRingVariationRange",
            "0% (uniform)  -  300% (extreme width variation)",
            12,
            new Color(0.63f, 0.76f, 0.84f),
            new Vector2(0f, groupCenter - 42f),
            new Vector2(280f, 22f),
            TextAnchor.MiddleCenter);
    }

    private void CreateMoldCircleCoverageSlider(RectTransform parent)
    {
        const float groupCenter = 45f;
        CreateText(
            parent,
            "MoldCircleCoverageLabel",
            "Drops with mold circles",
            15,
            new Color(0.76f, 0.84f, 0.9f),
            new Vector2(0f, groupCenter + 28f),
            new Vector2(280f, 24f),
            TextAnchor.MiddleCenter);
        moldCircleCoverageValueText = CreateText(
            parent,
            "MoldCircleCoverageValue",
            string.Empty,
            20,
            new Color(0.5f, 0.87f, 1f),
            new Vector2(0f, groupCenter + 3f),
            new Vector2(160f, 30f),
            TextAnchor.MiddleCenter);

        var savedValue = PlayerPrefs.GetFloat(
            MoldCircleCoveragePreference,
            DefaultMoldCircleCoverageSliderValue);
        var slider = CreateSliderControl(
            parent,
            "MoldCircleCoverageSlider",
            groupCenter - 20f,
            MoldSliderMaximum,
            savedValue,
            OnMoldCircleCoverageSliderChanged);
        SetMoldCircleCoverageSliderValue(slider.value, false);
        CreateText(
            parent,
            "MoldCircleCoverageRange",
            "0% (none)  -  100% (all mold drops)",
            12,
            new Color(0.63f, 0.76f, 0.84f),
            new Vector2(0f, groupCenter - 42f),
            new Vector2(280f, 22f),
            TextAnchor.MiddleCenter);
    }

    private void CreateDropSizeSlider(RectTransform parent)
    {
        const float groupCenter = -135f;
        CreateText(
            parent,
            "DropSizeMultiplierLabel",
            "Glowfruit drop size",
            15,
            new Color(0.76f, 0.84f, 0.9f),
            new Vector2(0f, groupCenter + 28f),
            new Vector2(280f, 24f),
            TextAnchor.MiddleCenter);
        dropSizeMultiplierValueText = CreateText(
            parent,
            "DropSizeMultiplierValue",
            string.Empty,
            20,
            new Color(0.5f, 0.87f, 1f),
            new Vector2(0f, groupCenter + 3f),
            new Vector2(160f, 30f),
            TextAnchor.MiddleCenter);

        var savedValue = PlayerPrefs.GetFloat(
            DropSizeMultiplierPreference,
            DropSizeSliderValueFromMultiplier(
                LiquidSimulation.GlowfruitDropRadiusMultiplier));
        dropSizeMultiplierSlider = CreateSliderControl(
            parent,
            "DropSizeMultiplierSlider",
            groupCenter - 20f,
            DropSizeSliderMaximum,
            savedValue,
            OnDropSizeMultiplierSliderChanged);
        SetDropSizeMultiplierSliderValue(dropSizeMultiplierSlider.value, false);
        CreateText(
            parent,
            "DropSizeMultiplierRange",
            "0.1x (smaller)  -  10x (larger)",
            12,
            new Color(0.63f, 0.76f, 0.84f),
            new Vector2(0f, groupCenter - 42f),
            new Vector2(280f, 22f),
            TextAnchor.MiddleCenter);
    }

    private void OnDropSizeMultiplierSliderChanged(float sliderValue)
    {
        SetDropSizeMultiplierSliderValue(sliderValue, true);
    }

    private void SetDropSizeMultiplierSliderValue(float sliderValue, bool savePreference)
    {
        dropSizeMultiplier = DropSizeMultiplierFromSliderValue(sliderValue);
        if (liquidSimulation != null && Scenarios[selectedScenarioIndex].CircularSourceLayout)
        {
            liquidSimulation.SetDropRadiusMultiplier(dropSizeMultiplier);
        }
        if (savePreference)
        {
            PlayerPrefs.SetFloat(DropSizeMultiplierPreference, sliderValue);
        }

        if (dropSizeMultiplierValueText)
        {
            dropSizeMultiplierValueText.text = $"{dropSizeMultiplier:F2}x";
        }
    }

    private static float DropSizeMultiplierFromSliderValue(float sliderValue)
    {
        var normalizedValue = Mathf.Clamp01(sliderValue / DropSizeSliderMaximum);
        var minimumExponent = Mathf.Log10(MinimumDropSizeMultiplier);
        var maximumExponent = Mathf.Log10(MaximumDropSizeMultiplier);
        return Mathf.Pow(
            10f,
            Mathf.Lerp(minimumExponent, maximumExponent, normalizedValue));
    }

    private static float DropSizeSliderValueFromMultiplier(float multiplier)
    {
        var minimumExponent = Mathf.Log10(MinimumDropSizeMultiplier);
        var maximumExponent = Mathf.Log10(MaximumDropSizeMultiplier);
        var normalizedValue = (
            Mathf.Log10(Mathf.Clamp(
                multiplier,
                MinimumDropSizeMultiplier,
                MaximumDropSizeMultiplier))
            - minimumExponent)
            / (maximumExponent - minimumExponent);
        return normalizedValue * DropSizeSliderMaximum;
    }

    private UnityEngine.UI.Slider CreateSliderControl(
        RectTransform parent,
        string objectName,
        float centerY,
        float maximum,
        float initialValue,
        UnityEngine.Events.UnityAction<float> onValueChanged,
        Vector2? size = null,
        bool vertical = false,
        float centerX = 0f)
    {
        var sliderObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(UnityEngine.UI.Slider));
        var slider = sliderObject.GetComponent<UnityEngine.UI.Slider>();
        var sliderRect = slider.GetComponent<RectTransform>();
        sliderRect.SetParent(parent, false);
        sliderRect.anchorMin = new Vector2(0.5f, 0.5f);
        sliderRect.anchorMax = new Vector2(0.5f, 0.5f);
        sliderRect.pivot = new Vector2(0.5f, 0.5f);
        sliderRect.anchoredPosition = new Vector2(centerX, centerY);
        sliderRect.sizeDelta = size
            ?? (vertical ? new Vector2(20f, 240f) : new Vector2(240f, 20f));

        var background = new GameObject(
                "Background",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        background.transform.SetParent(sliderRect, false);
        background.rectTransform.anchorMin = Vector2.zero;
        background.rectTransform.anchorMax = Vector2.one;
        background.rectTransform.offsetMin = Vector2.zero;
        background.rectTransform.offsetMax = Vector2.zero;
        background.color = new Color(0.16f, 0.22f, 0.27f, 1f);
        background.raycastTarget = true;

        var fillArea = CreateRect(sliderRect, "Fill Area");
        fillArea.anchorMin = Vector2.zero;
        fillArea.anchorMax = Vector2.one;
        fillArea.offsetMin = vertical
            ? new Vector2(6f, 8f)
            : new Vector2(8f, 6f);
        fillArea.offsetMax = vertical
            ? new Vector2(-6f, -8f)
            : new Vector2(-8f, -6f);
        var fill = new GameObject(
                "Fill",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        fill.transform.SetParent(fillArea, false);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = Vector2.zero;
        fill.rectTransform.offsetMax = Vector2.zero;
        fill.color = new Color(0.28f, 0.78f, 0.86f, 1f);
        fill.raycastTarget = false;

        var handleArea = CreateRect(sliderRect, "Handle Slide Area");
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = vertical
            ? new Vector2(0f, 8f)
            : new Vector2(8f, 0f);
        handleArea.offsetMax = vertical
            ? new Vector2(0f, -8f)
            : new Vector2(-8f, 0f);
        var handle = new GameObject(
                "Handle",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        handle.transform.SetParent(handleArea, false);
        handle.rectTransform.anchorMin = Vector2.zero;
        handle.rectTransform.anchorMax = vertical
            ? new Vector2(1f, 0f)
            : new Vector2(0f, 1f);
        handle.rectTransform.sizeDelta = vertical
            ? new Vector2(0f, 14f)
            : new Vector2(14f, 0f);
        handle.color = Color.white;
        handle.raycastTarget = true;

        slider.minValue = 0f;
        slider.maxValue = maximum;
        slider.direction = vertical
            ? UnityEngine.UI.Slider.Direction.BottomToTop
            : UnityEngine.UI.Slider.Direction.LeftToRight;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.navigation = new Navigation
        {
            mode = Navigation.Mode.None
        };
        slider.value = Mathf.Clamp(initialValue, slider.minValue, slider.maxValue);
        slider.onValueChanged.AddListener(onValueChanged);
        return slider;
    }

    private UnityEngine.UI.Dropdown CreateScenarioDropdown(RectTransform parent)
    {
        var dropdownObject = new GameObject(
            "ScenarioDropdown",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(UnityEngine.UI.Image),
            typeof(UnityEngine.UI.Dropdown));
        dropdownObject.SetActive(false);
        var dropdown = dropdownObject.GetComponent<UnityEngine.UI.Dropdown>();
        var dropdownImage = dropdownObject.GetComponent<UnityEngine.UI.Image>();
        var dropdownRect = dropdownObject.GetComponent<RectTransform>();
        dropdownRect.SetParent(parent, false);
        dropdownRect.anchorMin = new Vector2(0.5f, 0.5f);
        dropdownRect.anchorMax = new Vector2(0.5f, 0.5f);
        dropdownRect.pivot = new Vector2(0.5f, 0.5f);
        dropdownRect.anchoredPosition = new Vector2(0f, 73f);
        dropdownRect.sizeDelta = new Vector2(520f, 38f);
        dropdownImage.color = new Color(0.08f, 0.16f, 0.21f, 1f);

        var caption = CreateText(
            dropdownRect,
            "Caption",
            string.Empty,
            15,
            Color.white,
            Vector2.zero,
            Vector2.zero,
            TextAnchor.MiddleLeft);
        caption.rectTransform.anchorMin = Vector2.zero;
        caption.rectTransform.anchorMax = Vector2.one;
        caption.rectTransform.offsetMin = new Vector2(14f, 0f);
        caption.rectTransform.offsetMax = new Vector2(-42f, 0f);

        var arrow = CreateText(
            dropdownRect,
            "Arrow",
            "v",
            16,
            Color.white,
            Vector2.zero,
            Vector2.zero,
            TextAnchor.MiddleCenter);
        arrow.rectTransform.anchorMin = new Vector2(1f, 0f);
        arrow.rectTransform.anchorMax = new Vector2(1f, 1f);
        arrow.rectTransform.pivot = new Vector2(1f, 0.5f);
        arrow.rectTransform.anchoredPosition = new Vector2(-8f, 0f);
        arrow.rectTransform.sizeDelta = new Vector2(28f, 0f);

        var templateObject = new GameObject(
            "Template",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(UnityEngine.UI.Image),
            typeof(UnityEngine.UI.ScrollRect));
        templateObject.transform.SetParent(dropdownRect, false);
        templateObject.SetActive(false);
        var templateRect = templateObject.GetComponent<RectTransform>();
        templateRect.anchorMin = new Vector2(0f, 1f);
        templateRect.anchorMax = new Vector2(1f, 1f);
        templateRect.pivot = new Vector2(0.5f, 0f);
        templateRect.anchoredPosition = new Vector2(0f, 2f);
        templateRect.sizeDelta = new Vector2(0f, 420f);
        var templateImage = templateObject.GetComponent<UnityEngine.UI.Image>();
        templateImage.color = new Color(0.05f, 0.1f, 0.14f, 1f);

        var viewportObject = new GameObject(
            "Viewport",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(UnityEngine.UI.Image),
            typeof(UnityEngine.UI.Mask));
        viewportObject.transform.SetParent(templateRect, false);
        var viewportRect = viewportObject.GetComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = Vector2.zero;
        viewportRect.offsetMax = Vector2.zero;
        viewportObject.GetComponent<UnityEngine.UI.Image>().color = Color.white;
        viewportObject.GetComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;

        var contentObject = new GameObject(
            "Content",
            typeof(RectTransform),
            typeof(UnityEngine.UI.VerticalLayoutGroup),
            typeof(UnityEngine.UI.ContentSizeFitter));
        contentObject.transform.SetParent(viewportRect, false);
        var contentRect = contentObject.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = Vector2.zero;
        var layout = contentObject.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = contentObject.GetComponent<UnityEngine.UI.ContentSizeFitter>();
        fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

        var itemObject = new GameObject(
            "Item",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(UnityEngine.UI.Image),
            typeof(UnityEngine.UI.Toggle),
            typeof(UnityEngine.UI.LayoutElement));
        itemObject.transform.SetParent(contentRect, false);
        var itemRect = itemObject.GetComponent<RectTransform>();
        itemRect.sizeDelta = new Vector2(0f, 34f);
        itemObject.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 34f;
        var itemImage = itemObject.GetComponent<UnityEngine.UI.Image>();
        itemImage.color = new Color(0.08f, 0.16f, 0.21f, 1f);
        var toggle = itemObject.GetComponent<UnityEngine.UI.Toggle>();
        toggle.targetGraphic = itemImage;
        var checkmark = CreatePanel(
            itemRect,
            "Checkmark",
            new Color(0.28f, 0.78f, 0.86f, 1f),
            false);
        checkmark.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        checkmark.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        checkmark.rectTransform.pivot = new Vector2(0f, 0.5f);
        checkmark.rectTransform.anchoredPosition = new Vector2(9f, 0f);
        checkmark.rectTransform.sizeDelta = new Vector2(10f, 10f);
        toggle.graphic = checkmark;
        var itemText = CreateText(
            itemRect,
            "Item Label",
            string.Empty,
            15,
            Color.white,
            Vector2.zero,
            Vector2.zero,
            TextAnchor.MiddleLeft);
        itemText.rectTransform.anchorMin = Vector2.zero;
        itemText.rectTransform.anchorMax = Vector2.one;
        itemText.rectTransform.offsetMin = new Vector2(28f, 0f);
        itemText.rectTransform.offsetMax = new Vector2(-8f, 0f);

        var scrollRect = templateObject.GetComponent<UnityEngine.UI.ScrollRect>();
        scrollRect.viewport = viewportRect;
        scrollRect.content = contentRect;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.scrollSensitivity = 32f;
        scrollRect.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
        dropdown.targetGraphic = dropdownImage;
        dropdown.template = templateRect;
        dropdown.captionText = caption;
        dropdown.itemText = itemText;
        dropdown.options.Clear();
        foreach (var scenario in Scenarios)
        {
            dropdown.options.Add(new UnityEngine.UI.Dropdown.OptionData(scenario.Name));
        }

        dropdown.value = selectedScenarioIndex;
        dropdown.onValueChanged.AddListener(SelectScenario);
        dropdownObject.SetActive(true);
        dropdown.RefreshShownValue();
        return dropdown;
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

    private readonly struct LiquidLayer
    {
        internal LiquidLayer(float amount, LiquidPreset liquid)
        {
            Amount = amount;
            Liquid = liquid;
        }

        internal float Amount { get; }
        internal LiquidPreset Liquid { get; }
    }

    private readonly struct PreviewScenario
    {
        internal PreviewScenario(
            string id,
            string name,
            string description,
            string receiverSpriteName,
            float receiverCapacity,
            float receiverAmount,
            LiquidPreset receiverLiquid,
            string sourceSpriteName,
            float sourceCapacity,
            float sourceAmount,
            LiquidPreset sourceLiquid,
            float sourceSecondaryAmount = 0f,
            LiquidPreset sourceSecondaryLiquid = default(LiquidPreset),
            float receiverSecondaryAmount = 0f,
            LiquidPreset receiverSecondaryLiquid = default(LiquidPreset),
            float receiverRotationDegrees = 0f,
            float sourceRotationDegrees = 0f,
            ScenarioPlacement placement = ScenarioPlacement.SideBySide,
            ContainerBoundaryData receiverBoundaryOverride = null,
            ContainerBoundaryData sourceBoundaryOverride = null,
            float receiverScaleOverride = 0f,
            float sourceScaleOverride = 0f,
            bool usesFunnelWalls = false,
            LiquidLayer[] sourceAdditionalLiquids = null,
            bool neverMixLiquidsWithSameDensity = false,
            string thirdSpriteName = null,
            float thirdCapacity = 0f,
            float thirdAmount = 0f,
            LiquidPreset thirdLiquid = default(LiquidPreset),
            float receiverScaleMultiplier = 1f,
            float thirdAmountDisplayMultiplier = 1f,
            int additionalSourceCount = 0,
            bool circularSourceLayout = false)
        {
            Id = id;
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
            SourceSecondaryAmount = sourceSecondaryAmount;
            SourceSecondaryLiquid = sourceSecondaryLiquid;
            ReceiverSecondaryAmount = receiverSecondaryAmount;
            ReceiverSecondaryLiquid = receiverSecondaryLiquid;
            ReceiverRotationDegrees = receiverRotationDegrees;
            SourceRotationDegrees = sourceRotationDegrees;
            Placement = placement;
            ReceiverBoundaryOverride = receiverBoundaryOverride;
            SourceBoundaryOverride = sourceBoundaryOverride;
            ReceiverScaleOverride = receiverScaleOverride;
            SourceScaleOverride = sourceScaleOverride;
            UsesFunnelWalls = usesFunnelWalls;
            SourceAdditionalLiquids = sourceAdditionalLiquids ?? Array.Empty<LiquidLayer>();
            NeverMixLiquidsWithSameDensity = neverMixLiquidsWithSameDensity;
            ThirdSpriteName = thirdSpriteName;
            ThirdCapacity = thirdCapacity;
            ThirdAmount = thirdAmount;
            ThirdLiquid = thirdLiquid;
            ReceiverScaleMultiplier = receiverScaleMultiplier;
            ThirdAmountDisplayMultiplier = thirdAmountDisplayMultiplier;
            AdditionalSourceCount = additionalSourceCount;
            CircularSourceLayout = circularSourceLayout;
        }

        internal string Id { get; }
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
        internal float SourceSecondaryAmount { get; }
        internal LiquidPreset SourceSecondaryLiquid { get; }
        internal float ReceiverSecondaryAmount { get; }
        internal LiquidPreset ReceiverSecondaryLiquid { get; }
        internal float ReceiverRotationDegrees { get; }
        internal float SourceRotationDegrees { get; }
        internal ScenarioPlacement Placement { get; }
        internal ContainerBoundaryData ReceiverBoundaryOverride { get; }
        internal ContainerBoundaryData SourceBoundaryOverride { get; }
        internal float ReceiverScaleOverride { get; }
        internal float SourceScaleOverride { get; }
        internal bool UsesFunnelWalls { get; }
        internal LiquidLayer[] SourceAdditionalLiquids { get; }
        internal bool NeverMixLiquidsWithSameDensity { get; }
        internal string ThirdSpriteName { get; }
        internal float ThirdCapacity { get; }
        internal float ThirdAmount { get; }
        internal LiquidPreset ThirdLiquid { get; }
        internal float ReceiverScaleMultiplier { get; }
        internal float ThirdAmountDisplayMultiplier { get; }
        internal int AdditionalSourceCount { get; }
        internal bool CircularSourceLayout { get; }
    }

    private enum ScenarioPlacement
    {
        SideBySide,
        NestedContainers,
        SourceAboveReceiver,
        ReceiverPartiallySubmerged,
        SingleAngledContainer,
        ThreeContainersAroundReceiver
    }
}
}

namespace RealisticLiquidTransfer
{

internal sealed partial class LiquidSimulation
{
    internal bool TryGetPreviewDropState(
        int dropId,
        out Vector2 position,
        out Vector2 velocity)
    {
        for (var index = 0; index < count; index++)
        {
            if (dropIds[index] == dropId)
            {
                position = positions[index];
                velocity = velocities[index];
                return true;
            }
        }

        position = Vector2.zero;
        velocity = Vector2.zero;
        return false;
    }
}

}
