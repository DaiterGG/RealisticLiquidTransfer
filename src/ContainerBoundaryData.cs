using UnityEngine;

namespace RealisticLiquidTransfer;

internal sealed class ContainerBoundaryData
{
    internal const float GlowfruitBoundaryExpansion = 1.08f;

    internal ContainerBoundaryData(
        bool hasOpening,
        float openingX,
        float openingY,
        float openingWidth,
        Vector2[] wallCenterlinePoints,
        Vector2[][] innerWallPoints)
    {
        HasOpening = hasOpening;
        OpeningPosition = new Vector2(openingX, openingY);
        OpeningWidth = openingWidth;
        WallCenterlinePoints = wallCenterlinePoints;
        InnerWallPoints = innerWallPoints;
    }

    internal bool HasOpening { get; }
    internal Vector2 OpeningPosition { get; }
    internal float OpeningWidth { get; }
    internal Vector2[] WallCenterlinePoints { get; }
    internal Vector2[][] InnerWallPoints { get; }

    internal ContainerBoundaryData ScaleGeometry(float horizontalScale, float verticalScale)
    {
        return new ContainerBoundaryData(
            HasOpening,
            OpeningPosition.x * horizontalScale,
            OpeningPosition.y * verticalScale,
            OpeningWidth * horizontalScale,
            ScalePoints(WallCenterlinePoints, horizontalScale, verticalScale),
            ScaleWalls(InnerWallPoints, horizontalScale, verticalScale));
    }

    private static Vector2[] ScalePoints(
        Vector2[] points,
        float horizontalScale,
        float verticalScale)
    {
        if (points == null || points.Length == 0)
        {
            return System.Array.Empty<Vector2>();
        }

        var scaledPoints = new Vector2[points.Length];
        for (var index = 0; index < points.Length; index++)
        {
            scaledPoints[index] = Vector2.Scale(
                points[index],
                new Vector2(horizontalScale, verticalScale));
        }

        return scaledPoints;
    }

    private static Vector2[][] ScaleWalls(
        Vector2[][] walls,
        float horizontalScale,
        float verticalScale)
    {
        if (walls == null || walls.Length == 0)
        {
            return System.Array.Empty<Vector2[]>();
        }

        var scaledWalls = new Vector2[walls.Length][];
        for (var index = 0; index < walls.Length; index++)
        {
            scaledWalls[index] = ScalePoints(
                walls[index],
                horizontalScale,
                verticalScale);
        }

        return scaledWalls;
    }
}
