using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Mizan.Core.Localization;

namespace Mizan.App.Views.Activity;

/// <summary>
/// The activity log screen. The only code here is for the table headers: a table column is not part of the visual tree,
/// so a plain XAML binding cannot make its header follow the language.
/// </summary>
public partial class ActivityView : UserControl
{
    /// <summary>The translation key of each column header, in the order of the XAML.</summary>
    static readonly string[] HeaderKeys = { "activity.col_when", "activity.col_who", "master.role", "activity.col_what" };

    readonly DataGrid? grid;

    public ActivityView()
    {
        InitializeComponent();
        grid = this.FindControl<DataGrid>("LogGrid");
        ApplyHeaders();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Localizer.Instance.PropertyChanged += OnLanguageChanged;
        ApplyHeaders();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Localizer.Instance.PropertyChanged -= OnLanguageChanged;
        base.OnDetachedFromVisualTree(e);
    }

    void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == "Item[]") ApplyHeaders();
    }

    void ApplyHeaders()
    {
        if (grid == null) return;
        int count = Math.Min(grid.Columns.Count, HeaderKeys.Length);
        for (int i = 0; i < count; i++) grid.Columns[i].Header = Localizer.Instance.Get(HeaderKeys[i]);
    }
}
