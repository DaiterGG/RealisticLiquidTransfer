using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SpriteBoundaryGenerator;

internal sealed class BoundaryEditorForm : Form
{
    private readonly string definitionDirectory;
    private readonly ListBox spriteList = new ListBox();
    private readonly BoundaryCanvas canvas = new BoundaryCanvas();
    private readonly CheckBox openingEnabled = new CheckBox();
    private readonly NumericUpDown openingX = CreateNumber();
    private readonly NumericUpDown openingY = CreateNumber();
    private readonly NumericUpDown openingWidth = CreateNumber();
    private readonly ComboBox wallSelector = new ComboBox();
    private readonly Label status = new Label();
    private readonly Label zoomStatus = new Label();
    private string[] spritePaths = Array.Empty<string>();
    private Dictionary<string, string> canonicalSpriteNames;
    private BoundaryDocument document;
    private Bitmap spriteBitmap;
    private string activeSpritePath;
    private bool loading;
    private bool dirty;

    internal BoundaryEditorForm(string spriteDirectory, string definitionDirectory)
    {
        this.definitionDirectory = definitionDirectory;
        openingWidth.Minimum = 0;
        Text = "Container Boundary Editor";
        Width = 1200;
        Height = 820;
        MinimumSize = new Size(800, 600);
        StartPosition = FormStartPosition.CenterScreen;

        var commands = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 72,
            Padding = new Padding(6),
            WrapContents = true
        };
        var saveButton = new Button { Text = "Save", AutoSize = true };
        var resetButton = new Button { Text = "Reset to generated", AutoSize = true };
        var zoomOutButton = new Button { Text = "Zoom -", AutoSize = true };
        var zoomInButton = new Button { Text = "Zoom +", AutoSize = true };
        var fitButton = new Button { Text = "Fit", AutoSize = true };
        var addInnerWallButton = new Button { Text = "Add inner wall", AutoSize = true };
        var removeInnerWallButton = new Button { Text = "Remove wall", AutoSize = true };
        wallSelector.DropDownStyle = ComboBoxStyle.DropDownList;
        wallSelector.Width = 115;
        openingEnabled.Text = "Opening";
        openingEnabled.AutoSize = true;
        openingEnabled.Padding = new Padding(4, 6, 0, 0);
        commands.Controls.Add(saveButton);
        commands.Controls.Add(resetButton);
        commands.Controls.Add(zoomOutButton);
        commands.Controls.Add(zoomInButton);
        commands.Controls.Add(fitButton);
        commands.Controls.Add(wallSelector);
        commands.Controls.Add(addInnerWallButton);
        commands.Controls.Add(removeInnerWallButton);
        commands.Controls.Add(openingEnabled);
        AddNumberField(commands, "X", openingX);
        AddNumberField(commands, "Y", openingY);
        AddNumberField(commands, "Width", openingWidth);
        status.AutoSize = true;
        status.Padding = new Padding(8, 8, 0, 0);
        commands.Controls.Add(status);
        zoomStatus.AutoSize = true;
        zoomStatus.Padding = new Padding(2, 8, 0, 0);
        commands.Controls.Add(zoomStatus);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            SplitterDistance = 205,
            FixedPanel = FixedPanel.Panel1
        };
        spriteList.Dock = DockStyle.Fill;
        spriteList.IntegralHeight = false;
        spriteList.Font = new Font(Font.FontFamily, 10f);
        spriteList.ItemHeight = spriteList.Font.Height + 4;
        spriteList.HorizontalScrollbar = true;
        spritePaths = Directory.GetFiles(spriteDirectory, "*.png")
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        canonicalSpriteNames = Program.BuildCanonicalSpriteNames(spritePaths);
        spriteList.Items.AddRange(spritePaths
            .Select(path =>
            {
                var name = Path.GetFileNameWithoutExtension(path);
                var canonicalName = canonicalSpriteNames[name];
                var sharedNames = canonicalSpriteNames
                    .Where(sprite => string.Equals(
                        sprite.Value,
                        canonicalName,
                        StringComparison.OrdinalIgnoreCase))
                    .Select(sprite => sprite.Key)
                    .Where(sprite => !string.Equals(
                        sprite,
                        name,
                        StringComparison.OrdinalIgnoreCase))
                    .OrderBy(sprite => sprite, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                return new SpriteEntry(path, sharedNames);
            })
            .Cast<object>()
            .ToArray());
        split.Panel1.Controls.Add(spriteList);
        canvas.Dock = DockStyle.Fill;
        split.Panel2.Controls.Add(canvas);
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, commands.Height));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        layout.Controls.Add(commands, 0, 0);
        layout.Controls.Add(split, 0, 1);
        Controls.Add(layout);

        spriteList.SelectedIndexChanged += (_, _) => SelectSprite();
        canvas.DocumentChanged += (_, _) => OnCanvasDocumentChanged();
        canvas.ZoomChanged += (_, _) => UpdateZoomStatus();
        wallSelector.SelectedIndexChanged += (_, _) =>
        {
            if (!loading && wallSelector.SelectedIndex >= 0)
            {
                canvas.ActiveWallIndex = wallSelector.SelectedIndex;
            }
        };
        openingEnabled.CheckedChanged += (_, _) => UpdateOpeningSettings();
        openingX.ValueChanged += (_, _) => UpdateOpeningSettings();
        openingY.ValueChanged += (_, _) => UpdateOpeningSettings();
        openingWidth.ValueChanged += (_, _) => UpdateOpeningSettings();
        saveButton.Click += (_, _) => SaveCurrent();
        resetButton.Click += (_, _) => ResetCurrent();
        zoomOutButton.Click += (_, _) => canvas.ZoomOut();
        zoomInButton.Click += (_, _) => canvas.ZoomIn();
        fitButton.Click += (_, _) => canvas.FitToView();
        addInnerWallButton.Click += (_, _) => AddInnerWall();
        removeInnerWallButton.Click += (_, _) => RemoveSelectedInnerWall();
        FormClosing += (_, _) => SaveCurrent();

        if (spritePaths.Length > 0)
        {
            spriteList.SelectedIndex = 0;
        }
        else
        {
            status.Text = "No PNG sprites found.";
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            spriteBitmap?.Dispose();
            canvas.Dispose();
        }

        base.Dispose(disposing);
    }

    private static NumericUpDown CreateNumber()
    {
        return new NumericUpDown
        {
            DecimalPlaces = 1,
            Increment = 1,
            Minimum = -100000,
            Maximum = 100000,
            Width = 78
        };
    }

    private static void AddNumberField(
        FlowLayoutPanel panel,
        string title,
        NumericUpDown input)
    {
        var label = new Label
        {
            Text = title,
            AutoSize = true,
            Padding = new Padding(8, 8, 2, 0)
        };
        panel.Controls.Add(label);
        panel.Controls.Add(input);
    }

    private void SelectSprite()
    {
        SaveCurrent();
        if (spriteList.SelectedIndex < 0 || spriteList.SelectedIndex >= spritePaths.Length)
        {
            return;
        }

        var path = spritePaths[spriteList.SelectedIndex];
        activeSpritePath = path;
        spriteBitmap?.Dispose();
        spriteBitmap = new Bitmap(path);
        var existingDocumentPath = GetExistingDefinitionPath(path);
        try
        {
            document = File.Exists(existingDocumentPath)
                ? BoundaryDocument.Load(existingDocumentPath)
                : Program.CreateEditorDocument(path);
            document.Validate(existingDocumentPath);
            if (document.ImageWidth != spriteBitmap.Width
                || document.ImageHeight != spriteBitmap.Height)
            {
                throw new InvalidDataException(
                    $"The saved boundary was authored for {document.ImageWidth}x"
                    + $"{document.ImageHeight}, but this sprite is {spriteBitmap.Width}x"
                    + $"{spriteBitmap.Height}. Reset to generated to start again.");
            }

            if (document.SynchronizeOpeningEndpoints())
            {
                dirty = true;
            }

            status.Text = File.Exists(existingDocumentPath) ? "Loaded saved boundary" : "Generated preview";
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                exception.Message,
                "Could not load boundary",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            document = Program.CreateEditorDocument(path);
            status.Text = "Using generated preview; saved file was not changed";
        }

        loading = true;
        openingEnabled.Checked = document.HasOpening;
        openingX.Value = ClampNumber(document.OpeningX);
        openingY.Value = ClampNumber(document.OpeningY);
        openingWidth.Value = ClampNumber(document.OpeningWidth);
        PopulateWallSelector();
        loading = false;
        canvas.SetSprite(spriteBitmap, document);
        dirty = dirty && File.Exists(existingDocumentPath);
    }

    private void UpdateOpeningSettings()
    {
        if (loading || document == null)
        {
            return;
        }

        document.HasOpening = openingEnabled.Checked;
        document.OpeningX = (float)openingX.Value;
        document.OpeningY = (float)openingY.Value;
        document.OpeningWidth = (float)openingWidth.Value;
        document.SynchronizeOpeningEndpoints();
        canvas.Invalidate();
        MarkDirty();
    }

    private void ResetCurrent()
    {
        if (spriteList.SelectedIndex < 0)
        {
            return;
        }

        document = Program.CreateEditorDocument(spritePaths[spriteList.SelectedIndex]);
        loading = true;
        openingEnabled.Checked = document.HasOpening;
        openingX.Value = ClampNumber(document.OpeningX);
        openingY.Value = ClampNumber(document.OpeningY);
        openingWidth.Value = ClampNumber(document.OpeningWidth);
        PopulateWallSelector();
        loading = false;
        canvas.SetSprite(spriteBitmap, document);
        dirty = true;
        status.Text = "Generated boundary restored";
    }

    private void SaveCurrent()
    {
        if (!dirty || document == null || string.IsNullOrEmpty(activeSpritePath))
        {
            return;
        }

        var path = GetDefinitionPath(activeSpritePath);
        try
        {
            document.Save(path);
            dirty = false;
            status.Text = "Saved " + Path.GetFileName(path);
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                exception.Message,
                "Could not save boundary",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private string GetDefinitionPath(string spritePath)
    {
        return Path.Combine(
            definitionDirectory,
            canonicalSpriteNames[Path.GetFileNameWithoutExtension(spritePath)] + ".json");
    }

    private string GetExistingDefinitionPath(string spritePath)
    {
        var canonicalPath = GetDefinitionPath(spritePath);
        if (File.Exists(canonicalPath))
        {
            return canonicalPath;
        }

        var canonicalName = canonicalSpriteNames[Path.GetFileNameWithoutExtension(spritePath)];
        return spritePaths
            .Where(path => string.Equals(
                canonicalSpriteNames[Path.GetFileNameWithoutExtension(path)],
                canonicalName,
                StringComparison.OrdinalIgnoreCase))
            .Select(path => Path.Combine(
                definitionDirectory,
                Path.GetFileNameWithoutExtension(path) + ".json"))
            .FirstOrDefault(File.Exists)
            ?? canonicalPath;
    }

    private void MarkDirty()
    {
        dirty = true;
        status.Text = "Unsaved changes";
    }

    private void OnCanvasDocumentChanged()
    {
        if (document.HasOpening && canvas.ActiveWallIndex == 0)
        {
            loading = true;
            openingX.Value = ClampNumber(document.OpeningX);
            openingY.Value = ClampNumber(document.OpeningY);
            openingWidth.Value = ClampNumber(document.OpeningWidth);
            loading = false;
        }

        MarkDirty();
    }

    private void AddInnerWall()
    {
        if (document == null)
        {
            return;
        }

        document.InnerWalls = document.InnerWalls
            .Concat(new[] { Array.Empty<BoundaryPoint>() })
            .ToArray();
        PopulateWallSelector(document.InnerWalls.Length);
        canvas.ActiveWallIndex = document.InnerWalls.Length;
        MarkDirty();
    }

    private void RemoveSelectedInnerWall()
    {
        var selectedIndex = wallSelector.SelectedIndex;
        if (document == null || selectedIndex <= 0)
        {
            return;
        }

        document.InnerWalls = document.InnerWalls
            .Where((_, index) => index != selectedIndex - 1)
            .ToArray();
        PopulateWallSelector(Math.Min(selectedIndex - 1, document.InnerWalls.Length));
        MarkDirty();
    }

    private void PopulateWallSelector(int selectedIndex = 0)
    {
        wallSelector.BeginUpdate();
        wallSelector.Items.Clear();
        wallSelector.Items.Add("Outer wall");
        for (var index = 0; index < document.InnerWalls.Length; index++)
        {
            wallSelector.Items.Add($"Inner wall {index + 1}");
        }

        wallSelector.SelectedIndex = Math.Max(0, Math.Min(selectedIndex, wallSelector.Items.Count - 1));
        wallSelector.EndUpdate();
    }

    private void UpdateZoomStatus()
    {
        zoomStatus.Text = $"{canvas.ZoomPercentage}%";
    }

    private static decimal ClampNumber(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            return 0;
        }

        return Math.Max(-100000m, Math.Min(100000m, (decimal)value));
    }

    private sealed class SpriteEntry
    {
        private readonly string label;

        internal SpriteEntry(string path, string[] sharedNames)
        {
            Path = path;
            var name = System.IO.Path.GetFileNameWithoutExtension(path);
            label = sharedNames.Length == 0
                ? name
                : name + " (shared with " + string.Join(", ", sharedNames) + ")";
        }

        internal string Path { get; }
        public override string ToString() => label;
    }
}

