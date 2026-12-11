using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace SpriteBoundaryGenerator;

public sealed class BoundaryDocument
{
    public int Version { get; set; } = 1;
    public int ImageWidth { get; set; }
    public int ImageHeight { get; set; }
    public bool HasOpening { get; set; }
    public float OpeningX { get; set; }
    public float OpeningY { get; set; }
    public float OpeningWidth { get; set; }
    public BoundaryPoint[] Points { get; set; } = Array.Empty<BoundaryPoint>();
    public BoundaryPoint[][] InnerWalls { get; set; } = Array.Empty<BoundaryPoint[]>();

    internal static BoundaryDocument Load(string path)
    {
        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var document = serializer.Deserialize<BoundaryDocument>(File.ReadAllText(path));
        if (document == null)
        {
            throw new InvalidDataException($"Boundary file '{path}' is empty.");
        }

        return document;
    }

    internal void Save(string path)
    {
        SynchronizeOpeningEndpoints();
        Validate(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        File.WriteAllText(
            path,
            serializer.Serialize(this) + Environment.NewLine,
            new UTF8Encoding(false));
    }

    internal void Validate(string path)
    {
        if (Version != 1)
        {
            throw new InvalidDataException(
                $"Boundary file '{path}' has unsupported version {Version}.");
        }

        if (ImageWidth <= 0 || ImageHeight <= 0)
        {
            throw new InvalidDataException(
                $"Boundary file '{path}' has invalid sprite dimensions.");
        }

        if (Points == null || !IsFinite(OpeningX) || !IsFinite(OpeningY)
            || !IsFinite(OpeningWidth) || OpeningWidth < 0f)
        {
            throw new InvalidDataException(
                $"Boundary file '{path}' contains invalid opening or point data.");
        }

        foreach (var point in Points)
        {
            if (point == null || !IsFinite(point.X) || !IsFinite(point.Y))
            {
                throw new InvalidDataException(
                    $"Boundary file '{path}' contains an invalid wall point.");
            }
        }

        if (HasOpening && (OpeningWidth <= 0f || Points.Length < 2))
        {
            throw new InvalidDataException(
                $"Boundary file '{path}' enables an opening but needs a positive width "
                + "and at least two wall points.");
        }

        if (InnerWalls == null)
        {
            InnerWalls = Array.Empty<BoundaryPoint[]>();
        }

        for (var wallIndex = 0; wallIndex < InnerWalls.Length; wallIndex++)
        {
            var wall = InnerWalls[wallIndex];
            if (wall == null || wall.Length < 3)
            {
                throw new InvalidDataException(
                    $"Inner wall {wallIndex + 1} in '{path}' needs at least three points.");
            }

            foreach (var point in wall)
            {
                if (point == null || !IsFinite(point.X) || !IsFinite(point.Y))
                {
                    throw new InvalidDataException(
                        $"Inner wall {wallIndex + 1} in '{path}' contains an invalid point.");
                }
            }
        }
    }

    internal bool SynchronizeOpeningEndpoints()
    {
        if (!HasOpening || Points == null || Points.Length < 2)
        {
            return false;
        }

        var left = OpeningX - OpeningWidth * 0.5f;
        var right = OpeningX + OpeningWidth * 0.5f;
        var changed = !NearlyEqual(Points[0].X, left)
            || !NearlyEqual(Points[0].Y, OpeningY)
            || !NearlyEqual(Points[Points.Length - 1].X, right)
            || !NearlyEqual(Points[Points.Length - 1].Y, OpeningY);
        Points[0].X = left;
        Points[0].Y = OpeningY;
        Points[Points.Length - 1].X = right;
        Points[Points.Length - 1].Y = OpeningY;
        return changed;
    }

    internal void UpdateOpeningFromEndpoints()
    {
        if (!HasOpening || Points == null || Points.Length < 2)
        {
            return;
        }

        OpeningX = (Points[0].X + Points[Points.Length - 1].X) * 0.5f;
        OpeningY = (Points[0].Y + Points[Points.Length - 1].Y) * 0.5f;
        OpeningWidth = Math.Abs(Points[Points.Length - 1].X - Points[0].X);
        Points[0].Y = OpeningY;
        Points[Points.Length - 1].Y = OpeningY;
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    private static bool NearlyEqual(float first, float second)
    {
        return Math.Abs(first - second) <= 0.001f;
    }
}

public sealed class BoundaryPoint
{
    public float X { get; set; }
    public float Y { get; set; }
}
