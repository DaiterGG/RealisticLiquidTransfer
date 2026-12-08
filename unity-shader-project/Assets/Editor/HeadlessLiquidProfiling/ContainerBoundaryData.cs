#define LIQUID_TRANSFER_DIAGNOSTICS
using UnityEngine;

namespace RealisticLiquidTransfer
{

internal sealed class ContainerBoundaryData
{
    internal ContainerBoundaryData(
        bool hasOpening,
        float openingX,
        float openingY,
        float openingWidth,
        Vector2[] wallCenterlinePoints)
    {
        HasOpening = hasOpening;
        OpeningPosition = new Vector2(openingX, openingY);
        OpeningWidth = openingWidth;
        WallCenterlinePoints = wallCenterlinePoints;
    }

    internal bool HasOpening { get; }
    internal Vector2 OpeningPosition { get; }
    internal float OpeningWidth { get; }
    internal Vector2[] WallCenterlinePoints { get; }
}
}