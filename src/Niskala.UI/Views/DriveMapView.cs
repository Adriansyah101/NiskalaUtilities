using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Niskala.Optimizer.Drives;

namespace Niskala.UI.Views;

public readonly record struct MapGrid(int Columns, int Rows, int Cell, int Gap, int PixelWidth, int PixelHeight)
{
    public const double CellSize = 9;
    public const double CellGap = 2;

    public int Cells => Columns * Rows;

    public int Pitch => Cell + Gap;

    public int CellAt(double x, double y, double scale)
    {
        if (Cells == 0 || x < 0 || y < 0 || scale <= 0)
        {
            return -1;
        }

        int column = (int)(x * scale) / Pitch;
        int row = (int)(y * scale) / Pitch;
        return column < Columns && row < Rows ? (row * Columns) + column : -1;
    }

    public int Step(int from, int columns, int rows)
    {
        if (Cells == 0)
        {
            return -1;
        }

        int start = Math.Clamp(from, 0, Cells - 1);
        return Math.Clamp(start + columns + (rows * Columns), 0, Cells - 1);
    }

    public static MapGrid For(double width, double height, double scale)
    {
        if (width <= 0 || height <= 0 || scale <= 0)
        {
            return default;
        }

        int cell = Math.Max(2, (int)Math.Round(CellSize * scale));
        int gap = Math.Max(1, (int)Math.Round(CellGap * scale));
        int pitch = cell + gap;
        int columns = Math.Max(1, ((int)Math.Floor(width * scale) + gap) / pitch);
        int rows = Math.Max(1, ((int)Math.Floor(height * scale) + gap) / pitch);
        return new MapGrid(columns, rows, cell, gap, (columns * pitch) - gap, (rows * pitch) - gap);
    }
}

public sealed partial class DriveMapView : Grid
{
    public static readonly DependencyProperty FreeBrushProperty = Register(nameof(FreeBrush));
    public static readonly DependencyProperty UsedBrushProperty = Register(nameof(UsedBrush));
    public static readonly DependencyProperty FragmentedBrushProperty = Register(nameof(FragmentedBrush));
    public static readonly DependencyProperty ArchiveBrushProperty = Register(nameof(ArchiveBrush));
    public static readonly DependencyProperty SystemBrushProperty = Register(nameof(SystemBrush));
    public static readonly DependencyProperty ReservedBrushProperty = Register(nameof(ReservedBrush));
    public static readonly DependencyProperty CompressedBrushProperty = Register(nameof(CompressedBrush));
    public static readonly DependencyProperty FolderBrushProperty = Register(nameof(FolderBrush));
    public static readonly DependencyProperty PagingBrushProperty = Register(nameof(PagingBrush));
    public static readonly DependencyProperty HighlightBrushProperty = Register(nameof(HighlightBrush));

    private const int BytesPerPixel = 4;

