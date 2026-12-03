
extern Image densityField;
extern Image colorField;
extern Image opacityField;
extern Image materialField;

extern vec2 tankOrigin;
extern vec2 tankSize;
extern vec2 fieldTexelSize;
extern number borderOpacityInfluence;

extern number mercuryMotionStart;
extern number mercuryMotionRange;
extern number mercuryReflection;
extern number mercuryEdgeReflection;
extern number mercuryBlackLevel;
extern number mercuryWhiteLevel;
extern number mercuryBlackR;
extern number mercuryBlackG;
extern number mercuryBlackB;
extern number mercuryWhiteR;
extern number mercuryWhiteG;
extern number mercuryWhiteB;
extern number mercuryCycleCount;
extern number mercuryCycleStrength;
extern number mercuryCycleShape;

extern number neighborAlphaInfluence;
extern number colorLeakInfluence;
extern number alphaFalloffExponent;
extern number colorFalloffExponent;

extern number bubbleMode;
extern vec2 bubbleCenter;
extern number bubbleRadius;
extern vec3 bubbleColor;
extern number bubbleOpacity;
extern number bubbleRimWidth;


// ------------------------------------------------------------
// BUBBLE
// ------------------------------------------------------------

vec4 renderBubble(vec4 vertexColor, vec2 screenCoords)
{
    vec2 position = (screenCoords - bubbleCenter)
        / max(bubbleRadius, 0.5);

    number radiusSquared = dot(position, position);

    number coverage = 1.0 - smoothstep(
        0.72,
        1.0,
        radiusSquared
    );

    number depth = sqrt(max(1.0 - radiusSquared, 0.0));

    vec3 normal = normalize(vec3(-position, depth));

    vec3 lightDirection = normalize(
        vec3(-0.45, -0.65, 0.8)
    );

    number diffuse = 0.3 + 0.7
        * max(dot(normal, lightDirection), 0.0);

    number rimStart = mix(
        0.94,
        0.2,
        clamp(bubbleRimWidth / 5.0, 0.0, 1.0)
    );

    number rim = smoothstep(
        rimStart,
        0.96,
        radiusSquared
    );

    vec3 shadedColor = bubbleColor
        * diffuse
        * mix(1.0, 0.55, rim);

    return vec4(
        shadedColor,
        clamp(vertexColor.a * bubbleOpacity, 0.0, 1.0)
            * coverage
    );
}


// ------------------------------------------------------------
// DENSITY
// ------------------------------------------------------------

number getDensity(vec2 uv)
{
    return clamp(
        Texel(densityField, uv).r,
        0.0,
        1.0
    );
}


// ------------------------------------------------------------
// LIQUID COLOR
// ------------------------------------------------------------

vec3 getWeightedColor(vec2 uv)
{
    vec4 weightedColor = Texel(colorField, uv);
    number colorWeight = mix(
        Texel(densityField, uv).r,
        Texel(opacityField, uv).r,
        clamp(borderOpacityInfluence, 0.0, 1.0)
    );
    return weightedColor.rgb / max(colorWeight, 0.0001);
}


