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

    static ShipMap() => AffectsRender<ShipMap>(ShipProperty, SelectedProperty, AreaProperty, BoundsProperty);

    public Ship? Ship { get => GetValue(ShipProperty); set => SetValue(ShipProperty, value); }
    public Device? Selected { get => GetValue(SelectedProperty); set => SetValue(SelectedProperty, value); }

    /// <summary>Set this to show the buildable area around the ship.</summary>
    public AreaSize? Area { get => GetValue(AreaProperty); set => SetValue(AreaProperty, value); }

    public event Action<Device>? DeviceClicked;

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Background, new Rect(Bounds.Size));
        if (Ship is not { Tiles.Count: > 0 } ship) return;

        var view = View.Fit(ship, Area, Bounds.Size);
        if (Area is { } area) context.DrawGeometry(AreaBrush, AreaPen, Outline(view, 0, 0, area.X, area.Y));
        foreach (var (tile, kind) in ship.Tiles) Fill(context, view, tile, TileBrushes[kind]);
        foreach (var device in ship.Devices.Where(d => d != Selected).OrderBy(d => d.IsStorage))
            foreach (var tile in device.Footprint) Fill(context, view, tile, device.IsStorage ? StorageBrush : MachineBrush);
        if (Selected is not null)
            foreach (var tile in Selected.Footprint) Fill(context, view, tile, SelectedBrush);

        foreach (var device in ship.Devices.Where(d => d.IsStorage && d != Selected)) Label(context, view, device, StorageBrush);
        if (Selected is not null && ship.Devices.Contains(Selected)) Label(context, view, Selected, SelectedBrush);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var device = DeviceAt(e.GetPosition(this));
        Cursor = device is null ? Cursor.Default : new Cursor(StandardCursorType.Hand);
        ToolTip.SetTip(this, device?.Label);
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

    private static void Fill(DrawingContext context, View view, Tile tile, IBrush brush) =>
        context.DrawGeometry(brush, new Pen(Background, 0.5), Outline(view, tile.X, tile.Y, 1, 1));

    private static StreamGeometry Outline(View view, int x, int y, int width, int height)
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
