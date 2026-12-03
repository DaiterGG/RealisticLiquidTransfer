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
    number thirdWeight = 0.0;
    number fourthWeight = 0.0;
    number firstLiquid = -1.0;
    number secondLiquid = -1.0;
    number thirdLiquid = -1.0;
    number fourthLiquid = -1.0;

    for (int index = 0; index < 75; index++)
    {
        if (number(index) >= liquidCount)
            break;

        number weight = getLiquidWeight(number(index), fieldUV);
        if (weight > firstWeight)
        {
            fourthWeight = thirdWeight;
            fourthLiquid = thirdLiquid;
            thirdWeight = secondWeight;
            thirdLiquid = secondLiquid;
            secondWeight = firstWeight;
            secondLiquid = firstLiquid;
            firstWeight = weight;
            firstLiquid = number(index);
        }
        else if (weight > secondWeight)
        {
            fourthWeight = thirdWeight;
            fourthLiquid = thirdLiquid;
            thirdWeight = secondWeight;
            thirdLiquid = secondLiquid;
            secondWeight = weight;
            secondLiquid = number(index);
        }
        else if (weight > thirdWeight)
        {
            fourthWeight = thirdWeight;
            fourthLiquid = thirdLiquid;
            thirdWeight = weight;
            thirdLiquid = number(index);
        }
        else if (weight > fourthWeight)
        {
            fourthWeight = weight;
            fourthLiquid = number(index);
        }
    }

    return vec4(firstLiquid, secondLiquid, thirdLiquid, fourthLiquid);
}
