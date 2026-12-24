using System.ComponentModel;
using Mizan.Core.Localization;
using System.Runtime.CompilerServices;

namespace Mizan.ViewModels.Infrastructure;

/// <summary>Base class of everything a screen binds to: raises PropertyChanged when a value changes.</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>
    /// For texts built from translation keys: raise these properties again whenever the language changes, so the screen shows
    /// the new language at once. Call it once from the constructor of a view-model that lives as long as the program.
    /// </summary>
    protected void RefreshOnLanguageChange(params string[] propertyNames)
    {
        Localizer.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != "Item[]") return;
            foreach (string name in propertyNames) OnPropertyChanged(name);
        };
    }
}
