using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PoE.Config;

namespace PoE.Pages;

public partial class OrbsPage : UserControl
{
    public OrbsPage(UserConfig config)
    {
        var items = config.Modifiers?.Items ?? new ItemCoordinatesConfig();
        var orbs = config.Modifiers?.Orbs ?? new OrbCoordinatesConfig();
        ItemSlots =
        [
            new("Default item", items.Default),
            new("Harvest item", items.Harvest),
            new("Essence item", items.Essence),
        ];
        OrbSlots =
        [
            new("Alt", orbs.Alt),
            new("Aug", orbs.Aug),
            new("Chaos", orbs.Chaos),
            new("Chromatic", orbs.Chromatic),
            new("Essence", orbs.Essence),
            new("Alchemy", orbs.Alchemy),
            new("Scouring", orbs.Scouring),
            new("Exalt", orbs.Exalt),
            new("Vaal", orbs.Vaal),
            new("Eldritch Exarch", orbs.EldritchExarch),
            new("Eldritch Eater", orbs.EldritchEater),
            new("Craft", orbs.Craft),
        ];
        InitializeComponent();
        DataContext = this;
    }

    public IReadOnlyList<SlotMap> ItemSlots { get; }

    public IReadOnlyList<SlotMap> OrbSlots { get; }

    private void Rec_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not SlotMap slot)
            return;

        var automation = App.Automation;
        if (automation.IsArmed(slot))
        {
            automation.Disarm();
            return;
        }

        automation.Arm(
            slot,
            slot.Set,
            () =>
            {
                button.Content = "...";
                button.Foreground = (Brush)FindResource("OffBrush");
            },
            () =>
            {
                button.Content = "Rec";
                button.ClearValue(Button.ForegroundProperty);
            });
    }
}

public sealed class SlotMap : INotifyPropertyChanged
{
    private readonly PointConfig _point;
    private string _value;

    public SlotMap(string name, PointConfig? point)
    {
        Name = name;
        _point = point ?? new PointConfig();
        _value = _point.Text;
    }

    public string Name { get; }

    public string Value
    {
        get => _value;
        private set
        {
            if (_value == value)
                return;
            _value = value;
            OnPropertyChanged();
        }
    }

    public void Set(int x, int y)
    {
        _point.X = x;
        _point.Y = y;
        Value = _point.Text;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
