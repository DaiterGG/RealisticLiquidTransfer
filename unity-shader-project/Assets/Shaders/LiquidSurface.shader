Shader "RealisticLiquidTransfer/LiquidSurface"
{
    Properties
    {
        [PerRendererData] _MainTex ("Liquid Field", 2D) = "black" {}
        _LiquidColorTex ("Liquid Color and Opacity", 2D) = "white" {}
        _LiquidExtraTex ("Liquid Material and Motion", 2D) = "black" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _BubbleMode ("Bubble Mode", Float) = 0
        [HideInInspector] _BubbleOpacity ("Bubble Opacity", Float) = 0.35
        [HideInInspector] _BubbleRimWidth ("Bubble Rim Width", Float) = 2.5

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
            sampler2D _LiquidColorTex;
            sampler2D _LiquidExtraTex;
            float4 _MainTex_TexelSize;
            float4 _Color;
            float4 _ClipRect;
            float _BubbleMode;
            float _BubbleOpacity;
            float _BubbleRimWidth;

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
                output.color = input.color * _Color;
                return output;
            }

            float GetDensity(float2 uv)
            {
                return saturate(tex2D(_MainTex, uv).r);
            }

            float2 GetVelocity(float2 uv)
            {
                float4 field = tex2D(_MainTex, uv);
                if (field.r <= 0.0001)
                {
                    return 0.0;
                }

                return field.gb * 2.0 - 1.0;
            }

            float GetMovementSample(float2 uv)
            {
                return saturate(tex2D(_LiquidExtraTex, uv).g);
            }

            float GetMovementActivity(float2 uv)
            {
                float2 texel = _MainTex_TexelSize.xy;
                float activity = 4.0 * GetMovementSample(uv);
                activity += 2.0 * GetMovementSample(uv + float2(texel.x, 0.0));
                activity += 2.0 * GetMovementSample(uv - float2(texel.x, 0.0));
                activity += 2.0 * GetMovementSample(uv + float2(0.0, texel.y));
                activity += 2.0 * GetMovementSample(uv - float2(0.0, texel.y));
                activity += GetMovementSample(uv + texel);
                activity += GetMovementSample(uv + float2(texel.x, -texel.y));
                activity += GetMovementSample(uv + float2(-texel.x, texel.y));
                activity += GetMovementSample(uv - texel);
                return saturate(activity / 16.0);
            }

            float3 ShadeMercury(float3 normal, float movement, float edge)
            {
                const float motionStart = 0.0;
                const float motionRange = 0.7;
                const float reflectionStrength = 0.0;
                const float edgeReflectionStrength = 1.0;
                const float blackLevel = 1.324608;
                const float whiteLevel = 0.806284;
                const float cycleCount = 2.0;
                const float cycleStrength = 0.240838;
                const float cycleShape = 0.732331;

                movement = smoothstep(
                    motionStart,
                    min(motionStart + motionRange, 1.0),
                    movement);
                float3 lightDirection = normalize(float3(-0.45, 0.65, 0.8));
                float reflection = pow(max(dot(normal, lightDirection), 0.0), 14.0);
                float fresnel = pow(1.0 - saturate(normal.z), 3.0);
                float cyclePhase = frac(movement * cycleCount);
                float rawCycleBrightness = 0.5 + 0.5 * cos(cyclePhase * 6.2831853);
                float shapedCycleBrightness = pow(
                    saturate(rawCycleBrightness),
                    max(cycleShape, 0.01));
                float cycleBrightness = lerp(1.0, shapedCycleBrightness, cycleStrength);
                float3 blackColor = float3(0.0, 0.0, 0.0) * blackLevel;
                float3 whiteColor = float3(1.0, 1.0, 1.0) * whiteLevel;
                float3 chrome = lerp(blackColor, whiteColor, cycleBrightness);
                float edgeReflection = max(fresnel, saturate(edge * 0.68));
                float chromeHighlight = (
                    max(reflection, fresnel * 0.45) * reflectionStrength
                    + edgeReflection * edgeReflectionStrength
                ) * cycleBrightness;
                return lerp(chrome, whiteColor, chromeHighlight);
            }

            float4 RenderBubble(v2f input)
            {
                float2 position = input.uv * 2.0 - 1.0;
                float radiusSquared = dot(position, position);
                float coverage = 1.0 - smoothstep(0.72, 1.0, radiusSquared);
                float depth = sqrt(max(1.0 - radiusSquared, 0.0));
                float3 normal = normalize(float3(-position, depth));
                float3 lightDirection = normalize(float3(-0.45, -0.65, 0.8));
                float diffuse = 0.3 + 0.7 * max(dot(normal, lightDirection), 0.0);
                float rimStart = lerp(
                    0.94,
                    0.2,
                    saturate(_BubbleRimWidth / 5.0));
                float rim = smoothstep(rimStart, 0.96, radiusSquared);
                float3 shadedColor = input.color.rgb
                    * diffuse
                    * lerp(1.0, 0.55, rim);
                return float4(
                    shadedColor,
                    saturate(input.color.a * _BubbleOpacity) * coverage);
            }

            float4 frag(v2f input) : SV_Target
            {
                float4 color;
                if (_BubbleMode > 0.5)
                {
                    color = RenderBubble(input);
                }
                else
                {
                    float2 uv = saturate(input.uv);
                    float density = GetDensity(uv);
                    float4 liquidColor = tex2D(_LiquidColorTex, uv);
                    float2 velocity = GetVelocity(uv);
                    float velocityLength = length(velocity);
                    float2 velocityDirection = velocity / max(velocityLength, 0.0001);

                    float leftDensity = GetDensity(uv - float2(_MainTex_TexelSize.x, 0.0));
                    float rightDensity = GetDensity(uv + float2(_MainTex_TexelSize.x, 0.0));
                    float downDensity = GetDensity(uv - float2(0.0, _MainTex_TexelSize.y));
                    float upDensity = GetDensity(uv + float2(0.0, _MainTex_TexelSize.y));
                    float2 gradient = float2(rightDensity - leftDensity, upDensity - downDensity);
                    float2 screenDx = ddx(input.uv);
                    float2 screenDy = ddy(input.uv);
                    float densityDerivative = max(
                        max(
                            abs(GetDensity(uv + screenDx) - GetDensity(uv - screenDx)),
                            abs(GetDensity(uv + screenDy) - GetDensity(uv - screenDy))) * 0.5,
                        0.0005);
                    float insideDistance = max((density - 0.5) / densityDerivative, 0.0);
                    float2 edgeNormal = -normalize(gradient + float2(0.000001, 0.000001));
                    float2 normalXY = edgeNormal * saturate(1.0 - insideDistance / 14.0);
                    float3 normal = normalize(float3(
                        normalXY,
                        sqrt(max(1.0 - dot(normalXY, normalXY), 0.0))));
                    float edge = 1.0 - smoothstep(0.0, 2.0, insideDistance);
                    float3 lightDirection = normalize(float3(-0.45, 0.65, 0.8));
                    float specular = pow(saturate(dot(normal, lightDirection)), 28.0);
                    float trailingEdge = saturate(dot(normal.xy, -velocityDirection))
                        * velocityLength;
                    float rawMovement = max(
                        GetMovementActivity(uv),
                        tex2D(_LiquidExtraTex, uv).g);
                    float3 diffuseColor = liquidColor.rgb
                        * (0.58 + 0.42 * saturate(dot(normal, lightDirection)))
                        + specular * 0.28;
                    diffuseColor = lerp(
                        diffuseColor * 0.62,
                        diffuseColor,
                        1.0 - edge * 0.35);
                    diffuseColor = lerp(
                        diffuseColor,
                        diffuseColor * float3(0.62, 0.78, 0.96),
                        trailingEdge * 0.35);
                    float3 mercuryColor = ShadeMercury(
                        normal,
                        rawMovement,
                        edge);
                    float3 finalColor = lerp(
                        diffuseColor,
                        mercuryColor,
                        saturate(tex2D(_LiquidExtraTex, uv).r));
                    color = float4(
                        finalColor,
                        input.color.a
                            * liquidColor.a
                            * step(0.5, density));
                }

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(input.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
