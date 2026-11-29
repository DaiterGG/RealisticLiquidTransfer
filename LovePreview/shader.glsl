
extern Image densityField;
extern Image colorField;
extern Image opacityField;
extern Image lightTexture;
extern Image mediumTexture;
extern Image heavyTexture;

extern vec2 tankOrigin;
extern vec2 tankSize;
extern vec2 fieldTexelSize;

extern vec3 lightColor;
extern vec3 mediumColor;
extern vec3 heavyColor;

extern number lightMaterial;
extern number mediumMaterial;
extern number heavyMaterial;

extern number lightTextureEnabled;
extern number mediumTextureEnabled;
extern number heavyTextureEnabled;

extern number lightUnlit;
extern number mediumUnlit;
extern number heavyUnlit;

extern number lightVelocityDriven;
extern number mediumVelocityDriven;
extern number heavyVelocityDriven;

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

extern number lightOpacity;
extern number mediumOpacity;
extern number heavyOpacity;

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

vec4 getLiquidColor(vec2 uv)
{
    vec3 groupWeights = Texel(colorField, uv).rgb;

    vec3 selectedColor = lightColor;
    vec3 secondColor = mediumColor;

    number selectedOpacity = lightOpacity;
    number secondOpacity = mediumOpacity;

    number selectedGroupWeight = groupWeights.r;
    number secondGroupWeight = max(
        groupWeights.g,
        groupWeights.b
    );

    if (groupWeights.g > groupWeights.r
        && groupWeights.g >= groupWeights.b)
    {
        selectedColor = mediumColor;

        secondColor = groupWeights.r >= groupWeights.b
            ? lightColor
            : heavyColor;

        selectedOpacity = mediumOpacity;

        secondOpacity = groupWeights.r >= groupWeights.b
            ? lightOpacity
            : heavyOpacity;

        selectedGroupWeight = groupWeights.g;

        secondGroupWeight = max(
            groupWeights.r,
            groupWeights.b
        );
    }
    else if (groupWeights.b > groupWeights.r
        && groupWeights.b > groupWeights.g)
    {
        selectedColor = heavyColor;

        secondColor = groupWeights.r >= groupWeights.g
            ? lightColor
            : mediumColor;

        selectedOpacity = heavyOpacity;

        secondOpacity = groupWeights.r >= groupWeights.g
            ? lightOpacity
            : mediumOpacity;

        selectedGroupWeight = groupWeights.b;

        secondGroupWeight = max(
            groupWeights.r,
            groupWeights.g
        );
    }
    else
    {
        secondColor = groupWeights.g >= groupWeights.b
            ? mediumColor
            : heavyColor;

        secondOpacity = groupWeights.g >= groupWeights.b
            ? mediumOpacity
            : heavyOpacity;
    }

    number combinedOpacity = clamp(
        Texel(opacityField, uv).r
            / max(Texel(densityField, uv).r, 0.0001),
        0.0,
        1.0
    );

    number borderDistance = clamp(
        (selectedGroupWeight - secondGroupWeight)
            / max(
                selectedGroupWeight + secondGroupWeight,
                0.0001
            ),
        0.0,
        1.0
    );

    number alphaFalloff = exp(
        -clamp(alphaFalloffExponent, 0.0, 20.0)
            * borderDistance
    );

    number alphaReduction = max(
        selectedOpacity - combinedOpacity,
        0.0
    )
        * clamp(neighborAlphaInfluence, 0.0, 5.0)
        * alphaFalloff;

    selectedOpacity -= alphaReduction;

    number transparencyGap = max(
        selectedOpacity + alphaReduction - secondOpacity,
        0.0
    );

    number neighborShare = secondGroupWeight
        / max(
            selectedGroupWeight + secondGroupWeight,
            0.0001
        );

    number colorFalloff = exp(
        -clamp(colorFalloffExponent, 0.0, 20.0)
            * borderDistance
    );

    number colorLeak = clamp(
        transparencyGap
            * clamp(neighborAlphaInfluence, 0.0, 5.0)
            * clamp(colorLeakInfluence, 0.0, 5.0)
            * neighborShare
            * colorFalloff,
        0.0,
        1.0
    );

    selectedColor = mix(
        selectedColor,
        secondColor,
        colorLeak
    );

    return vec4(
        selectedColor,
        clamp(selectedOpacity, 0.0, 1.0)
    );
}


// ------------------------------------------------------------
// MATERIAL GROUPS
// ------------------------------------------------------------

number getLiquidGroup(vec2 uv)
{
    vec3 groupWeights = Texel(colorField, uv).rgb;

    if (groupWeights.g > groupWeights.r
        && groupWeights.g >= groupWeights.b)
    {
        return 1.0;
    }

    if (groupWeights.b > groupWeights.r
        && groupWeights.b > groupWeights.g)
    {
        return 2.0;
    }

    return 0.0;
}


number getLiquidMaterial(number group)
{
    if (group > 1.5)
        return heavyMaterial;

    if (group > 0.5)
        return mediumMaterial;

    return lightMaterial;
}


number getLiquidTextureEnabled(number group)
{
    if (group > 1.5)
        return heavyTextureEnabled;

    if (group > 0.5)
        return mediumTextureEnabled;

    return lightTextureEnabled;
}


number getLiquidUnlit(number group)
{
    if (group > 1.5)
        return heavyUnlit;

    if (group > 0.5)
        return mediumUnlit;

    return lightUnlit;
}

number getLiquidVelocityDriven(number group)
{
    if (group > 1.5)
        return heavyVelocityDriven;

    if (group > 0.5)
        return mediumVelocityDriven;

    return lightVelocityDriven;
}


vec3 sampleLiquidTexture(number group, vec2 textureUV)
{
    if (group > 1.5)
        return Texel(heavyTexture, textureUV).rgb;

    if (group > 0.5)
        return Texel(mediumTexture, textureUV).rgb;

    return Texel(lightTexture, textureUV).rgb;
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
    vec2 textureDirection = velocityLength > 0.0001
        ? velocityDirection
        : vec2(1.0, 0.0);
    vec2 textureBaseUV = uv * 12.0;
    vec2 texturePerpendicular = vec2(
        -textureDirection.y,
        textureDirection.x
    );
    vec2 materialUV = vec2(
        dot(textureBaseUV, textureDirection),
        dot(textureBaseUV, texturePerpendicular)
    );

    number group = getLiquidGroup(uv);
    number material = getLiquidMaterial(group);
    vec4 liquidColor = getLiquidColor(uv);
    vec3 materialTexture = sampleLiquidTexture(group, materialUV);
    number textureEnabled = getLiquidTextureEnabled(group);
    liquidColor.rgb = mix(
        liquidColor.rgb,
        materialTexture,
        textureEnabled
    );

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
    number movement = getLiquidVelocityDriven(group) > 0.5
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

    if (getLiquidUnlit(group) > 0.5)
    {
        result.rgb = materialTexture;
    }
    else if (material > 0.5)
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