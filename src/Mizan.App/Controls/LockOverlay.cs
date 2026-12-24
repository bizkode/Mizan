using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Mizan.Core.Localization;

namespace Mizan.App.Controls;

/// <summary>
/// A veil with a padlock that covers a paid feature while it is locked. Put it LAST inside a Panel, on top of what it locks:
/// <code>&lt;Panel&gt; ...the feature... &lt;c:LockOverlay IsLocked="{Binding License.IsLocked}" Command="{Binding License.OpenCommand}" /&gt; &lt;/Panel&gt;</code>
/// While <see cref="IsLocked"/> is true it hides nothing but blocks every click on the feature underneath; a click on the veil
/// runs <see cref="Command"/> (the activation window). When the licence allows the feature the overlay is invisible and takes no clicks.
/// <see cref="Compact"/> shows only a small padlock (for single buttons); otherwise the padlock comes with a short text.
/// Its colours come from the styles (Styles/Controls.axaml, classes "lockbadge" and "lockpill").
/// </summary>
public sealed class LockOverlay : Border
{
    public static readonly StyledProperty<bool> IsLockedProperty =
        AvaloniaProperty.Register<LockOverlay, bool>(nameof(IsLocked));

    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<LockOverlay, ICommand?>(nameof(Command));

    public static readonly StyledProperty<bool> CompactProperty =
        AvaloniaProperty.Register<LockOverlay, bool>(nameof(Compact));

    readonly Border badge = new() { Classes = { "lockbadge" } };
    readonly Icon padlock = new() { Key = "lock", Foreground = Brushes.White };
    readonly Border pill = new() { Classes = { "lockpill" } };
    readonly TextBlock text = new() { TextAlignment = TextAlignment.Center };

    static LockOverlay()
    {
        IsLockedProperty.Changed.AddClassHandler<LockOverlay>((overlay, e) => overlay.IsVisible = e.NewValue is true);
        CompactProperty.Changed.AddClassHandler<LockOverlay>((overlay, _) => overlay.ApplySize());
    }

    public LockOverlay()
    {
        IsVisible = false;
        Cursor = new Cursor(StandardCursorType.Hand);

        badge.Child = padlock;
        pill.Child = text;
        Child = new StackPanel
        {
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { badge, pill }
        };
        ApplySize();
        Refresh();
    }

    /// <summary>True while the feature below is locked.</summary>
    public bool IsLocked { get => GetValue(IsLockedProperty); set => SetValue(IsLockedProperty, value); }
    /// <summary>Runs when the veil is clicked (opens the activation window).</summary>
    public ICommand? Command { get => GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    /// <summary>Only a small padlock, no text (for a single button).</summary>
    public bool Compact { get => GetValue(CompactProperty); set => SetValue(CompactProperty, value); }

    void ApplySize()
    {
        double size = Compact ? 24 : 40;
        badge.Width = badge.Height = size;
        padlock.Width = padlock.Height = Compact ? 14 : 22;
        pill.IsVisible = !Compact;
    }

    void Refresh()
    {
        text.Text = Localizer.Instance.Get("lock.click_to_unlock");
        ToolTip.SetTip(this, Localizer.Instance.Get("lock.feature"));
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Localizer.Instance.PropertyChanged += OnLanguageChanged;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Localizer.Instance.PropertyChanged -= OnLanguageChanged;
        base.OnDetachedFromVisualTree(e);
    }

    void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == "Item[]") Refresh();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!IsLocked) return;
        ICommand? command = Command;
        if (command != null && command.CanExecute(null)) command.Execute(null);
        e.Handled = true;      // nothing underneath ever sees the click
    }
}
