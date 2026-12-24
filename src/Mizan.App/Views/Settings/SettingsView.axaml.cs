using System.Collections.Specialized;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Mizan.ViewModels.Settings;

namespace Mizan.App.Views.Settings;

/// <summary>The settings screen. Code here is limited to two small conveniences: baud-rate presets and scrolling the serial monitor.</summary>
public partial class SettingsView : UserControl
{
    ListBox? monitor;
    INotifyCollectionChanged? watched;

    public SettingsView()
    {
        InitializeComponent();
        monitor = this.FindControl<ListBox>("MonitorList");
    }

    /// <summary>Picking a common speed from the drop-down writes it into the baud-rate box (which also accepts any other number).</summary>
    void OnBaudPreset(object? sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count == 0 || DataContext is not SettingsViewModel vm) return;
        vm.BaudText = Convert.ToString(e.AddedItems[0], CultureInfo.InvariantCulture) ?? vm.BaudText;
        vm.FlushPending();                                    // a preset is a deliberate choice: apply it now, no typing pause
        if (sender is ComboBox box) box.SelectedIndex = -1;   // ready for the next pick
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (DataContext is SettingsViewModel vm)
        {
            watched = vm.Live.MonitorLines;
            watched.CollectionChanged += OnMonitorChanged;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (watched != null) watched.CollectionChanged -= OnMonitorChanged;
        watched = null;
        base.OnDetachedFromVisualTree(e);
    }

    void OnMonitorChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (monitor == null || monitor.ItemCount == 0) return;
        monitor.ScrollIntoView(monitor.ItemCount - 1);   // always show the newest line
    }
}
