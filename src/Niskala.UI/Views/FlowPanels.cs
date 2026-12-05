using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Niskala.UI.Services;
using Windows.Foundation;

namespace Niskala.UI.Views;

public sealed partial class WrapPanel : Panel
{
    public static readonly DependencyProperty HorizontalSpacingProperty =
        DependencyProperty.Register(nameof(HorizontalSpacing), typeof(double), typeof(WrapPanel), new PropertyMetadata(0d, OnLayoutChanged));

    public static readonly DependencyProperty VerticalSpacingProperty =
        DependencyProperty.Register(nameof(VerticalSpacing), typeof(double), typeof(WrapPanel), new PropertyMetadata(0d, OnLayoutChanged));

    public double HorizontalSpacing
    {
        get => (double)GetValue(HorizontalSpacingProperty);
        set => SetValue(HorizontalSpacingProperty, value);
    }

    public double VerticalSpacing
    {
        get => (double)GetValue(VerticalSpacingProperty);
        set => SetValue(VerticalSpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var sizes = new List<(double Width, double Height)>(Children.Count);
        foreach (UIElement child in Children)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
            sizes.Add((child.DesiredSize.Width, child.DesiredSize.Height));
        }

        FlowResult flow = FlowLayout.Wrap(sizes, availableSize.Width, HorizontalSpacing, VerticalSpacing);
        return new Size(flow.Width, flow.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        FlowResult flow = FlowLayout.Wrap([.. Children.Select(c => (c.DesiredSize.Width, c.DesiredSize.Height))], finalSize.Width, HorizontalSpacing, VerticalSpacing);
        for (int i = 0; i < Children.Count; i++)
        {
            FlowSlot slot = flow.Slots[i];
            Children[i].Arrange(new Rect(slot.X, slot.Y, slot.Width, slot.Height));
        }

        return finalSize;
    }

    private static void OnLayoutChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) => ((WrapPanel)sender).InvalidateMeasure();
}

public sealed partial class ColumnsPanel : Panel
{
    public static readonly DependencyProperty ColumnsProperty =
        DependencyProperty.Register(nameof(Columns), typeof(int), typeof(ColumnsPanel), new PropertyMetadata(2, OnLayoutChanged));

    public static readonly DependencyProperty ColumnSpacingProperty =
        DependencyProperty.Register(nameof(ColumnSpacing), typeof(double), typeof(ColumnsPanel), new PropertyMetadata(0d, OnLayoutChanged));

    public static readonly DependencyProperty RowSpacingProperty =
        DependencyProperty.Register(nameof(RowSpacing), typeof(double), typeof(ColumnsPanel), new PropertyMetadata(0d, OnLayoutChanged));

    public int Columns
    {
        get => (int)GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    public double ColumnSpacing
    {
        get => (double)GetValue(ColumnSpacingProperty);
        set => SetValue(ColumnSpacingProperty, value);
    }

    public double RowSpacing
    {
        get => (double)GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = FlowLayout.ColumnWidth(availableSize.Width, Columns, ColumnSpacing);
        var heights = new List<double>(Children.Count);
        double widest = 0;
        foreach (UIElement child in Children)
        {
            child.Measure(new Size(width, double.PositiveInfinity));
            heights.Add(child.DesiredSize.Height);
            widest = Math.Max(widest, child.DesiredSize.Width);
        }

        FlowResult flow = FlowLayout.Columns(heights, Columns, double.IsFinite(width) ? width : widest, ColumnSpacing, RowSpacing);
        return new Size(double.IsFinite(availableSize.Width) ? availableSize.Width : flow.Width, flow.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double width = FlowLayout.ColumnWidth(finalSize.Width, Columns, ColumnSpacing);
        FlowResult flow = FlowLayout.Columns([.. Children.Select(c => c.DesiredSize.Height)], Columns, double.IsFinite(width) ? width : 0, ColumnSpacing, RowSpacing);
        for (int i = 0; i < Children.Count; i++)
        {
            FlowSlot slot = flow.Slots[i];
            Children[i].Arrange(new Rect(slot.X, slot.Y, slot.Width, slot.Height));
        }

        return finalSize;
    }

    private static void OnLayoutChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) => ((ColumnsPanel)sender).InvalidateMeasure();
}