vec4 getLiquidColor(vec2 uv)
{
    vec3 selectedColor = getWeightedColor(uv);
    number selectedOpacity = clamp(
        Texel(opacityField, uv).r
            / max(Texel(densityField, uv).r, 0.0001),
        0.0,
        1.0
    );

    vec3 leftColor = getWeightedColor(uv - vec2(fieldTexelSize.x, 0.0));
    vec3 rightColor = getWeightedColor(uv + vec2(fieldTexelSize.x, 0.0));
    vec3 downColor = getWeightedColor(uv - vec2(0.0, fieldTexelSize.y));
    vec3 upColor = getWeightedColor(uv + vec2(0.0, fieldTexelSize.y));
    vec3 neighborColor = (
        leftColor
        + rightColor
        + downColor
        + upColor
    ) * 0.25;
    number neighborOpacity = (
        Texel(opacityField, uv - vec2(fieldTexelSize.x, 0.0)).r
            / max(Texel(densityField, uv - vec2(fieldTexelSize.x, 0.0)).r, 0.0001)
        + Texel(opacityField, uv + vec2(fieldTexelSize.x, 0.0)).r
            / max(Texel(densityField, uv + vec2(fieldTexelSize.x, 0.0)).r, 0.0001)
        + Texel(opacityField, uv - vec2(0.0, fieldTexelSize.y)).r
            / max(Texel(densityField, uv - vec2(0.0, fieldTexelSize.y)).r, 0.0001)
        + Texel(opacityField, uv + vec2(0.0, fieldTexelSize.y)).r
            / max(Texel(densityField, uv + vec2(0.0, fieldTexelSize.y)).r, 0.0001)
    ) * 0.25;
    number borderDistance = clamp(length(selectedColor - neighborColor), 0.0, 1.0);

    number alphaFalloff = exp(
        -clamp(alphaFalloffExponent, 0.0, 20.0)
            * borderDistance
    );

    number alphaReduction = max(
        selectedOpacity - neighborOpacity,
        0.0
    )
        * clamp(neighborAlphaInfluence, 0.0, 5.0)
        * alphaFalloff;

    selectedOpacity -= alphaReduction;

    number transparencyGap = max(
        selectedOpacity + alphaReduction - neighborOpacity,
        0.0
    );

    number colorFalloff = exp(
        -clamp(colorFalloffExponent, 0.0, 20.0)
            * borderDistance
    );

    number colorLeak = clamp(
        transparencyGap
            * clamp(neighborAlphaInfluence, 0.0, 5.0)
            * clamp(colorLeakInfluence, 0.0, 5.0)
            * 0.25
            * colorFalloff,
        0.0,
        1.0
    );

    selectedColor = mix(
        selectedColor,
        neighborColor,
        colorLeak
    );

    return vec4(
        selectedColor,
        clamp(selectedOpacity, 0.0, 1.0)
    );
}


// ------------------------------------------------------------
// MATERIAL WEIGHTS
// ------------------------------------------------------------

vec3 getLiquidMaterialFlags(vec2 uv)
{
    vec4 materialWeights = Texel(materialField, uv);
    return materialWeights.rgb / max(materialWeights.a, 0.0001);
}


// ------------------------------------------------------------
// CHROME / MERCURY
// ------------------------------------------------------------

vec3 shadeMercury(
    vec3 normal,
    number movement,
    number edge
)
{
    vec3 lightDirection = normalize(vec3(-0.45, 0.65, 0.8));
    number reflection = pow(
        max(dot(normal, lightDirection), 0.0),
        14.0
    );
    number fresnel = pow(1.0 - clamp(normal.z, 0.0, 1.0), 3.0);
    number cyclePhase = fract(movement * mercuryCycleCount);
    number rawCycleBrightness = 0.5
        + 0.5 * cos(cyclePhase * 6.2831853);
    number shapedCycleBrightness = pow(
        clamp(rawCycleBrightness, 0.0, 1.0),
        max(mercuryCycleShape, 0.01)
    );
    number cycleBrightness = mix(
        1.0,
        shapedCycleBrightness,
        clamp(mercuryCycleStrength, 0.0, 1.0)
    );
    vec3 blackColor = vec3(mercuryBlackR, mercuryBlackG, mercuryBlackB)
        * mercuryBlackLevel;
    vec3 whiteColor = vec3(mercuryWhiteR, mercuryWhiteG, mercuryWhiteB)
        * mercuryWhiteLevel;
    vec3 chrome = mix(
        blackColor,
        whiteColor,
        cycleBrightness
    );
    number edgeReflection = max(fresnel, clamp(edge * 0.68, 0.0, 1.0));
    number chromeHighlight = (
        max(reflection, fresnel * 0.45) * mercuryReflection
            + edgeReflection * mercuryEdgeReflection
    ) * cycleBrightness;
    return mix(chrome, whiteColor, chromeHighlight);
}


number getMovementSample(vec2 uv)
{
    vec4 field = Texel(densityField, uv);
    return clamp(field.a / max(field.r, 0.0001), 0.0, 1.0);
}


number getMovementActivity(vec2 uv)
{
    vec2 texel = fieldTexelSize;
    number activity = 4.0 * getMovementSample(uv);
    activity += 2.0 * getMovementSample(uv + vec2(texel.x, 0.0));
    activity += 2.0 * getMovementSample(uv - vec2(texel.x, 0.0));
    activity += 2.0 * getMovementSample(uv + vec2(0.0, texel.y));
    activity += 2.0 * getMovementSample(uv - vec2(0.0, texel.y));
    activity += getMovementSample(uv + texel);
    activity += getMovementSample(uv + vec2(texel.x, -texel.y));
    activity += getMovementSample(uv + vec2(-texel.x, texel.y));
    activity += getMovementSample(uv - texel);

    return clamp(activity / 16.0, 0.0, 1.0);
}


