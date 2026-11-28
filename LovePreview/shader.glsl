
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
extern number mercuryFlowShift;
extern number mercuryFlowWobble;
extern number mercuryPatternScale;
extern number mercuryPatternContrast;
extern number mercuryPatternStart;
extern number mercuryPatternRange;
extern number mercuryPatternAmount;
extern number mercurySpotStart;
extern number mercurySpotRange;
extern number mercurySpotIntensity;
extern number mercuryReflection;
extern number mercuryEdgeReflection;
extern number mercuryBlackLevel;
extern number mercuryWhiteLevel;

extern number time;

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

// Smooth continuous procedural variation.
// These waves avoid the appearance of individual particles.

number mercuryWave(vec2 p)
{
    number a = sin(p.x * 2.1 + sin(p.y * 1.4) * 1.2);
    number b = cos(p.y * 2.4 + sin(p.x * 1.6) * 1.1);
    number c = sin((p.x + p.y) * 1.35);

    return a * 0.38 + b * 0.38 + c * 0.24;
}


// Chrome reflection driven by surface normal and velocity.

vec3 shadeMercury(
    vec3 baseColor,
    vec2 uv,
    vec3 normal,
    vec2 velocity,
    number movement,
    number edge
)
{
    vec2 flowDirection = length(velocity) > 0.0001
        ? normalize(velocity)
        : vec2(1.0, 0.0);
    vec2 perpendicular = vec2(-flowDirection.y, flowDirection.x);
    vec2 surfaceUV = (uv
        + flowDirection * movement * mercuryFlowShift
        + perpendicular * movement
            * mercuryWave(uv * vec2(13.0, 11.0)) * mercuryFlowWobble)
        * vec2(mercuryPatternScale, mercuryPatternScale * 0.8125);
    number surfaceWave = mercuryWave(surfaceUV);
    number reflectionBand = 0.5 + 0.5 * cos(
        normal.x * 0.8
            + normal.y * 1.1
            + surfaceWave * 1.7
    );
    number reflection = smoothstep(0.18, 0.86, reflectionBand);
    number flowPattern = smoothstep(
        -mercuryPatternContrast,
        mercuryPatternContrast,
        surfaceWave
    );
    number patternEnd = min(mercuryPatternStart + mercuryPatternRange, 1.0);
    number patternStrength = smoothstep(
        mercuryPatternStart,
        patternEnd,
        movement
    ) * mercuryPatternAmount
        * (1.0 - smoothstep(0.5, 1.0, movement));
    number cycleBrightness = 0.5
        + 0.5 * cos(movement * 6.2831853);
    number blackWhite = cycleBrightness
        * mix(1.0, flowPattern, patternStrength);
    vec3 chrome = mix(
        vec3(mercuryBlackLevel),
        max(baseColor, vec3(mercuryWhiteLevel)),
        blackWhite
    );
    number spotEnd = min(mercurySpotStart + mercurySpotRange, 1.0);
    number movingRegion = smoothstep(
        mercurySpotStart,
        spotEnd,
        movement
    );
    number darkSpots = movingRegion
        * (1.0 - cycleBrightness)
        * (1.0 - smoothstep(-0.48, 0.12, surfaceWave))
        * mercurySpotIntensity;
    chrome = mix(chrome, vec3(mercuryBlackLevel * 0.5), darkSpots);
    number edgeReflection = clamp(edge * 0.68, 0.0, 1.0);
    number chromeHighlight = (
        reflection * mercuryReflection
            + edgeReflection * mercuryEdgeReflection
    ) * cycleBrightness;
    return mix(chrome, vec3(1.0), chromeHighlight);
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
    ) + textureDirection * velocityLength * time * 0.08;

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
    vec3 normal = normalize(vec3(-gradient * 5.0, 0.8));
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
    number pixelLeft = getDensity(uv - vec2(1.0 / tankSize.x, 0.0));
    number pixelRight = getDensity(uv + vec2(1.0 / tankSize.x, 0.0));
    number pixelDown = getDensity(uv - vec2(0.0, 1.0 / tankSize.y));
    number pixelUp = getDensity(uv + vec2(0.0, 1.0 / tankSize.y));
    number densityDerivative = max(
        max(abs(pixelRight - pixelLeft), abs(pixelUp - pixelDown)) * 0.5,
        0.0005
    );
    number edge = 1.0 - smoothstep(
        0.0,
        2.0,
        (density - 0.5) / densityDerivative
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
            result.rgb,
            uv,
            normal,
            velocity,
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