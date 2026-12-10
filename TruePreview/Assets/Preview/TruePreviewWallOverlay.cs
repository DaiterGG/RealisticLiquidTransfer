using UnityEngine;
using UnityEngine.UI;

namespace RealisticLiquidTransfer.TruePreview
{

internal sealed class TruePreviewWallOverlay : MaskableGraphic
{
    private static readonly Color WallColor = new Color(0.25f, 0.9f, 1f, 0.98f);
    private static readonly Color OpeningColor = new Color(1f, 0.62f, 0.12f, 1f);
    private const float WallWidth = 3f;
    private const float OpeningWidth = 5f;

    private readonly UIVertex[] quadVertices = new UIVertex[4];
    private RectTransform[] containers;
    private ContainerBoundaryData[] boundaries;

    internal void Configure(
        RectTransform[] containerTransforms,
        ContainerBoundaryData[] containerBoundaries,
        bool visible)
    {
        containers = containerTransforms;
        boundaries = containerBoundaries;
        raycastTarget = false;
        SetVisible(visible);
        SetAllDirty();
    }

    internal void SetVisible(bool visible)
    {
        enabled = visible;
        if (visible)
        {
            SetAllDirty();
        }
    }

    private void LateUpdate()
    {
        var parent = transform.parent;
        if (parent && transform.GetSiblingIndex() != parent.childCount - 1)
        {
            transform.SetAsLastSibling();
        }

        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (containers == null || boundaries == null)
        {
            return;
        }

        for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
        {
            var container = containers[containerIndex];
            var boundary = boundaries[containerIndex];
            if (!container || boundary.WallCenterlinePoints == null)
            {
                continue;
            }

            var wallPoints = boundary.WallCenterlinePoints;
            for (var pointIndex = 1; pointIndex < wallPoints.Length; pointIndex++)
            {
                AddSegment(
                    vertexHelper,
                    container,
                    wallPoints[pointIndex - 1],
                    wallPoints[pointIndex],
                    WallWidth,
                    WallColor);
            }

            if (boundary.HasOpening)
            {
                var halfOpeningWidth = boundary.OpeningWidth * 0.5f;
                var opening = boundary.OpeningPosition;
                AddSegment(
                    vertexHelper,
                    container,
                    opening + Vector2.left * halfOpeningWidth,
                    opening + Vector2.right * halfOpeningWidth,
                    OpeningWidth,
                    OpeningColor);
            }
        }
    }

    private void AddSegment(
        VertexHelper vertexHelper,
        RectTransform container,
        Vector2 start,
        Vector2 end,
        float width,
        Color segmentColor)
    {
        var localStart = (Vector2)rectTransform.InverseTransformPoint(
            container.TransformPoint(start));
        var localEnd = (Vector2)rectTransform.InverseTransformPoint(
            container.TransformPoint(end));
        var direction = localEnd - localStart;
        if (direction.sqrMagnitude <= Mathf.Epsilon)
        {
            return;
        }

        var normal = new Vector2(-direction.y, direction.x).normalized * (width * 0.5f);
        quadVertices[0] = CreateVertex(localStart - normal, segmentColor);
        quadVertices[1] = CreateVertex(localStart + normal, segmentColor);
        quadVertices[2] = CreateVertex(localEnd + normal, segmentColor);
        quadVertices[3] = CreateVertex(localEnd - normal, segmentColor);
        vertexHelper.AddUIVertexQuad(quadVertices);
    }

    private static UIVertex CreateVertex(Vector2 position, Color vertexColor)
    {
        var vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = vertexColor;
        return vertex;
    }
}

}
