using Docket.Core.Reminders;

namespace Docket.Desktop.ViewModels;

/// <summary>A menu entry that runs an action (such as opening the guide) instead of showing a page. Same look as <see cref="NavigationItemViewModel"/>, never selected, no count.</summary>
public sealed class ActionItemViewModel
{
    public ActionItemViewModel(string title, string iconKey)
    {
        Title = title;
        IconKey = iconKey;
    }

    public string Title { get; }
    public string IconKey { get; }
    public bool IsSelected => false;
    public bool HasCount => false;
    public int? Count => null;
    public EffectiveStatus CountKind => EffectiveStatus.Pending;
}