internal sealed class BoundaryCanvas : Control
{
    private const float PointHitRadius = 11f;
    private const float SegmentHitRadius = 9f;
    private const float MinimumZoom = 0.25f;
    private const float MaximumZoom = 8f;
    private Bitmap sprite;
    private BoundaryDocument document;
    private RectangleF imageRectangle;
    private float imageScale = 1f;
    private float zoomFactor = 1f;
    private PointF panOffset;
    private int draggingPoint = -1;
    private int activeWallIndex;
    private bool isPanning;
    private Point lastPanPosition;

    internal event EventHandler DocumentChanged;
    internal event EventHandler ZoomChanged;
    internal int ActiveWallIndex
    {
        get => activeWallIndex;
        set
        {
            activeWallIndex = Math.Max(0, document == null
                ? 0
                : Math.Min(value, document.InnerWalls.Length));
            draggingPoint = -1;
            Invalidate();
        }
    }

    internal int ZoomPercentage => (int)Math.Round(zoomFactor * 100f);

    internal BoundaryCanvas()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(48, 48, 48);
        TabStop = true;
        SetStyle(ControlStyles.Selectable, true);
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    internal void SetSprite(Bitmap bitmap, BoundaryDocument boundary)
    {
        sprite = bitmap;
        document = boundary;
        activeWallIndex = 0;
        zoomFactor = 1f;
        panOffset = PointF.Empty;
        ZoomChanged?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    internal void ZoomIn()
    {
        ZoomAt(zoomFactor * 1.25f, new Point(ClientSize.Width / 2, ClientSize.Height / 2));
    }

    internal void ZoomOut()
    {
        ZoomAt(zoomFactor / 1.25f, new Point(ClientSize.Width / 2, ClientSize.Height / 2));
    }

    internal void FitToView()
    {
        zoomFactor = 1f;
        panOffset = PointF.Empty;
        ZoomChanged?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Focus();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        ZoomAt(
            zoomFactor * (e.Delta > 0 ? 1.2f : 1f / 1.2f),
            e.Location);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (sprite == null || document == null)
        {
            return;
        }

        var graphics = e.Graphics;
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        imageScale = GetFitScale() * zoomFactor;
        if (imageScale <= 0f)
        {
            return;
        }

        var imageWidth = sprite.Width * imageScale;
        var imageHeight = sprite.Height * imageScale;
        imageRectangle = new RectangleF(
            (ClientSize.Width - imageWidth) * 0.5f + panOffset.X,
            (ClientSize.Height - imageHeight) * 0.5f + panOffset.Y,
            imageWidth,
            imageHeight);
        DrawCheckerboard(graphics);
        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        graphics.DrawImage(sprite, imageRectangle);
        graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Default;

        using var wallPen = new Pen(Color.LimeGreen, 2f);
        using var innerWallPen = new Pen(Color.Magenta, 2f);
        using var pointBrush = new SolidBrush(Color.OrangeRed);
        using var selectedBrush = new SolidBrush(Color.Yellow);
        using var openingPen = new Pen(Color.DeepSkyBlue, 2f);
        DrawWall(graphics, document.Points, wallPen, pointBrush, selectedBrush, false, false);
        for (var index = 0; index < document.InnerWalls.Length; index++)
        {
            DrawWall(
                graphics,
                document.InnerWalls[index],
                innerWallPen,
                pointBrush,
                selectedBrush,
                activeWallIndex == index + 1,
                true);
        }

        if (document.HasOpening && document.OpeningWidth > 0f)
        {
            var left = ToScreen(
                document.OpeningX - document.OpeningWidth * 0.5f,
                document.OpeningY);
            var right = ToScreen(
                document.OpeningX + document.OpeningWidth * 0.5f,
                document.OpeningY);
            graphics.DrawLine(openingPen, left, right);
            graphics.FillEllipse(Brushes.DeepSkyBlue, left.X - 4, left.Y - 4, 8, 8);
            graphics.FillEllipse(Brushes.DeepSkyBlue, right.X - 4, right.Y - 4, 8, 8);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (sprite == null || document == null)
        {
            return;
        }

        if (e.Button == MouseButtons.Middle)
        {
            isPanning = true;
            lastPanPosition = e.Location;
            Capture = true;
            return;
        }

        if (!imageRectangle.Contains(e.Location))
        {
            return;
        }

        if (e.Button == MouseButtons.Right)
        {
            var nearest = FindNearestPoint(e.Location, PointHitRadius + 3f);
            if (nearest >= 0)
            {
                var points = GetActivePoints().ToList();
                if (activeWallIndex == 0
                    && (points.Count <= 2 || (document.HasOpening && (nearest == 0 || nearest == points.Count - 1))))
                {
                    return;
                }

                points.RemoveAt(nearest);
                SetActivePoints(points.ToArray());
                DocumentChanged?.Invoke(this, EventArgs.Empty);
                Invalidate();
            }

            return;
        }

        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        draggingPoint = FindNearestPoint(e.Location, PointHitRadius);
        if (draggingPoint < 0)
        {
            var point = ToImage(e.Location);
            var insertion = FindNearestSegment(e.Location, SegmentHitRadius);
            var points = GetActivePoints().ToList();
            if (insertion >= 0)
            {
                points.Insert(insertion + 1, new BoundaryPoint { X = point.X, Y = point.Y });
                draggingPoint = insertion + 1;
            }
            else
            {
                points.Add(new BoundaryPoint { X = point.X, Y = point.Y });
                draggingPoint = points.Count - 1;
            }

            SetActivePoints(points.ToArray());
            SynchronizeOpeningFromEndpoints();
            DocumentChanged?.Invoke(this, EventArgs.Empty);
        }

        Capture = true;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (isPanning && Capture)
        {
            panOffset.X += e.X - lastPanPosition.X;
            panOffset.Y += e.Y - lastPanPosition.Y;
            lastPanPosition = e.Location;
            Invalidate();
            return;
        }

        if (draggingPoint < 0 || document?.Points == null || !Capture)
        {
            return;
        }

        var point = ToImage(e.Location);
        var points = GetActivePoints();
        points[draggingPoint].X = point.X;
        points[draggingPoint].Y = point.Y;
        SynchronizeOpeningFromEndpoints();
        DocumentChanged?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Middle)
        {
            isPanning = false;
            Capture = false;
            return;
        }

        if (e.Button == MouseButtons.Left)
        {
            draggingPoint = -1;
            Capture = false;
            Invalidate();
        }
    }

    private void DrawCheckerboard(Graphics graphics)
    {
        const int squareSize = 16;
        using var first = new SolidBrush(Color.FromArgb(54, 54, 54));
        using var second = new SolidBrush(Color.FromArgb(67, 67, 67));
        for (var y = (int)imageRectangle.Top; y < imageRectangle.Bottom; y += squareSize)
        {
            for (var x = (int)imageRectangle.Left; x < imageRectangle.Right; x += squareSize)
            {
                var rect = new Rectangle(
                    x,
                    y,
                    Math.Min(squareSize, (int)imageRectangle.Right - x),
                    Math.Min(squareSize, (int)imageRectangle.Bottom - y));
                graphics.FillRectangle(((x / squareSize + y / squareSize) & 1) == 0
                    ? first
                    : second, rect);
            }
        }
    }

    private void DrawWall(
        Graphics graphics,
        BoundaryPoint[] points,
        Pen wallPen,
        Brush pointBrush,
        Brush selectedBrush,
        bool isActive,
        bool isClosed)
    {
        if (points == null)
        {
            return;
        }

        var screenPoints = points.Select(point => ToScreen(point.X, point.Y)).ToArray();
        if (screenPoints.Length > 1)
        {
            if (isClosed && screenPoints.Length >= 3)
            {
                graphics.DrawPolygon(wallPen, screenPoints);
            }
            else
            {
                graphics.DrawLines(wallPen, screenPoints);
            }
        }

        for (var index = 0; index < screenPoints.Length; index++)
        {
            var brush = isActive && index == draggingPoint ? selectedBrush : pointBrush;
            var point = screenPoints[index];
            graphics.FillEllipse(brush, point.X - 5, point.Y - 5, 10, 10);
            graphics.DrawEllipse(Pens.Black, point.X - 5, point.Y - 5, 10, 10);
        }
    }

    private int FindNearestPoint(Point screenPosition, float maximumDistance)
    {
        var nearest = -1;
        var nearestDistanceSquared = maximumDistance * maximumDistance;
        var points = GetActivePoints();
        for (var index = 0; index < points.Length; index++)
        {
            var point = ToScreen(points[index].X, points[index].Y);
            var distanceSquared = DistanceSquared(screenPosition, point);
            if (distanceSquared < nearestDistanceSquared)
            {
                nearest = index;
                nearestDistanceSquared = distanceSquared;
            }
        }

        return nearest;
    }

    private int FindNearestSegment(Point screenPosition, float maximumDistance)
    {
        var nearest = -1;
        var nearestDistanceSquared = maximumDistance * maximumDistance;
        var points = GetActivePoints();
        for (var index = 0; index < points.Length; index++)
        {
            var nextIndex = index + 1;
            if (nextIndex == points.Length)
            {
                if (activeWallIndex == 0 || points.Length < 3)
                {
                    break;
                }

                nextIndex = 0;
            }

            var start = ToScreen(points[index].X, points[index].Y);
            var end = ToScreen(points[nextIndex].X, points[nextIndex].Y);
            var distanceSquared = DistanceToSegmentSquared(screenPosition, start, end);
            if (distanceSquared < nearestDistanceSquared)
            {
                nearest = index;
                nearestDistanceSquared = distanceSquared;
            }
        }

        return nearest;
    }

    private BoundaryPoint[] GetActivePoints()
    {
        return activeWallIndex == 0
            ? document.Points
            : document.InnerWalls[activeWallIndex - 1];
    }

    private void SetActivePoints(BoundaryPoint[] points)
    {
        if (activeWallIndex == 0)
        {
            document.Points = points;
        }
        else
        {
            document.InnerWalls[activeWallIndex - 1] = points;
        }
    }

    private void SynchronizeOpeningFromEndpoints()
    {
        if (activeWallIndex == 0 && document.HasOpening)
        {
            document.UpdateOpeningFromEndpoints();
        }
    }

    private PointF ToScreen(float imageX, float imageY)
    {
        return new PointF(
            imageRectangle.Left + imageX * imageScale,
            imageRectangle.Top + imageY * imageScale);
    }

    private void ZoomAt(float requestedZoom, Point anchor)
    {
        if (sprite == null || imageScale <= 0f)
        {
            return;
        }

        var imageAnchorX = (anchor.X - imageRectangle.Left) / imageScale;
        var imageAnchorY = (anchor.Y - imageRectangle.Top) / imageScale;
        zoomFactor = Math.Max(MinimumZoom, Math.Min(MaximumZoom, requestedZoom));
        imageScale = GetFitScale() * zoomFactor;
        var centeredLeft = (ClientSize.Width - sprite.Width * imageScale) * 0.5f;
        var centeredTop = (ClientSize.Height - sprite.Height * imageScale) * 0.5f;
        panOffset = new PointF(
            anchor.X - imageAnchorX * imageScale - centeredLeft,
            anchor.Y - imageAnchorY * imageScale - centeredTop);
        ZoomChanged?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    private float GetFitScale()
    {
        return Math.Min(
            (float)ClientSize.Width / sprite.Width,
            (float)ClientSize.Height / sprite.Height);
    }

    private PointF ToImage(Point screenPoint)
    {
        return new PointF(
            Math.Max(0f, Math.Min(sprite.Width, (screenPoint.X - imageRectangle.Left) / imageScale)),
            Math.Max(0f, Math.Min(sprite.Height, (screenPoint.Y - imageRectangle.Top) / imageScale)));
    }

    private static float DistanceSquared(Point first, PointF second)
    {
        var x = first.X - second.X;
        var y = first.Y - second.Y;
        return x * x + y * y;
    }

    private static float DistanceToSegmentSquared(Point point, PointF start, PointF end)
    {
        var segmentX = end.X - start.X;
        var segmentY = end.Y - start.Y;
        var lengthSquared = segmentX * segmentX + segmentY * segmentY;
        if (lengthSquared <= 0.0001f)
        {
            return DistanceSquared(point, start);
        }

        var amount = Math.Max(0f, Math.Min(
            1f,
            ((point.X - start.X) * segmentX + (point.Y - start.Y) * segmentY) / lengthSquared));
        return DistanceSquared(
            point,
            new PointF(start.X + segmentX * amount, start.Y + segmentY * amount));
    }
}
