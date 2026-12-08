Shader "RealisticLiquidTransfer/LiquidSurface"
{
    Properties
    {
        [PerRendererData] _MainTex ("Density Field", 2D) = "black" {}
        _OpacityField ("Opacity Field", 2D) = "black" {}
        _LiquidTopField ("Top Liquid Field", 2D) = "black" {}
        _LiquidWeights ("Liquid Weights", 2D) = "black" {}
        _LiquidPalette ("Liquid Palette", 2D) = "white" {}
        _TankSize ("Tank Size", Vector) = (1, 1, 0, 0)
        _FieldTexelSize ("Field Texel Size", Vector) = (0.01, 0.01, 0, 0)
        _AtlasGrid ("Atlas Grid", Vector) = (1, 1, 0, 0)
        _LiquidCount ("Liquid Count", Float) = 1
        _OpacityTransitionWidth ("Opacity Transition Width", Float) = 3
        [HideInInspector] _GammaSpaceAlphaBlend ("Gamma Space Alpha Blend", Float) = 0
        _BubbleMode ("Bubble Mode", Float) = 0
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
        _MercuryEdgeReflection ("Mercury Edge Reflection", Float) = 1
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
            float4 _MainTex_TexelSize;
            float4 _ClipRect;
            float4 _TankSize;
            float4 _FieldTexelSize;
            float4 _AtlasGrid;
            float _LiquidCount;
            float _OpacityTransitionWidth;
            float _GammaSpaceAlphaBlend;
            float _BubbleMode;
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
            float _MercuryEdgeReflection;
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
                float4 firstPalette = getLiquidPalette(firstLiquid, 0.25);
                float4 secondPalette = getLiquidPalette(secondLiquid, 0.25);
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

            float3 getLiquidMaterialFlags(float liquidIndex)
            {
                return getLiquidPalette(liquidIndex, 0.75).rgb;
            }

            float3 shadeMercury(float3 normal, float movement, float edge)
            {
                float3 lightDirection = normalize(float3(-0.45, 0.65, 0.8));
                float reflection = pow(max(dot(normal, lightDirection), 0.0), 14.0);
                float fresnel = pow(1.0 - saturate(normal.z), 3.0);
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
                float edgeReflection = max(fresnel, saturate(edge * 0.68));
                float chromeHighlight = (
                    max(reflection, fresnel * 0.45) * _MercuryReflection
                    + edgeReflection * _MercuryEdgeReflection)
                    * cycleBrightness;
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

            float2 hashMoldCell(float2 value)
            {
                float3 value3 = frac(float3(value.xyx) * float3(0.1031, 0.1030, 0.0973));
                value3 += dot(value3, value3.yzx + 33.33);
                return frac((value3.xx + value3.yz) * value3.zy);
            }

            void getMoldVoronoi(
                float2 uv,
                out float nearestDistance,
                out float secondDistance,
                out float cellVariation)
            {
                float2 position = uv * _TankSize.xy / 52.0;
                float2 cell = floor(position);
                float2 localPosition = frac(position);
                nearestDistance = 10.0;
                secondDistance = 10.0;
                cellVariation = 0.5;

                [unroll]
                for (int y = -1; y <= 1; y++)
                {
                    [unroll]
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 neighbor = cell + float2(x, y);
                        float2 random = hashMoldCell(neighbor);
                        float2 center = float2(x, y) + 0.18 + random * 0.64;
                        float distanceToCenter = length(localPosition - center);
                        if (distanceToCenter < nearestDistance)
                        {
                            secondDistance = nearestDistance;
                            nearestDistance = distanceToCenter;
                            cellVariation = random.y;
                        }
                        else if (distanceToCenter < secondDistance)
                        {
                            secondDistance = distanceToCenter;
                        }
                    }
                }
            }

            float3 shadeMoldLiquid(float2 uv, float moldWeight)
            {
                float nearestDistance;
                float secondDistance;
                float cellVariation;
                getMoldVoronoi(
                    uv,
                    nearestDistance,
                    secondDistance,
                    cellVariation);

                float2 detailCell = floor(uv * _TankSize.xy / 8.0);
                float detailNoise = hashMoldCell(detailCell).x;
                float voronoiBorder = 1.0 - smoothstep(
                    0.025,
                    0.14,
                    secondDistance - nearestDistance);
                float mergeAmount = saturate((moldWeight - 0.25) / 0.9);
                float colonyRadius = lerp(0.28, 0.62, mergeAmount)
                    * lerp(0.9, 1.1, cellVariation);
                float edgeNoise = (detailNoise - 0.5) * 0.08
                    + (voronoiBorder - 0.35) * 0.055
                    + sin(uv.x * _TankSize.x * 0.21
                        + sin(uv.y * _TankSize.y * 0.17)) * 0.025;
                float colonyEdge = nearestDistance - colonyRadius + edgeNoise;
                float colony = 1.0 - smoothstep(-0.025, 0.025, colonyEdge);
                float fuzzyRim = smoothstep(-0.12, -0.02, colonyEdge)
                    * (1.0 - smoothstep(0.025, 0.14, colonyEdge));
                float cellRim = voronoiBorder * colony
                    * (1.0 - smoothstep(0.22, 0.95, moldWeight));
                float3 background = lerp(
                    float3(0.43, 0.17, 0.035),
                    float3(0.58, 0.27, 0.055),
                    saturate(detailNoise * 0.7 + cellVariation * 0.3));
                float3 colonyColor = lerp(
                    float3(0.018, 0.14, 0.16),
                    float3(0.045, 0.32, 0.34),
                    saturate(cellVariation * 0.65 + detailNoise * 0.35));
                float3 color = lerp(background, colonyColor, colony);
                return lerp(
                    color,
                    float3(0.74, 0.69, 0.54),
                    saturate(max(fuzzyRim * 0.9, cellRim * 0.52)));
            }

            float4 shadeMoldDrop(float2 uv, float alpha)
            {
                float2 position = uv * 2.0 - 1.0;
                float radius = length(position);
                float grain = frac(sin(dot(
                    floor(position * 64.0),
                    float2(127.1, 311.7))) * 43758.5453);
                float edgeNoise = sin(position.x * 47.0 + sin(position.y * 53.0)) * 0.025
                    + sin(position.y * 79.0 + position.x * 31.0) * 0.015
                    + (grain - 0.5) * 0.035;
                float edgeRadius = 0.88 + edgeNoise;
                float core = 1.0 - smoothstep(
                    edgeRadius - 0.075,
                    edgeRadius + 0.012,
                    radius);
                float fuzzyHalo = smoothstep(
                    edgeRadius - 0.035,
                    edgeRadius + 0.025,
                    radius)
                    * (1.0 - smoothstep(
                        edgeRadius + 0.06,
                        edgeRadius + 0.34,
                        radius))
                    * lerp(0.2, 0.9, grain);
                float innerRim = 1.0 - smoothstep(
                    0.05,
                    0.2,
                    abs(radius - (edgeRadius - 0.09)));
                float3 coreColor = lerp(
                    float3(0.018, 0.14, 0.16),
                    float3(0.05, 0.34, 0.36),
                    saturate((1.0 - radius) * 0.6 + innerRim * 0.25));
                float outputAlpha = saturate(max(core, fuzzyHalo * 0.78)) * alpha;
                float3 outputColor = lerp(
                    coreColor,
                    float3(0.74, 0.69, 0.54),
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
                if (_BubbleMode > 2.5)
                {
                    float4 moldResult = shadeMoldDrop(input.uv, input.color.a);

                    #ifdef UNITY_UI_CLIP_RECT
                    moldResult.a *= UnityGet2DClipping(input.worldPosition.xy, _ClipRect);
                    #endif

                    #ifdef UNITY_UI_ALPHACLIP
                    clip(moldResult.a - 0.001);
                    #endif

                    return moldResult;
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
                float3 materialFlags = getLiquidMaterialFlags(firstLiquid);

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

                if (materialFlags.y > 0.5)
                {
                    result.rgb = shadeMoldLiquid(uv, firstWeight);
                }
                else if (materialFlags.x > 0.5)
                {
                    result.rgb = shadeMercury(normal, movement, edge);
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