vec4 effect(
    vec4 vertexColor,
    Image texture,
    vec2 textureCoords,
    vec2 screenCoords
)
{
    if (bubbleMode > 0.5)
        return renderBubble(vertexColor, screenCoords);

    vec2 uv = clamp(
        (screenCoords - tankOrigin) / tankSize,
        0.0,
        1.0
    );
    number density = getDensity(uv);
    vec4 densitySample = Texel(densityField, uv);
    vec2 velocity = clamp(
        densitySample.gb / max(densitySample.r, 0.0001),
        0.0,
        1.0
    ) * 2.0 - 1.0;
    number velocityLength = length(velocity);
    vec2 velocityDirection = velocity
        / max(velocityLength, 0.0001);

    vec4 liquidColor = getLiquidColor(uv);
    vec3 materialFlags = getLiquidMaterialFlags(uv);

    number leftDensity = getDensity(uv - vec2(fieldTexelSize.x, 0.0));
    number rightDensity = getDensity(uv + vec2(fieldTexelSize.x, 0.0));
    number downDensity = getDensity(uv - vec2(0.0, fieldTexelSize.y));
    number upDensity = getDensity(uv + vec2(0.0, fieldTexelSize.y));
    vec2 gradient = vec2(
        rightDensity - leftDensity,
        upDensity - downDensity
    );
    vec2 pixelLeftUV = uv - vec2(1.0 / tankSize.x, 0.0);
    vec2 pixelRightUV = uv + vec2(1.0 / tankSize.x, 0.0);
    vec2 pixelDownUV = uv - vec2(0.0, 1.0 / tankSize.y);
    vec2 pixelUpUV = uv + vec2(0.0, 1.0 / tankSize.y);
    number pixelLeftDensity = getDensity(pixelLeftUV);
    number pixelRightDensity = getDensity(pixelRightUV);
    number pixelDownDensity = getDensity(pixelDownUV);
    number pixelUpDensity = getDensity(pixelUpUV);
    number densityDerivative = max(
        max(
            abs(pixelRightDensity - pixelLeftDensity),
            abs(pixelUpDensity - pixelDownDensity)
        ) * 0.5,
        0.0005
    );
    number insideDistance = max(
        (density - 0.5) / densityDerivative,
        0.0
    );
    vec2 edgeNormal = -normalize(gradient + vec2(0.000001));
    number domeSlope = clamp(1.0 - insideDistance / 14.0, 0.0, 1.0);
    vec2 normalXY = edgeNormal * domeSlope;
    vec3 normal = normalize(vec3(
        normalXY,
        sqrt(max(1.0 - dot(normalXY, normalXY), 0.0))
    ));
    number rawMovement = max(
            getMovementActivity(uv),
            velocityLength
        );
    number movement = materialFlags.z > 0.5
            ? smoothstep(
                mercuryMotionStart,
                min(mercuryMotionStart + mercuryMotionRange, 1.0),
                rawMovement
            )
        : 0.0;
    number edge = 1.0 - smoothstep(
        0.0,
        2.0,
        insideDistance
    );
    number specular = pow(
        clamp(dot(normal, normalize(vec3(-0.45, 0.65, 0.8))), 0.0, 1.0),
        28.0
    );
    number trailingEdge = clamp(
        dot(normal.xy, -velocityDirection),
        0.0,
        1.0
    ) * velocityLength;
    vec4 result = vec4(
        liquidColor.rgb,
        vertexColor.a * liquidColor.a * step(0.5, density)
    );

    if (materialFlags.y > 0.5)
    {
        result.rgb = liquidColor.rgb;
    }
    else if (materialFlags.x > 0.5)
    {
        result.rgb = shadeMercury(
            normal,
            movement,
            edge
        );
    }
    else
    {
        number diffuse = 0.58 + 0.42
            * clamp(dot(normal, normalize(vec3(-0.45, 0.65, 0.8))), 0.0, 1.0);
        result.rgb = result.rgb * diffuse + specular * 0.28;
        result.rgb = mix(
            result.rgb * 0.62,
            result.rgb,
            1.0 - edge * 0.35
        );
        result.rgb = mix(
            result.rgb,
            result.rgb * vec3(0.62, 0.78, 0.96),
            trailingEdge * 0.35
        );
    }

    return result;
}