using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

/// <summary>Draws a ship with the game's isometric projection, so the layout matches what the player sees.</summary>
public sealed class ShipMap : Control
{
    public static readonly StyledProperty<Ship?> ShipProperty = AvaloniaProperty.Register<ShipMap, Ship?>(nameof(Ship));
    public static readonly StyledProperty<Device?> SelectedProperty = AvaloniaProperty.Register<ShipMap, Device?>(nameof(Selected));

    public static readonly StyledProperty<AreaSize?> AreaProperty = AvaloniaProperty.Register<ShipMap, AreaSize?>(nameof(Area));

    private static readonly IBrush AreaBrush = Brush.Parse("#18222d");
    private static readonly IPen AreaPen = new Pen(Brush.Parse("#4a90c2"), 1.5);
    private static readonly IBrush Background = Brush.Parse("#10151c");
    private static readonly IBrush StorageBrush = Brush.Parse("#2f9e6e");
    private static readonly IBrush MachineBrush = Brush.Parse("#3b6ea8");
    private static readonly IBrush SelectedBrush = Brush.Parse("#ffb020");
    private static readonly IBrush LabelBack = Brush.Parse("#d010151c");
    private static readonly Dictionary<TileKind, IBrush> TileBrushes = new()
    {
        [TileKind.Floor] = Brush.Parse("#2a3542"),
        [TileKind.Wall] = Brush.Parse("#77879a"),
        [TileKind.Door] = Brush.Parse("#a88a4e"),
        [TileKind.Device] = Brush.Parse("#435468"),
    };

    /// <summary>
    /// Something built always shows on top of these. Rock is far lighter than open ground, and striped, so that telling
    /// them apart doesn't depend on seeing colors.
    /// </summary>
    public static readonly IReadOnlyDictionary<GroundKind, IBrush> GroundBrushes = new Dictionary<GroundKind, IBrush>
    {
        [GroundKind.Open] = Brush.Parse("#2c5a43"),
        [GroundKind.Rock] = Stripes("#dedad2", "#8d8980"),
        [GroundKind.BasicOre] = Brush.Parse("#e8893a"),
        [GroundKind.ExoticOre] = Brush.Parse("#e05a9c"),
        [GroundKind.Energium] = Brush.Parse("#4db2ff"),
        [GroundKind.Hyperium] = Brush.Parse("#a77bf0"),
        [GroundKind.Salvage] = Brush.Parse("#f2dc4a"),
        [GroundKind.Unclaimed] = Brush.Parse("#5a2a35"),
        [GroundKind.Blocked] = Brush.Parse("#b04a58"),
    };

    private static readonly Cursor HandCursor = new(StandardCursorType.Hand);

    private readonly PointerLayer _pointer;

    static ShipMap() => AffectsRender<ShipMap>(ShipProperty, SelectedProperty, AreaProperty, BoundsProperty);

    public ShipMap()
    {
        _pointer = new PointerLayer(this);
        LogicalChildren.Add(_pointer);
        VisualChildren.Add(_pointer);
    }

    public Ship? Ship { get => GetValue(ShipProperty); set => SetValue(ShipProperty, value); }
    public Device? Selected { get => GetValue(SelectedProperty); set => SetValue(SelectedProperty, value); }

    /// <summary>Set this to show the buildable area around the ship, and what is on the ground of an asteroid.</summary>
    public AreaSize? Area { get => GetValue(AreaProperty); set => SetValue(AreaProperty, value); }