    private readonly Image _image = new() { Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private Func<int, ClusterState[]>? _source;
    private Func<int, int>? _highlightSource;
    private WriteableBitmap? _bitmap;
    private byte[] _pixels = [];
    private XamlRoot? _root;
    private MapGrid _grid;
    private int _highlight = -1;

    public DriveMapView()
    {
        Children.Add(_image);
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        IsTabStop = true;
        UseSystemFocusVisuals = true;
        Tapped += OnTapped;
        KeyDown += OnKeyDown;
        SizeChanged += (_, _) => Render();
        ActualThemeChanged += (_, _) => Render();
        Loaded += (_, _) =>
        {
            Watch(XamlRoot);
            Render();
        };
        Unloaded += (_, _) =>
        {
            Watch(null);
            Release();
        };
    }

    public Brush? FreeBrush
    {
        get => (Brush?)GetValue(FreeBrushProperty);
        set => SetValue(FreeBrushProperty, value);
    }

    public Brush? UsedBrush
    {
        get => (Brush?)GetValue(UsedBrushProperty);
        set => SetValue(UsedBrushProperty, value);
    }

    public Brush? FragmentedBrush
    {
        get => (Brush?)GetValue(FragmentedBrushProperty);
        set => SetValue(FragmentedBrushProperty, value);
    }

    public Brush? ArchiveBrush
    {
        get => (Brush?)GetValue(ArchiveBrushProperty);
        set => SetValue(ArchiveBrushProperty, value);
    }

    public Brush? SystemBrush
    {
        get => (Brush?)GetValue(SystemBrushProperty);
        set => SetValue(SystemBrushProperty, value);
    }

    public Brush? ReservedBrush
    {
        get => (Brush?)GetValue(ReservedBrushProperty);
        set => SetValue(ReservedBrushProperty, value);
    }

    public Brush? CompressedBrush
    {
        get => (Brush?)GetValue(CompressedBrushProperty);
        set => SetValue(CompressedBrushProperty, value);
    }

    public Brush? FolderBrush
    {
        get => (Brush?)GetValue(FolderBrushProperty);
        set => SetValue(FolderBrushProperty, value);
    }

    public Brush? PagingBrush
    {
        get => (Brush?)GetValue(PagingBrushProperty);
        set => SetValue(PagingBrushProperty, value);
    }

    public Brush? HighlightBrush
    {
        get => (Brush?)GetValue(HighlightBrushProperty);
        set => SetValue(HighlightBrushProperty, value);
    }

    public event Action<int, int>? CellPicked;

    public void Show(Func<int, ClusterState[]>? source, Func<int, int>? highlight = null)
    {
        _source = source;
        _highlightSource = highlight;
        if (source is null)
        {
            Release();
            return;
        }

        Render();
    }

    private void Watch(XamlRoot? root)
    {
        if (ReferenceEquals(root, _root))
        {
            return;
        }

        if (_root is not null)
        {
            _root.Changed -= OnRootChanged;
        }

        _root = root;
        if (root is not null)
        {
            root.Changed += OnRootChanged;
        }
    }

    private void Release()
    {
        _image.Source = null;
        _bitmap = null;
        _pixels = [];
        _grid = default;
        _highlight = -1;
    }

    private void OnTapped(object sender, TappedRoutedEventArgs e)
    {
        if (XamlRoot is not { } root)
        {
            return;
        }

        Windows.Foundation.Point point = e.GetPosition(this);
        int cell = _grid.CellAt(point.X, point.Y, root.RasterizationScale);
        if (cell >= 0)
        {
            Focus(FocusState.Pointer);
            CellPicked?.Invoke(cell, _grid.Cells);
            e.Handled = true;
        }
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        int from = _highlight >= 0 ? _highlight : 0;
        int target = e.Key switch
        {
            Windows.System.VirtualKey.Left => _grid.Step(from, -1, 0),
            Windows.System.VirtualKey.Right => _grid.Step(from, 1, 0),
            Windows.System.VirtualKey.Up => _grid.Step(from, 0, -1),
            Windows.System.VirtualKey.Down => _grid.Step(from, 0, 1),
            Windows.System.VirtualKey.Home => _grid.Step(0, 0, 0),
            Windows.System.VirtualKey.End => _grid.Step(_grid.Cells - 1, 0, 0),
            Windows.System.VirtualKey.Enter or Windows.System.VirtualKey.Space => _grid.Step(from, 0, 0),
            _ => -1,
        };
        if (target >= 0)
        {
            CellPicked?.Invoke(target, _grid.Cells);
            e.Handled = true;
        }
    }

    private static DependencyProperty Register(string name) =>
        DependencyProperty.Register(name, typeof(Brush), typeof(DriveMapView), new PropertyMetadata(null, (d, _) => ((DriveMapView)d).Render()));

    private static uint Pixel(Brush? brush) => brush is SolidColorBrush { Color: var color }
        ? (uint)((color.A << 24) | (color.R * color.A / 255 << 16) | (color.G * color.A / 255 << 8) | (color.B * color.A / 255))
        : 0;

    private void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => Render();

    private static void Mark(Span<uint> pixels, MapGrid grid, int cell, uint color)
    {
        int left = cell % grid.Columns * grid.Pitch;
        int top = cell / grid.Columns * grid.Pitch;
        int x0 = Math.Max(0, left - grid.Gap);
        int x1 = Math.Min(grid.PixelWidth, left + grid.Cell + grid.Gap);
        int y0 = Math.Max(0, top - grid.Gap);
        int y1 = Math.Min(grid.PixelHeight, top + grid.Cell + grid.Gap);
        for (int y = y0; y < y1; y++)
        {
            pixels.Slice((y * grid.PixelWidth) + x0, x1 - x0).Fill(color);
        }
    }

    private void Render()
    {
        if (XamlRoot is not { } root || !IsLoaded)
        {
            return;
        }

        double scale = root.RasterizationScale;
        MapGrid grid = MapGrid.For(ActualWidth, ActualHeight, scale);
        ClusterState[] states = grid.Cells > 0 && _source is { } source ? source(grid.Cells) : [];
        if (states.Length == 0)
        {
            Release();
            return;
        }

        if (_bitmap is null || _bitmap.PixelWidth != grid.PixelWidth || _bitmap.PixelHeight != grid.PixelHeight)
        {
            _bitmap = new WriteableBitmap(grid.PixelWidth, grid.PixelHeight);
            _pixels = new byte[grid.PixelWidth * grid.PixelHeight * BytesPerPixel];
        }

        Span<uint> palette = [Pixel(FreeBrush), Pixel(UsedBrush), Pixel(FragmentedBrush), Pixel(ArchiveBrush), Pixel(SystemBrush), Pixel(ReservedBrush), Pixel(CompressedBrush), Pixel(FolderBrush), Pixel(PagingBrush)];
        Span<uint> pixels = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(_pixels.AsSpan());
        pixels.Clear();
        for (int index = 0; index < states.Length && index < grid.Cells; index++)
        {
            uint color = palette[(int)states[index] % palette.Length];
            int left = index % grid.Columns * grid.Pitch;
            int top = index / grid.Columns * grid.Pitch;
            for (int y = top; y < top + grid.Cell; y++)
            {
                pixels.Slice((y * grid.PixelWidth) + left, grid.Cell).Fill(color);
            }
        }

        _grid = grid;
        _highlight = _highlightSource?.Invoke(grid.Cells) ?? -1;
        if (_highlight >= 0 && _highlight < states.Length && _highlight < grid.Cells)
        {
            Mark(pixels, grid, _highlight, Pixel(HighlightBrush));
        }

        _pixels.CopyTo(_bitmap.PixelBuffer);
        _bitmap.Invalidate();
        _image.Source = _bitmap;
        _image.Width = grid.PixelWidth / scale;
        _image.Height = grid.PixelHeight / scale;
    }
}
