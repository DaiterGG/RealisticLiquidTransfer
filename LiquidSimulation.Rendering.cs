using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidSimulation
{
    private const int DropsPerGraphic = 4096;
    private readonly List<LiquidDropGraphic> individualDropGraphics =
        new List<LiquidDropGraphic>();
    private readonly float[] visualDropRadii = new float[MaximumDrops];

    private void InitializeDropGraphics()
    {
        if (headless || !root)
        {
            return;
        }

        var graphicCount = Mathf.CeilToInt((float)MaximumDrops / DropsPerGraphic);
        for (var i = 0; i < graphicCount; i++)
        {
            var graphic = new GameObject(
                "LiquidDrops",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(LiquidDropGraphic)).GetComponent<LiquidDropGraphic>();
            var rect = graphic.rectTransform;
            rect.SetParent(root, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.SetAsFirstSibling();
            graphic.raycastTarget = false;
            graphic.color = Color.white;
            individualDropGraphics.Add(graphic);
        }

        RefreshDropGraphics();
        graphicsDirty = false;
    }

    private void RefreshDropGraphics()
    {
        if (headless || individualDropGraphics.Count == 0)
        {
            return;
        }

        for (var i = 0; i < count; i++)
        {
            visualDropRadii[i] = GetDropRadius(i);
        }

        for (var i = 0; i < individualDropGraphics.Count; i++)
        {
            var first = i * DropsPerGraphic;
            var length = Mathf.Clamp(count - first, 0, DropsPerGraphic);
            individualDropGraphics[i].SetDrops(
                positions,
                dropColors,
                visualDropRadii,
                first,
                length);
        }
    }
}

internal sealed class LiquidDropGraphic : MaskableGraphic
{
    private const int CircleSegmentCount = 12;
    private static readonly Vector2[] UnitCircle = CreateUnitCircle();
    private Vector2[] positions;
    private Vector4[] colors;
    private float[] radii;
    private int start;
    private int count;

    internal void SetDrops(
        Vector2[] dropPositions,
        Vector4[] dropColors,
        float[] dropRadii,
        int first,
        int length)
    {
        positions = dropPositions;
        colors = dropColors;
        radii = dropRadii;
        start = first;
        count = length;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (positions == null || colors == null || radii == null || count <= 0)
        {
            return;
        }

        for (var drop = start; drop < start + count; drop++)
        {
            AddCircle(vertexHelper, positions[drop], radii[drop], colors[drop]);
        }
    }

    private void AddCircle(VertexHelper vertexHelper, Vector2 center, float radius, Vector4 colorValue)
    {
        var liquidColor = new Color(colorValue.x, colorValue.y, colorValue.z, colorValue.w);
        var centerColor = new Color(
            Mathf.Min(1f, liquidColor.r * 1.12f),
            Mathf.Min(1f, liquidColor.g * 1.12f),
            Mathf.Min(1f, liquidColor.b * 1.12f),
            liquidColor.a) * color;
        var ringColor = liquidColor * color;
        var centerIndex = vertexHelper.currentVertCount;
        AddVertex(vertexHelper, center, centerColor);
        for (var segment = 0; segment < UnitCircle.Length; segment++)
        {
            AddVertex(vertexHelper, center + UnitCircle[segment] * radius, ringColor);
        }

        for (var segment = 0; segment < UnitCircle.Length; segment++)
        {
            var next = (segment + 1) % UnitCircle.Length;
            vertexHelper.AddTriangle(centerIndex, centerIndex + 1 + segment, centerIndex + 1 + next);
        }
    }

    private void AddVertex(VertexHelper vertexHelper, Vector2 position, Color vertexColor)
    {
        var vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = vertexColor;
        vertex.uv0 = new Vector2(0.5f, 0.5f);
        vertexHelper.AddVert(vertex);
    }

    private static Vector2[] CreateUnitCircle()
    {
        var points = new Vector2[CircleSegmentCount];
        for (var i = 0; i < points.Length; i++)
        {
            var angle = i * Mathf.PI * 2f / points.Length;
            points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        return points;
    }
}
