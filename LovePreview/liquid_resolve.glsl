extern Image liquidWeights;
extern number liquidCount;
extern vec2 atlasGrid;
extern vec2 fieldTexelSize;
extern vec2 fieldSize;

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

vec4 effect(
    vec4 vertexColor,
    Image texture,
    vec2 textureCoords,
    vec2 screenCoords
)
{
    vec2 fieldUV = clamp(screenCoords / fieldSize, 0.0, 1.0);
    number firstWeight = 0.0;
    number secondWeight = 0.0;
    number firstLiquid = 0.0;
    number secondLiquid = 0.0;

    for (int index = 0; index < 75; index++)
    {
        if (number(index) >= liquidCount)
            break;

        number weight = getLiquidWeight(number(index), fieldUV);
        if (weight > firstWeight)
        {
            secondWeight = firstWeight;
            secondLiquid = firstLiquid;
            firstWeight = weight;
            firstLiquid = number(index);
        }
        else if (weight > secondWeight)
        {
            secondWeight = weight;
            secondLiquid = number(index);
        }
    }

    return vec4(firstLiquid, 0.0, secondLiquid, 0.0);
}