    public event Action<Device>? DeviceClicked;

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Background, new Rect(Bounds.Size));
        if (Ship is not { Tiles.Count: > 0 } ship) return;

        var view = View.Fit(ship, Area, Bounds.Size);
        if (Area is { } area) context.DrawGeometry(AreaBrush, AreaPen, Outline(view, 0, 0, area.X, area.Y));
        foreach (var (tile, kind) in ship.Tiles) Fill(context, view, tile, TileBrushes[kind]);
        if (Area is not null)
            foreach (var (tile, ground) in ship.Ground) Fill(context, view, tile, GroundBrushes[ground.Kind]);
        foreach (var device in ship.Devices.Where(d => d != Selected).OrderBy(d => d.IsStorage))
            foreach (var tile in device.Footprint) Fill(context, view, tile, device.IsStorage ? StorageBrush : MachineBrush);
        if (Selected is not null)
            foreach (var tile in Selected.Footprint) Fill(context, view, tile, SelectedBrush);

        foreach (var device in ship.Devices.Where(d => d.IsStorage && d != Selected)) Label(context, view, device, StorageBrush);
        if (Selected is not null && ship.Devices.Contains(Selected)) Label(context, view, Selected, SelectedBrush);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ShipProperty || change.Property == AreaProperty || change.Property == BoundsProperty) _pointer.InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        _pointer.Position = e.GetPosition(this);
        Cursor = DeviceAt(_pointer.Position.Value) is null ? Cursor.Default : HandCursor;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _pointer.Position = null;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (DeviceAt(e.GetPosition(this)) is { } device) DeviceClicked?.Invoke(device);
    }

    private Device? DeviceAt(Point point)
    {
        if (Ship is not { Tiles.Count: > 0 } ship) return null;
        var tile = View.Fit(ship, Area, Bounds.Size).TileAt(point);
        return ship.Devices.FirstOrDefault(d => d.Footprint.Contains(tile));
    }

    private static LinearGradientBrush Stripes(string wide, string narrow) => new()
    {
        SpreadMethod = GradientSpreadMethod.Repeat,
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Absolute),
        EndPoint = new RelativePoint(4, 4, RelativeUnit.Absolute),
        GradientStops =
        [
            new GradientStop(Color.Parse(wide), 0), new GradientStop(Color.Parse(wide), 0.7),
            new GradientStop(Color.Parse(narrow), 0.7), new GradientStop(Color.Parse(narrow), 1),
        ],
    };

    private string? GroundAt(Point point)
    {
        if (Area is not { } area || Ship is not { Tiles.Count: > 0 } ship) return null;
        if (!ship.Ground.TryGetValue(View.Fit(ship, area, Bounds.Size).TileAt(point), out var ground)) return null;
        var description = GroundText.Describe(ground.Kind, ground.Name);
        return ground.IsClaimed || ground.Kind == GroundKind.Unclaimed ? description : $"{description}\nThe area has to be claimed first";
    }

    private static void Fill(DrawingContext context, View view, Tile tile, IBrush brush) =>
        context.DrawGeometry(brush, new Pen(Background, 0.5), Outline(view, tile.X, tile.Y, 1, 1));

    private static StreamGeometry Outline(View view, double x, double y, double width, double height)
    {
        var shape = new StreamGeometry();
        using var path = shape.Open();
        path.BeginFigure(view.Corner(x, y), isFilled: true);
        path.LineTo(view.Corner(x + width, y));
        path.LineTo(view.Corner(x + width, y + height));
        path.LineTo(view.Corner(x, y + height));
        path.EndFigure(isClosed: true);
        return shape;
    }

    private static void Label(DrawingContext context, View view, Device device, IBrush border)
    {
        var text = new FormattedText(device.Label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Typeface.Default, 12, Brushes.White);
        var middle = view.Corner(device.Footprint.Average(t => t.X) + 0.5, device.Footprint.Average(t => t.Y) + 0.5);

        // Numbered twins often stand side by side, so odd ones are labelled above and even ones below.
        var y = device.Number % 2 == 0 ? middle.Y + 18 : middle.Y - 18 - text.Height;
        var origin = new Point(middle.X - text.Width / 2, y);
        context.DrawRectangle(LabelBack, new Pen(border), new Rect(origin, new Size(text.Width, text.Height)).Inflate(new Thickness(5, 2)), 3, 3);
        context.DrawText(text, origin);
    }

    /// <summary>
    /// The square under the mouse and what is on it. A layer of its own, so that moving the mouse doesn't redraw the map,
    /// and drawn by hand because Avalonia's tooltip stays where it opened.
    /// </summary>
    private sealed class PointerLayer : Control
    {
        // Dark around white, so it stands out on any color of square.
        private static readonly IPen Outside = new Pen(Brushes.Black, 5);
        private static readonly IPen Inside = new Pen(Brushes.White, 2);
        private static readonly IBrush TipBack = Brush.Parse("#f0262b33");
        private static readonly IPen TipBorder = new Pen(Brush.Parse("#77879a"));

        private readonly ShipMap _map;

        public PointerLayer(ShipMap map)
        {
            _map = map;
            IsHitTestVisible = false;
        }

        public Point? Position
        {
            get;
            set
            {
                if (field == value) return;
                field = value;
                InvalidateVisual();
            }
        }

        public override void Render(DrawingContext context)
        {
            if (Position is not { } mouse || _map.Ship is not { Tiles.Count: > 0 } ship) return;

            var view = View.Fit(ship, _map.Area, Bounds.Size);
            var tile = view.TileAt(mouse);
            var isInArea = _map.Area is { } area && tile.X >= 0 && tile.Y >= 0 && tile.X < area.X && tile.Y < area.Y;
            if (!isInArea && !ship.Tiles.ContainsKey(tile)) return;

            // Around the square rather than over it, because small squares would lose their own color.
            var gap = 2 / view.Scale;
            var square = Outline(view, tile.X - gap, tile.Y - gap, 1 + 2 * gap, 1 + 2 * gap);
            context.DrawGeometry(null, Outside, square);
            context.DrawGeometry(null, Inside, square);

            if ((_map.DeviceAt(mouse)?.Label ?? _map.GroundAt(mouse)) is { } tip) DrawTip(context, mouse, tip);
        }

        /// <summary>Below and right of the mouse, or on the other side of it where that would run off the map.</summary>
        private void DrawTip(DrawingContext context, Point mouse, string tip)
        {
            var text = new FormattedText(tip, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Typeface.Default, 12, Brushes.White);
            var size = new Size(text.Width, text.Height).Inflate(new Thickness(8, 5));
            var x = mouse.X + 16 + size.Width <= Bounds.Width ? mouse.X + 16 : Math.Max(0, mouse.X - 8 - size.Width);
            var y = mouse.Y + 20 + size.Height <= Bounds.Height ? mouse.Y + 20 : Math.Max(0, mouse.Y - 8 - size.Height);
            context.DrawRectangle(TipBack, TipBorder, new Rect(new Point(x, y), size), 4, 4);
            context.DrawText(text, new Point(x + 8, y + 5));
        }
    }

    /// <summary>The game projects x to the upper right and y to the upper left, with tiles twice as wide as tall.</summary>
    private readonly record struct View(double Scale, double OffsetX, double OffsetY)
    {
        private const double Margin = 24;

        public static View Fit(Ship ship, AreaSize? area, Size size)
        {
            var tiles = ship.Tiles.Keys.ToList();
            if (area is { } a) tiles.AddRange([new(0, 0), new(a.X - 1, 0), new(0, a.Y - 1), new(a.X - 1, a.Y - 1)]);
            double left = tiles.Min(t => t.X - t.Y) - 1, right = tiles.Max(t => t.X - t.Y) + 1;
            double top = -(tiles.Max(t => t.X + t.Y) + 2) / 2.0, bottom = -tiles.Min(t => t.X + t.Y) / 2.0;
            var scale = Math.Max(1, Math.Min((size.Width - 2 * Margin) / (right - left), (size.Height - 2 * Margin) / (bottom - top)));
            return new View(scale, size.Width / 2 - (left + right) / 2 * scale, size.Height / 2 - (top + bottom) / 2 * scale);
        }

        public Point Corner(double x, double y) => new(OffsetX + (x - y) * Scale, OffsetY - (x + y) / 2 * Scale);

        public Tile TileAt(Point point)
        {
            var across = (point.X - OffsetX) / Scale;
            var up = (OffsetY - point.Y) / Scale * 2;
            return new Tile((int)Math.Floor((up + across) / 2), (int)Math.Floor((up - across) / 2));
        }
    }
}
