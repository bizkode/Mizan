using Avalonia.Controls;
using Mizan.KeyTool;
using Mizan.KeyTool.ViewModels;

namespace Mizan.KeyGen.Ui;

/// <summary>The key maker window. All logic is in <see cref="KeyMakerViewModel"/>; this only connects it to the window's dialogs and clipboard.</summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        // LicenseKeys.cs is looked for from the folder this program runs in (inside the repository) and from the current folder
        DataContext = new KeyMakerViewModel(new WindowHost(this), KeyMakerSettings.Load(), null, null,
            AppContext.BaseDirectory, Directory.GetCurrentDirectory());
    }
}
