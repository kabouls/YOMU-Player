using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace YomuPlayer.Desktop;

// Small wrapping panel for responsive action rows and inline links.
// WinUI has no general-purpose WrapPanel; this one measures children against the available
// main-axis space and moves overflow onto the next line.
public sealed class WrapPanel : Panel
{
    public static readonly DependencyProperty OrientationProperty = DependencyProperty.Register(
        nameof(Orientation), typeof(Microsoft.UI.Xaml.Controls.Orientation), typeof(WrapPanel),
        new PropertyMetadata(Microsoft.UI.Xaml.Controls.Orientation.Horizontal, OnLayoutPropertyChanged));

    public Microsoft.UI.Xaml.Controls.Orientation Orientation
    {
        get => (Microsoft.UI.Xaml.Controls.Orientation)GetValue(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    public static readonly DependencyProperty SpacingProperty = DependencyProperty.Register(
        nameof(Spacing), typeof(double), typeof(WrapPanel),
        new PropertyMetadata(0.0, OnLayoutPropertyChanged));

    public double Spacing
    {
        get => (double)GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    private static void OnLayoutPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is UIElement element) element.InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var horizontal = Orientation == Microsoft.UI.Xaml.Controls.Orientation.Horizontal;
        var maxMain = horizontal ? availableSize.Width : availableSize.Height;
        var spacing = Math.Max(0, Spacing);

        var totalMain = 0.0;
        var totalCross = 0.0;
        var lineMain = 0.0;
        var lineCross = 0.0;
        var hasLine = false;
        var hasAnyLine = false;

        foreach (UIElement child in Children)
        {
            if (child.Visibility == Visibility.Collapsed) continue;

            var childAvailable = horizontal
                ? new Size(double.IsInfinity(maxMain) ? double.PositiveInfinity : maxMain, double.PositiveInfinity)
                : new Size(double.PositiveInfinity, double.IsInfinity(maxMain) ? double.PositiveInfinity : maxMain);
            child.Measure(childAvailable);

            var desired = child.DesiredSize;
            var childMain = horizontal ? desired.Width : desired.Height;
            var childCross = horizontal ? desired.Height : desired.Width;

            if (hasLine && !double.IsInfinity(maxMain) && lineMain + spacing + childMain > maxMain + 0.01)
            {
                totalMain = Math.Max(totalMain, lineMain);
                totalCross += (hasAnyLine ? spacing : 0) + lineCross;
                hasAnyLine = true;

                lineMain = childMain;
                lineCross = childCross;
            }
            else if (hasLine)
            {
                lineMain += spacing + childMain;
                lineCross = Math.Max(lineCross, childCross);
            }
            else
            {
                hasLine = true;
                lineMain = childMain;
                lineCross = childCross;
            }
        }

        if (hasLine)
        {
            totalMain = Math.Max(totalMain, lineMain);
            totalCross += (hasAnyLine ? spacing : 0) + lineCross;
        }

        if (!double.IsInfinity(maxMain)) totalMain = Math.Min(totalMain, maxMain);
        return horizontal ? new Size(totalMain, totalCross) : new Size(totalCross, totalMain);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var horizontal = Orientation == Microsoft.UI.Xaml.Controls.Orientation.Horizontal;
        var maxMain = horizontal ? finalSize.Width : finalSize.Height;
        var spacing = Math.Max(0, Spacing);

        var visible = new List<UIElement>();
        foreach (UIElement child in Children)
        {
            if (child.Visibility == Visibility.Collapsed)
                child.Arrange(new Rect(0, 0, 0, 0));
            else
                visible.Add(child);
        }

        var index = 0;
        var crossOffset = 0.0;
        while (index < visible.Count)
        {
            var lineStart = index;
            var lineMain = 0.0;
            var lineCross = 0.0;
            while (index < visible.Count)
            {
                var child = visible[index];
                var desired = child.DesiredSize;
                var childMain = horizontal ? desired.Width : desired.Height;
                var childCross = horizontal ? desired.Height : desired.Width;
                var next = lineMain + (index > lineStart ? spacing : 0) + childMain;
                if (index > lineStart && !double.IsInfinity(maxMain) && next > maxMain + 0.01)
                    break;
                lineMain = next;
                lineCross = Math.Max(lineCross, childCross);
                index++;
            }

            var mainOffset = 0.0;
            for (var i = lineStart; i < index; i++)
            {
                var child = visible[i];
                var desired = child.DesiredSize;
                var childMain = horizontal ? desired.Width : desired.Height;
                if (i > lineStart) mainOffset += spacing;

                var mainSize = childMain;
                if (!double.IsInfinity(maxMain))
                    mainSize = Math.Min(mainSize, Math.Max(0, maxMain - mainOffset));

                double x, y, width, height;
                if (horizontal)
                {
                    x = mainOffset;
                    y = crossOffset;
                    width = Math.Max(0, mainSize);
                    height = lineCross;
                }
                else
                {
                    x = crossOffset;
                    y = mainOffset;
                    width = lineCross;
                    height = Math.Max(0, mainSize);
                }
                child.Arrange(new Rect(x, y, width, height));
                mainOffset += childMain;
            }

            crossOffset += lineCross + spacing;
        }

        return finalSize;
    }
}
