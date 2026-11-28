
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
    vec2 uv,
    vec3 normal,
    vec2 velocity,
    number speed,
    number edge
)
{
    vec3 silver = vec3(0.94,