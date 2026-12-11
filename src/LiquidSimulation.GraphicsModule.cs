using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidSimulation
{
    private const int MaximumShaderLiquidTypes = 75;
    private const string SpecialBubbleLiquidId = "lumalgae";
    private const float DirtyWaterContainerMotionScale = 0.5f;
    internal const float DefaultMoldRingWidthVariation = 0f;
    private const float CerealFrontOpacity = 0.45f;
    private const float LumalgaeScatterRadius = 30f;
    private float lumalgaeBubbleOpacity = 0.25f;
    private float lumalgaeShineRadius = 9f;
    private float lumalgaeDisabledPercent = 83f;
    private float lumalgaeOscillationFrom = 0.17f;
    private float lumalgaeOscillationTo = 1f;
    private float lumalgaeOscillationSpeed = 0.1f;

    private readonly List<LiquidDropGraphic> individualDropGraphics = new List<LiquidDropGraphic>();
    private readonly List<LiquidBubbleGraphic> bubbleGraphics = new List<LiquidBubbleGraphic>();
    private readonly List<LiquidBubbleGraphic> moldGraphics = new List<LiquidBubbleGraphic>();
    private readonly List<LiquidBubbleGraphic> cerealBackGraphics = new List<LiquidBubbleGraphic>();
    private readonly List<LiquidBubbleGraphic> cerealGraphics = new List<LiquidBubbleGraphic>();
    private readonly Vector2[] surfaceDropPositions = new Vector2[MaximumDrops];
    private readonly byte[] surfaceDropVolumes = new byte[MaximumDrops];
    private readonly Vector4[] surfaceDropColors = new Vector4[MaximumDrops];
    private readonly Dictionary<int, BubbleMotionState> bubbleMotionStates =
        new Dictionary<int, BubbleMotionState>();
    private readonly HashSet<int> activeBubbleDropIds = new HashSet<int>();
    private readonly List<int> staleBubbleDropIds = new List<int>();
    private readonly Vector2[] bubblePositions = new Vector2[MaximumDrops];
    private readonly float[] bubbleRadii = new float[MaximumDrops];
    private readonly float[] bubbleAlphas = new float[MaximumDrops];
    private readonly Vector2[] moldPositions = new Vector2[MaximumDrops];
    private readonly float[] moldRadii = new float[MaximumDrops];
    private readonly float[] moldAlphas = new float[MaximumDrops];
    private readonly float[] moldRingVariations = new float[MaximumDrops];
    private readonly Vector2[] cerealPositions = new Vector2[MaximumDrops];
    private readonly float[] cerealRadii = new float[MaximumDrops];
    private readonly float[] cerealAlphas = new float[MaximumDrops];
    private readonly float[] cerealFrontAlphas = new float[MaximumDrops];
    private readonly float[] cerealVariations = new float[MaximumDrops];
    private float moldRingWidthVariation = DefaultMoldRingWidthVariation;
    private float moldCircleCoverage = 0.25f;
    private LiquidSurfaceGraphic surfaceGraphic;
    private Material bubbleMaterial;
    private int bubbleUpdateFrame;
    private int specialBubbleTypeIndex = int.MinValue;
    private int moldTypeIndex = int.MinValue;
    private int cerealTypeIndex = int.MinValue;
    private RenderTexture densityRenderTexture;
    private RenderTexture opacityRenderTexture;
    private RenderTexture liquidTopRenderTexture;
    private RenderTexture liquidWeightsRenderTexture;
    private readonly RenderTexture[] surfaceFlowCoordinateTextures = new RenderTexture[2];
    private int surfaceFlowCoordinateTextureIndex;
    private Texture2D liquidPaletteTexture;
    private float[] dropLiquidFractions;
    private Vector4[] computeDropData;
    private Vector2[] computeDropFlowVelocities;
    private float[] computeDropRadii;
    private float[] computeDropOpacities;
    private int densityTextureWidth;
    private int densityTextureHeight;
    private int liquidAtlasColumns;
    private int liquidAtlasRows;
    private int liquidAtlasWidth;
    private int liquidAtlasHeight;
    private int densityComputePixelCount;
    private int clearAccumulationKernel;
    private int rasterizeDropsKernel;
    private int resolveDensityKernel;
    private int clearLiquidWeightAccumulationKernel;
    private int rasterizeLiquidWeightsKernel;
    private int resolveLiquidWeightsKernel;
    private int clearLiquidWeightsOutputKernel;
    private int resolveLiquidTopKernel;
    private ComputeBuffer densityAccumulationBuffer;
    private ComputeBuffer opacityAccumulationBuffer;
    private ComputeBuffer liquidWeightAccumulationBuffer;
    private ComputeBuffer computeDropDataBuffer;
    private ComputeBuffer computeDropFlowVelocityBuffer;
    private ComputeBuffer computeDropRadiusBuffer;
    private ComputeBuffer computeDropOpacityBuffer;
    private ComputeBuffer computeDropLiquidFractionsBuffer;
    private ComputeBuffer liquidTypeColorBuffer;
    private ComputeShader densityComputeShader;
    private bool useComputeRendering;
    private bool graphicsDirty = true;

    private void CreateGraphics()
    {
        var width = maximumScreenX - minimumScreenX;
        var height = maximumScreenY - minimumScreenY;

        densityTextureWidth = Mathf.Clamp(
            Mathf.CeilToInt(width * DensityTexturePixelsPerUnit),
            128,
            MaximumDensityTextureDimension);
        densityTextureHeight = Mathf.Clamp(
            Mathf.CeilToInt(height * DensityTexturePixelsPerUnit),
            128,
            MaximumDensityTextureDimension);
        densityComputePixelCount = densityTextureWidth * densityTextureHeight;
        var liquidTileCount = Mathf.Max(1, Mathf.CeilToInt(liquidTypeCount / 3f));
        liquidAtlasColumns = Mathf.Max(
            1,
            Mathf.CeilToInt(Mathf.Sqrt(
                liquidTileCount * (float)densityTextureHeight / densityTextureWidth)));
        liquidAtlasRows = Mathf.CeilToInt(liquidTileCount / (float)liquidAtlasColumns);
        liquidAtlasWidth = densityTextureWidth * liquidAtlasColumns;
        liquidAtlasHeight = densityTextureHeight * liquidAtlasRows;

        densityComputeShader = LiquidShaderAssets.DensityComputeShader;
        useComputeRendering = liquidTypeCount <= MaximumShaderLiquidTypes
            && liquidAtlasWidth <= SystemInfo.maxTextureSize
            && liquidAtlasHeight <= SystemInfo.maxTextureSize
            && LiquidShaderAssets.SurfaceMaterial
            && densityComputeShader
            && SystemInfo.supportsComputeShaders
            && SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf)
            && SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGB32);
        if (useComputeRendering)
        {
            densityRenderTexture = CreateFieldRenderTexture(
                densityTextureWidth,
                densityTextureHeight,
                RenderTextureFormat.ARGBHalf,
                "LiquidDensity");
            opacityRenderTexture = CreateFieldRenderTexture(
                densityTextureWidth,
                densityTextureHeight,
                RenderTextureFormat.ARGBHalf,
                "LiquidOpacity");
            liquidWeightsRenderTexture = CreateFieldRenderTexture(
                liquidAtlasWidth,
                liquidAtlasHeight,
                RenderTextureFormat.ARGBHalf,
                "LiquidWeights");
            liquidTopRenderTexture = CreateFieldRenderTexture(
                densityTextureWidth,
                densityTextureHeight,
                RenderTextureFormat.ARGB32,
                "LiquidTop");
            if (liquidTopRenderTexture)
            {
                liquidTopRenderTexture.filterMode = FilterMode.Point;
            }

            if (useComputeRendering && HasConfiguredLiquidSurfaceEffects())
            {
                surfaceFlowCoordinateTextures[0] = CreateFieldRenderTexture(
                    densityTextureWidth,
                    densityTextureHeight,
                    RenderTextureFormat.ARGBHalf,
                    "LiquidFlowCoordinates0");
                surfaceFlowCoordinateTextures[1] = CreateFieldRenderTexture(
                    densityTextureWidth,
                    densityTextureHeight,
                    RenderTextureFormat.ARGBHalf,
                    "LiquidFlowCoordinates1");
                useComputeRendering = surfaceFlowCoordinateTextures[0]
                    && surfaceFlowCoordinateTextures[1];
                if (useComputeRendering)
                {
                    ClearSurfaceFlowTexture(surfaceFlowCoordinateTextures[0]);
                    ClearSurfaceFlowTexture(surfaceFlowCoordinateTextures[1]);
                    surfaceFlowCoordinateTextureIndex = 0;
                }
            }

            useComputeRendering = densityRenderTexture
                && opacityRenderTexture
                && liquidWeightsRenderTexture
                && liquidTopRenderTexture
                && useComputeRendering;
            if (!useComputeRendering)
            {
                DestroyFieldRenderTexture(ref densityRenderTexture);
                DestroyFieldRenderTexture(ref opacityRenderTexture);
                DestroyFieldRenderTexture(ref liquidWeightsRenderTexture);
                DestroyFieldRenderTexture(ref liquidTopRenderTexture);
                DestroyFieldRenderTexture(ref surfaceFlowCoordinateTextures[0]);
                DestroyFieldRenderTexture(ref surfaceFlowCoordinateTextures[1]);
            }
        }

        if (useComputeRendering)
        {
            CreateLiquidPaletteTexture();
            InitializeComputeRendering();
        }
        else
        {
            DebugLog.Write(
                "Compute liquid rendering is unavailable; disabling liquid shaders and using individual drops.");
        }

        surfaceGraphic = new GameObject(
            "LiquidSurface",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(LiquidSurfaceGraphic)).GetComponent<LiquidSurfaceGraphic>();
        var rect = surfaceGraphic.rectTransform;
        rect.SetParent(root, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(
            (minimumScreenX + maximumScreenX) * 0.5f,
            (minimumScreenY + maximumScreenY) * 0.5f);
        surfaceGraphic.color = Color.white;
        surfaceGraphic.SetDensityTexture(densityRenderTexture);
        surfaceGraphic.SetSurfaceTextures(
            opacityRenderTexture,
            liquidTopRenderTexture,
            liquidWeightsRenderTexture,
            liquidPaletteTexture,
            new Vector2(width, height),
            new Vector2(1f / densityTextureWidth, 1f / densityTextureHeight),
            new Vector2(liquidAtlasColumns, liquidAtlasRows),
            liquidTypeCount);
        if (useComputeRendering)
        {
            surfaceGraphic.SetComputeBuffers(
                densityAccumulationBuffer,
                opacityAccumulationBuffer,
                liquidWeightAccumulationBuffer,
                computeDropDataBuffer,
                computeDropFlowVelocityBuffer,
                computeDropRadiusBuffer,
                computeDropOpacityBuffer,
                computeDropLiquidFractionsBuffer,
                liquidTypeColorBuffer);
        }
        if (useComputeRendering && LiquidShaderAssets.SurfaceMaterial)
        {
            surfaceGraphic.SetSurfaceMaterial(new Material(LiquidShaderAssets.SurfaceMaterial));
            bubbleMaterial = new Material(LiquidShaderAssets.SurfaceMaterial);
            bubbleMaterial.SetFloat("_BubbleMode", 2f);
            surfaceGraphic.SetBubbleMaterial(bubbleMaterial);
            if (surfaceFlowCoordinateTextures[0])
            {
                surfaceGraphic.SetWaterFlowTextures(
                    surfaceFlowCoordinateTextures[0],
                    surfaceFlowCoordinateTextures[1]);
            }
        }

        if (LiquidShaderAssets.SurfaceMaterial)
        {
            var moldMaterial = new Material(LiquidShaderAssets.SurfaceMaterial);
            moldMaterial.SetFloat("_BubbleMode", 3f);
            moldMaterial.SetFloat(
                "_MoldRingWidthVariation",
                moldRingWidthVariation);
            surfaceGraphic.SetMoldMaterial(moldMaterial);

            var cerealBackMaterial = new Material(LiquidShaderAssets.SurfaceMaterial);
            cerealBackMaterial.SetFloat("_BubbleMode", 4f);
            cerealBackMaterial.SetFloat("_CerealEdgeFade", 0f);
            surfaceGraphic.SetCerealBackMaterial(cerealBackMaterial);

            var cerealMaterial = new Material(LiquidShaderAssets.SurfaceMaterial);
            cerealMaterial.SetFloat("_BubbleMode", 4f);
            cerealMaterial.SetFloat("_CerealEdgeFade", 1f);
            surfaceGraphic.SetCerealMaterial(cerealMaterial);
        }

        surfaceGraphic.raycastTarget = false;
        surfaceGraphic.enabled = false;
        rect.SetAsFirstSibling();
        var graphicCount = Mathf.CeilToInt((float)MaximumDrops / DropsPerGraphic);
        var screenCenter = new Vector2(
            (minimumScreenX + maximumScreenX) * 0.5f,
            (minimumScreenY + maximumScreenY) * 0.5f);
        for (var i = 0; i < graphicCount; i++)
        {
            var graphic = new GameObject(
                $"IndividualDrops{i}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(LiquidDropGraphic)).GetComponent<LiquidDropGraphic>();
            var graphicRect = graphic.rectTransform;
            graphicRect.SetParent(root, false);
            graphicRect.anchorMin = new Vector2(0.5f, 0.5f);
            graphicRect.anchorMax = new Vector2(0.5f, 0.5f);
            graphicRect.pivot = new Vector2(0.5f, 0.5f);
            graphicRect.sizeDelta = new Vector2(width, height);
            graphicRect.anchoredPosition = screenCenter;
            graphic.color = Color.white;
            graphic.raycastTarget = false;
            graphic.enabled = false;
            graphicRect.SetAsFirstSibling();
            individualDropGraphics.Add(graphic);

            var bubbleGraphic = new GameObject(
                $"LiquidBubbles{i}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(LiquidBubbleGraphic)).GetComponent<LiquidBubbleGraphic>();
            var bubbleRect = bubbleGraphic.rectTransform;
            bubbleRect.SetParent(root, false);
            bubbleRect.anchorMin = new Vector2(0.5f, 0.5f);
            bubbleRect.anchorMax = new Vector2(0.5f, 0.5f);
            bubbleRect.pivot = new Vector2(0.5f, 0.5f);
            bubbleRect.sizeDelta = new Vector2(width, height);
            bubbleRect.anchoredPosition = screenCenter;
            bubbleGraphic.color = Color.white;
            bubbleGraphic.raycastTarget = false;
            bubbleGraphic.enabled = false;
            if (bubbleMaterial)
            {
                bubbleGraphic.SetBubbleMaterial(bubbleMaterial);
                bubbleGraphic.enabled = true;
            }

            bubbleRect.SetAsLastSibling();
            bubbleGraphics.Add(bubbleGraphic);

            var moldGraphic = new GameObject(
                $"MoldDrops{i}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(LiquidBubbleGraphic)).GetComponent<LiquidBubbleGraphic>();
            var moldRect = moldGraphic.rectTransform;
            moldRect.SetParent(root, false);
            moldRect.anchorMin = new Vector2(0.5f, 0.5f);
            moldRect.anchorMax = new Vector2(0.5f, 0.5f);
            moldRect.pivot = new Vector2(0.5f, 0.5f);
            moldRect.sizeDelta = new Vector2(width, height);
            moldRect.anchoredPosition = screenCenter;
            moldGraphic.color = Color.white;
            moldGraphic.raycastTarget = false;
            moldGraphic.enabled = false;
            if (surfaceGraphic.MoldMaterial)
            {
                moldGraphic.SetBubbleMaterial(surfaceGraphic.MoldMaterial);
                moldGraphic.enabled = true;
            }

            moldRect.SetAsLastSibling();
            moldGraphics.Add(moldGraphic);

            cerealBackGraphics.Add(CreateCerealGraphic(
                root,
                width,
                height,
                screenCenter,
                true));
            cerealGraphics.Add(CreateCerealGraphic(
                root,
                width,
                height,
                screenCenter,
                false));
        }

        DebugLog.Write(
            $"Created LovePreview liquid surface ({densityTextureWidth}x{densityTextureHeight}, "
            + $"{liquidTypeCount} liquid types) with material "
            + $"'{(LiquidShaderAssets.SurfaceMaterial ? LiquidShaderAssets.SurfaceMaterial.name : "Unity UI default")}', "
            + $"compute rendering={(useComputeRendering ? "enabled" : "unavailable")}.");
    }

    private LiquidBubbleGraphic CreateCerealGraphic(
        RectTransform parent,
        float width,
        float height,
        Vector2 screenCenter,
        bool behindLiquidSurface)
    {
        var cerealGraphic = new GameObject(
            behindLiquidSurface ? "CerealBackMarks" : "CerealFrontMarks",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(LiquidBubbleGraphic)).GetComponent<LiquidBubbleGraphic>();
        var cerealRect = cerealGraphic.rectTransform;
        cerealRect.SetParent(parent, false);
        cerealRect.anchorMin = new Vector2(0.5f, 0.5f);
        cerealRect.anchorMax = new Vector2(0.5f, 0.5f);
        cerealRect.pivot = new Vector2(0.5f, 0.5f);
        cerealRect.sizeDelta = new Vector2(width, height);
        cerealRect.anchoredPosition = screenCenter;
        cerealGraphic.color = Color.white;
        cerealGraphic.raycastTarget = false;
        cerealGraphic.enabled = false;
        var material = behindLiquidSurface
            ? surfaceGraphic.CerealBackMaterial
            : surfaceGraphic.CerealMaterial;
        if (material)
        {
            cerealGraphic.SetBubbleMaterial(material);
            cerealGraphic.enabled = true;
        }

        if (behindLiquidSurface)
        {
            cerealRect.SetSiblingIndex(surfaceGraphic.rectTransform.GetSiblingIndex());
        }
        else
        {
            cerealRect.SetAsLastSibling();
        }

        return cerealGraphic;
    }

    private static RenderTexture CreateFieldRenderTexture(
        int width,
        int height,
        RenderTextureFormat format,
        string textureName)
    {
        var texture = new RenderTexture(
            width,
            height,
            0,
            format,
            RenderTextureReadWrite.Linear)
        {
            name = textureName,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            enableRandomWrite = true,
            useMipMap = false,
            autoGenerateMips = false
        };
        if (texture.Create())
        {
            return texture;
        }

        UnityEngine.Object.Destroy(texture);
        return null;
    }

    private static void DestroyFieldRenderTexture(ref RenderTexture texture)
    {
        if (!texture)
        {
            return;
        }

        texture.Release();
        UnityEngine.Object.Destroy(texture);
        texture = null;
    }

    private static void ClearSurfaceFlowTexture(RenderTexture texture)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = texture;
        GL.Clear(false, true, Color.clear);
        RenderTexture.active = previous;
    }

    private bool HasConfiguredLiquidSurfaceEffects()
    {
        for (var type = 0; type < liquidTypeCount; type++)
        {
            if (LiquidSurfaceEffectCatalog.TryGetOpacities(
                    liquidIds[type],
                    out _,
                    out _))
            {
                return true;
            }
        }

        return false;
    }

    private void CreateLiquidPaletteTexture()
    {
        var paletteWidth = Mathf.Max(1, liquidTypeCount);
        var palettePixels = new Color[paletteWidth * 3];
        for (var type = 0; type < liquidTypeCount; type++)
        {
            var isCereal = string.Equals(
                    liquidIds[type],
                    "cereal",
                    StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    liquidIds[type],
                    LiquidDensityCatalog.CerealParticleLiquidId,
                    StringComparison.OrdinalIgnoreCase);
            palettePixels[type] = new Color(
                liquidTypeColors[type].x,
                liquidTypeColors[type].y,
                liquidTypeColors[type].z,
                isCereal ? 0f : liquidTypeColors[type].w);
            var hasSurfaceEffects = LiquidSurfaceEffectCatalog.TryGetOpacities(
                liquidIds[type],
                out var particleOpacity,
                out var waveOpacity);
            var isMercury = string.Equals(
                liquidIds[type],
                "mercury",
                StringComparison.OrdinalIgnoreCase);
            var isMold = string.Equals(
                liquidIds[type],
                "mold",
                StringComparison.OrdinalIgnoreCase);
            palettePixels[paletteWidth + type] = new Color(
                isMercury ? 1f : 0f,
                isMold ? 1f : 0f,
                isMercury ? 1f : 0f,
                hasSurfaceEffects ? 1f : 0f);
            palettePixels[paletteWidth * 2 + type] = new Color(
                particleOpacity,
                waveOpacity,
                isCereal ? 1f : 0f,
                0f);
        }

        liquidPaletteTexture = new Texture2D(
            paletteWidth,
            3,
            TextureFormat.RGBA32,
            false,
            true)
        {
            name = "LiquidPalette",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        liquidPaletteTexture.SetPixels(palettePixels);
        liquidPaletteTexture.Apply(false, false);
    }

    private void InitializeComputeRendering()
    {
        clearAccumulationKernel = densityComputeShader.FindKernel("ClearAccumulation");
        rasterizeDropsKernel = densityComputeShader.FindKernel("RasterizeDrops");
        resolveDensityKernel = densityComputeShader.FindKernel("ResolveDensity");
        clearLiquidWeightAccumulationKernel =
            densityComputeShader.FindKernel("ClearLiquidWeightAccumulation");
        rasterizeLiquidWeightsKernel =
            densityComputeShader.FindKernel("RasterizeLiquidWeights");
        resolveLiquidWeightsKernel =
            densityComputeShader.FindKernel("ResolveLiquidWeights");
        clearLiquidWeightsOutputKernel =
            densityComputeShader.FindKernel("ClearLiquidWeightsOutput");
        resolveLiquidTopKernel = densityComputeShader.FindKernel("ResolveLiquidTop");
        var typeBufferLength = Mathf.Max(1, liquidTypeCount);
        densityAccumulationBuffer = new ComputeBuffer(
            densityComputePixelCount,
            sizeof(int) * 4,
            ComputeBufferType.Structured);
        opacityAccumulationBuffer = new ComputeBuffer(
            densityComputePixelCount,
            sizeof(int),
            ComputeBufferType.Structured);
        liquidWeightAccumulationBuffer = new ComputeBuffer(
            densityComputePixelCount,
            sizeof(int) * 4,
            ComputeBufferType.Structured);
        computeDropDataBuffer = new ComputeBuffer(MaximumDrops, sizeof(float) * 4, ComputeBufferType.Structured);
        computeDropFlowVelocityBuffer = new ComputeBuffer(
            MaximumDrops,
            sizeof(float) * 2,
            ComputeBufferType.Structured);
        computeDropRadiusBuffer = new ComputeBuffer(MaximumDrops, sizeof(float), ComputeBufferType.Structured);
        computeDropOpacityBuffer = new ComputeBuffer(MaximumDrops, sizeof(float), ComputeBufferType.Structured);
        computeDropLiquidFractionsBuffer = new ComputeBuffer(
            MaximumDrops * typeBufferLength,
            sizeof(float),
            ComputeBufferType.Structured);
        liquidTypeColorBuffer = new ComputeBuffer(
            typeBufferLength,
            sizeof(float) * 4,
            ComputeBufferType.Structured);
        if (liquidTypeCount > 0)
        {
            liquidTypeColorBuffer.SetData(liquidTypeColors, 0, 0, liquidTypeCount);
        }
        else
        {
            liquidTypeColorBuffer.SetData(new[] { Vector4.zero });
        }

        computeDropData = new Vector4[MaximumDrops];
        computeDropFlowVelocities = new Vector2[MaximumDrops];
        computeDropRadii = new float[MaximumDrops];
        computeDropOpacities = new float[MaximumDrops];
        dropLiquidFractions = new float[MaximumDrops * typeBufferLength];

        densityComputeShader.SetBuffer(clearAccumulationKernel, "_Accumulation", densityAccumulationBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_Accumulation", densityAccumulationBuffer);
        densityComputeShader.SetBuffer(clearAccumulationKernel, "_OpacityAccumulation", opacityAccumulationBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_OpacityAccumulation", opacityAccumulationBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_DropData", computeDropDataBuffer);
        densityComputeShader.SetBuffer(
            rasterizeDropsKernel,
            "_DropFlowVelocities",
            computeDropFlowVelocityBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_DropRadii", computeDropRadiusBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_DropOpacities", computeDropOpacityBuffer);
        densityComputeShader.SetBuffer(resolveDensityKernel, "_Accumulation", densityAccumulationBuffer);
        densityComputeShader.SetBuffer(resolveDensityKernel, "_OpacityAccumulation", opacityAccumulationBuffer);
        densityComputeShader.SetTexture(resolveDensityKernel, "_DensityOutput", densityRenderTexture);
        densityComputeShader.SetTexture(resolveDensityKernel, "_OpacityOutput", opacityRenderTexture);

        densityComputeShader.SetBuffer(
            clearLiquidWeightAccumulationKernel,
            "_LiquidWeightAccumulation",
            liquidWeightAccumulationBuffer);
        densityComputeShader.SetBuffer(
            rasterizeLiquidWeightsKernel,
            "_LiquidWeightAccumulation",
            liquidWeightAccumulationBuffer);
        densityComputeShader.SetBuffer(rasterizeLiquidWeightsKernel, "_DropData", computeDropDataBuffer);
        densityComputeShader.SetBuffer(rasterizeLiquidWeightsKernel, "_DropRadii", computeDropRadiusBuffer);
        densityComputeShader.SetBuffer(
            rasterizeLiquidWeightsKernel,
            "_DropLiquidFractions",
            computeDropLiquidFractionsBuffer);
        densityComputeShader.SetBuffer(
            rasterizeLiquidWeightsKernel,
            "_LiquidTypeColors",
            liquidTypeColorBuffer);
        densityComputeShader.SetTexture(
            clearLiquidWeightsOutputKernel,
            "_LiquidWeightsOutput",
            liquidWeightsRenderTexture);
        densityComputeShader.SetTexture(
            resolveLiquidWeightsKernel,
            "_LiquidWeightsOutput",
            liquidWeightsRenderTexture);
        densityComputeShader.SetBuffer(
            resolveLiquidWeightsKernel,
            "_LiquidWeightAccumulation",
            liquidWeightAccumulationBuffer);
        densityComputeShader.SetTexture(
            resolveLiquidTopKernel,
            "_LiquidWeightsInput",
            liquidWeightsRenderTexture);
        densityComputeShader.SetTexture(
            resolveLiquidTopKernel,
            "_LiquidTopOutput",
            liquidTopRenderTexture);
        densityComputeShader.SetTexture(
            resolveDensityKernel,
            "_WaterFlowInput",
            surfaceFlowCoordinateTextures[0]
                ? surfaceFlowCoordinateTextures[0]
                : liquidTopRenderTexture);
        densityComputeShader.SetTexture(
            resolveDensityKernel,
            "_WaterFlowOutput",
            surfaceFlowCoordinateTextures[1]
                ? surfaceFlowCoordinateTextures[1]
                : liquidWeightsRenderTexture);
        densityComputeShader.SetInt("_AtlasColumns", liquidAtlasColumns);
        densityComputeShader.SetInt("_AtlasWidth", liquidAtlasWidth);
        densityComputeShader.SetInt("_AtlasHeight", liquidAtlasHeight);
        densityComputeShader.SetInt("_LiquidTypeCount", liquidTypeCount);
        densityComputeShader.SetInt("_TextureWidth", densityTextureWidth);
        densityComputeShader.SetInt("_TextureHeight", densityTextureHeight);
        densityComputeShader.SetInt("_PixelCount", densityComputePixelCount);
        densityComputeShader.SetVector(
            "_ScreenBounds",
            new Vector4(
                minimumScreenX,
                minimumScreenY,
                maximumScreenX - minimumScreenX,
                maximumScreenY - minimumScreenY));
        densityComputeShader.SetFloat(
            "_XScale",
            (densityTextureWidth - 1) / (maximumScreenX - minimumScreenX));
        densityComputeShader.SetFloat(
            "_YScale",
            (densityTextureHeight - 1) / (maximumScreenY - minimumScreenY));
        densityComputeShader.SetFloat("_DensityContribution", DensityContribution);
        densityComputeShader.SetFloat("_TailSpeedForMaximumLength", TailSpeedForMaximumLength);
    }

    private void UpdateGraphics()
    {
        UpdateDensitySwapVisualPositions();
        UpdateMoldGraphics();
        UpdateCerealGraphics();
        if (!surfaceShaderEnabled || !useComputeRendering)
        {
            UpdateIndividualDropGraphics();
            return;
        }

        UpdateComputeGraphics();
    }

    private void UpdateMoldGraphics()
    {
        if (moldGraphics.Count == 0)
        {
            return;
        }

        var typeIndex = GetMoldTypeIndex();
        if (typeIndex < 0)
        {
            return;
        }

        for (var drop = 0; drop < count; drop++)
        {
            if (!DropContainsLiquidType(drop, typeIndex))
            {
                moldAlphas[drop] = 0f;
                continue;
            }

            moldPositions[drop] = GetDensitySwapVisualPosition(drop);
            var sizeVariation = Mathf.Lerp(
                0.75f,
                1.25f,
                HashToUnit(unchecked((uint)dropIds[drop]) ^ 0xA511E9B3u));
            moldRadii[drop] = dropRadii[drop] * sizeVariation;
            var dropId = unchecked((uint)dropIds[drop]);
            moldRingVariations[drop] = HashToUnit(dropId ^ 0x63D83595u);
            moldAlphas[drop] = HashToUnit(dropId ^ 0xB5297A4Du)
                < moldCircleCoverage
                ? 1f
                : 0f;
        }

        var screenCenter = new Vector2(
            (minimumScreenX + maximumScreenX) * 0.5f,
            (minimumScreenY + maximumScreenY) * 0.5f);
        for (var i = 0; i < moldGraphics.Count; i++)
        {
            var start = i * DropsPerGraphic;
            var length = Mathf.Clamp(count - start, 0, DropsPerGraphic);
            moldGraphics[i].SetBubbles(
                moldPositions,
                moldRadii,
                moldAlphas,
                start,
                length,
                screenCenter,
                moldRingVariations);
        }
    }

    private void UpdateCerealGraphics()
    {
        if (cerealBackGraphics.Count == 0 || cerealGraphics.Count == 0)
        {
            return;
        }

        var typeIndex = GetCerealTypeIndex();
        for (var drop = 0; drop < count; drop++)
        {
            if (typeIndex < 0 || !DropContainsLiquidType(drop, typeIndex))
            {
                cerealAlphas[drop] = 0f;
                cerealFrontAlphas[drop] = 0f;
                continue;
            }

            var dropRadius = dropRadii[drop];
            cerealPositions[drop] = GetDensitySwapVisualPosition(drop);
            cerealRadii[drop] = dropRadius;
            cerealAlphas[drop] = 1f;
            cerealFrontAlphas[drop] = CerealFrontOpacity;
            cerealVariations[drop] = HashToUnit(
                unchecked((uint)dropIds[drop]) ^ 0x68BC21EBu);
        }

        var screenCenter = new Vector2(
            (minimumScreenX + maximumScreenX) * 0.5f,
            (minimumScreenY + maximumScreenY) * 0.5f);
        for (var i = 0; i < cerealGraphics.Count; i++)
        {
            var start = i * DropsPerGraphic;
            var length = Mathf.Clamp(count - start, 0, DropsPerGraphic);
            cerealBackGraphics[i].SetBubbles(
                cerealPositions,
                cerealRadii,
                cerealAlphas,
                start,
                length,
                screenCenter,
                cerealVariations);
            cerealGraphics[i].SetBubbles(
                cerealPositions,
                cerealRadii,
                cerealFrontAlphas,
                start,
                length,
                screenCenter,
                cerealVariations);
        }
    }

    internal void ApplyMoldVisualSettings(
        float ringWidthVariation,
        float circleCoverage)
    {
        moldRingWidthVariation = Mathf.Clamp(
            ringWidthVariation,
            0f,
            3f);
        moldCircleCoverage = Mathf.Clamp01(circleCoverage);
        surfaceGraphic?.SetMoldRingWidthVariation(moldRingWidthVariation);
    }

    private void UpdateComputeGraphics()
    {
        BuildDropLiquidFractions();
        var cerealParticleIndex = GetCerealParticleTypeIndex();
        var surfaceDropCount = 0;
        var typeStride = Mathf.Max(1, liquidTypeCount);
        for (var i = 0; i < count; i++)
        {
            if (cerealParticleIndex >= 0 && DropContainsLiquidType(i, cerealParticleIndex))
            {
                continue;
            }

            var renderIndex = surfaceDropCount++;
            var position = densitySwapVisualPositions[i];
            var velocity = IsDensitySwapActive(i) ? Vector2.zero : velocities[i];
            var flowVelocity = velocity;
            if (containerMovementAssignments[i] != 0)
            {
                flowVelocity += (frameStartPositions[i] - containerMovementStartPositions[i])
                    * (DirtyWaterContainerMotionScale / FixedStep);
            }

            computeDropData[renderIndex] = new Vector4(position.x, position.y, velocity.x, velocity.y);
            computeDropFlowVelocities[renderIndex] = flowVelocity;
            computeDropRadii[renderIndex] = dropRadii[i];
            computeDropOpacities[renderIndex] = dropColors[i].w;

            var sourceOffset = i * typeStride;
            var renderOffset = renderIndex * typeStride;
            if (sourceOffset != renderOffset)
            {
                Array.Copy(
                    dropLiquidFractions,
                    sourceOffset,
                    dropLiquidFractions,
                    renderOffset,
                    typeStride);
            }
        }

        if (surfaceDropCount > 0)
        {
            computeDropDataBuffer.SetData(computeDropData, 0, 0, surfaceDropCount);
            computeDropFlowVelocityBuffer.SetData(computeDropFlowVelocities, 0, 0, surfaceDropCount);
            computeDropRadiusBuffer.SetData(computeDropRadii, 0, 0, surfaceDropCount);
            computeDropOpacityBuffer.SetData(computeDropOpacities, 0, 0, surfaceDropCount);
            computeDropLiquidFractionsBuffer.SetData(
                dropLiquidFractions,
                0,
                0,
                surfaceDropCount * typeStride);
        }

        densityComputeShader.SetInt("_DropCount", surfaceDropCount);
        densityComputeShader.Dispatch(clearAccumulationKernel, (densityComputePixelCount + 255) / 256, 1, 1);
        if (surfaceDropCount > 0)
        {
            densityComputeShader.Dispatch(rasterizeDropsKernel, surfaceDropCount, 1, 1);
        }

        var flowOutputIndex = -1;
        if (surfaceFlowCoordinateTextures[0])
        {
            var inputIndex = surfaceFlowCoordinateTextureIndex;
            flowOutputIndex = 1 - inputIndex;
            densityComputeShader.SetTexture(
                resolveDensityKernel,
                "_WaterFlowInput",
                surfaceFlowCoordinateTextures[inputIndex]);
            densityComputeShader.SetTexture(
                resolveDensityKernel,
                "_WaterFlowOutput",
                surfaceFlowCoordinateTextures[flowOutputIndex]);
            densityComputeShader.SetFloat(
                "_DeltaTime",
                FixedStep);
        }
        densityComputeShader.SetInt("_WaterFlowEnabled", flowOutputIndex < 0 ? 0 : 1);
        densityComputeShader.Dispatch(
            resolveDensityKernel,
            (densityTextureWidth + 7) / 8,
            (densityTextureHeight + 7) / 8,
            1);
        if (flowOutputIndex >= 0)
        {
            surfaceFlowCoordinateTextureIndex = flowOutputIndex;
            surfaceGraphic.SetWaterFlowTexture(surfaceFlowCoordinateTextures[flowOutputIndex]);
        }

        densityComputeShader.Dispatch(
            clearLiquidWeightsOutputKernel,
            (liquidAtlasWidth + 7) / 8,
            (liquidAtlasHeight + 7) / 8,
            1);
        var liquidTileCount = Mathf.CeilToInt(liquidTypeCount / 3f);
        for (var tile = 0; tile < liquidTileCount; tile++)
        {
            densityComputeShader.SetInt("_LiquidTileIndex", tile);
            densityComputeShader.SetInt("_LiquidTileX", tile % liquidAtlasColumns);
            densityComputeShader.SetInt("_LiquidTileY", tile / liquidAtlasColumns);
            densityComputeShader.Dispatch(
                clearLiquidWeightAccumulationKernel,
                (densityComputePixelCount + 255) / 256,
                1,
                1);
            if (surfaceDropCount > 0)
            {
                densityComputeShader.Dispatch(rasterizeLiquidWeightsKernel, surfaceDropCount, 1, 1);
            }

            densityComputeShader.Dispatch(
                resolveLiquidWeightsKernel,
                (densityTextureWidth + 7) / 8,
                (densityTextureHeight + 7) / 8,
                1);
        }

        densityComputeShader.Dispatch(
            resolveLiquidTopKernel,
            (densityTextureWidth + 7) / 8,
            (densityTextureHeight + 7) / 8,
            1);
    }
    private void BuildDropLiquidFractions()
    {
        var typeStride = Mathf.Max(1, liquidTypeCount);
        Array.Clear(dropLiquidFractions, 0, count * typeStride);
        for (var drop = 0; drop < count; drop++)
        {
            var offset = drop * typeStride;
            var totalAmount = 0f;
            for (var unit = dropUnitHeads[drop]; unit >= 0; unit = unitNext[unit])
            {
                for (var component = unitComponentHeads[unit];
                    component >= 0;
                    component = componentNext[component])
                {
                    var amount = componentAmounts[component];
                    dropLiquidFractions[offset + componentTypeIndices[component]] += amount;
                    totalAmount += amount;
                }
            }

            if (totalAmount <= 0f)
            {
                continue;
            }

            for (var type = 0; type < liquidTypeCount; type++)
            {
                dropLiquidFractions[offset + type] /= totalAmount;
            }
        }
    }

    private void UpdateIndividualDropGraphics()
    {
        var cerealParticleIndex = GetCerealParticleTypeIndex();
        var surfaceDropCount = 0;
        for (var drop = 0; drop < count; drop++)
        {
            if (cerealParticleIndex >= 0 && DropContainsLiquidType(drop, cerealParticleIndex))
            {
                continue;
            }

            surfaceDropPositions[surfaceDropCount] = densitySwapVisualPositions[drop];
            surfaceDropVolumes[surfaceDropCount] = dropVolumes[drop];
            surfaceDropColors[surfaceDropCount] = dropColors[drop];
            surfaceDropCount++;
        }

        var screenCenter = new Vector2(
            (minimumScreenX + maximumScreenX) * 0.5f,
            (minimumScreenY + maximumScreenY) * 0.5f);
        for (var i = 0; i < individualDropGraphics.Count; i++)
        {
            var start = i * DropsPerGraphic;
            var length = Mathf.Clamp(surfaceDropCount - start, 0, DropsPerGraphic);
            individualDropGraphics[i].SetDrops(
                surfaceDropPositions,
                surfaceDropVolumes,
                surfaceDropColors,
                start,
                length,
                dropRadius * 0.88f,
                screenCenter);
        }
    }

    private void UpdateBubbleGraphics()
    {
        if (!bubbleMaterial)
        {
            return;
        }

        bubbleUpdateFrame++;
        var pruneStaleStates = bubbleUpdateFrame % 60 == 0;
        if (pruneStaleStates)
        {
            activeBubbleDropIds.Clear();
        }

        var time = Time.unscaledTime;
        var specialTypeIndex = GetSpecialBubbleTypeIndex();
        for (var drop = 0; drop < count; drop++)
        {
            if (specialTypeIndex < 0 || !DropContainsLiquidType(drop, specialTypeIndex))
            {
                bubbleAlphas[drop] = 0f;
                continue;
            }

            var dropId = dropIds[drop];
            if (!bubbleMotionStates.TryGetValue(dropId, out var state))
            {
                state = CreateBubbleMotionState(dropId);
                bubbleMotionStates.Add(dropId, state);
            }

            if (pruneStaleStates)
            {
                activeBubbleDropIds.Add(dropId);
            }

            var dropRadius = dropRadii[drop];
            var scatterRadius = Mathf.Min(LumalgaeScatterRadius, dropRadius);
            var oscillationRange = Mathf.Sin(
                time * lumalgaeOscillationSpeed * (Mathf.PI * 2f) + state.OscillationPhase);
            var oscillation = Mathf.Lerp(
                Mathf.Min(lumalgaeOscillationFrom, lumalgaeOscillationTo),
                Mathf.Max(lumalgaeOscillationFrom, lumalgaeOscillationTo),
                (oscillationRange + 1f) * 0.5f);
            bubblePositions[drop] = GetDensitySwapVisualPosition(drop)
                + state.ScatterDirection * scatterRadius;
            bubbleRadii[drop] = lumalgaeShineRadius;
            var visible = state.VisibilityRoll >= lumalgaeDisabledPercent * 0.01f;
            bubbleAlphas[drop] = visible ? lumalgaeBubbleOpacity * oscillation : 0f;
        }

        var screenCenter = new Vector2(
            (minimumScreenX + maximumScreenX) * 0.5f,
            (minimumScreenY + maximumScreenY) * 0.5f);
        for (var i = 0; i < bubbleGraphics.Count; i++)
        {
            var start = i * DropsPerGraphic;
            var length = Mathf.Clamp(count - start, 0, DropsPerGraphic);
            bubbleGraphics[i].SetBubbles(
                bubblePositions,
                bubbleRadii,
                bubbleAlphas,
                start,
                length,
                screenCenter);
        }

        if (!pruneStaleStates)
        {
            return;
        }

        staleBubbleDropIds.Clear();
        foreach (var pair in bubbleMotionStates)
        {
            if (!activeBubbleDropIds.Contains(pair.Key))
            {
                staleBubbleDropIds.Add(pair.Key);
            }
        }

        foreach (var dropId in staleBubbleDropIds)
        {
            bubbleMotionStates.Remove(dropId);
        }
    }

    private int GetSpecialBubbleTypeIndex()
    {
        if (specialBubbleTypeIndex != int.MinValue)
        {
            return specialBubbleTypeIndex;
        }

        specialBubbleTypeIndex = -1;
        for (var type = 0; type < liquidTypeCount; type++)
        {
            if (string.Equals(
                liquidIds[type],
                SpecialBubbleLiquidId,
                StringComparison.OrdinalIgnoreCase))
            {
                specialBubbleTypeIndex = type;
                break;
            }
        }

        return specialBubbleTypeIndex;
    }

    private int GetMoldTypeIndex()
    {
        if (moldTypeIndex != int.MinValue)
        {
            return moldTypeIndex;
        }

        moldTypeIndex = -1;
        for (var type = 0; type < liquidTypeCount; type++)
        {
            if (string.Equals(
                liquidIds[type],
                "mold",
                StringComparison.OrdinalIgnoreCase))
            {
                moldTypeIndex = type;
                break;
            }
        }

        return moldTypeIndex;
    }

    private int GetCerealTypeIndex()
    {
        if (cerealTypeIndex != int.MinValue)
        {
            return cerealTypeIndex;
        }

        cerealTypeIndex = -1;
        for (var type = 0; type < liquidTypeCount; type++)
        {
            if (string.Equals(
                    liquidIds[type],
                    "cereal",
                    StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    liquidIds[type],
                    LiquidDensityCatalog.CerealParticleLiquidId,
                    StringComparison.OrdinalIgnoreCase))
            {
                cerealTypeIndex = type;
                break;
            }
        }

        return cerealTypeIndex;
    }

    private int GetCerealParticleTypeIndex()
    {
        if (cerealParticleTypeIndex == int.MinValue)
        {
            cerealParticleTypeIndex = FindLiquidType(
                LiquidDensityCatalog.CerealParticleLiquidId);
        }

        return cerealParticleTypeIndex;
    }

    private bool DropContainsLiquidType(int drop, int typeIndex)
    {
        for (var unit = dropUnitHeads[drop]; unit >= 0; unit = unitNext[unit])
        {
            for (var component = unitComponentHeads[unit];
                component >= 0;
                component = componentNext[component])
            {
                if (componentTypeIndices[component] == typeIndex
                    && componentAmounts[component] > 0.001f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private BubbleMotionState CreateBubbleMotionState(int dropId)
    {
        var seed = unchecked((uint)dropId);
        var angle = HashToUnit(seed ^ 0x9E3779B9u) * (Mathf.PI * 2f);
        var distance = Mathf.Sqrt(HashToUnit(seed ^ 0x85EBCA6Bu));
        var visibilityRoll = HashToUnit(seed ^ 0xC2B2AE35u);
        var oscillationPhase = HashToUnit(seed ^ 0x27D4EB2Fu) * (Mathf.PI * 2f);
        return new BubbleMotionState(
            new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance,
            visibilityRoll,
            oscillationPhase);
    }

    private static float HashToUnit(uint value)
    {
        unchecked
        {
            value ^= value >> 16;
            value *= 0x7FEB352Du;
            value ^= value >> 15;
            value *= 0x846CA68Bu;
            value ^= value >> 16;
            return (value >> 8) * (1f / 16777216f);
        }
    }

    private readonly struct BubbleMotionState
    {
        internal BubbleMotionState(
            Vector2 scatterDirection,
            float visibilityRoll,
            float oscillationPhase)
        {
            ScatterDirection = scatterDirection;
            VisibilityRoll = visibilityRoll;
            OscillationPhase = oscillationPhase;
        }

        internal Vector2 ScatterDirection { get; }
        internal float VisibilityRoll { get; }
        internal float OscillationPhase { get; }
    }
}

internal sealed class LiquidSurfaceGraphic : MaskableGraphic
{
    private Texture densityTexture;
    private Texture opacityTexture;
    private Texture liquidTopTexture;
    private Texture liquidWeightsTexture;
    private Texture2D liquidPaletteTexture;
    private RenderTexture waterFlowTexture;
    private RenderTexture firstWaterFlowTexture;
    private RenderTexture secondWaterFlowTexture;
    private RenderTexture densityRenderTexture;
    private RenderTexture opacityRenderTexture;
    private RenderTexture liquidTopRenderTexture;
    private RenderTexture liquidWeightsRenderTexture;
    private ComputeBuffer densityAccumulationBuffer;
    private ComputeBuffer opacityAccumulationBuffer;
    private ComputeBuffer liquidWeightAccumulationBuffer;
    private ComputeBuffer computeDropDataBuffer;
    private ComputeBuffer computeDropFlowVelocityBuffer;
    private ComputeBuffer computeDropRadiusBuffer;
    private ComputeBuffer computeDropOpacityBuffer;
    private ComputeBuffer computeDropLiquidFractionsBuffer;
    private ComputeBuffer liquidTypeColorBuffer;
    private Material surfaceMaterial;
    private Material bubbleMaterial;
    private Material moldMaterial;
    private Material cerealBackMaterial;
    private Material cerealMaterial;
    private Vector2 tankSize;
    private Vector2 fieldTexelSize;
    private Vector2 atlasGrid;
    private int liquidCount;

    public override Texture mainTexture => densityTexture ? densityTexture : s_WhiteTexture;

    internal void SetDensityTexture(Texture texture)
    {
        densityTexture = texture;
        densityRenderTexture = texture as RenderTexture;
        if (surfaceMaterial)
        {
            surfaceMaterial.SetTexture("_MainTex", texture);
        }

        SetVerticesDirty();
    }

    internal void SetWaterFlowTextures(RenderTexture first, RenderTexture second)
    {
        firstWaterFlowTexture = first;
        secondWaterFlowTexture = second;
        SetWaterFlowTexture(first);
    }

    internal void SetWaterFlowTexture(RenderTexture texture)
    {
        waterFlowTexture = texture;
        if (surfaceMaterial)
        {
            surfaceMaterial.SetTexture("_WaterFlowField", texture);
        }
    }

    internal void SetSurfaceTextures(
        Texture opacityField,
        Texture liquidTopField,
        Texture liquidWeights,
        Texture2D liquidPalette,
        Vector2 surfaceSize,
        Vector2 texelSize,
        Vector2 weightAtlasGrid,
        int typeCount)
    {
        opacityTexture = opacityField;
        opacityRenderTexture = opacityField as RenderTexture;
        liquidTopTexture = liquidTopField;
        liquidTopRenderTexture = liquidTopField as RenderTexture;
        liquidWeightsTexture = liquidWeights;
        liquidWeightsRenderTexture = liquidWeights as RenderTexture;
        liquidPaletteTexture = liquidPalette;
        tankSize = surfaceSize;
        fieldTexelSize = texelSize;
        atlasGrid = weightAtlasGrid;
        liquidCount = typeCount;
        ApplySurfaceTextures();
    }

    internal void SetSurfaceMaterial(Material material)
    {
        surfaceMaterial = material;
        surfaceMaterial.SetFloat(
            "_GammaSpaceAlphaBlend",
            QualitySettings.activeColorSpace == ColorSpace.Linear ? 1f : 0f);
        this.material = material;
        ApplySurfaceTextures();
    }

    internal void SetBubbleMaterial(Material material)
    {
        bubbleMaterial = material;
    }

    internal void SetMoldMaterial(Material material)
    {
        moldMaterial = material;
    }

    internal void SetCerealMaterial(Material material)
    {
        cerealMaterial = material;
    }

    internal void SetCerealBackMaterial(Material material)
    {
        cerealBackMaterial = material;
    }

    internal void SetMoldRingWidthVariation(float variation)
    {
        if (moldMaterial)
        {
            moldMaterial.SetFloat("_MoldRingWidthVariation", variation);
            SetMaterialDirty();
        }
    }

    internal Material MoldMaterial => moldMaterial;
    internal Material CerealBackMaterial => cerealBackMaterial;
    internal Material CerealMaterial => cerealMaterial;

    private void ApplySurfaceTextures()
    {
        if (!surfaceMaterial)
        {
            return;
        }

        surfaceMaterial.SetTexture("_MainTex", densityTexture);
        surfaceMaterial.SetTexture("_OpacityField", opacityTexture);
        surfaceMaterial.SetTexture("_LiquidTopField", liquidTopTexture);
        surfaceMaterial.SetTexture("_LiquidWeights", liquidWeightsTexture);
        surfaceMaterial.SetTexture("_LiquidPalette", liquidPaletteTexture);
        surfaceMaterial.SetTexture("_WaterFlowField", waterFlowTexture);
        surfaceMaterial.SetVector("_TankSize", new Vector4(tankSize.x, tankSize.y, 0f, 0f));
        surfaceMaterial.SetVector(
            "_FieldTexelSize",
            new Vector4(fieldTexelSize.x, fieldTexelSize.y, 0f, 0f));
        surfaceMaterial.SetVector("_AtlasGrid", new Vector4(atlasGrid.x, atlasGrid.y, 0f, 0f));
        surfaceMaterial.SetFloat("_LiquidCount", liquidCount);
        surfaceMaterial.SetFloat(
            "_OpacityTransitionWidth",
            LiquidSimulation.OpacityTransitionWidth);
        SetLiquidSurfaceEffectSettings(
            LiquidSimulation.SludgeParticleSize,
            LiquidSimulation.SludgeParticleOpacity,
            LiquidSimulation.SludgeWaveOpacity);
        SetMaterialDirty();
    }

    internal void SetOpacityTransitionWidth(float width)
    {
        if (!surfaceMaterial)
        {
            return;
        }

        surfaceMaterial.SetFloat("_OpacityTransitionWidth", width);
        SetMaterialDirty();
    }

    internal void SetLiquidSurfaceEffectSettings(
        float particleSize,
        float particleOpacity,
        float waveOpacity)
    {
        if (!surfaceMaterial)
        {
            return;
        }

        surfaceMaterial.SetFloat("_SludgeParticleSize", particleSize);
        surfaceMaterial.SetFloat("_SludgeParticleOpacity", particleOpacity);
        surfaceMaterial.SetFloat("_SludgeWaveOpacity", waveOpacity);
        SetMaterialDirty();
    }

    internal void SetComputeBuffers(
        ComputeBuffer densityAccumulation,
        ComputeBuffer opacityAccumulation,
        ComputeBuffer liquidWeightAccumulation,
        ComputeBuffer dropData,
        ComputeBuffer dropFlowVelocities,
        ComputeBuffer dropRadii,
        ComputeBuffer dropOpacities,
        ComputeBuffer dropLiquidFractions,
        ComputeBuffer liquidTypeColors)
    {
        densityAccumulationBuffer = densityAccumulation;
        opacityAccumulationBuffer = opacityAccumulation;
        liquidWeightAccumulationBuffer = liquidWeightAccumulation;
        computeDropDataBuffer = dropData;
        computeDropFlowVelocityBuffer = dropFlowVelocities;
        computeDropRadiusBuffer = dropRadii;
        computeDropOpacityBuffer = dropOpacities;
        computeDropLiquidFractionsBuffer = dropLiquidFractions;
        liquidTypeColorBuffer = liquidTypeColors;
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        var rect = rectTransform.rect;
        var vertices = new UIVertex[4];
        vertices[0] = CreateVertex(new Vector2(rect.xMin, rect.yMin), new Vector2(0f, 0f));
        vertices[1] = CreateVertex(new Vector2(rect.xMin, rect.yMax), new Vector2(0f, 1f));
        vertices[2] = CreateVertex(new Vector2(rect.xMax, rect.yMax), new Vector2(1f, 1f));
        vertices[3] = CreateVertex(new Vector2(rect.xMax, rect.yMin), new Vector2(1f, 0f));
        vertexHelper.AddUIVertexQuad(vertices);
    }

    private UIVertex CreateVertex(Vector2 position, Vector2 uv)
    {
        var vertex = UIVertex.simpleVert;
        vertex.color = color;
        vertex.position = position;
        vertex.uv0 = uv;
        return vertex;
    }

    protected override void OnDestroy()
    {
        DestroyOwnedTexture(densityTexture, densityRenderTexture);
        DestroyOwnedTexture(opacityTexture, opacityRenderTexture);
        DestroyOwnedTexture(liquidTopTexture, liquidTopRenderTexture);
        DestroyOwnedTexture(liquidWeightsTexture, liquidWeightsRenderTexture);
        DestroyOwnedTexture(firstWaterFlowTexture, firstWaterFlowTexture);
        DestroyOwnedTexture(secondWaterFlowTexture, secondWaterFlowTexture);
        if (liquidPaletteTexture)
        {
            Destroy(liquidPaletteTexture);
            liquidPaletteTexture = null;
        }

        densityTexture = null;
        opacityTexture = null;
        liquidTopTexture = null;
        liquidWeightsTexture = null;
        waterFlowTexture = null;
        firstWaterFlowTexture = null;
        secondWaterFlowTexture = null;
        densityRenderTexture = null;
        opacityRenderTexture = null;
        liquidTopRenderTexture = null;
        liquidWeightsRenderTexture = null;

        densityAccumulationBuffer?.Release();
        densityAccumulationBuffer = null;
        opacityAccumulationBuffer?.Release();
        opacityAccumulationBuffer = null;
        liquidWeightAccumulationBuffer?.Release();
        liquidWeightAccumulationBuffer = null;
        computeDropDataBuffer?.Release();
        computeDropDataBuffer = null;
        computeDropFlowVelocityBuffer?.Release();
        computeDropFlowVelocityBuffer = null;
        computeDropRadiusBuffer?.Release();
        computeDropRadiusBuffer = null;
        computeDropOpacityBuffer?.Release();
        computeDropOpacityBuffer = null;
        computeDropLiquidFractionsBuffer?.Release();
        computeDropLiquidFractionsBuffer = null;
        liquidTypeColorBuffer?.Release();
        liquidTypeColorBuffer = null;
        if (surfaceMaterial)
        {
            Destroy(surfaceMaterial);
            surfaceMaterial = null;
        }

        if (bubbleMaterial)
        {
            Destroy(bubbleMaterial);
            bubbleMaterial = null;
        }

        if (moldMaterial)
        {
            Destroy(moldMaterial);
            moldMaterial = null;
        }

        if (cerealMaterial)
        {
            Destroy(cerealMaterial);
            cerealMaterial = null;
        }

        if (cerealBackMaterial)
        {
            Destroy(cerealBackMaterial);
            cerealBackMaterial = null;
        }

        base.OnDestroy();
    }

    private static void DestroyOwnedTexture(Texture texture, RenderTexture renderTexture)
    {
        if (renderTexture)
        {
            renderTexture.Release();
            UnityEngine.Object.Destroy(renderTexture);
        }
        else if (texture)
        {
            UnityEngine.Object.Destroy(texture);
        }
    }
}

internal sealed class LiquidDropGraphic : MaskableGraphic
{
    private const int CircleSegmentCount = 12;
    private static readonly Vector2[] UnitCircle = CreateUnitCircle();
    private Vector2[] positions;
    private Vector2 localOffset;
    private int start;
    private int count;
    private float radius;
    private byte[] volumes;
    private Vector4[] colors;

    internal void SetDrops(
        Vector2[] dropPositions,
        byte[] dropVolumes,
        Vector4[] dropColors,
        int first,
        int length,
        float dropRadius,
        Vector2 offset)
    {
        positions = dropPositions;
        volumes = dropVolumes;
        colors = dropColors;
        start = first;
        count = length;
        radius = dropRadius;
        localOffset = offset;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (positions == null || count <= 0)
        {
            return;
        }

        for (var drop = 0; drop < count; drop++)
        {
            var dropIndex = start + drop;
            var center = positions[dropIndex] - localOffset;
            var dropRadius = radius * Mathf.Sqrt(Mathf.Max(1, volumes[start + drop]));
            var dropColor = colors[start + drop];
            AddDropCircle(vertexHelper, center, dropRadius, dropColor);
        }
    }

    private void AddDropCircle(
        VertexHelper vertexHelper,
        Vector2 center,
        float dropRadius,
        Vector4 dropColor)
    {
        var centerIndex = vertexHelper.currentVertCount;
        AddVertex(vertexHelper, center, dropColor);
        for (var segment = 0; segment < UnitCircle.Length; segment++)
        {
            AddVertex(vertexHelper, center + UnitCircle[segment] * dropRadius, dropColor);
        }

        for (var segment = 0; segment < UnitCircle.Length; segment++)
        {
            var next = (segment + 1) % UnitCircle.Length;
            vertexHelper.AddTriangle(centerIndex, centerIndex + 1 + segment, centerIndex + 1 + next);
        }
    }

    private void AddVertex(VertexHelper vertexHelper, Vector2 position, Vector4 dropColor)
    {
        var vertex = UIVertex.simpleVert;
        vertex.color = new Color(dropColor.x, dropColor.y, dropColor.z, dropColor.w) * color;
        vertex.position = position;
        vertex.uv0 = new Vector2(0.5f, 0.5f);
        vertexHelper.AddVert(vertex);
    }

    private static Vector2[] CreateUnitCircle()
    {
        var points = new Vector2[CircleSegmentCount];
        for (var i = 0; i < points.Length; i++)
        {
            var angle = i * Mathf.PI * 2f / points.Length;
            points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        return points;
    }
}

internal sealed class LiquidBubbleGraphic : MaskableGraphic
{
    private readonly UIVertex[] quadVertices = new UIVertex[4];
    private Vector2[] positions;
    private float[] radii;
    private float[] alphas;
    private float[] variations;
    private Vector2 localOffset;
    private int start;
    private int count;

    internal void SetBubbleMaterial(Material material)
    {
        this.material = material;
        SetMaterialDirty();
    }

    internal void SetBubbles(
        Vector2[] bubblePositions,
        float[] bubbleRadii,
        float[] bubbleAlphas,
        int first,
        int length,
        Vector2 offset,
        float[] bubbleVariations = null)
    {
        positions = bubblePositions;
        radii = bubbleRadii;
        alphas = bubbleAlphas;
        variations = bubbleVariations;
        start = first;
        count = length;
        localOffset = offset;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (positions == null || radii == null || alphas == null)
        {
            return;
        }

        for (var bubble = 0; bubble < count; bubble++)
        {
            var index = start + bubble;
            var radius = radii[index];
            var alpha = alphas[index];
            if (radius <= 0f || alpha <= 0f)
            {
                continue;
            }

            var center = positions[index] - localOffset;
            var tint = new Color(
                variations != null ? variations[index] : 1f,
                1f,
                1f,
                alpha) * color;
            quadVertices[0] = CreateVertex(
                center + new Vector2(-radius, -radius),
                new Vector2(0f, 0f),
                tint);
            quadVertices[1] = CreateVertex(
                center + new Vector2(-radius, radius),
                new Vector2(0f, 1f),
                tint);
            quadVertices[2] = CreateVertex(
                center + new Vector2(radius, radius),
                new Vector2(1f, 1f),
                tint);
            quadVertices[3] = CreateVertex(
                center + new Vector2(radius, -radius),
                new Vector2(1f, 0f),
                tint);
            vertexHelper.AddUIVertexQuad(quadVertices);
        }
    }

    private static UIVertex CreateVertex(Vector2 position, Vector2 uv, Color tint)
    {
        var vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = tint;
        vertex.uv0 = uv;
        return vertex;
    }
}
