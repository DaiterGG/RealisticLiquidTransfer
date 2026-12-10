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
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}

public sealed class BoundaryPoint
{
    public float X { get; set; }
    public float Y { get; set; }
}
