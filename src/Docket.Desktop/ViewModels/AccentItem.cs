using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Docket.Core.Appearance;

namespace Docket.Desktop.ViewModels;

/// <summary>One colour swatch on the Settings page.</summary>
public sealed partial class AccentItem : ObservableObject
{
    public AccentItem(AccentChoice choice)
    {
        Choice = choice;
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + choice.Accent));
        brush.Freeze();
        SwatchBrush = brush;
    }

    public AccentChoice Choice { get; }
    public string Id => Choice.Id;
    public string Name => Choice.Name;
    public Brush SwatchBrush { get; }

    [ObservableProperty]
    private bool _isSelected;
}
