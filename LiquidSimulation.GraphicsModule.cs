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
    private const float SpecialBubbleRiseSpeed = 0.2f;
    private const float SpecialBubbleRadius = 3f;
    private const float SpecialBubbleDisappearChance = 0.2f;
    private float bubbleOpacity = 0.35f;
    private float bubbleRimWidth = 2.5f;
    private float bubbleMinimumDiameter = 3f;
    private float bubbleMaximumDiameter = 10f;
    private float bubbleRiseSpeed = 0.2f;
    private float bubbleSizeFalloff = 2f;
    private float bubbleOpacityFalloff = 2f;
    private float bubbleDisappearChance = 0.2f;
    private float bubbleCoverageSoftness = 0.28f;
    private float bubbleLightAngle = -124.7f;
    private float bubbleLightElevation = 45.4f;
    private float bubbleAmbientLight = 0.3f;
    private float bubbleDiffuseLight = 0.7f;
    private float bubbleRimOuter = 0.94f;
    private float bubbleRimInner = 0.2f;
    private float bubbleRimEdge = 0.96f;
    private float bubbleRimDarkening = 0.55f;

    internal enum BubbleDebugParameter
    {
        Opacity,
        RimWidth,
        MinimumDiameter,
        MaximumDiameter,
        RiseSpeed,
        SizeFalloff,
        OpacityFalloff,
        DisappearChance,
        CoverageSoftness,
        LightAngle,
        LightElevation,
        AmbientLight,
        DiffuseLight,
        RimOuter,
        RimInner,
        RimEdge,
        RimDarkening
    }

    private readonly List<LiquidDropGraphic> individualDropGraphics = new List<LiquidDropGraphic>();
    private readonly List<LiquidBubbleGraphic> bubbleGraphics = new List<LiquidBubbleGraphic>();
    private readonly Dictionary<int, BubbleMotionState> bubbleMotionStates =
        new Dictionary<int, BubbleMotionState>();
    private readonly HashSet<int> activeBubbleDropIds = new HashSet<int>();
    private readonly List<int> staleBubbleDropIds = new List<int>();
    private readonly Vector2[] bubblePositions = new Vector2[MaximumDrops];
    private readonly float[] bubbleRadii = new float[MaximumDrops];
    private readonly float[] bubbleAlphas = new float[MaximumDrops];
    private LiquidSurfaceGraphic surfaceGraphic;
    private Material bubbleMaterial;
    private int bubbleUpdateFrame;
    private int specialBubbleTypeIndex = int.MinValue;
    private RenderTexture densityRenderTexture;
    private RenderTexture opacityRenderTexture;
    private RenderTexture liquidTopRenderTexture;
    private RenderTexture liquidWeightsRenderTexture;
    private Texture2D liquidPaletteTexture;
    private float[] dropLiquidFractions;
    private Vector4[] computeDropData;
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
    private ComputeBuffer computeDropRadiusBuffer;
    private ComputeBuffer computeDropOpacityBuffer;
    private ComputeBuffer computeDropLiquidFractionsBuffer;
    private ComputeBuffer liquidTypeColorBuffer;
    private ComputeShader densityComputeShader;
    private bool useComputeRendering;
    private bool graphicsDirty = true;

    internal void SetBubbleDebugParameter(BubbleDebugParameter parameter, float value)
    {
        switch (parameter)
        {
            case BubbleDebugParameter.Opacity:
                bubbleOpacity = Mathf.Clamp(value, 0f, 5f);
                SetBubbleMaterialFloat("_BubbleOpacity", bubbleOpacity);
                break;
            case BubbleDebugParameter.RimWidth:
                bubbleRimWidth = Mathf.Clamp(value, 0f, 5f);
                SetBubbleMaterialFloat("_BubbleRimWidth", bubbleRimWidth);
                break;
            case BubbleDebugParameter.MinimumDiameter:
                bubbleMinimumDiameter = Mathf.Clamp(value, 1f, 20f);
                break;
            case BubbleDebugParameter.MaximumDiameter:
                bubbleMaximumDiameter = Mathf.Clamp(value, 1f, 40f);
                break;
            case BubbleDebugParameter.RiseSpeed:
                bubbleRiseSpeed = Mathf.Clamp(value, 0f, 5f);
                break;
            case BubbleDebugParameter.SizeFalloff:
                bubbleSizeFalloff = Mathf.Clamp(value, 0f, 5f);
                break;
            case BubbleDebugParameter.OpacityFalloff:
                bubbleOpacityFalloff = Mathf.Clamp(value, 0f, 5f);
                break;
            case BubbleDebugParameter.DisappearChance:
                bubbleDisappearChance = Mathf.Clamp01(value);
                break;
            case BubbleDebugParameter.CoverageSoftness:
                bubbleCoverageSoftness = Mathf.Clamp(value, 0.01f, 0.95f);
                SetBubbleMaterialFloat("_BubbleCoverageSoftness", bubbleCoverageSoftness);
                break;
            case BubbleDebugParameter.LightAngle:
                bubbleLightAngle = Mathf.Clamp(value, -180f, 180f);
                SetBubbleMaterialFloat("_BubbleLightAngle", bubbleLightAngle * Mathf.Deg2Rad);
                break;
            case BubbleDebugParameter.LightElevation:
                bubbleLightElevation = Mathf.Clamp(value, 0f, 90f);
                SetBubbleMaterialFloat("_BubbleLightElevation", bubbleLightElevation * Mathf.Deg2Rad);
                break;
            case BubbleDebugParameter.AmbientLight:
                bubbleAmbientLight = Mathf.Clamp01(value);
                SetBubbleMaterialFloat("_BubbleAmbientLight", bubbleAmbientLight);
                break;
            case BubbleDebugParameter.DiffuseLight:
                bubbleDiffuseLight = Mathf.Clamp(value, 0f, 2f);
                SetBubbleMaterialFloat("_BubbleDiffuseLight", bubbleDiffuseLight);
                break;
            case BubbleDebugParameter.RimOuter:
                bubbleRimOuter = Mathf.Clamp(value, 0.5f, 0.95f);
                SetBubbleMaterialFloat("_BubbleRimOuter", bubbleRimOuter);
                break;
            case BubbleDebugParameter.RimInner:
                bubbleRimInner = Mathf.Clamp01(value);
                SetBubbleMaterialFloat("_BubbleRimInner", bubbleRimInner);
                break;
            case BubbleDebugParameter.RimEdge:
                bubbleRimEdge = Mathf.Clamp(value, 0.96f, 1f);
                SetBubbleMaterialFloat("_BubbleRimEdge", bubbleRimEdge);
                break;
            case BubbleDebugParameter.RimDarkening:
                bubbleRimDarkening = Mathf.Clamp01(value);
                SetBubbleMaterialFloat("_BubbleRimDarkening", bubbleRimDarkening);
                break;
        }
    }

    private void SetBubbleMaterialFloat(string property, float value)
    {
        if (bubbleMaterial)
        {
            bubbleMaterial.SetFloat(property, value);
        }
    }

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

            useComputeRendering = densityRenderTexture
                && opacityRenderTexture
                && liquidWeightsRenderTexture
                && liquidTopRenderTexture;
            if (!useComputeRendering)
            {
                DestroyFieldRenderTexture(ref densityRenderTexture);
                DestroyFieldRenderTexture(ref opacityRenderTexture);
                DestroyFieldRenderTexture(ref liquidWeightsRenderTexture);
                DestroyFieldRenderTexture(ref liquidTopRenderTexture);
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
            bubbleMaterial.SetFloat("_BubbleOpacity", bubbleOpacity);
            bubbleMaterial.SetFloat("_BubbleRimWidth", bubbleRimWidth);
            bubbleMaterial.SetFloat("_BubbleCoverageSoftness", bubbleCoverageSoftness);
            bubbleMaterial.SetFloat("_BubbleLightAngle", bubbleLightAngle * Mathf.Deg2Rad);
            bubbleMaterial.SetFloat("_BubbleLightElevation", bubbleLightElevation * Mathf.Deg2Rad);
            bubbleMaterial.SetFloat("_BubbleAmbientLight", bubbleAmbientLight);
            bubbleMaterial.SetFloat("_BubbleDiffuseLight", bubbleDiffuseLight);
            bubbleMaterial.SetFloat("_BubbleRimOuter", bubbleRimOuter);
            bubbleMaterial.SetFloat("_BubbleRimInner", bubbleRimInner);
            bubbleMaterial.SetFloat("_BubbleRimEdge", bubbleRimEdge);
            bubbleMaterial.SetFloat("_BubbleRimDarkening", bubbleRimDarkening);
            surfaceGraphic.SetBubbleMaterial(bubbleMaterial);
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
        }

        DebugLog.Write(
            $"Created LovePreview liquid surface ({densityTextureWidth}x{densityTextureHeight}, "
            + $"{liquidTypeCount} liquid types) with material "
            + $"'{(LiquidShaderAssets.SurfaceMaterial ? LiquidShaderAssets.SurfaceMaterial.name : "Unity UI default")}', "
            + $"compute rendering={(useComputeRendering ? "enabled" : "unavailable")}.");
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

    private void CreateLiquidPaletteTexture()
    {
        var paletteWidth = Mathf.Max(1, liquidTypeCount);
        var palettePixels = new Color[paletteWidth * 2];
        for (var type = 0; type < liquidTypeCount; type++)
        {
            palettePixels[type] = new Color(
                liquidTypeColors[type].x,
                liquidTypeColors[type].y,
                liquidTypeColors[type].z,
                liquidTypeColors[type].w);
            var isMercury = string.Equals(
                liquidIds[type],
                "mercury",
                StringComparison.OrdinalIgnoreCase);
            palettePixels[paletteWidth + type] = new Color(
                isMercury ? 1f : 0f,
                0f,
                isMercury ? 1f : 0f,
                1f);
        }

        liquidPaletteTexture = new Texture2D(
            paletteWidth,
            2,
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
        computeDropRadii = new float[MaximumDrops];
        computeDropOpacities = new float[MaximumDrops];
        dropLiquidFractions = new float[MaximumDrops * typeBufferLength];

        densityComputeShader.SetBuffer(clearAccumulationKernel, "_Accumulation", densityAccumulationBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_Accumulation", densityAccumulationBuffer);
        densityComputeShader.SetBuffer(clearAccumulationKernel, "_OpacityAccumulation", opacityAccumulationBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_OpacityAccumulation", opacityAccumulationBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_DropData", computeDropDataBuffer);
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
        if (!surfaceShaderEnabled || !useComputeRendering)
        {
            UpdateIndividualDropGraphics();
            return;
        }

        UpdateComputeGraphics();
    }

    private void UpdateComputeGraphics()
    {
        BuildDropLiquidFractions();
        for (var i = 0; i < count; i++)
        {
            var position = positions[i];
            var velocity = velocities[i];
            computeDropData[i] = new Vector4(position.x, position.y, velocity.x, velocity.y);
            computeDropRadii[i] = GetDropRadius(i);
            computeDropOpacities[i] = dropColors[i].w;
        }

        if (count > 0)
        {
            computeDropDataBuffer.SetData(computeDropData, 0, 0, count);
            computeDropRadiusBuffer.SetData(computeDropRadii, 0, 0, count);
            computeDropOpacityBuffer.SetData(computeDropOpacities, 0, 0, count);
            computeDropLiquidFractionsBuffer.SetData(
                dropLiquidFractions,
                0,
                0,
                count * Mathf.Max(1, liquidTypeCount));
        }

        densityComputeShader.SetInt("_DropCount", count);
        densityComputeShader.Dispatch(clearAccumulationKernel, (densityComputePixelCount + 255) / 256, 1, 1);
        if (count > 0)
        {
            densityComputeShader.Dispatch(rasterizeDropsKernel, count, 1, 1);
        }

        densityComputeShader.Dispatch(
            resolveDensityKernel,
            (densityTextureWidth + 7) / 8,
            (densityTextureHeight + 7) / 8,
            1);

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
            if (count > 0)
            {
                densityComputeShader.Dispatch(rasterizeLiquidWeightsKernel, count, 1, 1);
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
        var screenCenter = new Vector2(
            (minimumScreenX + maximumScreenX) * 0.5f,
            (minimumScreenY + maximumScreenY) * 0.5f);
        for (var i = 0; i < individualDropGraphics.Count; i++)
        {
            var start = i * DropsPerGraphic;
            var length = Mathf.Clamp(count - start, 0, DropsPerGraphic);
            individualDropGraphics[i].SetDrops(
                positions,
                dropVolumes,
                dropColors,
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
                state = CreateBubbleMotionState(dropId, time);
                bubbleMotionStates.Add(dropId, state);
            }

            if (pruneStaleStates)
            {
                activeBubbleDropIds.Add(dropId);
            }

            var cycleTime = time * SpecialBubbleRiseSpeed + state.Phase;
            var cycle = Mathf.FloorToInt(cycleTime);
            if (cycle != state.Cycle)
            {
                var cycleSeed = unchecked(
                    (uint)dropId
                    ^ ((uint)cycle * 0x9E3779B9u)
                    ^ 0xC2B2AE35u);
                state = new BubbleMotionState(
                    state.Phase,
                    cycle,
                    HashToUnit(cycleSeed) >= SpecialBubbleDisappearChance);
                bubbleMotionStates[dropId] = state;
            }

            var phase = Mathf.Repeat(cycleTime, 1f);
            var dropRadius = GetDropRadius(drop);
            var travelRadius = Mathf.Max(dropRadius - SpecialBubbleRadius, 0f);

            bubblePositions[drop] = positions[drop] + new Vector2(
                0f,
                (phase - 0.5f) * 2f * travelRadius);
            bubbleRadii[drop] = SpecialBubbleRadius;
            bubbleAlphas[drop] = state.Visible ? 1f : 0f;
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
                dropColors,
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

    private BubbleMotionState CreateBubbleMotionState(int dropId, float time)
    {
        var seed = unchecked((uint)dropId);
        var phase = HashToUnit(seed ^ 0x9E3779B9u);
        return new BubbleMotionState(
            phase,
            Mathf.FloorToInt(time * SpecialBubbleRiseSpeed + phase),
            true);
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
        internal BubbleMotionState(float phase, int cycle, bool visible)
        {
            Phase = phase;
            Cycle = cycle;
            Visible = visible;
        }

        internal float Phase { get; }
        internal int Cycle { get; }
        internal bool Visible { get; }
    }
}

internal sealed class LiquidSurfaceGraphic : MaskableGraphic
{
    private Texture densityTexture;
    private Texture opacityTexture;
    private Texture liquidTopTexture;
    private Texture liquidWeightsTexture;
    private Texture2D liquidPaletteTexture;
    private RenderTexture densityRenderTexture;
    private RenderTexture opacityRenderTexture;
    private RenderTexture liquidTopRenderTexture;
    private RenderTexture liquidWeightsRenderTexture;
    private ComputeBuffer densityAccumulationBuffer;
    private ComputeBuffer opacityAccumulationBuffer;
    private ComputeBuffer liquidWeightAccumulationBuffer;
    private ComputeBuffer computeDropDataBuffer;
    private ComputeBuffer computeDropRadiusBuffer;
    private ComputeBuffer computeDropOpacityBuffer;
    private ComputeBuffer computeDropLiquidFractionsBuffer;
    private ComputeBuffer liquidTypeColorBuffer;
    private Material surfaceMaterial;
    private Material bubbleMaterial;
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
        surfaceMaterial.SetVector("_TankSize", new Vector4(tankSize.x, tankSize.y, 0f, 0f));
        surfaceMaterial.SetVector(
            "_FieldTexelSize",
            new Vector4(fieldTexelSize.x, fieldTexelSize.y, 0f, 0f));
        surfaceMaterial.SetVector("_AtlasGrid", new Vector4(atlasGrid.x, atlasGrid.y, 0f, 0f));
        surfaceMaterial.SetFloat("_LiquidCount", liquidCount);
        SetMaterialDirty();
    }

    internal void SetComputeBuffers(
        ComputeBuffer densityAccumulation,
        ComputeBuffer opacityAccumulation,
        ComputeBuffer liquidWeightAccumulation,
        ComputeBuffer dropData,
        ComputeBuffer dropRadii,
        ComputeBuffer dropOpacities,
        ComputeBuffer dropLiquidFractions,
        ComputeBuffer liquidTypeColors)
    {
        densityAccumulationBuffer = densityAccumulation;
        opacityAccumulationBuffer = opacityAccumulation;
        liquidWeightAccumulationBuffer = liquidWeightAccumulation;
        computeDropDataBuffer = dropData;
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
        if (liquidPaletteTexture)
        {
            Destroy(liquidPaletteTexture);
            liquidPaletteTexture = null;
        }

        densityTexture = null;
        opacityTexture = null;
        liquidTopTexture = null;
        liquidWeightsTexture = null;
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
    private Vector4[] colors;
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
        Vector4[] bubbleColors,
        int first,
        int length,
        Vector2 offset)
    {
        positions = bubblePositions;
        radii = bubbleRadii;
        alphas = bubbleAlphas;
        colors = bubbleColors;
        start = first;
        count = length;
        localOffset = offset;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (positions == null || radii == null || alphas == null || colors == null)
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
                colors[index].x,
                colors[index].y,
                colors[index].z,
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
