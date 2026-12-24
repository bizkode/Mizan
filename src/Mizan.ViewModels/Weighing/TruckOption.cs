using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels.Weighing;

/// <summary>
/// One tile of the truck-type picker on the weighing screen: the truck's icon, its short name and whether it is the chosen one.
/// The tiles are created once; choosing a type only flips <see cref="IsSelected"/>, so picking a truck costs almost nothing.
/// </summary>
public sealed class TruckOption : ObservableObject
{
    bool isSelected;

    public TruckOption(string key, Action<string> choose)
    {
        Key = key;
        SelectCommand = new RelayCommand(() => choose(key));
    }

    /// <summary>One of <see cref="TruckTypes"/>; this is also the name of the icon file.</summary>
    public string Key { get; }

    /// <summary>"Other" has no picture of its own: the screen draws the generic truck icon for it.</summary>
    public bool HasImage => Key != TruckTypes.Other;
    public bool HasNoImage => !HasImage;

    /// <summary>Short name under the icon, in the chosen language.</summary>
    public string Name => Localizer.Instance.Get(TruckTypes.ShortKey(Key));
    /// <summary>Full name for the tool-tip, in the chosen language.</summary>
    public string FullName => Localizer.Instance.Get(TruckTypes.NameKey(Key));

    public bool IsSelected
    {
        get => isSelected;
        internal set => SetProperty(ref isSelected, value);
    }

    public RelayCommand SelectCommand { get; }

    public void LanguageChanged()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(FullName));
    }
}
