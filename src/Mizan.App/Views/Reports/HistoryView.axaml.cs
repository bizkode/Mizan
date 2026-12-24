using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Mizan.Core.Localization;
using Mizan.ViewModels.Reports;

namespace Mizan.App.Views.Reports;

/// <summary>
/// The reports screen. The only code here concerns the table columns - a table column is not part of the visual tree, so a plain
/// XAML binding cannot drive it reliably:
///  - the headers follow the language,
///  - the check-box column is hidden while the batch feature is locked,
///  - the detailed columns (both operators, both alibi numbers) show for Super-Admin and Agent instead of the single operator column.
/// </summary>
public partial class HistoryView : UserControl
{
    // The columns in the order of the XAML.
    const int CheckColumn = 0;
    const int OperatorColumn = 14;
    const int FirstDetailColumn = 15;

    /// <summary>The translation key of each column header ("" = no header text, the check-box column).</summary>
    static readonly string[] HeaderKeys =
    {
        "",
        "col.ticket_nr_short", "col.status", "col.type", "col.plate", "col.truck", "col.customer", "col.material",
        "col.enter", "col.exit", "col.weight1_short", "col.weight2_short", "col.net", "col.mode", "col.operator",
        "col.operator1", "col.operator2", "col.alibi1", "col.alibi2"
    };

    DataGrid? grid;
    HistoryViewModel? watched;

    public HistoryView()
    {
        InitializeComponent();
        grid = this.FindControl<DataGrid>("TicketGrid");
        ApplyHeaders();
        DataContextChanged += (_, _) => Watch(DataContext as HistoryViewModel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Localizer.Instance.PropertyChanged += OnLanguageChanged;
        Watch(DataContext as HistoryViewModel);
        ApplyHeaders();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Localizer.Instance.PropertyChanged -= OnLanguageChanged;
        Watch(null);
        base.OnDetachedFromVisualTree(e);
    }

    void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == "Item[]") ApplyHeaders();
    }

    /// <summary>Follows the view-model (and its licence) so the column visibility is always right.</summary>
    void Watch(HistoryViewModel? vm)
    {
        if (ReferenceEquals(watched, vm)) { ApplyVisibility(); return; }
        if (watched != null)
        {
            watched.PropertyChanged -= OnViewModelChanged;
            watched.License.PropertyChanged -= OnViewModelChanged;
        }
        watched = vm;
        if (watched != null)
        {
            watched.PropertyChanged += OnViewModelChanged;
            watched.License.PropertyChanged += OnViewModelChanged;
        }
        ApplyVisibility();
    }

    void OnViewModelChanged(object? sender, PropertyChangedEventArgs e) => ApplyVisibility();

    void ApplyHeaders()
    {
        if (grid == null) return;
        int count = Math.Min(grid.Columns.Count, HeaderKeys.Length);
        for (int i = 0; i < count; i++)
            if (HeaderKeys[i].Length > 0) grid.Columns[i].Header = Localizer.Instance.Get(HeaderKeys[i]);
    }

    void ApplyVisibility()
    {
        if (grid == null || grid.Columns.Count < FirstDetailColumn + 1) return;
        bool detailed = watched?.IsDetailed == true;
        bool canTick = watched?.License.IsUnlocked == true;

        grid.Columns[CheckColumn].IsVisible = canTick;
        grid.Columns[OperatorColumn].IsVisible = !detailed;
        for (int i = FirstDetailColumn; i < grid.Columns.Count; i++) grid.Columns[i].IsVisible = detailed;
    }
}
