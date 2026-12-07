#if LIQUID_TRANSFER_DEBUG_LOGGING
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidTransferMinigame
{
    private const string SurfaceShaderEnabledPref =
        "realliquidtransfer.surfaceshaderenabled";
    private const string ContainerWallsDebugVisiblePref =
        "realliquidtransfer.containerwallsdebugvisible";

    private Image[] funnelDebugLines;
    private Toggle surfaceShaderToggle;
    private Toggle showContainerWallsToggle;
    private readonly List<ContainerDebugLine> containerDebugLines =
        new List<ContainerDebugLine>();

    partial void InitializeDebugOptions()
    {
        CreateDebugOptionsPanel();
        CreateContainerDebugVisuals(receivingContainer);
        CreateContainerDebugVisuals(sourceContainer);
        UpdateContainerDebugLines();
        liquidSimulation.SetContainerAssignmentColoringEnabled(showContainerWallsToggle.isOn);
        liquidSimulation.SetSurfaceShaderEnabled(!surfaceShaderToggle.isOn);
    }

    partial void UpdateDebugContainerLines()
    {
        UpdateContainerDebugLines();
    }

    partial void CreateDebugFunnelLines()
    {
        funnelDebugLines = new Image[FunnelGeometry.WallPointCount / 2];
        for (var index = 0; index < funnelDebugLines.Length; index++)
        {
            funnelDebugLines[index] = CreateFunnelDebugLine(index);
        }
    }

    private Image CreateFunnelDebugLine(int index)
    {
        var image = new GameObject(
                $"FunnelHitboxDebug{index}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image))
            .GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(screenRoot, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(1f, 2f);
        image.color = Color.blue;
        image.raycastTarget = false;
        return image;
    }

    private void CreateDebugOptionsPanel()
    {
        var panel = new GameObject(
                "LiquidDebugPanel",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        var panelRect = panel.rectTransform;
        panelRect.SetParent(overlayRoot, false);
        panelRect.anchorMin = new Vector2(0f, 1f);
        panelRect.anchorMax = new Vector2(0f, 1f);
        panelRect.pivot = new Vector2(0f, 1f);
        panelRect.anchoredPosition = new Vector2(20f, -20f);
        panelRect.sizeDelta = new Vector2(640f, 224f);
        panel.color = new Color(0f, 0f, 0f, 0.75f);
        panel.raycastTarget = false;

        var toggleObject = new GameObject(
            "SurfaceShaderOffToggle",
            typeof(RectTransform),
            typeof(UnityEngine.UI.Toggle));
        surfaceShaderToggle = toggleObject.GetComponent<UnityEngine.UI.Toggle>();
        var toggleRect = surfaceShaderToggle.GetComponent<RectTransform>();
        toggleRect.SetParent(panelRect, false);
        toggleRect.anchorMin = new Vector2(0f, 1f);
        toggleRect.anchorMax = new Vector2(0f, 1f);
        toggleRect.pivot = new Vector2(0f, 1f);
        toggleRect.anchoredPosition = new Vector2(10f, -10f);
        toggleRect.sizeDelta = new Vector2(24f, 24f);

        var background = new GameObject(
                "CheckboxBackground",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        var backgroundRect = background.rectTransform;
        backgroundRect.SetParent(toggleRect, false);
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.sizeDelta = Vector2.zero;
        background.color = new Color(0.18f, 0.18f, 0.18f, 1f);
        background.raycastTarget = true;

        var checkmark = new GameObject(
                "CheckboxCheckmark",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        var checkmarkRect = checkmark.rectTransform;
        checkmarkRect.SetParent(backgroundRect, false);
        checkmarkRect.anchorMin = Vector2.zero;
        checkmarkRect.anchorMax = Vector2.one;
        checkmarkRect.offsetMin = new Vector2(4f, 4f);
        checkmarkRect.offsetMax = new Vector2(-4f, -4f);
        checkmark.color = Color.white;
        checkmark.raycastTarget = false;
        surfaceShaderToggle.targetGraphic = background;
        surfaceShaderToggle.graphic = checkmark;
        surfaceShaderToggle.isOn = PlayerPrefs.GetInt(SurfaceShaderEnabledPref, 1) == 0;
        surfaceShaderToggle.onValueChanged.AddListener(shadersOff =>
        {
            var shaderEnabled = !shadersOff;
            PlayerPrefs.SetInt(SurfaceShaderEnabledPref, shaderEnabled ? 1 : 0);
            PlayerPrefs.Save();
            liquidSimulation.SetSurfaceShaderEnabled(shaderEnabled);
        });

        var toggleLabel = CreateDebugLabel(
            "SurfaceShaderToggleLabel",
            "Shaders off",
            panelRect,
            new Vector2(42f, -10f),
            new Vector2(220f, 24f),
            TextAnchor.MiddleLeft);
        toggleLabel.fontSize = 15;

        var wallsToggleObject = new GameObject(
            "ShowContainerWallsToggle",
            typeof(RectTransform),
            typeof(UnityEngine.UI.Toggle));
        showContainerWallsToggle = wallsToggleObject.GetComponent<UnityEngine.UI.Toggle>();
        var wallsToggleRect = showContainerWallsToggle.GetComponent<RectTransform>();
        wallsToggleRect.SetParent(panelRect, false);
        wallsToggleRect.anchorMin = new Vector2(0f, 1f);
        wallsToggleRect.anchorMax = new Vector2(0f, 1f);
        wallsToggleRect.pivot = new Vector2(0f, 1f);
        wallsToggleRect.anchoredPosition = new Vector2(10f, -42f);
        wallsToggleRect.sizeDelta = new Vector2(24f, 24f);

        var wallsBackground = new GameObject(
                "WallsCheckboxBackground",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        var wallsBackgroundRect = wallsBackground.rectTransform;
        wallsBackgroundRect.SetParent(wallsToggleRect, false);
        wallsBackgroundRect.anchorMin = Vector2.zero;
        wallsBackgroundRect.anchorMax = Vector2.one;
        wallsBackgroundRect.sizeDelta = Vector2.zero;
        wallsBackground.color = new Color(0.18f, 0.18f, 0.18f, 1f);
        wallsBackground.raycastTarget = true;

        var wallsCheckmark = new GameObject(
                "WallsCheckboxCheckmark",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        var wallsCheckmarkRect = wallsCheckmark.rectTransform;
        wallsCheckmarkRect.SetParent(wallsBackgroundRect, false);
        wallsCheckmarkRect.anchorMin = Vector2.zero;
        wallsCheckmarkRect.anchorMax = Vector2.one;
        wallsCheckmarkRect.offsetMin = new Vector2(4f, 4f);
        wallsCheckmarkRect.offsetMax = new Vector2(-4f, -4f);
        wallsCheckmark.color = Color.white;
        wallsCheckmark.raycastTarget = false;
        showContainerWallsToggle.targetGraphic = wallsBackground;
        showContainerWallsToggle.graphic = wallsCheckmark;
        showContainerWallsToggle.isOn =
            PlayerPrefs.GetInt(ContainerWallsDebugVisiblePref, 1) != 0;
        showContainerWallsToggle.onValueChanged.AddListener(showWalls =>
        {
            PlayerPrefs.SetInt(ContainerWallsDebugVisiblePref, showWalls ? 1 : 0);
            PlayerPrefs.Save();
            SetContainerDebugLinesVisible(showWalls);
            liquidSimulation.SetContainerAssignmentColoringEnabled(showWalls);
        });

        var wallsToggleLabel = CreateDebugLabel(
            "ShowContainerWallsToggleLabel",
            "Show walls & color drops",
            panelRect,
            new Vector2(42f, -42f),
            new Vector2(220f, 24f),
            TextAnchor.MiddleLeft);
        wallsToggleLabel.fontSize = 15;

        var freezeToggleObject = new GameObject(
            "FreezeLiquidSimulationToggle",
            typeof(RectTransform),
            typeof(UnityEngine.UI.Toggle));
        var freezeSimulationToggle =
            freezeToggleObject.GetComponent<UnityEngine.UI.Toggle>();
        var freezeToggleRect = freezeSimulationToggle.GetComponent<RectTransform>();
        freezeToggleRect.SetParent(panelRect, false);
        freezeToggleRect.anchorMin = new Vector2(0f, 1f);
        freezeToggleRect.anchorMax = new Vector2(0f, 1f);
        freezeToggleRect.pivot = new Vector2(0f, 1f);
        freezeToggleRect.anchoredPosition = new Vector2(10f, -74f);
        freezeToggleRect.sizeDelta = new Vector2(24f, 24f);

        var freezeBackground = new GameObject(
                "FreezeCheckboxBackground",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        var freezeBackgroundRect = freezeBackground.rectTransform;
        freezeBackgroundRect.SetParent(freezeToggleRect, false);
        freezeBackgroundRect.anchorMin = Vector2.zero;
        freezeBackgroundRect.anchorMax = Vector2.one;
        freezeBackgroundRect.sizeDelta = Vector2.zero;
        freezeBackground.color = new Color(0.18f, 0.18f, 0.18f, 1f);
        freezeBackground.raycastTarget = true;

        var freezeCheckmark = new GameObject(
                "FreezeCheckboxCheckmark",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        var freezeCheckmarkRect = freezeCheckmark.rectTransform;
        freezeCheckmarkRect.SetParent(freezeBackgroundRect, false);
        freezeCheckmarkRect.anchorMin = Vector2.zero;
        freezeCheckmarkRect.anchorMax = Vector2.one;
        freezeCheckmarkRect.offsetMin = new Vector2(4f, 4f);
        freezeCheckmarkRect.offsetMax = new Vector2(-4f, -4f);
        freezeCheckmark.color = Color.white;
        freezeCheckmark.raycastTarget = false;
        freezeSimulationToggle.targetGraphic = freezeBackground;
        freezeSimulationToggle.graphic = freezeCheckmark;
        freezeSimulationToggle.isOn = false;
        freezeSimulationToggle.onValueChanged.AddListener(frozen =>
        {
            liquidSimulation.SetSimulationFrozen(frozen);
        });

        var freezeToggleLabel = CreateDebugLabel(
            "FreezeLiquidSimulationToggleLabel",
            "Freeze liquid movement",
            panelRect,
            new Vector2(42f, -74f),
            new Vector2(220f, 24f),
            TextAnchor.MiddleLeft);
        freezeToggleLabel.fontSize = 15;

        var wallOffsetLabel = CreateDebugLabel(
            "WallContactOffsetLabel",
            "Wall step-away",
            panelRect,
            new Vector2(280f, -10f),
            new Vector2(100f, 24f),
            TextAnchor.MiddleLeft);
        wallOffsetLabel.fontSize = 13;
        var wallOffsetSetting = Settings.Get<SettingFloat>(WallContactOffsetSetting.Name);
        if (wallOffsetSetting == null)
        {
            throw new System.InvalidOperationException(
                $"The '{WallContactOffsetSetting.Name}' Gameplay setting was not registered.");
        }
        var wallOffsetValue = CreateDebugLabel(
            "WallContactOffsetValue",
            string.Empty,
            panelRect,
            new Vector2(520f, -10f),
            new Vector2(35f, 24f),
            TextAnchor.MiddleRight);
        wallOffsetValue.fontSize = 13;
        var wallOffsetSlider = CreateDebugSlider(
            "WallContactOffsetSlider",
            panelRect,
            new Vector2(385f, -13f),
            new Vector2(130f, 18f),
            LiquidSimulation.MinimumWallContactOffset,
            LiquidSimulation.MaximumWallContactOffset,
            wallOffsetSetting.value,
            false);
        wallOffsetSlider.onValueChanged.AddListener(offset =>
        {
            wallOffsetSetting.value = offset;
            liquidSimulation.WallContactOffset = offset;
            wallOffsetValue.text = $"{offset:F2} px";
        });
        wallOffsetValue.text = $"{wallOffsetSlider.value:F2} px";

        var collisionPassesLabel = CreateDebugLabel(
            "DropCollisionPassesLabel",
            "Collision passes",
            panelRect,
            new Vector2(280f, -46f),
            new Vector2(100f, 24f),
            TextAnchor.MiddleLeft);
        collisionPassesLabel.fontSize = 13;
        var collisionPassesSetting = Settings.Get<SettingFloat>(DropCollisionPassesSetting.Name);
        if (collisionPassesSetting == null)
        {
            throw new System.InvalidOperationException(
                $"The '{DropCollisionPassesSetting.Name}' Gameplay setting was not registered.");
        }
        var collisionPassesValue = CreateDebugLabel(
            "DropCollisionPassesValue",
            string.Empty,
            panelRect,
            new Vector2(520f, -46f),
            new Vector2(35f, 24f),
            TextAnchor.MiddleRight);
        collisionPassesValue.fontSize = 13;
        var collisionPassesSlider = CreateDebugSlider(
            "DropCollisionPassesSlider",
            panelRect,
            new Vector2(385f, -49f),
            new Vector2(130f, 18f),
            LiquidSimulation.MinimumDropCollisionPasses,
            LiquidSimulation.MaximumDropCollisionPasses,
            collisionPassesSetting.value,
            true);
        collisionPassesSlider.onValueChanged.AddListener(passes =>
        {
            var roundedPasses = Mathf.RoundToInt(passes);
            collisionPassesSetting.value = roundedPasses;
            liquidSimulation.DropCollisionPasses = roundedPasses;
            collisionPassesValue.text = roundedPasses.ToString();
        });
        collisionPassesValue.text = Mathf.RoundToInt(collisionPassesSlider.value).ToString();

        var supportToleranceLabel = CreateDebugLabel(
            "DensitySwapSupportToleranceLabel",
            "Swap support gap",
            panelRect,
            new Vector2(280f, -78f),
            new Vector2(100f, 24f),
            TextAnchor.MiddleLeft);
        supportToleranceLabel.fontSize = 13;
        var supportToleranceSetting =
            Settings.Get<SettingFloat>(DensitySwapSupportToleranceSetting.Name);
        if (supportToleranceSetting == null)
        {
            throw new System.InvalidOperationException(
                $"The '{DensitySwapSupportToleranceSetting.Name}' Gameplay setting was not registered.");
        }

        var supportToleranceValue = CreateDebugLabel(
            "DensitySwapSupportToleranceValue",
            string.Empty,
            panelRect,
            new Vector2(520f, -78f),
            new Vector2(110f, 24f),
            TextAnchor.MiddleRight);
        supportToleranceValue.fontSize = 12;
        var supportToleranceSlider = CreateDebugSlider(
            "DensitySwapSupportToleranceSlider",
            panelRect,
            new Vector2(385f, -81f),
            new Vector2(130f, 18f),
            0f,
            1f,
            DensitySwapSliderFromSetting(
                supportToleranceSetting.value,
                LiquidSimulation.MinimumDensitySwapSupportContactTolerance,
                LiquidSimulation.MaximumDensitySwapSupportContactTolerance),
            false);
        supportToleranceSlider.onValueChanged.AddListener(sliderValue =>
        {
            var tolerance = DensitySwapSettingFromSlider(
                sliderValue,
                LiquidSimulation.MinimumDensitySwapSupportContactTolerance,
                LiquidSimulation.MaximumDensitySwapSupportContactTolerance);
            supportToleranceSetting.value = tolerance;
            liquidSimulation.DensitySwapSupportContactTolerance = tolerance;
            supportToleranceValue.text = $"{tolerance:F1} units";
        });
        supportToleranceValue.text = $"{supportToleranceSetting.value:F1} units";

        var activationVelocityLabel = CreateDebugLabel(
            "DensitySwapActivationVelocityLabel",
            "Swap start speed",
            panelRect,
            new Vector2(280f, -110f),
            new Vector2(100f, 24f),
            TextAnchor.MiddleLeft);
        activationVelocityLabel.fontSize = 13;
        var activationVelocitySetting =
            Settings.Get<SettingFloat>(DensitySwapActivationVelocityThresholdSetting.Name);
        if (activationVelocitySetting == null)
        {
            throw new System.InvalidOperationException(
                $"The '{DensitySwapActivationVelocityThresholdSetting.Name} Gameplay setting "
                + "was not registered.");
        }

        var activationVelocityValue = CreateDebugLabel(
            "DensitySwapActivationVelocityValue",
            string.Empty,
            panelRect,
            new Vector2(520f, -110f),
            new Vector2(110f, 24f),
            TextAnchor.MiddleRight);
        activationVelocityValue.fontSize = 12;
        var activationVelocitySlider = CreateDebugSlider(
            "DensitySwapActivationVelocitySlider",
            panelRect,
            new Vector2(385f, -113f),
            new Vector2(130f, 18f),
            0f,
            1f,
            DensitySwapSliderFromSetting(
                activationVelocitySetting.value,
                LiquidSimulation.MinimumDensitySwapActivationVelocityThreshold,
                LiquidSimulation.MaximumDensitySwapActivationVelocityThreshold),
            false);
        activationVelocitySlider.onValueChanged.AddListener(sliderValue =>
        {
            var speed = DensitySwapSettingFromSlider(
                sliderValue,
                LiquidSimulation.MinimumDensitySwapActivationVelocityThreshold,
                LiquidSimulation.MaximumDensitySwapActivationVelocityThreshold);
            activationVelocitySetting.value = speed;
            liquidSimulation.DensitySwapActivationVelocityThreshold = speed;
            activationVelocityValue.text = $"{speed:F1} units/s";
        });
        activationVelocityValue.text = $"{activationVelocitySetting.value:F1} units/s";

        var minimumSwapSpeedLabel = CreateDebugLabel(
            "DensitySwapMinimumSpeedLabel",
            "Swap min speed",
            panelRect,
            new Vector2(280f, -142f),
            new Vector2(100f, 24f),
            TextAnchor.MiddleLeft);
        minimumSwapSpeedLabel.fontSize = 13;
        var minimumSwapSpeedSetting =
            Settings.Get<SettingFloat>(DensitySwapMinimumSpeedSetting.Name);
        if (minimumSwapSpeedSetting == null)
        {
            throw new System.InvalidOperationException(
                $"The '{DensitySwapMinimumSpeedSetting.Name}' Gameplay setting "
                + "was not registered.");
        }

        var minimumSwapSpeedValue = CreateDebugLabel(
            "DensitySwapMinimumSpeedValue",
            string.Empty,
            panelRect,
            new Vector2(520f, -142f),
            new Vector2(110f, 24f),
            TextAnchor.MiddleRight);
        minimumSwapSpeedValue.fontSize = 12;
        var minimumSwapSpeedSlider = CreateDebugSlider(
            "DensitySwapMinimumSpeedSlider",
            panelRect,
            new Vector2(385f, -145f),
            new Vector2(130f, 18f),
            LiquidSimulation.MinimumDensitySwapMinimumSpeed,
            LiquidSimulation.MaximumDensitySwapMinimumSpeed,
            DensitySwapSliderFromSetting(
                minimumSwapSpeedSetting.value,
                LiquidSimulation.MinimumDensitySwapMinimumSpeed,
                LiquidSimulation.MaximumDensitySwapMinimumSpeed),
            false);
        minimumSwapSpeedSlider.onValueChanged.AddListener(sliderValue =>
        {
            var speed = DensitySwapSettingFromSlider(
                sliderValue,
                LiquidSimulation.MinimumDensitySwapMinimumSpeed,
                LiquidSimulation.MaximumDensitySwapMinimumSpeed);
            minimumSwapSpeedSetting.value = speed;
            liquidSimulation.DensitySwapMinimumSpeed = speed;
            minimumSwapSpeedValue.text = $"{speed:F1} units/s";
        });
        minimumSwapSpeedValue.text = $"{minimumSwapSpeedSetting.value:F1} units/s";

        var maximumSwapSpeedLabel = CreateDebugLabel(
            "DensitySwapMaximumSpeedLabel",
            "Swap max speed",
            panelRect,
            new Vector2(280f, -174f),
            new Vector2(100f, 24f),
            TextAnchor.MiddleLeft);
        maximumSwapSpeedLabel.fontSize = 13;
        var maximumSwapSpeedSetting =
            Settings.Get<SettingFloat>(DensitySwapMaximumSpeedSetting.Name);
        if (maximumSwapSpeedSetting == null)
        {
            throw new System.InvalidOperationException(
                $"The '{DensitySwapMaximumSpeedSetting.Name}' Gameplay setting "
                + "was not registered.");
        }

        var maximumSwapSpeedValue = CreateDebugLabel(
            "DensitySwapMaximumSpeedValue",
            string.Empty,
            panelRect,
            new Vector2(520f, -174f),
            new Vector2(110f, 24f),
            TextAnchor.MiddleRight);
        maximumSwapSpeedValue.fontSize = 12;
        var maximumSwapSpeedSlider = CreateDebugSlider(
            "DensitySwapMaximumSpeedSlider",
            panelRect,
            new Vector2(385f, -177f),
            new Vector2(130f, 18f),
            LiquidSimulation.MinimumDensitySwapMaximumSpeed,
            LiquidSimulation.MaximumDensitySwapMaximumSpeed,
            DensitySwapSliderFromSetting(
                maximumSwapSpeedSetting.value,
                LiquidSimulation.MinimumDensitySwapMaximumSpeed,
                LiquidSimulation.MaximumDensitySwapMaximumSpeed),
            false);
        maximumSwapSpeedSlider.onValueChanged.AddListener(sliderValue =>
        {
            var speed = DensitySwapSettingFromSlider(
                sliderValue,
                LiquidSimulation.MinimumDensitySwapMaximumSpeed,
                LiquidSimulation.MaximumDensitySwapMaximumSpeed);
            maximumSwapSpeedSetting.value = speed;
            liquidSimulation.DensitySwapMaximumSpeed = speed;
            maximumSwapSpeedValue.text = $"{speed:F1} units/s";
        });
        maximumSwapSpeedValue.text = $"{maximumSwapSpeedSetting.value:F1} units/s";

        var legend = CreateDebugLabel(
            "ContainerWallDebugLegend",
            "Sub walls: yellow | Other walls: blue\nOpening: red",
            panelRect,
            new Vector2(10f, -82f),
            new Vector2(270f, 40f),
            TextAnchor.MiddleLeft);
        legend.fontSize = 12;
    }

    private static float DensitySwapSettingFromSlider(
        float sliderValue,
        float minimum,
        float maximum)
    {
        var normalizedValue = Mathf.Pow(Mathf.Clamp01(sliderValue), 4f);
        return Mathf.Lerp(minimum, maximum, normalizedValue);
    }

    private static float DensitySwapSliderFromSetting(
        float settingValue,
        float minimum,
        float maximum)
    {
        var normalizedValue = Mathf.InverseLerp(minimum, maximum, settingValue);
        return Mathf.Pow(normalizedValue, 0.25f);
    }

    private static Slider CreateDebugSlider(
        string name,
        RectTransform parent,
        Vector2 position,
        Vector2 size,
        float minimum,
        float maximum,
        float value,
        bool wholeNumbers,
        bool saveSettingsOnPointerUp = true)
    {
        var slider = new GameObject(name, typeof(RectTransform), typeof(Slider))
            .GetComponent<Slider>();
        var sliderRect = slider.GetComponent<RectTransform>();
        sliderRect.SetParent(parent, false);
        sliderRect.anchorMin = new Vector2(0f, 1f);
        sliderRect.anchorMax = new Vector2(0f, 1f);
        sliderRect.pivot = new Vector2(0f, 1f);
        sliderRect.anchoredPosition = position;
        sliderRect.sizeDelta = size;

        var background = CreateSliderImage(
            $"{name}Background",
            sliderRect,
            new Vector2(0f, 0.5f),
            new Vector2(1f, 0.5f),
            Vector2.zero,
            new Vector2(0f, 6f),
            new Color(0.18f, 0.18f, 0.18f, 1f));
        background.raycastTarget = true;

        var fillArea = new GameObject($"{name}FillArea", typeof(RectTransform))
            .GetComponent<RectTransform>();
        fillArea.SetParent(sliderRect, false);
        fillArea.anchorMin = Vector2.zero;
        fillArea.anchorMax = Vector2.one;
        fillArea.offsetMin = new Vector2(6f, 0f);
        fillArea.offsetMax = new Vector2(-6f, 0f);
        var fill = CreateSliderImage(
            $"{name}Fill",
            fillArea,
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero,
            new Color(0.25f, 0.7f, 1f, 1f));
        fill.raycastTarget = false;

        var handleArea = new GameObject($"{name}HandleArea", typeof(RectTransform))
            .GetComponent<RectTransform>();
        handleArea.SetParent(sliderRect, false);
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = Vector2.zero;
        handleArea.offsetMax = Vector2.zero;
        var handle = CreateSliderImage(
            $"{name}Handle",
            handleArea,
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            new Vector2(14f, 14f),
            Color.white);
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.transition = Selectable.Transition.None;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = minimum;
        slider.maxValue = maximum;
        slider.wholeNumbers = wholeNumbers;
        slider.SetValueWithoutNotify(value);
        if (saveSettingsOnPointerUp)
        {
            var eventTrigger = slider.gameObject.AddComponent<EventTrigger>();
            var pointerUp = new EventTrigger.Entry
            {
                eventID = EventTriggerType.PointerUp
            };
            pointerUp.callback.AddListener(_ => Settings.SaveSettings());
            eventTrigger.triggers.Add(pointerUp);
        }

        return slider;
    }

    private static Image CreateSliderImage(
        string name,
        RectTransform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 offsetMin,
        Vector2 offsetMax,
        Color color)
    {
        var image = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image))
            .GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        image.color = color;
        return image;
    }

    private static UnityEngine.UI.Text CreateDebugLabel(
        string name,
        string text,
        RectTransform parent,
        Vector2 position,
        Vector2 size,
        TextAnchor alignment)
    {
        var label = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Text))
            .GetComponent<UnityEngine.UI.Text>();
        var rect = label.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = 14;
        label.alignment = alignment;
        label.color = Color.white;
        label.text = text;
        label.raycastTarget = false;
        return label;
    }

    private void CreateContainerDebugVisuals(ContainerVisual container)
    {
        AddContainerDebugPolyline(
            container,
            container.CenterWallPoints,
            false,
            GetCenterWallDebugColor(container),
            5f,
            "CenterWall");
        if (container.HasOpening)
        {
            AddContainerDebugLine(
                container,
                container.LeftOpeningPoint,
                container.RightOpeningPoint,
                new Color(1f, 0f, 0f, 1f),
                6f,
                "Opening",
                true);
        }
    }

    private void AddContainerDebugPolyline(
        ContainerVisual container,
        Vector2[] points,
        bool closed,
        Color color,
        float thickness,
        string lineName)
    {
        if (points == null || points.Length < 2)
        {
            return;
        }

        var segmentCount = closed ? points.Length : points.Length - 1;
        for (var index = 0; index < segmentCount; index++)
        {
            AddContainerDebugLine(
                container,
                points[index],
                points[(index + 1) % points.Length],
                color,
                thickness,
                $"{lineName}{index}",
                false);
        }
    }

    private void AddContainerDebugLine(
        ContainerVisual container,
        Vector2 start,
        Vector2 end,
        Color color,
        float thickness,
        string lineName,
        bool isOpening)
    {
        var image = new GameObject(
                $"{container.Transform.name}{lineName}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        var rect = image.rectTransform;
        rect.SetParent(screenRoot, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        var localThickness = thickness / Mathf.Max(fitScale, 0.001f);
        rect.sizeDelta = new Vector2(1f, localThickness);
        image.color = color;
        image.raycastTarget = false;
        image.gameObject.SetActive(showContainerWallsToggle.isOn);
        image.transform.SetAsLastSibling();
        containerDebugLines.Add(
            new ContainerDebugLine(image, container, start, end, localThickness, isOpening));
    }

    private void UpdateContainerDebugLines()
    {
        if (!showContainerWallsToggle.isOn)
        {
            return;
        }

        var receivingWallColor = GetCenterWallDebugColor(receivingContainer);
        var sourceWallColor = GetCenterWallDebugColor(sourceContainer);
        foreach (var line in containerDebugLines)
        {
            line.Image.color = line.IsOpening
                ? new Color(1f, 0f, 0f, 1f)
                : line.Container == receivingContainer
                    ? receivingWallColor
                    : sourceWallColor;
            var start = ToRootPoint(line.Container, line.Start);
            var end = ToRootPoint(line.Container, line.End);
            var direction = end - start;
            var rect = line.Image.rectTransform;
            rect.anchoredPosition = (start + end) * 0.5f;
            rect.sizeDelta = new Vector2(direction.magnitude, line.Thickness);
            rect.localRotation = Quaternion.Euler(
                0f,
                0f,
                Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }
    }

    private Color GetCenterWallDebugColor(ContainerVisual container)
    {
        var other = container == receivingContainer ? sourceContainer : receivingContainer;
        var transform = container.Transform;
        var isSubContainer = ContainerShapeCollision.IsSubContainer(
            container.CenterWallPoints,
            transform.anchoredPosition,
            transform.localScale.x,
            transform.localEulerAngles.z,
            GetOpeningWidth(container),
            GetOpeningWidth(other));
        return isSubContainer
            ? new Color(1f, 1f, 0f, 1f)
            : new Color(0.1f, 0.55f, 1f, 0.95f);
    }

    private void SetContainerDebugLinesVisible(bool visible)
    {
        foreach (var line in containerDebugLines)
        {
            line.Image.gameObject.SetActive(visible);
        }
    }

    private sealed class ContainerDebugLine
    {
        internal ContainerDebugLine(
            UnityEngine.UI.Image image,
            ContainerVisual container,
            Vector2 start,
            Vector2 end,
            float thickness,
            bool isOpening)
        {
            Image = image;
            Container = container;
            Start = start;
            End = end;
            Thickness = thickness;
            IsOpening = isOpening;
        }

        internal UnityEngine.UI.Image Image { get; }
        internal ContainerVisual Container { get; }
        internal Vector2 Start { get; }
        internal Vector2 End { get; }
        internal float Thickness { get; }
        internal bool IsOpening { get; }
    }

    partial void UpdateDebugFunnelLines()
    {
        for (var index = 0; index < funnelDebugLines.Length; index++)
        {
            var start = funnelWallPoints[index * 2];
            var end = funnelWallPoints[index * 2 + 1];
            var direction = end - start;
            var rect = funnelDebugLines[index].rectTransform;
            rect.anchoredPosition = (start + end) * 0.5f;
            rect.sizeDelta = new Vector2(
                direction.magnitude,
                FunnelGeometry.WallCollisionHalfWidth * funnelSpriteScale * 2f);
            rect.localRotation = Quaternion.Euler(
                0f,
                0f,
                Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }
    }
}
#endif
