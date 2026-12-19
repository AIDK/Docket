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
    [NotifyPropertyChangedFor(nameof(AutomationName))]
    private bool _isSelected;

    /// <summary>Read out by screen readers: the swatch is otherwise only shown selected by a ring and a tick.</summary>
    public string AutomationName => IsSelected ? $"Accent colour {Name}, selected" : $"Accent colour {Name}";
}
