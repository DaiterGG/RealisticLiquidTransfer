#if LIQUID_TRANSFER_DEBUG_LOGGING
using System.Collections.Generic;
using UnityEngine;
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
        panelRect.sizeDelta = new Vector2(640f, 140f);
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

        var concurrentSplashLabel = CreateDebugLabel(
            "ConcurrentSplashSoundsLabel",
            "Concurrent splashes",
            panelRect,
            new Vector2(280f, -10f),
            new Vector2(120f, 24f),
            TextAnchor.MiddleLeft);
        concurrentSplashLabel.fontSize = 13;

        var concurrentSplashValue = CreateDebugLabel(
            "ConcurrentSplashSoundsValue",
            liquidTransferAudio.MaximumConcurrentSplashSounds.ToString(),
            panelRect,
            new Vector2(580f, -10f),
            new Vector2(35f, 24f),
            TextAnchor.MiddleRight);
        concurrentSplashValue.fontSize = 13;

        var concurrentSplashSliderObject = new GameObject(
            "ConcurrentSplashSoundsSlider",
            typeof(RectTransform),
            typeof(UnityEngine.UI.Slider));
        var concurrentSplashSlider =
            concurrentSplashSliderObject.GetComponent<UnityEngine.UI.Slider>();
        var concurrentSplashSliderRect =
            concurrentSplashSlider.GetComponent<RectTransform>();
        concurrentSplashSliderRect.SetParent(panelRect, false);
        concurrentSplashSliderRect.anchorMin = new Vector2(0f, 1f);
        concurrentSplashSliderRect.anchorMax = new Vector2(0f, 1f);
        concurrentSplashSliderRect.pivot = new Vector2(0f, 1f);
        concurrentSplashSliderRect.anchoredPosition = new Vector2(405f, -12f);
        concurrentSplashSliderRect.sizeDelta = new Vector2(165f, 20f);

        var concurrentSplashTrack = new GameObject(
                "Track",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        var concurrentSplashTrackRect = concurrentSplashTrack.rectTransform;
        concurrentSplashTrackRect.SetParent(concurrentSplashSliderRect, false);
        concurrentSplashTrackRect.anchorMin = Vector2.zero;
        concurrentSplashTrackRect.anchorMax = Vector2.one;
        concurrentSplashTrackRect.sizeDelta = Vector2.zero;
        concurrentSplashTrack.color = new Color(0.25f, 0.25f, 0.25f, 1f);
        concurrentSplashTrack.raycastTarget = true;

        var concurrentSplashHandleArea = new GameObject(
                "HandleSlideArea",
                typeof(RectTransform))
            .GetComponent<RectTransform>();
        concurrentSplashHandleArea.SetParent(concurrentSplashSliderRect, false);
        concurrentSplashHandleArea.anchorMin = Vector2.zero;
        concurrentSplashHandleArea.anchorMax = Vector2.one;
        concurrentSplashHandleArea.offsetMin = new Vector2(8f, 0f);
        concurrentSplashHandleArea.offsetMax = new Vector2(-8f, 0f);

        var concurrentSplashHandle = new GameObject(
                "Handle",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        var concurrentSplashHandleRect = concurrentSplashHandle.rectTransform;
        concurrentSplashHandleRect.SetParent(concurrentSplashHandleArea, false);
        concurrentSplashHandleRect.anchorMin = Vector2.zero;
        concurrentSplashHandleRect.anchorMax = Vector2.one;
        concurrentSplashHandleRect.offsetMin = new Vector2(-5f, 0f);
        concurrentSplashHandleRect.offsetMax = new Vector2(5f, 0f);
        concurrentSplashHandle.color = Color.white;
        concurrentSplashHandle.raycastTarget = true;
        concurrentSplashSlider.minValue =
            LiquidTransferAudioController.MinConcurrentSplashSounds;
        concurrentSplashSlider.maxValue =
            LiquidTransferAudioController.MaxConcurrentSplashSounds;
        concurrentSplashSlider.wholeNumbers = true;
        concurrentSplashSlider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        concurrentSplashSlider.handleRect = concurrentSplashHandleRect;
        concurrentSplashSlider.targetGraphic = concurrentSplashHandle;
        concurrentSplashSlider.navigation = new Navigation
        {
            mode = Navigation.Mode.None
        };
        concurrentSplashSlider.value = liquidTransferAudio.MaximumConcurrentSplashSounds;
        concurrentSplashSlider.onValueChanged.AddListener(value =>
        {
            var maximumSounds = Mathf.RoundToInt(value);
            liquidTransferAudio.SetMaximumConcurrentSplashSounds(maximumSounds);
            concurrentSplashValue.text = maximumSounds.ToString();
        });

        var legend = CreateDebugLabel(
            "ContainerWallDebugLegend",
            "Sub walls: yellow | Inner walls: magenta\nOpening: red",
            panelRect,
            new Vector2(10f, -82f),
            new Vector2(270f, 40f),
            TextAnchor.MiddleLeft);
        legend.fontSize = 12;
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
        for (var wallIndex = 0; wallIndex < container.InteriorWallPoints.Length; wallIndex++)
        {
            AddContainerDebugPolyline(
                container,
                container.InteriorWallPoints[wallIndex],
                true,
                Color.magenta,
                5f,
                $"InnerWall{wallIndex}",
                true);
        }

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
        string lineName,
        bool isInnerWall = false)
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
                false,
                isInnerWall);
        }
    }

    private void AddContainerDebugLine(
        ContainerVisual container,
        Vector2 start,
        Vector2 end,
        Color color,
        float thickness,
        string lineName,
        bool isOpening,
        bool isInnerWall = false)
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
        var localThickness = thickness / Mathf.Max(EffectiveScale, 0.001f);
        rect.sizeDelta = new Vector2(1f, localThickness);
        image.color = color;
        image.raycastTarget = false;
        image.gameObject.SetActive(showContainerWallsToggle.isOn);
        image.transform.SetAsLastSibling();
        containerDebugLines.Add(
            new ContainerDebugLine(
                image,
                container,
                start,
                end,
                localThickness,
                isOpening,
                isInnerWall));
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
                : line.IsInnerWall
                    ? Color.magenta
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
            bool isOpening,
            bool isInnerWall)
        {
            Image = image;
            Container = container;
            Start = start;
            End = end;
            Thickness = thickness;
            IsOpening = isOpening;
            IsInnerWall = isInnerWall;
        }

        internal UnityEngine.UI.Image Image { get; }
        internal ContainerVisual Container { get; }
        internal Vector2 Start { get; }
        internal Vector2 End { get; }
        internal float Thickness { get; }
        internal bool IsOpening { get; }
        internal bool IsInnerWall { get; }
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
