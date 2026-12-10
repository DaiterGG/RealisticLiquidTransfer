Shader "RealisticLiquidTransfer/LiquidSurface"
{
    Properties
    {
        [PerRendererData] _MainTex ("Density Field", 2D) = "black" {}
        _OpacityField ("Opacity Field", 2D) = "black" {}
        _LiquidTopField ("Top Liquid Field", 2D) = "black" {}
        _LiquidWeights ("Liquid Weights", 2D) = "black" {}
        _LiquidPalette ("Liquid Palette", 2D) = "white" {}
        _WaterFlowField ("Water Flow Coordinates", 2D) = "black" {}
        _SludgeParticleSize ("Sludge Particle Size", Float) = 0.1
        _SludgeParticleOpacity ("Sludge Particle Opacity", Float) = 1
        _SludgeWaveOpacity ("Sludge Wave Opacity", Float) = 1
        _TankSize ("Tank Size", Vector) = (1, 1, 0, 0)
        _FieldTexelSize ("Field Texel Size", Vector) = (0.01, 0.01, 0, 0)
        _AtlasGrid ("Atlas Grid", Vector) = (1, 1, 0, 0)
        _LiquidCount ("Liquid Count", Float) = 1
        _OpacityTransitionWidth ("Opacity Transition Width", Float) = 3
        [HideInInspector] _GammaSpaceAlphaBlend ("Gamma Space Alpha Blend", Float) = 0
        _BubbleMode ("Bubble Mode", Float) = 0
        _MoldRingWidthVariation ("Mold Ring Width Variation", Float) = 0
        _BubbleOpacity ("Bubble Opacity", Float) = 0.35
        _BubbleRimWidth ("Bubble Rim Width", Float) = 2.5
        _BubbleCoverageSoftness ("Bubble Edge Softness", Float) = 0.28
        _BubbleLightAngle ("Bubble Light Angle", Float) = -2.176
        _BubbleLightElevation ("Bubble Light Elevation", Float) = 0.793
        _BubbleAmbientLight ("Bubble Ambient Light", Float) = 0.3
        _BubbleDiffuseLight ("Bubble Diffuse Light", Float) = 0.7
        _BubbleRimOuter ("Bubble Rim Start", Float) = 0.94
        _BubbleRimInner ("Bubble Rim Width End", Float) = 0.2
        _BubbleRimEdge ("Bubble Rim Edge", Float) = 0.96
        _BubbleRimDarkening ("Bubble Rim Darkening", Float) = 0.55
        _MercuryMotionStart ("Mercury Motion Start", Float) = 0
        _MercuryMotionRange ("Mercury Motion Range", Float) = 0.7
        _MercuryReflection ("Mercury Reflection", Float) = 0
        _MercuryBlackLevel ("Mercury Black Level", Float) = 1.324608
        _MercuryWhiteLevel ("Mercury White Level", Float) = 0.806284
        _MercuryCycleCount ("Mercury Cycle Count", Float) = 2
        _MercuryCycleStrength ("Mercury Cycle Strength", Float) = 0.240838
        _MercuryCycleShape ("Mercury Cycle Shape", Float) = 0.732331
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use UI Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "LiquidSurface"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            sampler2D _OpacityField;
            sampler2D _LiquidTopField;
            sampler2D _LiquidWeights;
            sampler2D _LiquidPalette;
            sampler2D _WaterFlowField;
            float4 _MainTex_TexelSize;
            float4 _ClipRect;
            float4 _TankSize;
            float4 _FieldTexelSize;
            float4 _AtlasGrid;
            float _LiquidCount;
            float _OpacityTransitionWidth;
            float _GammaSpaceAlphaBlend;
            float _BubbleMode;
            float _SludgeParticleSize;
            float _SludgeParticleOpacity;
            float _SludgeWaveOpacity;
            float _MoldRingWidthVariation;
            float _BubbleOpacity;
            float _BubbleRimWidth;
            float _BubbleCoverageSoftness;
            float _BubbleLightAngle;
            float _BubbleLightElevation;
            float _BubbleAmbientLight;
            float _BubbleDiffuseLight;
            float _BubbleRimOuter;
            float _BubbleRimInner;
            float _BubbleRimEdge;
            float _BubbleRimDarkening;
            float _MercuryMotionStart;
            float _MercuryMotionRange;
            float _MercuryReflection;
            float _MercuryBlackLevel;
            float _MercuryWhiteLevel;
            float _MercuryCycleCount;
            float _MercuryCycleStrength;
            float _MercuryCycleShape;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
            };

            v2f vert(appdata input)
            {
                v2f output;
                output.worldPosition = input.vertex;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float getDensity(float2 uv)
            {
                return saturate(tex2D(_MainTex, uv).r);
            }

            float getLiquidWeight(float liquidIndex, float2 fieldUV)
            {
                float tileIndex = floor(liquidIndex / 3.0);
                float channel = liquidIndex - tileIndex * 3.0;
                float tileX = fmod(tileIndex, _AtlasGrid.x);
                float tileY = floor(tileIndex / _AtlasGrid.x);
                float2 localUV = clamp(
                    fieldUV,
                    _FieldTexelSize.xy * 0.5,
                    float2(1.0, 1.0) - _FieldTexelSize.xy * 0.5);
                float2 atlasUV = (float2(tileX, tileY) + localUV) / _AtlasGrid.xy;
                float4 packedWeights = tex2D(_LiquidWeights, atlasUV);

                if (channel < 0.5)
                {
                    return packedWeights.r;
                }

                if (channel < 1.5)
                {
                    return packedWeights.g;
                }

                return packedWeights.b;
            }

            void considerLiquid(
                float liquidIndex,
                float2 uv,
                inout float firstLiquid,
                inout float firstWeight,
                inout float secondLiquid,
                inout float secondWeight)
            {
                if (liquidIndex < 0.0 || liquidIndex >= _LiquidCount
                    || liquidIndex == firstLiquid || liquidIndex == secondLiquid)
                {
                    return;
                }

                float weight = getLiquidWeight(liquidIndex, uv);
                if (weight > firstWeight)
                {
                    secondLiquid = firstLiquid;
                    secondWeight = firstWeight;
                    firstLiquid = liquidIndex;
                    firstWeight = weight;
                }
                else if (weight > secondWeight)
                {
                    secondLiquid = liquidIndex;
                    secondWeight = weight;
                }
            }

            float4 getLiquidPalette(float liquidIndex, float row)
            {
                return tex2D(
                    _LiquidPalette,
                    float2((liquidIndex + 0.5) / max(_LiquidCount, 1.0), row));
            }

            float4 getLiquidColor(
                float2 uv,
                float firstLiquid,
                float secondLiquid,
                float firstWeight,
                float secondWeight)
            {
                float4 firstPalette = getLiquidPalette(firstLiquid, 0.16666667);
                float4 secondPalette = getLiquidPalette(secondLiquid, 0.16666667);
                float combinedOpacity = saturate(
                    tex2D(_OpacityField, uv).r
                    / max(tex2D(_MainTex, uv).r, 0.0001));
                float borderDistance = saturate(
                    (firstWeight - secondWeight)
                    / max(firstWeight + secondWeight, 0.0001));

                float alphaFalloff = exp(
                    -borderDistance / max(_OpacityTransitionWidth, 0.001));
                float alphaReduction = max(firstPalette.a - combinedOpacity, 0.0)
                    * alphaFalloff;
                float selectedOpacity = firstPalette.a - alphaReduction;
                float transparencyGap = max(firstPalette.a - secondPalette.a, 0.0);
                float colorFalloff = exp(-4.0 * borderDistance);
                float colorLeak = saturate(
                    transparencyGap
                    * secondWeight / max(firstWeight + secondWeight, 0.0001)
                    * colorFalloff);
                float3 selectedColor = lerp(firstPalette.rgb, secondPalette.rgb, colorLeak);
                return float4(selectedColor, saturate(selectedOpacity));
            }

            float4 getLiquidMaterialFlags(float liquidIndex)
            {
                return getLiquidPalette(liquidIndex, 0.5);
            }

            float4 getLiquidSurfaceEffects(float liquidIndex)
            {
                return getLiquidPalette(liquidIndex, 0.83333333);
            }

            float getDirtyWaterWaveHeight(float2 uv)
            {
                float2 position = (uv - 0.5) * _TankSize.xy;
                float2 p = position * 0.012;
                float time = _Time.y * 0.18;
                float2 warp = float2(
                    sin(p.y * 1.25 + time * 0.22
                        + sin(p.x * 0.62 - time * 0.12) * 1.1),
                    sin(p.x * 1.05 - time * 0.17
                        + sin(p.y * 0.7 + time * 0.15) * 1.1));
                p += warp * 0.9;

                float broadWave = sin(
                    p.x * 2.2
                    + sin(p.y * 1.15 + p.x * 0.4 + time * 0.12) * 1.6);
                float crossingWave = sin(
                    p.y * 2.7 - p.x * 0.55
                    + sin(p.x * 1.1 - p.y * 0.4 - time * 0.18) * 1.2);
                float fineWave = sin(
                    (p.x + p.y * 0.8) * 4.0
                    + sin(p.x * 2.0 - p.y * 1.5 + time * 0.32));
                return broadWave * 0.58 + crossingWave * 0.28 + fineWave * 0.14;
            }

            float hashDirtyWaterCell(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            float getMoldValueNoise(float2 position)
            {
                float2 cell = floor(position);
                float2 local = frac(position);
                local = local * local * (3.0 - 2.0 * local);
                float lower = lerp(
                    hashDirtyWaterCell(cell),
                    hashDirtyWaterCell(cell + float2(1.0, 0.0)),
                    local.x);
                float upper = lerp(
                    hashDirtyWaterCell(cell + float2(0.0, 1.0)),
                    hashDirtyWaterCell(cell + 1.0),
                    local.x);
                return lerp(lower, upper, local.y);
            }

            float3 shadeMoldSurface(
                float3 baseColor,
                float2 uv,
                float waveHeight)
            {
                float2 position = (uv - 0.5) * _TankSize.xy;
                float2 warp = float2(
                    getMoldValueNoise(position * 0.018 + 13.7),
                    getMoldValueNoise(position * 0.018 - 29.3)) - 0.5;
                float2 warpedPosition = position + warp * 14.0;
                float broadGrowth = getMoldValueNoise(warpedPosition * 0.028);
                float mottling = getMoldValueNoise(warpedPosition * 0.095 + 7.1);
                float fineGrain = getMoldValueNoise(warpedPosition * 0.31 - 3.8);
                float colonies = smoothstep(
                    0.4,
                    0.64,
                    broadGrowth * 0.76 + mottling * 0.24);
                float colonyRidges = 1.0 - smoothstep(
                    0.018,
                    0.085,
                    abs(mottling - 0.5));

                float3 murkyBase = lerp(
                    baseColor,
                    float3(0.095, 0.115, 0.025),
                    0.42);
                float3 growthColor = lerp(
                    float3(0.025, 0.052, 0.012),
                    float3(0.22, 0.25, 0.045),
                    saturate(mottling * 1.5));
                float3 color = lerp(
                    murkyBase,
                    growthColor,
                    0.2 + colonies * 0.66);
                color = lerp(
                    color,
                    float3(0.16, 0.09, 0.018),
                    colonies * colonyRidges * 0.28);

                float slimeSheen = pow(
                    saturate(waveHeight * 0.5 + 0.5),
                    8.0) * colonies;
                color += float3(0.075, 0.09, 0.018) * slimeSheen;
                color *= 0.88 + fineGrain * 0.24;
                return color;
            }

            float2 getLiquidSurfaceCoordinates(float2 uv, float liquidIndex)
            {
                float seed = liquidIndex + 1.0;
                float angle = hashDirtyWaterCell(float2(seed, 17.0))
                    * 6.2831853;
                float sine = sin(angle);
                float cosine = cos(angle);
                float2 position = (uv - 0.5) * _TankSize.xy;
                position = float2(
                    cosine * position.x - sine * position.y,
                    sine * position.x + cosine * position.y);
                position += (float2(
                    hashDirtyWaterCell(float2(seed, 43.0)),
                    hashDirtyWaterCell(float2(seed, 71.0))) - 0.5)
                    * _TankSize.xy;
                return position / max(_TankSize.xy, float2(0.0001, 0.0001))
                    + 0.5;
            }

            float getDirtyWaterParticleMask(float2 uv, float particleSize)
            {
                float2 position = (uv - 0.5) * _TankSize.xy;
                float2 grid = position * (0.14 / max(particleSize, 0.05));
                float2 cell = floor(grid);
                float2 local = frac(grid) - 0.5;
                float seed = hashDirtyWaterCell(cell);
                float2 offset = float2(
                    hashDirtyWaterCell(cell + 17.0),
                    hashDirtyWaterCell(cell + 43.0)) - 0.5;
                float radius = lerp(0.12, 0.32, hashDirtyWaterCell(cell + 71.0));
                float aspect = lerp(0.65, 1.35, hashDirtyWaterCell(cell + 97.0));
                float2 particleOffset = (local - offset * 0.5)
                    * float2(aspect, 1.0 / aspect);
                float distanceToParticle = length(particleOffset);
                float particle = 1.0 - smoothstep(
                    radius * 0.55,
                    radius,
                    distanceToParticle);
                return particle * step(0.72, seed);
            }

            float3 shadeMercury(float3 normal, float movement)
            {
                float3 lightDirection = normalize(float3(-0.45, 0.65, 0.8));
                float reflection = pow(max(dot(normal, lightDirection), 0.0), 14.0);
                float cyclePhase = frac(movement * _MercuryCycleCount);
                float rawCycleBrightness = 0.5 + 0.5 * cos(cyclePhase * 6.2831853);
                float shapedCycleBrightness = pow(
                    saturate(rawCycleBrightness),
                    max(_MercuryCycleShape, 0.01));
                float cycleBrightness = lerp(
                    1.0,
                    shapedCycleBrightness,
                    saturate(_MercuryCycleStrength));
                float3 blackColor = float3(0.0, 0.0, 0.0) * _MercuryBlackLevel;
                float3 whiteColor = float3(1.0, 1.0, 1.0) * _MercuryWhiteLevel;
                float3 chrome = lerp(blackColor, whiteColor, cycleBrightness);
                float chromeHighlight = reflection * _MercuryReflection * cycleBrightness;
                return lerp(chrome, whiteColor, chromeHighlight);
            }

            float getMovementSample(float2 uv)
            {
                float4 field = tex2D(_MainTex, uv);
                return saturate(field.a / max(field.r, 0.0001));
            }

            float getMovementActivity(float2 uv)
            {
                float2 texel = _FieldTexelSize.xy;
                float activity = 4.0 * getMovementSample(uv);
                activity += 2.0 * getMovementSample(uv + float2(texel.x, 0.0));
                activity += 2.0 * getMovementSample(uv - float2(texel.x, 0.0));
                activity += 2.0 * getMovementSample(uv + float2(0.0, texel.y));
                activity += 2.0 * getMovementSample(uv - float2(0.0, texel.y));
                activity += getMovementSample(uv + texel);
                activity += getMovementSample(uv + float2(texel.x, -texel.y));
                activity += getMovementSample(uv + float2(-texel.x, texel.y));
                activity += getMovementSample(uv - texel);
                return saturate(activity / 16.0);
            }

            float4 shadeMoldDrop(
                float2 uv,
                float alpha,
                float ringSeed,
                float ringVariation)
            {
                float2 position = uv * 2.0 - 1.0;
                float radius = length(position);
                float grain = frac(sin(dot(
                    floor(position * 64.0),
                    float2(127.1, 311.7))) * 43758.5453);
                float angle = atan2(position.y, position.x);
                float shapeSeed = frac(sin(ringSeed * 73.3 + 41.0) * 24634.6345);
                float irregularity = step(0.7, shapeSeed);
                float edgeNoise = irregularity * (
                    sin(angle * 3.0 + ringSeed * 6.28318) * 0.045
                    + sin(angle * 5.0 - ringSeed * 9.0) * 0.026
                    + sin(angle * 9.0 + ringSeed * 4.0) * 0.012
                    + (grain - 0.5) * 0.025);
                float edgeRadius = 0.86 + edgeNoise;
                float core = 1.0 - smoothstep(
                    edgeRadius - 0.075,
                    edgeRadius + 0.012,
                    radius);
                float ringWidth = max(
                    0.08,
                    0.34 + (ringSeed - 0.5) * 0.52 * clamp(ringVariation, 0.0, 3.0));
                float spreadSeed = frac(sin(ringSeed * 91.7 + 17.0) * 43758.5453);
                float exponentialTail = 0.0;
                if (spreadSeed > 0.72)
                {
                    float tailSeed = (spreadSeed - 0.72) / 0.28;
                    exponentialTail = -log(max(1.0 - tailSeed, 0.0001)) * 0.28;
                }

                float innerSpread = min(edgeRadius, 0.035 + exponentialTail);
                float innerStart = edgeRadius - innerSpread;
                float fuzzyInnerMask = smoothstep(
                    innerStart,
                    innerStart + 0.06,
                    radius);
                fuzzyInnerMask = lerp(
                    fuzzyInnerMask,
                    1.0,
                    step(edgeRadius, innerSpread));
                float fuzzyHalo = fuzzyInnerMask
                    * (1.0 - smoothstep(
                        edgeRadius + 0.06,
                        edgeRadius + ringWidth,
                        radius))
                    * lerp(0.72, 1.0, grain);
                float innerRim = 1.0 - smoothstep(
                    0.05,
                    0.2,
                    abs(radius - (edgeRadius - 0.09)));
                float coreBlend = saturate((1.0 - radius) * 0.6 + innerRim * 0.25);
                float3 tealCoreColor = lerp(
                    float3(0.018, 0.14, 0.16),
                    float3(0.05, 0.34, 0.36),
                    coreBlend);
                float3 brownCoreColor = lerp(
                    float3(0.16, 0.055, 0.012),
                    float3(0.42, 0.18, 0.04),
                    coreBlend);
                float brownCenter = 1.0 - step(0.3, ringSeed);
                float3 coreColor = lerp(
                    tealCoreColor,
                    brownCoreColor,
                    brownCenter);
                float centerNoise = frac(sin(dot(
                    floor(position * 18.0 + ringSeed * 19.0),
                    float2(127.1, 311.7))) * 43758.5453);
                float centerBrightness = 0.72 + centerNoise * 0.56 + grain * 0.18;
                coreColor *= centerBrightness;
                float outputAlpha = saturate(max(core, fuzzyHalo * 0.98)) * alpha;
                float3 outputColor = lerp(
                    coreColor,
                    float3(0.98, 0.98, 0.95),
                    saturate(fuzzyHalo));
                return float4(outputColor, outputAlpha);
            }

            float3 sRGBToLinearForBlend(float3 gammaColor)
            {
                float3 low = gammaColor / 12.92;
                float3 high = pow((gammaColor + 0.055) / 1.055, 2.4);
                return lerp(low, high, step(0.04045, gammaColor));
            }

            fixed4 frag(v2f input) : SV_Target
            {
                if (_BubbleMode > 3.5)
                {
                    float2 position = input.uv * 2.0 - 1.0;
                    float radius = length(position);
                    float sphereSeed = input.color.r;
                    float angle = atan2(position.y, position.x);
                    float edgeNoise = sin(angle * 6.0 + sphereSeed * 6.28318) * 0.012
                        + sin(angle * 11.0 - sphereSeed * 9.0) * 0.006;
                    float edgeRadius = 0.96 + edgeNoise;
                    float coverage = 1.0 - smoothstep(
                        edgeRadius - 0.04,
                        edgeRadius + 0.01,
                        radius);
                    float radiusSquared = dot(position, position);
                    float depth = sqrt(max(1.0 - radiusSquared, 0.0));
                    float3 normal = normalize(float3(-position, depth));
                    float3 lightDirection = normalize(float3(-0.45, 0.7, 0.8));
                    float broadTexture = getMoldValueNoise(
                        position * 8.0 + sphereSeed * 27.0);
                    float toastedTexture = getMoldValueNoise(
                        position * 20.0 + sphereSeed * 43.0);
                    float fineTexture = getMoldValueNoise(
                        position * 44.0 - sphereSeed * 91.0);
                    float3 ballColor = lerp(
                        float3(0.58, 0.34, 0.12),
                        float3(0.96, 0.72, 0.34),
                        broadTexture * 0.65 + fineTexture * 0.35);
                    float toastedSpots = smoothstep(0.6, 0.8, toastedTexture);
                    ballColor = lerp(
                        ballColor,
                        float3(0.4, 0.2, 0.06),
                        toastedSpots * 0.24);

                    float2 speckleGrid = position * 28.0 + sphereSeed * 31.7;
                    float2 speckleCell = floor(speckleGrid);
                    float2 speckleLocal = frac(speckleGrid) - 0.5;
                    float speckleSeed = hashDirtyWaterCell(
                        speckleCell + sphereSeed * 17.0);
                    float2 speckleCenter = float2(
                        hashDirtyWaterCell(speckleCell + 13.1 + sphereSeed),
                        hashDirtyWaterCell(speckleCell + 29.7 - sphereSeed)) - 0.5;
                    float speckleRadius = lerp(
                        0.07,
                        0.2,
                        hashDirtyWaterCell(speckleCell + 47.3));
                    float speckles = 1.0 - smoothstep(
                        speckleRadius * 0.55,
                        speckleRadius,
                        length(speckleLocal - speckleCenter));
                    speckles *= step(0.8, speckleSeed);
                    float3 toastedFleck = lerp(
                        float3(0.4, 0.2, 0.06),
                        float3(0.68, 0.42, 0.16),
                        hashDirtyWaterCell(float2(sphereSeed * 91.0, 7.3)));
                    ballColor = lerp(ballColor, toastedFleck, speckles * 0.82);
                    ballColor *= 0.94 + fineTexture * 0.12;

                    float diffuse = 0.42 + 0.58
                        * max(dot(normal, lightDirection), 0.0);
                    float3 halfDirection = normalize(
                        lightDirection + float3(0.0, 0.0, 1.0));
                    float specular = pow(
                        max(dot(normal, halfDirection), 0.0),
                        28.0) * 0.14;
                    float edgeShade = smoothstep(0.35, edgeRadius, radius) * 0.12;
                    ballColor = ballColor * diffuse * (1.0 - edgeShade)
                        + specular * float3(1.0, 0.86, 0.62);
                    float4 ballResult = float4(
                        ballColor,
                        saturate(input.color.a) * coverage);

                    #ifdef UNITY_UI_CLIP_RECT
                    ballResult.a *= UnityGet2DClipping(input.worldPosition.xy, _ClipRect);
                    #endif

                    #ifdef UNITY_UI_ALPHACLIP
                    clip(ballResult.a - 0.001);
                    #endif

                    return ballResult;
                }

                if (_BubbleMode > 2.5)
                {
                    return float4(0.0, 0.0, 0.0, 0.0);
                }

                if (_BubbleMode > 1.5)
                {
                    float2 position = input.uv * 2.0 - 1.0;
                    float radiusSquared = dot(position, position);
                    float core = exp(-radiusSquared * 40.0);
                    float halo = exp(-radiusSquared * 5.0) * 0.42;
                    float horizontalShine = exp(-abs(position.y) * 36.0)
                        * exp(-abs(position.x) * 4.0) * 0.12;
                    float verticalShine = exp(-abs(position.x) * 36.0)
                        * exp(-abs(position.y) * 4.0) * 0.12;
                    float shine = saturate(core + halo + horizontalShine + verticalShine);
                    float3 haloColor = lerp(
                        float3(0.9, 0.9, 0.9),
                        float3(0.2, 1.0, 0.35),
                        saturate(input.color.r));
                    float3 coreColor = lerp(
                        float3(1.0, 1.0, 1.0),
                        float3(0.8, 1.0, 0.75),
                        saturate(input.color.r));
                    float3 specialColor = lerp(
                        haloColor,
                        coreColor,
                        saturate(core * 1.5));
                    float4 specialResult = float4(
                        specialColor,
                        shine * input.color.a);

                    #ifdef UNITY_UI_CLIP_RECT
                    specialResult.a *= UnityGet2DClipping(input.worldPosition.xy, _ClipRect);
                    #endif

                    #ifdef UNITY_UI_ALPHACLIP
                    clip(specialResult.a - 0.001);
                    #endif

                    return specialResult;
                }

                if (_BubbleMode > 0.5)
                {
                    float2 position = input.uv * 2.0 - 1.0;
                    float radiusSquared = dot(position, position);
                    float coverage = 1.0 - smoothstep(
                        1.0 - _BubbleCoverageSoftness,
                        1.0,
                        radiusSquared);
                    float depth = sqrt(max(1.0 - radiusSquared, 0.0));
                    float3 normal = normalize(float3(-position, depth));
                    float3 lightDirection = float3(
                        cos(_BubbleLightAngle) * cos(_BubbleLightElevation),
                        sin(_BubbleLightAngle) * cos(_BubbleLightElevation),
                        sin(_BubbleLightElevation));
                    float diffuse = _BubbleAmbientLight + _BubbleDiffuseLight
                        * max(dot(normal, lightDirection), 0.0);
                    float rimStart = min(
                        lerp(
                            _BubbleRimOuter,
                            _BubbleRimInner,
                            saturate(_BubbleRimWidth / 5.0)),
                        _BubbleRimEdge - 0.001);
                    float rim = smoothstep(rimStart, _BubbleRimEdge, radiusSquared);
                    float3 shadedColor = input.color.rgb
                        * diffuse
                        * lerp(1.0, 1.0 - _BubbleRimDarkening, rim);
                    float4 bubbleResult = float4(
                        shadedColor,
                        saturate(input.color.a * _BubbleOpacity) * coverage);

                    #ifdef UNITY_UI_CLIP_RECT
                    bubbleResult.a *= UnityGet2DClipping(input.worldPosition.xy, _ClipRect);
                    #endif

                    #ifdef UNITY_UI_ALPHACLIP
                    clip(bubbleResult.a - 0.001);
                    #endif

                    return bubbleResult;
                }

                float2 uv = saturate(input.uv);
                float density = getDensity(uv);
                float4 densitySample = tex2D(_MainTex, uv);
                float2 velocity = saturate(
                    densitySample.gb / max(densitySample.r, 0.0001)) * 2.0 - 1.0;
                float velocityLength = length(velocity);
                float2 velocityDirection = velocity / max(velocityLength, 0.0001);

                float4 liquidIds = tex2D(_LiquidTopField, uv);
                float4 leftLiquidIds = tex2D(
                    _LiquidTopField,
                    uv - float2(_FieldTexelSize.x, 0.0));
                float4 rightLiquidIds = tex2D(
                    _LiquidTopField,
                    uv + float2(_FieldTexelSize.x, 0.0));
                float4 downLiquidIds = tex2D(
                    _LiquidTopField,
                    uv - float2(0.0, _FieldTexelSize.y));
                float4 upLiquidIds = tex2D(
                    _LiquidTopField,
                    uv + float2(0.0, _FieldTexelSize.y));
                float firstLiquid = -1.0;
                float firstWeight = -1.0;
                float secondLiquid = -1.0;
                float secondWeight = -1.0;
                considerLiquid(round(liquidIds.r * 255.0), uv, firstLiquid, firstWeight, secondLiquid, secondWeight);
                considerLiquid(round(liquidIds.b * 255.0), uv, firstLiquid, firstWeight, secondLiquid, secondWeight);
                considerLiquid(round(leftLiquidIds.r * 255.0), uv, firstLiquid, firstWeight, secondLiquid, secondWeight);
                considerLiquid(round(leftLiquidIds.b * 255.0), uv, firstLiquid, firstWeight, secondLiquid, secondWeight);
                considerLiquid(round(rightLiquidIds.r * 255.0), uv, firstLiquid, firstWeight, secondLiquid, secondWeight);
                considerLiquid(round(rightLiquidIds.b * 255.0), uv, firstLiquid, firstWeight, secondLiquid, secondWeight);
                considerLiquid(round(downLiquidIds.r * 255.0), uv, firstLiquid, firstWeight, secondLiquid, secondWeight);
                considerLiquid(round(downLiquidIds.b * 255.0), uv, firstLiquid, firstWeight, secondLiquid, secondWeight);
                considerLiquid(round(upLiquidIds.r * 255.0), uv, firstLiquid, firstWeight, secondLiquid, secondWeight);
                considerLiquid(round(upLiquidIds.b * 255.0), uv, firstLiquid, firstWeight, secondLiquid, secondWeight);

                if (firstLiquid < 0.0)
                {
                    firstLiquid = 0.0;
                    secondLiquid = 0.0;
                    firstWeight = 0.0;
                    secondWeight = 0.0;
                }
                else if (secondLiquid < 0.0)
                {
                    secondLiquid = firstLiquid;
                    secondWeight = 0.0;
                }

                float4 liquidColor = getLiquidColor(
                    uv,
                    firstLiquid,
                    secondLiquid,
                    firstWeight,
                    secondWeight);
                float4 materialFlags = getLiquidMaterialFlags(firstLiquid);
                float4 surfaceEffects = getLiquidSurfaceEffects(firstLiquid);

                float leftDensity = getDensity(uv - float2(_FieldTexelSize.x, 0.0));
                float rightDensity = getDensity(uv + float2(_FieldTexelSize.x, 0.0));
                float downDensity = getDensity(uv - float2(0.0, _FieldTexelSize.y));
                float upDensity = getDensity(uv + float2(0.0, _FieldTexelSize.y));
                float2 gradient = float2(rightDensity - leftDensity, upDensity - downDensity);
                float2 pixelLeftUV = uv - float2(1.0 / _TankSize.x, 0.0);
                float2 pixelRightUV = uv + float2(1.0 / _TankSize.x, 0.0);
                float2 pixelDownUV = uv - float2(0.0, 1.0 / _TankSize.y);
                float2 pixelUpUV = uv + float2(0.0, 1.0 / _TankSize.y);
                float pixelLeftDensity = getDensity(pixelLeftUV);
                float pixelRightDensity = getDensity(pixelRightUV);
                float pixelDownDensity = getDensity(pixelDownUV);
                float pixelUpDensity = getDensity(pixelUpUV);
                float densityDerivative = max(
                    max(
                        abs(pixelRightDensity - pixelLeftDensity),
                        abs(pixelUpDensity - pixelDownDensity)) * 0.5,
                    0.0005);
                float insideDistance = max((density - 0.5) / densityDerivative, 0.0);
                float2 edgeNormal = -normalize(gradient + float2(0.000001, 0.000001));
                float domeSlope = saturate(1.0 - insideDistance / 14.0);
                float2 normalXY = edgeNormal * domeSlope;
                float3 normal = normalize(float3(
                    normalXY,
                    sqrt(max(1.0 - dot(normalXY, normalXY), 0.0))));
                float rawMovement = max(getMovementActivity(uv), velocityLength);
                float movement = materialFlags.z > 0.5
                    ? smoothstep(
                        _MercuryMotionStart,
                        min(_MercuryMotionStart + _MercuryMotionRange, 1.0),
                        rawMovement)
                    : 0.0;
                float edge = 1.0 - smoothstep(0.0, 2.0, insideDistance);
                float3 lightDirection = normalize(float3(-0.45, 0.65, 0.8));
                float specular = pow(
                    saturate(dot(normal, lightDirection)),
                    28.0);
                float trailingEdge = saturate(
                    dot(normal.xy, -velocityDirection)) * velocityLength;
                float4 result = float4(
                    liquidColor.rgb,
                    input.color.a * liquidColor.a * step(0.5, density));
                if (surfaceEffects.z > 0.5)
                {
                    result.rgb = float3(1.0, 1.0, 1.0);
                }

                if (materialFlags.x > 0.5)
                {
                    result.rgb = shadeMercury(normal, movement);
                    result.rgb = lerp(
                        result.rgb * 0.62,
                        result.rgb,
                        1.0 - edge * 0.35);
                }
                else
                {
                    if (materialFlags.y > 0.5)
                    {
                        result.rgb = liquidColor.rgb;
                    }
                    else
                    {
                        float diffuse = 0.58 + 0.42
                            * saturate(dot(normal, lightDirection));
                        result.rgb = result.rgb * diffuse + specular * 0.28;
                        result.rgb = lerp(
                            result.rgb * 0.62,
                            result.rgb,
                            1.0 - edge * 0.35);
                        result.rgb = lerp(
                            result.rgb,
                            result.rgb * float3(0.62, 0.78, 0.96),
                            trailingEdge * 0.35);
                    }

                    if (materialFlags.w > 0.5)
                    {
                        float4 flowCoordinates = tex2D(_WaterFlowField, uv);
                        float2 materialUV = flowCoordinates.z > 0.5
                            ? flowCoordinates.xy
                            : uv;
                        materialUV = getLiquidSurfaceCoordinates(
                            materialUV,
                            firstLiquid);
                        float waveHeight = getDirtyWaterWaveHeight(materialUV);
                        float2 waveSlope = float2(ddx(waveHeight), ddy(waveHeight));
                        float3 waveNormal = normalize(float3(
                            normalXY - waveSlope * 34.0,
                            sqrt(max(1.0 - dot(normalXY, normalXY), 0.0))));
                        float diffuse = 0.48 + 0.52
                            * saturate(dot(waveNormal, lightDirection));
                        float waveSpecular = pow(
                            saturate(dot(waveNormal, lightDirection)),
                            36.0);
                        float ridges = pow(
                            saturate(1.0 - abs(waveHeight)),
                            5.0);
                        float baseBrightness = saturate(0.62 + diffuse * 0.42);
                        float waveHighlight = saturate(
                            ridges * 0.3 + waveSpecular * 0.72);
                        float waveBrightness = lerp(
                            baseBrightness,
                            1.0,
                            waveHighlight);
                        result.rgb *= lerp(
                            1.0,
                            waveBrightness,
                            saturate(surfaceEffects.y * _SludgeWaveOpacity));
                        float particles = getDirtyWaterParticleMask(
                            materialUV,
                            _SludgeParticleSize);
                        float particleOpacity = particles
                            * surfaceEffects.x
                            * saturate(_SludgeParticleOpacity);
                        result.rgb = lerp(
                            result.rgb,
                            liquidColor.rgb * 0.58,
                            particleOpacity);
                        if (materialFlags.y > 0.5)
                        {
                            result.rgb = shadeMoldSurface(
                                result.rgb,
                                materialUV,
                                waveHeight);
                        }
                    }
                }

                #ifdef UNITY_UI_CLIP_RECT
                result.a *= UnityGet2DClipping(input.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a - 0.001);
                #endif

                if (_GammaSpaceAlphaBlend > 0.5 && result.a > 0.0001)
                {
                    result.rgb = sRGBToLinearForBlend(result.rgb * result.a)
                        / result.a;
                }

                return result;
            }
            ENDCG
        }
    }
}
