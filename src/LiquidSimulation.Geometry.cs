using UnityEngine;

namespace RealisticLiquidTransfer;

internal static class LiquidGeometry
{
    internal static float Cross(Vector2 first, Vector2 second)
    {
        return first.x * second.y - first.y * second.x;
    }

    internal static bool TrySegmentIntersection(
        Vector2 firstStart,
        Vector2 firstEnd,
        Vector2 secondStart,
        Vector2 secondEnd,
        out float fraction)
    {
        fraction = 0f;
        var first = firstEnd - firstStart;
        var second = secondEnd - secondStart;
        var denominator = Cross(first, second);
        if (Mathf.Abs(denominator) < 0.00000001f)
        {
            return false;
        }

        var offset = secondStart - firstStart;
        fraction = Cross(offset, second) / denominator;
        var openingFraction = Cross(offset, first) / denominator;
        return fraction >= 0f
            && fraction <= 1f
            && openingFraction >= 0f
            && openingFraction <= 1f;
    }

    internal static bool Approximately(Vector2 first, Vector2 second)
    {
        return Mathf.Approximately(first.x, second.x)
            && Mathf.Approximately(first.y, second.y);
    }

    internal static bool Approximately(Vector3 first, Vector3 second)
    {
        return Approximately(new Vector2(first.x, first.y),
            new Vector2(second.x, second.y))
            && Mathf.Approximately(first.z, second.z);
    }

    internal static bool Approximately(Matrix4x4 first, Matrix4x4 second)
    {
        for (var element = 0; element < 16; element++)
        {
            if (!Mathf.Approximately(first[element], second[element]))
            {
                return false;
            }
        }

        return true;
    }
}
