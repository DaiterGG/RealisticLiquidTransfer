using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidSimulation
{
    private const int BubblesPerGraphic = 16000;
    private readonly List<LiquidDropGraphic> individualDropGraphics = new List<LiquidDropGraphic>();
    private readonly List<LiquidBubbleGraphic> bubbleGraphics = new List<LiquidBubbleGraphic>();
    private LiquidSurfaceGraphic surfaceGraphic;
    private Texture2D densityTexture;
    private RenderTexture densityRenderTexture;
    private Texture2D densityColorTexture;
    private RenderTexture densityColorRenderTexture;
    private Texture2D densityExtraTexture;
    private RenderTexture densityExtraRenderTexture;
    private Texture2D densityUploadTexture;
    private Color32[] densityPixels;
    private Color32[] densityExtraPixels;
    private Color32[] densityUploadPixels;
    private Vector4[] densityVelocityFields;
    private float[] densityMaterialWeights;
    private Vector4[] densityWeightedColors;
    private Color32[] densityColorPixels;
    private Vector4[] computeDropData;
    private float[] computeDropRadii;
    private Vector4[] computeDropColors;
    private float[] computeDropOpacities;
    private float[] computeDropMaterialWeights;
    private float[] bubbleRadii;
    private int[] activeDensityPixelIndices;
    private int activeDensityPixelCount;
    private int densityTextureWidth;
    private int densityTextureHeight;
    private int densityUploadTextureWidth;
    private int densityUploadTextureHeight;
    private int densityComputePixelCount;
    private int clearAccumulationKernel;
    private int rasterizeDropsKernel;
    private int resolveDensityKernel;
    private ComputeBuffer densityAccumulationBuffer;
    private ComputeBuffer colorAccumulationBuffer;
    private ComputeBuffer extraAccumulationBuffer;
    private ComputeBuffer computeDropDataBuffer;
    private ComputeBuffer computeDropRadiusBuffer;
    private ComputeBuffer computeDropColorBuffer;
    private ComputeBuffer computeDropOpacityBuffer;
    private ComputeBuffer computeDropMaterialBuffer;
    private ComputeShader densityComputeShader;
    private bool supportsPartialTextureCopy;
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
        densityComputeShader = LiquidShaderAssets.DensityComputeShader;
        useComputeRendering = densityComputeShader
            && SystemInfo.supportsComputeShaders
            && SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGB32);

        if (useComputeRendering)
        {
            densityRenderTexture = new RenderTexture(
                densityTextureWidth,
                densityTextureHeight,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear)
            {
                name = "LiquidDensity",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                enableRandomWrite = true,
                useMipMap = false,
                autoGenerateMips = false
            };
            if (!densityRenderTexture.Create())
            {
                UnityEngine.Object.Destroy(densityRenderTexture);
                densityRenderTexture = null;
                useComputeRendering = false;
            }
            if (useComputeRendering)
            {
                densityColorRenderTexture = new RenderTexture(
                    densityTextureWidth,
                    densityTextureHeight,
                    0,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.Linear)
                {
                    name = "LiquidColor",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    enableRandomWrite = true,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                if (!densityColorRenderTexture.Create())
                {
                    UnityEngine.Object.Destroy(densityRenderTexture);
                    densityRenderTexture = null;
                    UnityEngine.Object.Destroy(densityColorRenderTexture);
                    densityColorRenderTexture = null;
                    useComputeRendering = false;
                }
            }
            if (useComputeRendering)
            {
                densityExtraRenderTexture = new RenderTexture(
                    densityTextureWidth,
                    densityTextureHeight,
                    0,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.Linear)
                {
                    name = "LiquidExtraFields",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    enableRandomWrite = true,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                if (!densityExtraRenderTexture.Create())
                {
                    UnityEngine.Object.Destroy(densityRenderTexture);
                    densityRenderTexture = null;
                    UnityEngine.Object.Destroy(densityColorRenderTexture);
                    densityColorRenderTexture = null;
                    UnityEngine.Object.Destroy(densityExtraRenderTexture);
                    densityExtraRenderTexture = null;
                    useComputeRendering = false;
                }
            }
        }

        if (useComputeRendering)
        {
            InitializeComputeRendering();
        }
        else
        {
            InitializeCpuRendering();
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
        surfaceGraphic.color = new Color(0.16f, 0.5f, 0.95f, 1f);
        surfaceGraphic.SetDensityTexture(useComputeRendering ? densityRenderTexture : densityTexture);
        surfaceGraphic.SetLiquidColorTexture(
            useComputeRendering ? densityColorRenderTexture : densityColorTexture);
        surfaceGraphic.SetLiquidExtraTexture(
            useComputeRendering ? densityExtraRenderTexture : densityExtraTexture);
        surfaceGraphic.SetDensityUploadTexture(densityUploadTexture);
        if (useComputeRendering)
        {
            surfaceGraphic.SetComputeBuffers(
                densityAccumulationBuffer,
                colorAccumulationBuffer,
                extraAccumulationBuffer,
                computeDropDataBuffer,
                computeDropRadiusBuffer,
                computeDropColorBuffer,
                computeDropOpacityBuffer,
                computeDropMaterialBuffer);
        }
        if (LiquidShaderAssets.SurfaceMaterial)
        {
            surfaceGraphic.SetSurfaceMaterial(new Material(LiquidShaderAssets.SurfaceMaterial));
        }

        surfaceGraphic.raycastTarget = false;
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
            graphic.color = new Color(0.16f, 0.5f, 0.95f, 1f);
            graphic.raycastTarget = false;
            graphic.enabled = false;
            graphicRect.SetAsFirstSibling();
            individualDropGraphics.Add(graphic);
        }

        bubbleRadii = new float[MaximumDrops];
        var bubbleGraphicCount = Mathf.CeilToInt((float)MaximumDrops / BubblesPerGraphic);
        for (var i = 0; i < bubbleGraphicCount; i++)
        {
            var graphic = new GameObject(
                $"LiquidBubbles{i}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(LiquidBubbleGraphic)).GetComponent<LiquidBubbleGraphic>();
            var graphicRect = graphic.rectTransform;
            graphicRect.SetParent(root, false);
            graphicRect.anchorMin = new Vector2(0.5f, 0.5f);
            graphicRect.anchorMax = new Vector2(0.5f, 0.5f);
            graphicRect.pivot = new Vector2(0.5f, 0.5f);
            graphicRect.sizeDelta = new Vector2(width, height);
            graphicRect.anchoredPosition = screenCenter;
            graphic.raycastTarget = false;
            graphic.SetBubbleMaterial(LiquidShaderAssets.SurfaceMaterial);
            bubbleGraphics.Add(graphic);
        }

        DebugLog.Write(
            $"Created liquid density surface ({densityTextureWidth}x{densityTextureHeight}) with material "
            + $"'{(LiquidShaderAssets.SurfaceMaterial ? LiquidShaderAssets.SurfaceMaterial.name : "Unity UI default")}', "
            + $"compute rendering={(useComputeRendering ? "enabled" : "unavailable")}.");
    }

    private void InitializeCpuRendering()
    {
        densityPixels = new Color32[densityComputePixelCount];
        densityExtraPixels = new Color32[densityPixels.Length];
        densityVelocityFields = new Vector4[densityPixels.Length];
        densityMaterialWeights = new float[densityPixels.Length];
        densityWeightedColors = new Vector4[densityPixels.Length];
        densityColorPixels = new Color32[densityPixels.Length];
        activeDensityPixelIndices = new int[densityPixels.Length];
        for (var i = 0; i < densityPixels.Length; i++)
        {
            densityPixels[i] = new Color32(0, 128, 128, 0);
            densityColorPixels[i] = new Color32(41, 128, 243, 0);
        }

        densityTexture = new Texture2D(
            densityTextureWidth,
            densityTextureHeight,
            TextureFormat.RGBA32,
            false,
            true)
        {
            name = "LiquidDensity",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        supportsPartialTextureCopy = SystemInfo.copyTextureSupport != CopyTextureSupport.None;
        densityTexture.SetPixels32(densityPixels);
        densityTexture.Apply(false, false);

        densityColorTexture = new Texture2D(
            densityTextureWidth,
            densityTextureHeight,
            TextureFormat.RGBA32,
            false,
            true)
        {
            name = "LiquidColor",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        densityColorTexture.SetPixels32(densityColorPixels);
        densityColorTexture.Apply(false, false);

        densityExtraTexture = new Texture2D(
            densityTextureWidth,
            densityTextureHeight,
            TextureFormat.RGBA32,
            false,
            true)
        {
            name = "LiquidExtraFields",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        densityExtraTexture.SetPixels32(densityExtraPixels);
        densityExtraTexture.Apply(false, false);
    }

    private void InitializeComputeRendering()
    {
        clearAccumulationKernel = densityComputeShader.FindKernel("ClearAccumulation");
        rasterizeDropsKernel = densityComputeShader.FindKernel("RasterizeDrops");
        resolveDensityKernel = densityComputeShader.FindKernel("ResolveDensity");
        densityAccumulationBuffer = new ComputeBuffer(
            densityComputePixelCount,
            sizeof(int) * 4,
            ComputeBufferType.Structured);
        colorAccumulationBuffer = new ComputeBuffer(
            densityComputePixelCount,
            sizeof(int) * 4,
            ComputeBufferType.Structured);
        extraAccumulationBuffer = new ComputeBuffer(
            densityComputePixelCount,
            sizeof(int) * 2,
            ComputeBufferType.Structured);
        computeDropDataBuffer = new ComputeBuffer(MaximumDrops, sizeof(float) * 4, ComputeBufferType.Structured);
        computeDropRadiusBuffer = new ComputeBuffer(MaximumDrops, sizeof(float), ComputeBufferType.Structured);
        computeDropColorBuffer = new ComputeBuffer(MaximumDrops, sizeof(float) * 4, ComputeBufferType.Structured);
        computeDropOpacityBuffer = new ComputeBuffer(MaximumDrops, sizeof(float), ComputeBufferType.Structured);
        computeDropMaterialBuffer = new ComputeBuffer(MaximumDrops, sizeof(float), ComputeBufferType.Structured);
        computeDropData = new Vector4[MaximumDrops];
        computeDropRadii = new float[MaximumDrops];
        computeDropColors = new Vector4[MaximumDrops];
        computeDropOpacities = new float[MaximumDrops];
        computeDropMaterialWeights = new float[MaximumDrops];

        densityComputeShader.SetBuffer(clearAccumulationKernel, "_Accumulation", densityAccumulationBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_Accumulation", densityAccumulationBuffer);
        densityComputeShader.SetBuffer(clearAccumulationKernel, "_ColorAccumulation", colorAccumulationBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_ColorAccumulation", colorAccumulationBuffer);
        densityComputeShader.SetBuffer(clearAccumulationKernel, "_ExtraAccumulation", extraAccumulationBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_ExtraAccumulation", extraAccumulationBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_DropData", computeDropDataBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_DropRadii", computeDropRadiusBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_DropColors", computeDropColorBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_DropOpacities", computeDropOpacityBuffer);
        densityComputeShader.SetBuffer(rasterizeDropsKernel, "_DropMaterialWeights", computeDropMaterialBuffer);
        densityComputeShader.SetBuffer(resolveDensityKernel, "_Accumulation", densityAccumulationBuffer);
        densityComputeShader.SetBuffer(resolveDensityKernel, "_ColorAccumulation", colorAccumulationBuffer);
        densityComputeShader.SetBuffer(resolveDensityKernel, "_ExtraAccumulation", extraAccumulationBuffer);
        densityComputeShader.SetTexture(resolveDensityKernel, "_DensityOutput", densityRenderTexture);
        densityComputeShader.SetTexture(resolveDensityKernel, "_ColorOutput", densityColorRenderTexture);
        densityComputeShader.SetTexture(resolveDensityKernel, "_ExtraOutput", densityExtraRenderTexture);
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
        if (!surfaceShaderEnabled)
        {
            UpdateIndividualDropGraphics();
            return;
        }

        if (useComputeRendering)
        {
            UpdateComputeGraphics();
            return;
        }

        var minimumX = densityTextureWidth;
        var minimumY = densityTextureHeight;
        var maximumX = -1;
        var maximumY = -1;
        for (var index = 0; index < activeDensityPixelCount; index++)
        {
            var pixelIndex = activeDensityPixelIndices[index];
            densityPixels[pixelIndex] = new Color32(0, 128, 128, 0);
            densityExtraPixels[pixelIndex] = new Color32(0, 0, 0, 0);
            densityVelocityFields[pixelIndex] = Vector4.zero;
            densityMaterialWeights[pixelIndex] = 0f;
            densityWeightedColors[pixelIndex] = Vector4.zero;
            densityColorPixels[pixelIndex] = new Color32(41, 128, 243, 0);
            IncludeDensityPixel(pixelIndex, ref minimumX, ref minimumY, ref maximumX, ref maximumY);
        }
        activeDensityPixelCount = 0;

        var xScale = (densityTextureWidth - 1) / (maximumScreenX - minimumScreenX);
        var yScale = (densityTextureHeight - 1) / (maximumScreenY - minimumScreenY);
        var inverseXScale = 1f / xScale;
        var inverseYScale = 1f / yScale;
        for (var drop = 0; drop < count; drop++)
        {
            var position = positions[drop];
            var transitioning = false;
            var dropRadius = GetDropRadius(drop);
            var supportRadius = dropRadius * 2.2f;
            var supportRadiusSquared = supportRadius * supportRadius;
            var inverseSupportRadiusSquared = 1f / supportRadiusSquared;
            var velocity = transitioning ? Vector2.zero : velocities[drop];
            var speed = velocity.magnitude;
            var hasDirection = speed > 0.001f;
            var direction = hasDirection ? velocity / speed : Vector2.zero;
            var tailLength = hasDirection
                ? dropRadius * 2.5f * Mathf.Clamp01(speed / TailSpeedForMaximumLength)
                : 0f;
            var centerX = Mathf.RoundToInt((position.x - minimumScreenX) * xScale);
            var centerY = Mathf.RoundToInt((position.y - minimumScreenY) * yScale);
            var radiusX = (supportRadius + tailLength) * xScale;
            var radiusY = (supportRadius + tailLength) * yScale;
            var majorRadius = supportRadius + tailLength * 0.5f;
            var inverseMajorRadiusSquared = 1f / (majorRadius * majorRadius);
            var firstX = Mathf.Max(0, Mathf.FloorToInt(centerX - radiusX));
            var lastX = Mathf.Min(densityTextureWidth - 1, Mathf.CeilToInt(centerX + radiusX));
            var firstY = Mathf.Max(0, Mathf.FloorToInt(centerY - radiusY));
            var lastY = Mathf.Min(densityTextureHeight - 1, Mathf.CeilToInt(centerY + radiusY));

            for (var y = firstY; y <= lastY; y++)
            {
                var dy = (y - centerY) * inverseYScale;
                var row = y * densityTextureWidth;
                for (var x = firstX; x <= lastX; x++)
                {
                    var dx = (x - centerX) * inverseXScale;
                    var along = dx * direction.x + dy * direction.y + tailLength * 0.5f;
                    var across = -dx * direction.y + dy * direction.x;
                    var normalizedDistanceSquared = hasDirection
                        ? along * along * inverseMajorRadiusSquared
                            + across * across * inverseSupportRadiusSquared
                        : (dx * dx + dy * dy) * inverseSupportRadiusSquared;
                    var contribution = 0f;
                    if (normalizedDistanceSquared < 1f)
                    {
                        var baseRemaining = 1f - normalizedDistanceSquared;
                        contribution = DensityContribution * baseRemaining * baseRemaining;
                    }

                    if (contribution <= 0f)
                    {
                        continue;
                    }

                    var pixelIndex = row + x;
                    var velocityField = densityVelocityFields[pixelIndex];
                    if (velocityField.x <= 0f)
                    {
                        activeDensityPixelIndices[activeDensityPixelCount++] = pixelIndex;
                        IncludeDensityPixel(pixelIndex, ref minimumX, ref minimumY, ref maximumX, ref maximumY);
                    }

                    var density = Mathf.Min(
                        byte.MaxValue,
                        densityPixels[pixelIndex].r + Mathf.RoundToInt(contribution * byte.MaxValue));
                    densityPixels[pixelIndex].r = (byte)density;

                    velocityField.x += contribution;
                    velocityField.y += velocity.x * contribution;
                    velocityField.z += velocity.y * contribution;
                    velocityField.w += Mathf.Clamp01(speed / MaximumEncodedVelocity) * contribution;
                    densityVelocityFields[pixelIndex] = velocityField;
                    densityMaterialWeights[pixelIndex] +=
                        dropMaterialWeights[drop] * contribution;
                    var weightedColor = densityWeightedColors[pixelIndex];
                    var opacityContribution = dropColors[drop].w * contribution;
                    weightedColor.x += dropColors[drop].x * opacityContribution;
                    weightedColor.y += dropColors[drop].y * opacityContribution;
                    weightedColor.z += dropColors[drop].z * opacityContribution;
                    weightedColor.w += opacityContribution;
                    densityWeightedColors[pixelIndex] = weightedColor;
                }
            }
        }

        for (var index = 0; index < activeDensityPixelCount; index++)
        {
            var i = activeDensityPixelIndices[index];
            var velocityWeight = densityVelocityFields[i].x;
            var averageVelocityX = Mathf.Clamp(
                densityVelocityFields[i].y / velocityWeight / MaximumEncodedVelocity,
                -1f,
                1f);
            var averageVelocityY = Mathf.Clamp(
                densityVelocityFields[i].z / velocityWeight / MaximumEncodedVelocity,
                -1f,
                1f);
            densityPixels[i].g = (byte)Mathf.RoundToInt((averageVelocityX * 0.5f + 0.5f) * byte.MaxValue);
            densityPixels[i].b = (byte)Mathf.RoundToInt((averageVelocityY * 0.5f + 0.5f) * byte.MaxValue);
            densityPixels[i].a = byte.MaxValue;
            densityExtraPixels[i] = new Color32(
                (byte)Mathf.RoundToInt(
                    Mathf.Clamp01(densityMaterialWeights[i] / velocityWeight) * byte.MaxValue),
                (byte)Mathf.RoundToInt(
                    Mathf.Clamp01(densityVelocityFields[i].w / velocityWeight) * byte.MaxValue),
                0,
                0);
            var weightedColor = densityWeightedColors[i];
            if (weightedColor.w > 0.0001f)
            {
                densityColorPixels[i] = new Color32(
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(weightedColor.x / weightedColor.w) * byte.MaxValue),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(weightedColor.y / weightedColor.w) * byte.MaxValue),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(weightedColor.z / weightedColor.w) * byte.MaxValue),
                    (byte)Mathf.RoundToInt(
                        Mathf.Clamp01(weightedColor.w / velocityWeight) * byte.MaxValue));
            }
        }

        if (maximumX >= minimumX && maximumY >= minimumY)
        {
            UploadDensityRegion(minimumX, minimumY, maximumX, maximumY);
            UploadLiquidColorRegion(minimumX, minimumY, maximumX, maximumY);
            UploadLiquidExtraRegion(minimumX, minimumY, maximumX, maximumY);
        }
    }

    private void UpdateComputeGraphics()
    {
        for (var i = 0; i < count; i++)
        {
            var transitioning = false;
            var position = positions[i];
            var velocity = transitioning ? Vector2.zero : velocities[i];
            computeDropData[i] = new Vector4(position.x, position.y, velocity.x, velocity.y);
            computeDropRadii[i] = GetDropRadius(i);
            computeDropColors[i] = dropColors[i];
            computeDropColors[i].w = 1f;
            computeDropOpacities[i] = dropColors[i].w;
            computeDropMaterialWeights[i] = dropMaterialWeights[i];
        }

        if (count > 0)
        {
            computeDropDataBuffer.SetData(computeDropData, 0, 0, count);
            computeDropRadiusBuffer.SetData(computeDropRadii, 0, 0, count);
            computeDropColorBuffer.SetData(computeDropColors, 0, 0, count);
            computeDropOpacityBuffer.SetData(computeDropOpacities, 0, 0, count);
            computeDropMaterialBuffer.SetData(computeDropMaterialWeights, 0, 0, count);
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
    }
    private void IncludeDensityPixel(
        int pixelIndex,
        ref int minimumX,
        ref int minimumY,
        ref int maximumX,
        ref int maximumY)
    {
        var x = pixelIndex % densityTextureWidth;
        var y = pixelIndex / densityTextureWidth;
        minimumX = Mathf.Min(minimumX, x);
        minimumY = Mathf.Min(minimumY, y);
        maximumX = Mathf.Max(maximumX, x);
        maximumY = Mathf.Max(maximumY, y);
    }

    private void UploadDensityRegion(int minimumX, int minimumY, int maximumX, int maximumY)
    {
        var width = maximumX - minimumX + 1;
        var height = maximumY - minimumY + 1;
        var textureArea = densityTextureWidth * densityTextureHeight;
        if (!supportsPartialTextureCopy || width * height >= textureArea)
        {
            densityTexture.SetPixels32(densityPixels);
            densityTexture.Apply(false, false);
            return;
        }

        EnsureDensityUploadTexture(width, height);
        if (densityUploadPixels.Length >= textureArea)
        {
            densityTexture.SetPixels32(densityPixels);
            densityTexture.Apply(false, false);
            return;
        }

        for (var y = 0; y < height; y++)
        {
            Array.Copy(
                densityPixels,
                (minimumY + y) * densityTextureWidth + minimumX,
                densityUploadPixels,
                y * densityUploadTextureWidth,
                width);
        }

        densityUploadTexture.SetPixels32(densityUploadPixels);
        densityUploadTexture.Apply(false, false);
        Graphics.CopyTexture(
            densityUploadTexture,
            0,
            0,
            0,
            0,
            width,
            height,
            densityTexture,
            0,
            0,
            minimumX,
            minimumY);
    }

    private void UploadLiquidColorRegion(
        int minimumX,
        int minimumY,
        int maximumX,
        int maximumY)
    {
        UploadColorTextureRegion(
            densityColorTexture,
            densityColorPixels,
            minimumX,
            minimumY,
            maximumX,
            maximumY);
    }

    private void UploadLiquidExtraRegion(
        int minimumX,
        int minimumY,
        int maximumX,
        int maximumY)
    {
        UploadColorTextureRegion(
            densityExtraTexture,
            densityExtraPixels,
            minimumX,
            minimumY,
            maximumX,
            maximumY);
    }

    private void UploadColorTextureRegion(
        Texture2D texture,
        Color32[] pixels,
        int minimumX,
        int minimumY,
        int maximumX,
        int maximumY)
    {
        var width = maximumX - minimumX + 1;
        var height = maximumY - minimumY + 1;
        var textureArea = densityTextureWidth * densityTextureHeight;
        if (!supportsPartialTextureCopy || width * height >= textureArea)
        {
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return;
        }

        EnsureDensityUploadTexture(width, height);
        if (densityUploadPixels.Length >= textureArea)
        {
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return;
        }

        for (var y = 0; y < height; y++)
        {
            Array.Copy(
                pixels,
                (minimumY + y) * densityTextureWidth + minimumX,
                densityUploadPixels,
                y * densityUploadTextureWidth,
                width);
        }

        densityUploadTexture.SetPixels32(densityUploadPixels);
        densityUploadTexture.Apply(false, false);
        Graphics.CopyTexture(
            densityUploadTexture,
            0,
            0,
            0,
            0,
            width,
            height,
            texture,
            0,
            0,
            minimumX,
            minimumY);
    }

    private void EnsureDensityUploadTexture(int width, int height)
    {
        if (densityUploadTextureWidth >= width && densityUploadTextureHeight >= height)
        {
            return;
        }

        densityUploadTextureWidth = Mathf.Max(densityUploadTextureWidth, width);
        densityUploadTextureHeight = Mathf.Max(densityUploadTextureHeight, height);
        densityUploadPixels = new Color32[densityUploadTextureWidth * densityUploadTextureHeight];
        if (densityUploadTexture)
        {
            UnityEngine.Object.Destroy(densityUploadTexture);
        }

        densityUploadTexture = new Texture2D(
            densityUploadTextureWidth,
            densityUploadTextureHeight,
            TextureFormat.RGBA32,
            false,
            true)
        {
            name = "LiquidDensityUpload",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        surfaceGraphic.SetDensityUploadTexture(densityUploadTexture);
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

    private void UpdateBubbleGraphics(float time)
    {
        var screenCenter = new Vector2(
            (minimumScreenX + maximumScreenX) * 0.5f,
            (minimumScreenY + maximumScreenY) * 0.5f);
        for (var i = 0; i < count; i++)
        {
            bubbleRadii[i] = GetDropRadius(i);
        }

        for (var i = 0; i < bubbleGraphics.Count; i++)
        {
            var first = i * BubblesPerGraphic;
            var length = Mathf.Clamp(count - first, 0, BubblesPerGraphic);
            bubbleGraphics[i].SetBubbles(
                positions,
                dropIds,
                bubbleRadii,
                dropColors,
                first,
                length,
                screenCenter,
                time);
        }
    }
}

internal sealed class LiquidSurfaceGraphic : MaskableGraphic
{
    private Texture densityTexture;
    private Texture liquidColorTexture;
    private Texture liquidExtraTexture;
    private Texture2D densityUploadTexture;
    private RenderTexture densityRenderTexture;
    private ComputeBuffer densityAccumulationBuffer;
    private ComputeBuffer colorAccumulationBuffer;
    private ComputeBuffer extraAccumulationBuffer;
    private ComputeBuffer computeDropDataBuffer;
    private ComputeBuffer computeDropRadiusBuffer;
    private ComputeBuffer computeDropColorBuffer;
    private ComputeBuffer computeDropOpacityBuffer;
    private ComputeBuffer computeDropMaterialBuffer;
    private Material surfaceMaterial;

    public override Texture mainTexture => densityTexture ? densityTexture : s_WhiteTexture;

    internal void SetDensityTexture(Texture texture)
    {
        densityTexture = texture;
        densityRenderTexture = texture as RenderTexture;
        SetVerticesDirty();
    }

    internal void SetLiquidColorTexture(Texture texture)
    {
        liquidColorTexture = texture;
        if (surfaceMaterial)
        {
            surfaceMaterial.SetTexture("_LiquidColorTex", texture);
        }
    }

    internal void SetLiquidExtraTexture(Texture texture)
    {
        liquidExtraTexture = texture;
        if (surfaceMaterial)
        {
            surfaceMaterial.SetTexture("_LiquidExtraTex", texture);
        }
    }

    internal void SetSurfaceMaterial(Material material)
    {
        surfaceMaterial = material;
        this.material = material;
        if (liquidColorTexture)
        {
            surfaceMaterial.SetTexture("_LiquidColorTex", liquidColorTexture);
        }
        if (liquidExtraTexture)
        {
            surfaceMaterial.SetTexture("_LiquidExtraTex", liquidExtraTexture);
        }
    }

    internal void SetDensityUploadTexture(Texture2D texture)
    {
        densityUploadTexture = texture;
    }

    internal void SetComputeBuffers(
        ComputeBuffer accumulation,
        ComputeBuffer colorAccumulation,
        ComputeBuffer extraAccumulation,
        ComputeBuffer dropData,
        ComputeBuffer dropRadii,
        ComputeBuffer dropColors,
        ComputeBuffer dropOpacities,
        ComputeBuffer dropMaterialWeights)
    {
        densityAccumulationBuffer = accumulation;
        colorAccumulationBuffer = colorAccumulation;
        extraAccumulationBuffer = extraAccumulation;
        computeDropDataBuffer = dropData;
        computeDropRadiusBuffer = dropRadii;
        computeDropColorBuffer = dropColors;
        computeDropOpacityBuffer = dropOpacities;
        computeDropMaterialBuffer = dropMaterialWeights;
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
        if (densityRenderTexture)
        {
            densityRenderTexture.Release();
            Destroy(densityRenderTexture);
            densityRenderTexture = null;
            densityTexture = null;
        }
        else if (densityTexture)
        {
            Destroy(densityTexture);
            densityTexture = null;
        }

        if (densityUploadTexture)
        {
            Destroy(densityUploadTexture);
            densityUploadTexture = null;
        }
        if (liquidColorTexture is RenderTexture colorRenderTexture)
        {
            colorRenderTexture.Release();
            Destroy(colorRenderTexture);
        }
        else if (liquidColorTexture)
        {
            Destroy(liquidColorTexture);
        }
        liquidColorTexture = null;
        if (liquidExtraTexture is RenderTexture extraRenderTexture)
        {
            extraRenderTexture.Release();
            Destroy(extraRenderTexture);
        }
        else if (liquidExtraTexture)
        {
            Destroy(liquidExtraTexture);
        }
        liquidExtraTexture = null;

        densityAccumulationBuffer?.Release();
        densityAccumulationBuffer = null;
        colorAccumulationBuffer?.Release();
        colorAccumulationBuffer = null;
        extraAccumulationBuffer?.Release();
        extraAccumulationBuffer = null;
        computeDropDataBuffer?.Release();
        computeDropDataBuffer = null;
        computeDropRadiusBuffer?.Release();
        computeDropRadiusBuffer = null;
        computeDropColorBuffer?.Release();
        computeDropColorBuffer = null;
        computeDropOpacityBuffer?.Release();
        computeDropOpacityBuffer = null;
        computeDropMaterialBuffer?.Release();
        computeDropMaterialBuffer = null;
        if (surfaceMaterial)
        {
            Destroy(surfaceMaterial);
            surfaceMaterial = null;
        }

        base.OnDestroy();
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
    private const float BubbleOpacity = 0.35f;
    private const float BubbleRimWidth = 2.5f;
    private const float BubbleMinimumDiameter = 3f;
    private const float BubbleMaximumDiameter = 10f;
    private const float BubbleRiseSpeed = 0.2f;
    private const float BubbleSizeFalloff = 2f;
    private const float BubbleOpacityFalloff = 2f;
    private Vector2[] positions;
    private int[] dropIds;
    private float[] radii;
    private Vector4[] colors;
    private Vector2 localOffset;
    private int start;
    private int count;
    private float time;
    private Material bubbleMaterial;

    internal void SetBubbleMaterial(Material surfaceMaterial)
    {
        if (!surfaceMaterial)
        {
            enabled = false;
            return;
        }

        bubbleMaterial = new Material(surfaceMaterial)
        {
            name = "LiquidBubbleMaterial"
        };
        bubbleMaterial.SetFloat("_BubbleMode", 1f);
        bubbleMaterial.SetFloat("_BubbleOpacity", BubbleOpacity);
        bubbleMaterial.SetFloat("_BubbleRimWidth", BubbleRimWidth);
        material = bubbleMaterial;
    }

    internal void SetBubbles(
        Vector2[] dropPositions,
        int[] ids,
        float[] dropRadii,
        Vector4[] dropColors,
        int first,
        int length,
        Vector2 offset,
        float currentTime)
    {
        positions = dropPositions;
        dropIds = ids;
        radii = dropRadii;
        colors = dropColors;
        start = first;
        count = length;
        localOffset = offset;
        time = currentTime;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (positions == null || count <= 0 || !bubbleMaterial)
        {
            return;
        }

        for (var drop = 0; drop < count; drop++)
        {
            var index = start + drop;
            var dropColor = colors[index];
            var phaseOffset = GetSeed(dropIds[index]);
            var sizeSeed = GetSeed(dropIds[index] ^ 0x5F356495);
            var phase = Mathf.Repeat(time * BubbleRiseSpeed + phaseOffset, 1f);
            var distanceFromCenter = Mathf.Abs(phase - 0.5f) * 2f;
            var sizeScale = 1f / (1f + BubbleSizeFalloff * distanceFromCenter);
            var opacityScale = 1f / (1f + BubbleOpacityFalloff * distanceFromCenter);
            var maximumDiameter = Mathf.Min(BubbleMaximumDiameter, radii[index] * 2f);
            var minimumDiameter = Mathf.Min(BubbleMinimumDiameter, maximumDiameter);
            var diameter = Mathf.Lerp(minimumDiameter, maximumDiameter, sizeSeed) * sizeScale;
            var radius = diameter * 0.5f;
            var travelRadius = Mathf.Max(radii[index] - radius, 0f);
            var center = positions[index] - localOffset;
            center.y += (0.5f - phase) * 2f * travelRadius;
            var alpha = (1f - dropColor.w) * opacityScale;
            if (alpha <= 0.001f)
            {
                continue;
            }

            AddBubble(vertexHelper, center, radius, dropColor, alpha);
        }
    }

    protected override void OnDestroy()
    {
        if (bubbleMaterial)
        {
            Destroy(bubbleMaterial);
            bubbleMaterial = null;
        }

        base.OnDestroy();
    }

    private void AddBubble(
        VertexHelper vertexHelper,
        Vector2 center,
        float radius,
        Vector4 bubbleColor,
        float alpha)
    {
        var firstVertex = vertexHelper.currentVertCount;
        var color = new Color(bubbleColor.x, bubbleColor.y, bubbleColor.z, alpha);
        AddVertex(vertexHelper, center + new Vector2(-radius, -radius), color, new Vector2(0f, 0f));
        AddVertex(vertexHelper, center + new Vector2(-radius, radius), color, new Vector2(0f, 1f));
        AddVertex(vertexHelper, center + new Vector2(radius, radius), color, new Vector2(1f, 1f));
        AddVertex(vertexHelper, center + new Vector2(radius, -radius), color, new Vector2(1f, 0f));
        vertexHelper.AddTriangle(firstVertex, firstVertex + 1, firstVertex + 2);
        vertexHelper.AddTriangle(firstVertex, firstVertex + 2, firstVertex + 3);
    }

    private void AddVertex(
        VertexHelper vertexHelper,
        Vector2 position,
        Color vertexColor,
        Vector2 uv)
    {
        var vertex = UIVertex.simpleVert;
        vertex.color = vertexColor * color;
        vertex.position = position;
        vertex.uv0 = uv;
        vertexHelper.AddVert(vertex);
    }

    private static float GetSeed(int value)
    {
        var state = unchecked((uint)value * 747796405u + 2891336453u);
        var shift = (int)(state >> 28) + 4;
        state = ((state >> shift) ^ state) * 277803737u;
        state = (state >> 22) ^ state;
        return (state & 0x00FFFFFFu) / 16777216f;
    }
}
