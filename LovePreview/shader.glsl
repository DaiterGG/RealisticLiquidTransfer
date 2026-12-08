
extern Image densityField;
extern Image opacityField;
extern Image liquidTopField;
extern Image liquidWeights;
extern Image liquidPalette;

extern vec2 tankOrigin;
extern vec2 tankSize;
extern vec2 fieldTexelSize;
extern vec2 atlasGrid;
extern number liquidCount;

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
extern number bubbleCoverageSoftness;
extern number bubbleLightAngle;
extern number bubbleLightElevation;
extern number bubbleAmbientLight;
extern number bubbleDiffuseLight;
extern number bubbleRimOuter;
extern number bubbleRimInner;
extern number bubbleRimEdge;
extern number bubbleRimDarkening;

// ------------------------------------------------------------
// BUBBLE
// ------------------------------------------------------------

vec4 renderBubble(vec4 vertexColor, vec2 screenCoords)
{
    vec2 position = (screenCoords - bubbleCenter)
        / max(bubbleRadius, 0.5);

    number radiusSquared = dot(position, position);

    number coverage = 1.0 - smoothstep(
        1.0 - bubbleCoverageSoftness,
        1.0,
        radiusSquared
    );

    number depth = sqrt(max(1.0 - radiusSquared, 0.0));

    vec3 normal = normalize(vec3(-position, depth));

    vec3 lightDirection = vec3(
        cos(bubbleLightAngle) * cos(bubbleLightElevation),
        sin(bubbleLightAngle) * cos(bubbleLightElevation),
        sin(bubbleLightElevation)
    );

    number diffuse = bubbleAmbientLight + bubbleDiffuseLight
        * max(dot(normal, lightDirection), 0.0);

    number rimStart = min(
        mix(
            bubbleRimOuter,
            bubbleRimInner,
            clamp(bubbleRimWidth / 5.0, 0.0, 1.0)
        ),
        bubbleRimEdge - 0.001
    );

    number rim = smoothstep(
        rimStart,
        bubbleRimEdge,
        radiusSquared
    );

    vec3 shadedColor = bubbleColor
        * diffuse
        * mix(1.0, 1.0 - bubbleRimDarkening, rim);

    return vec4(
        shadedColor,
        clamp(vertexColor.a * bubbleOpacity, 0.0, 1.0)
            * coverage
    );
}


// ------------------------------------------------------------
// DENSITY
// ------------------------------------------------------------

number getFieldDensity(vec2 uv)
{
    return clamp(
        Texel(densityField, uv).r,
        0.0,
        1.0
    );
}

number getDensity(vec2 uv)
{
    return getFieldDensity(uv);
}

number getSurfaceDensity(vec2 uv)
{
    vec2 texel = fieldTexelSize;
    number center = getDensity(uv);
    number left = getDensity(uv - vec2(texel.x, 0.0));
    number right = getDensity(uv + vec2(texel.x, 0.0));
    number down = getDensity(uv - vec2(0.0, texel.y));
    number up = getDensity(uv + vec2(0.0, texel.y));
    number northEast = getDensity(uv + texel);
    number southWest = getDensity(uv - texel);
    number southEast = getDensity(uv + vec2(texel.x, -texel.y));
    number northWest = getDensity(uv + vec2(-texel.x, texel.y));
    number diagonal = northEast + southWest + southEast + northWest;

    number density = center * 0.25
        + (left + right + down + up) * 0.125
        + diagonal * 0.0625;
    number neighborPeak = max(
        max(max(left, right), max(down, up)),
        max(max(northEast, southWest), max(southEast, northWest))
    );
    return clamp(max(density, neighborPeak * 0.72), 0.0, 1.0);
}


// ------------------------------------------------------------
// LIQUID COLOR
// ------------------------------------------------------------

number getLiquidWeight(number liquidIndex, vec2 fieldUV)
{
    number tileIndex = floor(liquidIndex / 3.0);
    number channel = liquidIndex - tileIndex * 3.0;
    number tileX = mod(tileIndex, atlasGrid.x);
    number tileY = floor(tileIndex / atlasGrid.x);
    vec2 localUV = clamp(
        fieldUV,
        fieldTexelSize * 0.5,
        vec2(1.0) - fieldTexelSize * 0.5
    );
    vec2 atlasUV = (vec2(tileX, tileY) + localUV) / atlasGrid;
    vec4 packedWeights = Texel(liquidWeights, atlasUV);

    if (channel < 0.5)
        return packedWeights.r;
    if (channel < 1.5)
        return packedWeights.g;
    return packedWeights.b;
}

