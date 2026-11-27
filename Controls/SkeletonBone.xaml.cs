using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace PoE.Controls;

public partial class SkeletonBone : UserControl
{
    public static readonly DependencyProperty BoneHeightProperty =
        DependencyProperty.Register(nameof(BoneHeight), typeof(double), typeof(SkeletonBone), new PropertyMetadata(14.0));

    public static readonly DependencyProperty BoneWidthProperty =
        DependencyProperty.Register(nameof(BoneWidth), typeof(double), typeof(SkeletonBone), new PropertyMetadata(double.NaN));

    public static readonly DependencyProperty RadiusProperty =
        DependencyProperty.Register(nameof(Radius), typeof(double), typeof(SkeletonBone),
            new PropertyMetadata(4.0, OnRadiusChanged));

    public SkeletonBone()
    {
        InitializeComponent();
        ApplyRadius();
        Loaded += (_, _) =>
        {
            if (Resources["Shimmer"] is Storyboard board)
                board.Begin(this, true);
        };
        Unloaded += (_, _) =>
        {
            if (Resources["Shimmer"] is Storyboard board)
                board.Stop(this);
        };
    }

    public double BoneHeight
    {
        get => (double)GetValue(BoneHeightProperty);
        set => SetValue(BoneHeightProperty, value);
    }

    public double BoneWidth
    {
        get => (double)GetValue(BoneWidthProperty);
        set => SetValue(BoneWidthProperty, value);
    }

    public double Radius
    {
        get => (double)GetValue(RadiusProperty);
        set => SetValue(RadiusProperty, value);
    }

    private static void OnRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((SkeletonBone)d).ApplyRadius();

    private void ApplyRadius()
    {
        if (Shape != null)
            Shape.CornerRadius = new CornerRadius(Radius);
    }
}