void considerLiquid(
    number liquidIndex,
    vec2 uv,
    inout number firstLiquid,
    inout number firstWeight,
    inout number secondLiquid,
    inout number secondWeight
)
{
    if (liquidIndex == firstLiquid || liquidIndex == secondLiquid)
        return;

    number weight = getLiquidWeight(liquidIndex, uv);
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


vec4 getLiquidPalette(number liquidIndex, number row)
{
    return Texel(
        liquidPalette,
        vec2((liquidIndex + 0.5) / max(liquidCount, 1.0), row)
    );
}

vec4 getLiquidColor(
    vec2 uv,
    number firstLiquid,
    number secondLiquid,
    number firstWeight,
    number secondWeight
)
{
    vec4 firstPalette = getLiquidPalette(firstLiquid, 0.25);
    vec4 secondPalette = getLiquidPalette(secondLiquid, 0.25);
    number combinedOpacity = clamp(
        Texel(opacityField, uv).r
            / max(Texel(densityField, uv).r, 0.0001),
        0.0,
        1.0
    );
    number borderDistance = clamp(
        (firstWeight - secondWeight)
            / max(firstWeight + secondWeight, 0.0001),
        0.0,
        1.0
    );

    number alphaFalloff = exp(
        -clamp(alphaFalloffExponent, 0.0, 20.0)
            * borderDistance
    );

    number alphaReduction = max(
        firstPalette.a - combinedOpacity,
        0.0
    )
        * clamp(neighborAlphaInfluence, 0.0, 5.0)
        * alphaFalloff;

    number selectedOpacity = firstPalette.a - alphaReduction;

    number transparencyGap = max(
        firstPalette.a - secondPalette.a,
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
            * secondWeight / max(firstWeight + secondWeight, 0.0001)
            * colorFalloff,
        0.0,
        1.0
    );

    vec3 selectedColor = mix(firstPalette.rgb, secondPalette.rgb, colorLeak);

    return vec4(
        selectedColor,
        clamp(selectedOpacity, 0.0, 1.0)
    );
}


// ------------------------------------------------------------
// MATERIAL WEIGHTS
// ------------------------------------------------------------

vec3 getLiquidMaterialFlags(number liquidIndex)
{
    return getLiquidPalette(liquidIndex, 0.75).rgb;
}


// ------------------------------------------------------------
// CHROME / MERCURY
// ------------------------------------------------------------

vec3 shadeMercury(
    vec3 normal,
    number movement,
    number edge,
    number density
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
    cycleBrightness = max(cycleBrightness, density * 0.4);
    vec3 blackColor = vec3(mercuryBlackR, mercuryBlackG, mercuryBlackB)
        * mercuryBlackLevel;
    vec3 whiteColor = vec3(mercuryWhiteR, mercuryWhiteG, mercuryWhiteB)
        * mercuryWhiteLevel;
    vec3 chrome = mix(
        blackColor,
        whiteColor,
        cycleBrightness
    );
    number densityBlackness = smoothstep(0.35, 0.85, density) * 0.45;
    chrome = mix(chrome, blackColor, densityBlackness);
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
    number density = getSurfaceDensity(uv);
    vec4 densitySample = Texel(densityField, uv);
    vec2 velocity = clamp(
        densitySample.gb / max(densitySample.r, 0.0001),
        0.0,
        1.0
    ) * 2.0 - 1.0;
    number velocityLength = length(velocity);
    vec2 velocityDirection = velocity
        / max(velocityLength, 0.0001);

    vec4 liquidIds = Texel(liquidTopField, uv);
    vec4 leftLiquidIds = Texel(
        liquidTopField,
        uv - vec2(fieldTexelSize.x, 0.0)
    );
    vec4 rightLiquidIds = Texel(
        liquidTopField,
        uv + vec2(fieldTexelSize.x, 0.0)
    );
    vec4 downLiquidIds = Texel(
        liquidTopField,
        uv - vec2(0.0, fieldTexelSize.y)
    );
    vec4 upLiquidIds = Texel(
        liquidTopField,
        uv + vec2(0.0, fieldTexelSize.y)
    );
    number firstLiquid = -1.0;
    number firstWeight = -1.0;
    number secondLiquid = -1.0;
    number secondWeight = -1.0;
    considerLiquid(
        liquidIds.r, uv,
        firstLiquid, firstWeight, secondLiquid, secondWeight
    );
    considerLiquid(
        liquidIds.b, uv,
        firstLiquid, firstWeight, secondLiquid, secondWeight
    );
    considerLiquid(
        leftLiquidIds.r, uv,
        firstLiquid, firstWeight, secondLiquid, secondWeight
    );
    considerLiquid(
        leftLiquidIds.b, uv,
        firstLiquid, firstWeight, secondLiquid, secondWeight
    );
    considerLiquid(
        rightLiquidIds.r, uv,
        firstLiquid, firstWeight, secondLiquid, secondWeight
    );
    considerLiquid(
        rightLiquidIds.b, uv,
        firstLiquid, firstWeight, secondLiquid, secondWeight
    );
    considerLiquid(
        downLiquidIds.r, uv,
        firstLiquid, firstWeight, secondLiquid, secondWeight
    );
    considerLiquid(
        downLiquidIds.b, uv,
        firstLiquid, firstWeight, secondLiquid, secondWeight
    );
    considerLiquid(
        upLiquidIds.r, uv,
        firstLiquid, firstWeight, secondLiquid, secondWeight
    );
    considerLiquid(
        upLiquidIds.b, uv,
        firstLiquid, firstWeight, secondLiquid, secondWeight
    );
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
    vec4 liquidColor = getLiquidColor(
        uv,
        firstLiquid,
        secondLiquid,
        firstWeight,
        secondWeight
    );
    vec3 materialFlags = getLiquidMaterialFlags(firstLiquid);
    number leftDensity = getSurfaceDensity(uv - vec2(fieldTexelSize.x, 0.0));
    number rightDensity = getSurfaceDensity(uv + vec2(fieldTexelSize.x, 0.0));
    number downDensity = getSurfaceDensity(uv - vec2(0.0, fieldTexelSize.y));
    number upDensity = getSurfaceDensity(uv + vec2(0.0, fieldTexelSize.y));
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
        vertexColor.a * liquidColor.a * smoothstep(0.42, 0.58, density)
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
            edge,
            density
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